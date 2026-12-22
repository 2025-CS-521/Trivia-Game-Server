using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using MultiArena.Core;

namespace MultiArena.Server;

/// <summary>TCP game server speaking the JSON-lines protocol described in docs/protocol.md.</summary>
public sealed class ArenaServer : IDisposable
{
    public static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public const string DiscoverMessage = "MULTIARENA_DISCOVER";

    private readonly TcpListener _listener;
    private readonly ResultStore _store;
    private readonly ConcurrentDictionary<string, Room> _rooms = new();
    private readonly CancellationTokenSource _cts = new();
    private UdpClient? _udp;
    private int _roomCounter;
    private readonly object _matchLock = new();
    private readonly TimeSpan _lobbyWait;

    public string ServerName { get; }
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public ResultStore Store => _store;

    public ArenaServer(int port, string? resultsPath = null, string serverName = "MultiArena", TimeSpan? lobbyWait = null)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        _store = new ResultStore(resultsPath);
        ServerName = serverName;
        _lobbyWait = lobbyWait ?? TimeSpan.FromSeconds(8);
    }

    public void Start(int udpPort = 0)
    {
        _listener.Start();
        _ = Task.Run(AcceptLoop);
        if (udpPort != 0)
        {
            try
            {
                _udp = new UdpClient(udpPort) { EnableBroadcast = true };
                _ = Task.Run(DiscoveryLoop);
            }
            catch (SocketException e)
            {
                Console.Error.WriteLine($"UDP discovery disabled: {e.Message}");
            }
        }
    }

    private async Task DiscoveryLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var r = await _udp!.ReceiveAsync(_cts.Token);
                if (System.Text.Encoding.UTF8.GetString(r.Buffer).Trim() == DiscoverMessage)
                {
                    var reply = System.Text.Encoding.UTF8.GetBytes($"MULTIARENA_HERE|{Port}|{ServerName}");
                    await _udp.SendAsync(reply, reply.Length, r.RemoteEndPoint);
                }
            }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { /* ignore */ }
        }
    }

    private async Task AcceptLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var tcp = await _listener.AcceptTcpClientAsync(_cts.Token);
                tcp.NoDelay = true;
                _ = Task.Run(() => ClientLoop(new ClientConnection(tcp)));
            }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { }
        }
    }

    private async Task ClientLoop(ClientConnection c)
    {
        try
        {
            using var reader = c.CreateReader();
            c.Send(new { t = "welcome", id = c.Id, name = c.Name, server = ServerName, protocol = 1 });
            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (line.Length == 0) continue;
                if (line.Length > 16_384) { c.Error("Message too large"); continue; }
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    Handle(c, doc.RootElement);
                }
                catch (JsonException) { c.Error("Invalid JSON"); }
                catch (InvalidOperationException) { c.Error("Invalid text encoding"); } // e.g. a lone surrogate "\ud800"
            }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        finally
        {
            c.Room?.Leave(c);
            c.Close();
        }
    }

    public void Handle(ClientConnection c, JsonElement msg)
    {
        if (!J2.TryString(msg, "t", out var t)) { c.Error("Missing 't'"); return; }
        var current = c.Room; // read once: another thread clears c.Room when the match ends
        switch (t)
        {
            case "hello":
                if (J2.TryString(msg, "name", out var name))
                {
                    name = name.Trim();
                    if (name.Length is < 1 or > 20) { c.Error("Name must be 1-20 characters"); break; }
                    c.Name = name;
                }
                c.Send(new { t = "welcome", id = c.Id, name = c.Name, server = ServerName, protocol = 1 });
                break;
            case "games":
                c.Send(new { t = "games", games = GameRegistry.All });
                break;
            case "ping":
                c.Send(new { t = "pong" });
                break;
            case "quick":
            {
                if (c.Room != null) { c.Error("Already in a room"); break; }
                if (!J2.TryString(msg, "game", out var gid) || GameRegistry.Find(gid) is not { } info) { c.Error("Unknown game"); break; }
                lock (_matchLock) // find-or-create must be atomic or simultaneous players land in separate rooms
                {
                    var room = _rooms.Values.FirstOrDefault(r => r.Info.Id == gid && r.IsOpen) ?? NewRoom(info);
                    if (!room.TryJoin(c)) { room = NewRoom(info); room.TryJoin(c); }
                }
                break;
            }
            case "create":
            {
                if (c.Room != null) { c.Error("Already in a room"); break; }
                if (!J2.TryString(msg, "game", out var gid) || GameRegistry.Find(gid) is not { } info) { c.Error("Unknown game"); break; }
                NewRoom(info).TryJoin(c);
                break;
            }
            case "join":
            {
                if (c.Room != null) { c.Error("Already in a room"); break; }
                if (!J2.TryString(msg, "room", out var rid) || !_rooms.TryGetValue(rid, out var room)) { c.Error("No such room"); break; }
                if (!room.TryJoin(c)) c.Error("Room not joinable");
                break;
            }
            case "start":
                if (current == null) c.Error("Not in a room"); else current.Start(c);
                break;
            case "leave":
                current?.Leave(c);
                c.Send(new { t = "left" });
                break;
            case "move":
                if (current == null) { c.Error("Not in a room"); break; }
                if (!msg.TryGetProperty("m", out var m)) { c.Error("Missing 'm'"); break; }
                current.HandleMove(c, m);
                break;
            case "chat":
                if (current != null && J2.TryString(msg, "text", out var text) && text.Length <= 200) current.Chat(c, text);
                break;
            case "leaderboard":
            {
                if (!J2.TryString(msg, "game", out var gid) || GameRegistry.Find(gid) == null) { c.Error("Unknown game"); break; }
                c.Send(new { t = "leaderboard", game = gid, rows = _store.Leaderboard(gid) });
                break;
            }
            default:
                c.Error($"Unknown message type '{t}'");
                break;
        }
    }

    private Room NewRoom(GameInfo info)
    {
        // prune finished rooms
        foreach (var kv in _rooms.Where(kv => kv.Value.Finished).ToList()) _rooms.TryRemove(kv.Key, out _);
        var id = "R" + Interlocked.Increment(ref _roomCounter);
        var room = new Room(id, info, _store, _lobbyWait);
        _rooms[id] = room;
        return room;
    }

    public void Dispose()
    {
        _cts.Cancel();
        _listener.Stop();
        _udp?.Dispose();
    }
}

internal static class J2
{
    public static bool TryString(JsonElement e, string name, out string v)
    {
        v = "";
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String)
        {
            v = p.GetString() ?? "";
            return true;
        }
        return false;
    }
}

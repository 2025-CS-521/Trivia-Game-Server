using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MultiArena.Tools;

/// <summary>
/// Simple AI opponent that speaks the same JSON-lines protocol as the Unity clients.
/// Plays: tictactoe, connect4, ludo, archery, pong, chess. Useful for load tests and for filling lobbies.
/// </summary>
public sealed class Bot
{
    private readonly string _host, _name, _game;
    private readonly int _port;
    private readonly Random _rng = new();
    private int _seat = -1;
    private int _lastPongDir = 99;
    private double _aimOffset;
    private int _ticks;

    public Bot(string host, int port, string name, string game)
    {
        _host = host; _port = port; _name = name; _game = game;
    }

    public async Task Run(CancellationToken ct, int games = 1)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(_host, _port, ct);
        tcp.NoDelay = true;
        var stream = tcp.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };

        void Send(object o) => writer.WriteLine(JsonSerializer.Serialize(o));
        Send(new { t = "hello", name = _name });
        Send(new { t = "quick", game = _game });
        Console.WriteLine($"[{_name}] connected, queued for {_game}");

        var played = 0;
        string? line;
        while (!ct.IsCancellationRequested && (line = await reader.ReadLineAsync(ct)) != null)
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            switch (root.GetProperty("t").GetString())
            {
                case "room":
                    _seat = root.GetProperty("seat").GetInt32();
                    break;
                case "forfeit":
                    Console.WriteLine($"[{_name}] opponent left");
                    return;
                case "aborted":
                    Console.WriteLine($"[{_name}] match aborted: {root.GetProperty("msg").GetString()}");
                    return;
                case "state":
                    var over = root.GetProperty("over").GetBoolean();
                    if (over)
                    {
                        var w = root.GetProperty("winner").GetInt32();
                        Console.WriteLine($"[{_name}] game over - {(w == _seat ? "I won" : w < 0 ? "draw" : "I lost")}");
                        if (++played >= games) return;
                        Send(new { t = "quick", game = _game });
                        break;
                    }
                    var move = ChooseMove(root);
                    if (move != null) Send(new { t = "move", m = move });
                    break;
                case "error":
                    Console.WriteLine($"[{_name}] server error: {root.GetProperty("msg").GetString()}");
                    break;
            }
        }
    }

    private object? ChooseMove(JsonElement state)
    {
        var turn = state.GetProperty("turn").GetInt32();
        var snap = state.GetProperty("snapshot");
        switch (_game)
        {
            case "tictactoe":
            {
                if (turn != _seat) return null;
                var empty = snap.GetProperty("board").EnumerateArray().Select((v, i) => (v, i)).Where(x => x.v.GetInt32() == -1).Select(x => x.i).ToList();
                return new { cell = empty[_rng.Next(empty.Count)] };
            }
            case "connect4":
            {
                if (turn != _seat) return null;
                var top = snap.GetProperty("board")[0].EnumerateArray().Select((v, i) => (v, i)).Where(x => x.v.GetInt32() == -1).Select(x => x.i).ToList();
                return new { col = top[_rng.Next(top.Count)] };
            }
            case "ludo":
            {
                if (turn != _seat) return null;
                if (snap.GetProperty("phase").GetString() == "roll") return new { type = "roll" };
                var legal = snap.GetProperty("legal").EnumerateArray().Select(x => x.GetInt32()).ToList();
                return new { type = "move", token = legal[_rng.Next(legal.Count)] };
            }
            case "archery":
            {
                if (turn != _seat) return null;
                var wind = snap.GetProperty("wind");
                // aim against the wind, with decent but imperfect steadiness
                return new { x = -wind.GetProperty("x").GetDouble(), y = -wind.GetProperty("y").GetDouble(), steady = 0.6 + _rng.NextDouble() * 0.4 };
            }
            case "chess":
            {
                if (turn != _seat) return null;
                var legal = snap.GetProperty("legal").EnumerateArray().Select(x => x.GetString()!).ToList();
                var mv = legal[_rng.Next(legal.Count)];
                return mv.Length == 5 ? new { from = mv[..2], to = mv.Substring(2, 2), promo = mv.Substring(4, 1) } : (object)new { from = mv[..2], to = mv.Substring(2, 2) };
            }
            case "pong":
            {
                var by = snap.GetProperty("ball").GetProperty("y").GetDouble();
                var py = snap.GetProperty("paddles")[_seat].GetDouble();
                if (_ticks++ % 25 == 0) _aimOffset = (_rng.NextDouble() * 2 - 1) * 70; // imperfect aim so matches end
                var target = by + _aimOffset;
                var dir = target < py - 8 ? -1 : target > py + 8 ? 1 : 0;
                if (dir == _lastPongDir) return null;
                _lastPongDir = dir;
                return new { dir };
            }
        }
        return null;
    }
}

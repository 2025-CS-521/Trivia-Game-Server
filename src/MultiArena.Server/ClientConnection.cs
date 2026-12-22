using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MultiArena.Server;

/// <summary>One connected player. Writes are serialised so rooms can broadcast from any thread.</summary>
public sealed class ClientConnection
{
    private static int _nextId;
    private readonly TcpClient _tcp;
    private readonly StreamWriter _writer;
    private readonly object _writeLock = new();

    public int Id { get; } = Interlocked.Increment(ref _nextId);
    public string Name { get; set; }
    public Room? Room { get; set; }
    public int Seat { get; set; } = -1;
    public bool Connected { get; private set; } = true;

    public ClientConnection(TcpClient tcp)
    {
        _tcp = tcp;
        _writer = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        Name = "player" + Id;
    }

    public StreamReader CreateReader() => new(_tcp.GetStream(), Encoding.UTF8);

    public void Send(object message)
    {
        if (!Connected) return;
        var line = JsonSerializer.Serialize(message, ArenaServer.JsonOpts);
        try
        {
            lock (_writeLock) _writer.WriteLine(line);
        }
        catch (Exception)
        {
            Close();
        }
    }

    public void Error(string msg) => Send(new { t = "error", msg });

    public void Close()
    {
        Connected = false;
        try { _tcp.Close(); } catch { /* ignore */ }
    }
}

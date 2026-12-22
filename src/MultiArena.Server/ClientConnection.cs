using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace MultiArena.Server;

/// <summary>
/// One connected player. <see cref="Send"/> only queues the message and never blocks, so rooms can broadcast while
/// holding their lock; a background task per client does the socket writes. A client that stops reading fills its
/// own queue and is dropped, without affecting anyone else.
/// </summary>
public sealed class ClientConnection
{
    private static int _nextId;
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly Channel<string> _outbox = Channel.CreateBounded<string>(new BoundedChannelOptions(MaxQueued) { SingleReader = true });

    /// <summary>Messages a client may fall behind by before it is disconnected.</summary>
    public const int MaxQueued = 1024;

    public int Id { get; } = Interlocked.Increment(ref _nextId);
    public string Name { get; set; }
    public Room? Room { get; set; }
    public int Seat { get; set; } = -1;
    public bool Connected { get; private set; } = true;

    public ClientConnection(TcpClient tcp)
    {
        _tcp = tcp;
        _stream = tcp.GetStream();
        Name = "player" + Id;
        EnableKeepAlive(tcp.Client);
        _ = Task.Run(WriteLoop);
    }

    public StreamReader CreateReader() => new(_stream, Encoding.UTF8);

    /// <summary>Lets the OS detect a peer that vanished without closing (Wi-Fi lost, cable pulled, laptop asleep) in about 20 s.</summary>
    private static void EnableKeepAlive(Socket s)
    {
        try
        {
            s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            s.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 10);
            s.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 3);
            s.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, 3);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { /* unsupported by this OS or already closed */ }
    }

    private async Task WriteLoop()
    {
        try
        {
            await foreach (var line in _outbox.Reader.ReadAllAsync())
                await _stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"));
        }
        catch (Exception)
        {
            Close();
        }
    }

    public void Send(object message)
    {
        if (!Connected) return;
        // Serialise now: the message may refer to game state that changes as soon as the caller releases its lock.
        var line = JsonSerializer.Serialize(message, ArenaServer.JsonOpts);
        if (!_outbox.Writer.TryWrite(line)) Close();
    }

    public void Error(string msg) => Send(new { t = "error", msg });

    public void Close()
    {
        Connected = false;
        _outbox.Writer.TryComplete();
        try { _tcp.Close(); } catch { /* ignore */ }
    }
}

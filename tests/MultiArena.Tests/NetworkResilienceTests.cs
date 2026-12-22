using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using MultiArena.Net;
using MultiArena.Server;

namespace MultiArena.Tests;

/// <summary>Raw protocol client with a background reader, so tests can also choose not to read.</summary>
internal sealed class RawClient : IDisposable
{
    public readonly TcpClient Tcp = new();
    private StreamReader _r = null!;
    private StreamWriter _w = null!;

    public static async Task<RawClient> Connect(int port, string name, int receiveBuffer = 0)
    {
        var c = new RawClient();
        if (receiveBuffer > 0) c.Tcp.ReceiveBufferSize = receiveBuffer;
        await c.Tcp.ConnectAsync("127.0.0.1", port);
        c._r = new StreamReader(c.Tcp.GetStream(), Encoding.UTF8);
        c._w = new StreamWriter(c.Tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        c.Send(new { t = "hello", name });
        await c.Expect("welcome");
        return c;
    }

    public void Send(object o) => _w.WriteLine(JsonSerializer.Serialize(o));
    public void SendRaw(string line) => _w.WriteLine(line);

    /// <summary>Next message of one of the given types; fails the test on timeout or a closed connection.</summary>
    public async Task<JsonElement> Expect(string types, int ms = 4000, Func<JsonElement, bool>? where = null)
    {
        using var cts = new CancellationTokenSource(ms);
        while (true)
        {
            string? line;
            try { line = await _r.ReadLineAsync(cts.Token); }
            catch (OperationCanceledException) { throw new TimeoutException($"no '{types}' message within {ms} ms"); }
            if (line == null) throw new IOException($"connection closed while waiting for '{types}'");
            var el = JsonDocument.Parse(line).RootElement.Clone();
            if (types.Split('|').Contains(el.GetProperty("t").GetString()) && (where == null || where(el))) return el;
        }
    }

    public void Dispose() => Tcp.Dispose();
}

public class OpponentLeavesTests
{
    [Fact]
    public async Task TwoPlayerLudo_RemainingPlayerWinsByForfeit()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await RawClient.Connect(server.Port, "stayer");
        var b = await RawClient.Connect(server.Port, "quitter");
        a.Send(new { t = "quick", game = "ludo" });
        await a.Expect("room");
        b.Send(new { t = "quick", game = "ludo" });
        await b.Expect("room");
        a.Send(new { t = "start" });
        await a.Expect("state");
        b.Dispose();
        var f = await a.Expect("forfeit");
        Assert.Equal("stayer", f.GetProperty("winner").GetString());
    }

    [Fact]
    public async Task ThreePlayerLudo_RemainingPlayersAreToldTheMatchIsAborted()
    {
        using var server = new ArenaServer(0);
        server.Start();
        var c = new List<RawClient>();
        for (var i = 0; i < 3; i++)
        {
            c.Add(await RawClient.Connect(server.Port, "p" + i));
            c[i].Send(new { t = "quick", game = "ludo" });
            await c[i].Expect("room");
        }
        c[0].Send(new { t = "start" });
        await c[0].Expect("state");
        c[2].Dispose();
        foreach (var x in c.Take(2))
        {
            var m = await x.Expect("aborted");
            Assert.Contains("p2", m.GetProperty("msg").GetString());
            x.Send(new { t = "quick", game = "solitaire" }); // released: can play again at once
            await x.Expect("state", 4000, s => s.GetProperty("game").GetString() == "solitaire");
            x.Dispose();
        }
    }
}

public class LobbyCountdownTests
{
    [Fact]
    public async Task CountdownRestartsWhenAPlayerLeavesAndAnotherJoins()
    {
        using var server = new ArenaServer(0, null, "t", TimeSpan.FromMilliseconds(300));
        server.Start();
        using var a = await RawClient.Connect(server.Port, "a");
        using var b = await RawClient.Connect(server.Port, "b");
        using var c = await RawClient.Connect(server.Port, "c");
        a.Send(new { t = "quick", game = "ludo" });
        await a.Expect("room");
        b.Send(new { t = "quick", game = "ludo" });
        await b.Expect("room");
        b.Send(new { t = "leave" });
        await b.Expect("left");
        await Task.Delay(700);
        c.Send(new { t = "quick", game = "ludo" });
        await c.Expect("state");
    }
}

public class ResultFileTests
{
    [Fact]
    public async Task LockedResultsFileDoesNotBreakTheMatch()
    {
        var path = Path.GetTempFileName();
        try
        {
            using var server = new ArenaServer(0, path);
            server.Start();
            using var a = await RawClient.Connect(server.Port, "a");
            using var b = await RawClient.Connect(server.Port, "b");
            a.Send(new { t = "quick", game = "tictactoe" });
            await a.Expect("room");
            b.Send(new { t = "quick", game = "tictactoe" });
            await b.Expect("state");
            using var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            foreach (var (who, cell) in new[] { (a, 0), (b, 3), (a, 1), (b, 4), (a, 2) })
            {
                who.Send(new { t = "move", m = new { cell } });
                if (cell != 2) await who.Expect("state", 4000, s => s.GetProperty("snapshot").GetProperty("board")[cell].GetInt32() >= 0);
            }
            await a.Expect("state", 4000, s => s.GetProperty("over").GetBoolean());
            await b.Expect("state", 4000, s => s.GetProperty("over").GetBoolean());
        }
        finally { File.Delete(path); }
    }
}

public class SlowClientTests
{
    [Fact]
    public async Task ClientThatStopsReadingCannotFreezeItsOpponent()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await RawClient.Connect(server.Port, "fast");
        using var b = await RawClient.Connect(server.Port, "frozen", receiveBuffer: 4096);
        a.Send(new { t = "quick", game = "connect4" });
        await a.Expect("room");
        b.Send(new { t = "quick", game = "connect4" });
        await a.Expect("state");
        // b never reads again. a keeps chatting and waits for its own echoes, so only b can fall behind.
        var text = new string('x', 200);
        for (var sent = 0; sent < 60_000; sent += 100)
        {
            for (var i = 0; i < 100; i++) a.Send(new { t = "chat", text });
            for (var i = 0; i < 100; i++)
            {
                var m = await a.Expect("chat|forfeit", 5000);
                if (m.GetProperty("t").GetString() == "forfeit") return; // b was dropped, a was told
            }
        }
        Assert.Fail("the client that stopped reading was never dropped");
    }
}

public class MalformedInputTests
{
    [Fact]
    public async Task BadUnicodeEscapeGetsAnErrorInsteadOfADisconnect()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await RawClient.Connect(server.Port, "a");
        a.SendRaw("{\"t\":\"hello\",\"name\":\"\\ud800\"}");
        await a.Expect("error");
        a.Send(new { t = "ping" });
        await a.Expect("pong");
    }
}

public class ArenaClientLifecycleTests
{
    private static async Task<List<JNode>> PumpFor(ArenaClient c, int ms, Func<List<JNode>, bool>? until = null)
    {
        var got = new List<JNode>();
        void On(JNode m) => got.Add(m);
        c.OnMessage += On;
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < end && (until == null || !until(got))) { c.Pump(); await Task.Delay(10); }
        c.OnMessage -= On;
        return got;
    }

    [Fact]
    public async Task SilentServerIsDetected()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var c = new ArenaClient { PingIntervalMs = 200, PingTimeoutMs = 600 };
        c.Connect("127.0.0.1", ((IPEndPoint)l.LocalEndpoint).Port);
        using var peer = await l.AcceptTcpClientAsync(); // accepted, then total silence: like a pulled cable
        var got = await PumpFor(c, 5000, g => g.Any(m => m["t"].Str == "_disconnected"));
        Assert.Contains(got, m => m["t"].Str == "_disconnected");
        c.Close(); l.Stop();
    }

    [Fact]
    public async Task IdleConnectionToAHealthyServerStaysOpen()
    {
        using var server = new ArenaServer(0);
        server.Start();
        var c = new ArenaClient { PingIntervalMs = 100, PingTimeoutMs = 600 };
        c.Connect("127.0.0.1", server.Port);
        var got = await PumpFor(c, 2000);
        await Task.Delay(1500); // the app is paused: no pings go out, which must not count as a lost connection
        got.AddRange(await PumpFor(c, 500));
        Assert.True(c.Connected);
        Assert.DoesNotContain(got, m => m["t"].Str == "_disconnected");
        c.Close();
    }

    [Fact]
    public async Task RefusedConnectionExplainsItself()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop(); // nothing listens here any more
        var c = new ArenaClient();
        c.Connect("127.0.0.1", port);
        var got = await PumpFor(c, 8000, g => g.Count > 0);
        Assert.Contains("no server is running", got.Single()["msg"].Str);
    }

    [Theory]
    [InlineData("192.168.1.20", "255.255.255.0", "192.168.1.255")]
    [InlineData("10.0.5.9", "255.255.0.0", "10.0.255.255")]
    [InlineData("172.20.10.2", "255.255.255.240", "172.20.10.15")]
    public void BroadcastAddressIsIpOrInvertedMask(string ip, string mask, string expected) =>
        Assert.Equal(expected, LanDiscovery.BroadcastOf(IPAddress.Parse(ip), IPAddress.Parse(mask)).ToString());

    [Fact]
    public async Task DisconnectIsReportedOnceAndTheSocketIsClosed()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var c = new ArenaClient();
        c.Connect("127.0.0.1", ((IPEndPoint)l.LocalEndpoint).Port);
        using var peer = await l.AcceptTcpClientAsync();
        var peerStream = peer.GetStream();
        peer.ReceiveTimeout = 2000;
        await PumpFor(c, 3000, g => g.Any(m => m["t"].Str == "_connected"));
        peer.Client.Shutdown(SocketShutdown.Send); // server says goodbye, but waits for our close
        var got = await PumpFor(c, 1500);
        Assert.Single(got, m => m["t"].Str == "_disconnected");
        Assert.False(c.Connected);
        // the client must close its end too: the peer then reads end-of-stream
        var buffer = new byte[256];
        while (peerStream.Read(buffer, 0, buffer.Length) > 0) { } // skip the heartbeat; a socket left open would time out here
        l.Stop();
    }

    [Fact]
    public async Task LanDiscoveryFindsTheServer()
    {
        int udp;
        using (var probe = new UdpClient(0)) udp = ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
        using var server = new ArenaServer(0, null, "disco");
        server.Start(udp);
        var d = new LanDiscovery();
        d.Start(udp, 1000);
        while (!d.Done) await Task.Delay(20);
        Assert.Contains(d.Results, r => r.Port == server.Port && r.Name == "disco");
    }
}

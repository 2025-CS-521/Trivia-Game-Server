using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using MultiArena.Server;

namespace MultiArena.Tests;

public class ServerIntegrationTests
{
    private sealed class TestClient : IDisposable
    {
        private readonly TcpClient _tcp = new();
        private StreamReader _r = null!;
        private StreamWriter _w = null!;

        public static async Task<TestClient> Connect(int port, string name)
        {
            var c = new TestClient();
            await c._tcp.ConnectAsync("127.0.0.1", port);
            var s = c._tcp.GetStream();
            c._r = new StreamReader(s, Encoding.UTF8);
            c._w = new StreamWriter(s, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            await c.Expect("welcome");
            c.Send($"{{\"t\":\"hello\",\"name\":\"{name}\"}}");
            await c.Expect("welcome");
            return c;
        }

        public void Send(string json) => _w.WriteLine(json);

        public async Task<JsonElement> Expect(string type, int timeoutMs = 5000)
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            while (true)
            {
                var line = await _r.ReadLineAsync(cts.Token);
                Assert.NotNull(line);
                var el = JsonDocument.Parse(line!).RootElement.Clone();
                if (el.GetProperty("t").GetString() == type) return el;
            }
        }

        public void Dispose() => _tcp.Dispose();
    }

    [Fact]
    public async Task TwoClientsPlayTicTacToeAndResultIsRecorded()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await TestClient.Connect(server.Port, "alice");
        using var b = await TestClient.Connect(server.Port, "bob");

        a.Send("{\"t\":\"quick\",\"game\":\"tictactoe\"}");
        var roomA = await a.Expect("room");
        Assert.Equal(0, roomA.GetProperty("seat").GetInt32());
        b.Send("{\"t\":\"quick\",\"game\":\"tictactoe\"}");
        var roomB = await b.Expect("room");
        Assert.Equal(1, roomB.GetProperty("seat").GetInt32());

        var first = await a.Expect("state");
        Assert.Equal(0, first.GetProperty("turn").GetInt32());

        JsonElement last = first;
        foreach (var (who, cell) in new[] { ("a", 0), ("b", 3), ("a", 1), ("b", 4), ("a", 2) })
        {
            (who == "a" ? a : b).Send($"{{\"t\":\"move\",\"m\":{{\"cell\":{cell}}}}}");
            last = await a.Expect("state"); // one broadcast per accepted move keeps the order deterministic
        }
        Assert.True(last.GetProperty("over").GetBoolean());
        Assert.Equal(0, last.GetProperty("winner").GetInt32());

        await Task.Delay(100);
        Assert.Equal(1, server.Store.Count);
        var lb = server.Store.Leaderboard("tictactoe");
        Assert.Equal("alice", lb[0].Name);
        Assert.Equal(1, lb[0].Wins);
    }

    [Fact]
    public async Task IllegalMoveGetsErrorAndUnknownMessageToo()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await TestClient.Connect(server.Port, "solo");
        a.Send("{\"t\":\"move\",\"m\":{}}");
        var err = await a.Expect("error");
        Assert.Equal("Not in a room", err.GetProperty("msg").GetString());
        a.Send("{\"t\":\"bogus\"}");
        await a.Expect("error");
        a.Send("not json");
        await a.Expect("error");
    }

    [Fact]
    public async Task GamesListIncludesAllGames()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await TestClient.Connect(server.Port, "x");
        a.Send("{\"t\":\"games\"}");
        var msg = await a.Expect("games");
        var ids = msg.GetProperty("games").EnumerateArray().Select(g => g.GetProperty("id").GetString()).ToList();
        Assert.Contains("ludo", ids);
        Assert.Contains("archery", ids);
        Assert.Contains("solitaire", ids);
        Assert.Contains("chess", ids);
        Assert.Equal(7, ids.Count);
    }

    [Fact]
    public async Task SolitaireStartsImmediatelyAsSinglePlayer()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await TestClient.Connect(server.Port, "patience");
        a.Send("{\"t\":\"create\",\"game\":\"solitaire\"}");
        var st = await a.Expect("state");
        Assert.Equal(52 - 28, st.GetProperty("snapshot").GetProperty("stock").GetInt32());
        a.Send("{\"t\":\"move\",\"m\":{\"type\":\"draw\"}}");
        var st2 = await a.Expect("state");
        Assert.Equal(1, st2.GetProperty("snapshot").GetProperty("waste").GetArrayLength());
    }

    [Fact]
    public async Task LeavingTwoPlayerGameForfeitsToOpponent()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await TestClient.Connect(server.Port, "stayer");
        var b = await TestClient.Connect(server.Port, "quitter");
        a.Send("{\"t\":\"quick\",\"game\":\"connect4\"}");
        b.Send("{\"t\":\"quick\",\"game\":\"connect4\"}");
        await b.Expect("state");
        b.Dispose();
        var f = await a.Expect("forfeit");
        Assert.Equal("stayer", f.GetProperty("winner").GetString());
        await Task.Delay(100);
        Assert.Equal("stayer", server.Store.Leaderboard("connect4")[0].Name);
    }

    [Fact]
    public async Task PongStreamsStateAtTickRate()
    {
        using var server = new ArenaServer(0);
        server.Start();
        using var a = await TestClient.Connect(server.Port, "p1");
        using var b = await TestClient.Connect(server.Port, "p2");
        a.Send("{\"t\":\"quick\",\"game\":\"pong\"}");
        b.Send("{\"t\":\"quick\",\"game\":\"pong\"}");
        var s1 = await a.Expect("state");
        var s2 = await a.Expect("state");
        var s3 = await a.Expect("state");
        Assert.Equal(-1, s3.GetProperty("turn").GetInt32());
        Assert.True(s3.GetProperty("snapshot").GetProperty("w").GetDouble() > 0);
    }
}

public class MatchmakingTests
{
    [Fact]
    public async Task SimultaneousQuickMatchesPairUp()
    {
        using var server = new ArenaServer(0);
        server.Start();
        for (var round = 0; round < 10; round++)
        {
            var clients = await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
            {
                var tcp = new System.Net.Sockets.TcpClient();
                await tcp.ConnectAsync("127.0.0.1", server.Port);
                return tcp;
            }));
            var writers = clients.Select(c => new StreamWriter(c.GetStream(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" }).ToArray();
            var readers = clients.Select(c => new StreamReader(c.GetStream(), Encoding.UTF8)).ToArray();
            await Task.WhenAll(writers.Select(w => w.WriteLineAsync("{\"t\":\"quick\",\"game\":\"tictactoe\"}")));
            // every client must receive a started game ('state') within the timeout
            foreach (var r in readers)
            {
                using var cts = new CancellationTokenSource(5000);
                string? line;
                do { line = await r.ReadLineAsync(cts.Token); } while (line != null && !line.Contains("\"t\":\"state\""));
                Assert.NotNull(line);
            }
            foreach (var c in clients) c.Dispose();
        }
    }
}

public class LobbyTests
{
    [Fact]
    public async Task VariableSizeGameAutoStartsAfterLobbyWait()
    {
        using var server = new ArenaServer(0, null, "t", TimeSpan.FromMilliseconds(200));
        server.Start();
        var tcps = new List<System.Net.Sockets.TcpClient>();
        var readers = new List<StreamReader>();
        for (var i = 0; i < 2; i++)
        {
            var tcp = new System.Net.Sockets.TcpClient();
            await tcp.ConnectAsync("127.0.0.1", server.Port);
            tcps.Add(tcp);
            readers.Add(new StreamReader(tcp.GetStream(), Encoding.UTF8));
            var w = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            w.WriteLine("{\"t\":\"quick\",\"game\":\"ludo\"}");
        }
        foreach (var r in readers)
        {
            using var cts = new CancellationTokenSource(5000);
            string? line;
            do { line = await r.ReadLineAsync(cts.Token); } while (line != null && !line.Contains("\"t\":\"state\""));
            Assert.NotNull(line);
        }
        foreach (var t in tcps) t.Dispose();
    }
}

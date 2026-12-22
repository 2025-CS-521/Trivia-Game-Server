using MultiArena.Net;
using MultiArena.Server;

namespace MultiArena.Tests;

public class MiniJsonTests
{
    [Fact]
    public void ParsesNestedValuesAndEscapes()
    {
        var n = JNode.Parse("{\"t\":\"state\",\"turn\":-1,\"over\":false,\"snapshot\":{\"board\":[[-1,0],[1,-1]],\"x\":0.25,\"name\":\"a\\\"b\\u00e9\\n\",\"e\":1e2},\"nothing\":null}");
        Assert.Equal("state", n["t"].Str);
        Assert.Equal(-1, n["turn"].Int);
        Assert.False(n["over"].Bool);
        Assert.Equal(1, n["snapshot"]["board"][1][0].Int);
        Assert.Equal(0.25, n["snapshot"]["x"].Dbl);
        Assert.Equal("a\"bé\n", n["snapshot"]["name"].Str);
        Assert.Equal(100, n["snapshot"]["e"].Int);
        Assert.Equal(2, n["snapshot"]["board"].Count);
    }

    [Fact]
    public void MissingAndMalformedAreNullSafe()
    {
        var n = JNode.Parse("{\"a\":1}");
        Assert.True(n["missing"]["deep"][3].IsNull);
        Assert.Equal(0, n["missing"]["deep"][3].Int);
        Assert.True(JNode.Parse("{bad").IsNull);
        Assert.True(JNode.Parse("[1,2").IsNull);
        Assert.True(JNode.Parse("{\"a\":1} x").IsNull);
        Assert.True(JNode.Parse("").IsNull);
    }

    [Fact]
    public void WriterRoundTrips()
    {
        var s = JsonOut.Write(JsonOut.Obj("t", "move", "m", JsonOut.Obj("x", 0.5f, "y", -1, "ok", true, "l", new List<object> { 1, "a\"" })));
        var back = JNode.Parse(s);
        Assert.Equal("move", back["t"].Str);
        Assert.Equal(0.5, back["m"]["x"].Dbl);
        Assert.True(back["m"]["ok"].Bool);
        Assert.Equal("a\"", back["m"]["l"][1].Str);
    }
}

public class UnityClientTests
{
    private static async Task WaitFor(Func<bool> cond, ArenaClient pump, ArenaClient? other = null, int ms = 5000)
    {
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (!cond() && DateTime.UtcNow < end)
        {
            pump.Pump();
            other?.Pump();
            await Task.Delay(10);
        }
        Assert.True(cond());
    }

    [Fact]
    public async Task ClientConnectsListsGamesAndFindsServerOverUdp()
    {
        using var server = new ArenaServer(0, null, "unit");
        server.Start(udpPort: 0);
        var c = new ArenaClient();
        var types = new List<string>();
        c.OnMessage += m => types.Add(m["t"].Str);
        c.Connect("127.0.0.1", server.Port);
        await WaitFor(() => types.Contains("_connected"), c);
        c.Send("t", "hello", "name", "unity");
        c.Send("t", "games");
        await WaitFor(() => types.Contains("games"), c);
        Assert.Equal("unity", c.MyName);
        c.Close();
    }

    [Fact]
    public async Task TwoUnityClientsPlayTicTacToe()
    {
        using var server = new ArenaServer(0);
        server.Start();
        var clients = new[] { new ArenaClient(), new ArenaClient() };
        var seats = new[] { -1, -1 };
        var last = new JNode[2] { JNode.Null, JNode.Null };
        for (var i = 0; i < 2; i++)
        {
            var idx = i;
            clients[i].OnMessage += m =>
            {
                if (m["t"].Str == "room") seats[idx] = m["seat"].Int;
                if (m["t"].Str == "state") last[idx] = m;
            };
            clients[i].Connect("127.0.0.1", server.Port);
            await WaitFor(() => clients[idx].Connected, clients[idx]);
            clients[i].Send("t", "hello", "name", "u" + i);
            clients[i].Send("t", "quick", "game", "tictactoe");
        }
        await WaitFor(() => !last[0].IsNull && !last[1].IsNull, clients[0], clients[1]);
        foreach (var c in clients) c.Pump();

        var cells = new[] { 0, 3, 1, 4, 2 };
        for (var n = 0; n < cells.Length; n++)
        {
            var mover = n % 2;
            var seatClient = Array.IndexOf(seats, mover);
            clients[seatClient].Send("t", "move", "m", JsonOut.Obj("cell", cells[n]));
            await WaitFor(() => { clients[0].Pump(); clients[1].Pump(); return last[0]["snapshot"]["board"][cells[n]].Int == mover; }, clients[1], clients[0]);
        }
        await WaitFor(() => last[0]["over"].Bool, clients[0], clients[1]);
        Assert.Equal(0, last[0]["winner"].Int);
        foreach (var c in clients) c.Close();
    }
}

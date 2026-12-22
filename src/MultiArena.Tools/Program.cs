using MultiArena.Tools;

// MultiArena.Tools discover [--udp 7778]
// MultiArena.Tools bot --game tictactoe [--host 127.0.0.1] [--port 7777] [--name Bot] [--count 1] [--games 1]
string Arg(string key, string def)
{
    var i = Array.IndexOf(args, key);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : def;
}

if (args.Length == 0)
{
    Console.WriteLine("Usage:\n  discover [--udp 7778]\n  bot --game <tictactoe|connect4|ludo|archery|pong|chess> [--host H] [--port P] [--name N] [--count N] [--games N]");
    return 1;
}

switch (args[0])
{
    case "discover":
    {
        var found = await Discovery.FindServers(int.Parse(Arg("--udp", "7778")), TimeSpan.FromSeconds(2));
        if (found.Count == 0) Console.WriteLine("No servers found.");
        foreach (var (addr, port, name) in found) Console.WriteLine($"{name} at {addr}:{port}");
        return found.Count > 0 ? 0 : 2;
    }
    case "bot":
    {
        var game = Arg("--game", "tictactoe");
        var host = Arg("--host", "127.0.0.1");
        var port = int.Parse(Arg("--port", "7777"));
        var baseName = Arg("--name", "Bot");
        var count = int.Parse(Arg("--count", "1"));
        var games = int.Parse(Arg("--games", "1"));
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
        var tasks = Enumerable.Range(1, count).Select(i => new Bot(host, port, count == 1 ? baseName : $"{baseName}{i}", game).Run(cts.Token, games));
        await Task.WhenAll(tasks);
        return 0;
    }
    default:
        Console.WriteLine($"Unknown command {args[0]}");
        return 1;
}

using MultiArena.Server;

// Usage: MultiArena.Server [--port 7777] [--udp 7778] [--results results.jsonl] [--name MultiArena] [--lobby-seconds 8]
string Arg(string key, string def)
{
    var i = Array.IndexOf(args, key);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : def;
}

var port = int.Parse(Arg("--port", "7777"));
var udp = int.Parse(Arg("--udp", "7778"));
var results = Arg("--results", "results.jsonl");
var name = Arg("--name", "MultiArena");
var lobby = double.Parse(Arg("--lobby-seconds", "8"));

using var server = new ArenaServer(port, results, name, TimeSpan.FromSeconds(lobby));
server.Start(udp);
Console.WriteLine($"MultiArena server '{name}' listening on TCP {server.Port}, UDP discovery {udp}. Results -> {results}");
Console.WriteLine("Press Ctrl+C to stop.");

var done = new ManualResetEventSlim();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; done.Set(); };
done.Wait();

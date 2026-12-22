using System.Net.NetworkInformation;
using System.Net.Sockets;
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
try
{
    server.Start(udp);
}
catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
{
    Console.Error.WriteLine($"Cannot listen on TCP port {port}: it is already in use (is another server still running?) or reserved.");
    Console.Error.WriteLine($"Close the other program, or choose another port: --port {port + 1}");
    return 1;
}
Console.WriteLine($"MultiArena server '{name}' listening on TCP {server.Port}, UDP discovery {udp}. Results -> {results}");
Console.WriteLine($"  This computer:            127.0.0.1  port {server.Port}");
foreach (var address in LanAddresses())
    Console.WriteLine($"  Other devices on the LAN: {address}  port {server.Port}");
Console.WriteLine("If other devices cannot connect, allow this program through the firewall (docs/02-solutions.md, Solution 2).");
Console.WriteLine("Press Ctrl+C to stop.");

var done = new ManualResetEventSlim();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; done.Set(); };
done.Wait();
return 0;

static IEnumerable<string> LanAddresses() =>
    from nic in NetworkInterface.GetAllNetworkInterfaces()
    where nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback
    from a in nic.GetIPProperties().UnicastAddresses
    where a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.")
    select a.Address.ToString();

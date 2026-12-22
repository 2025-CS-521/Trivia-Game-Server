using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MultiArena.Tools;

/// <summary>UDP LAN discovery: broadcasts MULTIARENA_DISCOVER and prints every reply.</summary>
public static class Discovery
{
    public const string Message = "MULTIARENA_DISCOVER";

    public static async Task<List<(IPAddress Address, int Port, string Name)>> FindServers(int udpPort, TimeSpan wait, bool includeLoopback = true)
    {
        var found = new List<(IPAddress, int, string)>();
        using var udp = new UdpClient(0) { EnableBroadcast = true };
        var payload = Encoding.UTF8.GetBytes(Message);
        await udp.SendAsync(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, udpPort));
        if (includeLoopback) await udp.SendAsync(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, udpPort));

        using var cts = new CancellationTokenSource(wait);
        try
        {
            while (true)
            {
                var r = await udp.ReceiveAsync(cts.Token);
                var parts = Encoding.UTF8.GetString(r.Buffer).Split('|');
                if (parts.Length == 3 && parts[0] == "MULTIARENA_HERE" && int.TryParse(parts[1], out var port)
                    && !found.Any(f => f.Item1.Equals(r.RemoteEndPoint.Address) && f.Item2 == port))
                    found.Add((r.RemoteEndPoint.Address, port, parts[2]));
            }
        }
        catch (OperationCanceledException) { }
        return found;
    }
}

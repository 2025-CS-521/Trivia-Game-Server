using MultiArena.Net;

namespace MultiArena.Tools;

/// <summary>Command-line front end for the Unity client's LAN discovery, so both search in exactly the same way.</summary>
public static class Discovery
{
    public static async Task<List<ServerEntry>> FindServers(int udpPort, TimeSpan wait)
    {
        var search = new LanDiscovery();
        search.Start(udpPort, (int)wait.TotalMilliseconds);
        while (!search.Done) await Task.Delay(50);
        return search.Results;
    }
}

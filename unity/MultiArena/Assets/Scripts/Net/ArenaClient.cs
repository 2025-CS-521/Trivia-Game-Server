using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MultiArena.Net
{
    /// <summary>
    /// TCP JSON-lines client (docs/protocol.md). Sockets run on background threads; messages are queued and
    /// delivered on the Unity main thread when <see cref="Pump"/> is called from Update().
    /// Synthetic messages: {"t":"_connected"} and {"t":"_disconnected","msg":"..."} (at most once per connection).
    /// Pump also sends a heartbeat, so a server that vanishes without closing the connection is noticed.
    /// </summary>
    public sealed class ArenaClient
    {
        /// <summary>Everything belonging to one connection attempt, so a late event from an old one cannot affect a new one.</summary>
        private sealed class Link
        {
            public readonly TcpClient Tcp = new TcpClient { NoDelay = true, SendTimeout = 5000 };
            public readonly object WriteLock = new object();
            public StreamWriter Writer;
            public long LastReceived;                 // Stopwatch ticks, written by the reader thread
            public long LastPing, UnansweredPing;     // main thread only; 0 = none
        }

        private readonly ConcurrentQueue<string> _inbox = new ConcurrentQueue<string>();
        private readonly object _gate = new object(); // guards _link and Connected; never held during network I/O
        private Link _link;
        private volatile bool _connected;

        /// <summary>How often a ping is sent, and how long one may stay unanswered before the connection counts as lost.</summary>
        public int PingIntervalMs = 3000, PingTimeoutMs = 8000;

        public bool Connected => _connected;
        public int MyId { get; private set; }
        public string MyName { get; private set; } = "";

        public event Action<JNode> OnMessage;

        public void Connect(string host, int port)
        {
            Close();
            var link = new Link();
            lock (_gate) _link = link;
            var t = new Thread(() => Run(link, host, port)) { IsBackground = true, Name = "ArenaClient" };
            t.Start();
        }

        private void Run(Link link, string host, int port)
        {
            try
            {
                var connect = link.Tcp.BeginConnect(host, port, null, null);
                if (!connect.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(5))) throw new SocketException((int)SocketError.TimedOut);
                link.Tcp.EndConnect(connect);
                var stream = link.Tcp.GetStream();
                link.Writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                lock (_gate)
                {
                    if (_link != link) return;
                    _connected = true;
                    _inbox.Enqueue("{\"t\":\"_connected\"}");
                }
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        Interlocked.Exchange(ref link.LastReceived, Stopwatch.GetTimestamp());
                        lock (_gate)
                        {
                            if (_link != link) return;
                            if (line.Length > 0) _inbox.Enqueue(line);
                        }
                    }
                }
                Lost(link, "The server closed the connection");
            }
            catch (Exception e)
            {
                Lost(link, Explain(e));
            }
            finally
            {
                CloseSocket(link);
            }
        }

        /// <summary>Reports a lost connection exactly once, whichever thread notices first. Ignored for replaced connections.</summary>
        private void Lost(Link link, string why)
        {
            lock (_gate)
            {
                if (_link != link) return;
                _link = null;
                _connected = false;
                _inbox.Enqueue(JsonOut.Write(JsonOut.Obj("t", "_disconnected", "msg", why)));
            }
            CloseSocket(link);
        }

        private static void CloseSocket(Link link)
        {
            try { link.Tcp.Close(); } catch { /* already closed */ }
        }

        /// <summary>Turns a socket error into something a player can act on.</summary>
        public static string Explain(Exception e)
        {
            var s = e as SocketException ?? e.InnerException as SocketException;
            if (s == null) return e.Message;
            switch (s.SocketErrorCode)
            {
                case SocketError.ConnectionRefused: return "no server is running at that address and port";
                case SocketError.TimedOut: return "no answer. Check the address and the host's firewall";
                case SocketError.HostNotFound:
                case SocketError.NoData: return "that server name does not exist";
                case SocketError.NetworkUnreachable:
                case SocketError.HostUnreachable: return "that address is not reachable. Same network?";
                case SocketError.ConnectionReset:
                case SocketError.ConnectionAborted: return "the connection was interrupted";
                default: return s.Message;
            }
        }

        public void Send(Dictionary<string, object> msg)
        {
            var link = _link;
            if (!_connected || link == null) return;
            var line = JsonOut.Write(msg);
            try
            {
                lock (link.WriteLock) link.Writer.WriteLine(line);
            }
            catch (Exception e)
            {
                Lost(link, Explain(e));
            }
        }

        public void Send(params object[] keyValues) => Send(JsonOut.Obj(keyValues));

        /// <summary>Call from Update(): keeps the heartbeat going and delivers queued messages on the calling (main) thread.</summary>
        public void Pump()
        {
            Heartbeat();
            var guard = 0;
            while (guard++ < 200 && _inbox.TryDequeue(out var line))
            {
                var node = JNode.Parse(line);
                if (node.IsNull) continue;
                var t = node["t"].Str;
                if (t == "pong") continue; // only the heartbeat needs it
                if (t == "welcome") { MyId = node["id"].Int; MyName = node["name"].Str; }
                OnMessage?.Invoke(node);
            }
        }

        /// <summary>
        /// Counts from an unanswered ping, not from the last message: if the app itself was paused no ping went out,
        /// so silence is normal and must not look like a lost connection.
        /// </summary>
        private void Heartbeat()
        {
            var link = _link;
            if (!_connected || link == null) return;
            var now = Stopwatch.GetTimestamp();
            if (link.UnansweredPing != 0)
            {
                if (Interlocked.Read(ref link.LastReceived) >= link.UnansweredPing) link.UnansweredPing = 0;
                else if (now - link.UnansweredPing > PingTimeoutMs * Stopwatch.Frequency / 1000)
                {
                    Lost(link, "the server stopped responding");
                    return;
                }
            }
            if (link.UnansweredPing == 0 && now - link.LastPing >= PingIntervalMs * Stopwatch.Frequency / 1000)
            {
                link.LastPing = link.UnansweredPing = now;
                Send("t", "ping");
            }
        }

        public void Close()
        {
            Link old;
            lock (_gate)
            {
                old = _link;
                _link = null;
                _connected = false;
                while (_inbox.TryDequeue(out _)) { }
            }
            if (old != null) CloseSocket(old);
        }
    }

    public sealed class ServerEntry
    {
        public string Address;
        public int Port;
        public string Name;
    }

    /// <summary>
    /// UDP LAN discovery: broadcasts MULTIARENA_DISCOVER on every network adapter, collects MULTIARENA_HERE|port|name replies.
    /// </summary>
    public sealed class LanDiscovery
    {
        private readonly List<ServerEntry> _found = new List<ServerEntry>();
        public bool Done { get; private set; }

        public List<ServerEntry> Results
        {
            get
            {
                lock (_found)
                {
                    // a server on this PC answers on 127.0.0.1 and on its LAN address: list it once, by the address others can use
                    return _found.FindAll(f => f.Address != "127.0.0.1" ||
                        !_found.Exists(o => o.Address != f.Address && o.Port == f.Port && o.Name == f.Name && LocalAddresses().Contains(o.Address)));
                }
            }
        }

        private static List<UnicastIPAddressInformation> LocalIPv4()
        {
            var list = new List<UnicastIPAddressInformation>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in nic.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork) list.Add(a);
                }
            }
            catch (Exception) { /* not available on every platform: the global broadcast still works */ }
            return list;
        }

        private static List<string> LocalAddresses() => LocalIPv4().ConvertAll(a => a.Address.ToString());

        /// <summary>Broadcast address of a subnet: every host bit set, i.e. ip OR (NOT mask).</summary>
        public static IPAddress BroadcastOf(IPAddress ip, IPAddress mask)
        {
            var b = ip.GetAddressBytes();
            var m = mask.GetAddressBytes();
            for (var i = 0; i < b.Length; i++) b[i] = (byte)(b[i] | ~m[i]);
            return new IPAddress(b);
        }

        private static List<IPAddress> Targets()
        {
            var targets = new List<IPAddress> { IPAddress.Loopback, IPAddress.Broadcast };
            foreach (var a in LocalIPv4())
            {
                if (a.IPv4Mask == null || a.IPv4Mask.Equals(IPAddress.Any)) continue;
                var b = BroadcastOf(a.Address, a.IPv4Mask);
                if (!targets.Contains(b)) targets.Add(b);
            }
            return targets;
        }

        public void Start(int udpPort = 7778, int waitMs = 1500)
        {
            Done = false;
            lock (_found) _found.Clear();
            var t = new Thread(() => Run(udpPort, waitMs)) { IsBackground = true };
            t.Start();
        }

        private void Run(int udpPort, int waitMs)
        {
            try
            {
                using (var udp = new UdpClient(0) { EnableBroadcast = true })
                {
                    udp.Client.ReceiveTimeout = 300;
                    var payload = Encoding.UTF8.GetBytes("MULTIARENA_DISCOVER");
                    foreach (var target in Targets())
                    {
                        try { udp.Send(payload, payload.Length, new IPEndPoint(target, udpPort)); }
                        catch (SocketException) { /* this adapter cannot broadcast: try the others */ }
                    }
                    var end = DateTime.UtcNow.AddMilliseconds(waitMs);
                    while (DateTime.UtcNow < end)
                    {
                        try
                        {
                            IPEndPoint from = null;
                            var data = udp.Receive(ref from);
                            var parts = Encoding.UTF8.GetString(data).Split('|');
                            if (parts.Length == 3 && parts[0] == "MULTIARENA_HERE" && int.TryParse(parts[1], out var port))
                                lock (_found)
                                    if (!_found.Exists(f => f.Address == from.Address.ToString() && f.Port == port))
                                        _found.Add(new ServerEntry { Address = from.Address.ToString(), Port = port, Name = parts[2] });
                        }
                        catch (SocketException) { /* timeout, keep waiting */ }
                    }
                }
            }
            catch (Exception) { /* discovery is best-effort */ }
            finally { Done = true; }
        }
    }
}

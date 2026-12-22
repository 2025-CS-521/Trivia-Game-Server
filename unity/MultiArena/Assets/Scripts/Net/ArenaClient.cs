using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MultiArena.Net
{
    /// <summary>
    /// TCP JSON-lines client (docs/protocol.md). Sockets run on background threads; messages are queued and
    /// delivered on the Unity main thread when <see cref="Pump"/> is called from Update().
    /// Synthetic messages: {"t":"_connected"} and {"t":"_disconnected","msg":"..."}.
    /// </summary>
    public sealed class ArenaClient
    {
        private readonly ConcurrentQueue<string> _inbox = new ConcurrentQueue<string>();
        private readonly object _writeLock = new object();
        private TcpClient _tcp;
        private StreamWriter _writer;
        private int _generation;

        public bool Connected { get; private set; }
        public int MyId { get; private set; }
        public string MyName { get; private set; } = "";

        public event Action<JNode> OnMessage;

        public void Connect(string host, int port)
        {
            Close();
            var gen = Interlocked.Increment(ref _generation);
            var t = new Thread(() => Run(host, port, gen)) { IsBackground = true, Name = "ArenaClient" };
            t.Start();
        }

        private void Run(string host, int port, int gen)
        {
            TcpClient tcp = null;
            try
            {
                tcp = new TcpClient { NoDelay = true };
                var connect = tcp.BeginConnect(host, port, null, null);
                if (!connect.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(5))) throw new IOException("Connection timed out");
                tcp.EndConnect(connect);
                var stream = tcp.GetStream();
                lock (_writeLock)
                {
                    if (gen != _generation) { tcp.Close(); return; }
                    _tcp = tcp;
                    _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                    Connected = true;
                }
                _inbox.Enqueue("{\"t\":\"_connected\"}");
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        if (line.Length > 0 && gen == _generation) _inbox.Enqueue(line);
                }
                if (gen == _generation) Disconnected("Server closed the connection");
            }
            catch (Exception e)
            {
                if (gen == _generation) Disconnected(e.Message);
            }
            finally
            {
                if (gen != _generation) { try { tcp?.Close(); } catch { /* ignore */ } }
            }
        }

        private void Disconnected(string why)
        {
            Connected = false;
            _inbox.Enqueue(JsonOut.Write(JsonOut.Obj("t", "_disconnected", "msg", why)));
        }

        public void Send(Dictionary<string, object> msg)
        {
            if (!Connected) return;
            var line = JsonOut.Write(msg);
            try
            {
                lock (_writeLock) _writer?.WriteLine(line);
            }
            catch (Exception e)
            {
                Disconnected(e.Message);
            }
        }

        public void Send(params object[] keyValues) => Send(JsonOut.Obj(keyValues));

        /// <summary>Call from Update(): delivers queued messages on the calling (main) thread.</summary>
        public void Pump()
        {
            var guard = 0;
            while (guard++ < 200 && _inbox.TryDequeue(out var line))
            {
                var node = JNode.Parse(line);
                if (node.IsNull) continue;
                if (node["t"].Str == "welcome") { MyId = node["id"].Int; MyName = node["name"].Str; }
                OnMessage?.Invoke(node);
            }
        }

        public void Close()
        {
            Interlocked.Increment(ref _generation);
            Connected = false;
            lock (_writeLock)
            {
                try { _tcp?.Close(); } catch { /* ignore */ }
                _tcp = null;
                _writer = null;
            }
            while (_inbox.TryDequeue(out _)) { }
        }
    }

    public sealed class ServerEntry
    {
        public string Address;
        public int Port;
        public string Name;
    }

    /// <summary>UDP LAN discovery: broadcasts MULTIARENA_DISCOVER, collects MULTIARENA_HERE|port|name replies.</summary>
    public sealed class LanDiscovery
    {
        private readonly List<ServerEntry> _found = new List<ServerEntry>();
        public bool Done { get; private set; }

        public List<ServerEntry> Results
        {
            get { lock (_found) return new List<ServerEntry>(_found); }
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
                    udp.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, udpPort));
                    udp.Send(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, udpPort));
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

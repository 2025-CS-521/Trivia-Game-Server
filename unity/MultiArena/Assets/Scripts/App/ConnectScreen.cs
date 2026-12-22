using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.App
{
    public sealed class ConnectScreen : ScreenBase
    {
        private readonly string _initialStatus;
        private InputField _name, _host, _port;
        private Text _status;
        private RectTransform _serverList;
        private readonly LanDiscovery _discovery = new LanDiscovery();
        private bool _scanning, _listed;
        private string _wantedName = "";

        public ConnectScreen(string status = "") { _initialStatus = status; }

        private float _dots;
        private bool _connecting;
        private string _statusBase = "";

        public override void Build()
        {
            // logo: four coloured pawns
            for (var i = 0; i < 4; i++)
            {
                var d = Ui.Dot(Root, Ui.Seat[i], 26);
                Ui.At(d.Rt(), new Vector2(-69 + i * 46, 272), new Vector2(26, 26));
            }
            var title = Ui.Label(Root, "MULTIARENA", 56, Ui.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.At(title.Rt(), new Vector2(0, 215), new Vector2(700, 70));
            var sub = Ui.Label(Root, "Play competitive games with friends, on your LAN or online", 22, Ui.Muted);
            Ui.At(sub.Rt(), new Vector2(0, 168), new Vector2(800, 34));

            var card = Ui.Card(Root, "Card", Ui.Panel);
            Ui.At(card.Rt(), new Vector2(0, -50), new Vector2(560, 400));

            Field(card.transform, "YOUR NAME", PlayerPrefs.GetString("name", App.PlayerName), 142, 520, out _name);
            Field(card.transform, "SERVER ADDRESS", PlayerPrefs.GetString("host", "127.0.0.1"), 62, 360, out _host, -80);
            var pl = Ui.Label(card.transform, "PORT", 15, Ui.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.At(pl.Rt(), new Vector2(187, 90), new Vector2(140, 22));
            _port = Ui.Input(card.transform, PlayerPrefs.GetString("port", "7777"), "Port");
            Ui.At(_port.Rt(), new Vector2(187, 62), new Vector2(140, 48));

            var connect = Ui.Btn(card.transform, "Connect", Ui.Good, OnConnect, 26);
            Ui.At(connect.Rt(), new Vector2(0, -22), new Vector2(520, 56));
            var find = Ui.Btn(card.transform, "Find servers on LAN", Ui.PanelLight, OnScan, 20);
            Ui.At(find.Rt(), new Vector2(0, -88), new Vector2(520, 46));

            _status = Ui.Label(card.transform, _initialStatus, 19, _initialStatus.Length > 0 ? Ui.Bad : Ui.Muted);
            Ui.At(_status.Rt(), new Vector2(0, -145), new Vector2(520, 30));

            _serverList = Ui.NewRect(Root, "Servers");
            Ui.At(_serverList, new Vector2(0, -290), new Vector2(900, 46));
            var h = _serverList.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.childAlignment = TextAnchor.UpperCenter;
        }

        private void Field(Transform parent, string label, string value, float y, float width, out InputField field, float x = 0f)
        {
            var l = Ui.Label(parent, label, 15, Ui.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.At(l.Rt(), new Vector2(x, y + 28), new Vector2(width, 22));
            field = Ui.Input(parent, value, label);
            Ui.At(field.Rt(), new Vector2(x, y), new Vector2(width, 48));
        }

        private void OnConnect()
        {
            var name = _name.text.Trim();
            if (name.Length < 1 || name.Length > 20) { Fail("Name must be 1-20 characters"); return; }
            if (!int.TryParse(_port.text, out var port) || port < 1 || port > 65535) { Fail("Port must be 1-65535"); return; }
            var host = _host.text.Trim();
            if (host.Length == 0) { Fail("Enter a server address"); return; }
            _wantedName = name;
            PlayerPrefs.SetString("name", name);
            PlayerPrefs.SetString("host", host);
            PlayerPrefs.SetString("port", port.ToString());
            App.PlayerName = name;
            _status.color = Ui.Muted;
            _connecting = true;
            _statusBase = "Connecting to " + host + ":" + port;
            _status.text = _statusBase;
            App.Net.Connect(host, port);
        }

        private void Fail(string msg)
        {
            _connecting = false;
            _status.color = Ui.Bad;
            _status.text = msg;
        }

        private void OnScan()
        {
            if (_scanning) return;
            _scanning = true;
            _listed = false;
            Ui.Clear(_serverList);
            _status.color = Ui.Muted;
            _status.text = "Searching the local network...";
            _discovery.Start();
        }

        public override void Update(float dt)
        {
            if (_connecting)
            {
                _dots += dt * 3f;
                _status.text = _statusBase + new string('.', 1 + (int)_dots % 3);
            }
            if (_scanning && _discovery.Done && !_listed)
            {
                _listed = true;
                _scanning = false;
                var found = _discovery.Results;
                _status.text = found.Count == 0 ? "No servers found. Enter the address manually." : "Pick a server:";
                foreach (var s in found)
                {
                    var entry = s;
                    var b = Ui.Btn(_serverList, entry.Name + "  " + entry.Address + ":" + entry.Port, Ui.PanelLight, () =>
                    {
                        _host.text = entry.Address;
                        _port.text = entry.Port.ToString();
                    }, 20);
                    b.gameObject.AddComponent<LayoutElement>().preferredWidth = 280;
                }
            }
        }

        public override void OnMessage(JNode msg)
        {
            switch (msg["t"].Str)
            {
                case "_connected":
                    App.Net.Send("t", "hello", "name", _wantedName);
                    break;
                case "welcome":
                    if (msg["name"].Str == _wantedName) App.Show(new LobbyScreen());
                    break;
                case "error":
                    Fail(msg["msg"].Str);
                    App.Net.Close();
                    break;
                case "_disconnected":
                    Fail("Could not connect: " + msg["msg"].Str);
                    break;
            }
        }
    }
}

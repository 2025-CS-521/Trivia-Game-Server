using System.Collections.Generic;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.App
{
    public sealed class LobbyScreen : ScreenBase
    {
        private const float CardW = 284f, CardH = 186f, Gap = 14f;

        private RectTransform _grid, _overlay, _boardList;
        private Text _boardTitle, _boardEmpty;
        private int _cards;
        private float _clock;
        private readonly List<Text> _dotLabels = new List<Text>();
        private string _waitBase = "";

        public override void Build()
        {
            // header bar
            var header = Ui.Card(Root, "Header", Ui.Panel);
            Ui.Anchored(header.Rt(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -84), new Vector2(-24, -16));
            for (var i = 0; i < 4; i++)
            {
                var d = Ui.Dot(header.transform, Ui.Seat[i], 16);
                Ui.At(d.Rt(), new Vector2(0, 0), new Vector2(16, 16));
                d.Rt().anchorMin = d.Rt().anchorMax = new Vector2(0, 0.5f);
                d.Rt().anchoredPosition = new Vector2(30 + i * 22, 0);
            }
            var title = Ui.Label(header.transform, "MULTIARENA", 28, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Anchored(title.Rt(), Vector2.zero, new Vector2(0.5f, 1), new Vector2(124, 0), Vector2.zero);

            var chip = Ui.Pill(header.transform, "Player", Ui.PanelLight);
            Ui.Anchored(chip.Rt(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-440, -22), new Vector2(-170, 22));
            var online = Ui.Dot(chip.transform, Ui.Good, 12);
            online.Rt().anchorMin = online.Rt().anchorMax = new Vector2(0, 0.5f);
            online.Rt().anchoredPosition = new Vector2(20, 0);
            var who = Ui.Label(chip.transform, App.PlayerName, 20, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Anchored(who.Rt(), Vector2.zero, Vector2.one, new Vector2(38, 0), new Vector2(-12, 0));

            var quit = Ui.Btn(header.transform, "Disconnect", Ui.PanelLight, () => { App.Net.Close(); App.Show(new ConnectScreen()); }, 19);
            Ui.Anchored(quit.Rt(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-155, -22), new Vector2(-14, 22));

            // game grid (left) and leaderboard (right)
            _grid = Ui.NewRect(Root, "Grid");
            Ui.Anchored(_grid, Vector2.zero, Vector2.one, new Vector2(24, 20), new Vector2(-24 - 330 - 18, -104));

            var board = Ui.Card(Root, "Leaderboard", Ui.Panel);
            Ui.Anchored(board.Rt(), new Vector2(1, 0), new Vector2(1, 1), new Vector2(-24 - 330, 20), new Vector2(-24, -104));
            _boardTitle = Ui.Label(board.transform, "Leaderboard", 24, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Anchored(_boardTitle.Rt(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -58), new Vector2(-20, -12));
            _boardEmpty = Ui.Label(board.transform, "Tap Top 10 on a game to see who is winning.", 18, Ui.Muted, TextAnchor.UpperLeft);
            Ui.Anchored(_boardEmpty.Rt(), Vector2.zero, Vector2.one, new Vector2(20, 20), new Vector2(-20, -70));
            _boardList = Ui.NewRect(board.transform, "Rows");
            Ui.Anchored(_boardList, Vector2.zero, Vector2.one, new Vector2(14, 14), new Vector2(-14, -64));
            var v = _boardList.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 6;
            v.childForceExpandHeight = false;
            v.childControlHeight = true;
            v.childControlWidth = true;

            AddMochiCard();
            App.Net.Send("t", "games");
        }

        private RectTransform NextCard()
        {
            var col = _cards % 3;
            var row = _cards / 3;
            _cards++;
            var card = Ui.Card(_grid, "GameCard", Ui.Panel);
            Ui.TopLeft(card.Rt(), col * (CardW + Gap), row * (CardH + Gap), CardW, CardH);
            return card.Rt();
        }

        private void AddMochiCard()
        {
            var c = NextCard();
            var icon = GameCatalog.Icon(c, "mochi", 54);
            icon.anchorMin = icon.anchorMax = new Vector2(0, 1);
            icon.anchoredPosition = new Vector2(16 + 27, -16 - 27);
            Header(c, "Mochi the Fox", "Offline - talking pet");
            Desc(c, "Feed, pet and chat with Mochi. Talk to it and it repeats it back.");
            var play = Ui.Btn(c, "Visit", GameCatalog.Accent("mochi"), () => App.Show(new EchoPetScreen()), 20);
            Ui.Anchored(play.Rt(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 14), new Vector2(-16, 56));
        }

        private static void Header(RectTransform c, string name, string sub)
        {
            var n = Ui.Label(c, name, 23, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Anchored(n.Rt(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(82, -42), new Vector2(-12, -14));
            n.resizeTextForBestFit = true; // long names shrink to one line instead of wrapping over the subtitle
            n.resizeTextMinSize = 12;
            n.resizeTextMaxSize = 23;
            n.verticalOverflow = VerticalWrapMode.Truncate;
            var s = Ui.Label(c, sub, 15, Ui.Muted, TextAnchor.MiddleLeft);
            Ui.Anchored(s.Rt(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(82, -66), new Vector2(-12, -42));
        }

        private static void Desc(RectTransform c, string text)
        {
            var d = Ui.Label(c, text, 15, Ui.Muted, TextAnchor.UpperLeft);
            Ui.Anchored(d.Rt(), Vector2.zero, Vector2.one, new Vector2(16, 58), new Vector2(-16, -76));
        }

        private void AddGameCard(JNode g)
        {
            var id = g["id"].Str;
            var min = g["minPlayers"].Int;
            var max = g["maxPlayers"].Int;
            var players = min == max ? (min == 1 ? "1 player" : min + " players") : min + "-" + max + " players";
            if (g["realTime"].Bool) players += " - live";
            var c = NextCard();
            var icon = GameCatalog.Icon(c, id, 54);
            icon.anchorMin = icon.anchorMax = new Vector2(0, 1);
            icon.anchoredPosition = new Vector2(16 + 27, -16 - 27);
            Header(c, g["name"].Str, players);
            Desc(c, g["description"].Str);
            var play = Ui.Btn(c, min == 1 ? "Play" : "Quick Match", Ui.Good, () =>
            {
                App.Toast("Looking for a match...");
                App.Net.Send("t", "quick", "game", id);
            }, 20);
            Ui.Anchored(play.Rt(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 14), new Vector2(-110, 56));
            var top = Ui.Btn(c, "Top 10", Ui.PanelLight, () => App.Net.Send("t", "leaderboard", "game", id), 17);
            Ui.Anchored(top.Rt(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-100, 14), new Vector2(-16, 56));
        }

        public override void OnMessage(JNode msg)
        {
            switch (msg["t"].Str)
            {
                case "games":
                    if (_cards > 1) break; // already listed (reply to an earlier lobby visit)
                    foreach (var g in msg["games"]) AddGameCard(g);
                    break;
                case "leaderboard":
                    ShowLeaderboard(msg);
                    break;
                case "room":
                    if (!msg["started"].Bool) ShowWaiting(msg);
                    break;
                case "state":
                    App.Show(new GameScreen(msg["game"].Str, msg));
                    break;
                case "error":
                    App.Toast(msg["msg"].Str, true);
                    break;
                case "left":
                    HideWaiting();
                    break;
            }
        }

        private void ShowLeaderboard(JNode msg)
        {
            Ui.Clear(_boardList);
            _boardTitle.text = "Top 10 - " + GameCatalog.Title(msg["game"].Str);
            var rows = msg["rows"];
            _boardEmpty.text = "No finished games yet. Be the first!";
            _boardEmpty.gameObject.SetActive(rows.Count == 0);
            var medals = new[] { new Color(1f, 0.80f, 0.25f), new Color(0.78f, 0.80f, 0.86f), new Color(0.80f, 0.52f, 0.30f) };
            var i = 0;
            foreach (var r in rows)
            {
                var row = Ui.Card(_boardList, "Row", i % 2 == 0 ? Ui.PanelLight : Ui.Dim(Ui.PanelLight, 0.85f), false);
                Ui.Height(row.gameObject, 40);
                var rank = Ui.Dot(row.transform, i < 3 ? medals[i] : Ui.Dim(Ui.PanelLight, 1.3f), 26);
                rank.Rt().anchorMin = rank.Rt().anchorMax = new Vector2(0, 0.5f);
                rank.Rt().anchoredPosition = new Vector2(24, 0);
                var rl = Ui.Label(rank.transform, (i + 1).ToString(), 15, i < 3 ? new Color(0.15f, 0.12f, 0.05f) : Ui.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                Ui.Stretch(rl.Rt());
                var nm = Ui.Label(row.transform, r["name"].Str, 18, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Anchored(nm.Rt(), Vector2.zero, Vector2.one, new Vector2(48, 0), new Vector2(-90, 0));
                var sc = Ui.Label(row.transform, r["wins"].Int + "/" + r["games"].Int, 16, Ui.Muted, TextAnchor.MiddleRight);
                Ui.Anchored(sc.Rt(), Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(-12, 0));
                i++;
            }
        }

        private void ShowWaiting(JNode room)
        {
            HideWaiting();
            var dim = Ui.Box(Root, "Waiting", new Color(0.02f, 0.03f, 0.08f, 0.82f));
            Ui.Stretch(dim.Rt());
            _overlay = dim.Rt();
            var n = room["players"].Count;
            var max = room["max"].Int;
            var min = room["min"].Int;
            var card = Ui.Card(dim.transform, "Card", Ui.Panel);
            Ui.At(card.Rt(), Vector2.zero, new Vector2(620, 400));

            _waitBase = "Waiting for players";
            var title = Ui.Label(card.transform, _waitBase, 32, Ui.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.At(title.Rt(), new Vector2(0, 150), new Vector2(560, 50));
            _dotLabels.Clear();
            _dotLabels.Add(title);

            var slotW = 120f;
            var total = max;
            for (var i = 0; i < total; i++)
            {
                var filled = i < n;
                var x = (i - (total - 1) / 2f) * (slotW + 14);
                var slot = Ui.Card(card.transform, "Slot", filled ? Ui.PanelLight : Ui.Dim(Ui.Panel, 0.8f), false);
                Ui.At(slot.Rt(), new Vector2(x, 40), new Vector2(slotW, 130));
                var av = Ui.Dot(slot.transform, filled ? Ui.Seat[i % 4] : Ui.Dim(Ui.PanelLight, 0.9f), 52);
                Ui.At(av.Rt(), new Vector2(0, 22), new Vector2(52, 52));
                var nm = Ui.Label(slot.transform, filled ? room["players"][i].Str : (i < min ? "Waiting..." : "Open"), 16, filled ? Ui.Text : Ui.Muted, TextAnchor.MiddleCenter, filled ? FontStyle.Bold : FontStyle.Normal);
                Ui.At(nm.Rt(), new Vector2(0, -38), new Vector2(slotW - 8, 28));
                if (filled)
                {
                    var ini = Ui.Label(av.transform, room["players"][i].Str.Substring(0, 1).ToUpperInvariant(), 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                    Ui.Stretch(ini.Rt());
                }
            }

            var hint = max > min ? "The match starts automatically a few seconds after the minimum is reached." : "The match starts when everyone has joined.";
            var h = Ui.Label(card.transform, hint, 17, Ui.Muted);
            Ui.At(h.Rt(), new Vector2(0, -60), new Vector2(560, 50));

            var canStart = room["seat"].Int == 0 && n >= min && n < max;
            var leave = Ui.Btn(card.transform, "Leave", Ui.Bad, () => App.LeaveRoom(), 22);
            Ui.At(leave.Rt(), new Vector2(canStart ? 110 : 0, -140), new Vector2(200, 54));
            if (canStart)
            {
                var start = Ui.Btn(card.transform, "Start now", Ui.Good, () => App.Net.Send("t", "start"), 22);
                Ui.At(start.Rt(), new Vector2(-110, -140), new Vector2(200, 54));
            }
        }

        public override void Update(float dt)
        {
            _clock += dt;
            if (_overlay != null && _dotLabels.Count > 0 && _dotLabels[0] != null)
                _dotLabels[0].text = _waitBase + new string('.', 1 + (int)(_clock * 2.5f) % 3);
        }

        private void HideWaiting()
        {
            if (_overlay != null) Object.Destroy(_overlay.gameObject);
            _overlay = null;
        }
    }
}

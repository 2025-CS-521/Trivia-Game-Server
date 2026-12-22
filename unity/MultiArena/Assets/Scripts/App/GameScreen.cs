using MultiArena.Games;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.App
{
    /// <summary>Frame around a game view: header (title, status, leave) and an end-of-game bar.</summary>
    public sealed class GameScreen : ScreenBase
    {
        private readonly string _gameId;
        private readonly JNode _firstState;
        private GameView _view;
        private Text _status;
        private Image _statusPill;
        private RectTransform _modal;
        private ParticleLayer _fx;
        private bool _over;
        private float _confetti;
        private int _seat;
        private int _resultKind; // 1 win, -1 lose, 0 draw

        public GameScreen(string gameId, JNode firstState)
        {
            _gameId = gameId;
            _firstState = firstState;
        }

        public override void Build()
        {
            _seat = App.LastRoom["seat"].Int;
            var header = Ui.Card(Root, "Header", Ui.Panel);
            Ui.Anchored(header.Rt(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -78), Vector2.zero);
            var icon = GameCatalog.Icon(header.transform, _gameId, 46);
            icon.anchorMin = icon.anchorMax = new Vector2(0, 0.5f);
            icon.anchoredPosition = new Vector2(38, 0);
            var title = Ui.Label(header.transform, GameCatalog.Title(_gameId), 28, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Anchored(title.Rt(), new Vector2(0, 0), new Vector2(0.3f, 1), new Vector2(72, 0), Vector2.zero);

            _statusPill = Ui.Pill(header.transform, "Status", Ui.PanelLight);
            Ui.Anchored(_statusPill.Rt(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-250, -22), new Vector2(250, 22));
            _status = Ui.Label(_statusPill.transform, "", 21, Ui.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Stretch(_status.Rt(), 6);

            var leave = Ui.Btn(header.transform, "Leave", Ui.Bad, LeaveGame, 20);
            Ui.Anchored(leave.Rt(), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-130, -22), new Vector2(-18, 22));

            var body = Ui.NewRect(Root, "Body");
            Ui.Anchored(body, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -78));

            _view = GameViews.Create(_gameId);
            _view.Init(App, body, _seat, App.RoomPlayers().ToArray());
            _view.Build();
            _fx = new ParticleLayer(Root);
            Apply(_firstState);
        }

        private void LeaveGame()
        {
            App.LeaveRoom();
            App.Show(new LobbyScreen());
        }

        public override void Update(float dt)
        {
            _view?.Tick(dt);
            _fx?.Update(dt);
            if (_over && _resultKind > 0 && _confetti > 0f)
            {
                _confetti -= dt;
                var r = Root.rect;
                for (var i = 0; i < 2; i++)
                {
                    var c = Ui.Seat[Random.Range(0, 4)];
                    _fx.Emit(Ui.Circle, c, new Vector2(Random.Range(-r.width / 2, r.width / 2), r.height / 2 + 10),
                        new Vector2(Random.Range(-40f, 40f), Random.Range(-220f, -120f)), Random.Range(8f, 16f), 3.5f, 0f, Random.Range(-3f, 3f), 0f);
                }
            }
        }

        public override void OnMessage(JNode msg)
        {
            switch (msg["t"].Str)
            {
                case "state":
                    Apply(msg);
                    break;
                case "forfeit":
                    SetStatus("Your opponent left", Ui.Good);
                    ShowResult(1, "Your opponent left the match");
                    break;
                case "aborted":
                    SetStatus("Match ended", Ui.PanelLight);
                    ShowResult(0, msg["msg"].Str, "MATCH ENDED");
                    break;
                case "error":
                    App.Toast(msg["msg"].Str, true);
                    break;
            }
        }

        private void SetStatus(string text, Color pill)
        {
            _status.text = text;
            _statusPill.color = pill;
        }

        private void Apply(JNode state)
        {
            _view.OnState(state);
            if (state["over"].Bool)
            {
                var w = state["winner"].Int;
                var kind = w == _seat ? 1 : (w < 0 ? 0 : -1);
                SetStatus(_view.Status, kind > 0 ? Ui.Dim(Ui.Good, 0.8f) : kind < 0 ? Ui.Dim(Ui.Bad, 0.8f) : Ui.PanelLight);
                ShowResult(kind, _view.Status);
                return;
            }
            var mine = state["turn"].Int == _seat;
            SetStatus(_view.Status, mine ? Ui.Dim(Ui.Good, 0.65f) : Ui.PanelLight);
        }

        private void ShowResult(int kind, string detail, string title = null)
        {
            if (_over) return;
            _over = true;
            _resultKind = kind;
            _confetti = 2.5f;
            var dim = Ui.Box(Root, "Result", new Color(0.02f, 0.03f, 0.08f, 0.62f));
            Ui.Stretch(dim.Rt());
            _modal = dim.Rt();
            var card = Ui.Card(dim.transform, "Card", Ui.Panel);
            Ui.At(card.Rt(), Vector2.zero, new Vector2(520, 330));
            var col = kind > 0 ? Ui.Good : kind < 0 ? Ui.Bad : Ui.Accent;
            var banner = Ui.Label(card.transform, title ?? (kind > 0 ? "VICTORY" : kind < 0 ? "DEFEAT" : "DRAW"), 56, col, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.At(banner.Rt(), new Vector2(0, 95), new Vector2(480, 80));
            var d = Ui.Label(card.transform, detail, 22, Ui.Muted);
            Ui.At(d.Rt(), new Vector2(0, 38), new Vector2(480, 40));

            var again = Ui.Btn(card.transform, "Play again", Ui.Good, () =>
            {
                App.Net.Send("t", "quick", "game", _gameId);
                App.Show(new LobbyScreen());
            }, 24);
            Ui.At(again.Rt(), new Vector2(0, -30), new Vector2(440, 56));
            var view = Ui.Btn(card.transform, "View board", Ui.PanelLight, () => { if (_modal != null) _modal.gameObject.SetActive(false); }, 20);
            Ui.At(view.Rt(), new Vector2(-107, -100), new Vector2(213, 48));
            var lobby = Ui.Btn(card.transform, "Back to lobby", Ui.PanelLight, () => App.Show(new LobbyScreen()), 20);
            Ui.At(lobby.Rt(), new Vector2(107, -100), new Vector2(213, 48));
        }
    }
}

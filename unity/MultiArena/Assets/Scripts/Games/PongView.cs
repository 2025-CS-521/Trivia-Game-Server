using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.Games
{
    /// <summary>Real-time Pong. Hold the Up/Down buttons (or W/S, arrow keys) to move your paddle.</summary>
    public sealed class PongView : GameView
    {
        private RectTransform _field;
        private Image _ball;
        private Image[] _paddles = new Image[2];
        private Text _score;
        private float _fw = 800f, _fh = 480f;
        private int _dir, _sentDir = 99;
        private bool _btnUp, _btnDown, _over;

        public override void Build()
        {
            var f = Ui.Box(Stage, "Field", new Color(0.03f, 0.04f, 0.08f));
            Ui.At(f.Rt(), new Vector2(0, 20), new Vector2(_fw, _fh));
            _field = f.Rt();
            var mid = Ui.Box(_field, "Mid", new Color(1, 1, 1, 0.15f));
            Ui.At(mid.Rt(), Vector2.zero, new Vector2(4, _fh));
            for (var i = 0; i < 2; i++)
            {
                _paddles[i] = Ui.Box(_field, "Paddle" + i, i == Seat ? Ui.Accent : Color.white);
                Ui.At(_paddles[i].Rt(), Vector2.zero, new Vector2(12, 90));
            }
            _ball = Ui.Dot(_field, Color.white, 16);
            _score = Ui.Label(_field, "0   0", 56, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.At(_score.Rt(), new Vector2(0, _fh / 2 - 50), new Vector2(300, 80));

            var up = Ui.Btn(Stage, "UP", Ui.PanelLight, null, 30);
            Ui.At(up.Rt(), new Vector2(-520, -150), new Vector2(160, 160));
            Ui.Hold(up.gameObject, () => _btnUp = true, () => _btnUp = false);
            var down = Ui.Btn(Stage, "DOWN", Ui.PanelLight, null, 30);
            Ui.At(down.Rt(), new Vector2(520, -150), new Vector2(160, 160));
            Ui.Hold(down.gameObject, () => _btnDown = true, () => _btnDown = false);
            Status = "Connecting...";
        }

        private static int KeyboardDir()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            var d = 0;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) d -= 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) d += 1;
            return d;
#elif ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return 0;
            var d = 0;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) d -= 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) d += 1;
            return d;
#else
            return 0;
#endif
        }

        protected override void Frame(float dt)
        {
            if (_over) return; // the room is closed: a move would only be answered with an error
            // server y grows downwards, so "up" is -1
            var d = KeyboardDir();
            if (_btnUp) d = -1;
            if (_btnDown) d = 1;
            if (d != _sentDir)
            {
                _sentDir = d;
                SendMove(JsonOut.Obj("dir", d));
            }
        }

        public override void OnState(JNode state)
        {
            _over = state["over"].Bool;
            var s = state["snapshot"];
            _fw = s["w"].Flt;
            _fh = s["h"].Flt;
            var ball = s["ball"];
            _ball.Rt().anchoredPosition = new Vector2(ball["x"].Flt - _fw / 2f, _fh / 2f - ball["y"].Flt);
            const float padX = 24f;
            for (var i = 0; i < 2; i++)
            {
                var x = i == 0 ? padX - _fw / 2f : _fw / 2f - padX;
                _paddles[i].Rt().anchoredPosition = new Vector2(x, _fh / 2f - s["paddles"][i].Flt);
            }
            _score.text = s["score"][0].Int + "   " + s["score"][1].Int;
            Status = state["over"].Bool ? ResultText(state) : (Seat == 0 ? "You are the left paddle (orange)" : "You are the right paddle (orange)");
        }
    }
}

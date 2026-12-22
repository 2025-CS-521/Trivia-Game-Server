using System.Collections.Generic;
using System.Text;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.Games
{
    /// <summary>
    /// Tap/drag on the target to aim, watch the wind, then press Shoot while the steadiness meter is high.
    /// Coordinates are in target radii (+y up), exactly what the server expects.
    /// </summary>
    public sealed class ArcheryView : GameView
    {
        private const float R = 250f;
        private static readonly Vector2 TargetCenter = new Vector2(-260f, 0f);

        private RectTransform _target;
        private Image _cross;
        private Image _meterFill;
        private Text _wind, _scores;
        private Button _shoot;
        private Vector2 _aim = Vector2.zero;
        private float _t;
        private bool _myTurn, _over;
        private int _shotsShown;

        public override void Build()
        {
            var colors = new[]
            {
                Color.white, Color.white, Color.black, Color.black,
                new Color(0.25f, 0.55f, 0.95f), new Color(0.25f, 0.55f, 0.95f),
                new Color(0.9f, 0.2f, 0.2f), new Color(0.9f, 0.2f, 0.2f),
                new Color(1f, 0.85f, 0.2f), new Color(1f, 0.85f, 0.2f),
            };
            var holder = Ui.NewRect(Stage, "Target");
            Ui.At(holder, TargetCenter, new Vector2(R * 2, R * 2));
            _target = holder;
            for (var k = 1; k <= 10; k++)
            {
                var d = Ui.Dot(holder, colors[k - 1], 2f * R * (11 - k) / 10f);
                d.Rt().anchoredPosition = Vector2.zero;
                d.Rt().anchorMin = d.Rt().anchorMax = new Vector2(0.5f, 0.5f);
            }
            var hit = Ui.Box(holder, "AimSurface", new Color(0, 0, 0, 0));
            Ui.Stretch(hit.Rt());
            hit.raycastTarget = true;
            Ui.Pointer(hit.gameObject, e =>
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_target, e.position, e.pressEventCamera, out var local);
                var v = local / R;
                if (v.magnitude > 1.2f) v = v.normalized * 1.2f;
                _aim = v;
            });

            _cross = Ui.Dot(holder, new Color(1f, 0.1f, 0.6f, 0.9f), 16);
            var ring = Ui.Dot(_cross.transform, new Color(0, 0, 0, 0.0f), 30);
            ring.rectTransform.anchoredPosition = Vector2.zero;

            _wind = Ui.Label(Stage, "", 28, Ui.Text, TextAnchor.MiddleLeft);
            Ui.At(_wind.Rt(), new Vector2(250, 230), new Vector2(520, 50));
            _scores = Ui.Label(Stage, "", 26, Ui.Text, TextAnchor.UpperLeft);
            Ui.At(_scores.Rt(), new Vector2(250, 90), new Vector2(520, 200));

            var meterBg = Ui.Box(Stage, "MeterBg", Ui.PanelLight);
            Ui.At(meterBg.Rt(), new Vector2(250, -80), new Vector2(520, 34));
            _meterFill = Ui.Box(meterBg.transform, "Fill", Ui.Good);
            _meterFill.Rt().anchorMin = new Vector2(0, 0);
            _meterFill.Rt().anchorMax = new Vector2(0, 1);
            _meterFill.Rt().offsetMin = _meterFill.Rt().offsetMax = Vector2.zero;
            var hint = Ui.Label(Stage, "Steadiness: shoot when the bar is full", 20, Ui.Muted, TextAnchor.MiddleLeft);
            Ui.At(hint.Rt(), new Vector2(250, -45), new Vector2(520, 30));

            _shoot = Ui.Btn(Stage, "SHOOT", Ui.Accent, OnShoot, 34);
            Ui.At(_shoot.Rt(), new Vector2(250, -170), new Vector2(300, 80));
            Status = "Connecting...";
        }

        private float Steady() => 0.5f + 0.5f * Mathf.Sin(_t * 2.4f);

        private void OnShoot()
        {
            if (!_myTurn) return;
            var d = new Dictionary<string, object> { { "x", (double)_aim.x }, { "y", (double)_aim.y }, { "steady", (double)Steady() } };
            SendMove(d);
            _shoot.interactable = false;
        }

        protected override void Frame(float dt)
        {
            _t += dt;
            var s = Steady();
            _meterFill.Rt().anchorMax = new Vector2(Mathf.Clamp01(s), 1);
            _meterFill.color = Color.Lerp(Ui.Bad, Ui.Good, s);
            var sway = (1f - s) * 0.12f;
            var jitter = new Vector2(Mathf.Sin(_t * 13f), Mathf.Cos(_t * 11f)) * sway;
            _cross.Rt().anchoredPosition = (_aim + jitter) * R;
        }

        public override void OnState(JNode state)
        {
            var snap = state["snapshot"];
            _over = state["over"].Bool;
            _myTurn = MyTurn(state);
            _shoot.interactable = _myTurn;

            var wx = snap["wind"]["x"].Flt;
            var wy = snap["wind"]["y"].Flt;
            _wind.text = "Wind  " + (wx >= 0 ? "->" : "<-") + " " + Mathf.Abs(wx).ToString("0.00") + "    " + (wy >= 0 ? "up" : "down") + " " + Mathf.Abs(wy).ToString("0.00");

            var shots = snap["shots"];
            while (_shotsShown < shots.Count)
            {
                var s = shots[_shotsShown++];
                var d = Ui.Dot(_target, Ui.Seat[s["seat"].Int % 4], 18);
                d.Rt().anchoredPosition = new Vector2(s["x"].Flt, s["y"].Flt) * R;
                var l = Ui.Label(d.transform, s["points"].Int.ToString(), 12, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                Ui.Stretch(l.Rt());
                d.transform.SetSiblingIndex(_target.childCount - 2);
            }

            var sb = new StringBuilder();
            var scores = snap["scores"];
            var perPlayer = snap["arrowsEach"].Int;
            for (var i = 0; i < scores.Count; i++)
            {
                var marker = !_over && state["turn"].Int == i ? "> " : "   ";
                sb.Append(marker).Append(NameOf(i)).Append(i == Seat ? " (you)" : "").Append(":  ").Append(scores[i].Int).Append('\n');
            }
            sb.Append("\nArrows each: ").Append(perPlayer).Append("   shot so far: ").Append(snap["shotsTaken"].Int);
            _scores.text = sb.ToString();

            Status = _over ? ResultText(state) : TurnText(state, "Your shot: aim, then SHOOT");
        }
    }
}

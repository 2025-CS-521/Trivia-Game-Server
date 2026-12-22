using System.Collections.Generic;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.Games
{
    /// <summary>
    /// Classic cross-shaped 4-player Ludo board (green top-left, yellow top-right, blue bottom-right, red bottom-left).
    /// Geometry lives in <see cref="LudoBoard"/> (unit-tested); the server decides every move.
    /// Controls: click Roll, then click a highlighted token. Keyboard: Space = roll, 1-4 = move that token.
    /// </summary>
    public sealed class LudoView : GameView
    {
        private const float Cell = 40f, TokenSize = 28f;
        private static readonly Vector2 BoardCenter = new Vector2(-190f, 0f);
        private static readonly Color[] Pieces =
        {
            new Color(0.05f, 0.62f, 0.28f), // green
            new Color(1.00f, 0.84f, 0.10f), // yellow
            new Color(0.12f, 0.27f, 0.70f), // blue
            new Color(0.90f, 0.13f, 0.16f), // red
        };

        private Image[][] _tokens;
        private Image[][] _halo;
        private Image[] _pips;
        private Text[] _playerRows;
        private Button _roll;
        private int[] _offsets = { 0, 13, 26, 39 };
        private int _players;
        private bool _built, _canRoll;
        private readonly HashSet<int> _legal = new HashSet<int>();

        private static Vector2 ToStage(float y, float x) => BoardCenter + new Vector2((x - 7.5f) * Cell, -(y - 7.5f) * Cell);

        private void Place(RectTransform rt, float y, float x, float size) => Ui.At(rt, ToStage(y, x), new Vector2(size, size));

        public override void Build()
        {
            var board = Ui.Box(Stage, "Board", Color.white);
            Ui.At(board.Rt(), BoardCenter, new Vector2(Cell * 15 + 8, Cell * 15 + 8));

            for (var color = 0; color < 4; color++)
            {
                var (r0, c0) = LudoBoard.BaseOrigin(color);
                var outer = Ui.Box(Stage, "Base", Pieces[color]);
                Place(outer.Rt(), r0 + 3f, c0 + 3f, Cell * 6);
                var inner = Ui.Box(Stage, "BaseInner", Color.white);
                Place(inner.Rt(), r0 + 3f, c0 + 3f, Cell * 4);
                for (var t = 0; t < 4; t++)
                {
                    var (sy, sx) = LudoBoard.BaseSlot(color, t);
                    var ring = Ui.Dot(Stage, new Color(0.1f, 0.1f, 0.1f), Cell * 1.45f);
                    Place(ring.Rt(), sy, sx, Cell * 1.45f);
                    var slot = Ui.Dot(Stage, Pieces[color], Cell * 1.25f);
                    Place(slot.Rt(), sy, sx, Cell * 1.25f);
                }
            }

            var gray = new Color(0.86f, 0.86f, 0.88f);
            for (var i = 0; i < LudoBoard.RingLength; i++)
            {
                var (r, c) = LudoBoard.Ring[i];
                var color = gray;
                var isStart = false;
                for (var k = 0; k < 4; k++)
                    if (LudoBoard.StartIndex(k) == i) { color = Pieces[k]; isStart = true; }
                var sq = Ui.Box(Stage, "Cell" + i, color);
                Place(sq.Rt(), r + 0.5f, c + 0.5f, Cell - 3);
                if (LudoBoard.IsSafeIndex(i) && !isStart)
                {
                    var star = Ui.Box(Stage, "Safe", new Color(0.40f, 0.42f, 0.50f));
                    Place(star.Rt(), r + 0.5f, c + 0.5f, 15);
                    star.Rt().localRotation = Quaternion.Euler(0, 0, 45);
                }
            }
            for (var color = 0; color < 4; color++)
            {
                for (var n = 1; n <= 5; n++)
                {
                    var (r, c) = LudoBoard.LaneCell(color, n);
                    var lane = Ui.Box(Stage, "Lane", Pieces[color]);
                    Place(lane.Rt(), r + 0.5f, c + 0.5f, Cell - 3);
                }
            }

            // centre: four triangles meeting in the middle (top yellow, left green, right blue, bottom red)
            var rotations = new[] { 90f, 0f, 270f, 180f }; // indexed by colour: green, yellow, blue, red
            for (var color = 0; color < 4; color++)
            {
                var holder = Ui.NewRect(Stage, "Centre" + color);
                Ui.At(holder, ToStage(7.5f, 7.5f), new Vector2(Cell * 3, Cell * 3));
                holder.localRotation = Quaternion.Euler(0, 0, rotations[color]);
                var tri = Ui.Tri(holder, Pieces[color], Cell * 3, Cell * 1.5f);
                Ui.At(tri.Rt(), new Vector2(0, Cell * 0.75f), new Vector2(Cell * 3, Cell * 1.5f));
            }

            // right-hand panel
            var diceFace = Ui.Box(Stage, "Dice", new Color(0.97f, 0.97f, 0.95f));
            Ui.At(diceFace.Rt(), new Vector2(400, 190), new Vector2(110, 110));
            _pips = new Image[9];
            for (var i = 0; i < 9; i++)
            {
                var pip = Ui.Dot(diceFace.transform, new Color(0.1f, 0.1f, 0.14f), 20);
                Ui.At(pip.Rt(), new Vector2((i % 3 - 1) * 30f, (1 - i / 3) * 30f), new Vector2(20, 20));
                _pips[i] = pip;
            }
            _roll = Ui.Btn(Stage, "Roll dice  (Space)", Ui.Good, () => SendMove(JsonOut.Obj("type", "roll")), 24);
            Ui.At(_roll.Rt(), new Vector2(400, 100), new Vector2(240, 60));
            var hint = Ui.Label(Stage, "Move a highlighted token by clicking it, or press 1-4", 18, Ui.Muted);
            Ui.At(hint.Rt(), new Vector2(400, 50), new Vector2(380, 50));
            Status = "Connecting...";
        }

        private static readonly int[][] PipPattern =
        {
            new int[0], new[] { 4 }, new[] { 0, 8 }, new[] { 0, 4, 8 }, new[] { 0, 2, 6, 8 }, new[] { 0, 2, 4, 6, 8 }, new[] { 0, 2, 3, 5, 6, 8 },
        };

        private void ShowDice(int value)
        {
            foreach (var p in _pips) p.gameObject.SetActive(false);
            if (value < 1 || value > 6) return;
            foreach (var i in PipPattern[value]) _pips[i].gameObject.SetActive(true);
        }

        private void BuildPieces(JNode snap)
        {
            _built = true;
            _players = snap["tokens"].Count;
            _offsets = new int[_players];
            for (var s = 0; s < _players; s++) _offsets[s] = snap["offsets"][s].Int;

            _tokens = new Image[_players][];
            _halo = new Image[_players][];
            for (var s = 0; s < _players; s++)
            {
                var color = LudoBoard.ColorOfOffset(_offsets[s]);
                _tokens[s] = new Image[4];
                _halo[s] = new Image[4];
                for (var t = 0; t < 4; t++)
                {
                    var halo = Ui.Dot(Stage, Color.white, TokenSize + 14);
                    halo.gameObject.SetActive(false);
                    var outer = Ui.Dot(Stage, new Color(0.08f, 0.08f, 0.1f), TokenSize + 3);
                    outer.raycastTarget = true;
                    var inner = Ui.Dot(outer.transform, Pieces[color], TokenSize - 3);
                    inner.Rt().anchoredPosition = Vector2.zero;
                    var label = Ui.Label(inner.transform, (t + 1).ToString(), 15, color == 1 ? new Color(0.1f, 0.1f, 0.1f) : Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                    Ui.Stretch(label.Rt());
                    var token = t;
                    var btn = outer.gameObject.AddComponent<Button>();
                    btn.targetGraphic = outer;
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() => SendMove(JsonOut.Obj("type", "move", "token", token)));
                    _tokens[s][t] = outer;
                    _halo[s][t] = halo;
                }
            }

            _playerRows = new Text[_players];
            for (var s = 0; s < _players; s++)
            {
                var color = LudoBoard.ColorOfOffset(_offsets[s]);
                var y = -40f - s * 44f;
                var dot = Ui.Dot(Stage, Pieces[color], 26);
                Ui.At(dot.Rt(), new Vector2(240, y), new Vector2(26, 26));
                var row = Ui.Label(Stage, "", 22, Ui.Text, TextAnchor.MiddleLeft);
                Ui.At(row.Rt(), new Vector2(430, y), new Vector2(380, 40));
                _playerRows[s] = row;
            }
        }

        public override void OnState(JNode state)
        {
            var snap = state["snapshot"];
            if (!_built) BuildPieces(snap);
            var over = state["over"].Bool;
            var turn = state["turn"].Int;
            var myTurn = MyTurn(state);
            var phase = snap["phase"].Str;
            ShowDice(snap["dice"].Int);
            _canRoll = myTurn && phase == "roll";
            _roll.interactable = _canRoll;

            _legal.Clear();
            if (myTurn && phase == "move") foreach (var l in snap["legal"]) _legal.Add(l.Int);

            var stack = new Dictionary<int, int>();
            for (var s = 0; s < _players; s++)
            {
                for (var t = 0; t < 4; t++)
                {
                    var p = snap["tokens"][s][t].Int;
                    var (y, x) = LudoBoard.Position(_offsets[s], p, t);
                    var pos = ToStage(y, x);
                    if (p >= 0 && p < LudoBoard.Home)
                    {
                        var key = Mathf.RoundToInt(pos.x) * 10007 + Mathf.RoundToInt(pos.y);
                        stack.TryGetValue(key, out var n);
                        stack[key] = n + 1;
                        pos += new Vector2(n * 6f, -n * 6f);
                    }
                    Ui.At(_tokens[s][t].Rt(), pos, new Vector2(TokenSize + 3, TokenSize + 3));
                    Ui.At(_halo[s][t].Rt(), pos, new Vector2(TokenSize + 14, TokenSize + 14));
                    _halo[s][t].gameObject.SetActive(s == Seat && _legal.Contains(t));
                    _tokens[s][t].transform.SetAsLastSibling();
                }
            }

            var scores = state["scores"];
            for (var s = 0; s < _players; s++)
            {
                var color = LudoBoard.ColorOfOffset(_offsets[s]);
                var marker = !over && turn == s ? ">  " : "    ";
                _playerRows[s].text = marker + LudoBoard.ColorNames[color] + ": " + NameOf(s) + (s == Seat ? " (you)" : "") + "   " + scores[s].Int + "/4 home";
            }

            if (over) Status = ResultText(state);
            else if (myTurn) Status = phase == "roll" ? "Your turn: roll the dice" : "Pick a highlighted token";
            else Status = "Waiting for " + NameOf(turn) + "...";
            var ev = snap["lastEvent"].Str;
            if (!over && ev.Length > 0) Status += "   (" + ev + ")";
        }

        protected override void Frame(float dt)
        {
            if (_canRoll && Kb.SpaceDown())
            {
                _canRoll = false;
                SendMove(JsonOut.Obj("type", "roll"));
                return;
            }
            for (var t = 0; t < 4; t++)
            {
                if (_legal.Contains(t) && Kb.NumberDown(t + 1))
                {
                    _legal.Clear();
                    SendMove(JsonOut.Obj("type", "move", "token", t));
                    return;
                }
            }
        }
    }
}

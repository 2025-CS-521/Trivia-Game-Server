using System.Collections.Generic;
using System.Text;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.Games
{
    /// <summary>
    /// Chess board. Click one of your pieces, then a highlighted square. Promotion shows a picker. The board flips for Black.
    /// The server validates every move and sends the list of legal moves, so the view never needs to know the rules.
    /// Pieces are drawn as discs with a letter (K Q R B N P) so no special font glyphs are required.
    /// </summary>
    public sealed class ChessView : GameView
    {
        private const float S = 70f;
        private static readonly Vector2 BoardCenter = new Vector2(-200f, 0f);
        private static readonly Color LightSq = new Color(0.93f, 0.85f, 0.71f);
        private static readonly Color DarkSq = new Color(0.71f, 0.53f, 0.39f);

        private RectTransform _marks, _pieces, _promo;
        private Text _top, _bottom, _info, _history;
        private Button _resign;
        private float _resignArmedFor;

        private string[] _board = new string[8];
        private readonly HashSet<string> _legal = new HashSet<string>();
        private readonly List<string> _moves = new List<string>();
        private string _lastMove = "";
        private int _selected = -1;
        private bool _check, _over, _myTurn;
        private int _turn;

        private bool Flipped => Seat == 1;

        private Vector2 Pos(int sq)
        {
            float f = sq % 8, r = sq / 8;
            var x = (Flipped ? 3.5f - f : f - 3.5f) * S;
            var y = (Flipped ? 3.5f - r : r - 3.5f) * S;
            return BoardCenter + new Vector2(x, y);
        }

        private static string Name(int sq) => "" + (char)('a' + sq % 8) + (char)('1' + sq / 8);

        private char PieceAt(int sq) => _board[7 - sq / 8][sq % 8];

        private bool IsMine(char c) => c != '.' && (Seat == 0 ? char.IsUpper(c) : char.IsLower(c));

        public override void Build()
        {
            for (var i = 0; i < 8; i++) _board[i] = "........";
            var frame = Ui.Box(Stage, "Frame", new Color(0.18f, 0.12f, 0.08f));
            Ui.At(frame.Rt(), BoardCenter, new Vector2(S * 8 + 24, S * 8 + 24));

            for (var sq = 0; sq < 64; sq++)
            {
                var f = sq % 8;
                var r = sq / 8;
                var img = Ui.Box(Stage, "Sq" + Name(sq), (f + r) % 2 == 0 ? DarkSq : LightSq);
                Ui.At(img.Rt(), Pos(sq), new Vector2(S, S));
                var b = img.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.transition = Selectable.Transition.None;
                var square = sq;
                b.onClick.AddListener(() => OnSquare(square));
            }

            for (var i = 0; i < 8; i++)
            {
                var file = Ui.Label(Stage, ((char)('a' + i)).ToString(), 16, Ui.Muted);
                Ui.At(file.Rt(), Pos(Flipped ? 56 + i : i) + new Vector2(0, -S / 2 - 14), new Vector2(S, 20));
                var rank = Ui.Label(Stage, ((char)('1' + i)).ToString(), 16, Ui.Muted);
                Ui.At(rank.Rt(), Pos(Flipped ? i * 8 + 7 : i * 8) + new Vector2(-S / 2 - 14, 0), new Vector2(20, S));
            }

            _marks = Ui.NewRect(Stage, "Marks");
            Ui.Stretch(_marks);
            _pieces = Ui.NewRect(Stage, "Pieces");
            Ui.Stretch(_pieces);

            _top = Ui.Label(Stage, "", 26, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.At(_top.Rt(), new Vector2(400, 250), new Vector2(420, 40));
            _bottom = Ui.Label(Stage, "", 26, Ui.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.At(_bottom.Rt(), new Vector2(400, -250), new Vector2(420, 40));
            _info = Ui.Label(Stage, "", 24, Ui.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.At(_info.Rt(), new Vector2(400, 195), new Vector2(420, 36));
            _history = Ui.Label(Stage, "", 20, Ui.Muted, TextAnchor.UpperLeft);
            Ui.At(_history.Rt(), new Vector2(400, 30), new Vector2(420, 280));
            _resign = Ui.Btn(Stage, "Resign", Ui.Bad, OnResign, 22);
            Ui.At(_resign.Rt(), new Vector2(400, -190), new Vector2(180, 48));
            Status = "Connecting...";
        }

        public override void OnState(JNode state)
        {
            var snap = state["snapshot"];
            for (var i = 0; i < 8; i++) _board[i] = snap["board"][i].Str.PadRight(8, '.');
            _legal.Clear();
            foreach (var m in snap["legal"]) _legal.Add(m.Str);
            _check = snap["check"].Bool;
            _over = state["over"].Bool;
            _turn = state["turn"].Int;
            _myTurn = MyTurn(state);
            _selected = -1;
            CloseCurrentPromo();

            var last = snap["lastMove"].Str;
            if (last.Length > 0 && last != _lastMove)
            {
                _moves.Add(last);
                _lastMove = last;
            }

            _top.text = (Flipped ? "White  " : "Black  ") + NameOf(Flipped ? 0 : 1);
            _bottom.text = (Flipped ? "Black  " : "White  ") + NameOf(Seat) + "  (you)";
            _info.text = _over ? "" : _check ? "CHECK!" : "";
            _history.text = HistoryText();

            var reason = snap["result"].Str;
            if (_over) Status = ResultText(state) + (reason.Length > 0 ? "  (" + reason + ")" : "");
            else if (_myTurn) Status = "Your move (" + (Seat == 0 ? "White" : "Black") + ")" + (_check ? " - you are in check" : "");
            else Status = "Waiting for " + NameOf(_turn) + "...";
            _resign.interactable = !_over;
            Redraw();
        }

        private string HistoryText()
        {
            var sb = new StringBuilder();
            var start = Mathf.Max(0, _moves.Count - 16);
            start -= start % 2;
            for (var i = start; i < _moves.Count; i++)
            {
                if (i % 2 == 0) sb.Append(i / 2 + 1).Append(". ");
                sb.Append(_moves[i]).Append(i % 2 == 0 ? "   " : "\n");
            }
            return sb.ToString();
        }

        private void Redraw()
        {
            Ui.Clear(_marks);
            Ui.Clear(_pieces);

            if (_lastMove.Length >= 4)
            {
                Tint(Algebraic(_lastMove.Substring(0, 2)), new Color(0.75f, 0.85f, 0.25f, 0.45f));
                Tint(Algebraic(_lastMove.Substring(2, 2)), new Color(0.75f, 0.85f, 0.25f, 0.45f));
            }
            if (_check && !_over) Tint(FindKing(_turn == 0 ? 'K' : 'k'), new Color(0.9f, 0.1f, 0.1f, 0.65f));
            if (_selected >= 0) Tint(_selected, new Color(1f, 0.85f, 0.1f, 0.6f));

            for (var sq = 0; sq < 64; sq++)
            {
                var c = PieceAt(sq);
                if (c == '.') continue;
                DrawPiece(sq, c);
            }

            if (_selected >= 0)
            {
                var from = Name(_selected);
                var targets = new HashSet<int>();
                foreach (var m in _legal)
                    if (m.StartsWith(from)) targets.Add(Algebraic(m.Substring(2, 2)));
                foreach (var t in targets)
                {
                    var capture = PieceAt(t) != '.';
                    var dot = Ui.Dot(_marks, new Color(0.1f, 0.1f, 0.1f, capture ? 0.35f : 0.30f), capture ? S * 0.9f : S * 0.28f);
                    Ui.At(dot.Rt(), Pos(t), new Vector2(capture ? S * 0.9f : S * 0.28f, capture ? S * 0.9f : S * 0.28f));
                }
            }
        }

        private static int Algebraic(string s) => (s[1] - '1') * 8 + (s[0] - 'a');

        private int FindKing(char king)
        {
            for (var sq = 0; sq < 64; sq++) if (PieceAt(sq) == king) return sq;
            return -1;
        }

        private void Tint(int sq, Color c)
        {
            if (sq < 0) return;
            var t = Ui.Box(_marks, "Tint", c);
            t.raycastTarget = false;
            Ui.At(t.Rt(), Pos(sq), new Vector2(S, S));
        }

        private void DrawPiece(int sq, char c)
        {
            var white = char.IsUpper(c);
            var kind = char.ToUpper(c);
            var size = kind == 'P' ? S * 0.55f : kind == 'K' || kind == 'Q' ? S * 0.82f : S * 0.72f;
            var rim = Ui.Dot(_pieces, white ? new Color(0.25f, 0.25f, 0.28f) : new Color(0.85f, 0.85f, 0.88f), size + 4);
            Ui.At(rim.Rt(), Pos(sq), new Vector2(size + 4, size + 4));
            var disc = Ui.Dot(rim.transform, white ? new Color(0.98f, 0.98f, 0.94f) : new Color(0.13f, 0.13f, 0.17f), size);
            disc.Rt().anchoredPosition = Vector2.zero;
            var label = Ui.Label(disc.transform, kind.ToString(), kind == 'P' ? 22 : 34, white ? new Color(0.1f, 0.1f, 0.14f) : new Color(0.95f, 0.95f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Stretch(label.Rt());
        }

        private void OnSquare(int sq)
        {
            if (_over || !_myTurn) return;
            var c = PieceAt(sq);
            if (IsMine(c))
            {
                _selected = _selected == sq ? -1 : sq;
                Redraw();
                return;
            }
            if (_selected < 0) return;

            var from = Name(_selected);
            var to = Name(sq);
            var plain = _legal.Contains(from + to);
            var promos = new List<string>();
            foreach (var m in _legal)
                if (m.Length == 5 && m.StartsWith(from + to)) promos.Add(m.Substring(4, 1));

            if (promos.Count > 0) { ShowPromotion(from, to, promos); return; }
            if (!plain) { _selected = -1; Redraw(); return; }
            _selected = -1;
            SendMove(JsonOut.Obj("from", from, "to", to));
        }

        private void ShowPromotion(string from, string to, List<string> options)
        {
            CloseCurrentPromo();
            var panel = Ui.Box(Stage, "Promotion", new Color(0.05f, 0.05f, 0.1f, 0.96f));
            _promo = panel.Rt();
            Ui.At(_promo, new Vector2(BoardCenter.x, 0), new Vector2(520, 170));
            var title = Ui.Label(panel.transform, "Promote pawn to:", 24, Ui.Text);
            Ui.At(title.Rt(), new Vector2(0, 60), new Vector2(480, 36));
            var names = new Dictionary<string, string> { { "q", "Queen" }, { "r", "Rook" }, { "b", "Bishop" }, { "n", "Knight" } };
            var order = new[] { "q", "r", "b", "n" };
            var i = 0;
            foreach (var p in order)
            {
                if (!options.Contains(p)) continue;
                var piece = p;
                var b = Ui.Btn(panel.transform, names[p], Ui.PanelLight, () =>
                {
                    CloseCurrentPromo();
                    _selected = -1;
                    SendMove(JsonOut.Obj("from", from, "to", to, "promo", piece));
                }, 22);
                Ui.At(b.Rt(), new Vector2(-195 + i * 130, -20), new Vector2(120, 60));
                i++;
            }
        }

        private void CloseCurrentPromo()
        {
            if (_promo != null) Object.Destroy(_promo.gameObject);
            _promo = null;
        }

        private void OnResign()
        {
            if (_over) return;
            if (_resignArmedFor > 0f)
            {
                _resignArmedFor = 0f;
                SendMove(JsonOut.Obj("type", "resign"));
                return;
            }
            _resignArmedFor = 3f;
            Ui.SetButtonText(_resign, "Sure? Click again");
        }

        protected override void Frame(float dt)
        {
            if (_resignArmedFor > 0f)
            {
                _resignArmedFor -= dt;
                if (_resignArmedFor <= 0f) Ui.SetButtonText(_resign, "Resign");
            }
        }
    }
}

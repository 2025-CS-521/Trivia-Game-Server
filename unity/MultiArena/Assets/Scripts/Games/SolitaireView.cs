using System.Collections.Generic;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.Games
{
    /// <summary>
    /// Klondike. Tap a card (or the waste / a foundation) to select it, then tap the destination column or foundation.
    /// Tap the stock to draw. All rules are validated by the server.
    /// </summary>
    public sealed class SolitaireView : GameView
    {
        private const float CardW = 108f, CardH = 150f, ColGap = 150f;
        private const float TopY = 215f, TableauTop = 100f;
        private static readonly string[] Suits = { "♠", "♥", "♣", "♦" };
        private static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };

        private RectTransform _cards;
        private Text _info;
        private JNode _last = JNode.Null;
        private string _selFrom;
        private int _selCount, _selCard = -1;

        public override void Build()
        {
            _cards = Ui.NewRect(Stage, "Cards");
            Ui.Stretch(_cards);
            _info = Ui.Label(Stage, "", 24, Ui.Text, TextAnchor.MiddleLeft);
            Ui.At(_info.Rt(), new Vector2(-410, -285), new Vector2(420, 40));
            Status = "Connecting...";
        }

        public override void OnState(JNode state)
        {
            _last = state;
            _selFrom = null;
            Redraw();
            var snap = state["snapshot"];
            _info.text = "Score " + snap["score"].Int + "   Moves " + snap["moves"].Int;
            Status = state["over"].Bool ? "You won! Score " + snap["score"].Int : "Klondike";
        }

        private static int Rank(int c) => c % 13;
        private static int Suit(int c) => c / 13;

        private void Redraw()
        {
            Ui.Clear(_cards);
            var snap = _last["snapshot"];
            if (snap.IsNull) return;
            var over = _last["over"].Bool;

            // stock
            var stock = snap["stock"].Int;
            Slot(new Vector2(-3 * ColGap, TopY), stock > 0 ? "" : "redeal", stock > 0 ? new Color(0.20f, 0.30f, 0.65f) : Ui.PanelLight, () => Send(JsonOut.Obj("type", "draw")), stock > 0 ? stock.ToString() : "");

            // waste
            var waste = snap["waste"];
            if (waste.Count == 0) Slot(new Vector2(-2 * ColGap, TopY), "", Ui.Panel, null, "");
            else
            {
                var top = waste[waste.Count - 1].Int;
                Card(new Vector2(-2 * ColGap, TopY), top, _selFrom == "waste", () => Select("waste", 1, top));
            }

            // foundations (suit order)
            for (var f = 0; f < 4; f++)
            {
                var fi = f;
                var n = snap["foundations"][f].Int;
                // foundations sit above tableau columns 3..6 (right-hand side)
                var pos = new Vector2((f + 0) * ColGap, TopY);
                if (n == 0) Slot(pos, Suits[f], Ui.Panel, () => OnFoundationTap(fi), "");
                else
                {
                    var c = f * 13 + (n - 1);
                    Card(pos, c, _selFrom == "f" + f, () => OnFoundationTap(fi));
                }
            }

            // tableau
            var tab = snap["tableau"];
            for (var col = 0; col < 7; col++)
            {
                var ci = col;
                var cards = tab[col]["cards"];
                var x = (col - 3) * ColGap;
                if (cards.Count == 0)
                {
                    Slot(new Vector2(x, TableauTop - CardH / 2f), "K", Ui.Panel, () => OnTableauTap(ci, -1), "");
                    continue;
                }
                var down = 0;
                for (var k = 0; k < cards.Count; k++) if (cards[k].Int < 0) down++;
                var up = cards.Count - down;
                var avail = 330f - 12f * down;
                var upStep = up > 1 ? Mathf.Clamp(avail / (up - 1), 16f, 36f) : 36f;
                var y = TableauTop - CardH / 2f;
                for (var k = 0; k < cards.Count; k++)
                {
                    var c = cards[k].Int;
                    var idx = k;
                    var pos = new Vector2(x, y);
                    if (c < 0)
                    {
                        Back(pos);
                        y -= 12f;
                    }
                    else
                    {
                        var selected = _selFrom == "t" + col && k >= cards.Count - _selCount;
                        Card(pos, c, selected, () => OnTableauTap(ci, idx));
                        y -= upStep;
                    }
                }
            }
        }

        private void Send(Dictionary<string, object> move)
        {
            if (_last["over"].Bool) return;
            _selFrom = null;
            SendMove(move);
        }

        private void Select(string from, int count, int card)
        {
            if (_selFrom == from) { _selFrom = null; Redraw(); return; }
            _selFrom = from;
            _selCount = count;
            _selCard = card;
            Redraw();
        }

        private void Move(string to)
        {
            var from = _selFrom;
            var count = _selCount;
            _selFrom = null;
            SendMove(JsonOut.Obj("type", "move", "from", from, "to", to, "count", count));
        }

        private void OnFoundationTap(int f)
        {
            if (_last["over"].Bool) return;
            if (_selFrom != null)
            {
                if (_selFrom == "f" + f) { _selFrom = null; Redraw(); return; }
                // a foundation only accepts its own suit; route the selected card to its suit pile
                Move("f" + (_selCount == 1 ? Suit(_selCard) : f));
                return;
            }
            var n = _last["snapshot"]["foundations"][f].Int;
            if (n > 0) Select("f" + f, 1, f * 13 + (n - 1));
        }

        private void OnTableauTap(int col, int index)
        {
            if (_last["over"].Bool) return;
            var cards = _last["snapshot"]["tableau"][col]["cards"];
            if (_selFrom != null)
            {
                if (_selFrom == "t" + col) { _selFrom = null; Redraw(); return; }
                Move("t" + col);
                return;
            }
            if (index < 0) return;
            Select("t" + col, cards.Count - index, cards[index].Int);
        }

        private void Slot(Vector2 pos, string glyph, Color color, System.Action onClick, string countText)
        {
            var b = Ui.Btn(_cards, glyph, color, onClick, 40);
            Ui.At(b.Rt(), pos, new Vector2(CardW, CardH));
            if (onClick == null) b.interactable = false;
            if (countText.Length > 0)
            {
                var l = Ui.Label(b.transform, countText, 26, Color.white, TextAnchor.LowerCenter);
                Ui.Stretch(l.Rt(), 6);
            }
        }

        private void Back(Vector2 pos)
        {
            var img = Ui.Box(_cards, "Back", new Color(0.20f, 0.30f, 0.65f));
            Ui.At(img.Rt(), pos, new Vector2(CardW, CardH));
        }

        private void Card(Vector2 pos, int c, bool selected, System.Action onClick)
        {
            var red = Suit(c) % 2 == 1;
            var rim = Ui.Box(_cards, "Rim", selected ? Ui.Accent : new Color(0.7f, 0.7f, 0.75f));
            Ui.At(rim.Rt(), pos, new Vector2(CardW, CardH));
            var face = Ui.Btn(rim.transform, "", new Color(0.97f, 0.97f, 0.94f), onClick, 24);
            Ui.Stretch(face.Rt(), selected ? 5 : 2);
            var label = face.GetComponentInChildren<Text>();
            label.text = Ranks[Rank(c)] + Suits[Suit(c)];
            label.color = red ? new Color(0.80f, 0.10f, 0.15f) : new Color(0.08f, 0.08f, 0.12f);
            label.fontSize = 28;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.UpperLeft;
            Ui.Stretch(label.Rt(), 8);
        }
    }
}

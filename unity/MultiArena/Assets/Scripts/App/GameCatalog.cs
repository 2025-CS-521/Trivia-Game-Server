using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.App
{
    /// <summary>Per-game branding: accent colour and a small vector icon drawn from uGUI primitives.</summary>
    public static class GameCatalog
    {
        public static Color Accent(string id)
        {
            switch (id)
            {
                case "tictactoe": return new Color(0.16f, 0.62f, 0.64f);
                case "connect4": return new Color(0.25f, 0.42f, 0.88f);
                case "ludo": return new Color(0.20f, 0.64f, 0.36f);
                case "chess": return new Color(0.55f, 0.40f, 0.30f);
                case "archery": return new Color(0.82f, 0.28f, 0.30f);
                case "pong": return new Color(0.58f, 0.36f, 0.85f);
                case "solitaire": return new Color(0.12f, 0.50f, 0.34f);
                case "mochi": return new Color(0.94f, 0.55f, 0.20f);
                default: return Ui.PanelLight;
            }
        }

        public static string Title(string id)
        {
            switch (id)
            {
                case "tictactoe": return "Tic-Tac-Toe";
                case "connect4": return "Connect Four";
                case "ludo": return "Ludo";
                case "chess": return "Chess";
                case "archery": return "Archery";
                case "pong": return "Pong";
                case "solitaire": return "Solitaire";
                case "mochi": return "Mochi the Fox";
                default: return id;
            }
        }

        /// <summary>Rounded icon tile of the given size, with a tiny game-specific picture inside.</summary>
        public static RectTransform Icon(Transform parent, string id, float size)
        {
            var tile = Ui.Card(parent, "Icon:" + id, Accent(id), false);
            var rt = tile.Rt();
            rt.sizeDelta = new Vector2(size, size);
            var k = size / 56f;
            Vector2 P(float x, float y) => new Vector2(x * k, y * k);
            void D(float x, float y, float d, Color c) { var dot = Ui.Dot(rt, c, d * k); Ui.At(dot.Rt(), P(x, y), new Vector2(d * k, d * k)); }
            void T(string text, float x, float y, int fs, Color c)
            {
                var l = Ui.Label(rt, text, Mathf.RoundToInt(fs * k), c, TextAnchor.MiddleCenter, FontStyle.Bold);
                Ui.At(l.Rt(), P(x, y), new Vector2(40 * k, 40 * k));
            }
            void R(float x, float y, float w, float h, Color c) { var b = Ui.Card(rt, "r", c, false); Ui.At(b.Rt(), P(x, y), new Vector2(w * k, h * k)); }

            switch (id)
            {
                case "tictactoe":
                    T("X", -11, 9, 26, Color.white);
                    T("O", 11, -9, 26, new Color(1f, 1f, 1f, 0.75f));
                    break;
                case "connect4":
                    D(-10, 10, 14, Ui.Seat[0]); D(10, 10, 14, Ui.Seat[2]);
                    D(-10, -10, 14, Ui.Seat[2]); D(10, -10, 14, Ui.Seat[0]);
                    break;
                case "ludo":
                    D(-10, 10, 15, new Color(0.30f, 0.90f, 0.45f)); D(10, 10, 15, Ui.Seat[2]);
                    D(-10, -10, 15, Ui.Seat[0]); D(10, -10, 15, Ui.Seat[3]);
                    break;
                case "chess":
                    T("K", 0, 0, 34, Color.white);
                    break;
                case "archery":
                    D(0, 0, 40, Color.white); D(0, 0, 28, new Color(0.15f, 0.15f, 0.2f));
                    D(0, 0, 18, new Color(0.35f, 0.6f, 1f)); D(0, 0, 8, new Color(1f, 0.85f, 0.2f));
                    break;
                case "pong":
                    R(-16, 0, 5, 20, Color.white); R(16, 0, 5, 20, Color.white); D(2, 5, 7, Color.white);
                    break;
                case "solitaire":
                    R(0, 0, 28, 38, new Color(0.97f, 0.97f, 0.93f));
                    T("A", -2, 4, 22, new Color(0.8f, 0.1f, 0.15f));
                    break;
                case "mochi":
                    D(0, -2, 30, new Color(1f, 0.93f, 0.8f));
                    D(-5, 0, 5, new Color(0.15f, 0.1f, 0.1f)); D(5, 0, 5, new Color(0.15f, 0.1f, 0.1f));
                    D(-11, 14, 10, Color.white); D(11, 14, 10, Color.white);
                    break;
            }
            return rt;
        }
    }
}

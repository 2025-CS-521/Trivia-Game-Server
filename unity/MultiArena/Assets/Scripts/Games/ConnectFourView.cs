using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.Games
{
    public sealed class ConnectFourView : GameView
    {
        private const int Cols = 7, Rows = 6;
        private const float Cell = 78f;
        private readonly Image[,] _discs = new Image[Rows, Cols];
        private readonly Button[] _drop = new Button[Cols];

        public override void Build()
        {
            var board = Ui.Box(Stage, "Board", new Color(0.12f, 0.25f, 0.75f, 1f));
            Ui.At(board.Rt(), new Vector2(0, -25), new Vector2(Cols * Cell + 20, Rows * Cell + 20));
            for (var r = 0; r < Rows; r++)
            {
                for (var c = 0; c < Cols; c++)
                {
                    var d = Ui.Dot(Stage, Ui.Bg, Cell - 10);
                    Ui.At(d.Rt(), new Vector2((c - 3) * Cell, -25 + (2.5f - r) * Cell), new Vector2(Cell - 10, Cell - 10));
                    _discs[r, c] = d;
                }
            }
            for (var c = 0; c < Cols; c++)
            {
                var col = c;
                var b = Ui.Btn(Stage, "v", Ui.PanelLight, () => SendMove(JsonOut.Obj("col", col)), 30);
                Ui.At(b.Rt(), new Vector2((c - 3) * Cell, 268), new Vector2(Cell - 8, 46));
                _drop[c] = b;
            }
            Status = "Connecting...";
        }

        public override void OnState(JNode state)
        {
            var board = state["snapshot"]["board"];
            var myTurn = MyTurn(state);
            for (var r = 0; r < Rows; r++)
            {
                for (var c = 0; c < Cols; c++)
                {
                    var v = board[r][c].Int;
                    _discs[r, c].color = v == 0 ? Ui.Seat[0] : v == 1 ? Ui.Seat[2] : Ui.Bg;
                }
            }
            for (var c = 0; c < Cols; c++) _drop[c].interactable = myTurn && board[0][c].Int == -1;
            var mine = Seat == 0 ? "red" : "yellow";
            Status = state["over"].Bool ? ResultText(state) : TurnText(state, "Your turn (" + mine + ")");
        }
    }
}

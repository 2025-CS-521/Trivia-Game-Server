using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.Games
{
    public sealed class TicTacToeView : GameView
    {
        private readonly Button[] _cells = new Button[9];
        private readonly Text[] _marks = new Text[9];

        public override void Build()
        {
            const float size = 150f, gap = 10f;
            for (var i = 0; i < 9; i++)
            {
                var cell = i;
                var b = Ui.Btn(Stage, "", Ui.PanelLight, () => SendMove(JsonOut.Obj("cell", cell)), 96);
                var col = i % 3;
                var row = i / 3;
                Ui.At(b.Rt(), new Vector2((col - 1) * (size + gap), (1 - row) * (size + gap)), new Vector2(size, size));
                _cells[i] = b;
                _marks[i] = b.GetComponentInChildren<Text>();
                _marks[i].fontStyle = FontStyle.Bold;
            }
            Status = "Connecting...";
        }

        public override void OnState(JNode state)
        {
            var board = state["snapshot"]["board"];
            var myTurn = MyTurn(state);
            for (var i = 0; i < 9; i++)
            {
                var v = board[i].Int;
                _marks[i].text = v == 0 ? "X" : v == 1 ? "O" : "";
                _marks[i].color = v == 0 ? Ui.Seat[0] : Ui.Seat[3];
                _cells[i].interactable = myTurn && v == -1;
            }
            var me = Seat == 0 ? "X" : "O";
            Status = state["over"].Bool ? ResultText(state) : TurnText(state, "Your turn (" + me + ")");
        }
    }
}

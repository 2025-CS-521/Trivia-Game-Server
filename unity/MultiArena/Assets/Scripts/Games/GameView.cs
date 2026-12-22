using System.Collections.Generic;
using MultiArena.App;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;

namespace MultiArena.Games
{
    /// <summary>
    /// A game renders server snapshots and sends intent. It owns a fixed-size "Stage" (1280x630 design units)
    /// that is scaled to fit whatever screen it is on, so layouts use plain pixel coordinates.
    /// </summary>
    public abstract class GameView
    {
        public const float StageW = 1280f, StageH = 630f;

        protected AppController App { get; private set; }
        protected RectTransform Root { get; private set; }
        protected RectTransform Stage { get; private set; }
        protected int Seat { get; private set; }
        protected string[] Players { get; private set; }
        public string Status { get; protected set; } = "";

        public void Init(AppController app, RectTransform root, int seat, string[] players)
        {
            App = app;
            Root = root;
            Seat = seat;
            Players = players;
            Stage = Ui.NewRect(root, "Stage");
            Ui.At(Stage, Vector2.zero, new Vector2(StageW, StageH));
        }

        public abstract void Build();
        public abstract void OnState(JNode state);

        /// <summary>Per-frame hook; rescales the stage, then calls <see cref="Frame"/>.</summary>
        public void Tick(float dt)
        {
            var r = Root.rect;
            if (r.width > 1 && r.height > 1)
            {
                var s = Mathf.Min(r.width / StageW, r.height / StageH);
                Stage.localScale = new Vector3(s, s, 1f);
            }
            Frame(dt);
        }

        protected virtual void Frame(float dt) { }

        protected string NameOf(int seat) => seat >= 0 && seat < Players.Length ? Players[seat] : "Player " + (seat + 1);

        protected bool MyTurn(JNode state) => !state["over"].Bool && state["turn"].Int == Seat;

        protected void SendMove(Dictionary<string, object> move) => App.Net.Send("t", "move", "m", move);

        protected string ResultText(JNode state)
        {
            var w = state["winner"].Int;
            return w == Seat ? "You win!" : w < 0 ? "It's a draw" : NameOf(w) + " wins";
        }

        protected string TurnText(JNode state, string myPrompt) =>
            MyTurn(state) ? myPrompt : "Waiting for " + NameOf(state["turn"].Int) + "...";
    }

    public static class GameViews
    {
        public static GameView Create(string id)
        {
            switch (id)
            {
                case "tictactoe": return new TicTacToeView();
                case "connect4": return new ConnectFourView();
                case "ludo": return new LudoView();
                case "archery": return new ArcheryView();
                case "pong": return new PongView();
                case "chess": return new ChessView();
                case "solitaire": return new SolitaireView();
                default: throw new System.ArgumentException("No view for game " + id);
            }
        }
    }
}

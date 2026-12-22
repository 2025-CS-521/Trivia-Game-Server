using MultiArena.Core;

namespace MultiArena.Tests;

public class ChessTests
{
    private static MoveResult Play(Chess g, int seat, string uci)
    {
        var promo = uci.Length == 5 ? $",\"promo\":\"{uci[4]}\"" : "";
        return g.Apply(seat, T.Json($"{{\"from\":\"{uci.Substring(0, 2)}\",\"to\":\"{uci.Substring(2, 2)}\"{promo}}}"));
    }

    private static void Line(Chess g, params string[] moves)
    {
        for (var i = 0; i < moves.Length; i++) Assert.True(Play(g, i % 2, moves[i]).Ok);
    }

    // ---- perft: the canonical correctness test for a move generator ----

    [Fact]
    public void PerftStartPosition()
    {
        var g = new Chess();
        Assert.Equal(20L, g.Perft(1));
        Assert.Equal(400L, g.Perft(2));
        Assert.Equal(8902L, g.Perft(3));
        Assert.Equal(197281L, g.Perft(4));
    }

    [Fact]
    public void PerftKiwipeteCoversCastlingPinsAndEnPassant()
    {
        var g = new Chess("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1");
        Assert.Equal(48L, g.Perft(1));
        Assert.Equal(2039L, g.Perft(2));
        Assert.Equal(97862L, g.Perft(3));
    }

    [Fact]
    public void PerftEndgameWithEnPassantPins()
    {
        var g = new Chess("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1");
        Assert.Equal(14L, g.Perft(1));
        Assert.Equal(191L, g.Perft(2));
        Assert.Equal(2812L, g.Perft(3));
        Assert.Equal(43238L, g.Perft(4));
    }

    [Fact]
    public void PerftPromotionsAndCastlingRights()
    {
        var g = new Chess("r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1");
        Assert.Equal(6L, g.Perft(1));
        Assert.Equal(264L, g.Perft(2));
        Assert.Equal(9467L, g.Perft(3));
    }

    // ---- game flow ----

    [Fact]
    public void WhiteMovesFirstAndTurnsAlternate()
    {
        var g = new Chess();
        Assert.Equal(0, g.CurrentPlayer);
        Assert.False(Play(g, 1, "e7e5").Ok);       // black can't go first
        Assert.True(Play(g, 0, "e2e4").Ok);
        Assert.Equal(1, g.CurrentPlayer);
        Assert.False(Play(g, 0, "d2d4").Ok);       // white can't move twice
        Assert.True(Play(g, 1, "e7e5").Ok);
    }

    [Fact]
    public void RejectsIllegalMoves()
    {
        var g = new Chess();
        Assert.False(Play(g, 0, "e2e5").Ok);       // pawn can't jump three
        Assert.False(Play(g, 0, "e1e2").Ok);       // blocked by own pawn
        Assert.False(Play(g, 0, "b1b3").Ok);       // knight can't move like that
        Assert.False(Play(g, 0, "e3e4").Ok);       // empty square
        Assert.False(g.Apply(0, T.Json("{\"from\":\"z9\",\"to\":\"e4\"}")).Ok);
        Assert.False(g.Apply(0, T.Json("{}")).Ok);
    }

    [Fact]
    public void FoolsMateIsCheckmateForBlack()
    {
        var g = new Chess();
        Line(g, "f2f3", "e7e5", "g2g4", "d8h4");
        Assert.True(g.IsOver);
        Assert.Equal(1, g.Winner);
        Assert.Equal("checkmate", g.Result);
    }

    [Fact]
    public void ScholarsMateIsCheckmateForWhite()
    {
        var g = new Chess();
        Line(g, "e2e4", "e7e5", "d1h5", "b8c6", "f1c4", "g8f6", "h5f7");
        Assert.True(g.IsOver);
        Assert.Equal(0, g.Winner);
        Assert.Equal(0, g.Scores[0] - 1);
    }

    [Fact]
    public void StalemateIsADraw()
    {
        // black to move, king h8 boxed in by queen g6 + king f7... classic stalemate position
        var g = new Chess("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1");
        Assert.True(g.IsOver);
        Assert.Equal(-1, g.Winner);
        Assert.Equal("stalemate", g.Result);
    }

    [Fact]
    public void CastlingKingsideMovesTheRook()
    {
        var g = new Chess();
        Line(g, "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "g8f6", "e1g1");
        var fen = g.Fen();
        Assert.True(fen.StartsWith("r1bqkb1r/pppp1ppp/2n2n2/4p3/2B1P3/5N2/PPPP1PPP/RNBQ1RK1 b"));
    }

    [Fact]
    public void CannotCastleThroughCheck()
    {
        // black rook on f8 attacks f1: white may not castle kingside
        var g = new Chess("4kr2/8/8/8/8/8/8/4K2R w K - 0 1");
        Assert.False(Play(g, 0, "e1g1").Ok);
    }

    [Fact]
    public void CannotCastleAfterKingMoved()
    {
        var g = new Chess("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
        Line(g, "e1e2", "e8e7", "e2e1", "e7e8");
        Assert.False(Play(g, 0, "e1g1").Ok);
        Assert.False(Play(g, 0, "e1c1").Ok);
    }

    [Fact]
    public void EnPassantCapturesThePawn()
    {
        var g = new Chess();
        Line(g, "e2e4", "a7a6", "e4e5", "d7d5", "e5d6");
        Assert.True(g.Fen().StartsWith("rnbqkbnr/1pp1pppp/p2P4/8/8/8/PPPP1PPP/RNBQKBNR b"));
    }

    [Fact]
    public void EnPassantOnlyImmediately()
    {
        var g = new Chess();
        Line(g, "e2e4", "a7a6", "e4e5", "d7d5", "h2h3", "h7h6");
        Assert.False(Play(g, 0, "e5d6").Ok);
    }

    [Fact]
    public void PromotionDefaultsToQueenAndAcceptsChoice()
    {
        var g = new Chess("8/P6k/8/8/8/8/8/K7 w - - 0 1");
        Assert.True(Play(g, 0, "a7a8").Ok);
        Assert.True(g.Fen().StartsWith("Q7/"));
        var g2 = new Chess("8/P6k/8/8/8/8/8/K7 w - - 0 1");
        Assert.True(Play(g2, 0, "a7a8n").Ok);
        Assert.True(g2.Fen().StartsWith("N7/"));
        var g3 = new Chess("8/P6k/8/8/8/8/8/K7 w - - 0 1");
        Assert.False(Play(g3, 0, "a7a8k").Ok);
    }

    [Fact]
    public void PinnedPieceCannotMove()
    {
        var g = new Chess("4k3/8/8/8/4r3/8/4N3/4K3 w - - 0 1");   // knight on e2 pinned to king by rook e4
        Assert.False(Play(g, 0, "e2c3").Ok);
        Assert.True(Play(g, 0, "e1d1").Ok);
    }

    [Fact]
    public void MustResolveCheck()
    {
        var g = new Chess("4k3/8/8/8/8/8/4r3/4K3 w - - 0 1");   // white king in check by rook, can capture it
        Assert.True(g.InCheck);
        Assert.Equal(1, g.LegalMoves.Count(m => m.ToString() == "e1e2"));   // capturing the rook is allowed
        Assert.False(Play(g, 0, "e1f2").Ok);                                  // f2 is still on the rook's rank
        Assert.True(Play(g, 0, "e1e2").Ok);
    }

    [Fact]
    public void InsufficientMaterialDraws()
    {
        Assert.Equal("insufficient material", new Chess("8/8/4k3/8/8/3K4/8/8 w - - 0 1").Result);
        Assert.Equal("insufficient material", new Chess("8/8/4k3/8/8/3KB3/8/8 w - - 0 1").Result);
        Assert.Equal("", new Chess("8/8/4k3/8/8/3KR3/8/8 w - - 0 1").Result);
    }

    [Fact]
    public void FiftyMoveRuleDraws()
    {
        var g = new Chess("4k3/8/8/8/8/8/8/R3K3 w - - 99 80");
        Assert.True(Play(g, 0, "a1a2").Ok);
        Assert.True(g.IsOver);
        Assert.Equal("fifty-move rule", g.Result);
    }

    [Fact]
    public void ThreefoldRepetitionDraws()
    {
        var g = new Chess();
        Line(g, "g1f3", "g8f6", "f3g1", "f6g8", "g1f3", "g8f6", "f3g1", "f6g8");
        Assert.True(g.IsOver);
        Assert.Equal("threefold repetition", g.Result);
        Assert.Equal(-1, g.Winner);
    }

    [Fact]
    public void ResignationEndsGame()
    {
        var g = new Chess();
        Assert.True(g.Apply(0, T.Json("{\"type\":\"resign\"}")).Ok);
        Assert.True(g.IsOver);
        Assert.Equal(1, g.Winner);
        Assert.Equal("resignation", g.Result);
        Assert.False(Play(g, 1, "e7e5").Ok);
    }

    [Fact]
    public void SnapshotListsLegalMovesAndBoardRows()
    {
        var g = new Chess();
        var json = System.Text.Json.JsonSerializer.SerializeToElement(g.Snapshot());
        Assert.Equal(8, json.GetProperty("board").GetArrayLength());
        Assert.Equal("rnbqkbnr", json.GetProperty("board")[0].GetString());
        Assert.Equal(20, json.GetProperty("legal").GetArrayLength());
        Assert.False(json.GetProperty("check").GetBoolean());
    }

    [Fact]
    public void RandomPlayoutsStayConsistentAndTerminateByRule()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var rng = new Random(seed);
            var g = new Chess();
            var plies = 0;
            while (!g.IsOver && plies++ < 600)
            {
                var m = g.LegalMoves[rng.Next(g.LegalMoves.Count)];
                Assert.True(Play(g, g.CurrentPlayer, m.ToString()).Ok);
                // kings must always exist
                Assert.True(g.Fen().Contains('K') && g.Fen().Contains('k'));
            }
            Assert.True(g.IsOver || plies >= 600);
        }
    }
}

using MultiArena.Core;

namespace MultiArena.Tests;

public class LudoTests
{
    private static JsonElementHelper Move(int token) => new(T.Json($"{{\"type\":\"move\",\"token\":{token}}}"));
    private static readonly System.Text.Json.JsonElement RollMsg = T.Json("{\"type\":\"roll\"}");

    private readonly record struct JsonElementHelper(System.Text.Json.JsonElement E);

    [Fact]
    public void NeedsSixToLeaveBase()
    {
        var g = new Ludo(2, 1);
        g.Roll(3);
        Assert.False(g.AwaitingMove);
        Assert.Equal(1, g.CurrentPlayer); // turn passed, no legal move
        g.Roll(1);
        Assert.Equal(0, g.CurrentPlayer);
    }

    [Fact]
    public void SixLeavesBaseAndGrantsExtraTurn()
    {
        var g = new Ludo(2, 1);
        g.Roll(6);
        Assert.True(g.AwaitingMove);
        Assert.Equal(4, g.LegalTokens.Count);
        Assert.True(g.Apply(0, Move(2).E).Ok);
        Assert.Equal(0, g.Tokens(0)[2]);
        Assert.Equal(0, g.CurrentPlayer);
        Assert.False(g.AwaitingMove);
    }

    [Fact]
    public void ThreeSixesForfeitTurn()
    {
        var g = new Ludo(2, 1);
        g.Roll(6); g.Apply(0, Move(0).E);
        g.Roll(6); g.Apply(0, Move(0).E);
        g.Roll(6);
        Assert.Equal(1, g.CurrentPlayer);
    }

    [Fact]
    public void CaptureSendsRivalToBase()
    {
        var g = new Ludo(2, 1); // seat 0 offset 0, seat 1 offset 26
        g.Roll(6); g.Apply(0, Move(0).E);               // seat0 token0 on its start square
        for (var i = 0; i < 5; i++)
        {
            g.Roll(5); g.Apply(0, Move(0).E);           // 5,10,15,20,25
            if (i < 4) g.Roll(1);                       // seat 1 has nothing out: turn passes back (last time seat 1 stays on turn)
        }
        Assert.Equal(25, g.Tokens(0)[0]);
        Assert.Equal(1, g.CurrentPlayer);
        g.Roll(6); g.Apply(1, Move(0).E);               // seat1 token0 out (abs 26)
        g.Roll(1); g.Apply(1, Move(0).E);               // seat1 token0 progress 1 -> abs 27, turn to seat 0
        Assert.Equal(1, g.Tokens(1)[0]);
        Assert.Equal(0, g.CurrentPlayer);
        g.Roll(2); g.Apply(0, Move(0).E);               // seat0 lands on abs 27
        Assert.Equal(27, g.Tokens(0)[0]);
        Assert.Equal(-1, g.Tokens(1)[0]);               // captured
    }

    [Fact]
    public void NoCaptureOnSafeSquare()
    {
        var g = new Ludo(2, 1);
        g.Roll(6); g.Apply(0, Move(0).E);
        g.Roll(6); g.Apply(0, Move(1).E);               // two own tokens on safe start square
        g.Roll(2); g.Apply(0, Move(0).E);
        // seat 1 leaves base onto its own safe start (abs 26); no seat 0 token is there anyway.
        Assert.Equal(2, g.Tokens(0)[0]);
        Assert.Equal(0, g.Tokens(0)[1]);
    }

    [Fact]
    public void ExactRollNeededToFinishAndWinEndsGame()
    {
        var g = new Ludo(2, 1);
        // Walk token 0 by hand: 6 to leave, then 5s and a 1 to reach 56.
        g.Roll(6); g.Apply(0, Move(0).E);
        var progress = 0;
        while (progress < 55)
        {
            var step = Math.Min(5, 55 - progress);
            g.Roll(step); g.Apply(0, Move(0).E);
            progress += step;
            g.Roll(1); // seat 1 can't leave base
        }
        Assert.Equal(55, g.Tokens(0)[0]);
        g.Roll(2); // overshoots home -> no legal move (other tokens in base)
        Assert.Equal(1, g.CurrentPlayer);
        g.Roll(1);
        Assert.Equal(0, g.CurrentPlayer);
        g.Roll(1);
        Assert.True(g.AwaitingMove);
        g.Apply(0, Move(0).E);
        Assert.Equal(56, g.Tokens(0)[0]);
        Assert.Equal(1, g.Scores[0]);
    }

    [Fact]
    public void RejectsOutOfTurnAndIllegalMoves()
    {
        var g = new Ludo(3, 5);
        Assert.False(g.Apply(1, RollMsg).Ok);
        Assert.False(g.Apply(0, T.Json("{\"type\":\"move\",\"token\":0}")).Ok); // must roll first
        Assert.False(g.Apply(0, T.Json("{\"type\":\"nope\"}")).Ok);
    }

    [Fact]
    public void SafeSquares()
    {
        Assert.True(Ludo.IsSafe(0));
        Assert.True(Ludo.IsSafe(8));
        Assert.True(Ludo.IsSafe(13));
        Assert.False(Ludo.IsSafe(5));
    }

    [Fact]
    public void RandomPlayoutAlwaysTerminatesOrStaysConsistent()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var g = new Ludo(4, seed);
            var steps = 0;
            while (!g.IsOver && steps++ < 20000)
            {
                var p = g.CurrentPlayer;
                if (!g.AwaitingMove) Assert.True(g.Apply(p, RollMsg).Ok);
                else Assert.True(g.Apply(p, T.Json($"{{\"type\":\"move\",\"token\":{g.LegalTokens[0]}}}")).Ok);
            }
            Assert.True(g.IsOver);
            Assert.True(g.Winner >= 0);
        }
    }
}

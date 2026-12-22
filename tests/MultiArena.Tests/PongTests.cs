using MultiArena.Core;

namespace MultiArena.Tests;

public class PongTests
{
    [Fact]
    public void BallMovesAfterServeDelay()
    {
        var g = new Pong(3);
        var (x0, _) = g.Ball;
        g.Tick(2.0);
        var (x1, _) = g.Ball;
        Assert.True(Math.Abs(x1 - x0) > 1);
    }

    [Fact]
    public void PaddleMovesAndIsClamped()
    {
        var g = new Pong(3);
        Assert.True(g.Apply(0, T.Json("{\"dir\":-1}")).Ok);
        g.Tick(10);
        Assert.Equal(Pong.PadH / 2, g.PaddleY(0));
        Assert.True(g.Apply(1, T.Json("{\"dir\":1}")).Ok);
        g.Tick(10);
        Assert.Equal(Pong.H - Pong.PadH / 2, g.PaddleY(1));
    }

    [Fact]
    public void RejectsBadDirection()
    {
        var g = new Pong(3);
        Assert.False(g.Apply(0, T.Json("{\"dir\":2}")).Ok);
        Assert.False(g.Apply(0, T.Json("{}")).Ok);
    }

    [Fact]
    public void GameEndsWhenSomeoneReachesSeven()
    {
        var g = new Pong(11);
        g.Apply(0, T.Json("{\"dir\":-1}"));
        g.Apply(1, T.Json("{\"dir\":-1}"));
        for (var i = 0; i < 60 * 600 && !g.IsOver; i++) g.Tick(1.0 / 60);
        Assert.True(g.IsOver);
        Assert.True(g.Winner is 0 or 1);
        Assert.Equal(Pong.WinScore, g.Scores[g.Winner]);
    }

    [Fact]
    public void PaddleReturnsBall()
    {
        // seat 0 tracks the ball, seat 1 parks away: seat 0 must never concede while tracking.
        var g = new Pong(5);
        for (var i = 0; i < 60 * 20 && !g.IsOver; i++)
        {
            var (_, by) = g.Ball;
            var d = by < g.PaddleY(0) - 5 ? -1 : by > g.PaddleY(0) + 5 ? 1 : 0;
            g.Apply(0, T.Obj(new { dir = d }));
            g.Apply(1, T.Json("{\"dir\":-1}"));
            g.Tick(1.0 / 60);
        }
        Assert.Equal(0, g.Scores[1]); // a tracking paddle never concedes
        Assert.True(g.Scores[0] >= 1);
    }
}

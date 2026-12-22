using MultiArena.Core;

namespace MultiArena.Tests;

public class ArcheryTests
{
    [Fact]
    public void ScoringRings()
    {
        Assert.Equal(10, Archery.ScoreFor(0.0));
        Assert.Equal(10, Archery.ScoreFor(0.09));
        Assert.Equal(9, Archery.ScoreFor(0.1));
        Assert.Equal(1, Archery.ScoreFor(0.95));
        Assert.Equal(0, Archery.ScoreFor(1.0));
        Assert.Equal(0, Archery.ScoreFor(3));
    }

    [Fact]
    public void GameRunsExactlyFiveArrowsEach()
    {
        var g = new Archery(3, 42);
        var shots = 0;
        while (!g.IsOver)
        {
            var p = g.CurrentPlayer;
            Assert.Equal(shots % 3, p);
            Assert.True(g.Apply(p, T.Json("{\"x\":0,\"y\":0,\"steady\":1}")).Ok);
            shots++;
        }
        Assert.Equal(15, shots);
        Assert.Equal(-1, g.CurrentPlayer);
        Assert.True(g.Scores.All(s => s >= 0 && s <= 50));
    }

    [Fact]
    public void SameSeedSameOutcome()
    {
        int[] Play(int seed)
        {
            var g = new Archery(2, seed);
            while (!g.IsOver) g.Apply(g.CurrentPlayer, T.Json("{\"x\":0.1,\"y\":-0.1,\"steady\":0.5}"));
            return g.Scores.ToArray();
        }
        Assert.Equal(Play(7), Play(7));
    }

    [Fact]
    public void SteadyAimBeatsShakyAimOnAverage()
    {
        double Avg(double steady)
        {
            var total = 0;
            for (var seed = 0; seed < 200; seed++)
            {
                var g = new Archery(2, seed);
                while (!g.IsOver) g.Apply(g.CurrentPlayer, T.Json($"{{\"x\":0,\"y\":0,\"steady\":{steady.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}"));
                total += g.Scores[0];
            }
            return total / 200.0;
        }
        Assert.True(Avg(1.0) > Avg(0.0));
    }

    [Fact]
    public void RejectsWrongTurnAndMissingAim()
    {
        var g = new Archery(2, 1);
        Assert.False(g.Apply(1, T.Json("{\"x\":0,\"y\":0}")).Ok);
        Assert.False(g.Apply(0, T.Json("{\"x\":0}")).Ok);
    }

    [Fact]
    public void RejectsBadPlayerCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Archery(1, 1));
    }
}

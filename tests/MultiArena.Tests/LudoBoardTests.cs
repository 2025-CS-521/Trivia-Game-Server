using MultiArena.Games;

namespace MultiArena.Tests;

public class LudoBoardTests
{
    [Fact]
    public void RingHas52DistinctCellsOnTheCrossOutsideLanesAndCentre()
    {
        Assert.Equal(52, LudoBoard.Ring.Length);
        Assert.Equal(52, LudoBoard.Ring.Distinct().Count());
        foreach (var (r, c) in LudoBoard.Ring)
        {
            Assert.True(r >= 0 && r < 15 && c >= 0 && c < 15);
            Assert.True((r >= 6 && r <= 8) || (c >= 6 && c <= 8));                 // on the cross
            Assert.False(r >= 6 && r <= 8 && c >= 6 && c <= 8);                    // not the centre 3x3
            Assert.False(LudoBoard.IsLaneCell(r, c));
        }
    }

    [Fact]
    public void ConsecutiveRingCellsAreNeighboursIncludingWraparound()
    {
        for (var i = 0; i < 52; i++)
        {
            var a = LudoBoard.Ring[i];
            var b = LudoBoard.Ring[(i + 1) % 52];
            Assert.True(Math.Max(Math.Abs(a.r - b.r), Math.Abs(a.c - b.c)) == 1);
        }
    }

    [Fact]
    public void StartSquaresMatchThePicture()
    {
        Assert.Equal((6, 1), LudoBoard.StartCell(0));   // green
        Assert.Equal((1, 8), LudoBoard.StartCell(1));   // yellow
        Assert.Equal((8, 13), LudoBoard.StartCell(2));  // blue
        Assert.Equal((13, 6), LudoBoard.StartCell(3));  // red
    }

    [Fact]
    public void StarSquaresMatchThePicture()
    {
        var stars = Enumerable.Range(0, 52).Where(LudoBoard.IsSafeIndex).Select(i => LudoBoard.Ring[i]).ToHashSet();
        Assert.Equal(8, stars.Count);
        foreach (var star in new[] { (2, 6), (6, 12), (12, 8), (8, 2) }) Assert.True(stars.Contains(star));
        foreach (var start in new[] { (6, 1), (1, 8), (8, 13), (13, 6) }) Assert.True(stars.Contains(start));
    }

    [Fact]
    public void BoardIsSymmetricUnderHalfTurn()
    {
        for (var i = 0; i < 52; i++)
        {
            var a = LudoBoard.Ring[i];
            var b = LudoBoard.Ring[(i + 26) % 52];
            Assert.Equal((14 - a.r, 14 - a.c), b);
        }
    }

    [Fact]
    public void LaneContinuesFromRingEndAndPointsAtCentre()
    {
        for (var color = 0; color < 4; color++)
        {
            var offset = color * 13;
            var last = LudoBoard.Position(offset, 50, 0);       // end of the ring, just before the lane
            var first = LudoBoard.Position(offset, 51, 0);
            Assert.True(Math.Abs(last.y - first.y) <= 1.01f && Math.Abs(last.x - first.x) <= 1.01f);
            for (var p = 51; p < 55; p++)
            {
                var a = LudoBoard.Position(offset, p, 0);
                var b = LudoBoard.Position(offset, p + 1, 0);
                var da = Math.Abs(a.y - 7.5f) + Math.Abs(a.x - 7.5f);
                var db = Math.Abs(b.y - 7.5f) + Math.Abs(b.x - 7.5f);
                Assert.True(db < da);                             // each lane step moves closer to the centre
            }
            var home = LudoBoard.Position(offset, 56, 0);
            Assert.True(Math.Abs(home.y - 7.5f) + Math.Abs(home.x - 7.5f) < 1.5f);
        }
    }

    [Fact]
    public void TokensStartInsideTheirOwnBaseCornerAndLaneSitsInTheRightArm()
    {
        for (var color = 0; color < 4; color++)
        {
            var (r0, c0) = LudoBoard.BaseOrigin(color);
            for (var t = 0; t < 4; t++)
            {
                var (y, x) = LudoBoard.Position(color * 13, -1, t);
                Assert.True(y > r0 && y < r0 + 6 && x > c0 && x < c0 + 6);
            }
        }
        Assert.Equal((7, 3), LudoBoard.LaneCell(0, 3));   // green lane on row 7 from the left
        Assert.Equal((3, 7), LudoBoard.LaneCell(1, 3));   // yellow lane on column 7 from the top
        Assert.Equal((7, 11), LudoBoard.LaneCell(2, 3));  // blue from the right
        Assert.Equal((11, 7), LudoBoard.LaneCell(3, 3));  // red from the bottom
    }

    [Fact]
    public void TwoPlayerSeatsUseOppositeColours()
    {
        Assert.Equal(0, LudoBoard.ColorOfOffset(0));
        Assert.Equal(2, LudoBoard.ColorOfOffset(26));
    }
}

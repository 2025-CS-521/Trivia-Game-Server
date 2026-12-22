using MultiArena.Core;

namespace MultiArena.Tests;

public class ConnectFourTests
{
    private static MoveResult Drop(ConnectFour g, int seat, int col) => g.Apply(seat, T.Json($"{{\"col\":{col}}}"));

    [Fact]
    public void VerticalWin()
    {
        var g = new ConnectFour();
        for (var i = 0; i < 3; i++)
        {
            Assert.True(Drop(g, 0, 0).Ok);
            Assert.True(Drop(g, 1, 1).Ok);
        }
        Assert.True(Drop(g, 0, 0).Ok);
        Assert.True(g.IsOver);
        Assert.Equal(0, g.Winner);
    }

    [Fact]
    public void HorizontalWin()
    {
        var g = new ConnectFour();
        for (var c = 0; c < 3; c++)
        {
            Assert.True(Drop(g, 0, c).Ok);
            Assert.True(Drop(g, 1, c).Ok);
        }
        Assert.True(Drop(g, 0, 3).Ok);
        Assert.Equal(0, g.Winner);
    }

    [Fact]
    public void DiagonalWin()
    {
        var g = new ConnectFour();
        // Build a rising diagonal for seat 0 at (0,0),(1,1),(2,2),(3,3)
        var seq = new (int seat, int col)[]
        {
            (0,0), (1,1), (0,1), (1,2), (0,3), (1,2), (0,2), (1,3), (0,6), (1,3), (0,3),
        };
        foreach (var (s, c) in seq) Assert.True(Drop(g, s, c).Ok);
        Assert.True(g.IsOver);
        Assert.Equal(0, g.Winner);
    }

    [Fact]
    public void ColumnFullAndTurnOrder()
    {
        var g = new ConnectFour();
        Assert.False(Drop(g, 1, 0).Ok); // wrong turn
        var seat = 0;
        // alternate colours in column 0 so nobody wins vertically
        for (var i = 0; i < 6; i++) { Assert.True(Drop(g, seat, 0).Ok); seat = 1 - seat; }
        Assert.False(Drop(g, seat, 0).Ok);
        Assert.False(Drop(g, seat, 7).Ok);
    }

    [Fact]
    public void SnapshotIsTopRowFirst()
    {
        var g = new ConnectFour();
        Drop(g, 0, 3);
        var snap = (int[][])g.Snapshot().GetType().GetProperty("board")!.GetValue(g.Snapshot())!;
        Assert.Equal(6, snap.Length);
        Assert.Equal(0, snap[5][3]);
        Assert.Equal(-1, snap[0][3]);
    }
}

using MultiArena.Core;

namespace MultiArena.Tests;

public class TicTacToeTests
{
    private static MoveResult Play(TicTacToe g, int seat, int cell) => g.Apply(seat, T.Json($"{{\"cell\":{cell}}}"));

    [Fact]
    public void RowWinEndsGame()
    {
        var g = new TicTacToe();
        Assert.True(Play(g, 0, 0).Ok);
        Assert.True(Play(g, 1, 3).Ok);
        Assert.True(Play(g, 0, 1).Ok);
        Assert.True(Play(g, 1, 4).Ok);
        Assert.True(Play(g, 0, 2).Ok);
        Assert.True(g.IsOver);
        Assert.Equal(0, g.Winner);
    }

    [Fact]
    public void RejectsWrongTurnTakenCellAndBadInput()
    {
        var g = new TicTacToe();
        Assert.False(Play(g, 1, 0).Ok);
        Assert.True(Play(g, 0, 0).Ok);
        Assert.False(Play(g, 1, 0).Ok);
        Assert.False(Play(g, 1, 9).Ok);
        Assert.False(g.Apply(1, T.Json("{}")).Ok);
    }

    [Fact]
    public void FullBoardWithoutLineIsDraw()
    {
        var g = new TicTacToe();
        // X O X / X O O / O X X
        var order = new[] { 0, 1, 2, 4, 3, 5, 7, 6, 8 };
        for (var i = 0; i < order.Length; i++) Assert.True(Play(g, i % 2, order[i]).Ok);
        Assert.True(g.IsOver);
        Assert.Equal(-1, g.Winner);
    }

    [Fact]
    public void NoMovesAfterGameOver()
    {
        var g = new TicTacToe();
        foreach (var (s, c) in new[] { (0, 0), (1, 3), (0, 1), (1, 4), (0, 2) }) Play(g, s, c);
        Assert.False(Play(g, 1, 8).Ok);
    }
}

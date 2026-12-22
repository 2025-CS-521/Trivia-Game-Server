using MultiArena.Core;

namespace MultiArena.Tests;

public class SolitaireTests
{
    private static MoveResult Draw(Solitaire g) => g.Apply(0, T.Json("{\"type\":\"draw\"}"));
    private static MoveResult Mv(Solitaire g, string from, string to, int n = 1) =>
        g.Apply(0, T.Json($"{{\"type\":\"move\",\"from\":\"{from}\",\"to\":\"{to}\",\"count\":{n}}}"));

    // card helper: suit 0 spades,1 hearts,2 clubs,3 diamonds
    private static int C(int rank, int suit) => suit * 13 + rank - 1;

    [Fact]
    public void DealIsCorrect()
    {
        var g = new Solitaire(1);
        var tableauCards = Enumerable.Range(0, 7).Sum(i => g.Column(i).Count);
        Assert.Equal(28, tableauCards);
        Assert.Equal(24, g.StockCount);
        for (var i = 0; i < 7; i++)
        {
            Assert.Equal(i + 1, g.Column(i).Count);
            Assert.Equal(1, g.FaceUp(i));
        }
        var all = Enumerable.Range(0, 7).SelectMany(i => g.Column(i)).ToList();
        Assert.Equal(28, all.Distinct().Count());
    }

    [Fact]
    public void DrawAndRecycle()
    {
        var g = new Solitaire(2);
        for (var i = 0; i < 24; i++) Assert.True(Draw(g).Ok);
        Assert.Equal(0, g.StockCount);
        Assert.Equal(24, g.Waste.Count);
        Assert.True(Draw(g).Ok);
        Assert.Equal(24, g.StockCount);
        Assert.Equal(0, g.Waste.Count);
    }

    [Fact]
    public void FoundationNeedsAceThenSameSuitAscending()
    {
        var g = new Solitaire(3);
        g.SetTableau(0, new[] { C(2, 0), C(1, 0) }, 2);
        g.SetTableau(1, new[] { C(1, 1) }, 1);
        Assert.True(Mv(g, "t0", "f0").Ok);        // ace of spades
        Assert.True(Mv(g, "t0", "f0").Ok);        // two of spades
        Assert.False(Mv(g, "t1", "f0").Ok);       // ace of hearts on spade pile
        Assert.True(Mv(g, "t1", "f1").Ok);
        Assert.Equal(3, g.FoundationCount);
    }

    [Fact]
    public void TableauBuildsDescendingAlternatingColour()
    {
        var g = new Solitaire(3);
        g.SetTableau(0, new[] { C(7, 0) }, 1);          // 7 spades
        g.SetTableau(1, new[] { C(6, 1) }, 1);          // 6 hearts
        g.SetTableau(2, new[] { C(6, 2) }, 1);          // 6 clubs
        Assert.False(Mv(g, "t2", "t0").Ok);              // black on black
        Assert.True(Mv(g, "t1", "t0").Ok);               // red 6 on black 7
        Assert.Equal(2, g.Column(0).Count);
        Assert.Equal(0, g.Column(1).Count);
    }

    [Fact]
    public void OnlyKingGoesOnEmptyColumn()
    {
        var g = new Solitaire(3);
        g.SetTableau(0, new int[0], 0);
        g.SetTableau(1, new[] { C(12, 1) }, 1);
        g.SetTableau(2, new[] { C(13, 0) }, 1);
        Assert.False(Mv(g, "t1", "t0").Ok);
        Assert.True(Mv(g, "t2", "t0").Ok);
    }

    [Fact]
    public void MovingRunFlipsCardBelow()
    {
        var g = new Solitaire(3);
        g.SetTableau(0, new[] { C(5, 2), C(9, 0), C(8, 1) }, 2); // hidden 5c, then 9s 8h
        g.SetTableau(1, new[] { C(10, 3) }, 1);                 // 10 diamonds
        Assert.False(Mv(g, "t0", "t1", 3).Ok);                   // only 2 face up
        Assert.True(Mv(g, "t0", "t1", 2).Ok);
        Assert.Equal(3, g.Column(1).Count);
        Assert.Equal(1, g.FaceUp(0));                            // 5c flipped
    }

    [Fact]
    public void RunMustBeValid()
    {
        var g = new Solitaire(3);
        g.SetTableau(0, new[] { C(9, 0), C(8, 2) }, 2);  // 9 spades, 8 clubs: same colour
        g.SetTableau(1, new[] { C(10, 1) }, 1);
        Assert.False(Mv(g, "t0", "t1", 2).Ok);
    }

    [Fact]
    public void BadInputIsRejected()
    {
        var g = new Solitaire(3);
        Assert.False(Mv(g, "t9", "t1").Ok);
        Assert.False(Mv(g, "waste", "t1").Ok); // empty waste
        Assert.False(g.Apply(1, T.Json("{\"type\":\"draw\"}")).Ok);
        Assert.False(g.Apply(0, T.Json("{\"type\":\"x\"}")).Ok);
    }

    [Fact]
    public void WinningRequiresAllFiftyTwoOnFoundations()
    {
        var g = new Solitaire(4);
        // Rebuild an already-solved position except for the final cards: put every card into tableau
        // columns in ascending order per suit, then move them to foundations one by one.
        for (var i = 0; i < 7; i++) g.SetTableau(i, new int[0], 0);
        // 4 suits x 13 = 52 cards; stack each suit reversed (King..Ace) in one column per suit with all face up
        for (var s = 0; s < 4; s++)
            g.SetTableau(s, Enumerable.Range(1, 13).Reverse().Select(r => C(r, s)).ToList(), 13);
        // the stock still holds 24 dealt cards that overlap; ignore: just move foundations and check count tracking
        for (var s = 0; s < 4; s++)
            for (var r = 1; r <= 13; r++)
            {
                // ace is at the top of the column (last element)
                Assert.True(Mv(g, $"t{s}", $"f{s}").Ok);
            }
        Assert.Equal(52, g.FoundationCount);
        Assert.True(g.IsOver);
        Assert.Equal(0, g.Winner);
    }
}

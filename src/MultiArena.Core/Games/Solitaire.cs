using System.Text.Json;

namespace MultiArena.Core;

/// <summary>
/// Klondike, draw-1, single player. Cards are ints 0..51: rank = c % 13 + 1, suit = c / 13 (0 spades, 1 hearts, 2 clubs, 3 diamonds).
/// Moves: {"type":"draw"} or {"type":"move","from":"waste|t0..t6|f0..f3","to":"t0..t6|f0..f3","count":n}
/// </summary>
public sealed class Solitaire : IGame
{
    private readonly List<int>[] _tab = new List<int>[7];
    private readonly int[] _up = new int[7];
    private readonly List<int>[] _found = new List<int>[4];
    private readonly List<int> _stock = new();
    private readonly List<int> _waste = new();
    private int _score;
    private int _moves;

    public Solitaire(int seed)
    {
        var deck = Enumerable.Range(0, 52).ToArray();
        var rng = new Random(seed);
        for (var i = deck.Length - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
        var idx = 0;
        for (var c = 0; c < 7; c++)
        {
            _tab[c] = new List<int>();
            for (var k = 0; k <= c; k++) _tab[c].Add(deck[idx++]);
            _up[c] = 1;
        }
        for (var f = 0; f < 4; f++) _found[f] = new List<int>();
        while (idx < 52) _stock.Add(deck[idx++]);
    }

    public string Id => "solitaire";
    public int PlayerCount => 1;
    public bool IsOver { get; private set; }
    public int Winner { get; private set; } = -1;
    public int CurrentPlayer => IsOver ? -1 : 0;
    public IReadOnlyList<int> Scores => new[] { _score };

    public static int Rank(int c) => c % 13 + 1;
    public static int Suit(int c) => c / 13;
    public static bool IsRed(int c) => Suit(c) % 2 == 1;

    public int FoundationCount => _found.Sum(f => f.Count);
    public int StockCount => _stock.Count;
    public IReadOnlyList<int> Waste => _waste;
    public IReadOnlyList<int> Column(int i) => _tab[i];
    public int FaceUp(int i) => _up[i];

    /// <summary>Test hook: reorder so the game can be set up deterministically.</summary>
    internal void SetTableau(int col, IEnumerable<int> cards, int faceUp)
    {
        _tab[col] = cards.ToList();
        _up[col] = faceUp;
    }

    public MoveResult Apply(int seat, JsonElement move)
    {
        if (IsOver) return MoveResult.Fail("Game is over");
        if (seat != 0) return MoveResult.Fail("Single-player game");
        if (!J.TryString(move, "type", out var type)) return MoveResult.Fail("type required");

        if (type == "draw")
        {
            if (_stock.Count > 0)
            {
                _waste.Add(_stock[^1]);
                _stock.RemoveAt(_stock.Count - 1);
            }
            else if (_waste.Count > 0)
            {
                _stock.AddRange(Enumerable.Reverse(_waste));
                _waste.Clear();
                _score = Math.Max(0, _score - 100);
            }
            else return MoveResult.Fail("Nothing to draw");
            _moves++;
            return MoveResult.Success;
        }

        if (type != "move") return MoveResult.Fail("Unknown move type");
        if (!J.TryString(move, "from", out var from) || !J.TryString(move, "to", out var to))
            return MoveResult.Fail("from and to required");
        var count = J.TryInt(move, "count", out var cn) ? cn : 1;
        if (count < 1) return MoveResult.Fail("count must be >= 1");
        return DoMove(from, to, count);
    }

    private static bool ParsePile(string s, char prefix, int max, out int idx)
    {
        idx = -1;
        return s.Length == 2 && s[0] == prefix && int.TryParse(s.AsSpan(1), out idx) && idx >= 0 && idx < max;
    }

    private MoveResult DoMove(string from, string to, int count)
    {
        List<int> cards; // cards being moved, bottom to top
        int fromTab = -1, fromFound = -1;
        var fromWaste = from == "waste";

        if (fromWaste)
        {
            if (_waste.Count == 0) return MoveResult.Fail("Waste is empty");
            if (count != 1) return MoveResult.Fail("Only one card from waste");
            cards = new List<int> { _waste[^1] };
        }
        else if (ParsePile(from, 't', 7, out fromTab))
        {
            if (count > _up[fromTab] || count > _tab[fromTab].Count) return MoveResult.Fail("Those cards are not face up");
            cards = _tab[fromTab].GetRange(_tab[fromTab].Count - count, count);
            for (var i = 1; i < cards.Count; i++)
                if (Rank(cards[i]) != Rank(cards[i - 1]) - 1 || IsRed(cards[i]) == IsRed(cards[i - 1]))
                    return MoveResult.Fail("Not a valid run");
        }
        else if (ParsePile(from, 'f', 4, out fromFound))
        {
            if (_found[fromFound].Count == 0) return MoveResult.Fail("Foundation is empty");
            if (count != 1) return MoveResult.Fail("Only one card from foundation");
            cards = new List<int> { _found[fromFound][^1] };
        }
        else return MoveResult.Fail("Bad 'from'");

        var head = cards[0];
        var points = 0;

        if (ParsePile(to, 'f', 4, out var toFound))
        {
            if (count != 1) return MoveResult.Fail("Only one card to foundation");
            if (fromFound == toFound) return MoveResult.Fail("Same pile");
            if (Suit(head) != toFound || Rank(head) != _found[toFound].Count + 1) return MoveResult.Fail("Illegal foundation move");
            _found[toFound].Add(head);
            points = 10;
        }
        else if (ParsePile(to, 't', 7, out var toTab))
        {
            if (fromTab == toTab) return MoveResult.Fail("Same pile");
            if (_tab[toTab].Count == 0)
            {
                if (Rank(head) != 13) return MoveResult.Fail("Only a King on an empty column");
            }
            else
            {
                var top = _tab[toTab][^1];
                if (Rank(head) != Rank(top) - 1 || IsRed(head) == IsRed(top)) return MoveResult.Fail("Illegal tableau move");
            }
            var wasEmpty = _tab[toTab].Count == 0;
            _tab[toTab].AddRange(cards);
            _up[toTab] = wasEmpty ? count : _up[toTab] + count;
            points = fromWaste ? 5 : fromFound >= 0 ? -15 : 0;
        }
        else return MoveResult.Fail("Bad 'to'");

        // remove from source
        if (fromWaste) _waste.RemoveAt(_waste.Count - 1);
        else if (fromFound >= 0) _found[fromFound].RemoveAt(_found[fromFound].Count - 1);
        else
        {
            _tab[fromTab].RemoveRange(_tab[fromTab].Count - count, count);
            _up[fromTab] -= count;
            if (_up[fromTab] == 0 && _tab[fromTab].Count > 0)
            {
                _up[fromTab] = 1;
                points += 5;
            }
        }

        _score = Math.Max(0, _score + points);
        _moves++;
        if (FoundationCount == 52)
        {
            IsOver = true;
            Winner = 0;
        }
        return MoveResult.Success;
    }

    public void Tick(double dt) { }

    public object Snapshot() => new
    {
        tableau = Enumerable.Range(0, 7).Select(i => new
        {
            cards = _tab[i].Select((c, k) => k >= _tab[i].Count - _up[i] ? c : -1).ToArray(),
        }).ToArray(),
        foundations = _found.Select(f => f.Count).ToArray(),
        stock = _stock.Count,
        waste = _waste.ToArray(),
        score = _score,
        moves = _moves,
    };
}

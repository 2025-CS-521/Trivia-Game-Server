using System.Text.Json;

namespace MultiArena.Core;

/// <summary>
/// Ludo for 2-4 players, dice rolled on the server.
/// Moves: {"type":"roll"} then {"type":"move","token":0-3}.
/// Token progress: -1 = base, 0..50 = ring (51 squares from its start), 51..55 = home lane, 56 = home.
/// Rules: a 6 is needed to leave base; a 6 grants another turn (three in a row forfeits the turn);
/// landing on a rival token on a non-safe square sends it back to base; exact roll needed to reach home.
/// </summary>
public sealed class Ludo : IGame
{
    public const int Ring = 52, Home = 56, TokensEach = 4;
    private readonly Random _rng;
    private readonly int[][] _pos;
    private int _cur;
    private int _dice;
    private int _sixes;
    private bool _awaitingMove;
    private List<int> _legal = new();
    private string _event = "";

    public Ludo(int players, int seed)
    {
        if (players < 2 || players > 4) throw new ArgumentOutOfRangeException(nameof(players));
        PlayerCount = players;
        _rng = new Random(seed);
        _pos = new int[players][];
        for (var i = 0; i < players; i++) _pos[i] = Enumerable.Repeat(-1, TokensEach).ToArray();
    }

    public string Id => "ludo";
    public int PlayerCount { get; }
    public bool IsOver { get; private set; }
    public int Winner { get; private set; } = -1;
    public int CurrentPlayer => IsOver ? -1 : _cur;
    public IReadOnlyList<int> Scores => _pos.Select(p => p.Count(x => x == Home)).ToArray();

    public int Dice => _dice;
    public bool AwaitingMove => _awaitingMove;
    public IReadOnlyList<int> LegalTokens => _legal;
    public int[] Tokens(int seat) => _pos[seat].ToArray();

    /// <summary>Ring square where a seat's progress 0 sits.</summary>
    public int Offset(int seat) => PlayerCount == 2 ? seat * 26 : seat * 13;

    public static bool IsSafe(int absSquare) => absSquare % 13 == 0 || absSquare % 13 == 8;

    public int AbsSquare(int seat, int progress) => (Offset(seat) + progress) % Ring;

    public MoveResult Apply(int seat, JsonElement move)
    {
        if (IsOver) return MoveResult.Fail("Game is over");
        if (seat != _cur) return MoveResult.Fail("Not your turn");
        if (!J.TryString(move, "type", out var type)) return MoveResult.Fail("type required");

        switch (type)
        {
            case "roll":
                if (_awaitingMove) return MoveResult.Fail("Choose a token to move");
                Roll();
                return MoveResult.Success;
            case "move":
                if (!_awaitingMove) return MoveResult.Fail("Roll first");
                if (!J.TryInt(move, "token", out var t) || !_legal.Contains(t)) return MoveResult.Fail("Illegal token");
                MoveToken(t);
                return MoveResult.Success;
            default:
                return MoveResult.Fail("Unknown move type");
        }
    }

    public void Roll(int? forced = null)
    {
        _dice = forced ?? _rng.Next(1, 7);
        _event = "";
        _sixes = _dice == 6 ? _sixes + 1 : 0;
        if (_sixes == 3)
        {
            _event = "three sixes";
            NextTurn();
            return;
        }
        _legal = ComputeLegal();
        if (_legal.Count == 0)
        {
            _event = "no move";
            NextTurn();
            return;
        }
        _awaitingMove = true;
    }

    private List<int> ComputeLegal()
    {
        var list = new List<int>();
        for (var t = 0; t < TokensEach; t++)
        {
            var p = _pos[_cur][t];
            if (p == -1) { if (_dice == 6) list.Add(t); }
            else if (p + _dice <= Home) list.Add(t);
        }
        return list;
    }

    private void MoveToken(int t)
    {
        var p = _pos[_cur][t];
        var np = p == -1 ? 0 : p + _dice;
        _pos[_cur][t] = np;
        _awaitingMove = false;
        _legal = new List<int>();

        if (np <= 50)
        {
            var abs = AbsSquare(_cur, np);
            if (!IsSafe(abs))
            {
                for (var o = 0; o < PlayerCount; o++)
                {
                    if (o == _cur) continue;
                    for (var k = 0; k < TokensEach; k++)
                    {
                        var op = _pos[o][k];
                        if (op >= 0 && op <= 50 && AbsSquare(o, op) == abs)
                        {
                            _pos[o][k] = -1;
                            _event = "capture";
                        }
                    }
                }
            }
        }
        if (np == Home && _event == "") _event = "home";

        if (_pos[_cur].All(x => x == Home))
        {
            IsOver = true;
            Winner = _cur;
            return;
        }

        if (_dice == 6) return; // roll again, same player
        NextTurn();
    }

    private void NextTurn()
    {
        _sixes = 0;
        _awaitingMove = false;
        _legal = new List<int>();
        _cur = (_cur + 1) % PlayerCount;
    }

    public void Tick(double dt) { }

    public object Snapshot() => new
    {
        tokens = _pos.Select(p => p.ToArray()).ToArray(),
        offsets = Enumerable.Range(0, PlayerCount).Select(Offset).ToArray(),
        dice = _dice,
        phase = _awaitingMove ? "move" : "roll",
        legal = _legal.ToArray(),
        lastEvent = _event,
    };
}

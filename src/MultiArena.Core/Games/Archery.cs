using System.Text.Json;

namespace MultiArena.Core;

/// <summary>
/// Turn-based archery. Each seat shoots <see cref="ArrowsEach"/> arrows, alternating.
/// Move: {"x":-1..1,"y":-1..1,"steady":0..1} – aim point in target radii (1 = outer ring),
/// steady is the client's hold-breath quality (1 = perfectly steady).
/// The server adds this turn's wind (visible in the snapshot beforehand) plus a wobble.
/// </summary>
public sealed class Archery : IGame
{
    public const int ArrowsEach = 5;
    private readonly Random _rng;
    private readonly int[] _scores;
    private readonly List<object> _shots = new();
    private int _shotsTaken;
    private double _windX, _windY;

    public Archery(int players, int seed)
    {
        if (players < 2 || players > 4) throw new ArgumentOutOfRangeException(nameof(players));
        PlayerCount = players;
        _scores = new int[players];
        _rng = new Random(seed);
        RollWind();
    }

    public string Id => "archery";
    public int PlayerCount { get; }
    public bool IsOver { get; private set; }
    public int Winner { get; private set; } = -1;
    public int CurrentPlayer => IsOver ? -1 : _shotsTaken % PlayerCount;
    public IReadOnlyList<int> Scores => _scores;

    private void RollWind()
    {
        _windX = Math.Round((_rng.NextDouble() - 0.5) * 0.5, 3);
        _windY = Math.Round((_rng.NextDouble() - 0.5) * 0.2, 3);
    }

    public static int ScoreFor(double dist) => dist >= 1.0 ? 0 : 10 - (int)Math.Floor(dist * 10);

    public MoveResult Apply(int seat, JsonElement move)
    {
        if (IsOver) return MoveResult.Fail("Game is over");
        if (seat != CurrentPlayer) return MoveResult.Fail("Not your turn");
        if (!J.TryDouble(move, "x", out var ax) || !J.TryDouble(move, "y", out var ay))
            return MoveResult.Fail("x and y required");
        J.TryDouble(move, "steady", out var steady);
        ax = Math.Clamp(ax, -1.5, 1.5);
        ay = Math.Clamp(ay, -1.5, 1.5);
        steady = Math.Clamp(steady, 0, 1);

        var wobble = 0.10 + 0.30 * (1 - steady);
        var hx = ax + _windX + (_rng.NextDouble() * 2 - 1) * wobble;
        var hy = ay + _windY + (_rng.NextDouble() * 2 - 1) * wobble;
        var pts = ScoreFor(Math.Sqrt(hx * hx + hy * hy));
        _scores[seat] += pts;
        _shots.Add(new { seat, x = Math.Round(hx, 4), y = Math.Round(hy, 4), points = pts });
        _shotsTaken++;

        if (_shotsTaken >= PlayerCount * ArrowsEach)
        {
            IsOver = true;
            var max = _scores.Max();
            var leaders = Enumerable.Range(0, PlayerCount).Where(i => _scores[i] == max).ToList();
            Winner = leaders.Count == 1 ? leaders[0] : -1;
        }
        else RollWind();
        return MoveResult.Success;
    }

    public void Tick(double dt) { }

    public object Snapshot() => new
    {
        arrowsEach = ArrowsEach,
        shotsTaken = _shotsTaken,
        wind = new { x = _windX, y = _windY },
        scores = _scores.ToArray(),
        shots = _shots.ToArray(),
    };
}

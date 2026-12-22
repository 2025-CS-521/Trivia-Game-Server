using System.Text.Json;

namespace MultiArena.Core;

/// <summary>Real-time. Move: {"dir":-1|0|1} (up / stop / down). First to 7 wins.</summary>
public sealed class Pong : IGame
{
    public const double W = 800, H = 480, PadH = 90, PadHalfW = 6, PadX = 24, R = 8;
    public const double PadSpeed = 420, StartSpeed = 320, MaxSpeed = 720;
    public const int WinScore = 7;

    private readonly Random _rng;
    private readonly double[] _padY = { H / 2, H / 2 };
    private readonly int[] _dir = new int[2];
    private readonly int[] _score = new int[2];
    private double _x, _y, _vx, _vy, _speed;
    private double _serveDelay;

    public Pong(int seed)
    {
        _rng = new Random(seed);
        Serve(_rng.Next(2) == 0 ? -1 : 1);
    }

    public string Id => "pong";
    public int PlayerCount => 2;
    public bool IsOver { get; private set; }
    public int Winner { get; private set; } = -1;
    public int CurrentPlayer => -1;
    public IReadOnlyList<int> Scores => _score;

    public (double x, double y) Ball => (_x, _y);
    public double PaddleY(int seat) => _padY[seat];

    private void Serve(int towards)
    {
        _x = W / 2; _y = H / 2;
        _speed = StartSpeed;
        var angle = (_rng.NextDouble() - 0.5) * (Math.PI / 3);
        _vx = towards * _speed * Math.Cos(angle);
        _vy = _speed * Math.Sin(angle);
        _serveDelay = 0.8;
    }

    public MoveResult Apply(int seat, JsonElement move)
    {
        if (IsOver) return MoveResult.Fail("Game is over");
        if (seat < 0 || seat > 1) return MoveResult.Fail("Bad seat");
        if (!J.TryInt(move, "dir", out var d) || d < -1 || d > 1) return MoveResult.Fail("dir must be -1, 0 or 1");
        _dir[seat] = d;
        return MoveResult.Success;
    }

    public void Tick(double dt)
    {
        if (IsOver) return;
        const double step = 1.0 / 120;
        while (dt > 0)
        {
            var s = Math.Min(step, dt);
            dt -= s;
            Step(s);
            if (IsOver) return;
        }
    }

    private void Step(double dt)
    {
        for (var i = 0; i < 2; i++)
            _padY[i] = Math.Clamp(_padY[i] + _dir[i] * PadSpeed * dt, PadH / 2, H - PadH / 2);

        if (_serveDelay > 0) { _serveDelay -= dt; return; }

        _x += _vx * dt;
        _y += _vy * dt;

        if (_y - R < 0) { _y = R; _vy = Math.Abs(_vy); }
        else if (_y + R > H) { _y = H - R; _vy = -Math.Abs(_vy); }

        // left paddle (seat 0)
        if (_vx < 0 && _x - R <= PadX + PadHalfW && _x + R >= PadX - PadHalfW && Math.Abs(_y - _padY[0]) <= PadH / 2 + R)
            Bounce(0, 1);
        // right paddle (seat 1)
        else if (_vx > 0 && _x + R >= W - PadX - PadHalfW && _x - R <= W - PadX + PadHalfW && Math.Abs(_y - _padY[1]) <= PadH / 2 + R)
            Bounce(1, -1);

        if (_x < -R) Point(1);
        else if (_x > W + R) Point(0);
    }

    private void Bounce(int seat, int dirX)
    {
        var off = Math.Clamp((_y - _padY[seat]) / (PadH / 2), -1, 1);
        _speed = Math.Min(MaxSpeed, _speed * 1.06);
        var angle = off * (Math.PI / 3);
        _vx = dirX * _speed * Math.Cos(angle);
        _vy = _speed * Math.Sin(angle);
        _x = dirX > 0 ? PadX + PadHalfW + R : W - PadX - PadHalfW - R;
    }

    private void Point(int scorer)
    {
        _score[scorer]++;
        if (_score[scorer] >= WinScore)
        {
            IsOver = true;
            Winner = scorer;
            return;
        }
        Serve(scorer == 0 ? 1 : -1);
    }

    public object Snapshot() => new
    {
        w = W, h = H, padH = PadH, ballR = R,
        ball = new { x = _x, y = _y },
        paddles = new[] { _padY[0], _padY[1] },
        score = _score.ToArray(),
    };
}

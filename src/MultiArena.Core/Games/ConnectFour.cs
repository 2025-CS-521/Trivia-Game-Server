using System.Text.Json;

namespace MultiArena.Core;

/// <summary>Move: {"col":0-6}. Board in snapshot is rows top to bottom.</summary>
public sealed class ConnectFour : IGame
{
    public const int Cols = 7, Rows = 6;
    private readonly int[,] _b = new int[Rows, Cols]; // row 0 = bottom
    private int _moves;

    public ConnectFour()
    {
        for (var r = 0; r < Rows; r++)
            for (var c = 0; c < Cols; c++) _b[r, c] = -1;
    }

    public string Id => "connect4";
    public int PlayerCount => 2;
    public bool IsOver { get; private set; }
    public int Winner { get; private set; } = -1;
    public int CurrentPlayer { get; private set; }
    public IReadOnlyList<int> Scores => new[] { Winner == 0 ? 1 : 0, Winner == 1 ? 1 : 0 };

    public MoveResult Apply(int seat, JsonElement move)
    {
        if (IsOver) return MoveResult.Fail("Game is over");
        if (seat != CurrentPlayer) return MoveResult.Fail("Not your turn");
        if (!J.TryInt(move, "col", out var col) || col < 0 || col >= Cols) return MoveResult.Fail("col must be 0-6");

        var row = -1;
        for (var r = 0; r < Rows; r++)
            if (_b[r, col] == -1) { row = r; break; }
        if (row < 0) return MoveResult.Fail("Column full");

        _b[row, col] = seat;
        _moves++;
        if (HasFour(row, col, seat))
        {
            IsOver = true;
            Winner = seat;
        }
        else if (_moves == Rows * Cols) IsOver = true;
        else CurrentPlayer = 1 - seat;
        return MoveResult.Success;
    }

    private bool HasFour(int row, int col, int p)
    {
        foreach (var (dr, dc) in new[] { (0, 1), (1, 0), (1, 1), (1, -1) })
        {
            var n = 1 + Count(row, col, dr, dc, p) + Count(row, col, -dr, -dc, p);
            if (n >= 4) return true;
        }
        return false;
    }

    private int Count(int r, int c, int dr, int dc, int p)
    {
        var n = 0;
        r += dr; c += dc;
        while (r >= 0 && r < Rows && c >= 0 && c < Cols && _b[r, c] == p) { n++; r += dr; c += dc; }
        return n;
    }

    public void Tick(double dt) { }

    public object Snapshot()
    {
        var rows = new int[Rows][];
        for (var r = 0; r < Rows; r++)
        {
            rows[r] = new int[Cols];
            for (var c = 0; c < Cols; c++) rows[r][c] = _b[Rows - 1 - r, c];
        }
        return new { board = rows };
    }
}

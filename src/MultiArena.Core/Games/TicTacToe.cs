using System.Text.Json;

namespace MultiArena.Core;

/// <summary>Move: {"cell":0-8}</summary>
public sealed class TicTacToe : IGame
{
    private static readonly int[][] Lines =
    {
        new[] {0,1,2}, new[] {3,4,5}, new[] {6,7,8},
        new[] {0,3,6}, new[] {1,4,7}, new[] {2,5,8},
        new[] {0,4,8}, new[] {2,4,6},
    };

    private readonly int[] _board = Enumerable.Repeat(-1, 9).ToArray();
    private int _moves;

    public string Id => "tictactoe";
    public int PlayerCount => 2;
    public bool IsOver { get; private set; }
    public int Winner { get; private set; } = -1;
    public int CurrentPlayer { get; private set; }
    public IReadOnlyList<int> Scores => new[] { Winner == 0 ? 1 : 0, Winner == 1 ? 1 : 0 };

    public MoveResult Apply(int seat, JsonElement move)
    {
        if (IsOver) return MoveResult.Fail("Game is over");
        if (seat != CurrentPlayer) return MoveResult.Fail("Not your turn");
        if (!J.TryInt(move, "cell", out var cell) || cell < 0 || cell > 8) return MoveResult.Fail("cell must be 0-8");
        if (_board[cell] != -1) return MoveResult.Fail("Cell taken");

        _board[cell] = seat;
        _moves++;
        if (Lines.Any(l => l.All(i => _board[i] == seat)))
        {
            IsOver = true;
            Winner = seat;
        }
        else if (_moves == 9)
        {
            IsOver = true;
        }
        else
        {
            CurrentPlayer = 1 - seat;
        }
        return MoveResult.Success;
    }

    public void Tick(double dt) { }

    public object Snapshot() => new { board = _board.ToArray() };
}

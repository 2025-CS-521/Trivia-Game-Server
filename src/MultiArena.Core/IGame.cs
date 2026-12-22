using System.Text.Json;

namespace MultiArena.Core;

/// <summary>Result of applying a move.</summary>
public readonly record struct MoveResult(bool Ok, string? Error = null)
{
    public static MoveResult Success => new(true);
    public static MoveResult Fail(string error) => new(false, error);
}

/// <summary>Static description of a game, sent to clients in the lobby.</summary>
public sealed record GameInfo(string Id, string Name, int MinPlayers, int MaxPlayers, bool RealTime, string Description);

/// <summary>
/// Server-authoritative game. Contains rules only: no sockets, no I/O.
/// Seats are 0-based. Moves arrive as JSON objects.
/// </summary>
public interface IGame
{
    string Id { get; }
    int PlayerCount { get; }
    bool IsOver { get; }
    /// <summary>Winning seat, or -1 for draw / no winner yet.</summary>
    int Winner { get; }
    /// <summary>Seat whose turn it is, or -1 for real-time games.</summary>
    int CurrentPlayer { get; }
    IReadOnlyList<int> Scores { get; }
    MoveResult Apply(int seat, JsonElement move);
    /// <summary>Advance real-time simulation. No-op for turn-based games.</summary>
    void Tick(double dt);
    /// <summary>JSON-serialisable view of the whole state.</summary>
    object Snapshot();
}

internal static class J
{
    public static bool TryInt(JsonElement e, string name, out int v)
    {
        v = 0;
        return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p)
               && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out v);
    }

    public static bool TryDouble(JsonElement e, string name, out double v)
    {
        v = 0;
        return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p)
               && p.ValueKind == JsonValueKind.Number && p.TryGetDouble(out v) && double.IsFinite(v);
    }

    public static bool TryString(JsonElement e, string name, out string v)
    {
        v = "";
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String)
        {
            v = p.GetString() ?? "";
            return true;
        }
        return false;
    }
}

public static class GameRegistry
{
    private static readonly GameInfo[] Infos =
    {
        new("tictactoe", "Tic-Tac-Toe", 2, 2, false, "Classic 3x3. Get three in a row."),
        new("connect4", "Connect Four", 2, 2, false, "Drop discs, connect four."),
        new("ludo", "Ludo", 2, 4, false, "Roll, race your four tokens home, capture rivals."),
        new("archery", "Competitive Archery", 2, 4, false, "5 arrows each. Mind the wind. Highest score wins."),
        new("pong", "Pong", 2, 2, true, "Real-time paddle duel. First to 7."),
        new("chess", "Chess", 2, 2, false, "Full rules: castling, en passant, promotion, check and mate. White moves first."),
        new("solitaire", "Solitaire (Klondike)", 1, 1, false, "Single-player Klondike. Scores go to the leaderboard."),
    };

    public static IReadOnlyList<GameInfo> All => Infos;

    public static GameInfo? Find(string id) => Infos.FirstOrDefault(g => g.Id == id);

    public static IGame Create(string id, int players, int seed) => id switch
    {
        "tictactoe" => new TicTacToe(),
        "connect4" => new ConnectFour(),
        "ludo" => new Ludo(players, seed),
        "archery" => new Archery(players, seed),
        "pong" => new Pong(seed),
        "chess" => new Chess(),
        "solitaire" => new Solitaire(seed),
        _ => throw new ArgumentException($"Unknown game '{id}'"),
    };
}

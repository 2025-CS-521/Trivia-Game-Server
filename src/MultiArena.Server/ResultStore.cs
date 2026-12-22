using System.Text.Json;

namespace MultiArena.Server;

public sealed record GameResultRecord(string Ts, string Game, string[] Players, int[] Scores, string? Winner, double DurationSec);

public sealed record LeaderboardRow(string Name, int Games, int Wins);

/// <summary>
/// Appends finished games to a JSON-lines file (one object per line). The data-science
/// importer loads this file into SQLite (see database/schema.sql).
/// </summary>
public sealed class ResultStore
{
    private static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly string? _path;
    private readonly List<GameResultRecord> _all = new();
    private readonly object _lock = new();
    private string _unsaved = ""; // lines that could not be written yet; retried with the next result

    public ResultStore(string? path)
    {
        _path = path;
        if (path != null && File.Exists(path))
        {
            foreach (var line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var r = JsonSerializer.Deserialize<GameResultRecord>(line, Opts);
                    if (r != null) _all.Add(r);
                }
                catch (JsonException) { /* skip corrupt line */ }
            }
        }
    }

    public void Record(GameResultRecord r)
    {
        lock (_lock)
        {
            _all.Add(r);
            if (_path == null) return;
            _unsaved += JsonSerializer.Serialize(r, Opts) + "\n";
            try
            {
                File.AppendAllText(_path, _unsaved);
                _unsaved = "";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A storage problem must never break a live match (this runs inside the room's lock).
                Console.Error.WriteLine($"Could not write {_path}, will retry after the next match: {e.Message}");
            }
        }
    }

    public IReadOnlyList<LeaderboardRow> Leaderboard(string game, int top = 10)
    {
        lock (_lock)
        {
            var games = new Dictionary<string, int>();
            var wins = new Dictionary<string, int>();
            foreach (var r in _all.Where(r => r.Game == game))
            {
                foreach (var p in r.Players) games[p] = games.GetValueOrDefault(p) + 1;
                if (r.Winner != null) wins[r.Winner] = wins.GetValueOrDefault(r.Winner) + 1;
            }
            return games.Select(kv => new LeaderboardRow(kv.Key, kv.Value, wins.GetValueOrDefault(kv.Key)))
                .OrderByDescending(x => x.Wins).ThenBy(x => x.Games).ThenBy(x => x.Name)
                .Take(top).ToList();
        }
    }

    public int Count { get { lock (_lock) return _all.Count; } }
}

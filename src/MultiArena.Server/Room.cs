using System.Diagnostics;
using System.Text.Json;
using MultiArena.Core;

namespace MultiArena.Server;

public sealed class Room
{
    private readonly object _lock = new();
    private readonly List<ClientConnection> _players = new();
    private readonly ResultStore _store;
    private readonly Stopwatch _clock = new();
    private CancellationTokenSource? _ticker;

    public string Id { get; }
    public GameInfo Info { get; }
    public IGame? Game { get; private set; }
    public bool Started { get; private set; }
    public bool Finished { get; private set; }

    private readonly TimeSpan _lobbyWait;
    private bool _countdownScheduled;
    private int _countdownVersion; // bumped to cancel a pending countdown

    public Room(string id, GameInfo info, ResultStore store, TimeSpan lobbyWait)
    {
        Id = id;
        Info = info;
        _store = store;
        _lobbyWait = lobbyWait;
    }

    public int PlayerCount { get { lock (_lock) return _players.Count; } }
    public bool IsOpen { get { lock (_lock) return !Started && !Finished && _players.Count < Info.MaxPlayers; } }

    public bool TryJoin(ClientConnection c)
    {
        lock (_lock)
        {
            if (Started || Finished || _players.Count >= Info.MaxPlayers) return false;
            c.Room = this;
            c.Seat = _players.Count;
            _players.Add(c);
            BroadcastRoomLocked();
            if (_players.Count == Info.MaxPlayers) StartLocked();
            else if (_players.Count >= Info.MinPlayers && !_countdownScheduled) ScheduleStartLocked();
            return true;
        }
    }

    /// <summary>Variable-size games (Ludo, Archery): auto-start shortly after the minimum is reached.</summary>
    private void ScheduleStartLocked()
    {
        _countdownScheduled = true;
        var version = ++_countdownVersion;
        _ = Task.Run(async () =>
        {
            await Task.Delay(_lobbyWait);
            lock (_lock)
            {
                if (version == _countdownVersion && !Started && !Finished) StartLocked();
            }
        });
    }

    public bool Start(ClientConnection requester)
    {
        lock (_lock)
        {
            if (Started || Finished) return false;
            if (_players.Count < Info.MinPlayers) { requester.Error($"Need at least {Info.MinPlayers} players"); return false; }
            if (_players[0] != requester) { requester.Error("Only the host can start"); return false; }
            StartLocked();
            return true;
        }
    }

    private void StartLocked()
    {
        Game = GameRegistry.Create(Info.Id, _players.Count, Random.Shared.Next());
        Started = true;
        _clock.Start();
        BroadcastRoomLocked();
        BroadcastStateLocked();
        if (Info.RealTime) _ = Task.Run(TickLoop);
    }

    private async Task TickLoop()
    {
        _ticker = new CancellationTokenSource();
        var token = _ticker.Token;
        var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(16));
        var last = Stopwatch.GetTimestamp();
        var n = 0;
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                var now = Stopwatch.GetTimestamp();
                var dt = Stopwatch.GetElapsedTime(last, now).TotalSeconds;
                last = now;
                lock (_lock)
                {
                    if (Game == null || Finished) return;
                    Game.Tick(dt);
                    n++;
                    if (Game.IsOver) FinishLocked();
                    else if (n % 2 == 0) BroadcastStateLocked();
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    public void HandleMove(ClientConnection c, JsonElement move)
    {
        lock (_lock)
        {
            if (!Started || Game == null || Finished) { c.Error("Game not running"); return; }
            var res = Game.Apply(c.Seat, move);
            if (!res.Ok) { c.Error(res.Error ?? "Illegal move"); return; }
            if (Info.RealTime && !Game.IsOver) return; // state goes out on the tick
            if (Game.IsOver) FinishLocked();
            else BroadcastStateLocked();
        }
    }

    public void Chat(ClientConnection from, string text)
    {
        lock (_lock)
        {
            foreach (var p in _players) p.Send(new { t = "chat", from = from.Name, text });
        }
    }

    public void Leave(ClientConnection c)
    {
        lock (_lock)
        {
            var namesBefore = _players.Select(p => p.Name).ToArray();
            if (!_players.Remove(c)) return;
            c.Room = null;
            c.Seat = -1;
            if (Started && !Finished && Game != null && !Game.IsOver)
            {
                // One player left: they win by forfeit. Several left: the match is aborted. Either way they are told.
                if (_players.Count == 1)
                {
                    Record(_players[0].Name, namesBefore);
                }
                Finished = true;
                _ticker?.Cancel();
                // Release before notifying (as in FinishLocked) so the players can re-queue immediately.
                var remaining = _players.ToList();
                foreach (var p in remaining) { p.Room = null; p.Seat = -1; }
                _players.Clear();
                foreach (var p in remaining)
                {
                    if (remaining.Count == 1) p.Send(new { t = "forfeit", room = Id, winner = p.Name });
                    else p.Send(new { t = "aborted", room = Id, msg = c.Name + " left the match" });
                }
            }
            else if (!Started)
            {
                for (var i = 0; i < _players.Count; i++) _players[i].Seat = i;
                if (_players.Count < Info.MinPlayers)
                {
                    _countdownVersion++; // cancel; the next join that reaches the minimum starts a fresh countdown
                    _countdownScheduled = false;
                }
                BroadcastRoomLocked();
                if (_players.Count == 0) Finished = true;
            }
        }
    }

    private void FinishLocked()
    {
        if (Finished) return;
        Finished = true;
        _ticker?.Cancel();
        var winner = Game!.Winner >= 0 ? _players[Game.Winner].Name : null;
        Record(winner, _players.Select(p => p.Name).ToArray());
        // Release the players *before* the final state goes out, so a client that immediately
        // re-queues on 'over' is never told it is still in a room.
        var players = _players.ToList();
        foreach (var p in players) { p.Room = null; p.Seat = -1; }
        _players.Clear();
        SendState(players);
    }

    private void Record(string? winnerName, string[] names)
    {
        if (Game == null) return;
        _store.Record(new GameResultRecord(
            DateTime.UtcNow.ToString("o"), Info.Id, names, Game.Scores.ToArray(), winnerName, _clock.Elapsed.TotalSeconds));
    }

    private void BroadcastRoomLocked()
    {
        var names = _players.Select(p => p.Name).ToArray();
        foreach (var p in _players)
            p.Send(new { t = "room", id = Id, game = Info.Id, seat = p.Seat, players = names, started = Started, min = Info.MinPlayers, max = Info.MaxPlayers });
    }

    private void BroadcastStateLocked() => SendState(_players);

    private void SendState(IEnumerable<ClientConnection> recipients)
    {
        var g = Game!;
        var msg = new
        {
            t = "state", room = Id, game = Info.Id, turn = g.CurrentPlayer, over = g.IsOver,
            winner = g.Winner, scores = g.Scores, snapshot = g.Snapshot(),
        };
        foreach (var p in recipients) p.Send(msg);
    }
}

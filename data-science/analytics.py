"""Analytics over the MultiArena SQLite database.

  python analytics.py report                 # print leaderboards, Elo and per-game stats
  python analytics.py export ../frontend/data/stats.json   # JSON for the web dashboard
"""
import argparse
import json
import sqlite3
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_DB = ROOT / "database" / "multiarena.db"


def leaderboard(conn, game, top=10):
    rows = conn.execute(
        "SELECT name, games_played, wins, win_pct, avg_score FROM v_leaderboard "
        "WHERE game_id = ? ORDER BY wins DESC, win_pct DESC, name LIMIT ?",
        (game, top),
    ).fetchall()
    return [dict(zip(("name", "games", "wins", "win_pct", "avg_score"), r)) for r in rows]


def game_stats(conn):
    rows = conn.execute(
        "SELECT g.id, g.name, COUNT(m.id), COALESCE(ROUND(AVG(m.duration_sec), 2), 0), "
        "SUM(CASE WHEN m.id IS NOT NULL AND m.winner_id IS NULL THEN 1 ELSE 0 END) "
        "FROM games g LEFT JOIN matches m ON m.game_id = g.id GROUP BY g.id ORDER BY g.name"
    ).fetchall()
    return [
        {"id": r[0], "name": r[1], "matches": r[2], "avg_duration_sec": r[3], "draws": r[4] or 0}
        for r in rows
    ]


def elo_ratings(conn, game, k=32, start=1000.0):
    """Pairwise Elo: every player in a match is compared with every other player.
    A winner beats everyone else; with no winner everyone draws. Order is chronological."""
    ratings = defaultdict(lambda: start)
    matches = conn.execute(
        "SELECT id, winner_id FROM matches WHERE game_id = ? ORDER BY played_at, id", (game,)
    ).fetchall()
    for match_id, winner_id in matches:
        ps = [r[0] for r in conn.execute("SELECT player_id FROM match_players WHERE match_id = ?", (match_id,))]
        if len(ps) < 2:
            continue
        deltas = defaultdict(float)
        pairs = [(a, b) for i, a in enumerate(ps) for b in ps[i + 1:]]
        for a, b in pairs:
            ea = 1 / (1 + 10 ** ((ratings[b] - ratings[a]) / 400))
            if winner_id is None:
                sa = 0.5
            elif winner_id == a:
                sa = 1.0
            elif winner_id == b:
                sa = 0.0
            else:
                sa = 0.5  # neither of this pair won: treat as a draw between them
            scale = k / (len(ps) - 1)
            deltas[a] += scale * (sa - ea)
            deltas[b] += scale * ((1 - sa) - (1 - ea))
        for p, d in deltas.items():
            ratings[p] += d
    names = dict(conn.execute("SELECT id, name FROM players"))
    out = [{"name": names[p], "elo": round(r, 1)} for p, r in ratings.items()]
    return sorted(out, key=lambda x: -x["elo"])


def build_report(conn):
    games = [r[0] for r in conn.execute("SELECT id FROM games ORDER BY id")]
    return {
        "games": game_stats(conn),
        "leaderboards": {g: leaderboard(conn, g) for g in games},
        "elo": {g: elo_ratings(conn, g)[:10] for g in games},
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("command", choices=["report", "export"])
    ap.add_argument("out", nargs="?")
    ap.add_argument("--db", default=str(DEFAULT_DB))
    args = ap.parse_args()
    conn = sqlite3.connect(args.db)
    report = build_report(conn)
    if args.command == "export":
        if not args.out:
            ap.error("export needs an output path")
        Path(args.out).parent.mkdir(parents=True, exist_ok=True)
        Path(args.out).write_text(json.dumps(report, indent=2), encoding="utf-8")
        print(f"Wrote {args.out}")
        return
    for g in report["games"]:
        print(f"\n== {g['name']}: {g['matches']} matches, avg {g['avg_duration_sec']}s, {g['draws']} draws")
        for i, row in enumerate(report["leaderboards"][g["id"]], 1):
            print(f"  {i:>2}. {row['name']:<16} {row['wins']:>3}W / {row['games']:<3} ({row['win_pct']}%)  avg score {row['avg_score']}")


if __name__ == "__main__":
    main()

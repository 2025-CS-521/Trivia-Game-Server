"""Load the server's results.jsonl into the SQLite database (idempotent).

Usage: python import_results.py [--results ../results.jsonl] [--db ../database/multiarena.db]
"""
import argparse
import json
import sqlite3
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCHEMA = ROOT / "database" / "schema.sql"


def connect(db_path):
    conn = sqlite3.connect(db_path)
    conn.execute("PRAGMA foreign_keys = ON")
    conn.executescript(SCHEMA.read_text(encoding="utf-8"))
    return conn


def player_id(conn, name):
    conn.execute("INSERT OR IGNORE INTO players(name) VALUES (?)", (name,))
    return conn.execute("SELECT id FROM players WHERE name = ?", (name,)).fetchone()[0]


def import_file(conn, path):
    """Returns (imported, skipped). Skipped = duplicates or malformed lines."""
    imported = skipped = 0
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            try:
                r = json.loads(line)
                game, players, scores = r["game"], r["players"], r["scores"]
                if len(players) != len(scores):
                    raise ValueError("players/scores length mismatch")
                winner = r.get("winner")
                if winner is not None and winner not in players:
                    raise ValueError("winner not among players")
            except (KeyError, ValueError, json.JSONDecodeError):
                skipped += 1
                continue
            if conn.execute("SELECT 1 FROM games WHERE id = ?", (game,)).fetchone() is None:
                skipped += 1
                continue
            winner_id = player_id(conn, winner) if winner else None
            cur = conn.execute(
                "INSERT OR IGNORE INTO matches(game_id, played_at, duration_sec, winner_id) VALUES (?,?,?,?)",
                (game, r["ts"], float(r["durationSec"]), winner_id),
            )
            if cur.rowcount == 0:
                skipped += 1
                continue
            for seat, (name, score) in enumerate(zip(players, scores)):
                conn.execute(
                    "INSERT INTO match_players(match_id, player_id, seat, score) VALUES (?,?,?,?)",
                    (cur.lastrowid, player_id(conn, name), seat, int(score)),
                )
            imported += 1
    conn.commit()
    return imported, skipped


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--results", default=str(ROOT / "results.jsonl"))
    ap.add_argument("--db", default=str(ROOT / "database" / "multiarena.db"))
    args = ap.parse_args()
    conn = connect(args.db)
    imported, skipped = import_file(conn, args.results)
    print(f"Imported {imported} matches, skipped {skipped}.")


if __name__ == "__main__":
    main()

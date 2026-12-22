"""Fetch a short rules summary for each game from Wikipedia's REST API into the game_rules table.

  python scraper.py [--db ../database/multiarena.db]

Uses only the standard library. Network failures are reported per game and never abort the run.
"""
import argparse
import json
import sqlite3
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

from import_results import connect, ROOT

PAGES = {
    "tictactoe": "Tic-tac-toe",
    "connect4": "Connect_Four",
    "ludo": "Ludo_(board_game)",
    "archery": "Archery",
    "pong": "Pong",
    "chess": "Chess",
    "solitaire": "Klondike_(solitaire)",
}
API = "https://en.wikipedia.org/api/rest_v1/page/summary/"


def parse_summary(payload):
    """Extract (url, text) from a Wikipedia summary response; raises ValueError if unusable."""
    data = json.loads(payload)
    text = (data.get("extract") or "").strip()
    url = data.get("content_urls", {}).get("desktop", {}).get("page")
    if not text or not url:
        raise ValueError("response has no extract/url")
    return url, text


def fetch(title, timeout=10):
    req = urllib.request.Request(API + urllib.parse.quote(title), headers={"User-Agent": "MultiArena-scraper/1.0"})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.read().decode("utf-8")


def store(conn, game_id, url, text):
    conn.execute(
        "INSERT INTO game_rules(game_id, source_url, summary, fetched_at) VALUES (?,?,?,?) "
        "ON CONFLICT(game_id) DO UPDATE SET source_url=excluded.source_url, summary=excluded.summary, fetched_at=excluded.fetched_at",
        (game_id, url, text, datetime.now(timezone.utc).isoformat()),
    )
    conn.commit()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--db", default=str(ROOT / "database" / "multiarena.db"))
    args = ap.parse_args()
    conn = connect(args.db)
    ok = 0
    for game_id, title in PAGES.items():
        try:
            url, text = parse_summary(fetch(title))
            store(conn, game_id, url, text)
            ok += 1
            print(f"ok   {game_id}")
        except (urllib.error.URLError, TimeoutError, ValueError, json.JSONDecodeError) as e:
            print(f"FAIL {game_id}: {e}")
    print(f"{ok}/{len(PAGES)} fetched")


if __name__ == "__main__":
    main()

import json
import sqlite3
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import analytics  # noqa: E402
import import_results  # noqa: E402
import scraper  # noqa: E402


def write_results(path, rows):
    Path(path).write_text("\n".join(json.dumps(r) for r in rows) + "\n", encoding="utf-8")


def row(game, players, scores, winner, ts, dur=1.0):
    return {"ts": ts, "game": game, "players": players, "scores": scores, "winner": winner, "durationSec": dur}


class PipelineTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.db = str(Path(self.tmp.name) / "t.db")
        self.res = str(Path(self.tmp.name) / "r.jsonl")
        self.conn = import_results.connect(self.db)

    def tearDown(self):
        self.conn.close()
        self.tmp.cleanup()

    def test_import_is_idempotent_and_skips_bad_lines(self):
        rows = [
            row("tictactoe", ["a", "b"], [1, 0], "a", "2026-01-01T00:00:00Z"),
            row("tictactoe", ["a", "b"], [0, 1], "b", "2026-01-01T00:01:00Z"),
        ]
        write_results(self.res, rows)
        with open(self.res, "a", encoding="utf-8") as f:
            f.write("not json\n")
            f.write(json.dumps(row("nogame", ["a"], [1], "a", "x")) + "\n")
            f.write(json.dumps(row("ludo", ["a", "b"], [1], "a", "y")) + "\n")  # length mismatch
        self.assertEqual(import_results.import_file(self.conn, self.res), (2, 3))
        self.assertEqual(import_results.import_file(self.conn, self.res), (0, 5))  # all duplicates/bad
        self.assertEqual(self.conn.execute("SELECT COUNT(*) FROM matches").fetchone()[0], 2)

    def test_leaderboard_and_draws(self):
        write_results(self.res, [
            row("connect4", ["a", "b"], [1, 0], "a", "2026-01-01T00:00:00Z"),
            row("connect4", ["a", "b"], [1, 0], "a", "2026-01-01T00:01:00Z"),
            row("connect4", ["a", "b"], [0, 0], None, "2026-01-01T00:02:00Z"),
        ])
        import_results.import_file(self.conn, self.res)
        lb = analytics.leaderboard(self.conn, "connect4")
        self.assertEqual(lb[0]["name"], "a")
        self.assertEqual(lb[0]["wins"], 2)
        self.assertEqual(lb[0]["games"], 3)
        self.assertEqual(lb[1]["wins"], 0)
        stats = {g["id"]: g for g in analytics.game_stats(self.conn)}
        self.assertEqual(stats["connect4"]["draws"], 1)
        self.assertEqual(stats["ludo"]["matches"], 0)
        self.assertEqual(stats["ludo"]["draws"], 0)

    def test_elo_rewards_winner_and_is_zero_sum(self):
        rows = [row("pong", ["a", "b"], [7, 3], "a", f"2026-01-01T00:0{i}:00Z") for i in range(5)]
        write_results(self.res, rows)
        import_results.import_file(self.conn, self.res)
        elo = {e["name"]: e["elo"] for e in analytics.elo_ratings(self.conn, "pong")}
        self.assertGreater(elo["a"], 1000)
        self.assertLess(elo["b"], 1000)
        self.assertAlmostEqual(elo["a"] + elo["b"], 2000, places=0)

    def test_elo_multiplayer_winner_gains(self):
        write_results(self.res, [row("ludo", ["a", "b", "c"], [4, 1, 2], "a", "2026-01-01T00:00:00Z")])
        import_results.import_file(self.conn, self.res)
        elo = {e["name"]: e["elo"] for e in analytics.elo_ratings(self.conn, "ludo")}
        self.assertGreater(elo["a"], elo["c"])
        self.assertGreater(elo["a"], elo["b"])

    def test_report_is_json_serialisable(self):
        write_results(self.res, [row("archery", ["a", "b"], [40, 30], "a", "2026-01-01T00:00:00Z")])
        import_results.import_file(self.conn, self.res)
        json.dumps(analytics.build_report(self.conn))

    def test_scraper_parse_and_store(self):
        payload = json.dumps({"extract": "Ludo is a strategy board game.", "content_urls": {"desktop": {"page": "https://x/Ludo"}}})
        url, text = scraper.parse_summary(payload)
        self.assertEqual(url, "https://x/Ludo")
        scraper.store(self.conn, "ludo", url, text)
        scraper.store(self.conn, "ludo", url, "updated")
        rows = self.conn.execute("SELECT summary FROM game_rules WHERE game_id='ludo'").fetchall()
        self.assertEqual(rows, [("updated",)])
        with self.assertRaises(ValueError):
            scraper.parse_summary(json.dumps({"extract": ""}))


if __name__ == "__main__":
    unittest.main()

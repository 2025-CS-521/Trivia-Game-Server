-- MultiArena SQLite schema. Load with: sqlite3 multiarena.db < schema.sql
-- (data-science/import_results.py does this for you.)
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS games (
    id          TEXT PRIMARY KEY,           -- 'tictactoe', 'ludo', ...
    name        TEXT NOT NULL,
    min_players INTEGER NOT NULL,
    max_players INTEGER NOT NULL,
    realtime    INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS players (
    id   INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL UNIQUE
);

CREATE TABLE IF NOT EXISTS matches (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    game_id      TEXT NOT NULL REFERENCES games(id),
    played_at    TEXT NOT NULL,             -- ISO-8601 UTC
    duration_sec REAL NOT NULL,
    winner_id    INTEGER REFERENCES players(id),   -- NULL = draw
    UNIQUE (game_id, played_at, duration_sec)       -- makes re-importing idempotent
);

CREATE TABLE IF NOT EXISTS match_players (
    match_id  INTEGER NOT NULL REFERENCES matches(id) ON DELETE CASCADE,
    player_id INTEGER NOT NULL REFERENCES players(id),
    seat      INTEGER NOT NULL,
    score     INTEGER NOT NULL,
    PRIMARY KEY (match_id, seat)
);

CREATE TABLE IF NOT EXISTS game_rules (
    game_id    TEXT PRIMARY KEY REFERENCES games(id),
    source_url TEXT NOT NULL,
    summary    TEXT NOT NULL,
    fetched_at TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_matches_game ON matches(game_id);
CREATE INDEX IF NOT EXISTS idx_mp_player ON match_players(player_id);

CREATE VIEW IF NOT EXISTS v_leaderboard AS
SELECT m.game_id,
       p.name,
       COUNT(*)                                            AS games_played,
       SUM(CASE WHEN m.winner_id = p.id THEN 1 ELSE 0 END) AS wins,
       ROUND(100.0 * SUM(CASE WHEN m.winner_id = p.id THEN 1 ELSE 0 END) / COUNT(*), 1) AS win_pct,
       ROUND(AVG(mp.score), 2)                             AS avg_score
FROM match_players mp
JOIN matches m ON m.id = mp.match_id
JOIN players p ON p.id = mp.player_id
GROUP BY m.game_id, p.id;

INSERT OR IGNORE INTO games (id, name, min_players, max_players, realtime) VALUES
    ('tictactoe', 'Tic-Tac-Toe',        2, 2, 0),
    ('connect4',  'Connect Four',        2, 2, 0),
    ('ludo',      'Ludo',                2, 4, 0),
    ('archery',   'Competitive Archery', 2, 4, 0),
    ('pong',      'Pong',                2, 2, 1),
    ('chess',     'Chess',               2, 2, 0),
    ('solitaire', 'Solitaire (Klondike)', 1, 1, 0);

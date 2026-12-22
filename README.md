# MultiArena

A multiplayer game arena: a **C# TCP server** with server-authoritative game rules, **Unity** clients for seven games plus an offline talking pet, bots, a SQLite results pipeline with analytics, and a leaderboard web page.

| Game | Players | Type |
|---|---|---|
| Tic-Tac-Toe | 2 | turn-based |
| Connect Four | 2 | turn-based |
| Ludo | 2-4 | classic cross board, dice on the server |
| Chess | 2 | full rules incl. castling, en passant, promotion, draws |
| Competitive Archery | 2-4 | turn-based, wind + steadiness meter |
| Pong | 2 | real-time (server ticks at 60 Hz) |
| Solitaire (Klondike) | 1 | single-player, scores on the leaderboard |
| Mochi the Echo Fox | 1 | offline virtual pet that repeats what you say (microphone) |

## Platforms

MultiArena is **not a phone-only app**. The Unity project runs on a laptop/desktop (Windows, macOS, Linux) with mouse and keyboard, and
the same code also builds for Android/iOS. On a laptop: every game is playable with the mouse; Ludo also has keyboard shortcuts
(Space = roll, 1-4 = move a token) and Pong uses W/S or the arrow keys. The server is a normal .NET console program.

## Quick start

```bash
# 1. server (needs the .NET SDK, 10.0)
dotnet run --project src/MultiArena.Server            # TCP 7777, UDP discovery 7778, results -> results.jsonl

# 2. play: open unity/MultiArena in Unity 2022.3 LTS (see unity/README.md), press Play

# 3. or fill the lobby with bots
dotnet run --project src/MultiArena.Tools -- bot --game connect4 --count 2
dotnet run --project src/MultiArena.Tools -- discover

# 4. tests
dotnet test src/MultiArena.sln
cd data-science && python -m unittest discover -s tests
```

## Layout

```
.github/workflows/ci.yml   build + test (.NET and Python)
database/schema.sql        SQLite schema, leaderboard view
data-science/              import_results.py, analytics.py (Elo, win rates), scraper.py, experiments/
docs/                      protocol.md (wire format), architecture.md
frontend/                  leaderboard dashboard (static; reads data/stats.json)
src/MultiArena.Core/       game rules only, no I/O
src/MultiArena.Server/     sockets, rooms, matchmaking, tick loop, result log
src/MultiArena.Tools/      LAN discovery + AI bots
tests/MultiArena.Tests/    xunit: rules, TCP integration, Unity networking layer
unity/MultiArena/          the Unity project (all UI built in code, no scenes/prefabs to author)
```

## Data pipeline

```bash
cd data-science
python import_results.py --results ../results.jsonl      # -> ../database/multiarena.db (idempotent)
python analytics.py report
python analytics.py export ../frontend/data/stats.json    # then: cd ../frontend && python -m http.server
python scraper.py                                         # optional: fetch rules summaries (needs internet)
```

See [docs/protocol.md](docs/protocol.md) for the wire protocol and [docs/architecture.md](docs/architecture.md) for the design.

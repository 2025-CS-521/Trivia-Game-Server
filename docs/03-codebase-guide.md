# 3. Code base guide

A map of the whole project: what each part does, how the parts connect, and where to look. For message formats see
[protocol.md](protocol.md). For the network faults and fixes see [01-issues.md](01-issues.md) and [02-solutions.md](02-solutions.md).

The repository is called *Trivia-Game-Server*, but the product is **MultiArena** and it contains no trivia game.

**Contents:** [Big picture](#1-the-big-picture) · [Start-up](#2-from-connect-to-game-over) · [Server](#3-the-server) ·
[Games](#4-the-game-rules) · [Unity client](#5-the-unity-client) · [Tools](#6-command-line-tools) · [Data](#7-results-database-and-dashboard) ·
[Tests](#8-tests) · [Every file](#9-every-file) · [Adding a game](#10-adding-a-game) · [Demo](#11-running-a-demo)

---

## 1. The big picture

```mermaid
flowchart LR
    subgraph Players
        U[Unity client]
        B[Bot]
    end
    subgraph Server[MultiArena.Server]
        A[ArenaServer<br/>connections, matchmaking]
        R[Room<br/>one match]
        G[MultiArena.Core<br/>game rules]
        RS[ResultStore]
    end
    subgraph Offline[Data pipeline, run by hand]
        I[import_results.py]
        DB[(SQLite)]
        AN[analytics.py]
        F[Web leaderboard]
    end
    U <-->|TCP 7777, JSON lines| A
    B <-->|TCP 7777, JSON lines| A
    U -.->|UDP 7778, find servers| A
    A --> R --> G
    R --> RS -->|results.jsonl| I --> DB --> AN -->|stats.json| F
```

Three rules explain most of the design:

1. **The server decides, the client displays.** A client sends "I want to play cell 4". The server checks it and replies with the full state.
2. **Rules know nothing about networking.** `MultiArena.Core` has no sockets or files, so rules can be tested directly.
3. **Every game uses the same messages.** Only the move (`m`) and the `snapshot` differ between games.

## 2. From Connect to game over

```mermaid
sequenceDiagram
    actor P as Player
    participant C as Unity client
    participant S as ArenaServer
    participant R as Room
    participant G as Game rules
    P->>C: Connect
    C->>S: open TCP connection
    S-->>C: welcome (temporary name)
    C->>S: hello {name}
    S-->>C: welcome {name}
    C->>S: games
    S-->>C: games [7 entries]
    P->>C: Quick Match
    C->>S: quick {game}
    S->>R: find an open room or create one, then join
    R-->>C: room {seat, players}
    Note over R: enough players: create the game
    R-->>C: state {turn, snapshot}
    loop until over
        P->>C: click
        C->>S: move {m}
        S->>R: HandleMove
        R->>G: Apply(seat, move)
        alt legal
            R-->>C: state, to every player
        else illegal
            R-->>C: error, to the sender only
        end
    end
    R-->>C: state {over: true, winner}
```

## 3. The server

```mermaid
classDiagram
    class ArenaServer {
        +Start(udpPort)
        +Handle(client, message)
        -AcceptLoop()
        -ClientLoop(client)
        -DiscoveryLoop()
    }
    class ClientConnection {
        +Id
        +Name
        +Seat
        +Send(message)
        +Close()
        -WriteLoop()
    }
    class Room {
        +TryJoin(client) bool
        +Start(client)
        +HandleMove(client, move)
        +Leave(client)
        +Chat(client, text)
        -TickLoop()
    }
    class ResultStore {
        +Record(result)
        +Leaderboard(game)
    }
    class GameRegistry {
        +All
        +Find(id)
        +Create(id, players, seed)
    }
    class IGame {
        <<interface>>
        +Apply(seat, move) MoveResult
        +Tick(dt)
        +Snapshot()
        +CurrentPlayer
        +IsOver
        +Winner
        +Scores
    }
    ArenaServer "1" o-- "many" Room
    ArenaServer "1" --> "many" ClientConnection
    Room "1" o-- "1..4" ClientConnection
    Room --> IGame
    Room --> ResultStore
    Room ..> GameRegistry : creates the game
```

| Class | Responsibility |
|---|---|
| `Program` | Reads options, starts the server, prints the addresses to connect to |
| `ArenaServer` | Accepts connections, parses lines, routes messages, finds rooms, answers LAN searches |
| `ClientConnection` | One player: name, seat, send queue |
| `Room` | One match: seats, countdown, turns, real-time ticking, forfeit, results |
| `ResultStore` | Keeps results in memory for leaderboards and appends them to `results.jsonl` |

**Server options:** `--port 7777`, `--udp 7778`, `--results results.jsonl`, `--name MultiArena`, `--lobby-seconds 8`

### The life of a room

```mermaid
stateDiagram-v2
    [*] --> Waiting: first player joins
    Waiting --> Countdown: minimum reached, not full
    Countdown --> Waiting: drops below minimum
    Waiting --> Playing: full
    Countdown --> Playing: full, 8 s passed, or host starts
    Waiting --> Finished: everyone left
    Playing --> Finished: win or draw
    Playing --> Finished: one player remains (forfeit)
    Playing --> Finished: player leaves, 2+ remain (aborted)
    Finished --> [*]: removed when the next room is created
```

### What runs at the same time

| Task | How many | Job |
|---|---|---|
| `AcceptLoop` | 1 | Wait for new connections |
| `DiscoveryLoop` | 1 | Answer UDP searches |
| `ClientLoop` | 1 per player | Read and handle that player's messages |
| `WriteLoop` | 1 per player | Send that player's queue |
| `TickLoop` | 1 per Pong match | Move the ball about 60 times a second, send every second tick |

Shared data is protected by the room lock (one match), `_matchLock` (finding or creating a room must be a single step) and the store lock.

## 4. The game rules

Every game implements `IGame`. All are turn-based except Pong.

| Game | File | Players | Move | Notes |
|---|---|---|---|---|
| Tic-Tac-Toe | `TicTacToe.cs` | 2 | `{"cell":0-8}` | Checks 8 winning lines |
| Connect Four | `ConnectFour.cs` | 2 | `{"col":0-6}` | Counts outwards from the new disc in 4 directions |
| Ludo | `Ludo.cs` | 2-4 | `roll`, then `move` + token | Server rolls the dice |
| Archery | `Archery.cs` | 2-4 | `{"x","y","steady"}` | Landing point = aim + wind + wobble |
| Pong | `Pong.cs` | 2 | `{"dir":-1,0,1}` | Real time, first to 7 |
| Chess | `Chess.cs` | 2 | `{"from","to"}` or resign | Full rules, including draws |
| Solitaire | `Solitaire.cs` | 1 | `draw`, or `move` from/to | Klondike, draw one |

**Ludo: how a token travels**

```mermaid
flowchart LR
    B["Base (-1)"] -->|roll a 6| R["Ring (0 to 50)"] --> L["Home lane (51 to 55)"] -->|exact roll| H["Home (56)"]
    R -->|captured on an unsafe square| B
```

A six gives another roll, but three in a row lose the turn. Each colour starts 13 squares after the previous one; with two players they
start 26 apart, on opposite corners.

**Chess: how legal moves are found**

```mermaid
flowchart LR
    P[Generate every piece movement] --> D[Make the move] --> K{Own king attacked?}
    K -->|yes| X[Discard] --> U[Undo]
    K -->|no| L[Keep] --> U
```

This one test handles pins, checks and illegal king moves together. The generator is verified with **perft**: counting all positions to a
given depth and comparing with published numbers.

**Pong: why physics runs in small steps.** `Tick(dt)` splits time into steps of 1/120 s. With one large step, a fast ball could jump past
a paddle without touching it (called *tunnelling*).

## 5. The Unity client

The whole interface is created by code. The scene contains only a camera, and `AppController` starts itself.

```mermaid
stateDiagram-v2
    [*] --> ConnectScreen
    ConnectScreen --> LobbyScreen: welcome received
    LobbyScreen --> GameScreen: match starts
    GameScreen --> LobbyScreen: leave, play again, back to lobby
    LobbyScreen --> EchoPetScreen: visit Mochi
    EchoPetScreen --> LobbyScreen: back, still connected
    EchoPetScreen --> ConnectScreen: back, connection lost
    LobbyScreen --> ConnectScreen: disconnect
    GameScreen --> ConnectScreen: connection lost
```

**Threads.** Unity objects may only be used on the main thread, so messages cross over through a queue:

```mermaid
flowchart LR
    S[Server] --> T[Reader thread] --> Q[(ConcurrentQueue)] --> P["Pump(), called from Update()"] --> H[AppController.Handle] --> V[Current screen]
    V -->|Send| S
```

```mermaid
classDiagram
    class ScreenBase {
        <<abstract>>
        +Build()
        +OnMessage(msg)
        +Update(dt)
    }
    class GameView {
        <<abstract>>
        +Build()
        +OnState(state)
        #SendMove(move)
    }
    AppController --> ArenaClient
    AppController --> ScreenBase : shows one
    ScreenBase <|-- ConnectScreen
    ScreenBase <|-- LobbyScreen
    ScreenBase <|-- GameScreen
    ScreenBase <|-- EchoPetScreen
    ConnectScreen --> LanDiscovery
    GameScreen --> GameView
    GameView <|-- TicTacToeView
    GameView <|-- ConnectFourView
    GameView <|-- LudoView
    GameView <|-- ChessView
    GameView <|-- ArcheryView
    GameView <|-- PongView
    GameView <|-- SolitaireView
    LudoView --> LudoBoard
```

* **Game views** draw the latest snapshot and send clicks. They hold no rules, so they cannot disagree with the server.
* **`JNode`** reads JSON safely: a missing key gives 0, an empty string or false instead of an exception.
* **`Ui`** creates buttons, cards and sprites. Shapes are calculated pixel by pixel, so there are no image files.
* **Mochi** works offline. It records 3 seconds from the microphone and plays them back at 1.55x pitch. Food, joy and energy are saved in
  `PlayerPrefs`.

## 6. Command-line tools

| Command | Purpose |
|---|---|
| `dotnet run --project src/MultiArena.Tools -- discover` | List servers on the LAN |
| `dotnet run --project src/MultiArena.Tools -- bot --game ludo --count 2 --games 1` | Add computer players |

Bots mostly choose a random legal move. In Archery they aim against the wind, and in Pong they follow the ball imperfectly. There is no
Solitaire bot, because it is a one-player game.

## 7. Results, database and dashboard

```mermaid
erDiagram
    games ||--o{ matches : "played as"
    games ||--o| game_rules : "described by"
    matches ||--|{ match_players : has
    players ||--o{ match_players : "takes a seat"
    players |o--o{ matches : wins
    games {
        text id PK
        text name
        int min_players
        int max_players
        int realtime
    }
    players {
        int id PK
        text name UK
    }
    matches {
        int id PK
        text game_id FK
        text played_at
        real duration_sec
        int winner_id FK "NULL = no winner"
    }
    match_players {
        int match_id PK
        int seat PK
        int player_id FK
        int score
    }
    game_rules {
        text game_id PK
        text source_url
        text summary
        text fetched_at
    }
```

The view `v_leaderboard` calculates games played, wins, win percentage and average score.

| Script | Job |
|---|---|
| `import_results.py` | Loads `results.jsonl`. *Idempotent*: importing twice adds nothing twice, thanks to a `UNIQUE` rule on matches |
| `analytics.py` | `report` prints statistics; `export` writes `stats.json` for the web page |
| `scraper.py` | Optional: fetches a short description of each game from Wikipedia |
| `experiments/demo_elo.py` | Simulates how quickly Elo separates a strong player from a weak one |

**Elo in short.** Expected score `E = 1 / (1 + 10^((opponent - you) / 400))`, then `new = old + 32 x (actual - E)`. Beating a stronger
player earns more. With three or four players, each pair is compared.

**Two separate leaderboards:** *Top 10* in the game comes live from the server. The web page shows whatever was last exported by hand.

## 8. Tests

| File | Covers |
|---|---|
| `TicTacToeTests`, `ConnectFourTests`, `LudoTests`, `ArcheryTests`, `PongTests`, `SolitaireTests`, `ChessTests` | Rules of each game |
| `LudoBoardTests` | Where tokens are drawn on the board |
| `ServerIntegrationTests` | Real TCP clients: matchmaking, moves, forfeit, results |
| `UnityClientTests` | The Unity networking code and JSON parser against the real server |
| `NetworkResilienceTests` | The faults in [01-issues.md](01-issues.md): lost, frozen and leaving players, bad input, locked file |
| `data-science/tests/test_pipeline.py` | Import, leaderboard, Elo, scraper parsing |

The test project compiles the Unity `Net` folder directly, so the real client code is tested without Unity. GitHub Actions
(`.github/workflows/ci.yml`) runs the .NET and Python tests on every push to `main` and on pull requests. Screens and buttons are not
covered by automated tests.

## 9. Every file

| Path | Purpose |
|---|---|
| **`src/MultiArena.Core/`** | |
| `IGame.cs` | The game interface, move results, safe JSON reading, list of games |
| `Games/*.cs` | One class per game (section 4) |
| **`src/MultiArena.Server/`** | |
| `Program.cs`, `ArenaServer.cs`, `ClientConnection.cs`, `Room.cs`, `ResultStore.cs` | Section 3 |
| **`src/MultiArena.Tools/`** | |
| `Program.cs`, `Bot.cs`, `Discovery.cs` | Command line, computer player, LAN search |
| `src/MultiArena.sln` | Opens all .NET projects together |
| **`unity/MultiArena/Assets/`** | |
| `Editor/ProjectSetup.cs` | Creates the main scene and window settings when the project is first opened |
| `Scripts/Net/ArenaClient.cs` | TCP client with heartbeat, and LAN discovery |
| `Scripts/Net/MiniJson.cs` | JSON reader and writer |
| `Scripts/App/AppController.cs` | Entry point: screens, message routing, toasts, background |
| `Scripts/App/ConnectScreen.cs`, `LobbyScreen.cs`, `GameScreen.cs`, `EchoPetScreen.cs` | The four screens |
| `Scripts/App/GameCatalog.cs` | Colour, title and icon of each game |
| `Scripts/Games/GameView.cs` | Base class for game screens, and the factory that creates them |
| `Scripts/Games/*View.cs`, `LudoBoard.cs` | One view per game, and the Ludo board geometry |
| `Scripts/UI/Ui.cs`, `Fx.cs`, `Kb.cs` | Interface building blocks, particles, keyboard input |
| `Packages/manifest.json`, `ProjectSettings/ProjectVersion.txt` | Unity packages and version |
| **Other files** | |
| `run.bat` | Windows menu to start the server, the game and bots |
| `database/schema.sql` | Tables, view and the list of games |
| `data-science/` | Section 7 |
| `frontend/index.html`, `frontend/data/stats.json` | Web leaderboard and its data |
| `tests/MultiArena.Tests/` | Section 8 |
| `.github/workflows/ci.yml` | Automatic build and tests |
| `.vscode/` | Editor settings and build tasks |

## 10. Adding a game

A trivia game, for example, would need:

1. `src/MultiArena.Core/Games/Trivia.cs`, implementing `IGame`.
2. Two entries in `GameRegistry` (`IGame.cs`): one in `Infos`, one in `Create`.
3. Tests for its rules.
4. `TriviaView.cs` in Unity, plus a line in `GameViews.Create` (`GameView.cs`).
5. A colour, title and icon in `GameCatalog.cs`.
6. A row in `database/schema.sql`; without it the import skips the game's results.

The server, rooms, matchmaking and protocol stay unchanged. `Snapshot()` is sent to everyone, so it must never contain the correct answer
while a question is open.

## 11. Running a demo

1. Start the server and note the addresses it prints:

   ```powershell
   dotnet run --project src/MultiArena.Server
   ```

2. Open `unity/MultiArena` in Unity and press **Play**. On the same PC connect to `127.0.0.1`; on another laptop type the LAN address.
3. No second player? In a new terminal:

   ```powershell
   dotnet run --project src/MultiArena.Tools -- bot --game tictactoe
   ```

**Before the viva,** try it with the actual second laptop on the actual network, and have a phone hotspot ready as a backup.

| Problem | Likely cause |
|---|---|
| "no server is running at that address and port" | Server not started, or wrong port |
| "no answer. Check the address and the host's firewall" | Firewall, wrong address, or Wi-Fi that isolates devices |
| "Cannot listen on TCP port 7777" | An old server window is still open |
| Match never starts | A second player is needed: start a bot |

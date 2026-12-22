# Architecture

```mermaid
flowchart LR
  subgraph Clients
    U[Unity clients<br/>unity/MultiArena]
    B[Bots<br/>MultiArena.Tools]
  end
  U -- TCP JSON lines --> S
  B -- TCP JSON lines --> S
  U -. UDP discovery .-> S
  subgraph S[MultiArena.Server]
    A[ArenaServer<br/>routing, matchmaking] --> R[Room<br/>lock, tick loop]
    R --> G[MultiArena.Core<br/>IGame implementations]
    R --> RS[ResultStore<br/>results.jsonl]
  end
  RS --> I[data-science<br/>import_results.py] --> DB[(SQLite<br/>database/)]
  DB --> AN[analytics.py] --> F[frontend/<br/>leaderboards]
  SC[scraper.py] --> DB
```

* **MultiArena.Core** – pure rules, no I/O. `IGame` + one class per game. Fully unit-tested.
* **MultiArena.Server** – sockets, rooms, matchmaking, 60 Hz tick loop for real-time games, result log.
* **MultiArena.Tools** – `discover` and `bot` commands; bots speak the same protocol as Unity.
* **unity/MultiArena** – the games' front-ends. All logic that matters is on the server; Unity renders snapshots and sends intent.
* **tests/MultiArena.Tests** – xunit: game rules plus TCP integration tests.

Design decisions
* Server-authoritative so clients cannot cheat on rules and every game can be tested without Unity.
* One generic protocol: a new game = one `IGame` class + one registry line + one Unity screen.
* Room-level locking: all state mutation for a room happens under that room's lock, final state is sent after players are released so clients can re-queue instantly.

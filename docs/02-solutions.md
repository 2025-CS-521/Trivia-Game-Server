# 2. Solutions, and how to explain them in the viva

Each section matches an issue in [01-issues.md](01-issues.md): **the fix**, **why it works**, and **a likely question** with an answer.
Do not memorise the wording. Open the named file, find the code, and be able to say what would happen without it.

## The one-minute summary

> MultiArena is a client-server game. The server owns the rules, and clients send what they want to do. They talk over TCP, with one
> JSON object per line. The games worked on one machine but failed on real networks, because the code assumed that messages arrive
> instantly, that a lost connection always announces itself, and that every client keeps reading. I reproduced the failures with tests,
> then fixed them using message ordering, a heartbeat, and a separate send queue for each client.

## Five ideas to know first

| Idea | Meaning | Used in |
|---|---|---|
| **TCP is an ordered byte stream** | Bytes arrive in order or not at all, but there are no message boundaries. We add `\n` to mark them. | Protocol, Issue 1 |
| **Server-authoritative** | The server decides what is legal; the client only displays. A modified client cannot make an illegal move. | Whole design |
| **Latency** | A message takes time to travel, so both sides always act on slightly old information. | Issue 1 |
| **Race condition** | The result depends on which of two things happens first. | Issues 1, 12 |
| **Lock (mutual exclusion)** | Only one thread at a time may change a room. Keep locks short, and never wait for the network inside one. | Issue 5 |

---

## Solution 1: ignore the old room until the server confirms

**Files:** `AppController.cs` (`LeaveRoom`, `Handle`), `PongView.cs`

**Fix.** Leaving now goes through `LeaveRoom()`, which counts an unconfirmed leave. Until the matching `left` arrives, the client drops
`room`, `state`, `forfeit` and `aborted` messages. Pong also stops sending paddle moves once the match is over.

```mermaid
sequenceDiagram
    participant C as Unity client
    participant S as Server
    C->>S: leave
    Note over C: lobby shown, unconfirmed leaves = 1
    S-->>C: state #100
    Note over C: dropped
    S-->>C: left
    Note over C: unconfirmed leaves = 0
    C->>S: quick (new match)
    S-->>C: room, state (accepted)
```

**Why it works.** TCP preserves order. Everything the server sent before `left` belongs to the old room, and everything after it is
new. So `left` is an exact dividing line, whatever the delay.

**Q: Why not wait half a second before showing the lobby?**
A delay is a guess: too short on a slow network, wasteful on a fast one. The confirmation is correct at any speed.

**Q: Why a counter and not a true/false flag?**
The server answers every `leave` with one `left`. With two quick leaves, a flag would be cleared by the first answer.

## Solution 2: make the server reachable, and say what is wrong

**Files:** `Program.cs`, `ArenaClient.cs` (`Explain`)

**Fix.** The server prints the addresses other players should type and a firewall reminder. The client turns socket error codes into
advice: *refused* means nothing is listening there; *timed out* usually means a firewall or the wrong address.

**Setup on the host PC** (the program cannot safely do this itself). Run once in PowerShell **as administrator**:

```powershell
New-NetFirewallRule -DisplayName "MultiArena TCP" -Direction Inbound -Action Allow -Protocol TCP -LocalPort 7777 -Profile Private
```

```powershell
New-NetFirewallRule -DisplayName "MultiArena UDP" -Direction Inbound -Action Allow -Protocol UDP -LocalPort 7778 -Profile Private
```

These apply only to networks marked *Private*, so mark your home Wi-Fi as Private in Windows Settings. Do not open the ports on
public Wi-Fi. University Wi-Fi often blocks device-to-device traffic completely; a phone hotspot usually avoids that.

**Q: What is the difference between 127.0.0.1, 192.168.x.x and 0.0.0.0?**
`127.0.0.1` is this same computer. `192.168.x.x` is a private address inside one LAN. `0.0.0.0` (`IPAddress.Any`) is used by a server
to mean "listen on all my network cards"; nobody connects *to* it.

**Q: Can people play over the internet?**
Not by default. The router's NAT hides the PC, so you would need port forwarding, a VPN or a cloud server. The traffic is also
unencrypted and there are no accounts, so that should be addressed before public hosting.

## Solution 3: always tell the players who remain

**Files:** `Room.cs` (`Leave`), `GameScreen.cs`, `Bot.cs`

**Fix.** The decision now depends on how many players are *left*, not on the game's maximum.

| Players left | Message | Result |
|---|---|---|
| 1 | `forfeit` | They win, and it is recorded |
| 2 or 3 | `aborted` (new) | Match ends, no winner, not recorded |

**Why it works.** The old code asked "is this a two-player *game*?" when it needed "is there one player *left*?".

**Q: Why not let the other three continue?**
The rules classes have fixed seats, so turns would still reach the empty seat. Supporting it means adding "remove a player" to `IGame`
and to each game. Ending the match clearly was the smaller, safer change. It is a good future improvement.

## Solution 4: heartbeat on the client, keepalive on the server

**Files:** `ArenaClient.cs` (`Pump`, `Heartbeat`), `ClientConnection.cs`

**Fix.** The client sends `ping` every 3 seconds. If nothing at all arrives within 8 seconds of an unanswered ping, it reports the
connection as lost. The server turns on **TCP keepalive**, where the operating system checks quiet connections: after 10 seconds
idle, then every 3 seconds, giving up after 3 failures (about 20 seconds).

**Why it works.** TCP can only detect a dead peer when it tries to send something. Both methods make sure something is sent.

**Q: Why two methods?**
The client's heartbeat also proves that the server *program* is answering, not only its machine. On the server, keepalive needs no
co-operation, so bots and older clients work without changes.

**Q: Why not count from the last received message?**
If Unity pauses for a minute, no pings are sent, so silence is normal. Counting from an unanswered *ping* avoids a false alarm.

## Solution 5: one send queue per client

**File:** `ClientConnection.cs`

**Fix.** `Send` now only places the message in a bounded queue (`Channel<string>`, 1024 messages), which never blocks. A background task
for each client takes messages out and writes them to the socket. If a queue fills up, that client is disconnected.

```mermaid
flowchart LR
    R[Room, holding its lock] -->|instant| QA[Queue A] --> WA[Writer A] --> A[Healthy player]
    R -->|instant| QB[Queue B] --> WB[Writer B, blocked] -.-> B[Frozen player]
```

**Why it works.** This is the *producer-consumer* pattern. The waiting happens in the frozen player's own writer, outside the lock.

**Q: Why limit the queue?**
Without a limit, a frozen client would use more and more memory until the server ran out.

**Q: Does the queue change the order?**
No. It is first-in first-out with a single writer, so Solution 1 still holds.

## Solution 6: a storage problem must not break a match

**File:** `ResultStore.cs`

**Fix.** File errors are caught inside the store. The result stays in memory, so leaderboards are right, and unsaved lines are written
again with the next result.

**Why it works.** *Failure isolation*: saving history is less important than the live match, so it must not be able to stop it.

**Q: Can a result still be lost?**
Yes, if the server stops before the file is unlocked and another match finishes. A database would be the next step.

## Solution 7: a countdown that can be cancelled and restarted

**File:** `Room.cs` (`ScheduleStartLocked`)

**Fix.** Each countdown has a version number. If the lobby drops below the minimum, the number goes up. When a countdown ends it starts
the game only if its number is still current, and a new join starts a fresh one.

**Q: Why a number and not a flag?**
An old timer can fire after a new one has started. The number shows which one is out of date.

## Solution 8: bad input gets an error, not a disconnect

**File:** `ArenaServer.cs` (`ClientLoop`)

**Fix.** Text that cannot be decoded is handled the same way as invalid JSON: the client gets `error`, and the connection continues.

**Why it works.** Anything from the network is untrusted, so each message is validated on its own.

## Solution 9: one guard for the lobby

**File:** `AppController.cs` (`Show`)

**Fix.** Any request for the lobby without a connection opens the connect screen, with a reason. The check is in one place, so no
caller can forget it.

## Solution 10: a clear message when the port is busy

**File:** `Program.cs`

**Fix.** The server explains that the port is in use, suggests `--port`, and exits with code 1.

**Q: Why can't two programs share a port?**
The port is how the operating system decides which program receives the data.

## Solution 11: search every network card

**Files:** `ArenaClient.cs` (`LanDiscovery`), `Discovery.cs`

**Fix.** The search also sends to each adapter's own broadcast address, and one failed send no longer stops the rest. The command-line
tool now reuses the same code.

**How the address is calculated:** `broadcast = ip OR (NOT mask)`. For `192.168.1.20` with mask `255.255.255.0` it is `192.168.1.255`.

**Q: Why UDP here and TCP for the game?**
TCP needs a known address, and finding it is the whole point. UDP can broadcast to everyone. If a packet is lost, search again. Moves
must not be lost, so the game uses TCP.

## Solution 12: smaller races and leaks

**Files:** `ArenaServer.cs`, `ArenaClient.cs`

* `c.Room` is copied to a local variable, then checked and used, so it cannot change in between.
* A disconnect is reported once per connection, by whichever thread notices first.
* The socket is always closed when a connection attempt ends.

## Solution 13: screen layout

**Files:** `LobbyScreen.cs`, `AppController.cs`, `ChessView.cs`

**Fix.** Card sizes now fit beside the leaderboard, titles shrink to one line, and descriptions have room for three lines.
Opening a game clears old messages, and chess coordinates follow the board when it is flipped for Black.

---

## More questions to expect

**Why TCP and not UDP for Pong?** Fast games often use UDP, because one lost packet makes TCP hold back everything behind it. Here one
simple protocol serves all seven games, and on a LAN that delay is rarely noticeable.

**How does the server handle many players?** Each connection has an asynchronous read loop, so waiting uses no thread. Each room has its
own lock, so rooms do not block each other.

**Why can't Unity objects be changed from the network thread?** Unity's API works only on the main thread. The reader thread puts
messages in a `ConcurrentQueue`, and `Pump()` handles them from `Update()`.

**Can a player cheat?** Not on rules or dice, which are on the server. But Archery's `steady` value comes from the client, so a modified
client could always claim perfect steadiness.

**How did you test this?** Regression tests that fail on the original code and pass now, plus a build of the real Unity client playing
matches through a proxy that adds delay.

## Known limits (say these before you are asked)

* No reconnecting to a match: a lost connection is a forfeit.
* No turn timer: a connected player can refuse to move.
* No accounts, passwords or encryption. Names are not unique, so two players called "Ali" share leaderboard results.
* A very long line without `\n` is read into memory before the 16 KiB limit is checked, so a hostile client could waste memory.
* Desktop only has been tested. WebGL cannot work, because browsers do not allow raw TCP sockets.

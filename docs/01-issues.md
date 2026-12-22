# 1. Network issues found

Read this first, then [02-solutions.md](02-solutions.md) (the fix and the theory behind each one).

**Starting point.** The server, the rules and the basic protocol were healthy: all 82 .NET tests and 6 Python tests passed.
The faults were in what happens when the network is *not* perfect: delay, a player vanishing, a frozen client, a locked file.
The old tests all ran on localhost with well-behaved clients, so none of them could see this.

**How sure are we?** Each issue says how it was established, on the original code (commit `aa1f51b`):

* **Reproduced**: a test or the real Unity client showed the failure.
* **Observed**: seen in the configuration or on screen.
* **By inspection**: found by reading the code; not triggered on purpose.

| # | Issue | What the player sees | Where | Evidence |
|---|---|---|---|---|
| 1 | Old messages reopen a game you left | Press Leave in Pong, get thrown back into a dead game | Client | Reproduced |
| 2 | Other laptops cannot reach the server | "Could not connect" on every PC except the host | Setup | Observed |
| 3 | Nobody is told when a Ludo/Archery player leaves | "Waiting for X..." forever | Server | Reproduced |
| 4 | A silently dead connection is never noticed | The game freezes with no error | Both | Reproduced |
| 5 | One frozen client freezes its opponent | Opponent's game stops too | Server | Reproduced |
| 6 | A locked `results.jsonl` breaks the end of a match | Disconnected on the winning move | Server | Reproduced |
| 7 | Lobby countdown works only once | Ludo lobby never auto-starts | Server | Reproduced |
| 8 | One malformed message drops the player | Sudden disconnect | Server | Reproduced |
| 9 | Lobby shown without a connection | Buttons do nothing after visiting Mochi | Client | Reproduced |
| 10 | Server crashes if the port is busy | Stack trace at start-up | Server | Reproduced |
| 11 | LAN search can use the wrong network card | "No servers found" | Client | By inspection |
| 12 | Three smaller races and leaks | Rare disconnects, wrong error text | Both | By inspection |
| 13 | Overlapping text on screen | Titles, messages and coordinates collide | Client UI | Observed |

---

## Issue 1: old messages reopen a game you already left

**This is the best match for "it works on my laptop but not over the network".**

On Leave, the client sent `leave` and showed the lobby immediately. But the server streams Pong about 30 times a second, so
`state` messages were already travelling towards the client. The lobby treats *any* `state` as "a match has started", so it
reopened the match that had just been left. The server no longer had the player in a room, so every key press then failed with
`Not in a room`.

```mermaid
sequenceDiagram
    participant C as Unity client
    participant S as Server
    S-->>C: state #100 (still travelling)
    C->>S: leave
    Note over C: shows the lobby at once
    S-->>C: state #101 (still travelling)
    C->>C: lobby receives state #100, opens the game again
    S-->>C: left
    Note over C: stuck in a game the server has closed
    C->>S: move
    S-->>C: error "Not in a room"
```

**Evidence.** The real Unity client left 10 Pong matches in a row:

| Network | Thrown back into the dead game |
|---|---|
| localhost, no added delay | 0 of 10 |
| 60 ms delay each way (proxy) | **10 of 10** |

The faulty window is as long as the network round trip. On localhost that is well under a millisecond, which is why testing on one
machine never showed it.

## Issue 2: other laptops cannot reach the server

Three things add up:

1. The client's default address is `127.0.0.1`, which always means *this same computer*. On a second laptop it points at itself.
2. The server printed only the port, never the IP address other players must type.
3. Windows Firewall blocks incoming connections to a new program unless it has been allowed.

**Evidence.** On the laptop used for this work the firewall was on, the Wi-Fi was classed as *Public*, and no inbound rule for the
server existed. **Not tested with a second physical laptop.**

## Issue 3: nobody is told when a Ludo or Archery player leaves

`Room.Leave` announced a forfeit only if `MaxPlayers == 2`. Ludo and Archery have a maximum of 4, so even with two people playing
the condition was false. The server closed the room and removed everybody, without sending anything. The remaining players kept
waiting for a turn that could never come.

**Evidence.** Tests with 2 and with 3 Ludo players: no message arrived within 4 seconds.

## Issue 4: a silently dead connection is never noticed

If a program closes normally, TCP tells the other side. If the Wi-Fi drops, the cable is pulled or the laptop sleeps, **nothing is
sent**, and a blocked `ReadLine()` waits indefinitely. The protocol already had `ping`/`pong`, but the client never used it. On the
server, the vanished player kept their seat, so the opponent waited too.

**Evidence.** The client connected to a server that accepted and then stayed silent. After 15 seconds it still reported "connected".

## Issue 5: one frozen client freezes its opponent

The server wrote to each player's socket directly, **while holding the room lock**. If a player stops reading, TCP's buffers fill and
the write blocks. The lock is then never released, so the opponent's moves cannot be processed.

**Evidence.** One client stopped reading while the other kept sending. The healthy player got nothing for 15 seconds.

## Issue 6: a locked results file breaks the end of a match

When a match ended, the server wrote to `results.jsonl` *before* sending the final state. If another program had the file locked, the
write threw an `IOException`. The connection loop took this for a network failure and disconnected the player who had just won. The
opponent never received the result.

**Evidence.** Test with the file held open: the connection closed on the winning move.

## Issue 7: the lobby countdown works only once

A Ludo lobby should start about 8 seconds after a second player joins. A flag recorded "countdown already scheduled" and was never
cleared. If the second player left before the end, the countdown expired, and later players never triggered a new one.

**Evidence.** Join, leave, wait, new player joins: no start within 4 seconds, with the wait set to 0.3 s.

## Issue 8: one malformed message drops the player

The server caught `JsonException`, but an invalid Unicode escape such as `"\ud800"` parses fine and then throws
`InvalidOperationException` when the text is read. Nothing caught it, so the connection was closed instead of an `error` being sent.

**Evidence.** Test: the connection closed after one bad message.

## Issue 9: the lobby is shown without a connection

Mochi works offline, so a disconnect is deliberately ignored on that screen. But going back opened the lobby without checking the
connection, and `Send` silently does nothing when disconnected. The result was a normal-looking lobby with dead buttons.

**Evidence.** Real Unity client, server stopped while on Mochi's screen: `connected=False showsLobby=True`.

## Issue 10: the server crashes if the port is busy

Starting a second server gave `Unhandled exception. SocketException (10048)`. The usual cause is an old server window still running.

## Issue 11: LAN search can use the wrong network card

"Find servers on LAN" sent one broadcast to `255.255.255.255`. On a PC with several adapters (VirtualBox, VPN, WSL, Ethernet and
Wi-Fi) the operating system chooses which one carries it, and it can choose wrongly. Also, if that first send failed, the search
stopped before trying anything else.

**By inspection.** Discovery did work on this machine, which has one active adapter.

## Issue 12: smaller races and leaks (by inspection)

* The server checked `c.Room == null` and then used `c.Room` again. Another thread can clear it in between, causing a
  `NullReferenceException` that drops the player.
* A failed send and the reader thread could both report the same disconnect, so the second message overwrote the first.
* A connection attempt that timed out never closed its socket.

## Issue 13: overlapping text on screen

At the default 1280x720, "Competitive Archery" and "Solitaire (Klondike)" wrapped onto the player count, long descriptions ran under
the buttons, and the third column touched the leaderboard. In games, the "Looking for a match..." message stayed on top of the board
for the first seconds, and a chess player with Black saw the coordinates printed inside the board.

---

## Something we suspected that turned out to be fine

We suspected the client kept its socket open after the server closed the connection. A test showed that the original code already
handled it, so it is **not** listed as an issue. Mention this in the viva if asked how you know the issues are real: they were tested,
and one was thrown out.

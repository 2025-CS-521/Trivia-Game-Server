# MultiArena Protocol (v1)

Transport: **TCP**, default port **7777**. Every message is one UTF-8 JSON object terminated by `\n` (JSON Lines).
Messages carry a type in field `t`. Lines longer than 16 KiB are rejected. Seats are 0-based.

LAN discovery: send the UDP datagram `MULTIARENA_DISCOVER` to port **7778**; servers answer `MULTIARENA_HERE|<tcpPort>|<serverName>`.

## Client → server

| `t` | Fields | Effect |
|---|---|---|
| `hello` | `name` (1-20 chars) | Set display name. Server replies `welcome`. |
| `games` | – | Reply `games`. |
| `ping` | – | Reply `pong`. The Unity client sends one every 3 s as a heartbeat. |
| `quick` | `game` | Join an open room for that game or create one. |
| `create` | `game` | Create a room and join it. |
| `join` | `room` | Join a specific room. |
| `start` | – | Host starts early (needs the game's minimum players). |
| `leave` | – | Leave the room. Reply `left`. |
| `move` | `m` (object) | Game move, see below. |
| `chat` | `text` (≤ 200) | Broadcast to the room. |
| `leaderboard` | `game` | Reply `leaderboard`. |

Games with a fixed size start when full. Variable-size games (Ludo 2-4, Archery 2-4) start when full, when the host sends `start`, or automatically 8 seconds after the minimum is reached. Solitaire starts immediately.

## Server → client

| `t` | Fields |
|---|---|
| `welcome` | `id`, `name`, `server`, `protocol` |
| `games` | `games[]`: `{id,name,minPlayers,maxPlayers,realTime,description}` |
| `room` | `id`, `game`, `seat`, `players[]`, `started`, `min`, `max` (sent on every roster change) |
| `state` | `room`, `game`, `turn` (seat, or -1 for real-time/finished), `over`, `winner` (-1 = none/draw), `scores[]`, `snapshot` |
| `forfeit` | `room`, `winner` – everyone else left the match; you win. |
| `aborted` | `room`, `msg` – a player left and 2 or more remain; the match ends without a winner and is not recorded. |
| `left`, `pong` | – |
| `chat` | `from`, `text` |
| `leaderboard` | `game`, `rows[]`: `{name,games,wins}` |
| `error` | `msg` |

After sending `leave`, ignore `room`, `state`, `forfeit` and `aborted` until `left` arrives: they were sent before the server processed the request.
A client that falls more than 1024 messages behind is disconnected.

When `over` is `true`, or after `forfeit` / `aborted`, the room is already released: the client may immediately send `quick` again.
Real-time games (Pong) push `state` ~30 times a second; turn-based games push one `state` per accepted move.

## Moves (`m`) and snapshots

All games are server-authoritative: the client sends intent, the server validates and answers with the full state.

### `tictactoe`
Move `{"cell":0-8}`. Snapshot `{board:[9]}` (-1 empty, else seat).

### `connect4`
Move `{"col":0-6}`. Snapshot `{board:[6][7]}` rows top to bottom, -1 empty.

### `ludo` (2-4 players)
Moves `{"type":"roll"}` then `{"type":"move","token":0-3}`.
Snapshot `{tokens:[seat][4], offsets:[seat], dice, phase:"roll"|"move", legal:[token], lastEvent}`.
Token progress: -1 base, 0-50 ring (52 squares; ring square = `(offsets[seat]+progress) % 52`), 51-55 home lane, 56 home.
The Unity board is the classic 15x15 cross: ring index `(offset+progress+1) % 52` on the clockwise 52-cell track, colour = `offset/13` (green, yellow, blue, red); see `LudoBoard.cs`.
Need a 6 to leave base; a 6 grants another roll (three in a row forfeits the turn); landing on a rival on a non-safe square
(ring squares where `sq % 13` is 0 or 8 are safe) sends it to base; exact roll to reach home. `lastEvent` is `capture`, `home`, `no move`, `three sixes` or "".

### `chess` (2 players, seat 0 = White)
Moves `{"from":"e2","to":"e4"}` (add `"promo":"q|r|b|n"` for a promotion, default queen) or `{"type":"resign"}`.
Snapshot `{board:[8 strings, rank 8 first, '.' = empty, uppercase = White], turn, check, legal:["e2e4","e7e8q",...], lastMove, result, halfmove, fullmove, fen}`.
`legal` lists every legal move for the side to move (empty when over). `result` is "", "checkmate", "stalemate", "insufficient material",
"fifty-move rule", "threefold repetition" or "resignation". Castling is the king's two-square move (`e1g1`).

### `archery` (2-4 players, 5 arrows each)
Move `{"x":-1..1,"y":-1..1,"steady":0..1}`: aim point in target radii, plus hold-breath steadiness.
Snapshot `{arrowsEach, shotsTaken, wind:{x,y}, scores[], shots[]:{seat,x,y,points}}`.
`wind` is for the *upcoming* shot so players can compensate. Landing point = aim + wind + wobble(steady). Points = `10 - floor(dist*10)`, 0 outside the target.
> Note: `steady` is client-reported, which is fine for a friendly arena; competitive ranking would need a server-side timing mechanic.

### `pong` (real-time)
Move `{"dir":-1|0|1}` (up/stop/down), sent when it changes. Snapshot `{w,h,padH,ballR,ball:{x,y},paddles:[y,y],score:[a,b]}`. Seat 0 is the left paddle. First to 7.

### `solitaire` (Klondike, draw-1, 1 player)
Moves `{"type":"draw"}` and `{"type":"move","from":"waste|t0..t6|f0..f3","to":"t0..t6|f0..f3","count":n}`.
Cards are ints 0-51: `rank = c%13+1`, `suit = c/13` (0 ♠, 1 ♥, 2 ♣, 3 ♦); face-down cards appear as `-1`.
Snapshot `{tableau:[7]{cards[]}, foundations:[4] (counts), stock, waste[], score, moves}`. Foundation `fN` takes suit N.

## Results

Finished games are appended to `results.jsonl`:
`{"ts","game","players":[names by seat],"scores":[...],"winner":name|null,"durationSec"}`.
`data-science/import_results.py` loads it into SQLite (`database/schema.sql`).

# 4. How to run and play

**Quick version:** start the server, open the Unity project and press Play, connect, choose a game. No second player? Start a bot.

**On Windows, the easiest way:** double-click `run.bat` in the project's main folder. It builds the project and offers a menu to start the
server, the game and bots, or to find servers. It uses the default port, 7777. The sections below explain the same steps by hand.

## 1. What you need

| For | Install |
|---|---|
| The server and bots | [.NET SDK 10](https://dotnet.microsoft.com/download) |
| The game itself | Unity (through Unity Hub). The project targets **2022.3 LTS**; it was tested as a Windows build with Unity 6000.6.7f1 |

Only the PC running the server needs .NET. Players using a built `.exe` need neither.

## 2. Start the server

Open a terminal in the project's main folder (the one containing `README.md`):

```powershell
dotnet run --project src/MultiArena.Server
```

It prints the addresses to use. **Keep this window open while playing.** Press `Ctrl+C` to stop.

## 3. Start the game

**In the Unity editor**

1. Unity Hub > **Add project from disk** > choose the folder `unity/MultiArena`.
2. Open it. The first time takes a few minutes, and creates the main scene for you. If your Unity is newer than 2022.3, accept the upgrade.
3. Press **Play**. If the Game view stays empty, open `Assets/Scenes/Main.unity` and press Play again.

**As a normal program** (best for a second player or laptop)

1. In Unity open **File > Build Settings** (called **Build Profiles** in Unity 6).
2. Choose Windows, press **Build**, and select the folder `unity/MultiArena/Builds` (create it). `run.bat` looks for the game there.
3. Run `MultiArena.exe`. To play on another laptop, copy the **whole** folder, not only the `.exe`.

## 4. Connect

| Where you are playing | Server address | Port |
|---|---|---|
| Same PC as the server | `127.0.0.1` | `7777` |
| Another laptop on the same Wi-Fi | The LAN address the server printed, such as `192.168.1.20` | `7777` |

Enter a name, then press **Connect**. Or press **Find servers on LAN**, click the server in the list, then press **Connect**.

If another laptop cannot connect, allow the server through the firewall:
[Solution 2](02-solutions.md#solution-2-make-the-server-reachable-and-say-what-is-wrong).

## 5. Get into a match

1. Press **Quick Match** on a game. You wait until enough players have joined.
2. The other player presses **Quick Match** on the *same* game.
3. Two-player games start at once. Ludo and Archery start about 8 seconds after the second player joins. The first player can press
   **Start now**.

**Playing alone:** press **Quick Match**, then start a bot in a second terminal:

```powershell
dotnet run --project src/MultiArena.Tools -- bot --game tictactoe
```

Use `tictactoe`, `connect4`, `ludo`, `archery`, `pong` or `chess`. For a four-player Ludo match, add three bots:

```powershell
dotnet run --project src/MultiArena.Tools -- bot --game ludo --count 3
```

**Two players on one PC:** run the built game twice, or once alongside the Unity editor, with different names.

**Leaving:** in a two-player match, leaving gives your opponent the win. If two or more players remain, the match ends with no winner.

---

## 6. The games

### Tic-Tac-Toe (2 players)
**Goal:** three of your marks in a row, column or diagonal.
**Controls:** click an empty square. The first player is X. A full board with no line is a draw.

### Connect Four (2 players)
**Goal:** four of your discs in a line, in any direction.
**Controls:** click the **v** button above a column. The first player is red, the second yellow.
**Tip:** the middle column is part of the most possible lines.

### Ludo (2 to 4 players)
**Goal:** be first to bring all four tokens home.
**Controls:** **Roll dice** or `Space`, then click a highlighted token or press `1` to `4`.

* You need a **6** to bring a token out of its base.
* A 6 gives another roll, but three 6s in a row lose the turn.
* Landing on an opponent sends that token back to base, except on coloured start squares and squares marked with a diamond.
* You need the exact number to reach home. If no token can move, the turn passes automatically.

### Chess (2 players)
**Goal:** checkmate the king.
**Controls:** click your piece, then a highlighted square. The first player is White. To resign, press **Resign** twice.

* Pieces are letters: **K**ing, **Q**ueen, **R**ook, **B**ishop, k**N**ight, **P**awn.
* To castle, move the king two squares.
* A pawn reaching the far side lets you choose its new piece.
* Draws are declared automatically: stalemate, threefold repetition, the fifty-move rule or too few pieces.

### Competitive Archery (2 to 4 players)
**Goal:** the highest total after 5 arrows each. The centre is worth 10.
**Controls:** click or drag on the target to aim, then press **SHOOT**.

* The wind moves your arrow, so aim the **opposite** way. If it shows `-> 0.20`, aim to the left.
* Shoot when the steadiness bar is full. A little random wobble always remains.

### Pong (2 players, real time)
**Goal:** first to 7 points.
**Controls:** hold `W`/`S`, the up/down arrow keys, or the on-screen **UP**/**DOWN** buttons. Your paddle is orange.
**Tip:** hitting the ball with the edge of the paddle sends it off at a steeper angle. It speeds up with every hit.

### Solitaire (1 player)
**Goal:** move all 52 cards to the four piles at the top right, each suit from Ace to King.
**Controls:** click the blue pile to draw. To move, click a card, then click where it should go.

* In the columns, place cards in descending order with alternating colours, such as a red 6 on a black 7.
* Only a King can go in an empty column.
* Moving a card to a top pile earns 10 points. Going through the draw pile again costs 100, but the score never drops below zero.
* Only a finished game counts on the leaderboard.

### Mochi the Fox (1 player, not competitive)
Feed, pet or put Mochi to sleep. Press **Talk (3s)** and speak: Mochi repeats it in a squeaky voice. This needs a microphone. Connect to a
server first to reach the lobby; Mochi keeps working if the connection drops.

---

## 7. Scores

Press **Top 10** on a game in the lobby. It shows *wins / games played*. Players are identified by name only, so use the same name each time
and not somebody else's.

For the web leaderboard, play some matches first, then:

```powershell
python data-science/import_results.py
```

```powershell
python data-science/analytics.py export frontend/data/stats.json
```

```powershell
python -m http.server 8000 --bind 127.0.0.1 --directory frontend
```

Open <http://localhost:8000>.

## 8. If something goes wrong

| What you see | What to do |
|---|---|
| `dotnet` is not recognized | Install the .NET SDK, then open a new terminal |
| "no server is running at that address and port" | Start the server; check the address and port |
| "no answer. Check the address and the host's firewall" | Allow the server through the firewall; make sure both laptops use the same Wi-Fi. University Wi-Fi may block this: try a phone hotspot |
| "No servers found" | Type the address printed by the server instead |
| "Cannot listen on TCP port 7777" | An old server is still running. Close it, or add `-- --port 7780` to the server command and connect to port 7780 |
| Stuck on "Waiting for players..." | Both players must choose the same game on the same server, or start a bot |
| "Connection to the server was lost" | Check that the server window is still open, then connect again |

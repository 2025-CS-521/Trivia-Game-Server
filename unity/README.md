# MultiArena - Unity client

Tested target: **Unity 2022.3 LTS** (newer versions should open it; let Unity upgrade the project).

## Run it
1. Unity Hub -> *Add project from disk* -> select this `unity/MultiArena` folder.
2. On first open, `Assets/Editor/ProjectSetup.cs` creates `Assets/Scenes/Main.unity` and adds it to Build Settings
   (or use the menu **MultiArena > Create Main Scene**). The scene is just a camera: `AppController` boots itself at runtime
   and builds the whole UI in code.
3. Start the server (`dotnet run --project src/MultiArena.Server` from the repo root).
4. Press **Play**. Enter a name, `127.0.0.1`, port `7777`, **Connect** (or **Find on LAN**). Open a second Unity/standalone build
   (or run `MultiArena.Tools bot`) for an opponent.

## How it is organised
* `Scripts/Net/` - `ArenaClient` (TCP, background thread, main-thread `Pump()`), `LanDiscovery`, `MiniJson` (no external JSON package).
  These three files are plain C# and are unit-tested in `tests/MultiArena.Tests` against the real server.
* `Scripts/UI/Ui.cs` - code-only uGUI helpers.
* `Scripts/App/` - `AppController` (bootstrap), `ConnectScreen`, `LobbyScreen`, `GameScreen`, `EchoPetScreen`.
* `Scripts/Games/` - one `GameView` per game (`LudoBoard.cs` holds the unit-tested Ludo board geometry). Views only render server snapshots and send moves.

## Adding a game
1. Server: add an `IGame` class in `MultiArena.Core/Games`, register it in `GameRegistry`, add tests.
2. Unity: add a `GameView` subclass and one line in `GameViews.Create`.

## Controls
* Tic-Tac-Toe / Connect Four: click a cell / column arrow.
* Ludo: **Roll** (or Space), then click a highlighted token (or press 1-4).
* Chess: click a piece, then a highlighted square; pick a piece when promoting; the board flips for Black. Resign asks twice.
* Archery: click/drag on the target to aim, press **SHOOT** while the steadiness bar is full. Compensate for the wind.
* Pong: hold **UP / DOWN** buttons or W / S / arrow keys.
* Solitaire: click a card (or waste / foundation) to select, click the destination; click the stock to draw.
* Mochi: Feed, Pet, **Talk (3s)** records you and Mochi repeats it in a squeaky voice; Babble; Sleep.
  Mochi is an original character. Stats persist between sessions.

## Laptop / desktop
This is a normal desktop-capable Unity project, not a phone-only app. Press Play in the editor, or File > Build Settings > pick
Windows / macOS / Linux > Build. The first-open setup configures a resizable 1280x720 window; the UI scales to any window size or
aspect ratio. Everything is mouse-driven (touch also works if you later build for a phone); Ludo and Pong also take keyboard input.

## Notes
* Input: works with the old Input Manager, the new Input System, or both (the EventSystem module is chosen by define).
* Microphone permission is requested on Android/iOS the first time you press Talk.
* Verified as a Windows desktop build made with Unity 6000.6.7f1: all seven games were started from the lobby against the real server, and
  every game except Solitaire was played to the end. Unity 2022.3, macOS, Linux, Android and iOS builds have not been tested.
* WebGL is not supported: browsers do not allow raw TCP sockets.

## UI and Mochi animation

The interface is code-built uGUI with a small design system (`UI/Ui.cs`): rounded cards with soft shadows, pill buttons with hover/pressed states, an animated gradient background, fade transitions, toast messages (`AppController.Toast`), per-game icons (`App/GameCatalog.cs`) and a particle layer (`UI/Fx.cs`) used for confetti, hearts, crumbs, Zs and sound rings.

Mochi the Fox reacts to mood: tail speed, ear droop, eyebrows and smile follow Food/Joy/Energy; it blinks, looks around, twitches its ears, hops, yawns, grumbles when hungry, eats a cookie with crumbs, closes its eyes and sends hearts when petted, sleeps with floating Zs while the window turns to night, and shows sound rings while listening.

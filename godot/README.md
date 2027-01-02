# Everest in Godot: the Stage 0 test (#393)

Today's 3D Icefall, from Base Camp to past the big crevasse, drawn by Godot 4.8 (C#), to decide
whether the game moves to Godot: it has to run at 60 frames a second on the test laptop (an Intel
i5-1334U with its built-in graphics) at 1920×1080, each frame within 13 ms, and look better than
today's game. The level isn't rebuilt here: its meshes are exported from today's game, so both
engines draw the same place.

## Running it

**The newest build:**
[Everest-Windows.zip](https://github.com/albalaeff/Everest-Game/releases/latest/download/Everest-Windows.zip),
made again by CI (`.github/workflows/godot.yml`) on every merge to `main` that touches `godot/`.
[Its release](https://github.com/albalaeff/Everest-Game/releases/latest) says which commit it's
from, as `build.txt` in the zip does ([../docs/production.md](../docs/production.md) → The Windows
build). Right-click the zip, Extract All, then in its folder:

- **`Everest.exe`** opens on the main menu (#406): Climb, Settings (the language, full screen or a
  window) and Quit, with the keys, the mouse or a gamepad. The climb is played by the C# core
  (#451): you set off from Base Camp at the sources' hour, 03:00, with Pemba, and the climb is
  saved as you go, so the game opened again goes on where you were. On the route W goes on the
  way you look along it and S back, and your body climbs as a careful climber does (the jumar,
  the ropes changed over at each anchor, the ladders and the faces of ice on the tools) until the
  game can teach you those (`--manual` leaves them to you: Space slides the jumar, E and R clip
  and unclip, a click swings a tool; Shift hurries, C rest-steps). On your feet you walk anywhere
  on the glacier (#338): A and D walk across it, and W and S where you look once you look well
  off the route (about 20°; nearer, they keep to it round its bends); the towers, the tents, steps
  too steep for the feet and the valley's walls stop you. Walking away from the rope your body
  stands to take its cowstails off it, as Pemba does, and clips them on again once you stand back
  on the trail beside it. Tab
  checks your body and I opens the pack (drink or eat with Enter; at a camp `-` and `+` leave
  things in its store or take them), `-` and `+` turn the oxygen down and up, T goes into the tent whose door you
  stand at and out of the one you're in (once the camps are drawn, #454, you crawl through its
  door; sat inside, the tent's sheet has its stores, chores and what can be done, #487), click and
  move the mouse to look,
  `[` and `]` turn the mountain's clock on by half an hour or a day less half an hour, 1 to 5
  change the weather (clear, cloud, snow, wind, storm), M mutes the sound, F1 shows the keys
  again, F2 opens the god mode's sheet (go anywhere on the route, set the clock, the speed and
  the weather, stage a serac, a broken ladder, a gust, a twist, a slip or a broken leg, stay
  immortal: #485), and Esc pauses: go on climbing, the settings, the main menu or quit. The clock, the
  altitude, the oxygen once it flows and when the sun comes onto the ice stand top left, and the keys bottom left, each by the glyph of what it does. Each place reached is named across the top, and the climb ends
  in its debrief (#488): at Camp 1, on a death, or carried down to Base Camp, over its last
  picture, the verdict, what happened and the expert's review, then Continue or Start over. With
  `--hour` or `--along` a climber who dies stands up again where their body comes to rest.
  `Everest.exe -- --hour=6:30 --along=120` sets the clock on and goes to another place (the god
  mode's powers, `src/Core/Climb/GodMode.cs`).
- **Esc → Settings** opens the full settings screen during a climb or in Kathmandu. In Kathmandu,
  select **Back** or press **Esc** to return to the pause menu, then **Esc** to resume where you were.
- **Settings → Hide HUD (F4) → On** hides gameplay overlays on the climb, in Kathmandu and at
  Swayambhu. Choose **Off** to restore them. **F4** during play switches the same setting.
  The game remembers your choice, keeps menus available and preserves the separate FPS preference.
- **F3** shows or hides the frames per second (FPS) in the upper right on the climb, in Kathmandu
  and at Swayambhu. You can also choose **Settings → FPS counter (F3) → On / Off** from the main
  menu or the pause menu in Kathmandu or on the climb. It starts off and remembers your choice between games.
- **The picture's settings** are under Settings → Graphics: the quality (High, Medium, Low) sets
  every row at once, and each row can be set on its own: the resolution the 3D is drawn at (100 %
  is the screen's own pixels; less is scaled up, softer), the sun's shadows, anti-aliasing (8x,
  4x or 2x MSAA, SMAA or off), texture filtering (16x down to 2x) and the detail far off. The game
  starts at High, the screen's own pixels and nothing simplified; a slower computer can lower it
  there. Low is what the test laptop was tuned to (#398). Choices take hold at once and are kept in
  `settings.cfg` beside the saves (`src/Core/GraphicsChoices.cs`).
- **`run-benchmark.bat`** times every benchmark place at each quality (High, Medium, Low) and opens
  the `results` folder: `<label>-results.txt` has each place's
  frames a second, median and worst frame, the share over 13 ms, and the graphics card's time.
- **`run-climb-through.bat`** (#400's gate: a climb from Base Camp to Camp 1 at 60 fps on the
  laptop) has the body climb from Base Camp to Camp 1 by itself, as the game plays, at Low, vsync
  on, and times every frame as it's shown: `results-climb/low-climb.txt` has a row for each 25 m,
  the frames a second, the share of frames dropped (longer than one and a half refreshes), the
  median and worst frame and the graphics card's time, then the worst hitches and what its player
  did; a picture every half minute beside it. Its player holds W, looks up the route, lets the body
  climb each face the coach asks about, holds F where the way is barred for a minute and, after two
  and a half, is moved on 8 m (`src/Timing/ClimbThrough.cs`, `src/Core/Climb/StuckWatch.cs`). It
  starts a fresh climb and saves nothing, so your own climb stays as you left it. `--climb-through`
  takes `--to=<metres>` (Camp 1 unless given), `--segment=25`, `--pictures=30` (seconds; 0 for
  none), `--minutes=90` and, for a quick look in the cloud, `--time-scale=8` (headless with
  `--pictures=0`: the whole climb in about a minute).
- **`run-sweep.bat`** (#398) times every place at Low, then with one setting changed
  at a time (the first sweep's shadows, a 4096 shadow map, shadows to 140 m, no prepass, LODs at
  1 px, full detail far off, 8x and 2x slant samples, SMAA, the whole screen), into
  `results-sweep-3`: about 12 minutes. Low is the second sweep's choice: the 3D at 75 %, slant
  samples 4x, LODs at 4 px, plainer past 40 m, the sun's shadows in 2 splits to 100 m on a 2048
  map, 2x MSAA.

`src/Core/Options.cs` lists every option, and `src/Core/Graphics.cs` the picture's settings
(`--quality=low --scale=0.75 --shadows=2 --shadow-distance=100 --shadow-size=2048 --shadow-filter=1
--msaa=0 --fxaa --smaa --aniso=8 --no-glow --lod=4 --far=40 --prepass=0 --near-first`); they go
after `--`. The benchmark starts from High, the game from the player's settings, and the command
line changes what it names. The renderer is Godot's own
`--rendering-method mobile` (the default) or `forward_plus`, before the `--`, and so is
`--gpu-profile`, with which the benchmark also times each of the graphics card's passes (the
sun's shadows, the scene, the glow) and lists the slowest in its table.

The sky, the light, the haze and the snow in the air follow the weather, clear unless it's set
(#407, #450): in a Command Prompt, `set EVEREST_WEATHER=storm` (clear, cloud, snow, wind or storm)
before `Everest.exe` or `run-benchmark.bat` starts it, or times it, in that weather;
`set EVEREST_SNOW=0` draws no snow, `0.5` half of it.

The build isn't signed, so the first time Windows may say it protected your PC: More info, then
Run anyway. A branch's build, before it's merged, is its CI run's artifact `everest-godot-windows`,
kept 14 days.

### Startup markers (#400)

For one diagnostic run, set `EVEREST_STARTUP_TRACE` to exactly `1` in a fresh Command Prompt.
Keep the same game arguments, display, profile and cache state as the run under investigation.
For example, from an extracted Windows build, this short Medium climb through uses no player saves.
Use a new empty output directory for each run.

```bat
mkdir startup-01
set "EVEREST_STARTUP_TRACE=1"
Everest.exe --log-file startup-01/engine.log -- --climb-through --quality=medium --along=318.3 --minutes=0.5 --out=startup-01
set "EVEREST_STARTUP_TRACE="
```

Search the engine log for `EverestStartup`. Logging is off by default. It adds at most 48 lines
per process and may affect timing. Keep uninstrumented runs for performance comparisons.

- `engine_us` is monotonic time since Godot started. `gap_us` is the difference from the previous
  marker in this window. Window 0 (`launch`) begins at Main entering the scene tree. Its first
  timestamp includes earlier engine work. OS process creation, engine initialization and scene
  loading cannot be separated here. A fresh process says nothing about cold disk or shader caches.
- Child setup precedes `main.ready.begin`. The next markers cover level construction, climb setup
  (including save restoration and footing), kit and hazards, walker, picture and window, and
  placement. `main.deferred` is a queued callback after Main's setup. Background work can continue.
  In a climb through, compare `through.clock`'s `origin_us` with the first process and first counted
  `sample_us`. A long interval ending after the five-second warm-up can itself be counted.
- For menu runs omit the game arguments after `--`. The next two windows start at curtain close for
  Set off (`new_game`), Continue (`continue`) or a later return from the main menu (`return`).
  Their gaps restart at zero. Setup here runs from curtain closed through unpause.
- Each window observes up to three SceneTree process signals (before node processing, even at a paused
  menu) and up to two pairs of [Godot draw signals](https://docs.godotengine.org/en/stable/classes/class_renderingserver.html#signals).
  `frame_pre_draw` and `frame_post_draw` bracket viewport updates. Use the subsequent process
  marker to see delays after the callback. A missing signal is unknown. Headless runs have no
  displayed frame. Neither signal proves driver submission, GPU completion or native presentation.
- On Windows, use a separate supported ETW trace started before launch to investigate process
  start and presentation. Match the PID and compare the raw `counter` ([QPC](https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps),
  ticks per second in `counter_hz`) with [PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md)
  `--qpc_time` on the same machine. CPUStartQPC is a CPU timestamp. Require display events on the
  right swap chain and distinguish dropped frames and the splash screen. Leave native timing
  unavailable if correlation is ambiguous. The game starts no external tracer.

On Linux after import and build, `python3 tools/test_startup.py` checks the log in disposable
profiles. Its dummy-driver draw calls exercise signal wiring only.

#### Pipeline counts for the first two draws

For a counter run, also set `EVEREST_STARTUP_PIPELINES=1` in the same shell and clear it
afterwards. Both variables must equal `1`. Leave the second unset for a marker-only control
with the same executable and arguments. These reads can affect timing.

On Mobile and Forward+, each window samples five global Godot counters immediately before
each `frame_pre_draw.N` marker and immediately after its `frame_post_draw.N` marker. Once the
callbacks detach, look for `phase=pipeline.1` and `phase=pipeline.2` in that window. Their
timestamps describe reporting. Use the original frame markers for elapsed time.

- `pre` and `post` are absolute vectors in `canvas,mesh,surface,draw,specialization` order.
  `delta` is signed `post - pre` for that pair. The second pre can differ from the first post.
  Treat a decrease, an unavailable endpoint or a missing pair as inconclusive.
- At most four vectors per window, 20 getter calls, two report lines. The process limits
  remain three windows and 48 lines total. Headless runs skip counter reads entirely.
- Godot 4.8 takes locks during these sequential reads. The vector can change while sampled.
  [Draw includes both canvas and scene](https://github.com/godotengine/godot/blob/4.8-stable/servers/rendering/rendering_server_default.cpp#L314-L323).
  The counters track [pipeline requests as work is queued](https://github.com/godotengine/godot/blob/4.8-stable/servers/rendering/renderer_rd/pipeline_hash_map_rd.h#L111-L159).
  Early queries can return zero, and earlier work can still block a draw with no increase.
  Counts alone cannot identify a stall's cause, time a wait or upload, or establish presentation.

## How it's made

- **The glacier's ground and its towers** (#452): made when the level loads, as today's game makes
  them, by the C# port of its generator in `src/Core/Level/` (`FieldNoise`, `Valley`,
  `GlacierShape`, `TentPitch`, `SeracField`, `SkyShare`, `GlacierGround`, `DrawnGround`, gathered by
  `Icefall`), on the core's own route; `src/World/Glacier.cs` hands them to Godot, a mesh for each
  piece of ground and each group of towers, with levels of detail and shadow meshes made as Godot's
  importer made them for the exported ones. `tools/level-fixtures.ts` records today's numbers
  (`tests/Level/level.json`), and the tests check the port against them, the whole place to the
  float: run it again, as its first lines say, when the TS generator changes. It takes 1.5 s at
  load; the game is built optimised however it's built, as the generator takes 8 s unoptimised.
- **The level** (`level/`): `tools/export-level.mjs` opens today's game in Chromium and writes its
  far mountains as glTF and the light by the hour.
  The route's line, where the feet go every quarter metre from Base Camp to Camp 1
  (`level/route.json`), is the C# core's own since Stage 2 (#451): its ground and ladders bent
  into the world by the trail (`src/Core/Level/IcefallRoute.cs`), on today's game's line to a
  tenth of a millimetre as far as the export read it (`tests/Level/RouteLineTests.cs`);
  `UPDATE_ROUTE=1 dotnet test tests` writes it again. `tools/capture-views.mjs` photographs today's game at
  the benchmark's places and keeps its camera in `level/views.json`, so Godot looks from the same
  eyes. Both need the internal reference server (`npx vite --port 5173`) and run from the repository root. They open `reference/browser.html`, retained only for migration; it is not a supported browser game.
  The ground's pieces get LODs (#398): Godot's LOD maker keeps every edge a piece shares with the
  next, so pieces drawn at different LODs still meet without a crack.
- **The snow and the ice** (`shaders/ground.gdshader`): scanned textures (`textures/CREDITS.md`),
  laid as today's game decides (snow where the ground lies back, ice where it stands up, bluer down
  a crevasse). Snowbanks share a small tile of heights and slopes (`Relief.Snow`). The slopes catch
  the sun and the hollows stay cool in shade, easing off in the packed lane and prints. A pixel reads
  only the scans that show in it: under deep snow no ice is worked out, on bare ice no snow, and
  past `--far` metres none of the snow's and the ice's finest bumps (#398). Godot's Mobile
  renderer draws opaque meshes by render priority, shader and material, never nearest first,
  so looking back down the Icefall it shaded the far ground first and then covered it with the
  near. So the ground's and the ice's depth is drawn first, with a material that does nothing
  else, and the ground shader then runs once a pixel (#398; `--prepass=0` turns it off). `--near-first` instead gives
  each of their pieces a material of its own and ranks the pieces' render priority by distance
  as the eye moves, so they're drawn nearest first, without drawing anything twice.
- **Where the route lies in the world** (`src/Core/Level/Trail.cs`, Stage 2, #400): the physics'
  plane, metres along the route and up, bent into a trail that winds up the valley as today's game
  winds it; everything the core places, the climbers, the ladders and the ropes, goes into the world
  through `Trail.Place`, and the prints' map follows it.
- **The route's kit** (`src/Kit/Kit.cs`, `src/Core/Kit/`, `src/Core/Ropes/`, #453): the ladders,
  the anchors and the fixed ropes laid where the climb's physics has them (`RouteKit`,
  `RopeAnchors`, `FixedLines`), today's classes point for point: each rope its own physics
  (`SoftRope`, `RopeLength`, `RopeGround`, stepped by `RopeWorld` within 30 m of the player and
  swung by the weather's wind, `RopeWind`), drawn by `RopeStrand` as finely as it's near the eye,
  its mesh written over in place as it moves (`StrandMesh`); the hardware cast as three.js casts
  it (`RopeHardware`: outlines and holes, bevelled extrusions, lathes, tubes along Catmull-Rom
  curves, `Earcut`); a broken ladder swinging down into its crevasse (`BrokenLadder`).
  `tools/rope-fixtures.ts` records today's numbers (`tests/Ropes/ropes.json`, `tests/Kit/kit.json`)
  and the tests check the port against them, the Icefall's ropes swinging bit for bit: rope physics
  is chaotic, so the wind's sines and the damping's powers are V8's own (`JsTrig`, fdlibm as V8
  carries it), since .NET's land a last bit apart from them now and then.
- **The climb** (`src/Climbing/Climb.cs`, `src/Core/Climb/`, #451): today's page in C#, the
  expedition alone with Pemba stepped twenty times a second by `SoloClimb` and saved in the game's
  folder (`user://saves/solo.json`, today's save as JSON), the keys turned into actions by
  `ClimbControls` and, in first person, by `FirstPersonSink` (`RouteSteering`, `FirstPersonLook`,
  `PlayerFooting`, today's #311 and #338), and `GodMode` with its places (#245). Other nodes read
  the climb from the `Climb` node: `Along` and `Drawn` (drawn between two steps, `Side` across the
  glacier), `Stands` (where a climber so far along and across stands on the drawn ground), `Rules`,
  `Physics`, `God`; the `Walker` puts the eyes there. Each port carries today's tests (`tests/Climb/`).
- **Walking anywhere on the glacier** (#338): `Core/Level/FreeFooting.cs` is today's
  `FreeFooting` (the drawn ground off the trail, the towers' and tents' blocks, steps over 50°,
  the valley's walls), checked against today's numbers over the whole route
  (`tools/footing-fixtures.ts` records `tests/Level/footing.json`); Main hands it to the climb's
  `PlayerFooting` once the level is built. Assisted, the sink walks the player across and the
  body's `Footwork` along (`FirstPersonSink.Going`, `Keeps`); `OffTheRope` takes the cowstails off
  where the rope holds a walk across back (the core's own `Sherpa.AcrossTo`). Off the trail's
  middle each climber walks a track of their own (`Core/Climbers/Footpath.cs`): the route's line
  as far as they left it, then each spot they walked through, walked by a `Walking` of its own, so
  the boots step the way they go and the prints the `Walker` presses are where they walked, out to
  the valley's walls (the print map's patches, below). The same `FreeFooting` is the slope physics' own
  ground off the trail (`Physics.Glacier`, the core's `IGlacier`): the physics stops every climber,
  not only the player's push, where its towers, tents, steps over 50° and walls are in the way (a
  walk across judged a stride, `Slope.GlacierStride`, at a time from the strides' marks, a walk
  along `Slope.GlacierAhead` on, as the sink judges both, so the two agree), and off the trail
  walks them at the pace and effort, and slips them at the chance, of the glacier's own slope the
  way they go. On the trail the route's line stays the ground: every recorded climb plays as before.
  A fall that starts off the trail goes on the glacier's own ground in 3D (`Climber.Glacier.cs`):
  the body falls under gravity across the glacier as well as along it (`Falling.OldSide`, saved),
  is pushed out of the drawn ground along its slope (the gentler of each side's, so a step's face
  is a wall, not a slope), slides as far as the snow's friction lets it, is stopped by towers, tents,
  the valley's walls and steps too steep to be slopes, and lands with the same injuries as on the
  route's line; clipped, no further across than a cowstail reaches. Over, they stand where it left
  them. `RopeGear` leashes the drawn falling body to that place, at the climber's side.
- **The footprints are real**: `src/Core/PrintMap.cs` keeps how deep each centimetre of the trail
  is pressed (a layer for every 5.12 m, 2.56 m to each side of the trail), `Footfalls` treads the
  trench of the climbers before you at the start, and each step of yours and Pemba's presses a
  boot print where it lands (`BootPrint`). Off the trail's own map, anywhere you walk on the
  glacier (#338), prints go on patches of the same size beside it, out to the valley's walls: up to
  `PrintMap.Patches` (32) at once, the one least lately pressed giving way to a new one, sent as a
  second texture array (`print_patches`) with an index of which patch is where (`print_index`, a
  texel for each patch's place). The ground shader looks down into each print, takes its
  walls' slopes from the map and shades the floor under the wall on the sun's side.
- **The climbers** (#403, `src/Climbers/`, `src/Core/Climbers/`): Pemba ahead of you and your own
  body under your eyes, sculpted at load as today's game sculpts them (`ClimberBody`, checked
  against it by `tools/climber-fixtures.ts`), in today's real gear, jacket, trousers and heads
  (`climbers/`), and bent by their bones in their own shaders (`shaders/skin.gdshaderinc`,
  `figure`, `garment`, `face`). They walk on their prints as a body does (`Walking`): heel down,
  rolled onto the sole and off the toe, the hips over the boot that stands, the arms swinging with
  the other leg; over the ladders and up the faces of ice as today's game has them (`OnRoute`).
  Pemba goes where the climb's core has him (#451), drawn between its steps, walking as fast as
  it moves him, his boots coming together where it stops him, and a step aside of a ladder's far
  end, facing it, its line in his hands, while he holds it for you to cross; under the benchmark, where no climb
  runs, he walks at his own pace a little short of 7 m ahead of you, eases in and out of his walk,
  stops on one boot with the other beside it, and looks back for you when you fall behind
  (`Leading`). Your own hands are the scanned hand in its liner glove (`climbers/hands/`,
  `HandScan`), curled a little as a hand hangs, or closed finger by finger round what it holds on a
  ladder or the ice (`HandGrip`, `OwnHands`), drawn in the figure's hands' places (`OwnGloves`,
  `shaders/glove`). Through a tent's door your body kneels, crawls and sits as the camps' way in
  and out has it (`climb.Passing`, #454), your eyes with it. Their shadows are cast by their coarse far-off meshes, unseen, not by the fine
  ones, the garments and the gloves: on the laptop that was most of what they cost. Other nodes
  change a figure as it's posed through one hook (`IFigureHook` in `src/Core/Climbers/FigureHooks.cs`,
  the Godot group `figure_hooks`): before posing they may change its stance, grips, look, turn and
  the player's eyes, or place it again; once posed they put things in its hands and hide a hand
  they draw a glove for, in `Order` (the rope work 0, the ice tools 10, the devices 20).
- **The rope work** (#455, `src/Ropework/`, `src/Core/Ropework/`): each climber's two cowstails,
  the carabiner, the jumar and the figure of eight on the fixed lines where the core has them, today's
  `ClimberRopes` and `RopeWork` hand for hand: clipped and unclipped by hand from the harness, the
  jumar slid up the line a stroke at a time, the rope lowered on and hauled in, your own gloves on
  the devices (`RopeGloves`); posed through the figures' hook at `Order` 0, the cowstails tied to
  their devices between the kit's rope steps (`Kit.Between`), the steel heard (`ClimbSound.Roped`).
  Up a ladder against a wall the hands and the boots go onto its real rungs a rung at a time, the
  right hand, the left foot, the left hand, the right foot (`LadderHolds`, `OnRungs`), each fist
  posed again till it closes round its rung (`FigurePose.Again`), the knees bent out to the side;
  a hand the rope work needs goes from its rung to the rope and back.
  A climber who falls, or lies dead or hurt, is today's falling body (`FallingBody`, `ClimberFall`):
  kicked off the ladder's side, off a wall backwards or off their feet as the physics has them going,
  tumbling against the drawn ground (`FallTerrain`) and the ladders' rails and rungs, caught by the
  cowstails' devices (`FallTies`), the hands going to them as they hang; on their feet again they
  get up from where the body lay, and your eyes ride on its head meanwhile (`FallEyes`). A broken
  ladder swings away under the body. `tools/fall-fixtures.ts` records today's falls
  (`tests/Ropework/falls.json`): the port keeps to them to 1e-8.
  Better than today's game where a line can't come up to the hand: by a taut line's anchor the hand
  holds the jumar where the rope comes (`SoftRope.Reachable`), and past a line's end it lets the
  jumar go rather than hold an empty fist. `tools/ropework-fixtures.ts` records today's numbers
  (`tests/Ropework/ropework.json`); a carabiner sliding on a line swings chaotically in today's game
  itself, so the tests check the numbers for as long as today's keeps to itself when nudged.
- **The ice tools** (#456, `src/IceTools/`, `src/Core/IceTools/`): the ice axe (the real one off
  the pack, `ToolModels`) and, with a second tool, the technical tool (`climbers/gear/ice-tool.glb`)
  in the climbers' hands as the core has their picks, drawn off the pack at a face of ice, swung
  into each pick, levered out for the next and strapped on again after (`HandTool`,
  `ClimberTools`, checked against today's game by `tools/icetools-fixtures.ts`); your hands are
  the scanned glove closed round each shaft (`ToolHands`), and the body stands up on its front
  points as far as its tools take (`ToolStance`), as the figures' hook at `Order` 10. A click
  swings where you look (`IceAiming`, the climb's `ToolAim`): up a face as high as you look, over
  its lip, or the crampons at your boots. Each strike leaves its crater, or the bowl of a plate
  broken off where it bites poorly, knocks chips, plates and powder off onto the drawn ground
  (`IceScars`, `DrawnIce`; drawn by `IceMarks` with `shaders/ice-craters`, baked once into a
  texture as the climb starts, `ice-mark` and `ice-powder`), is heard (`ClimbSound.Struck`), and
  jolts your eyes if it's yours (`StrikeKick`). Up a face, each boot kicked in a step higher leaves
  its front points' two slots in the ice, yours and Pemba's alike (`FrontPoints`, from the gait's
  phase). The coach (`IceCoach`, `IceTools.Coach.cs`): while
  the body climbs for you, its sheet asks at the foot of each face of ice come to from below whether
  you climb it yourself (`IceCoachSheet`), the body waiting there; climbing it yourself (the climb's
  `OwnIce`), its card ticks the steps (first pick, the other tool, feet up, over the lip), the keys
  to press stand along the bottom, a ring on the ice shows where the next click's pick goes, green
  where it bites, amber where poorly, red where not (`shaders/ice-ring`), and B hands the face back
  to the body. Climbing by hand the whole way (`--manual`), the card comes up at every face unasked.
- **The devices** (#486, `src/Devices/`, `src/Core/Devices/`): the radio, the GPS watch, the
  weather meter and the satellite tracker as real things in your hand, modelled to the millimetre of
  today's drawings (`DeviceModel`), each button a cap that goes in as it's pressed. G takes out the
  last one used, or the next; Q the radio; Esc puts it away (the core's `DeviceInHand`). It comes
  out of the chest harness, the chest pocket or the pack's strap into your right hand in its liner
  glove, held round its case finger by finger, the thumb going to the cap it presses
  (`DeviceHand`, a blend shape for each cap), and up in front of your eyes; the watch is read on the
  raised left forearm, the radio brought to your mouth to talk into (`DeviceHolding`, at
  `DeviceHold`'s pace). The meter's impeller turns with the wind. With one out its keys press its
  caps: the arrows, Enter, Backspace, L and Delete. Each one's screen is live on its glass
  (`DeviceFace`: a viewport a few pixels to the millimetre, laid on `DeviceModel.Plane`, lit by
  the sun or the headlamp, glowing while its backlight is on), read off the climb
  (`DeviceReadings`) and worked as today's are (`RadioTalk` with `BaseCampCalls`, `WatchPages`
  with `GpsWatch` and `SunClock`, `MeterScreens`, `MessengerMenu`, `SegmentDigits`, the long
  presses in `CapPresses`); the radio's talk and phrases and the meter's frostbite risk show on a
  plate at the left (`DeviceCaptions`), in content/devices.json's words. With the radio, the
  arrows pick a phrase and Enter says it. `EVEREST_DEVICE=wind` (radio, gps, wind, tracker;
  `tracker:ok` holds a cap down, `radio:ptt` says the first phrase) takes one out as the climb
  starts, for pictures.
- **The camps** (#454, `src/Camps/`, `src/Core/Camps/`): Base Camp's and Camp 1's own tents where
  the level pitches them (`TentPitch`), cut at load as today's game cuts them (`TentForm`,
  `TentCloth`, `CampTent`, checked against it by `tools/camp-fixtures.ts`), with their guy lines,
  stakes, the stones on Base Camp's rubble (scanned rocks, `camps/rocks/`) and what's inside: the
  inner tent, the mats, the stove, the lantern, the boots and the pack (`TentKit`,
  `camps/pack/`); Base Camp's big dome (`BigDome`); and the other teams' tents, each team's drawn
  at once (`FarTeams`), cut coarser and shaded plainer from 40 m (`shaders/tent_far_plain`), their
  shadows from the coarser cut; the small stones along the valances cast none. The flies let the light through as cloth does (`shaders/tent_fly`):
  the sun's side glows through to the inside, the inside is lit only by what comes through, and
  at night a lit tent glows round its lantern. The flies cast no sun shadow (render layer 19);
  the inner tent casts the tent's. `Camps` is the way into a tent and out (`ITentPassage`, called
  by the climb each frame, `TentWay`), opens the door, lights the stove and the lantern
  (`TentWatch`), and says how far the eyes open to the dim light inside (`Adaptation`).
- **The hazards seen** (#315, `src/Hazards/`, `src/Core/Hazards/`): drawn from the core's own
  warnings and strikes (`Climb.Rules.Hazards`, `HazardsSeen`), on the step the core has them. Towers
  of #452's shapes and ice stand over the serac stretches (`HazardTowers`), as the 2D picture
  stands them, one moved over a training collapse; when one goes it cracks, leans out and breaks
  into blocks cut from its own mesh (`IceMesh.Cut`), which land on the strike's step, shatter and
  settle, the same whatever the frame rate and when a climb is loaded (`SeracFall`, worked out on
  a thread); the stump and the rubble stay. An avalanche's powder pours off the wall above the
  stretch and across the trail (`PowderCloud`), and the view whitens inside it. A snow bridge
  leaves a hole down into the crevasse, seen through the stencil (`Crumble.Bridge`, `PitMeshes`,
  `shaders/hazard_pit*`); a broken ladder's lip crumbles after it. The dust is one draw of soft
  puffs (`shaders/hazard_dust`), each thinned where the ground under it cuts it (`PuffGround`), not
  by the scene's depth: once any material that reads `hint_depth_texture` is made, even off the
  scene, Godot 4.8's Mobile renderer resolves the depth buffer every frame for the rest of the game
  (about 0.5 ms on the laptop), so no 3D shader here reads it. The shake goes through the camera's offsets, the sound through
  `ClimbSound.Hazard` (`HazardsHeard`, today's in C#). `EVEREST_LOOK=hazards=0` leaves it all out.
- **Mountain sound** (`src/Sound/ClimbSound.cs`, `src/Core/Sound/`, #404) uses the six field and
  foley collections credited in [sounds/CREDITS.md](sounds/CREDITS.md). Your boots and Pemba's
  draw from 114 takes of hard and soft snow, ice, gravel, ladder rungs and ice breaking under
  the front points. The wind follows the changing sky and warns of gusts. Nearby tents flutter,
  the walls muffle the wind inside and the stove burns while cooking or melting snow. Breathing
  follows altitude, movement, fatigue and oxygen flow. A dedicated thread mixes these sounds with
  the gear, glacier and hazards through an echo and limiter into one `AudioStreamGenerator`.
  Tests compare the files, cut times and playback events with the reference climb.
- **The sky** (`shaders/sky.gdshader`, `src/World/Daylight.cs`) has today's colours by the hour;
  the sun casts shadows; at night the headlamp lights the way. **By the weather** (#450):
  `Daylight` holds the scene's one weather, which the snow reads too, and turns it over 4 seconds.
  `src/Core/WeatherSky.cs` says what each weather does to the sky (how much of it a deck of cloud
  covers, how much light and how much of the sun come through it, how low its base is, how far
  you see: snow's and a blizzard's from the knowledge base), and `SkyLight.cs` works the light out
  of a clear day's: the sun dimmed or gone (with no sun its shadows are off, which saves their
  cost), the sky's light greyer, the snow and the cloud's base lighting each other so a grey day
  over snow stays bright, the haze thicker, the exposure opened as an eye adapts by day. The sky
  shader draws cirrus streaking a clear sky and streaming in the wind, and a deck drifting over in
  cloud, low in snow, dark and close in a storm, from one square of noise (`src/Core/CloudNoise.cs`);
  `Daylight` reads the deck at the sun the same way, so the sun's light comes and goes as the
  cloud drifts over it. The peaks above the cloud's base fade into it (Godot's height fog). The
  drift and the deck's height reach the shader through global uniforms, so the sky's light, which
  Godot works out again whenever the sky's material changes, is worked out only when the hour or
  the weather does.
- **The night sky is the real one** (#525, `src/Core/Sky/`, `src/World/Heavens.cs`): the
  stars of the Hipparcos catalogue to magnitude 7, the naked eye's limit on a dark night up here,
  and the Milky Way's glow from NASA's map of its faint stars (`sky/`, made by
  `tools/make_sky.py`, credited in `sky/CREDITS.md`), where they stand over Base Camp at the climb's
  date and hour, turning with its clock, the Pole Star over the real north (`SkyCompass` turns the
  sky as the peaks are turned); the planets and the Moon at its phase where they are that night
  (`SolarSystem`, Schlyter's elements, Mallama and Hilton's magnitudes). Each star is a point as
  bright as it is against the night's sky (`StarLight`), dimmed and reddened low down, the brightest
  a little bigger, the faint ones white as the eye sees them; they come out through twilight by the
  sun's height, the brightest first. The shader finds a pixel's stars by its cell of the sky
  (`StarCells`) and turns the world's ways into the stars' frame with one global uniform,
  `sky_turn`, so the sky turning costs nothing more. `tests/Sky/` checks the positions against
  astropy's (`tools/sky_reference.py`): stars within 0.012°, the Sun, Moon and planets within 0.07°.
  `EVEREST_LOOK` tries looks: `stars=<times>`, `milky_way=<times>`, `faintest=<magnitudes more>`.
- **The light comes from the real sun and Moon** (#527, `src/Core/Sky/RealLight.cs`): the light
  table's colours, sky and exposure are read where its own sun is as high as the real one, on the
  same side of noon, and the light shines from where the real sun is (rising at 05:33 in the
  east-north-east on 20 April, due south and 74° up at noon), not the table's sun, which rose up
  the valley at 06:00. At night it's the real Moon's, the table's moonlight times its share by
  phase and height (`MoonShare`: a quarter Moon about a third, a thin crescent a few hundredths,
  none once it's set), and the exposure opens as the eyes adapt, up to twice on a moonless night.
  `Daylight.Light` is the light as drawn; `EVEREST_LOOK` `real_light=0` brings back the table's own.
  A full Moon high up dims the stars to about magnitude 4.5 and hides the Milky Way, and the air
  glows round it. Dark nights no longer step in bands: the Mobile renderer's screen buffer keeps ten
  bits a channel, which the night's exposure opens up to four times, so `use_debanding` is on for the
  scene and the sky shader adds its own half-step grain.
- **The snow in the air** (#407, `src/Weather/Snowfall.cs`), by the weather and the wind of the
  hour as today's game works them out (`src/Core/IcefallWind.cs`, `SnowLook.cs`, from the knowledge
  base): graupel or snowflakes falling round the eye in two nested boxes of grains and a third of
  veils (`shaders/snowfall.gdshader`), each grain drawn as long as it moves in a frame, a dot in
  calm and a streak in a gale, and blurred within a metre and a half; ice crystals glinting in the
  sun or the headlamp on a clear, calm, cold morning; the snow the wind lifts off the glacier
  riding its top in ribbons; spindrift streaming off the lips of the towers and the crevasses, and
  plumes off the summits seen from the glacier in the jet stream (`shaders/spindrift.gdshader`).
  At load the level's meshes are baked into the glacier's top (`src/Core/TopSurface.cs`), which
  the drift rides, the lips are found in, and the sun's shade over it is worked out from, so the
  snow in the towers' shade isn't sunlit. Nothing moves on the processor: the shaders place each
  grain from the time and the wind's drift, and the snow is lit by the scene's own sun, sky and
  headlamp, worked out once a grain (`shaders/snow_light.gdshaderinc`).
- **The benchmark** (`src/Timing/Benchmark.cs`) first goes round every place untimed, a second
  each (`--warmup`), so the work that follows loading isn't timed at the first places; then it goes
  to each place in `src/Core/Places.cs` at its hour, lets the picture settle, times every frame on
  the processor and the graphics card with vsync off, and takes a picture.
- **The screens** (`src/Interface/`, #406): the main menu over the Icefall at dawn, the
  pause over the climb's last picture held still, the settings; the climb's own screen
  (`ClimbHud`: the instruments, the keys, Pemba's subtitles, the coach's card, each on a dark
  plate; Pemba's words are today's lines at today's moments, `src/Core/Voice/`, and the coach's
  today's tips, `src/Core/Coach/`, drawn by `src/Coaching/`) and the sheets over it (the pack as a grid of pictures, the self-check as dials, both read live
  from the core by `ClimbViews`; the tent's stores, chores and doings as squares with their numbers
  under them, #487); one theme
  for all of them (`GameTheme.cs`: Jost and Inter in `fonts/`, the colours in
  `src/Core/Palette.cs`, the gear's pictures in `icons/` and the glyphs in `icons/ui/`), the words in
  `content/screens.json` and `content/hud.json` in English and Russian.
  `docs/design/godot-interface.md` is the design.

## Working on it

`dotnet test tests` runs the C# tests (the pure parts in `src/Core`). Godot 4.8 mono imports the
project with `godot --headless --path . --import`; `dotnet build Everest.csproj -warnaserror`
builds it. Without a graphics card (a cloud container), lavapipe draws it:
`xvfb-run -a -s "-screen 0 1920x1080x24" godot --path . --resolution 960x540 -- --benchmark --windowed --warmup=0 --settle=0 --measure=0 --frames=2 --out=/tmp/shots`
(a frame takes seconds, and the first shader compile minutes).

For the save/Continue integration check (#401), after importing and building with Godot .NET,
run `bash tools/check-save-continue.sh` from `godot/` on Linux. It launches three separate headless
processes per language (English and Russian), through the normal main scene and UI inputs:
start a climb with changed choices, consume food and wait for an autosave; Continue from that
checkpoint; then begin New climb and verify the prior progress is replaced. The runner creates
and removes its own temporary user-data profiles. This checks persisted state and UI wiring,
not rendered Windows gameplay or walking distance.

`--flat-ground` draws the ground and the ice one flat colour, unlit: the time it saves is what
their shading costs. Switches for looking into a picture, as environment variables: `EVEREST_LOOK="tonemap=2;exposure=1.2;shadows=0;prints=0"`
tries the tone curve (1 Reinhard, 2 Filmic, 3 AgX, 4 ACES), the exposure, and the sun's shadows
and the prints off, `lamp_shadow=0` the headlamp's shadows, and `climbers=0` leaves the climbers out, to see what they cost
(`peaks=0`, `camps=0`, `kit=0` and `ropework=0` likewise); each place's results also give `processMedian`,
the milliseconds the game's own nodes' `_Process` took a frame; `EVEREST_KINDS=1` paints each kind of mesh a flat colour of its own;
`EVEREST_GROUND_DEBUG=1` paints the ground's packed numbers (red: depth into a crevasse, green:
snow, blue: how much the ground lies back); `EVEREST_SNOW_LOOK="near.spread=0.1;veils.opacity=0.05"`
sets the snow's fields' fixed uniforms (the fields: near, middle, veils, crystals, drift, plumes,
summitplumes), and `EVEREST_SNOW_HIDE=veils,drift` leaves those fields undrawn, to time what each
costs.

`EVEREST_SCREENS` puts the screens up without hands and takes a picture of them
(`src/Interface/ScreensCheck.cs` lists its parts):
`EVEREST_SCREENS="open=settings;language=ru;shot=/tmp/shots/settings.png"` with the line above
minus its `--benchmark` options; `open=hud`, `hud-rope`, `pack` or `body` shows the climb's screen
with made-up readings. `bare` takes the mountain without the screens, and
`backdrop=/tmp/shots/bare.png` draws the screens over that picture instead of the mountain, in
seconds rather than minutes.

# Khumbu snow contacts

Start a climb at route metre 390 in daylight. Walk across the packed lane, out over the shoulder and back. Look down at the alternating heel and toe impressions, then turn to retrace them. Compare with metre 76 on bare ice and the moraine near Base Camp. No new controls are needed.

The two walkers use their own paths after the figures follow them. Crossing a gait mark generates one ground contact. Off-route paths already turn with travel. Returning along the route reverses the toe direction and exchanges left and right. Ladder, wall, suspended and teleport movement skip ground impressions. The footstep mixer takes the same surface, sink and position, retaining the existing rung and face sounds.

The route's bare stretches remain authoritative. The top drawn triangle further limits cover with its ice, rubble, slope and crevasse attributes. The existing snowpack grades resistance from the packed centre to loose snow. Dry wind removes up to three quarters of loose depth, blended by weather and distance from the trench. Snowfall uses the existing softness model. These are gameplay choices. Nothing edits the route, hazard logic, boot pose, controls, or Medium preset.

The visible depression is a compressed fraction of boot sink, limited by the shader's 75 mm ray. It uses the existing 1 cm print atlas and boot shape. The 128-entry ring stores changed pixels and the original trench values. A newer overlapping mark takes ownership. Reusing any of the 32 peripheral patches invalidates its old pixels. Aging starts to fill marks after 60 weighted seconds, restoring the trench by 100 plus queue latency. Wind, snow and storm advance this clock at 3×, 4× and 5×. The stronger of expedition and preview weather drives visual fading. At most one aging mark is processed per frame in addition to new contacts and ring evictions. Only dirty layers upload. Tracks are local to the climb and are cleared on restart.

## Repeat the checks

Run in Godot 4.8 .NET with .NET 10 from the godot directory in an isolated Linux checkout. Use a fresh profile for the scene check. The opt-in build includes the test node only for this run.

```sh
godot --headless --import
dotnet test tests
dotnet test core-tests
dotnet build Everest.csproj -warnaserror -p:CheckSnow=true
XDG_DATA_HOME="$(mktemp -d)" godot --headless --fixed-fps 30 --script res://tools/check-snow.gd -- --climb-through --quality=medium --seed=1 --hour=10:30 --along=390 --windowed --pictures=0
dotnet build Everest.csproj -warnaserror
```

The scene test advances the climb, walker and figures at fixed 50 ms intervals. It checks contacts across the shoulder at 390 m and bare ice at 76 m, then forces ring reuse and expiry. The test suite also checks reversal, sound, stops, wind, depth recovery, overlap, layer seams and patch replacement. Headless results measure correctness. Compare frame times on Windows hardware with the same route, resolution, seed and stock Medium settings before drawing performance conclusions.

## Follow-on work

Physical filling and persistent retracing bonuses would need accumulation, save and replay ownership. Slipping and bracing depend on the existing fall, belay and traversal systems. Load and crampon effects require checking the current gear and effort calculations for duplicate costs. Any boot pose changes belong with the traversal pilot. None of those mechanics are included here.

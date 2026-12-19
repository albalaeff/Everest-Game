# Khumbu walking pace and animation audit

**Hold for independent review and a rendered Windows manual climb through debrief.** The walking change cuts the long waits seen at `1a3d654` and avoids the three matched evacuations. It also brings Pemba under a training collapse during rescue in six matched cases where main avoids it. All six share the same random state at impact. His survival in those traces provides little assurance about other starts. Review this risk before merging.

## One change to ordinary travel

The scene keeps the original walk up to 1.10 m/s. Above it the result is 1.10 + 0.50 × (speed − 1.10), after technique and the original speed limit and before the original snow multiplier. This applies to the player and Pemba's ordinary movement. Ladder and tool-climbing steps use main's exact speed calculations. Three tests compare the next ten moving steps to unmodified controls after entering the block ladder, first crevasse or first ice face together.

The prior PR kept 20% of excess speed and slowed technical travel too. The rejected 2.10 m/s flat trial is excluded. No new clock, hazard, exposure, kit, recovery, posture, input, camera, snow or rendering rule is involved. The policy stays outside the save. Carriage, rescue, emergency movement and the original physical launch on a slip keep their existing treatment.

## Matched scene comparison

Main was `8f3ec42254d402ef1f8b1b365e84bbf2fe6202b9` and the held PR was `1a3d65499a9b2fa3fff7eb8ba136a8f3b83cb339`. “Walk” denotes the walking-only candidate. Each ran in Godot 4.8 .NET, Linux, headless Mobile, stock Medium, 30 and 60 Hz frames, 20 simulation steps per second. Each step represents 3.6 mountain seconds. There were 72 observed runs and 12 separate driver launches without a script. Each used a fresh disposable profile.

The assisted through driver started at 10 m at 03:00 with seeds 1 and 12, 10-minute limit, no images, no skips, default route, hour, rate and hazards. All driver runs used the normal 655.5 m target. Standard observed traces start moving at step 1. Direct launches can differ slightly in input alignment. Neither set qualifies for a performance gate.

For Go on climbing, each build received identical step-zero saves per condition. Starting positions were 10 and 14 m. Matched steering began at simulation step 23 in two different frame phases. The first moving physics sample was step 24 or 25. Step 25 at 30 Hz reproduces the previous retest, including identical player and Pemba motion and risk histories on main and the held PR for both equipment starts and seed 12. Recording only the steering tick misses this difference.

The menu harness kept normal screens, followed the route with forward input, closed ice coaching, and used the existing F timing after 60 seconds without a metre of progress. It stopped after 15 seconds of no progress near camp or 800 seconds overall. No added supply, refit, rescue or skip commands. These were scripted assisted approaches. Separate manual controls held forward only through 31.5 m and released for 40 ticks. All 12 stopped on the next step with zero further progress. This leaves manual technical travel unverified.

### Exposure and supplies

Time under seracs counts mountain minutes inside the three serac zones. Its parts are mutually exclusive. Count falling first, then stationary, then moving on ladder, moving on ice and remaining ground movement. These totals and stationary minutes reconcile tick for tick with both logbooks. Exposed is a separate, overlapping measure of time unclipped where a slip can cause a fall. Water and food are deficits at the endpoint. Fatigue is the percentage spent at that point. Falls include held falls.

| Seed / Hz | Build | Elapsed | Under | Stopped | Ladder + ice | Ground | Falling | Exposed | Water L / food kcal | Fatigue | Falls / held |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 / 30 | Main | 6:19:59 | 73.62 | 26.58 | 27.96 | 19.08 | 0.00 | 11.04 | 0.871 / 1140 | 1.08% | 2 / 1 |
| 1 / 30 | Held | 10:13:59 | 150.18 | 61.92 | 48.42 | 38.10 | 1.74 | 14.88 | 1.407 / 1842 | 1.14% | 2 / 2 |
| 1 / 30 | Walk | 6:51:47 | 81.84 | 26.64 | 27.90 | 27.30 | 0.00 | 11.88 | 0.944 / 1236 | 1.46% | 1 / 1 |
| 1 / 60 | Main | 6:19:59 | 73.62 | 26.58 | 27.96 | 19.08 | 0.00 | 11.04 | 0.871 / 1140 | 1.08% | 2 / 1 |
| 1 / 60 | Held | 10:14:10 | 149.64 | 61.92 | 47.40 | 38.04 | 2.28 | 14.88 | 1.407 / 1843 | 1.11% | 2 / 2 |
| 1 / 60 | Walk | 6:51:40 | 81.84 | 26.64 | 27.90 | 27.30 | 0.00 | 11.88 | 0.943 / 1235 | 1.46% | 1 / 1 |
| 12 / 30 | Main | 6:23:49 | 80.76 | 33.96 | 24.96 | 19.02 | 2.82 | 9.36 | 0.880 / 1152 | 0.46% | 2 / 2 |
| 12 / 30 | Held | 10:19:52 | 149.64 | 61.86 | 47.52 | 38.04 | 2.22 | 14.88 | 1.421 / 1860 | 0.61% | 3 / 3 |
| 12 / 30 | Walk | 6:49:37 | 81.84 | 26.64 | 27.90 | 27.30 | 0.00 | 11.88 | 0.939 / 1229 | 1.44% | 1 / 1 |
| 12 / 60 | Main | 6:23:53 | 80.40 | 32.94 | 24.96 | 19.68 | 2.82 | 9.36 | 0.880 / 1152 | 0.46% | 2 / 2 |
| 12 / 60 | Held | 10:34:01 | 150.72 | 62.04 | 48.48 | 37.86 | 2.34 | 14.88 | 1.453 / 1902 | 0.61% | 5 / 5 |
| 12 / 60 | Walk | 6:49:26 | 81.30 | 25.02 | 27.90 | 28.38 | 0.00 | 11.88 | 0.938 / 1229 | 1.45% | 1 / 1 |

On seed 1 at 30 Hz the player saved 68.34 minutes under seracs against the held PR. Stops accounted for 35.28, technical movement 20.52, ground movement 10.80 and falls 1.74. The candidate still spent 8.22 more minutes there than main. Pemba's totals were 69.42 / 132.90 / 81.42 minutes for main / held / walk. His exposed time was 7.08 / 12.48 / 9.12 minutes. Waits, falls and random draws also change with pace.

The seed 1 candidate had one caught fall near 248 m. The player hung for 17 ticks and held F for 269 ticks at the broken crossing, with 232 actively hauling. Seed 12 had one caught fall near 379.5 m, 83 hanging ticks and 235 active haul ticks in a 284-tick hold. Player F was released in all candidate runs. On seed 12 at both rates the 72-tick collapse caught neither actor. The player was clipped on ice at 309.008 m immediately before impact, below the 309.715–317.715 m footprint. Pemba was retreating at 317.750 m, just 3.5 cm clear. The earlier discarded flat trial’s seed 12 death did not repeat.

### Assisted menu phases

Player minutes under seracs on the same saved starts with each steering phase. The clocks include the final wait near camp, so use the driver table above for elapsed time to its target.

| Seed | Hz / first move | Main | Held | Walk |
| --- | --- | ---: | ---: | ---: |
| 1 | 30 / 24 | 73.62 | 149.52 | 81.84 |
| 1 | 30 / 25 | 73.62 | 150.18 | 81.84 |
| 1 | 60 / 24 | 73.62 | 149.64 | 81.84 |
| 1 | 60 / 25 | 73.62 | 149.64 | 81.84 |
| 12 | 30 / 24 | 80.76 | 150.72 | 81.84 |
| 12 | 30 / 25 | 80.76 | 149.64 | 81.84 |
| 12 | 60 / 24 | 80.40 | 150.72 | 81.30 |
| 12 | 60 / 25 | 73.14 | 150.72 | 81.30 |

### Equipment, rescue and the training event

Seed 1179280607 came from the ordinary New Game path through Next and Set off. The checked twin differs only in the three player equipment flags and initial water deficit (0 L checked, 1 L unchecked). The first loose crampon on unchecked runs was at the popcorn drop around 150.06 m on main and walk. On the held PR it was at the earlier popcorn crevasse at 92.50 m in physics (about 92.75 m drawn). The change in pace shifts where the existing one-hour threshold is met. The excess evacuations on the held PR were a repeatable, phase-sensitive gameplay regression. They were avoidable under the same seed and gear on main.

Values below are player minutes under seracs / exposed. Evacuations ended before the zones and cannot be scored as an exposure improvement.

| Kit | Hz / first move | Main | Held | Walk | Walk falls / held | Walk struck |
| --- | --- | --- | --- | --- | --- | --- |
| Unchecked | 30 / 24 | 177.90 / 9.36 | 249.78 / 20.04 | 182.28 / 11.88 | 4 / 4 | Pemba |
| Unchecked | 30 / 25 | 169.74 / 9.36 | Evac / 67.50 | 162.48 / 15.18 | 5 / 4 | Neither |
| Unchecked | 60 / 24 | 177.90 / 9.36 | Evac / 67.50 | 163.02 / 11.88 | 4 / 4 | Pemba |
| Unchecked | 60 / 25 | 176.58 / 9.36 | Evac / 67.50 | 163.02 / 11.88 | 4 / 4 | Pemba |
| Checked | 30 / 24 | 159.60 / 9.36 | 97.50 / 17.22 | 163.14 / 11.88 | 2 / 2 | Pemba |
| Checked | 30 / 25 | 159.60 / 9.36 | 235.74 / 17.22 | 178.32 / 11.88 | 2 / 2 | Neither |
| Checked | 60 / 24 | 159.60 / 9.36 | 234.36 / 17.22 | 163.02 / 11.88 | 3 / 3 | Pemba |
| Checked | 60 / 25 | 159.60 / 9.36 | 234.36 / 17.22 | 163.02 / 11.88 | 3 / 3 | Pemba |

**A new rescue risk remains.** When the player reached the warning at 306.700 m on the six affected runs, Pemba was at 314.170 m. Exactly 72 ticks later the player was hanging at 308.991 m with both clips on the serac wall. Pemba was hauling at 310.155 m with both clips on the big approach, inside the 309.687–317.687 m strike. He fell, released the hold by tick +2, stopped falling by +5 and resumed hauling at +6. The six cases share 5,326 draws before impact and the same next draw sequence. They are correlated repetitions. The game's clipped fatality probability for a serac hit is 0.5. Main had zero hits here. The held PR had one player hit at 30 Hz, checked, first move 24. Three held unchecked runs evacuated earlier. No run in the matrix recorded a death. Survival for one draw sequence does not settle fairness.

### Camp 1 is a separate check

Both main and walk stopped short in all 16 assisted menu routes each. On walk the player was at 657.569 m with Pemba at 659.557 m, a 1.989 m gap. Only Pemba logged arrival. The through driver stops four metres before the 659.50 m entrance. Neither the driver's target nor a nearby camp shown on the pack counts as player arrival.

The held build had one exceptional player arrival on checked 1179280607, 30 Hz, first move 24. Pemba stayed at 423.725 m. After the player crossed the threshold, the scene paused at 663.816 m. No visible debrief was confirmed. The other held menu runs stopped short or evacuated. No spacing or arrival rule was changed.

## Motion and stride fit

At 12–18 m on the centre line the player's median steady route speed was 4.20 / 1.72 / 2.65 m/s. At 21–31 m, roughly 43% grade, all three measured 0.931 m/s. Pemba's corresponding speeds were 4.20 / 1.72 / 2.65 and 1.349 / 1.150 / 1.226 m/s. Samples use consecutive advancing ticks, with neither actor being measured on a ladder, on ice or in a fall. The original ground speed on Pemba's uphill sample exceeds 1.10.

The seed 1 post-pose trace at 30 Hz gives median metres of root travel per ground step of 0.62 for the player and 0.66 for Pemba. Median positive steady walking phase rates were about 193 / 141 / 166 and 278 / 156 / 212 steps per minute. The candidate's short flat start was quicker at 262 / 250. The old policy test failed at 154 steps/minute against a 147 ceiling on the 2.08 m/s player input. The new policy would also exceed its 159 ceiling on the 3.19 m/s guide input. The tests now pin exact input/output speeds and technical travel parity. No animation clock or stride length was adjusted. Review whether the faster cadence still feels deliberate, especially Pemba on ice. On horizontal ladders with rest steps, steady upright ladders and steady ice, respectively, measured median step rates were 153 / 199 / 178 for the player and 222 / 288 / 420 for Pemba. These are positive pose phase increments expressed per minute.

On the flat start at 10.1–19.2 m the same sole on consecutive moving frames during mid-support shifted at most 0.73 mm for either actor at either rate with stride weight ≥0.999. The 30 Hz candidate sample had 22 player and 12 guide pairs. For left/right index i = 0/1 use ((2 × (phase − 0.75) + 0.42 − i) modulo 2) / 1.12 in [0.17, 0.56]. Including settling frames at weight ≥0.5 raised Pemba’s peak to 32.9 mm at 30 Hz and 26.3 mm at 60 Hz. A separate slope-adjusted check includes approach and turning poses. At 30 Hz with weights ≥0.5 near 147–150 m, Pemba's peak was 215 / 78 / 143 mm. This phase-based estimate includes the transition onto the ladder. At full weight the largest 30 Hz player shift on the route was 90 mm at 618.03 m. The 21–31 m player climb had no qualifying full-weight pairs. These samples cannot certify contact during a handoff or exclude sliding. Inspect the turns, the approach to the drop and the rope change around 617–620 m on Windows.

## Coverage by route section

Figures below count walking-only seed 1 pose frames at 30 Hz unless otherwise specified. The grid covers the standard through-run from 10 m until the target. For each actor the first and last sections are partial. The seed 1 traces had finite camera positions, roots, soles and hand coordinates throughout. A zero means the event was absent in this run.

- Ground counts moving non-fall frames in ground mode. Starts/stops count changes of the physics moving flag, including interruptions at clips. Peak turn is the largest absolute wrapped change of root yaw in degrees in one frame, including falls.
- Steps estimate forward ground half-cycles from positive unwrapped stance phase increments under a quarter cycle on entering each moving, non-falling sample from another ground frame. Grip/pick counts frames with either hand grip above 0.5 and frames with one or more planted picks, respectively.
- Changes count pose mode transitions at the receiving section. Fall/hang/haul are separate flags and can overlap. A flagged frame locates an action for inspection. It cannot establish the quality of contact.

| Section (m) | Actor | Ground | Starts/stops | Peak turn | Steps | Grip / pick | Changes | Fall / hang / haul |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Moraine 0–20 | Player | 123 | 3/2 | 4.0° | 16.7 | 19 / 0 | 0 | 0 / 0 / 0 |
| Popcorn 20–169.875 | Player | 1651 | 19/19 | 21.97° | 131.9 | 1407 / 218 | 11 | 0 / 0 / 0 |
| Maze 169.875–384.25 | Player | 1053 | 19/19 | 39.93° | 68.5 | 2092 / 255 | 12 | 25 / 25 / 348 |
| Football Field 384.25–410.25 | Player | 315 | 0/0 | 5.86° | 43.1 | 315 / 0 | 0 | 0 / 0 / 0 |
| Upper Icefall 410.25–568.5 | Player | 273 | 13/13 | 33.86° | 24.0 | 1819 / 318 | 12 | 0 / 0 / 0 |
| Western Cwm 568.5–669.5 | Player | 635 | 15/15 | 11.0° | 68.7 | 706 / 0 | 4 | 0 / 0 / 0 |
| Moraine 0–20 | Pemba | 69 | 2/1 | 3.59° | 9.4 | 13 / 0 | 0 | 0 / 0 / 0 |
| Popcorn 20–169.875 | Pemba | 1320 | 15/15 | 21.59° | 120.3 | 1612 / 100 | 10 | 0 / 0 / 0 |
| Maze 169.875–384.25 | Pemba | 942 | 20/20 | 22.07° | 61.8 | 4000 / 122 | 12 | 0 / 0 / 374 |
| Football Field 384.25–410.25 | Pemba | 297 | 0/0 | 8.1° | 40.5 | 296 / 0 | 0 | 0 / 0 / 0 |
| Upper Icefall 410.25–568.5 | Pemba | 219 | 8/8 | 31.62° | 19.4 | 1792 / 156 | 12 | 0 / 0 / 0 |
| Western Cwm 568.5–669.5 | Pemba | 576 | 12/13 | 28.22° | 68.3 | 935 / 0 | 4 | 0 / 0 / 0 |

### Ladder entries and exits

Every named ladder recorded an entry and exit for both actors at both frame rates on seed 1. Occupied frame counts below include waits. Mode is the most common player pose on that ladder. The counts do not verify a clean mount, rung contact or hand alignment.

| Ladder | Banks (m) | Mode | Player frames 30 / 60 | Pemba frames 30 / 60 |
| --- | --- | --- | --- | --- |
| block | 33–36 | Upright | 91 / 183 | 63 / 126 |
| first-crevasse | 39.5–64.5 | Across | 61 / 123 | 42 / 84 |
| popcorn-crevasse | 92.5–124.625 | Across | 114 / 228 | 79 / 159 |
| popcorn-drop | 150–153.625 | Upright | 78 / 156 | 56 / 111 |
| tower | 169.875–176.25 | Upright | 193 / 387 | 134 / 267 |
| twin-crevasse | 178.5–199.25 | Across | 36 / 72 | 26 / 51 |
| wide-crevasse | 201.5–248 | Across | 128 / 255 | 97 / 195 |
| slot | 261.625–294.75 | Across | 49 / 99 | 34 / 69 |
| big-crevasse | 319.75–379.5 | Across | 171 / 342 | 118 / 237 |
| upper-wall | 412.25–421.625 | Upright | 294 / 588 | 202 / 405 |
| upper-crevasse | 424.125–495.5 | Across | 94 / 189 | 64 / 129 |
| upper-drop | 497.5–502.75 | Upright | 113 / 225 | 80 / 159 |
| high-wall | 507.875–513 | Upright | 173 / 345 | 118 / 237 |
| top-crevasse | 522.625–568.5 | Across | 102 / 204 | 71 / 141 |
| cwm-crevasse | 584.125–612.75 | Across | 86 / 171 | 58 / 117 |
| last-crevasse | 625.25–642.5 | Across | 47 / 93 | 32 / 63 |

### Pemba fall drill

The branch’s existing opt-in drill still induced the slip at 34.262 m at both rates. It passed hanging, grip, remount and Down/Dead pose checks. In a separate control, main’s older probe waited through the sliding jumar until 35.243 m at 30 Hz and 35.173 m at 60 Hz. It missed the lower half of the ladder and failed the remount assertion. The branch probe checks the physical attachments and sliding hand before inducing the slip. Neither the branch probe nor Pemba’s recovery changed in this revision.

## Remaining checks

A separate historical drill with the earlier policy staged turns and restarts at 0, 390, 655.5, 659.5 and 669.5 m. No such repositioning was used in this comparison. The first ten metres and the camp interior still lack continuous coverage here. Manual tool release, independent player and Pemba recovery in each section, death, tents, controller use and a completed debrief remain outside this route audit.

The cloud's display preflight failed before rendering. Headless measurements can observe bones, hands, grips, picks and camera positions. **Every section and every ladder still needs rendered Windows review** in the regular first-person view and an external view of Pemba. Include both ladder banks, stops, turns, rope catches and tool transitions, particularly 147–154, 248, 304–318, 319.75–379.5 and 497.5–521 m. Verify a normal manual arrival, banner, debrief and continuation using separate expendable profiles. Verify build.txt for each archive. Use stock Medium at 1920×1080 with the Mobile renderer. Do not treat assisted progress, software timing or a successful export as Windows clearance.

## Reproducing the audit

From an imported Godot project with the repository's .NET SDK, run the following in `godot/` on Linux. For a baseline, copy the same two probe files and just the conditional `CheckPace` compile line into a detached checkout of the base. Keep each run's profile and output directory separate.

```sh
dotnet test tests
dotnet test core-tests
dotnet build Everest.csproj -warnaserror -p:CheckPace=true
d=$(mktemp -d)
XDG_DATA_HOME="$d/data" XDG_CONFIG_HOME="$d/config" XDG_CACHE_HOME="$d/cache" \
  godot --headless --fixed-fps 30 --script res://tools/check-pace.gd -- \
  --climb-through --seed=1 --quality=medium --pictures=0 --windowed --out="$d"
find "$d" -name motion.csv -o -name climb.json
dotnet build Everest.csproj -warnaserror
```

The optional probe runs after the pose hooks and records both figures, each sole and hand, motion state, picks, grips, the first-person camera and Pemba's duty. For the camp drill set `KHUMBU_STOPS=1` on a fresh headless invocation with `--along=0 --hour=10:30`. It disables the through driver and emits only the trace. For paired stills in a fresh display session, replace `--headless` with `--resolution 1920x1080 --disable-render-loop`, add `--hour=10:30 --to=66`, and set `KHUMBU_SHOTS=13,34.4,52`. The two captures use the regular player camera and a temporary observer beside Pemba at the same simulation instant. The actor can be at a different point in his stride in each run.

Scene runs emitted the existing shutdown warnings for canvas items and objects plus a camera allocation error on exit. Through-run summaries and the motion traces were written before shutdown.

## Benchmark boundary

The normal game and the live climb-through apply the same policy. The fixed-view `--benchmark` has no running expedition and retains the original staged motion. The unmodified route check in `StuckWatch` requires a complete, timed, rendered run without skips, skip permission, a custom start, target or hour, and at time scale 1. The headless drivers reported `routeEligible=false` and `gateEligible=false`. A bounded capture is also ineligible. Neither fixed-step throughput nor a Windows export proves the #400 performance gate. A clean rendered Windows run on target hardware still needs independent resolution, Medium settings, frame pacing and dropped-frame checks. Recheck both characters' contacts and timing on the combined traversal changes before visual sign-off.

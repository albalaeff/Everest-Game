# Khumbu pace and animation audit

## What changed

Ordinary player and Pemba travel in the Godot scene now covers less distance per step of the simulation. The same ground prints and ladder and ice phases drive the poses. There is no separate animation speed, follow delay or root offset.

The speed curve leaves an already slow step alone. Above the reference speed it keeps 20% of the surplus. The references in drawn metres per second are 1.10 for walking, 0.70 across a ladder, 0.35 on a vertical ladder and 0.28 on ice. Ladder values interpolate by the absolute sine of the slope. These are playtest choices based on the existing strides. They allow about 100 ordinary ground steps a minute at the reference speed, with headroom for technique and pace, and a more deliberate rhythm on rungs and front points. They do not represent measured human speeds at altitude.

The ground calculation uses the original technique and cap, then applies the same snow multiplier to the new speed. It shares one step between forward and sideways movement. Slips and stepping off edges retain the original launch speed. Carriage, rescue, emergency retreat, falls, lowering, jumar, haul, tool placement, assistance, input bindings and time scale retain their existing rules. The policy lives outside the save and the reference simulation. Changes to movement can still change exposure to weather and hazards, which climber is waiting and which random events occur.

## Playability after the main refresh

Hold for rendered Windows play. The comparison below uses main `8f3ec42` and the merged pace code at `076e57b`, including the camera, axe and Pemba work. The original pose grid below retains its original baseline. The traversal pilot #541 is separate.

Both builds ran the same scene headless on Linux with stock Medium, 30 Hz frames, 20 Hz simulation, a fresh profile per run and the normal 03:00 start. The standard assisted driver had a 10-minute limit, no skip permission and no start, hour, target or rate overrides. Both climbers used all 16 ladders on each through-run. All four runs reached the 655.5 m diagnostic target with zero skips. None logged a player arrival at 659.5 m. The driver reports interpolated metres, which can differ slightly from the last physics tick.

| Scenario | Build | Player end (m) | Elapsed h:mm:ss | Exposed / under seracs (s) | Water / food deficit (L / kcal) | End fatigue | Falls / held |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Driver 1 | Main | 655.59 | 6:19:59 | 662 / 4417 | 0.871 / 1140 | 1.08% | 2 / 1 |
| Driver 1 | Tuned | 655.53 | 10:13:59 | 893 / 9011 | 1.407 / 1842 | 1.14% | 2 / 2 |
| Driver 12 | Main | 655.52 | 6:23:49 | 562 / 4846 | 0.880 / 1152 | 0.46% | 2 / 2 |
| Driver 12 | Tuned | 655.53 | 10:19:52 | 893 / 8978 | 1.421 / 1860 | 0.61% | 3 / 3 |
| Continue 1 | Main | 657.72 | 6:40:05 | 662 / 4417 | 0.917 / 1201 | 0% | 2 / 1 |
| Continue 1 | Tuned | 657.60 | 10:34:55 | 893 / 9011 | 1.455 / 1905 | 0% | 2 / 2 |
| Unchecked 1179280607 | Main | 657.65 | 7:45:18 | 562 / 10184 | 2.066 / 1396 | 0% | 4 / 4 |
| Unchecked 1179280607 | Tuned | 7.66 | 4:24:32 | 4050 / 0 | 1.606 / 794 | 0% | 2 / 0 |

Elapsed time includes waits. Exposed counts unclipped time where a slip would cause a fall. The serac column is an independent measure. Deficits come from the body at the last tick. Both actors stayed rated Fresh and kept their supplies (player 2 L and 2 bars, Pemba 3 L and 3 bars). On driver seed 1 Pemba's exposure rose from 425 to 749 s and time under seracs from 4165 to 7974 s. His deficits matched the player's, fatigue rose from 0.17% to 0.61%, and his fall records changed from one unheld to two held, all zero drop. On both driver seeds he logged arrival on main and stopped just short on the tuned build. The tuned player was hungry and Pemba was hungry and thirsty. These clear-weather samples cannot establish a typical success rate.

For the menu checks a temporary observer saved the expedition at step zero. Go on climbing opened an identical copy on each build with normal screens enabled. The harness steered forward along the trail, closed ice coaching, used the existing F recovery timing and stopped after 15 seconds without progress near camp or 800 seconds of play. On seed 1 Pemba arrived at 659.54 / 659.52 m. The player held just under 2 m behind him, consistent with the spacing rule on both builds. A nearby pack location of Camp 1 is insufficient evidence of arrival. Neither player entered, so neither got an arrival debrief.

The unchecked case started via New Game, Next and Set off with default choices, including the 1 L starting deficit. Replaying its step-zero save produced identical motion logs within each build across two trials. On main Pemba arrived and the player stopped behind him. With tuning, unheld falls at 73.35 and 144.14 m led to evacuation to Base Camp. Pemba ended at 5.51% fatigue carrying the player. The game paused on evacuation. Headless rendering did not show a debrief. Compare normal controls, gear choices, resource use and the actual ending on Windows before deciding whether the pace is playable.

### Matched movement and fall checks

On seeds 1 and 12 the same player's median steady route speed at 12–18 m changed from 4.200 to 1.720 m/s. At 21–31 m, about 43% grade, it stayed at 0.931 m/s. The corresponding medians along the drawn line were 4.298 to 1.765 and 0.975 to 0.973 m/s. Pemba's route medians were 4.200 to 1.720 and 1.349 to 1.150 m/s. These are consecutive advancing ticks on the centre line with both samples moving on foot, excluding ladders, ice, hanging, falling and incapacitation. The player's uphill speed already falls below the ground reference.

On the block ladder the original 60 Hz check waited for both visible devices to be riding the line simultaneously after 34.25 m. At the slower pace the right hand was sliding the attached jumar there. The next release at 34.793 m put the forced slip in the upper half, where Pemba recovered onto the upper lip. A later control slip on main at 35.173 m also ended on the lip. The opt-in audit now observes both anchors on approach, requires both physical attachments throughout the armed approach and accepts the right wrist on the sliding jumar at the slip. It fails if the lower half is missed. The recovery, grip and casualty assertions are unchanged. At both 30 and 60 Hz it triggered at 34.262 m on main and 34.261 m tuned. All four checks passed.

## Original travel and stride measurements

Godot 4.8 .NET, actual main scene on Linux, stock Medium, assisted climb-through, seed 1 at 03:00. Both traces sampled poses at fixed 30 Hz and physics at 20 Hz. Baseline `6de3b0891c8d4c1b841868a67c5b97c47bae826a` includes the snow work in #542. The instrumentation is opt-in. The comparison excludes the unmerged traversal pilot #541, wider traversal #540, the camera work, the tool changes in #545 and Pemba’s visual changes in #546. The refresh above measures the combined gameplay changes. The original pose samples here predate those changes.

| Mode and selected gait | Metres per step | Player m/s | Player steps/min | Pemba m/s | Pemba steps/min |
| --- | ---: | ---: | ---: | ---: | ---: |
| Ground, steady | 0.62 / 0.66 | 2.077 → 1.465 | 201 → 142 | 3.189 → 1.720 | 290 → 156 |
| Across, rest step | 0.56 | 1.432 → 0.856 | 153 → 92 | 2.074 → 0.987 | 222 → 106 |
| Upright, steady | 0.28 | 0.927 → 0.473 | 199 → 101 | 1.379 → 0.558 | 295 → 120 |
| Ice, steady | 0.22 | 0.653 → 0.355 | 178 → 97 | 1.576 → 0.548 | 430 → 150 |

The arrows compare medians of advancing ticks, grouped by gait and pose mode. Use the first sample of each new tick against the previous frame, a positive change above 0.001 m/s, the same mode and ladder, a moving body, and matching on-ice and ladder flags. Exclude falls, casualties, deaths, hauling and lowering at either end. Pemba's values include brief emergency travel where those filters admit it. The distribution of slopes, waits and duties changes between runs. Steps/min is a cadence estimate from speed × 60 / spacing (`Footfalls.Gait` and `ClimberGait.Step`). A visible plant can differ from this estimate. Distance uses `Route.DistanceAt(Climb.AlongOf(id))` so crossings follow the drawn line, avoiding the deep glacier floor under a ladder.

| Seed 1 | Original | Tuned |
| --- | ---: | ---: |
| Clock at standard stop | 09:19 | 13:13 |
| Mountain time including interruptions | 6 h 19 min | 10 h 13 min |
| Simulation ticks / seconds | 6,333 / 316.65 | 10,233 / 511.65 |
| Ticks advancing on foot, player | 3,629 | 6,265 |
| Pose samples per character | 9,500 | 15,350 |
| Last sampled player / Pemba position (m) | 655.72 / 659.54 | 655.58 / 659.26 |
| Skips | 0 | 0 |

The longer exposure is material. The player advanced for about 3.63 → 6.27 mountain hours (positive distance on a moving, non-falling tick). The technique notes' 3–7 hours assume continuous travel without anchor stops. The tuned total with interruptions exceeds that range. Both runs paused at the wide crevasse, held F at about 248 m, continued and ended alive and upright, rated Fresh. The stop check uses the interpolated position. Both reached its target of 655.5 m, four metres before Camp 1. Tent arrival remains unverified.

A second tuned through-run on seed 12 reached the target at 13:19 with zero skips, both actors on all 16 ladders and Pemba at 659.33 m. The player fell at 321.34, 511.20 and 625.61 m and returned to their feet at 379.50, 513 and 642.50 m. The driver held F at 379.6 m. Across a crevasse those large changes of route coordinate do not measure free-fall distance. Inspect the ladder and rope visually before deciding whether the recovery looks correct.

## Coverage by route section

Figures below count tuned pose frames unless otherwise specified. The grid covers the standard through-run from 10 m until the target. For each actor the first and last sections are partial. The seed 1 traces had finite camera positions, roots, soles and hand coordinates throughout. A zero means the event was absent in this run.

- Ground counts moving non-fall frames in ground mode. Starts/stops count changes of the physics moving flag, including interruptions at clips. Peak turn is the largest absolute wrapped change of root yaw in degrees in one frame, including falls.
- Steps estimate forward ground half-cycles from positive unwrapped stance phase increments under a quarter cycle on entering each moving, non-falling sample from another ground frame. Grip/pick counts frames with either hand grip above 0.5 and frames with one or more planted picks, respectively.
- Changes count pose mode transitions at the receiving section. Fall/hang/haul are separate flags and can overlap. A flagged frame locates an action for inspection. It cannot establish the quality of contact.

| Section (m) | Actor | Ground | Starts/stops | Peak turn | Steps | Grip / pick | Changes | Fall / hang / haul |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Moraine 0–20 | Player | 182 | 2/1 | 1.7 | 17 | 21 / 0 | 0 | 0 / 0 / 0 |
| Moraine 0–20 | Pemba | 106 | 2/1 | 6.7 | 9 | 17 / 0 | 0 | 0 / 0 / 0 |
| Popcorn 20–169.875 | Player | 1959 | 18/18 | 25.5 | 133 | 2182 / 398 | 11 | 0 / 0 / 0 |
| Popcorn 20–169.875 | Pemba | 1737 | 13/13 | 70.0 | 121 | 2496 / 299 | 11 | 0 / 0 / 0 |
| Maze 169.875–384.25 | Player | 1322 | 22/22 | 56.3 | 69 | 3276 / 510 | 12 | 53 / 53 / 348 |
| Maze 169.875–384.25 | Pemba | 1231 | 19/19 | 17.2 | 63 | 5427 / 336 | 11 | 0 / 0 / 400 |
| Football Field 384.25–410.25 | Player | 471 | 0/0 | 6.1 | 43 | 471 / 0 | 0 | 0 / 0 / 0 |
| Football Field 384.25–410.25 | Pemba | 454 | 0/0 | 6.8 | 40 | 454 / 0 | 0 | 0 / 0 / 0 |
| Upper Icefall 410.25–568.5 | Player | 360 | 13/13 | 35.0 | 24 | 3501 / 551 | 13 | 44 / 44 / 0 |
| Upper Icefall 410.25–568.5 | Pemba | 327 | 9/9 | 34.5 | 21 | 3287 / 153 | 12 | 0 / 0 / 43 |
| Western Cwm 568.5–669.5 | Player | 850 | 13/13 | 10.7 | 69 | 896 / 0 | 4 | 0 / 0 / 0 |
| Western Cwm 568.5–669.5 | Pemba | 842 | 12/12 | 22.3 | 68 | 1206 / 0 | 4 | 0 / 0 / 0 |

### Boots, hands, transitions and recoveries

On the flat start between 10.1 and 19.2 m, check the same sole on consecutive moving frames during the middle of support. For left/right index i = 0/1 use ((2 × (phase − 0.75) + 0.42 − i) modulo 2) / 1.12 in [0.17, 0.56], derived from `Walking`. At stride weight ≥0.999 the largest world-space displacement was 0.00 → 0.50 mm for the player (8 → 47 pairs) and 0.58 → 0.12 mm for Pemba (3 → 24 pairs). Small samples, especially at the old pace. Including weights ≥0.5 catches Pemba's existing settling motion, 25.66 → 20.88 mm peak. This checks sliding on a short flat stretch only. Inclines, lateral movement, boot roll, crampon penetration and exact rung contact still require rendered review.

Both climbers entered and exited ice mode at about 84–88.88, 304–309.62 and 515–521 m. Both logged planted picks and grip changes. The high wall joins ladder, ledge and tools. Hand positions and these flags cannot verify visual pick alignment, the prompts, a manual release or a missed swing. The axe owner covers those cases.

- **Popcorn**. Originally Pemba slipped at 71.64 m and regained his feet five ticks later. The player fell at 147.26 m and recovered at 147.90 m after 26 ticks. Neither event repeated at the new speed. At the drop exit near 153.6 m Pemba's peak yaw change was 102° → 70° in one frame. Check this and his settling boots in the NPC work.
- **Maze**. The player fell at 247.99 m in both runs. The falling flag cleared after 17 → 35 ticks. The peak tuned turn of 56° occurred while hanging. The ladder haul involved both characters. The old falling-ladder and contact questions remain open.
- **Upper Icefall**. In the tuned run the player came off at 511.58 m, recovered at 513 m after 29 ticks and continued onto the ice. Review the lip and the turn onto the upper drop. On the last ice face Pemba was in the Resting duty after helping the player. He kept the higher recovery rate here (up to 1.54 m/s), unlike his ordinary Leading duty on the first two faces.
- **Controlled fall**. A separate regression starts at the same first-crevasse rung with the same clips and random state, triggers an upset, waits ten ticks, then climbs back with the jumar. X, Y and hanging status match on every tick through recovery. Changing the approach speed changes which accidents occur in a live crossing.
- **End states**. Neither main trace exercised death, permanent injury, evacuation, tent entry or a completed expedition. A rescued climber being carried, a manual descent on the rope, unassisted controls, alternative equipment and a physical gamepad remain outside this scene sample. Separate tests check manual pace ordering and resuming a save made without the policy. At 3 m off trail on the 22 m incline, an already slow step stayed at 0.835 m/s in clear conditions and 0.674 m/s in snowfall. At 390 m a faster step slowed. The original snow multiplier was verified at both locations under both weather conditions.

### Ladder coverage

Each count is the number of frames with the named physics ladder occupied. Every row had an entry and exit for each climber in each trace. Numbers include pauses and can end at a fall. The range gives the route coordinates of the two banks. Use the actual crossing distance for speed. A mode is the most frequent pose while on it. Check exact hand and boot alignment on both banks separately with the traversal work, particularly the big crevasse in #541.

| Ladder | Route range (m) | Mode | Player before → after | Pemba before → after |
| --- | ---: | --- | ---: | ---: |
| block | 33–36 | Upright | 91 → 189 | 63 → 160 |
| first-crevasse | 39.5–64.5 | Across | 61 → 105 | 42 → 92 |
| popcorn-crevasse | 92.5–124.625 | Across | 114 → 195 | 80 → 170 |
| popcorn-drop | 150–153.625 | Upright | 78 → 189 | 55 → 160 |
| tower | 169.875–176.25 | Upright | 193 → 391 | 134 → 331 |
| twin-crevasse | 178.5–199.25 | Across | 36 → 62 | 26 → 54 |
| wide-crevasse | 201.5–248 | Across | 128 → 190 | 97 → 209 |
| slot | 261.625–294.75 | Across | 50 → 84 | 35 → 74 |
| big-crevasse | 319.75–379.5 | Across | 171 → 285 | 119 → 249 |
| upper-wall | 412.25–421.625 | Upright | 294 → 582 | 203 → 495 |
| upper-crevasse | 424.125–495.5 | Across | 95 → 156 | 64 → 136 |
| upper-drop | 497.5–502.75 | Upright | 112 → 273 | 79 → 229 |
| high-wall | 507.875–513 | Upright | 173 → 231 | 119 → 277 |
| top-crevasse | 522.625–568.5 | Across | 102 → 168 | 70 → 145 |
| cwm-crevasse | 584.125–612.75 | Across | 86 → 140 | 59 → 122 |
| last-crevasse | 625.25–642.5 | Across | 47 → 77 | 32 → 66 |

## Camps and camera checks

A separate paired drill put the team at 0, 390, 655.5, 659.5 and 669.5 m at 10:30 in a disposable profile. At each position it held still, drove forward for seven seconds, stopped, turned the look by 162° and drove again. Forward follows the current view, so some legs went back down the route. Repositioning between samples is excluded from all through-run measurements.

| Start | Observations and limits |
| --- | --- |
| Base Camp, 0 m | After seven seconds the player reached 21.30 → 12.04 m and Pemba 23.81 → 14.95 m. The player stopped, turned and stepped back. |
| Football Field, 390 m | The player walked back toward the maze. In the tuned scene the body held at 382.56 m through the turn and walked back up. Pemba continued toward the upper wall. The continuous route had no start/stop here. |
| Last approach, 655.5 m | Pemba reached Arrived at 659.55 → 659.53 m. The player held at 657.70 → 657.60 m. This is consistent with the existing 2 m spacing check on main. The drill could turn back. It did not demonstrate uninterrupted forward entry into camp. |
| Camp 1, 659.5 and 669.5 m | Both bodies were placed at the entrance and far end in separate samples. A return toward the Cwm and a stationary turn at the end were sampled. Continuous traversal of the final camp interior, tent interactions and arrival UI are unverified. |

### Visual evidence still needed

Three attempted stock Medium 1920×1080 Mobile Vulkan runs on the cloud software renderer were killed under memory pressure before a usable pair of images was saved. The final attempt ran separately with one software rendering worker. The camera coordinates and post-pose data above are headless observations. **Every section and every ladder still needs rendered Windows review** from the normal first-person camera and an external view of Pemba. Include both ladder banks, stops, turns, rope catches and tool transitions, particularly 147–154, 248, 319.75–379.5 and 497.5–521 m. No claim is made about clipping, continuous visual smoothness or foot lock over the whole level.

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

Both scene revisions emitted the existing shutdown warnings for canvas items and objects plus a camera allocation error on exit. Through-run summaries and the motion traces were written before shutdown.

## Benchmark boundary

The normal game and the live climb-through apply the same policy. The fixed-view `--benchmark` has no running expedition and retains the original staged motion. The unmodified route check in `StuckWatch` requires a complete, timed, rendered run without skips, skip permission, a custom start, target or hour, and at time scale 1. Both headless routes reported `routeEligible=false` and `gateEligible=false`. A bounded capture is also ineligible. Neither fixed-step throughput nor a Windows export proves the #400 performance gate. A clean rendered Windows run on target hardware still needs independent resolution, Medium settings, frame pacing and dropped-frame checks. Recheck both characters' contacts and timing on the combined traversal changes before visual sign-off.

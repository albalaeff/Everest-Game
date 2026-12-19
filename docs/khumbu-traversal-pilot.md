# Khumbu: grounded traversal pilot (#540)

## Reference and scope

- [Kojima Productions, Director's Cut beginner's guide](https://www.kojimaproductions.jp/en/death-stranding-directors-cut-beginners-guide), 31 March 2022, sections on cargo and traversal: use the general principles of a carried load close to the body, weight transfer and assessing terrain. Do not reproduce its characters, art, UI, animation clips or level designs.
- [SPCC, Khumbu Icefall route construction](https://spcc.org.np/our-engagement/khumbu-icefall-route-construction): Icefall Doctors establish and maintain the route each season in a continually changing glacier.
- [UIAA, Everest](https://www.theuiaa.org/mountain-medicine/everest/), Khumbu Icefall and Camp 1 sections: tall fragmented ice, narrow passages, variable crevasses, fixed ropes and aluminium ladders, followed by the open plateau at the Western Cwm entrance. The transition from confined ice to an open landscape is a real feature of the route, not a fictional set piece.

Sources consulted 19 December 2026. Existing in-game ladder names and distances are identifiers in a compressed, representative route, not survey coordinates or fixed seasonal placements. Preserve the existing route and hazard layout; this pilot makes no new mountaineering or gameplay claims.

## First playable slice

The existing `big-crevasse` ladder is the anchor: the uneven descending ground before it, bridge, and rising ground beyond it. In `godot/level/route.json` it is 319.75–379.50 m of the simulation's route measure, or about 183.57–191.57 m on the drawn line (an approximately 8 m bridge). The figure uses the existing distance-driven footprints, IK, pack spring, ropework and ground/ladder blends. Improve its sense of a laden, deliberate stance without moving its foot or rung targets, changing actual movement speed or imposing a new camera animation. On-route player and Pemba can both show the pose; existing hooks remain responsible for rope and tool contacts. Off-route free traversal and other ladders remain as they were.

Independent source review also identified an existing bridge contact limitation: `RouteLine` samples a curved path while `RouteKit` draws a straight horizontal ladder with its rung tops above the path; `RopeGear` uses the precise rung solver only for upright ladders. This means unchanged horizontal-ladder targets are not proof that the boots actually meet the visible rung tops (about 7 cm of vertical offset is possible in the pilot). Keep this separate from posture changes and address it in the next ladder slice, with rendered inspection and intact/broken ladder handling.

This is an animation/visual pilot, not a terrain rebuild or a new balance game. Body and pack load are expressed visually, not newly simulated. No additional mesh, material, draw pass, postprocess, UI widget or asset is required. Headless results cannot establish visual quality, contact against visible surfaces, motion comfort or Windows frame rates.

## Follow-on rollout (separate reviewable slices)

1. **Traversal loop:** extend the proven posture to selected other irregular on-route ground and then to off-route tracks. Use measured slope, tread and the existing actual carry weight where available to tune pose, not physics. Review both forward and reverse, start/stop, camber and sudden teleports; capture Pemba in motion and the player's feet, compare contact with footprints and surface, and avoid additional first-person bob. Validate the existing fixed-seed path and hazards unchanged.
2. **Ladder transitions:** examine horizontal crossings first, then upright and lashed ladders, using the existing ropes and limb/IK solvers. First map horizontal planted soles onto the actual rung mesh and straight ladder basis, without changing simulation progress; stage the visual transfer from the last bank contact to a rung and off the final rung, without altering control, safety rules, waits or traverse speed. Test in both directions (including interruption, hold, fall and restart), compare the actual rig contacts frame by frame and keep rope/axe hooks authoritative.
3. **Ice corridors to vista:** inspect the existing popcorn field, maze, slot, big crevasse, upper Icefall and Western Cwm entrance against SPCC/UIAA and reference photography. Favor silhouettes of near ice towers and layered distant peaks, human-scale existing ladders and Pemba, and the natural release from narrow ice corridors into open terrain. Where necessary, adjust only non-colliding composition, existing lighting or existing asset placement separately from route edits. Do not move real-game collision, hazard or route features for a better shot, or force the player's view. Review matched views from eye level and daylight/dawn, not only scenic flyovers.
4. **Windows release gate:** for each slice record baseline and changed 1920×1080 videos/stills from the normal menu → climb, fixed seed/hour and stock Medium on target Windows hardware. Check both player and Pemba, approach/bridge/exit, no boot penetration, gait discontinuity, camera discomfort, or rope/pack clipping. Run the existing strict full-route and performance benchmark; compare median, worst, dropped frames and GPU timing against main, without changing quality or claiming success from headless/accelerated runs. Roll out only after visual review and the existing Windows performance gate.

For the controlled Windows gate, run the ordinary executable at native 1920×1080 with `Everest.exe --rendering-method mobile -- --climb-through --quality=medium --seed=1 --label=medium-pilot --out=results-pilot` (no time acceleration or skips). The existing batch runner forces Low, so it is not the stock Medium gate. Use the normal menu for interactive footage separately: the special seed flag belongs to climb-through, not a regular climb. Benchmark views may help match composition, but their fixed camera does not demonstrate the normal player's rig and eye movement.

## Cloud integration reproduction

From the repository root (Godot 4.8 .NET and .NET 10), with a new temporary user profile for each run:

```sh
godot --headless --path godot -- --climb-through --seed=1 --quality=medium --time-scale=8 --pictures=0 --to=388 --out=<temporary-directory> --windowed
```

This invokes the normal main scene, drives the normal climb controls with the existing climb-through runner, and must finish beyond the pilot without recovery skips. It does not replace a real Windows launch, a player-driven menu-to-climb run, rendered evidence or target hardware performance checks.

### Far-bank jumar handover

The jumar uses the previous pose’s belay loop to decide when the hand lets go. At 30 Hz the extra crouch made the player release early on the final rungs, then turn farther toward the rope on the bank. Only the player’s extra hip drop eases out here. The ordinary ladder crouch, weight shift, lean and rope solver remain active.

Run `dotnet test godot/tests --filter FullyQualifiedName~ThePlayersHarnessKeepsItsHeightThroughTheJumarHandover` for the 30 and 60 Hz rig regression. It compares belay-loop height against the same path without the pilot. For a separate main-scene replay, use a fresh profile and output directory per build and rate, repeating at `--fixed-fps 60`.

```sh
godot --headless --path godot --fixed-fps 30 -- --climb-through --seed=1 --quality=medium --pictures=0 --along=318 --hour=7:10 --to=388 --out=<temporary-directory> --windowed
```

In a frame trace, match simulation step and interpolation fraction within each rate. Compare right-hand grip on the last rungs near 373 m, then body turn, world ankles and eye height through 380–381 m. The runner’s finish distance alone cannot detect an early hand release.

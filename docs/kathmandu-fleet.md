# Kathmandu vehicle art and driving guide

[Player controls](../godot/KATHMANDU.md) · [Vehicle development checks](vehicles.md) · [Animation inventory](kathmandu-animation.md#vehicles) · [Open work](https://github.com/albalaeff/Everest-Game/issues/654)

## 1. Audit and target

The [traffic builder before the upgrade](https://github.com/albalaeff/Everest-Game/blob/79e86cfdd1893b456c199ae01360127a6493b7d1/godot/src/Kathmandu/Models.cs) combined eight-corner rings, sharp blocks and flat triangle normals. A car had about 3,320 triangles including its four 504-triangle wheels. The entire window band was opaque. Grilles, mirrors, handles, side steps and bright rectangles existed, but all surfaces on the body shared a roughness value. A passing vehicle showed the same glint on a tyre surround and a headlamp. Every wheel turned by the same angle from the route distance, including at the lap boundary. Traffic followed grades without visible braking pitch or cornering lean.

The expedition wagon already had separate arches, cockpit instruments, rear camera, glass, four suspension contacts and tyre forces. Keep those features. Treat GTA V as the visual reference for the vehicle a player can inspect and GTA IV as the reference for a passing car. Judge both under the same Kathmandu sky, shadow settings, exposure and road dust as nearby buildings. These are comparison targets. No commercial game geometry, textures, sounds or logos are included.

Set the following limits before cutting panels. Count wheels, visible occupants and trim at each level. Aim for 80,000–150,000 triangles on the hero, 30,000–60,000 on each traffic model and 5,000–15,000 on its distant representation. Replace it with a silhouette below 1,000 triangles at extreme range. Measure the actual exports before increasing detail.

![Blender view of the four traffic bodies](vehicles/street.jpg)

*Blender material study. The airport sign attaches in the game. Clockwise from upper left are Rank, Kite, Local and Ridge.*

## 2. Fleet

The first five rows run in Kathmandu. The other seven are original Blender assets for the [Godot inspection scene](../godot/tools/fleet/review.gd). Those have their own wheel positions, widths and overhangs. They stay out of the Windows shipping export until a street route or parked site supports them. Near counts for cars include both occupants. The taxi roof sign is a separate rank fitting.

| Vehicle | Role | Variants | Triangles near / far | Special features |
| --- | --- | --- | ---: | --- |
| Expedition 4×4 | Player, pickup to shops | Gold in play. Sand and dark pine proposed | 98,514 parked | Existing V4 cabin and luggage, new wheels, rear serial ८८४८, working dipped beams |
| Kite five-door | Compact, Alto / Maruti influence | Steel blue, silver, red, violet-grey | 44,512 / 8,620 | Short tail, high stop lamps, small spoiler |
| Rank sedan | Airport taxis and through cars, Hyundai influence | Ivory, white, pearl, stone | 43,664 / 8,496 | Sloping rear screen, boot, black serial plate, separate taxi sign at pickup |
| Ridge utility | Valley transfers, Sumo / Mahindra influence | Clay, olive, slate, sand | 43,180 / 8,696 | Upright rear side glass, roof rails, protective sills |
| Local microbus | Short-route traffic | Cream, teal, silver, grey | 44,216 / 8,940 | Painted bands, extra seat row, lattice roof carrier |
| Safa tempo | Electric feeder | Warm white, pale green, ivory | 38,652 / 7,676 | Three hubs, green stripes, rear passenger entry, no tailpipe |
| Local bus | Arterial passengers | Teal, blue, maroon | 43,502 / 6,058 | Separate boarding door, window guards and roof rack |
| Freight truck | Delivery, Tata influence | Brick, dark teal, indigo | 48,782 / 6,022 | Painted lozenges, canopy ribs, separate tailgate |
| Commuter motorcycle | Short urban trips, Bajaj / Hero influence | Red, blue, pine | 34,468 / 6,024 | Exposed cylinder, tank, forks and springs |
| Step-through scooter | Neighbourhood trips, Honda influence | Mint, cream, berry | 33,172 / 5,644 | Leg shield, floorboard and smaller wheels |
| Bicycle | Errands | Petrol blue, red, dark green | 30,832 / 5,236 | Wire basket, spoked rims and carrier |
| Cycle rickshaw | Slow old-town passenger trips | Crimson, turquoise, saffron | 38,828 / 7,560 | Separate crank, upholstered bench, scalloped canopy |

![New vehicle silhouettes in the inspection scene](vehicles/workshop.jpg)

*Blender assembly study of the seven test rigs. Smaller vehicles are enlarged for inspection. Use the imported metre dimensions when checking clearance.*

Four traffic families share five wear states. Clean paint preserves the base colour. Dust gathers at the sills. A shallow inward dent with a short score, a longer scratch or a feathered primer repair occurs on one side. Colour and wear vary without consuming a second random number. A parked taxi retains its recognisable pale body. The additional rigs have three inspection colours each. Their wear masks still need to follow the actual frame tubes, canopy or bodywork.

The [Nepal Police historical plate illustrations](https://www.nepalpolice.gov.np/media/filer_public/1e/de/1ede7f10-c82d-4e31-be60-8f3401b13c65/police-mirror-1984-2041-final.pdf#page=23) inform the black taxi and red private backgrounds. The Devanagari numerals are fictional short serials. The [Clean Energy Nepal transport sheet](https://www.cen.org.np/uploads/doc/public-transportation-in-kv-maya-factsheet-4-60b9e4406ee31.pdf#page=5) and [Kathmandu transport presentation](https://www.unescap.org/sites/default/files/4_Urban%20mobility%20in%20Kathmandu%20and%20impacts%20of%20COVID-19.pdf#page=12) inform the white electric three-wheeler. All meshes and stroke decorations were authored for Everest. The existing game supplies the hero body, cabin and controls.

## 3. Production pipeline

1. **Collect references.** Compare front, side, rear and cabin photographs of several local examples. Record proportions and materials. Draw an original grille, glass opening, lamp signature and registration. Check that the plate class and door side agree with the role. Clear the licence of every external asset before import.
2. **Fit the running gear.** In Blender use metres, apply scale, put the root on the road and align each wheel centre to its contact radius. Export with the nose along Godot −Z, up along +Y and axles along X. Check wheelbase, track, full steering sweep, roof and overhang against the intended road and collision box.
3. **Build the shell.** Shape the side sections through the arch, shoulder, cowl and roof. Keep a break at each panel edge, smooth the curved skin and bevel highlights at the expected viewing distance. Inset the liners before placing seats. Inspect the bonnet and windshield from a seated eye. Give the door, hood and tail pieces hinge origins. The current traffic meshes separate the lower panels. Glazing and pillars still need to travel with a complete door before opening or detaching it.
4. **Finish interior and trim.** Seat a right-hand driver behind the steering wheel. Check roof clearance, headrest height, mirrors, wipers, interior mirror and hanging trim. Keep parked vehicles empty except where the active taxi needs a driver. Check the glass from both sides. Use a real seated and animated rider before releasing the two-wheelers onto a route.
5. **UV and bake.** The current finish uses vertex swatches with procedural surface response. For the next hero texture pass cut islands along actual seams and hidden edges. Preserve text orientation and keep asymmetric wear unique. Pack exterior and cabin into separate 2,048² atlases with 12–16 px gutters at that size. Reserve 4,096² for a clearly visible close-up improvement. Bake tangent-space +Y normals, AO, roughness and metallic from the bevelled source. Keep base colour in sRGB, normal and packed AO/roughness/metallic in linear data. Dilate each island and inspect the mip chain.
6. **Build distance levels.** Collapse interiors, handles and small lenses first. Keep the wheel centres and the fender silhouette. Combine glass into an opaque reflecting window band. Bake wheels into the last proxy only. Export the selected meshes as glTF binary with linear vertex colours, identity bases and explicit pivot translations. Preserve the hand-built distance meshes on import.
7. **Assemble in Godot.** Import each GLB as a PackedScene. [CityFleet](../godot/src/Kathmandu/CityFleet.cs) reads its meshes once, shares them across cars and keeps four direct hub children for the rank controller. Keep the physics body and suspension outside the leaning shell. Check the [fleet budgets](../godot/tools/check_fleet.gd) before reviewing the city.

## 4. Godot 4.8 surfaces and lights

- [Body shader](../godot/shaders/vehicle_body.gdshader) uses linear glTF colours or converts the expedition mesh's sRGB values once. The gold swatch selects paint. Dry starting values are roughness 0.32, metallic 0.23, clearcoat 0.68 and coat roughness 0.17. Silver trim uses metallic 0.91 and roughness 0.19. Rubber and moulded plastic stay near roughness 0.68. Subtle flake and slope noise fade before they shimmer. For oxidised steel, start at metallic 0.05 and roughness 0.84 inside an exposed-metal mask.
- [Glass shader](../godot/shaders/vehicle_glass.gdshader) uses a separate transparent surface without shadow casting. Tint deepens at grazing angles. The rain uniform drives droplets and trails and reduces body roughness. The inspection scene exercises the control directly. Live rain needs the same weather source as the city. Accumulate road mud only on wet, dirty contact and clear it slowly. Avoid stationary screen-space dirt.
- [FleetFinish](../godot/src/Kathmandu/FleetFinish.cs) shares the material while instance parameters carry the rest pivot, damage side, wear, stop light and turn signal. On a replacement door set part_origin to the rest translation. A changed paint colour cannot switch on a brake light.
- The [Mobile renderer](https://docs.godotengine.org/en/stable/tutorials/3d/environment_and_post_processing.html) uses the environment for specular response. For nearby signage, add one baked or update-once reflection probe per measured street cell. Exclude moving cars, restrict its box to the street and compare cost and transitions before enabling it. Screen-space reflections require Forward+.
- **L** toggles the expedition beams while driving. Two warm 19° spots point 3.5° down and 2° out with a 24 m range. Their energy ramps to 3.8 over about 0.14 s. They switch off on exit. Through traffic uses emissive brake and turn lenses. No per-car real lights are allocated for distant traffic.

## 5. Rigging, grip and motion

| Setting | Implemented value | Check |
| --- | --- | --- |
| Driver chassis | 1,830 kg, rest centre 0.67 m, wheelbase 2.78 m, track 1.814 m | Leave steering forces and camera mounts fixed when editing art |
| Suspension | Four 0.88 m rays, 0.79 m spring reference, 37,400 N/m and 4,520 N·s/m, 18 kN cap per corner | Brake on the bridge approach, settle, release and recover |
| Tyres | 0.38 m rolling radius, road grip 0.94, off-road 0.57 | Keep braking and lateral demand on one grip circle |
| Traffic | Track 1.80 m, front steering limit 0.56 rad, rate 2.5 rad/s | Hold wheel angle on stops, integrate each hub's signed travel projected onto its rolling axis |
| Visual suspension | Pitch ±0.0096 rad, roll ±0.012 rad, response 9/s | Keep the wheels grounded as the shell leans |
| Local sound | Four pooled mono voices inside 42 m, 22,050 Hz | Lower microbus pitch. A hard stop crossing 3.2 m/s replaces its motor with a 0.4 s brake tail |

[ExpeditionCar](../godot/src/Kathmandu/ExpeditionCar.cs) applies forces at the contact patches. [TrafficMotion](../godot/src/Kathmandu/TrafficMotion.cs) samples the terrain under each visible hub. [TrafficRide](../godot/src/Core/Kathmandu/TrafficRide.cs) handles the visual response. Steering beyond 0.12 rad starts an indicator with a 0.72 s period. It cancels below 0.06 rad. The tightest path bends can still scrub. Keep route changes separate from wheel animation.

For subsequent grip trials start with 0.76 on wet asphalt and 0.68 on loose dust. These are proposed tuning points. Compare matched straight stops, a fixed-radius turn and combined braking at 6, 14 and 22 m/s before changing the current dry calibration. Keep dry ordinary driving stable. Use measured tyre spin and contact before enabling grit or spray. Allow exhaust only at a combustion tailpipe.

For passing, stay left and reserve a projected corridor for the full body and mirrors, including the rear sweep. A held gap must remain open through the merge. Yield to pedestrians and the active airport taxi. Avoid repeated horns during a single queue. A bus must clear the inside kerb and the outer tail before entering service. A three-wheeler needs its own three-point support. A motorcycle needs balance, rider hand and foot contacts, banking, countersteer and a stopped foot plant.

**Impact work** remains separate from the pre-existing wear on traffic. Gate a new contact on real separation, exclude kerbs and recovery, map the hit into panel-local space, then select a reversible dent, cracked pane or loosened bumper. Allow engine smoke only for credible sustained damage. Check an empty test fixture before applying any response in the populated city.

## 6. Acceptance checklist

Run from the repository root on a hosted machine with the supported editor after import and build.

```sh
godot --headless --path godot --script res://tools/check_fleet.gd
godot --headless --path godot --script res://tools/fleet/review.gd
dotnet test godot/tests
XDG_DATA_HOME="$(mktemp -d)" godot --headless --path godot --script res://tools/check-kathmandu-grade.gd -- --quality=medium
```

- [ ] At noon, inspect the parked rank at 0.5 m, 2 m and 8 m. Compare against plaster, stone and road tones. Reject floating glass, mirrored serials, tyre intersections, visible holes and flickering decals.
- [ ] At night, toggle L, switch cockpit and chase view, brake, reverse, park and exit. Check the lane edge and ground footprint, lens bloom, glare, indicator side and light shutdown.
- [ ] Compare the dry and wet sedan. Check droplets and window reflections in motion. Repeat on a rainy live street when the weather controller is connected. Wet grip requires a separate stopping-distance test.
- [ ] Drive both grades and inspect the most acute turns at normal speed and frame by frame. Check for roll that snaps back, rotation discontinuities, apparent sliding, penetration and floating. Confirm the rank taxi can dwell and leave.
- [ ] Pass through both LOD thresholds in both directions. The high-detail rig transitions at 43 m outward and 37 m inward. The distant version changes to a 452–460 triangle three-dimensional proxy at 122 m outward and 110 m inward. Through cars hide at 205 m. Inspect wheel phase and roofline continuity.
- [ ] Check 120 live ticks with at least 50 moving cars. Record the visible count, tread error and road gap. The separate 56-car rendering test uses a high-detail parked grid at 1280×720. Record adapter, draw calls, median and p95. Repeat on a real mid-range GPU at the same resolution and preset, with at least 1,800 measured frames per condition. A 60 Hz target permits 16.67 ms per frame. Software rendering validates imagery only.
- [ ] Compare draw calls and material memory before enabling MultiMesh for distant repeated meshes. Keep groups confined to small street cells for culling and preserve turn and stop states. Shared resources alone do not measure instancing efficiency.

### Observed in the first game change

[Hosted Godot test of 290b963](https://github.com/albalaeff/Everest-Game/actions/runs/51050401410) counted 98,514 visible triangles on the parked player vehicle. The live grade walk found 120 traffic vehicles, at least 118 moving each sampled tick, with up to 25 in display range. Across 11,460 rolling samples the maximum wheel arc error was 0.016 mm rounded up and the maximum road contact error was 0.034 mm rounded up. Both drives passed the headlight, boarding, braking and exit checks. The measured stopping distances were 5.64 m from 9.36 m/s downhill and 4.70 m from 8.84 m/s uphill. Entry speeds differed, so these are two separate regression observations.

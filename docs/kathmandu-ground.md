# Kathmandu | Ground and road review

This pass keeps every street endpoint, plot centre, shop and traffic circuit. It changes what supports the player, how that material looks and sounds, and how the wheels meet it. The game is a compressed interpretation of Kathmandu. Heights below are metres above the DEM datum unless explicitly labelled as game metres.

## 1. Research log

### Maps and height evidence

* [Google Maps satellite](https://www.google.com/maps/@27.705,85.323,13z/data=!3m1!1e3), [terrain](https://www.google.com/maps/@27.7128015,85.264217,13z/data=!5m1!1e4), [western 3D view](https://www.google.com/maps/@27.6072729,85.264217,15306a,35y,37.43t/data=!3m1!1e3) and [eastern 3D view](https://www.google.com/maps/@27.6007463,85.3617456,15345a,35y,37.43t/data=!3m1!1e3). The broad built floor contrasts with a forested, dissected northwestern rim. The urban river bends west south of the centre. The runway is a conspicuously long open strip east of dense development. The oblique views are terrain references. They do not establish curb or facade heights.
* Street View samples at [Siphal](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.7119327,85.341067) show a narrow rising lane, retaining wall, ramped entrance and circular cover. [Dhalko / Chhetrapati](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.7128015,85.305416) shows a pale brick court with changes in level and a rectangular opening. [Near Bijulibazar](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.6921599,85.3309504&heading=160&pitch=-25) shows dark edge fines, separate shop steps and a narrow ramp over the risers. Links resolve to nearest available panoramas. Street-level observations are samples, not exhaustive coverage of every neighbourhood.
* [OpenTopography Copernicus GLO-30](https://portal.opentopography.org/datasetMetadata?otCollectionID=OT.032021.4326.1), one arc second, EGM2008. The cached 1,296 × 1,152 raster spans 85.15–85.51 E and 27.55–27.87 N, no voids. All 41,472 heights in [kathmandu.bin](../godot/terrain/kathmandu.bin) matched rounding row and column 3 then every sixth cell. Keep the [data credit and redistribution notice](../godot/KATHMANDU.md). This is a surface model. Roofs and tree crowns can raise readings.
* [Nepal Geological Society drainage study](https://ngs.org.np/morphometric-analysis-of-the-kathmandu-valley/) identifies the tributaries and the way flow converges. [Thapathali–Teku heritage study](https://www.mdpi.com/2571-9408/2/3/135) explains the importance of the confluence and stone platforms. Retain access and keep simulated rubbish and road damage off sacred platforms.
* [OpenStreetMap contributors, ODbL](https://www.openstreetmap.org/copyright). Waterway checks include [Bagmati](https://www.openstreetmap.org/way/751466757), [Bishnumati](https://www.openstreetmap.org/way/756183475) and [Dhobi Khola / Rudramati](https://www.openstreetmap.org/way/5407597). The [KVDA drainage reference](https://kvda.gov.np/uploads/form/RFP%20document.pdf#page=57) helps match names. Street examples below come from small boxes around the reference points, normally ±0.0009°, enlarged to ±0.0022° when needed. A tag is evidence for one segment only.
* OSM summit anchors and COP30 centre cells give [Shivapuri](https://www.openstreetmap.org/node/2662582253) 2,727 m, [Jamacho / Nagarjun](https://www.openstreetmap.org/node/5554703308) 2,090 m, [Chandragiri](https://www.openstreetmap.org/node/6333301847) 2,552 m, [Champa Devi](https://www.openstreetmap.org/node/5554697988) 2,246 m and [Phulchoki](https://www.openstreetmap.org/node/3490869705) 2,757 m. Keep Champadevi as the smaller distinct spur southeast of Chandragiri. These are raster samples, not official summit elevations.

### Photo observations

| Reference | What guided the artwork |
|---|---|
| [A small Kathmandu street](https://commons.wikimedia.org/wiki/File:Small_street_in_Kathmandu-2.jpg) | Tan and grey slab infill, circular covers, narrow wet channels, green staining at wall bases. |
| [Durbar at night](https://commons.wikimedia.org/wiki/File:Traffic_in_Kathmandu_Durbar_Square.jpg) and [Bhaktapur lane](https://commons.wikimedia.org/wiki/File:The_beautiful_streets_of_Bhaktapur,_Nepal.jpg) | Joints interrupt reflections across rectangular paving. The lane has small red-brown courses and raised stone edges. |
| [Thamel](https://commons.wikimedia.org/wiki/File:Thamel_Kathmandu.jpg) and [Asan](https://commons.wikimedia.org/wiki/File:Asan_Tole_kathmandu.JPG) | Local crossing scars, short ramps, faint dashes and dusty shared margins with scattered scraps. Keep long clear areas. |
| [Koteshwor toward the airport](https://commons.wikimedia.org/wiki/File:Koteshwar_%28towards_airport%29.jpg) and [Baneshwor](https://commons.wikimedia.org/wiki/File:Road_01.jpg) | Broad asphalt has readable dashes and a light median edge. Dust collects beside worn curb faces. |
| [Dhobi Khola](https://commons.wikimedia.org/wiki/File:Dhobi_Khola_River_Kathmandu.jpg), [Bishnumati](https://commons.wikimedia.org/wiki/File:Bisnumati_River_in_Kathmandu.jpg) and [Bagmati](https://commons.wikimedia.org/wiki/File:Banks_of_the_Bagmati_River,_Kathmandu_Nepal.JPG) | Narrow hard banks, an asymmetric gravel shelf with vegetation and stepped masonry at the water respectively. These profiles differ by reach. |
| Kathmandu Post [Chabahil works](https://kathmandupost.com/visual-stories/2017/04/03/chabahil-locals-protest-slowpaced-dusty-roadworks), [monsoon mud](https://kathmandupost.com/visual-stories/2017/07/13/travelers-woeful-plight-on-muddy-roads-photo-feature) and [pedestrian routes](https://kathmandupost.com/visual-stories/2019/08/12/no-city-for-pedestrians) | Dated reports document utility cuts, constricted shoulders, mud and standing water beside drains. They establish possible wear mechanisms. Present-day damage at those points is unknown. |

### Additional street checks during the combined review

These [Google Maps Street View](https://www.google.com/maps) samples include contributed panoramas. The listed dates describe the images. Current conditions can differ.

| Reference | What guided the artwork |
|---|---|
| [Patan Darbar Square, May 2017](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.6734,85.325&pitch=-25) | Warm herringbone, straight courses and local changes in paving direction beside the plinth. |
| [Boudha, December 2022](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.7215,85.362&pitch=-25) | Paler herringbone with flush straight borders. Keep an uninterrupted walking circuit. |
| [Bhaktapur, June 2015](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.6721,85.4282&pitch=-25) | Pale diagonal fields separated by transverse rows. Reference for the shared brick pattern. |
| [Swayambhu, August 2016](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.7149,85.2904&pitch=-25) | Buff and grey rectangular stone paving, worn platform edges and small level changes. |
| [Thamel Marg, May 2024](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.7158,85.31155&pitch=-25) | Some narrow tar lanes retain yellow edges. The adjacent gutter and raised shop steps occupy little width. |
| [Pashupati, October 2015](https://www.google.com/maps/@?api=1&map_action=pano&viewpoint=27.7105,85.3489&pitch=-25) | Brick on the upper walk, stone parapet and an apparent drop to the stepped bank. |

**Assumptions.** All dimensions below, locations of individual defects, repairs, steps and stains, surface assignments on fictional connecting lanes, friction coefficients, particle densities, cloud response and water depths are authored. No map tiles, Google imagery, photo pixels or third-party game assets are shipped. No religious activity or ritual path is inferred from damage photographs.

## 2. Ground audit

The baseline on main at ea3b9f7 already had sampled hills, a weather-dependent Himalayan skyline, 8 m urban terrain cells, an inset central Bagmati, ramps and sloping roads. At street height, the wide Gaushala approach and the narrow Asan–Durbar route used the same continuous asphalt and yellow edge. Repeated, perfectly level paving, a uniform 60 mm curb and a shared dry grip for an entire vehicle reinforced the impression of flatness. The old three-branch outer water model did not distinguish both northern tributaries or the southern confluences. The western shoulder conflated two peaks.

Keep the urban height controls, foundations, horizon and camera clearances. Introduce wear in road coordinates and cut relief into the same triangles used for contact. A separate ground material avoids changing facade lettering, masonry and the architecture draw batches.

## 3. District table

The numbers are neighbourhood proxies from the original COP30 raster at [urban control points](../godot/src/Kathmandu/CityRelief.cs), independent of game compression. Take the 25th percentile Q of a 7 × 7 cell window to reduce roof and tree bias. Move the window five pixels each way in X and Y. Grade in percent is 100 × hypot((Qeast − Qwest) / 274, (Qnorth − Qsouth) / 307). These are several-block surface gradients. Individual streets and stairs need field measurement. “About 1,400 m” describes the broad setting. Forcing the floor to that height would discard real local differences.

Links identify example OSM segments. The two right columns give art direction and assumptions, including the treatment of compressed districts. They do not identify damage to a particular property.

| District | Elevation and slope | Surface types | Typical defects | Special features |
|---|---|---|---|---|
| Tribhuvan / gate | 1,329 m · 5.8% / 1,308 m · 4.5% | [Tar](https://www.openstreetmap.org/way/27033227), [concrete](https://www.openstreetmap.org/way/1037350571), [pavers](https://www.openstreetmap.org/way/1030048367), [gate](https://www.openstreetmap.org/way/172656243) | Worn wheel lines | Keep the terminal apron level and the canopy dry |
| Bridge / Bagmati | 1,300 m · 3.9% / 1,304 m · 5.8% | [Paved](https://www.openstreetmap.org/way/190532597), [dirt](https://www.openstreetmap.org/way/112664371) | Edge deposits | Unbroken crossing, distinct water level |
| Gaushala | 1,320 m · 4.3% | [Asphalt](https://www.openstreetmap.org/way/170533892) | Repair lips, broken paint | Main road test lane |
| Chabahil | 1,332 m · 3.4% | [Asphalt](https://www.openstreetmap.org/way/4840318), [concrete](https://www.openstreetmap.org/way/172659809) | Cut and fill, dust | Keep long smooth segments |
| Boudha | 1,331 m · 4.6% | [Pavers](https://www.openstreetmap.org/way/4847306), [tar](https://www.openstreetmap.org/way/31537362) | Polished joints | Clear stupa circuit |
| Maitidevi | 1,298 m · 0.6% | [Tar](https://www.openstreetmap.org/way/111965846) | Local rain pools | Shallow valley floor |
| Dillibazar | 1,306 m · 0.8% | [Tar](https://www.openstreetmap.org/way/135737864), [unsealed](https://www.openstreetmap.org/way/200904716) | Gravel on margins | Narrow links |
| Ratna Park | 1,296 m · 0.5% | [Pavers](https://www.openstreetmap.org/way/169116990), [ground](https://www.openstreetmap.org/way/181387699), [tar](https://www.openstreetmap.org/way/693606876) | Scuffs by stops | Preserve bus circuit |
| Kanti Path | 1,303 m · 0.6% | [Tar](https://www.openstreetmap.org/way/4840283) | Faded dashes | Broad clear carriageway |
| Thamel | 1,313 m · 1.2% | [Tar](https://www.openstreetmap.org/way/168948326), [loose](https://www.openstreetmap.org/way/334589183), [pavers](https://www.openstreetmap.org/way/1101426943) | Wet edges, patchwork | Separate shop thresholds |
| Asan | 1,311 m · 0.2% | [Tar](https://www.openstreetmap.org/way/4840409), [cobbles](https://www.openstreetmap.org/way/184133754) | Small stone offsets | Recessed brick court behind market |
| Kathmandu Durbar | 1,301 m · 1.2% | [Setts](https://www.openstreetmap.org/relation/21498033), [brick](https://www.openstreetmap.org/way/673547850), [cobbles](https://www.openstreetmap.org/way/169188258), [stone](https://www.openstreetmap.org/way/24684286) | Worn joints | [Unmarked 4 m lane](https://www.openstreetmap.org/way/120353053), protected square |
| New Road | 1,299 m · 5.2% | [Tar](https://www.openstreetmap.org/way/4840388), [cobbles](https://www.openstreetmap.org/way/24683736) | Patch edges | [Steps](https://www.openstreetmap.org/way/1174960073) |
| Baneshwor | 1,306 m · 2.1% | [Tar](https://www.openstreetmap.org/way/182984266) | Edge dust | Wide arterial |
| Koteshwor | 1,309 m · 1.0% | [Tar](https://www.openstreetmap.org/way/193289326) | Partial line loss | Preserve readable long dashes |
| Maitighar | 1,285 m · 1.6% | [Tar](https://www.openstreetmap.org/way/28559206) | Tyre scuffing | Low apron |
| Naxal / Baluwatar | 1,307 m · 0.9% / 1,311 m · 2.6% | [Naxal tar](https://www.openstreetmap.org/way/987350477), assumed concrete side lane | Joint staining | Slab test lane |
| Bishnumati | 1,289 m · 2.6% | [Tar](https://www.openstreetmap.org/way/81146145), [concrete](https://www.openstreetmap.org/way/547406444) | Gravel and silt shelves | Stepped outer bank |
| Dhobi Khola | 1,294 m · 1.9% | [Tar](https://www.openstreetmap.org/way/112783313), [cobbles](https://www.openstreetmap.org/way/421266094), [sand](https://www.openstreetmap.org/way/421266444) | Waterline deposits | Narrow tributary |
| Pashupati | 1,310 m · 8.6% | [Stone stairs](https://www.openstreetmap.org/way/32911668), [ground](https://www.openstreetmap.org/way/58473110) | Worn nosings | Keep the ghats clear |
| Patan | 1,315 m · 1.0% | [Pavers](https://www.openstreetmap.org/way/44386103), [brick](https://www.openstreetmap.org/way/285872412), [concrete](https://www.openstreetmap.org/way/751465471) | Staggered joints | [Stairs](https://www.openstreetmap.org/way/328576156), forecourt and distant terrace |
| Bhaktapur | 1,338 m · 2.1% | [Pavers](https://www.openstreetmap.org/way/85465819), photographed brick | Sunken joints | Distant plateau only |
| Swayambhu | 1,379 m · 8.6%, crown cell 1,406 m | [Stone steps](https://www.openstreetmap.org/way/24684297) and [second flight](https://www.openstreetmap.org/way/24707651) | Polished treads | Steep east ascent on a compact hill |

The last three reference points are (27.6734, 85.3250), (27.6721, 85.4282) and (27.7149, 85.2904). The named areas are environment zones, not administrative boundaries.

## 4. Surface materials

Reuse the project's credited CC0 maps. [Asphalt 03](https://polyhaven.com/a/asphalt_03) supplies aggregate and tar, [Red Brick](https://polyhaven.com/a/red_brick) adds fired-clay variation, [Rock 035](https://ambientcg.com/view?id=Rock035) mottles stone, [Rocks Ground 09](https://polyhaven.com/a/rocks_ground_09) supplies chips and their normals, and [Dark Rock 02](https://polyhaven.com/a/dark_rock_02) supplies cliff detail. See [city credits](../godot/KATHMANDU.md) and [terrain credits](../godot/textures/CREDITS.md). All patterns, wetness and wear placement are authored.

| Surface | Layers and texture scale in metres | Starting roughness | Dry → saturated grip |
|---|---|---|---|
| Asphalt | Two tar projections at 3.7 and 6.7, aggregate, dusty fringe, dark wheel lines, faded white and yellow paint, tar seams and patches | 0.74, +0.15 loose, −0.11 worn | 0.94 → 0.76 |
| Setts | 0.46 × 0.29 nominal course, stagger and vary width, darken sunken faces, green joints | 0.66 | 0.86 → 0.54 |
| Brick | 0.236 × 0.118, staggered bond, clay mottling, 4 mm base joint | 0.81 | 0.82 → 0.57 |
| Earth / mud | Ochre fines, compacted ruts, damp darkening below exposed chips | 0.93 − 0.19 × rain | 0.57 → 0.37 |
| Gravel | Same fines with higher exposed aggregate, stronger normal detail at edges | 0.93 − 0.19 × rain | 0.64 → 0.52 |
| Concrete and curb | 0.94 × 1.27 slabs, 0.34 × 0.88 edge blocks, chipped joints and recessed drains on selected links | 0.81 | 0.90 → 0.70 |
| Patan and Boudha | Patan 0.345 × 0.1725 clay and 0.68 × 0.46 stone, Boudha 0.23 × 0.0575 clay on edge, 4.4 m of grey flags along the wheel wall. Herringbone fields with straight border courses | 0.83 clay, 0.70 stone | Match brick or stone |
| Exposed soil and riverbank | Gravel, silt, slope rock, paddies and grass, darker wet line on outer banks | City soil 0.94 | City soil 0.57 → 0.37 |
| Ironwork | Circular stamped cover with rings and diagonal grooves, intermittent drain bars | Cover 0.55, metallic 0.64 | Underlying lane |

[Street shader](../godot/shaders/street_ground.gdshader) uses metres across and along the strip in UV, half-width and length in UV2. The generated vertex paint stores material index / 8, hollow depth × 18, detail weight and seed / 255 in RGBA. Displace actual cuts before constructing collision. Recess paving joints optically with 9 mm view-dependent parallax and up to 9 mm additional apparent settlement. Fine chips and seams are visual. The aggregate blend uses the normal map's green channel as a relief proxy plus grain, wheel paths and the measured mesh depression. It is an approximation to a scanned height blend.

The wet film lowers roughness by up to 0.43 and darkens the base. Puddle weight rises between 0.48 and 0.97 rain with extra weight in hollows, flattening the normal and taking roughness to 0.085 for environment reflections. There is no fluid solver, retained flood volume or planar mirror. Dust scale starts at 0.84 and fades in rain. Multi-scale noise modulates every urban finish.

## 5. Production pipeline

1. **Verify the height source.** Keep the north-up COP30 extent, datum and units. Reproduce the 216 × 192 signed metre grid with every sixth pixel starting at (3,3). Preserve the neighbourhood controls independently of this coarser rim raster. See [valley terrain](../godot/src/Kathmandu/ValleyTerrain.cs).
2. **Fit to the existing plan.** Use east-positive X and north-negative Z. Keep the 8 m city grid, 1,329 m airport datum and 0.23 vertical transfer. Ease into the compressed outer relief at 0.335 with local shoulders. Use the Patan and Bhaktapur references to shape benches at 0.28 × height over an assumed 1,285 m base. The outer Patan bench and the small walkable Patan precinct represent different map scales.
3. **Cut drainage.** Use [downstream control lines](../godot/src/Kathmandu/ValleyTerrain.Rivers.cs), narrowing Dhobi Khola and broadening the Bishnumati shelf. Match the southern confluences at (117,908) and (−614,949). The central Bagmati crossing stays open. Intervening urban stretches of the tributaries remain covered to preserve blocks. Their full real courses would require new bridges, a parcel survey and a separate street-layout decision.
4. **Reshape shared ground.** Split along walk edges, tracks, drain lips, repair stations and the existing angled courtyard. Share cut points along tile edges. Emit the same triangles for meshes, height queries and layer 2 collision. Keep the court perimeter and approach on the original datum. Retain the building team's high-side plinths, stairs and foundations. The former render-only Boudha covering is replaced in place by the same 69 × 68 m area of ground material, removing its 4 mm offset. No street, traffic, shop, plot or landmark is relocated by this patch.
5. **Paint and dress.** Assign the six lane families in [RoadSurface](../godot/src/Kathmandu/RoadSurface.cs), keeping wide roads sealed. Make repair masks and paint flush in the shader. Seed spills, oil and braking marks in road coordinates. Scatter small rubble, paper and leaves near edges, a few petals near Asan and occasional droppings only on eligible dirt links. Separate random streams keep building and traffic generation stable. Reserve the sacred areas and terminal.
6. **Bound work.** City ground batches cover up to 24 × 24 cells. Terrain index LODs preserve tile boundaries, rice bunds and shorelines, with 0.64 and 2.8 m midpoint tolerances. Physics retains full resolution. Two 256² RGB splat clipmaps cover 32 and 128 m, refreshed on 8 and 32 m camera steps. Budget 384 KiB per pair of CPU or GPU maps before allocator overhead. Fine wear fades over 18–45 m. Stamps use no individual decal nodes. Base maps use resident mipmaps. Streaming applies to the wear layers, with tiled LOD for geometry. Reuse the street instancing and culling system for debris.

## 6. Engine setup and tuning

* Run the existing Godot .NET Kathmandu scene. Follow [vehicle integration](vehicles.md) for the actual four-wheel ray suspension. Each tyre samples its own material and rain at the contact point. Let gravity, spring load and the resolved normal generate pitch, roll, climbing loss and reaction to repairs. Avoid a second artificial shake.
* Start with 36 mm crown, 9 mm rut and 6 mm ripple on sealed streets. Loose links use 57, 27 and 19 mm respectively. Model hollows up to 32 or 41 mm deep, 14 mm proud covers and 12 mm asphalt repairs. Fade the relief into junctions. The 60 ± 6 mm curb tapers into ramps and the 300 mm gutter is up to 22 mm deep on brick, dirt and concrete. Grate bars and cracks are shader detail.
* In the Asan court, two bevelled 64 mm descents meet a 1.35 m entrance ramp. The outer rim stays fixed. The Patan approach is continuous from (−55,412) toward (−33,370). At Swayambhu preserve the companion architecture's crown and east flight. Keep temple platform edges clean.
* Use the existing clear-season Himalayan skyline and F7 monsoon change. The sky's haze and visibility follow weather. There is no calendar-based season simulation.
* Near pedestrians shorten their pace on slippery surfaces. Shoe contacts use three synthesized variations per surface with separate wet hits. Cap positional voices at six, nearby NPC sound at 10 m, tyre effects at 22 m and shared dust / splash sprites at 128. Rain and actual depression gate spray. Shelter tests keep the airport apron contacts dry. These sounds need listening tests against field recordings.

## 7. Test checklist

The [ground review](../.github/workflows/kathmandu-ground.yml) injects a temporary camera only in the hosted checkout. Download the `kathmandu-ground` artifact for the exact revision under review. The [pre-change capture](https://github.com/albalaeff/Everest-Game/actions/runs/51080532133) produced the comparison images. Its separate file validator failed because of a missing directory variable, fixed in the next run. [First material pass](https://github.com/albalaeff/Everest-Game/actions/runs/51081582403), [valley and court pass](https://github.com/albalaeff/Everest-Game/actions/runs/51082464630) and [detail pass](https://github.com/albalaeff/Everest-Game/actions/runs/51084367539) are intermediate visual records. A successful image job alone does not establish collision acceptance.

| Review | How to evaluate | Acceptance |
|---|---|---|
| Aerial | Compare basin, terrace, confluence and Dhobi frames | Separate shoulders, asymmetrical shelves, connected water, no visible cracks |
| Street | Compare descent, court, Patan, Boudha, brick, slab, patch and cover | Original street alignment, intact steps and thresholds, no duplicated floors |
| Weather | Compare identical avenue, stone, dirt and pothole views dry and in monsoon | Dust declines, soft ground darkens, depressions glint, no blanket mirror |
| Support | Run [grade probe](../godot/tools/check-kathmandu-grade.gd) in the real scene | Every street within 2 mm of physical support, sampled travel grade below 12.1%, court drop 119–137 mm, protected Thamel foundation |
| Travel | Walk, cross the bank, enter shops, board, drive both ways and park | Check wheel contact, grade response, stopping distance, drift, clearance, NPC routines and return to walking |
| Wet dirt | Drive the front wheel through a known hollow in rain | Nearest pass ≤370 mm, measured suspension excursion 12–160 mm and active spray |
| Architecture | Recheck circulation, foundations, the east ascent, both stupa circuits and the Patan forecourt on the combined tree | No blockage, scattered debris or second walking plane |
| Motion and audio | Inspect consecutive walking and driving frames alongside real-time physics logs. Listen in a sound-enabled playthrough | No sustained slide, visible intersection, popping or repeated identical impacts |
| Performance | Compare same camera and settings in samples.txt, then profile continuous traversal on target hardware | Record draw calls and primitives separately from frame time. Check clipping, texture shifts, frame-time percentiles and memory after warm-up |

Hosted Windows D3D12 software captures at 960 × 540 and fixed simulation steps are reproducible visual checks. They cannot establish hardware frame rate, subjective handling or audio quality. The game retains its existing procedural art direction and compressed geography. Photorealistic parity, survey-accurate individual alleys, full inner tributaries and field-recorded sound remain outside this verified pass.

### Measured on the terrain branch

The [3c439c8 gameplay run](https://github.com/albalaeff/Everest-Game/actions/runs/51086431815) completed 4,783 physical ticks in 79.56 s, with zero grade failures. The previous worst mismatch of 31.7 mm near the Thamel pagoda fell below the 2 mm limit after protecting the pad. These figures describe this simulation, without the companion architecture changes.

| Check | Result |
|---|---|
| 60,895 street samples | −10.75 to +0.49 game metres, 8.92% maximum sampled grade, 1.22 mm worst support error |
| 113 sampled repairs | 66 depressions and 46 covers met the physical thresholds. One sample did not meet either threshold |
| Walk / bank | 8.04 m walked, 0.194 m gained. Maximum foot gap 3.99 mm walking and 4.29 mm crossing the bank |
| Dry uphill / downhill | 8.85 / 9.37 m/s after approximately 9.1 m under power |
| Same descent, same 9.366 m/s entry | 5.64 m dry stop and 6.14 m in monsoon |
| Dirt crossing | Right front wheel came within 37 mm of target, 41 mm stroke, 128 active particles in shared pool |
| Traffic / parked | 120 vehicles, at least 118 moving. All 24 inspected tyre contacts across nine parked vehicles were within 0.01 mm |

Consult the latest PR checks for the combined revision and the subsequent rain-height check. The player and traffic physics tests exercise the Godot checkout. External simulator baselines are independent of these results.

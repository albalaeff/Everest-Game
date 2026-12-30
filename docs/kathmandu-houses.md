# Kathmandu's houses

Every building of the city outside Asan, the palace squares and the landmarks is made by one kit in [godot/src/Kathmandu/Houses](../godot/src/Kathmandu/Houses): about 8,000 houses, on the main roads, in the lanes behind them and out to the edge of the map. This page says what they were drawn from, how they are put together, and how to look at them. The [architecture field book](kathmandu-architecture.md) has the older survey, and [Asan Tole](kathmandu-asan.md) the market, which is the measure for the rest and has houses of its own.

## What they are built from

Looked at on 23 December 2026: Google Maps' street panoramas and visitors' photographs at street level, its satellite view from above. They were only looked at. No picture, map tile or trace of either is in the game, and no house is a copy of a real one. The field book's [map table](kathmandu-architecture.md#maps) links most of these places.

| Place | Seen from the street | What the game took from it |
| --- | --- | --- |
| Thamel | Floors that step out one over the other, balconies, roller shutters in green and stripes under deep boards, a black plinth step, caged compressors, poles wrapped in cable. Five-storey red brick with plants. Hotels with a sloping skirt of tiles | `Jetty` and `Step`, the `Brickwork` front, `Skirt`, `Roller`, the wires |
| New Road | Blue glass beside old stained plaster with deep square windows. Pink concrete of the 1970s with a sunshade ledge at every floor, fins and compressors. A white Rana front with one long cornice and tall paired casements | `Curtain`, `Ledge` and `Arcade` fronts |
| Maitidevi and the lane by Ganga Galli | Four and five storeys in mauve, pink, grey and brick, one room of each floor pushed out over the street. White windows under a thin brown ledge. Lanes 2.5 m wide between garden walls with spikes and creepers | `HalfBay`, `Chajja`, the colours of `Residential`, `Compound` |
| Baneshwor | Two storeys of red brick with grey bands over open shops, white four-storey rows with a tiled lip over the shops, brick and glass offices | the mix of `Baneshwor`, `Belt`, `Curtain` |
| Dillibazar, Chabahil, Lazimpat, Kalikasthan, Koteshwor | A round glazed corner between brick wings, ribbon windows, sheet roofs on the top floor, a row of one-storey shops with taller brick behind, columns between shopfronts | `Round`, `Canopy`, `ShopRow`, terraces |
| Baluwatar | Pink and cream walls, steel gates, ivy and spikes, white gabled villas with arched windows, hipped roofs, lawns | `Villa`, `Compound`, `SteelGate`, `Hip` |
| Chittadhar Marg | A pink lime-washed house with tall timber casements, struts under the eaves, bundles of cable and coils of spare wire on the poles | `Shutters`, `Strut`, `Coil` |
| Boudha | A closed ring of three to five storeys with cafés and shops below. Red and orange brick, painted plaster, dark timber windows, tiled eaves, roof cafés | a plan of its own for every house of the ring and of its four lanes ([BoudhaHouses.cs](../godot/src/Core/Kathmandu/BoudhaHouses.cs), [the square](kathmandu-boudhanath.md)) |

From above, in Thamel, Maitidevi, Baneshwor, Baluwatar and round the stupa: footprints of about 8–10 by 10–14 m, rows back to back with a lane before each, hardly any open ground in the old and the middle city, roofs on several levels with a stair room and black or blue tanks, about one roof in ten of blue or green sheet, terraces paved in terracotta. Baluwatar has more garden than anywhere else in the middle of the city.

The shares, the storeys and the paint of each district in [CityArchitecture.cs](../godot/src/Core/Kathmandu/CityArchitecture.cs) are read off those views by eye. They are not a census. The streets themselves stay where they were: the game's map is a small, straightened Kathmandu, and only what stands on it changed.

## Street references revisited on 30 December 2026

The following photographs informed original geometry. No photo, branding, scan or map asset ships with these designs.

| Evidence | Detail carried into the game |
| --- | --- |
| Saddam Hussain Ansari, [Tridevi Sadak, 25 August 2026](https://commons.wikimedia.org/wiki/File:Thamel,_Kathmandu_01.jpg) | An offset pale metal surround, a brick recess, slim pipe guards and a glazed upper floor on some hotels. Across the road, smaller bays stand between pale posts. |
| Same photographer, [Thamel lane, 26 August 2026](https://commons.wikimedia.org/wiki/File:Thamel_Street_-Kathmandu_Aug_2026.jpg) | Raised white window surrounds and thin, shared concrete shades over painted walls. |
| Prakashphuyal30, [New Road, 12 September 2026](https://commons.wikimedia.org/wiki/File:New_Road.jpg) | Pairs of tall windows with light pilasters and horizontal mouldings on one side, continuous red sloping rain sheds on the other. |
| Nabin K. Sapkota, [Kathmandu market street, 28 February 2026](https://commons.wikimedia.org/wiki/File:Streets_of_Kathmandu_03.jpg) and Nepal's [building permit resource book, p. 152](https://plgsp.gov.np/sites/default/files/2023-09/Resource_Book_on_Building_Bylaws%20and%20Building%20Permit%20System%20in_Nepal.pdf#page=152) | The contrast between new masonry and dark timber. The broad upper window and much smaller lights below follow the hierarchy of the traditional Newar house. |
| D Sketchbook, [Contemporary Urban Residence](https://dsketchbook.com.np/projects/contemporary-urban-residence/) and JK Associates, [Tangal residence](https://jkassoct.com/project/rajyalaxmi-residence/) | Local design precedents for sal louvers, exposed brick and verandas. Placing a fixed screen at a stair landing is an interpretation. |

[NSO 2021 housing data for Kathmandu Metropolitan City](https://datanepal.org/np/bagmati/kathmandu/kathmandu/) reports cement-bonded brick or stone outer walls for 94.1% of households and reinforced concrete roofs for 90.1%. That supports retaining concrete roof terraces and masonry behind different finishes. Household shares cannot tell us the proportion of exposed brick, the number of buildings or the mix on any given street.

The six alternatives in `FrontAt` use the final width after subdivision. The percentages are art direction within the existing district and construction mix. Deep fronts fit existing projections, stepped top rooms keep their terraces and the individually composed Boudha buildings bypass the selector. Reuse the same parcel and street seeds. The architectural survey records the actual distribution and adds six `front-*` views alongside the fixed comparison cameras.

## From a plot to a house

1. **The plan** (`CityArchitecture.Plan`) draws the kind of front, its layout, the top storey, the openings, the flank, the paint and the roof from the plot's place on the map. The same plot always gets the same house.
2. **The lots** ([Lots.cs](../godot/src/Core/Kathmandu/Lots.cs)) keep the ground each house takes, turned to its street, so that nothing is built over a house, a road, a tree or a landmark.
3. **`Valley` lays the houses**, in this order: the rows along the streets, the ring of Boudha, the squares, then `Quarters` (rows back to back behind the streets, an alley of 2.4 to 4 m before each), `Gaps` (narrow houses and walled plots in what the street rows leave open), `Leftovers` (odd corners and yard trees) and last the eight houses along the lanes to the stupa, which take the place of what stood there.
4. **`Raise` builds them** once all are laid. Each house then knows how high its neighbours cover its side walls, and whether a side looks onto open ground and gets windows.
5. **`HouseKit` builds one house** from the plan: the ground floor, each storey's front, the flanks, the back with its kitchens and pipes, and the roof.

| Front | Where most | What tells it apart |
| --- | --- | --- |
| `Lattice` | Patan, Basantapur, Indra Chowk | Newar brick, carved windows, a row of bays under tiled eaves on struts |
| `Shutters` | Asan's edge, Basantapur | Lime wash and timber leaves |
| `Plaster` | Everywhere | Painted pillar house: a half bay, twin bays, a round end, balconies or a boxed-out front |
| `Brickwork` | Thamel, Boudha | Faced brick with pale bands |
| `Frame` | Edge of the city | Raw brick between concrete posts, steel left standing on the roof |
| `Ledge` | New Road | Sunshade ledges and fins |
| `Curtain` | Baneshwor, New Road | Glass over the whole front |
| `Arcade` | New Road, Indra Chowk | White Rana front with pilasters and a cornice |
| `Villa` | Baluwatar, Lazimpat | Two or three storeys in a walled garden |

## The parts

[Fittings](../godot/src/Kathmandu/Houses/Fittings.cs) models the parts once each: windows with a real recess, frame and bars, doors, shutters, ledges, rails, struts, tanks, washing. A house is a list of parts with a place, a size and two colours. `HouseParts` draws each kind as one multimesh per block, and [house.gdshader](../godot/shaders/house.gdshader) stretches the part to its size without stretching its frame, because every corner is stored as a share of the size plus metres. A part's **skin** (plaster, brick, tile, glass, enamel and so on) is chosen in the model, or by the house for walls.

- **Reach.** `Always` for walls and roofs (tanks, roof rails and other small pieces among them stop at twice the street's range), `Street` for windows and balconies, `Near` for pipes, pots and goods, `Close` for what you see at arm's length. Beyond a third of the range the fine parts change to a plainer model, which casts no shadow. The far walls show painted windows where the real ones have stopped.
- **Walls you can bump into** stay with the older `StreetMesh`, one box for each change of outline.
- **Wear** is worked out from the height above the plot's sill: damp at the foot, streaks under ledges, plaster fallen off brick.

## Shops, signs and wires

- **Trades** ([Trading.cs](../godot/src/Core/Kathmandu/Trading.cs)) say which boards belong in a district and which shops have a glass front. What each sells is set out by [ShopFront.gd](kathmandu-goods.md#the-small-shops-under-the-houses). Thamel sells treks and shawls, New Road clothes and gold, Baneshwor has colleges and workshops, Asan grain, spices and brass, Indra Chowk cloth, beads and gold.
- **The boards** are 48 invented businesses painted by [paint-city-signs.mjs](../godot/tools/paint-city-signs.mjs) into `city_signs.jpg`, with the fonts named in the [credits](../godot/fonts/CREDITS.md). The old `kt_signs.svg` keeps the shops you can walk into, and the square round the Boudhanath Stupa has [36 more](kathmandu-boudha-boards.md).
- **Wires** (`Valley.Wires.cs`) run in bundles from pole to pole, with coils, fuse boxes, transformers and a drop to each house.
- **Lanes** (`Valley.Lanes.cs`) are painted into a mask of paved ground that the street shader reads: brick in the old towns, flags and cement elsewhere.
- **Motorbikes** at the walls are the traffic's own models (`ParkedTransport.Along`).

## No two faces in one plane

Two walls painted differently that lie in the same plane fight for the same pixels: stripes run over them and flicker as you walk. Layers that nearly touch do the same from farther away. Our renderer keeps depth in 24 bits, so with the camera's near plane at 4.5 cm it can't tell apart what is closer together than about 1 mm at 30 m, 13 mm at 100 m and 4 cm at 170 m, where the last of a front's parts are drawn. So the kit follows four rules:

- **The front and back walls own a house's corners.** Side walls stand between them (`Skinned`).
- **What is fixed on a wall stops short of its end** (`Tuck`, 5 cm): slabs, bands, posts, ledges.
- **A storey's walls start where the ones below end** (`Foot`, `Deck`), inside the slab.
- **A layer that lies on another stands 4 cm or more in front of it.** Two parts of the same paint may share a plane.

[Seams.cs](../godot/src/Kathmandu/Houses/Seams.cs) looks for what breaks the first three. It compares every flat face of the houses, streets and landmarks near the roads, leaves out what another part hides, and names the lines of code that placed each pair. More than 1.5 m² of one kind over the whole city is a failure, and CI runs it on every pull request. It takes about a minute and draws nothing:

```sh
EVEREST_KTM_SEAMS=5 godot --headless --path godot res://scenes/kathmandu.tscn
```

`EVEREST_KTM_SEAMS` is how many metres either side of the roads to search, or `all`. `EVEREST_KTM_GAP` is how far apart two faces still count as one, 0.003 m unless you say otherwise. With 0.03 it also lists layers that are too thin for the distance, among many that are only seen from close by.

## Looking at it

`City.BazaarCheck.cs` takes the pictures, on a hosted machine. Places are metres from Asan's centre, x east and z south. It can also ride along with a vehicle, take the 4×4 down a street or let it rain: see [the fleet's notes](kathmandu-fleet.md#6-checks).

```sh
EVEREST_KTM_BAZAAR=/tmp/city EVEREST_KTM_HOUR=11 EVEREST_KTM_WARM=6 \
EVEREST_KTM_SHOTS="maitidevi:622,1.65,18:90,8:70 above:-28,75,182:0,-28:70" \
godot --path godot --fixed-fps 60 res://scenes/kathmandu.tscn -- --quality=high --windowed
```

Add `EVEREST_KTM_DRIFT="4,0.01"` to hold the city still and walk the camera on, here four pictures 1 cm apart. Pixels that change by much between them, other than along edges, are flicker. The first picture or two at a new place can lack the sun on the hosted machine's software renderer.

Look at a change from the street, from the alley behind and from 50 m up, in at least one district of each kind, beside a photograph of the real place and beside the market. What gives a generated city away is a row where the same ledge height, the same bay and the same roof come back, a blank side wall on open ground, and a gap that shows grass.

[LotsTests](../godot/tests/LotsTests.cs), [TradingTests](../godot/tests/TradingTests.cs) and [ArchitectureTests](../godot/tests/ArchitectureTests.cs) hold the rules: no overlapping plots, boards that exist, and each district known by its fronts.

## What it is not

The houses can't be entered, apart from the shops that were open before. Nothing here says how a real building in Kathmandu is made or used, and no frame time has been measured on a graphics card. A street view at high quality draws 1,000 to 2,500 batches and 3 to 7 million triangles, where Asan draws 2,000 to 2,500 and 7 to 9 million.

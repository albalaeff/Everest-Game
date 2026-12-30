# Kathmandu vehicle art and driving guide

[Player controls](../godot/KATHMANDU.md) · [How the traffic drives](kathmandu-traffic.md) · [Vehicle development checks](vehicles.md) · [Animation inventory](kathmandu-animation.md#vehicles)

Everything on wheels in the city, and who sits in it: fourteen vehicles shaped after what drives in Nepal, with the bazaar's people at the wheel, aboard and on the bikes. The mark to reach is a street in GTA IV or V, and the 4×4 as close as the player ever looks at it. No game's geometry, textures, sounds or logos are used, and every badge, firm and number is made up.

![In the streets: taxi, hatchback, SUV, electric car, jeep and scooter](vehicles/street.jpg)

## 1. What drives in Kathmandu

The fleet follows what is sold and what is seen there. Looked at in December 2026, for shape and share only:

- **Cars.** [The ten most sold passenger cars](https://www.en.meroauto.com/these-are-nepals-top-10-passenger-car-models/) are compact SUVs and, more every year, electric ones; [one SUV has over half of the petrol SUV market](https://www.en.meroauto.com/hyundai-creta-leads-nepals-petrol-suv-market-with-59-share/). The white taxis are small hatchbacks of the 1990s and 2000s.
- **Public transport.** [Clean Energy Nepal's sheet for the valley](https://cen.org.np/uploads/doc/public-transportation-in-kv-maya-factsheet-4-60b9e4406ee31.pdf): 2,036 microbuses on 90 routes, 2,036 minibuses on 107, 913 three-wheeled tempos on 21, 336 large buses. Some 600 of the tempos are the electric Safa tempos, white and green.
- **Two wheels.** [Over five million motorcycles](https://ekantipur.com/business/2026/05/27/en/more-than-5-million-motorcycles-registered-in-nepal-16-58.html), four of every five registered vehicles.
- **Lorries** with a painted headboard, panels of lozenges and lotuses, eyes and tassels, "Horn please" on the bumper.
- **Plates** in Devanagari: white on red for private vehicles, white on black for hire, white on green for electric ones.

## 2. Fleet

| Vehicle | After | In the streets | Triangles near / far / silhouette |
| --- | --- | --- | ---: |
| Hero, the expedition's 4×4 | A 1990s Land Cruiser Prado or Pajero | The player's | 122,806 / 10,607 / 781, and 41,320 of cabin |
| Rank | Maruti 800 and Alto taxis | 8.4% | 62,392 / 8,167 / 894 |
| Kite | Hyundai i10 and Swift hatchbacks | 6.2% | 66,810 / 8,069 / 891 |
| Crest | Hyundai Creta, the compact SUV | 4.2% | 101,103 / 8,090 / 891 |
| Volt | BYD Atto and Dolphin, electric | 2.6% | 93,852 / 8,106 / 795 |
| Ridge | Mahindra Scorpio, the jeep | 3.8% | 107,390 / 8,158 / 889 |
| Local | Toyota HiAce microbus | 4.4% | 122,334 / 8,149 / 899 |
| Tempo | Safa tempo | 1.8% | 62,546 / 7,995 / 894 |
| Bus | Tata and Ashok Leyland city bus | 2.6%, wide roads only | 119,144 / 12,007 / 820 |
| Freight | Tata lorry | 2.1%, wide roads only, not in the rush | 96,353 / 12,197 / 739 |
| Moto | Pulsar and Shine commuters | 34% | 34,834 / 4,333 / 493 |
| Scooter | Dio and NTorq | 24.5% | 26,046 / 4,342 / 523 |
| Roadster | The black Indian roadster | 4% | 13,964 / 4,334 / 580 |
| Trishaw | Thamel's cycle rickshaw | 1.4%, by day | 29,332 / 4,728 / 537 |

For Rank, Kite, Crest, Ridge, Local and Tempo, [kit.py](../godot/tools/fleet/kit.py) uses surface normals, material IDs and colours to choose which edges to keep in the last silhouette. The target is 900 triangles. Check the roof, window line and bonnet in the same view at all three levels. In the 56-car grid each make still uses a single draw at extreme distance.

### Local and Safa Tempo

Look at the **Local** from the left kerb. The slim cab pull sits next to a vertical latch on the sliding passenger door. The guide rail runs back along the body. Two of the passenger windows have sliding panes and the last is fixed. Look through the first window for the yellow grip on the aisle rail. The door stays shut in traffic.

On the **Safa Tempo**, the cab roof slopes up to meet the higher passenger box. Small windows flank the open rear entrance above paired red and amber lamps. From behind, look for the tread strips on the step and the two facing benches. At distance, a simple lining keeps the road and front wheel from showing through the entrance. A solid support under the Local’s bundles takes over when the rack tubes become too thin to show.

The [valley transport study](https://openjicareport.jica.go.jp/pdf/12391397.pdf#page=40) distinguishes the two vehicle types. The [Annapurna Express](https://theannapurnaexpress.com/story/45857/) and [Republica](https://myrepublica.nagariknetwork.com/news/route-permit-of-26-micro-buses-scrapped-in-capital/) show the microbus boarding side. Compare the Tempo’s [cab and glazing](https://kathmandupost.com/valley/2020/08/01/tempo-drivers-are-driven-to-despair-as-not-many-are-using-these-three-wheelers-over-covid-19-fears), [rear entrance](https://www.fhi360.org/articles/meet-women-driving-electric-public-transit-vehicles-kathmandu/) and [driver compartment](https://uncrd.un.org/sites/default/files/2026-04/2026estws_s5-p3.pdf#page=10). These were visual references only. Both models use the project’s existing geometry tools, materials and lettering.

The shares are in [Machine](../godot/src/Core/Kathmandu/Traffic/Machine.cs), the paints, plates and sizes in [FleetKind](../godot/src/Kathmandu/FleetKind.cs). A bicycle (30,832) and a cycle rickshaw (38,828) from before stand parked and roll through the bazaar in their own [plain finish](../godot/shaders/vehicle_body.gdshader). [kerb.py](../godot/tools/fleet/kerb.py) makes what stands at the roadside: the fruit barrow `Thela`, the roadworks `Works` and the policeman's drum `Podium`. At the airport a bus, tempo, lorry and row of bikes stand south of pickup, and the taxis wait at the rank.

![Safa tempo, microbus, city bus and lorry](vehicles/public.jpg)

## 3. How a vehicle is made

Python shapes the bodies ([tools/fleet](../godot/tools/fleet), its [build.py](../godot/tools/fleet/build.py) says how to set it up; no Blender window needed):

```sh
cd godot/tools/fleet
.venv/bin/python build.py ../../vehicles Rank Kite
godot --headless --import --path ../..
```

1. **The body is one smooth solid.** [shell.py](../godot/tools/fleet/shell.py) reads a dozen drawn curves of a car (its side, plan, tumblehome, shoulder, roof and bonnet) and [solid.py](../godot/tools/fleet/solid.py) meets the surfaces in fillets, as a pressed panel does. Nothing on it is a box with bevels. Only the right half is computed.
2. **Lines are cut into the skin**: glass, doors, bonnet, lamps, grille and wheel arches, each with its own lip, gap and depth, so that a shut line casts a shadow and catches light. A lamp's clear front has a closed housing behind it (`housing` in shell.py), deep enough to lie behind its reflectors.
3. **[parts.py](../godot/tools/fleet/parts.py) and [kit.py](../godot/tools/fleet/kit.py)** add what is bolted on: reflectors and projectors in the lamps, wheels with a tread, discs and nuts, seats, dashboards, wipers, mirrors, handles, plates.
4. **`finish` bakes** how open each point lies and writes every level: `Body` and `Glass`, `Distance` (a tenth), `Proxy` (a few hundred triangles), `Wheel` and `WheelFar`. Bikes have a `Fork`, `ForkGlass` and `Stand`, the 4×4 a `WindscreenGlass`, `Hatch`, `HatchGlass`, `Door` and `DoorGlass`. Empties mark the places: `Hub…`, `Seat…`, `Steer` and `SteerTop`.
5. **What a point is made of** goes in the second UV set (its x the material, its y a number of the material's own), its colour in sRGB with the openness in alpha, and its place in the printed sheet or metres along the part in the first UV set. See [glb.py](../godot/tools/fleet/glb.py).
6. **[Prints.png](../godot/vehicles/Prints.png)** holds the plates, route boards, lettering and truck art. [paint-vehicles.mjs](../godot/tools/paint-vehicles.mjs) paints it with OFL fonts ([credits](../godot/fonts/CREDITS.md)). **[Street.png](../godot/vehicles/Street.png)** are the house fronts that paint and glass reflect ([street.py](../godot/tools/fleet/street.py)).

Metres, the nose towards −z, the road at y = 0, the driver on the right.

### Inside the expedition 4×4

[Cabin.glb](../godot/vehicles/Cabin.glb) contains original Blender geometry in metres, with three single-surface parts. Interior uses the chassis origin and includes the doors, pillar handles, seats, console and fascia fittings. Hub uses the wheel pivot and includes the stitching around the inside of the rim. DoorTrim is the lining of the driver's door, which [cabin_door.py](../godot/tools/fleet/cabin_door.py) took out of Interior so that it swings. [Cabin.cs](../godot/src/Kathmandu/Cabin.cs) supplies the rubber seals, moulded dash, live mirrors, rim and instrumentation. Keep the 178 mm grip radius and 23 mm section radius when changing the spokes.

The [cabin shader](../godot/shaders/vehicle_cabin.gdshader) reads linear vertex colour and a finish index in the first UV channel's U coordinate. In order, 0 to 5 select plastic, leather, fabric, alloy, speaker mesh and illuminated markings. Preserve the integer values on export. The wheel stripe and fine grain use local positions so the surface follows steering and suspension motion.

[Instruments.svg](../godot/vehicles/Instruments.svg) is an original 1024² atlas of paths with no font dependencies. The top half holds the rev counter and speedometer. Each spans 4.56 radians from zero to 6,000 rpm or 180 km/h. The lower half holds the radio and compass. The direction arrow follows the chassis heading relative to map north. The tuning scale and climate controls are decorative. When moving the display, update the recess, artwork transform and sightline check in [check_fleet.gd](../godot/tools/check_fleet.gd) together.

### What changes with distance

In moving traffic, `Body` and `Distance` follow the same suspension pitch, roll and street reflection travel. Both use separate wheels on the live hubs. Only `Proxy` includes tyres, so it follows the axle pose directly. A batch carries linear paint RGB and the vehicle's wear in custom alpha. Vertex alpha still describes light reaching the surface.

Along house fronts, [ParkedTransport](../godot/src/Kathmandu/ParkedTransport.cs) assembles each bike twice and reuses both meshes across the city. Up close the fork and wheel turn together. At 26 m the straight fork in `Distance` needs both `WheelFar` meshes on the original hubs. The two batches use identical bounds so the entire row switches together, then leaves view at 120 m.

## 4. Surfaces, lamps and people

- [car_body](../godot/shaders/car_body.gdshader) draws all of a car but its glass in one call: paint with flakes, orange peel and a clear coat, chrome, rubber, cloth, lamps. Dust gathers at the sills and in the corners, more on an older car (`wear`). A car's paint, wear, plate and lamps are instance uniforms, so the whole fleet shares one material; cars far away are one MultiMesh a kind, which carries the paint.
- [car_glass](../godot/shaders/car_glass.gdshader) and [car_windscreen](../godot/shaders/car_windscreen.gdshader) share [car_pane](../godot/shaders/car_pane.gdshaderinc): clear enough to see who drives, a mirror at a shallow angle, dust at the foot, rain in drops and runs. The 4×4's windscreen knows where its blades last passed.
- **The street slides over paint and panes.** [car_street](../godot/shaders/car_street.gdshaderinc) reflects a painted row of house fronts to either side, as far along as the car has come, the road below and the game's sky above. It costs one texture read and needs no probe. At the airport a [probe taken once](../godot/src/Kathmandu/FleetFinish.cs) adds the terminal.
- **L** switches the 4×4's dipped beams: two real spots of 32 m. The traffic's lamps come on below 45% daylight or above 32% rain, and its brake lamps and indicators follow what it does. It has no real lights: [NightLights](../godot/src/Kathmandu/NightLights.cs) lays a pool of light on the road before each vehicle and a glare round each lamp that faces you, two draws for the whole street. Where a kind's lamps are is read from its mesh. **F7** toggles the monsoon, **F8** moves the clock three hours.
- **[Occupants](../godot/src/Kathmandu/Occupants.cs)** seats the bazaar's own people ([Looks](../godot/src/Kathmandu/Asan/Looks.cs)), with their modelled faces, hair and clothes: a driver at every wheel, hands on it; passengers in most cars and all through the buses, tempos and microbuses; riders in helmets, one in three with somebody behind. Whoever is too tall for a car's roof takes another, and nobody sits down with a pack on. They look about, and are drawn as instances in three levels of detail. The player's own body sits at the 4×4's wheel in the chase view.

![A taxi driver, passengers on a bus, a couple on a motorbike, a rider beside a tempo and its driver](vehicles/people.jpg)

![The 4×4 in the sun and the rain, from its seat by day and night, and from behind by day and night](vehicles/conditions.jpg)

## 5. Rigging, grip and motion

| Setting | Implemented value | Check |
| --- | --- | --- |
| Driver chassis | 1,830 kg, rest centre 0.67 m, wheelbase 2.78 m, track 1.814 m | Leave steering forces and camera mounts fixed when editing art |
| Suspension | Four 0.88 m rays, 0.79 m spring reference, 37,400 N/m and 4,520 N·s/m, 18 kN cap per corner | Brake on the bridge approach, settle, release and recover |
| Tyres | 0.38 m rolling radius, paved grip 0.94 dry, 0.76 wet, off-road 0.57 | Keep braking and lateral demand on one grip circle |
| Traffic | Each kind's own axles and wheel size, front steering limit 0.56 rad, rate 2.5 rad/s. The rear axle is towed and cuts the corner a little | Hold wheel angle on stops, integrate each hub's signed travel projected onto its rolling axis |
| Visual suspension | Pitch ±0.0096 rad, roll ±0.012 rad, response 9/s | Keep the wheels grounded as the shell leans |
| Local sound | Four pooled mono voices inside 42 m, 22,050 Hz | Lower microbus pitch. A hard stop crossing 3.2 m/s replaces its motor with a 0.4 s brake tail |

[ExpeditionCar](../godot/src/Kathmandu/ExpeditionCar.cs) applies forces at the contact patches. [TrafficMotion](../godot/src/Kathmandu/TrafficMotion.cs) samples the terrain under each visible hub. [TrafficRide](../godot/src/Core/Kathmandu/TrafficRide.cs) handles the visual response. Steering beyond 0.12 rad starts an indicator with a 0.72 s period. It cancels below 0.06 rad. The tightest path bends can still scrub. Keep route changes separate from wheel animation.

The city clock drives the transition from dry asphalt through damp to fully wet. [Straight-line tests](../godot/tests/TrafficRideTests.cs) use equal starting speeds of 6, 14 and 22 m/s with constant quarter loads. They compare stopping distances under each condition. Retain the loose-surface handbrake rule. Repeat with the live suspension and a fixed-radius turn before tuning again. The current shoulder grip is the loose-surface approximation. Local dusty patches and accumulating road mud still need ground material data.

The [wiper linkage](../godot/src/Core/Kathmandu/WiperDrive.cs) sweeps 1.325 radians from a 0.108 radian rest angle. The full out-and-back stroke takes 0.89 s in heavy rain. Intermittent mode waits at the bottom, and leaving the car lets the linkage park. The [mirror charm](../godot/src/Kathmandu/ExpeditionCharm.cs) samples acceleration at the mounting point. Its 9 cm equivalent pendulum stays within 17° of vertical relative to the cabin. It never pushes the chassis.

How they choose a way, take turns and get round what stands there is in [How the traffic drives](kathmandu-traffic.md). Bikes lean into a bend until weight and turn balance; at a stop the rider puts a foot down ([Legs](../godot/src/Kathmandu/Legs.cs)), and on a bicycle and a rickshaw the pedals turn with the road.

**Impact work** remains separate from the pre-existing wear on traffic. Gate a new contact on real separation, exclude kerbs and recovery, map the hit into panel-local space, then select a reversible dent, cracked pane or loosened bumper. Allow engine smoke only for credible sustained damage. Check an empty test fixture before applying any response in the populated city.

### Getting in and out

**E** near the car walks the player round to the driver's door, and then one clock plays the rest: 3.1 s in, 3.3 s out. [DoorAct.cs](../godot/src/Core/Kathmandu/DoorAct.cs) says when the latch lets go, how the door swings, which hand holds what, where each foot steps and where the eyes turn. [Boarding.cs](../godot/src/Kathmandu/Boarding.cs) puts that on the chassis, and [Traveller.Boarding.cs](../godot/src/Kathmandu/Traveller.Boarding.cs) bends the body to it. The camera in the first person is carried by the head, so what one sees moves as the body does. [City.Boarding.cs](../godot/src/Kathmandu/City.Boarding.cs) is the game's side: the walk, the sounds, the cameras and what stands in the way.

- **The door** ([DriverDoor.cs](../godot/src/Kathmandu/DriverDoor.cs)) opens 51°, or as far as a wall lets it, down to 32°. A person or a car in its path is waited for, up to three seconds.
- **Traffic beside the door** is told that it is in use and leaves room for the door and for whoever stands there. The player waits until the way is clear of vehicles and people, five seconds at most.
- **Where it can't open**, the picture goes dark for a moment and the player is in, or out, by the far door. With both blocked they stay seated and are told. Pressing a walking key on the way round calls it off.
- **Change a time** and the hands may no longer reach: run the lab's `trace` and keep `grip` under 30 mm.

## 6. Checks

```sh
godot --headless --path godot --script res://tools/check_fleet.gd      # every model's parts, wheels, sizes and budgets, and that nobody can look through a lamp
godot --path godot --script res://tools/fleet/review.gd -- --out=DIR   # each kind, a taxi by night and in rain, 56 cars at once
dotnet test godot/tests                                                # TrafficRideTests, Traffic/
XDG_DATA_HOME="$(mktemp -d)" godot --headless --path godot --script res://tools/check-kathmandu-grade.gd -- --quality=medium
```

```sh
XDG_DATA_HOME="$(mktemp -d)" EVEREST_KTM_CHECK="$(mktemp -d)" EVEREST_KTM_DOOR=1 godot --headless --path godot res://scenes/kathmandu.tscn
```

gets into the 4×4 and out of it from every side, in both views, with a wall on one side, on both and a little way off (a minute). `EVEREST_KTM_DOOR=own` or `outside` plays it once, to film with `--write-movie`.

The [Vehicle art](../.github/workflows/vehicle-art.yml) check runs the first two on Windows. The grade walk follows every wheel in the traffic (rolling to a hundredth of a millimetre, on the road to 0.03 mm), drives and brakes the 4×4 on both slopes, dry and wet.

The grade check also compares both body poses in motion and looks for tyre material at both axles of the assembled roadside bikes. Vehicle art prints the same four cars at each level in `FLEET ROW` JPEG samples. The final 56-car comparison changes only wear to check that the shader reads it from the batch.

**For a close look**, build with `-p:CheckBazaar=true` and open the fleet lab, a bare street with the real cars and people. It loads in seconds, where the whole city takes a minute and 11 GB on a processor:

```sh
EVEREST_LAB=out EVEREST_LAB_DO="row:Rank,Kite,Bus:2.6 shot:taxi:-3,1.6,-5:-2.6,.9,0:40" godot --path godot res://tools/fleet-lab.tscn
```

Its steps are `row:Kinds:gap`, `shot:name:from:at:fov`, `hero:x`, `gate:0..1` for the tailgate, `door:radians` for the driver's, `seat:name:pitch,yaw` for the driver's view, `board:in|out:name:times:from:at:fov` for getting in or out at those seconds (`:eye` for the traveller's own view, `:trace` for numbers) `stand:seconds` for riders who have stopped and `weather:rain:daylight`. In the city, `EVEREST_KTM_SHOTS="taxi:=Rank:2.7,1.5,-4.2:42"` waits for the nearest taxi under way and pictures it from there (side, up, ahead of its middle). `=Hero` is the 4×4 at the airport, `=Drive` the same car on a street with the player at the wheel, `=Seat` what they see. `EVEREST_KTM_HOUR=19.2` makes it night and `EVEREST_KTM_RAIN=1` rain. The rest is as in [the bazaar's notes](kathmandu-asan.md).

Look for: a face behind each windscreen, hands on the wheel, heads under the roof, feet on the pegs, wheels that neither slide nor float, lamps that light at dusk, no step where a car changes its level of detail.

### Measured wet braking

[Integrated terrain and vehicle run](https://github.com/albalaeff/Everest-Game/actions/runs/51061333748) counted 99,526 triangles on the parked 4×4 including the moving wipers and mirror ornament. The driver started at the same spot on the descent, accelerated for nine metres and braked to below 0.6 m/s. Both runs entered the braking zone at 9.363 m/s. The dry distance was 5.640 m and the monsoon distance was 6.144 m. The dry wipers stayed at 0.108 radians and the wet blades reached 1.433 radians. The grade run covered 3,134 physics ticks in 52.1 seconds. These results are specific to the tested grade and grip model.

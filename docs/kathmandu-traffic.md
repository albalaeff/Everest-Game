# Kathmandu's traffic

[Vehicles and the people in them](kathmandu-fleet.md) · [Vehicle development checks](vehicles.md) · [Player controls](../godot/KATHMANDU.md)

Everyone on the road is on the way somewhere, keeps left, and gives way by size rather than by rule. Two in three have two wheels. The rules are plain C# without the engine ([Core/Kathmandu/Traffic](../godot/src/Core/Kathmandu/Traffic)), so that whole rush hours run in a test in seconds; [StreetLife.Traffic.cs](../godot/src/Kathmandu/StreetLife.Traffic.cs) draws what they decide. **F9** in the city shows it.

## The streets

[Streets.Traffic.cs](../godot/src/Kathmandu/Streets.Traffic.cs) turns the city's streets into a [RoadMap](../godot/src/Core/Kathmandu/Traffic/RoadMap.cs): one `Way` for each direction, joined by `Crossroad`s with a `Turn` for each way through.

| Kind | Which | Who |
| --- | --- | --- |
| Main road | 12 m and wider | Everybody |
| Street | The rest | Buses and lorries only from 9.5 m, microbuses and tempos from 7.5 m |
| Lane | The old town from Thamel to the palace square | Motorbikes, scooters, bicycles, rickshaws |
| One-way | The ring round the Boudha stupa, clockwise, and the short cut from Ratna Park | |
| Closed | Asan and the cloth market, the ramp to the terminal | People on foot, and the airport's taxis |

There are no painted lanes to follow. A driver picks an offset between the kerb and the middle, so motorbikes fill what cars leave open.

## A driver

[Vehicle](../godot/src/Core/Kathmandu/Traffic/Vehicle.Driving.cs) and [Driver](../godot/src/Core/Kathmandu/Traffic/Driver.cs). Patience, nerve, haste, headway, the gap at a stop and the side of the road they like are drawn for each, so no queue moves in lockstep.

- **A trip** runs from one street to another by the quickest route that the vehicle fits through, with a fresh one when a junction is jammed. Buses, microbuses and tempos pull in at stops on the way.
- **Speed** follows the intelligent-driver model: smooth up, smooth down, a gap in seconds behind the one in front.
- **Where in the road** is chosen every moment from the lines that lead on furthest: past a parked car, round a cow, between two cars at a jam. Over the middle only to get round something that stands there or crawls, and only when nothing comes the other way.
- **Round what stays there,** right up to a junction. Whoever stopped too near it backs up just as far as it takes to steer out, and asks for more room if that wasn't enough. With its tail against something it pulls straight on first, and after 20 s of getting nowhere the wheel is turned all the way round. A bus whose stop is taken lets people out there or drives on. Where no line leads past, they wait and don't shuffle. The 4×4's driver's door gets room of its own while the player is at it.
- **Nothing is touched.** The exact outline of the bodywork is swept along the next moments, and once more after each move. Too late to brake for somebody who moves over, a rider swerves.

## A junction

1. The floor is a grid of half-metre squares ([Zones](../godot/src/Core/Kathmandu/Traffic/Zones.cs)). Before the line, a vehicle asks for every square its corners will pass over, all at once. It enters only with all of them and with room to come out, and lets go of each as its tail leaves it. Nobody ever stops in the middle for somebody who stops in the middle for them.
2. **At the nine big ones a policeman** ([below](#the-policeman)) stands on his drum from half past five in the morning until nine at night. Two wheels wait in front of the cars.
3. **Elsewhere** they slow down, look, and take turns: whoever claims more goes first. Size counts, then the main road, nerve, and every second of waiting, so a bus pushes in and a bicycle still gets its turn.
4. **The watchdog** looks for a ring of drivers who wait for each other. The smallest hands back its squares, steps back or takes another street. A rider in the way of a long tail walks the machine aside. One stuck for 100 s out of sight is taken off the road.
5. **From the wrong side of the street** nobody cuts the corner over the pavement: they take the next street that they can turn into from there. Buses keep out of the few streets they couldn't leave again (`RoadMap.Round`).

## The policeman

[Officer](../godot/src/Core/Kathmandu/Traffic/Officer.cs) decides, and his arms are the law: a street opens the moment his beckoning is plain, and shuts the moment his palm is up to it.

1. **He picks** the street that has waited longest and in the greatest numbers, never by a clock. A dying stream is cut off soon, a full one after 12 to 28 s, and somebody on foot at the kerb gets a gap after 24 s.
2. **He stops** a stream: he turns until an arm reaches it, lets whoever is too close to brake go by, and raises the flat of his hand to the next, with one long blast. That driver brakes and gives up the turn. If no gap comes within 2.5 s, whoever is still far off slows down for him, so nobody drives past a palm that is up (once in some 450 stops). He has two hands, so two streets at a time, each at its own moment.
3. **He waits** with his palms up until the middle is empty.
4. **He calls.** He turns to the next street and looks whether its drivers can go: if their way out is still full after 2.5 s he takes another first, unless they have stood for a minute. Then his forearm beckons, three beats and two short blasts, and so to any other whose drivers would keep out of its way. Nobody is called across a street he has already called, and nobody into a street that is full: one that can't move gives the turn away after 3 s. Walkers and left-turners leave the room free for those he means, so somebody sets off within a second or two (at 12 calls in 13 within 6 s). Whoever has stood there a whole round gets across before he stops that street again.
5. **In between** he hurries his stream along, and shows his palm to whoever comes on too fast elsewhere, the player's 4×4 included.

A left turn slips by when it is clear, behind those who were waved on or are about to be, unless his palm goes up to that very street.

- **How he moves** ([PoliceActing](../godot/src/Kathmandu/Police/PoliceActing.cs), [Poses](../godot/src/Kathmandu/Police/Poses.cs)): he looks first, then his chest turns, his hips follow and his feet step after them. Nothing is keyed. A pose says where an arm points and where its palm looks, and [PoliceBody](../godot/src/Kathmandu/Police/PoliceBody.cs) finds the joints within what a shoulder, an elbow and a wrist can do. With nothing to say, he folds his arms, puts a hand on his belt or holds them behind his back.
- **The figure** ([officer.py](../godot/tools/people/officer.py)): sky-blue shirt, navy tie and trousers, white belt, cap, whistle on its cord, white cotton gloves, as photographs of the valley's traffic police show it, and a yellow waistcoat with silver bands after dark and in the rain. Three faces of the city's cast. The gloves are the climbers' scanned hand, opened flat and knitted over ([hand.py](../godot/tools/people/hand.py)). The badges and the name plates are made up.
- **The whistle** ([whistle.py](../godot/tools/people/whistle.py)) is worked out from how a pea whistle sounds, not recorded.

Build them in the environment of tools/fleet: `python officer.py ../..` in tools/people, and `python tools/people/whistle.py sounds/city` in godot. The same script gives the same bytes. Look at him first in his own lab, which starts in seconds (build with `-p:CheckBazaar=true`; [PoliceLab](../godot/tools/PoliceLab.cs) lists the steps):

```sh
EVEREST_LAB=/tmp/lab EVEREST_LAB_DO="man:0 pose:Halt=0:Hang shot:front:0.9,1.6,2.4:0.1,1.25,0:34" godot res://tools/police-lab.tscn
```

## Others on the road

- **People** cross where the zebras are, and wait at the kerb first. The longer they stand there, the stronger their claim. Drivers stop for whoever has stepped out, and for the player anywhere.
- **Dogs and cows** ([Stray](../godot/src/Core/Kathmandu/Traffic/Stray.cs), [Herd](../godot/src/Kathmandu/Herd.cs)) lie, stand and wander along the edge of the streets. They go round what is parked there, and no cow rests beside it, where it would close the street. One hemmed in by two queues tries another way out, and edges sideways from between two bumpers. A driver held up by one hoots at it until it goes to the kerb. Their feet stay where they are put ([Beast](../godot/src/Core/Kathmandu/Animals/Beast.cs)). [tools/animals](../godot/tools/animals) sculpts them: `python build.py ../../animals`, in the environment of tools/fleet.
- **At the kerb** ([Kerbside](../godot/src/Kathmandu/Kerbside.cs)): parked cars, fruit barrows, two roadworks.

## When and where

Up to 420 are out in the rush, at half past eight and at five, some fifty in the small hours, few on a strike day, most near Ratna Park, New Road and Chabahil ([`Wanted`](../godot/src/Core/Kathmandu/Traffic/CityTraffic.cs), `Streets.Busy`). They come on and leave **only 430 m or more from the player**, where the haze and the houses hide it. Drivers decide 20 times a second within 100 m, 10 times to 230 m, 5 times beyond that; they all move at 60.

**Horns** have a reason ([TrafficHorns](../godot/src/Kathmandu/TrafficHorns.cs)): to pass, before a blind bend, at somebody in the road, a bus at a side street, patience run out. One at a time within 70 m, 4 to 24 a minute on a busy corner by day, few at night.

## Checks

```sh
dotnet test godot/tests --filter FullyQualifiedName~Traffic     # the rules, and a morning, an evening and a night of the whole city
EVEREST_KTM_HOUR=9 EVEREST_KTM_TRAFFIC=240,60 godot --headless --fixed-fps 60 --path godot res://scenes/kathmandu.tscn
```

The second watches the game itself for 240 s, 60 at each of the busiest corners: every outline against every other, against houses, people and animals, who comes and goes in sight, who is stuck. It prints `KTM TRAFFIC PASS`, or each fault with its place.

`EVEREST_KTM_SHOTS="chowk:=Police:9,6,12:62"` pictures the nearest policeman (also `Moto!` for one held up, `Cow`, `DogWalk`, `Crossing`, `Barrow`, `Roadworks`), and `EVEREST_KTM_OVERLAY=1` draws the F9 view over it. `"stop:=Palm:1.1,1.6,3.5:44"` waits until the nearest policeman stops a street, and `=Wave` until he calls one on: the camera stands to his left, up, and towards that street. With `EVEREST_KTM_FILM=170,5` and `--fixed-fps 60`, 170 more pictures follow, five ticks apart. Add `--write-movie sound.avi` and the city's sound of those seconds is in that file.

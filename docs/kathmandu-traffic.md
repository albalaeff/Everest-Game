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
- **Round what stays there,** right up to a junction. Whoever stopped too near it backs up just as far as it takes to steer out, and asks for more room if that wasn't enough. A bus whose stop is taken lets people out there or drives on. Where no line leads past, they wait and don't shuffle. The 4×4's driver's door gets room of its own while the player is at it.
- **Nothing is touched.** The exact outline of the bodywork is swept along the next moments, and once more after each move.

## A junction

1. The floor is a grid of half-metre squares ([Zones](../godot/src/Core/Kathmandu/Traffic/Zones.cs)). Before the line, a vehicle asks for every square its corners will pass over, all at once. It enters only with all of them and with room to come out, and lets go of each as its tail leaves it. Nobody ever stops in the middle for somebody who stops in the middle for them.
2. **At the nine big ones a policeman** ([Officer](../godot/src/Core/Kathmandu/Traffic/Officer.cs), [TrafficPolice](../godot/src/Kathmandu/TrafficPolice.cs)) stands on his drum from half past five in the morning until nine at night. He holds one street with his palm and waves on another, by who has queued longest. Two wheels wait in front of the cars. A left turn slips past him when it is clear.
3. **Elsewhere** they slow down, look, and take turns: whoever claims more goes first. Size counts, then the main road, nerve, and every second of waiting, so a bus pushes in and a bicycle still gets its turn.
4. **The watchdog** looks for a ring of drivers who wait for each other. The smallest hands back its squares, steps back or takes another street. One stuck for 100 s out of sight is taken off the road.

## Others on the road

- **People** cross where the zebras are, and wait at the kerb first. The longer they stand there, the stronger their claim. Drivers stop for whoever has stepped out, and for the player anywhere.
- **Dogs and cows** ([Stray](../godot/src/Core/Kathmandu/Traffic/Stray.cs), [Herd](../godot/src/Kathmandu/Herd.cs)) lie, stand and wander along the edge of the streets. One hemmed in by two queues tries another way out. Their feet stay where they are put ([Beast](../godot/src/Core/Kathmandu/Animals/Beast.cs)). [tools/animals](../godot/tools/animals) sculpts them: `python build.py ../../animals`, in the environment of tools/fleet.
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

`EVEREST_KTM_SHOTS="chowk:=Police:9,6,12:62"` pictures the nearest policeman (also `Moto!` for one held up, `Cow`, `DogWalk`, `Crossing`, `Barrow`, `Roadworks`), and `EVEREST_KTM_OVERLAY=1` draws the F9 view over it.

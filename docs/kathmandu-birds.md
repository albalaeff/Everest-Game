# The valley's shelducks and kites

[Player controls](../godot/KATHMANDU.md) · [Dogs and cows](kathmandu-animals.md) · [Animation inventory](kathmandu-animation.md#pigeons-kites-and-shelducks)

The ruddy shelducks on the Bagmati, the black kites over the city and the far flocks of pigeons: how they are made, what they do and how to look at them. The mark to reach is an animal in Red Dead Redemption 2, in looks and in behaviour. Nothing of that game is used.

The pigeons one walks among are in [the bazaar's notes](kathmandu-asan.md). The far flocks borrow their meshes and shader.

## For the player

- **Shelducks** live in pairs on four quiet stretches of the river. They hold their place by paddling, skim the water with their bills, dive head down with the tail up, drink, preen, sleep with the head on the back and stand up to beat their wings.
- Walk along the bank and they look up. Come within some 6 m and they swim off, calling each other. Run at them, or come within 3 m, and both take off, pattering along the water. They circle over the roofs if they have to, calling all the way, and come down on another stretch, feet first.
- Whoever stands still long enough becomes a part of the bank.
- **Kites** circle in rising air without a beat, sail off on bent wings, and quarter the roofs with their heads down and the forked tail twisting. Now and then one comes down along the river, takes something off the water with its feet and eats it on the wing. They rest, preen and shake themselves on the poles of the streets, and sleep there at night and in heavy rain. By day their thin whinny is heard over the city.

## How they are made

| Part | Where | What |
|---|---|---|
| Measures | [Fowl](../godot/src/Core/Kathmandu/Birds/Fowl.cs) | Each kind in numbers: rings of the trunk, bill, eye, feathers, legs |
| Mesh | [FowlMesh](../godot/src/Core/Kathmandu/Birds/FowlMesh.cs) | Built from them when the city loads: every quill, covert and toe near by, a small bird far off |
| Bones | [FowlPose](../godot/src/Core/Kathmandu/Birds/FowlPose.cs) | 92 of them: a neck that bends in one curve, ten primaries and sixteen secondaries a wing, twelve tail feathers |
| Flight | [Winged](../godot/src/Core/Kathmandu/Birds/Winged.cs) | What both share: they turn by banking and climb by beating or on rising air. Nothing is keyed: springs carry every part from one attitude to the next |
| Lives | [Shelduck](../godot/src/Core/Kathmandu/Birds/Shelduck.cs), [Raft](../godot/src/Core/Kathmandu/Birds/Raft.cs), [Kite](../godot/src/Core/Kathmandu/Birds/Kite.cs), [Airspace](../godot/src/Core/Kathmandu/Birds/Airspace.cs), [Flock](../godot/src/Core/Kathmandu/Birds/Flock.cs) | What they do and why, without the engine |
| Drawing | [Plumed](../godot/src/Kathmandu/Birds/Plumed.cs), `shaders/shelduck.gdshader`, `shaders/kite.gdshader`, `shaders/bird.gdshaderinc` | All birds of a kind in at most four draw calls, their bones in one texture. Colours and the vanes of the feathers are worked out in the shader |
| River | [Ripples](../godot/src/Kathmandu/Birds/Ripples.cs), [Spray](../godot/src/Kathmandu/Birds/Spray.cs), `shaders/valley_river.gdshader` | Wakes, rings and the mirrored bird, for the nearest four; drops for whatever strikes the water |
| Voice | [BirdVoices](../godot/src/Kathmandu/Birds/BirdVoices.cs), [sounds/birds](../godot/sounds/birds/CREDITS.md) | Honks, whinnies, and feet and splashes on the water. The bird says when, so the bill is open while it is heard. Whoever it is has a pitch of its own, a drake's higher than its mate's |
| City | [ValleyBirds](../godot/src/Kathmandu/ValleyBirds.cs) | Where the pairs and the kites live, the poles, and what lies below them |

| | Triangles, nearest to furthest | Span |
|---|---:|---:|
| Shelduck | 31,800 / 8,200 / 1,100 | 1.2 m |
| Kite | 31,500 / 8,100 / 1,300 | 1.5 m |

## Look at them

A bird alone, or the birds living on a plain with a river and poles. The steps are in [BirdLab](../godot/tools/BirdLab.cs):

```sh
cd godot
dotnet build Everest.csproj -p:CheckBazaar=true
EVEREST_LAB=/tmp/birds EVEREST_LAB_DO="duck:open:0,.3,0 shot:wings:1.2,.7,1.4:0,.3,0:40" godot --path . res://tools/bird-lab.tscn
EVEREST_LAB=/tmp/birds EVEREST_LAB_DO="raft:1 near:dabble:Dabble:60,.35,1.5:28:1.5" godot --path . res://tools/bird-lab.tscn
EVEREST_LAB=/tmp/birds EVEREST_LAB_DO="sky:3 film:land:Land/k:80,.2,3.2:30:16:.17" godot --path . res://tools/bird-lab.tscn
```

In the city, the next bird that has been at something for so many seconds ([City.BirdCheck](../godot/src/Kathmandu/City.BirdCheck.cs)):

```sh
EVEREST_KTM_BAZAAR=/tmp/birds EVEREST_KTM_SHOTS="feeding:%Dabble:60,.4,1.6:30:1.5 away:%Run:75,.5,3:36:.1:60,2:run" godot --path . --fixed-fps 60 res://scenes/kathmandu.tscn
```

## Checks

- `dotnet test tests --filter "FullyQualifiedName~Tests.Birds"`: minutes of their lives at 60 steps a second. No body, head or foot may jump, no duck may leave the water unless put up, mates keep together, kites keep clear of the houses and their feet stay on the pole. Whoever calls has its bill open, never talks over itself and is silent at night.
- `CheckBirds`, in the run that tries the doors of the 4×4 (`EVEREST_KTM_DOOR=1`): every pair is put up from both sides over the real river, and the kites live through a day and a night over the real roofs and poles.

## Traps

- A shader that writes `METALLIC` together with `BACKLIGHT` gets no sunlight at all. Gloss comes from `SPECULAR` and `ROUGHNESS`.
- `Kite.Above` is the line a kite comes down on. Lower, and it flies through the wires that end at its pole.
- The streets cross the river almost at the water: `River.Decks` keeps ducks from taking off into the traffic.
- Frame time is not measured on a real graphics card.

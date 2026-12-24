# Swayambhu, the Monkey Temple

A level of the Godot game: 365 steps up to the stupa on its hill above Kathmandu, and a troop of rhesus macaques that lives there. The facts it is built on are in [the research brief](swayambhu-research.md), the reasons for its shape in [the design](swayambhu-design.md). This page says how to run it, how it is put together, and how to change it.

## Playing it

From the main menu: **Swayambhu**. From the city: walk to the foot of the hill's stair (*Swayambhunath / East stair* on the map) and press `E`. Or straight from a shell in `godot/`: `godot --path . -- --swayambhu`. It needs what the rest of the game needs (Godot 4.8 .NET, .NET 10; [godot/README.md](../godot/README.md)); nothing else is downloaded.

| Keys | |
|---|---|
| `W A S D`, `Shift`, `Ctrl` | walk, run, crouch (they trust you more when you are low and slow) |
| `1`–`5`, wheel | choose food; `G` takes it out or puts it away |
| `F` held, left mouse | hold the food out; throw it |
| `E`, held at the wheels | take, offer, buy; turn the prayer wheels as you walk |
| right mouse, wheel, left mouse | camera up, zoom, take the picture |
| `Q` | clap: the near ones run |
| `J`, `Esc`, `F8` | notebook, pause (time of day, the troop's settings, short cuts), an hour later |

## Tuning the troop

Pause → **The troop**: how many (10–60), aggression, boldness, greed, playfulness, whether they steal and whether they trade. A changed troop gathers anew within a second or two. The same values are the record `Tuning` in [Life.cs](../godot/src/Core/Swayambhu/Monkeys/Life.cs), kept in `user://saves/temple/troop.json`, with a seed: the same seed makes the same families.

## How it is put together

Two halves, as in the rest of the game: rules without the engine in `src/Core/Swayambhu`, tested in `tests/Swayambhu`, and what draws and sounds in `src/Swayambhu`.

| Part | Files |
|---|---|
| The hill's plan: outline, stair, levels, sun | Core `HillPlan` (from OpenStreetMap), `Basin` (the valley's relief) |
| Building it | `Forge` (one geometry that is drawn, collides and is climbed), `Grounds.*` (stair, platform, stupa, temples, slopes, tables), `Finishes`, `Panorama` |
| Where monkeys can go | Core `Solids` (rays), `Ground` (patches, ways), `Climbs` (climbs, leaps, drops), `Seats`; `Warren` bakes the navmesh beside the game |
| **The monkeys' minds** | Core `Life` (roles, natures, things, the visitor as they see one), `Monkey` (needs, weighing, choosing), `Monkey.Doings` (each act as a small state machine), `Troop` (families, room by rank, alarm, thefts) |
| **Their bodies** | Core `Macaque` (the model), `Rig`, `Stances`, `Pose`, `Footwork` (planted paws, gaits), `Body`, `Traveller` (along a way: walking, climbing, leaping, sliding) |
| Drawing them | `Den` (rails, lines, haunts), `Pelts` (one bone texture for all, levels of detail, fur shells, culling) |
| **The visitor** | `Temple` (walking, eyes), `Temple.Doings` (hands, food, wheels, offerings, pictures), `Temple.Pages`, `TempleHud`; Core `Satchel`, `Album` |
| Pilgrims | `Pilgrims` (drawing, steps), `Pilgrims.Rounds` (what each came for), Core `Walks` (ways for people); the figures and gestures are the bazaar's (`Kathmandu/Asan`), the steps on the stair `Acting.Stairs` |
| Sound | `TempleSound`, `sounds/temple` |

**A monkey's second.** Needs rise (hunger, curiosity, company, tiredness) and fear falls. When it is time to think, `Monkey.Weigh` scores every act by need, nature, rank and distance with a little chance, and the best begins unless what it is doing is still worth more. An act is an iterator in `Monkey.Doings`: go, arrive, do, leave. It asks `Ground.Route` for a way over paving, walls, roofs, rails and branches; `Traveller` follows it; `Body` poses 34 bones for whatever the body is doing, with springs for spine, head and tail, and `Footwork` plants the paws on what is really there. Fright interrupts anything and runs from one to the next (`Troop.Alarm`).

**The stair.** People's clips for the stair are made for its two kinds of steps and are advanced by the way covered, not by time, so that each sole stands still on its own tread.

**One geometry.** What `Forge` makes is what is drawn, what the visitor bumps into, what the navmesh is baked from and what a monkey's hand finds. Something new on the platform needs nothing more to be climbed and walked round.

## Looking at it without a screen

A debug build plays a script: `EVEREST_TEMPLE` is the folder for pictures, `EVEREST_TEMPLE_DO` the steps, parted by spaces (all in `Temple.Check.cs`):

```sh
dotnet build -p:CheckBazaar=true
EVEREST_TEMPLE=out EVEREST_TEMPLE_DO="troop:44 hour:16.5 at:31,0,1.2,90 wait:20 offer:6 shot:fed spy:Groom:1.2,.5,1,40 shot:groom" \
  xvfb-run godot --path . res://scenes/swayambhu.tscn
```

`spy:` looks at the first who does something, a monkey's `Aim` or a pilgrim's `Clip`, from beside; `crowd:120` lets the pilgrims live two minutes, says how smoothly they went and fails if they jump, walk through each other or get stuck. CI plays such a script on every pull request. With `--headless` and no `shot`, a climb of all 365 steps takes ten seconds. The hill and single monkeys can be looked at in `tools/swayambhu-lab.tscn`.

## Made by scripts

`godot/tools/swayambhu/paint.py` paints the stone, brick, bark, leaves and tiles; `macaque.py` models the macaque and writes `swayambhu/macaque.bin`. The same script makes the same bytes. The stupa's eyes are Boudhanath's painted ones, measured on photographs: **never restyle the eyes, the numeral between them or a mantra.**

## Licences

| What | From | Terms |
|---|---|---|
| Outlines, the stair's line | © OpenStreetMap contributors | ODbL |
| The valley's relief | Copernicus DEM | free with credit: © DLR e.V. 2010–2014 and © Airbus Defence and Space GmbH 2014–2018, provided under COPERNICUS by the European Union and ESA |
| Macaque, buildings, surfaces | made by the scripts and code here | the repository's |
| People | Microsoft Rocketbox | MIT |
| Sounds | [sounds/temple/CREDITS.md](../godot/sounds/temple/CREDITS.md) | ElevenLabs' free plan: **not for a commercial release** |

## Respect

Swayambhu is a living place of worship for Buddhists and Hindus. The level shows what every visitor sees from outside: no sanctum is entered, no deity's likeness is invented, no rite is staged for the player. Everybody goes round the stupa clockwise. Offerings are given, never taken from a shrine by the player. Nobody can hit a monkey.

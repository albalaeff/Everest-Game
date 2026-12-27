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
| Drawing them | `Den` (rails, lines, haunts), `Pelts` (one bone texture for all, levels of detail, fur shells and locks, culling), `Shades` (the soft dark where a body is near stone), `shaders/macaque*` |
| **The visitor** | `Temple` (walking, eyes), `Temple.Doings` (hands, food, wheels, offerings, pictures), `Temple.Pages`, `TempleHud`; Core `Satchel`, `Album` |
| Pilgrims | `Pilgrims` (drawing, steps), `Pilgrims.Rounds` (what each came for), Core `Walks` (ways for people); the figures and gestures are the bazaar's (`Kathmandu/Asan`), the steps on the stair `Acting.Stairs` |
| Sound | `TempleSound`, `sounds/temple` |

**A monkey's second.** Needs rise (hunger, curiosity, company, tiredness) and fear falls. When it is time to think, `Monkey.Weigh` scores every act by need, nature, rank and distance with a little chance, and the best begins unless what it is doing is still worth more. An act is an iterator in `Monkey.Doings`: go, arrive, do, leave. It asks `Ground.Route` for a way over paving, walls, roofs, rails and branches; `Traveller` follows it; `Body` poses 49 bones for whatever the body is doing, with springs for spine, head and tail and a face of lips, brow, lids and ears (a threat rounds the lips over the teeth, fear bares them), and `Footwork` plants the paws on what is really there. Fright interrupts anything and runs from one to the next (`Troop.Alarm`).

**The stair.** People's clips for the stair are made for its two kinds of steps and are advanced by the way covered, not by time, so that each sole stands still on its own tread.

**The flags make way.** Where a monkey hangs from a line (`Traveller.Grip`), Core `Partings` opens a gap: the flags beside it gather in folds and the line lies still in its hands (`shaders/boudha_flag.gdshader`, `guests`).

**One geometry.** What `Forge` makes is what is drawn, what the visitor bumps into, what the navmesh is baked from and what a monkey's hand finds. Something new on the platform needs nothing more to be climbed and walked round.

## Looking at it without a screen

A debug build plays a script: `EVEREST_TEMPLE` is the folder for pictures, `EVEREST_TEMPLE_DO` the steps, parted by spaces (all in `Temple.Check.cs`):

```sh
dotnet build -p:CheckBazaar=true
EVEREST_TEMPLE=out EVEREST_TEMPLE_DO="troop:44 hour:16.5 at:31,0,1.2,90 wait:20 offer:6 shot:fed spy:Groom:1.2,.5,1,40 shot:groom" \
  xvfb-run godot --path . res://scenes/swayambhu.tscn
```

`spy:` looks at the first who does something, a monkey's `Aim` or a pilgrim's `Clip`, from beside; `crowd:120` lets the pilgrims live two minutes, says how smoothly they went and fails if they jump, walk through each other or get stuck. CI plays such a script on every pull request. With `--headless` and no `shot`, a climb of all 365 steps takes ten seconds. The hill and single monkeys can be looked at in `tools/swayambhu-lab.tscn`, built with `-p:CheckBazaar=true`:

```
EVEREST_LAB=/tmp/lab EVEREST_LAB_DO="hour:11 monkeys:30:40 face:mum:Female:150,.02,.42:36 near:sit:Sit:-30,.08,.9:36 film:climb:Climb:140,.1,1.3:36:24:.033" godot --path godot res://tools/swayambhu-lab.tscn
```

`near`, `face` and `film` find the next one at an act, an aim or a role and look at it from a bearing (0 is its front), a height and a distance; a film adds how many pictures and the seconds between. `EVEREST_LAB_SHORN=1` leaves the fur off: ten times faster, and how a body moves shows better.

## Made by scripts

`godot/tools/swayambhu/paint.py` paints the stone, brick, bark, leaves and tiles; `macaque.py` sculpts the macaque and writes `swayambhu/macaque.hide` (four levels of skin and the longer locks) and `macaque_relief.png`; with `macaque_coats.py` it paints `macaque_coats.jpg`, six coats from an infant's to an old one's. The same script makes the same bytes. The stupa's eyes are Boudhanath's painted ones, measured on photographs: **never restyle the eyes, the numeral between them or a mantra.**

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

## Next steps

In the order in which they would add most:

1. **The statues of the stair**: the pairs of lions, elephants, horses, peacocks and garudas on the upper flights, the lions by the vajra, the three painted Buddhas at the foot. Modelled from photographs and shown to somebody who knows the iconography before they go in; until then their places stay empty rather than wrong.
2. **Monkeys and pilgrims**: today the monkeys rob, beg from and learn to trust the visitor only. Pilgrims with snack bags, grain thrown for the pigeons and taken by the monkeys, a keeper who shoos them off the table.
3. **The hill in the city**: the small hill seen from the streets is an older, shortened one. Give it this one's outline and stupa.
4. **The west side**: the pond monkeys swim in, the western steps, the hill of Manjushri with its flags.
5. **Rain**: the troop huddles under eaves, wet steps, umbrellas. The sky and the wet fur are already there.
6. **People's devotions** beyond walking, wheels, beads and joined hands: full prostrations on the boards, lamps lit, evening songs. They need the advice of someone who lives them.
7. **Memory**: each monkey's trust in the visitor kept from one visit to the next; infants that grow.
8. **A frame-time benchmark** of the plaza on real graphics cards, as the climb has (`docs/production.md`).

## Asset wish list

What code cannot make as well as the real thing. Nothing here stops the level from being played.

| Wanted | For | Stands in now |
|---|---|---|
| Field recordings of rhesus calls (CC0 or CC BY), recorded ambience of the plaza | the troop's voice; any commercial release | generated sounds, non-commercial |
| Scans or close photo sets, with permission, of the chaityas, Hariti's struts and toranas, the vajra's mandala drum, the stair's animals | relief and wear seen from a hand's breadth | built from plans and distant photographs |
| Slow-motion video of macaques climbing, leaping, wrestling, sliding | the finer shades of movement | gaits from published measurements |
| Close photographs of macaque fur, faces and hands, with a licence to ship them | skin and coat at a hand's breadth | painted by script after photographs that were only looked at |
| Trees of the Kathmandu hills (chilaune, katus, utis) with leaves for close view | the wood along the stair | one broadleaf in three sizes |
| Clothes: haku patasi, daura suruwal, monks' and nuns' robes, prayer beads | the pilgrims | the city's figures dressed for the hill |
| Painted walls and thangkas by a Newar or Tibetan painter | the monastery and the rest houses | plain walls |
| A recorded, licensed chant | the shrines at dawn and dusk | the city's generated one |

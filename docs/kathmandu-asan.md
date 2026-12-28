# Asan Tole

Asan is the square where six streets meet round the temple of Annapurna Ajima, and the market lane from it to Indra Chowk. It has its own houses, stalls, goods and crowd in [godot/src/Kathmandu/Asan](../godot/src/Kathmandu/Asan). Go there from the map (**M → Ason**) or on foot by the [old city walk](../godot/KATHMANDU.md). It is busiest between 06:00 and 10:00. **F8** moves the clock on by three hours.

## What it is built from

Checked on 23 December 2026. Photographs, maps and travel texts were used to look at, never copied into the game.

| Source | What it gave |
| --- | --- |
| [OpenStreetMap](https://www.openstreetmap.org/#map=19/27.70748/85.31226), © OpenStreetMap contributors, ODbL 1.0 | The outline of the square and its blocks, the six streets, the places of the temples |
| [Asan, Kathmandu](https://en.wikipedia.org/wiki/Asan,_Kathmandu) | The names of the six streets, the three temples, the fish stone, what is sold where |
| Wikimedia Commons: [Asan](https://commons.wikimedia.org/wiki/Category:Asan,_Kathmandu), [Annapurna temple](https://commons.wikimedia.org/wiki/Category:Annapurna_Temple,_Kathmandu), [Ganesh temple](https://commons.wikimedia.org/wiki/Category:Ganesha_Temple,_Asan,_Kathmandu), [Narayan temple](https://commons.wikimedia.org/wiki/Category:Narayan_Temple,_Asan,_Kathmandu) | Roof tiers, gilding, railings, lamps, brickwork, paving, awnings, wires, how goods are laid out, what people wear |
| [The Longest Way Home: Ason Chowk](https://www.thelongestwayhome.com) and [Lonely Planet: Annapurna Temple](https://www.lonelyplanet.com) | Visitors' descriptions of the square, the temple and its worshippers |
| [ECS Nepal](http://ecs.com.np), on old Kathmandu life in Asan | The trades of the lanes and the hours of the market |

The game's streets are compressed, so the square's own streets are turned to the directions in which the game's roads leave it. The shop names, prices, people and the insides of the shops are made up. The temple's inner room stays dark.

## The square

Metres from the centre, x east and z south ([Plan.cs](../godot/src/Kathmandu/Asan/Plan.cs)).

| Place | x, z | What is there |
| --- | --- | --- |
| Annapurna Ajima | 1.6, 9 | Three tiered roofs, gilded doorway, bells, butter lamps; people circle it, pray and leave offerings |
| Ganesh | −3.9, −5.1 | A small gilded shrine at the northwest corner |
| Narayan | 8.3, −3.1 | A small two-tiered shrine |
| Fish stone | −3.1, 1.1 | The railed stone of the legend in the paving |

The six lanes leave to the north, east, northeast, southeast, northwest and southwest. The southwest one is the market lane to Indra Chowk, and the east one leads to Ratna Park. Each is lined with Asan's own houses as far as you see from the square: Newar brick with carved windows, lime-washed fronts and concrete infill. The wall of the *VEGETABLE MARKET*, the parcel's doorway and the passage on the market lane stay clear.

Six files make the place, and `Pigeons` draws its birds. `Craft` merges every hand-modelled piece into one mesh per 14 m cell in three levels of detail. `Houses`, `Goods`, `Wares` and `Stalls` are the kits, and `Tole` sets everything out. Two shops can't fill one street corner: the bay that would has its roller down, and a side wall stops where it would cross a neighbour's open shop (`Plot.Open`).

`Wares` models each good once in three shapes: an orange with its pores and the star of its stalk, a tomato with its calyx, a marigold of ruffled petals, a cauliflower in its leaves. Each has three levels of detail, and `Wares.Lay` draws every heap in the square as multimeshes, about 21,600 pieces. A heap is built in layers, so pieces lie in the hollows of those below, and the ones a hand will take are pieces of their own. The signs and price cards are one picture, painted by [paint-asan-signs.mjs](../godot/tools/paint-asan-signs.mjs).

## The crowd

About 200 people at the busiest hour, on 298 marked spots.

- **Who.** 106 looks cut from 43 Rocketbox figures, for Asan, the other streets and the [stupa](kathmandu-crowds.md#round-the-stupa). In Asan: saris, kurtas with dupattas, Dhaka topis, school uniforms, suits, trekkers, and porters bent under a doko or a sack. Theirs hangs from a band over the brow (*namlo*), and both hands hold its rope beside the ears, also when they look round or make room. The clothes are made from each body when the city loads (`Wardrobe`). Where a sleeve ends and a hand begins is told by the pieces of the texture, because the two are often sewn into one in the mesh. Dyes differ from person to person, and two people with the same look are never put beside each other.
- **What they do.** Nobody just stands. Sellers build up their heaps, weigh or pack what was asked for, fold shawls, polish bowls, string marigolds, fry, steam and pour. Shoppers take a piece from the heap, look it over and put it in their bag, feel a cloth, sip tea, pray and leave a flower. Whoever sells, or sits over their tea, can also be [greeted](kathmandu-crowds.md#a-word-with-somebody).
- **How a hand finds its mark.** `Station` holds the contact points of every kind of counter, in metres from the feet. The stall sets its goods out by them and the gesture reaches for the same ones. A gesture is a `Script`: keys for the hands and eyes, and cues at which a piece is taken, dropped or put down (`Crowd.Hands`), so goods move only while a hand holds them. For each frame `Acting` finds the least bow, from the hips and the back, that lets both hands arrive.
- **Faces.** They are the figures' own heads, with their normal maps, whole up to 24 m away. The weights that tie a point to its bones are stored as bytes and must add up to exactly 255: when rounding lost one or two, mouths and brows slid up to a centimetre towards the feet. The eyelids blink in the shader.
- **Where they go.** Everyone walks to a spot and does something there, then goes on to the next or leaves by a lane. A half-metre grid (`Ways`) knows the walls, stalls and narrow places.
- **Making way.** How they share the ground with the player, squeeze past and get pushed is in [Kathmandu's crowds](kathmandu-crowds.md), and so is how they are drawn. Motorbikes, bicycles, a rickshaw and handcarts share the lanes (`Rides`). They slow down for people, sound the horn, and people step aside, those at a stall too. The player walks into them, not through them, and they go round a player who stays in their way. A cart that stands unloading is passed on its free side, by wheels as well.
- **The day.** The number of people follows the hour, the weather and shutdowns. Sellers come and go out of sight. Lamps on the poles and bulbs in the shops come on at dusk.

## The cart men

Three men pull flat two-wheeled carts, the *thelagada* of Kathmandu's narrow lanes and wholesale markets ([346 were left in 1998–99](https://list.jca.apc.org/public/sustran-discuss/1999-June/001090.html)). One brings vegetables, one fruit, and the third is Hari with [Mira's oranges](kathmandu-market-life.md). Each trip has a purpose, and [CartRound](../godot/src/Core/Kathmandu/CartRound.cs) keeps its order:

1. He pulls the load in from a lane, leaning into the shafts, and draws up along a stall that has run out.
2. He lowers the shafts until the cart rests on its props, and steps out from between them.
3. He walks round to the stall's side, lifts a crate off the deck, carries it over and stacks it there, up to three.
4. He wipes his brow with his hands on his hips, as [porters do after every load](https://myrepublica.nagariknetwork.com/news/a-working-life-the-tebahal-porter).
5. He takes the stall's empty crates back to the cart, backs in between the shafts, takes them up and pulls on to the next stall, or out of the market once he has called at four. He goes on looking for a stall that needs him all the way out.

- **The cart follows the man** (`Haulers`). He walks at the end of the shafts and the axle comes after him wherever its wheels point, so it cuts corners like a real one. The nose is as high as his palms hold it. Wheels turn by the ground they cover, each by its own share of a bend.
- **Every crate is one crate.** It goes from its place on the deck into his arms, to the stack by the stall, and is empty when the seller has unpacked it, which happens while nobody looks. Fruit goes to fruit stalls and vegetables to greengrocers.
- **Where they call** (`Stops`). When the city loads, every stall is tried for room for two stacks at one end and, a few steps off, for a stretch of lane where the whole cart can stand with people getting past. 24 stalls and Mira's have both.
- **Who comes first.** The stall nearest the player that needs something, unless he'd have to turn round for it.
- **Never idle under your eyes.** He can't vanish at the end of a lane while the player is near. He turns back then and serves on, Hari too, and once he is sold out he goes from stall to stall for the empties until the deck is full.
- **Gestures that happen once** (`Acting.Once`) end where the next one begins, with the crate in his arms or his hands empty, while everybody else's come round to their first pose. He settles into the first pose before he moves.
- The carts are modelled in `Handcart`, the crates in `Wares`.

## The pigeons

76 of them, in two flocks that feed where grain is thrown: by the fish stone and in front of the goddess's steps. The rules are in [Core/Kathmandu/Pigeons](../godot/src/Core/Kathmandu/Pigeons), which knows nothing of the engine, and [Pigeons.cs](../godot/src/Kathmandu/Asan/Pigeons.cs) draws them.

- **The bird** (`Anatomy`, `PigeonMesh`, `PigeonPose`). Close by, every feather of the wing and tail is its own piece on its own bone: ten primaries, eleven secondaries, twelve tail feathers and their coverts. A shut wing is a shield of overlapping feathers. The shader paints blue bars, chequers, dark and red birds, some splashed with white, and the neck's green and purple change with the light. Three levels of detail swap at 7 and 22 m.
- **On foot** (`Pigeon`). It steps from planted foot to planted foot, holds its head still in the world and then thrusts it forward. The bill goes to a real grain. In between it looks about, preens, courts and dozes.
- **Off the ground.** Slow feet are walked away from and close ones send a bird over to a free spot. A run puts the flock up, nearest first. Now and then all of them go up for no reason, wheel over the roofs and come back. Wingbeat, body angle and tail follow the speed and the braking, after measurements of pigeons taking off and landing ([Berg and Biewener, 2010](https://doi.org/10.1242/jeb.038109)).
- **The square they know** (`PigeonPlace`). When the city loads, a background task reads the drawn triangles: paving free to walk on, roof edges to sit on, and the open air between walls, awnings and wires. Move a stall and they go round it.
- **Evening and rain** send most of them to the roofs.

The step and the poses of all of them took about 0.5 ms a frame on a cloud processor. `PigeonTests` keeps them out of walls, their feet from sliding and the bill on the ground.

## The sounds

Over the market's recorded murmur you hear single people (`Cries`):

- **Sellers call their own goods in Nepali:** potatoes, greens, momo, marigold garlands and cloth. The call comes from a stall that sells them, in a man's or a woman's voice to match, and whoever stands puts a hand to the mouth. The same words don't come back within 24 seconds.
- **A shrine bell** rings when somebody arrives to pray or to leave an offering. Bicycles and the rickshaw ring where motorbikes sound the horn.
- **Hot oil** sizzles at the nearest frying pan, and pigeons clap up when feet come too close.

All of it is quieter from inside a shop or the car, and the calls thin out with the crowd in the evening. The clips were generated with ElevenLabs for non-commercial use: [CREDITS.md](../godot/sounds/city/CREDITS.md).

## How it is drawn

The crowd is drawn as one multimesh per look and level of detail, with the poses in a texture, so it costs few draw calls. The poses kept in memory besides take 17 MB. The step of the whole crowd took 0.3 to 0.5 ms a frame on a cloud processor. No frame time has been measured on a graphics card yet.

## Looking at it

`tools/bazaar-lab.tscn` is Asan without the rest of the city, for a close look at people, hands and goods in about a minute. Build with `-p:CheckBazaar=true`, give an output folder in `EVEREST_LAB` and the steps in `EVEREST_LAB_DO`:

- `act:Choose:0:40,1.1,2.4:9:6` stages the first customer who chooses, seen from 40° off their front at 1.1 m height and 2.4 m away, in 6 pictures over 9 seconds. Any `Clip` will do.
- `faces:0:0` lines up six looks from the first, at level of detail 0, over the figures they were cut from.
- `walk:3:90,.9,3:4` follows the fourth woman on her way in 4 pictures, and `shot:name:x,y,z:yaw,pitch:fov` looks from anywhere.
- `cart:park:0:Park:60,.7,3.8,.6,1.2:2.2:4` waits until the first cart man parks, then takes 4 pictures over 2.2 seconds from 60° off the cart's nose, looking .7 m up from 3.8 m away and .6 m above that, at a point 1.2 m ahead of the axle. Any `CartStep` will do, `porter` in place of `cart` goes along with the man, and `tripod` stands still and turns after him, for films. `round:0:120` prints what he does in two minutes, `hari:near` sends Hari to Mira's place and `bays` lists where the carts call.
- `measure` prints every gesture whose hand misses its mark by more than 4 mm. `watch:60` counts what an eye would catch in a minute, a crate that jumps out of somebody's arms (`crate flung`) included. Both run with `--headless` too.

`City.BazaarCheck.cs` takes pictures and watches the crowd. Run it on a hosted machine, not on somebody's computer.

```sh
EVEREST_KTM_BAZAAR=/tmp/asan EVEREST_KTM_HOUR=8.7 EVEREST_KTM_WARM=100 \
EVEREST_KTM_SHOTS="square:-6,1.7,-1:215,3:70 east:-2,1.65,2:268,1" \
godot --path godot --fixed-fps 60 res://scenes/kathmandu.tscn -- --quality=high --windowed
```

- A shot is `name:x,height,z:yaw,pitch[:field of view]` in the square's metres. Yaw 0 looks north, 90 west.
- `name:@Climb:side,up,ahead:field of view[:seconds]` waits for a pigeon that has been climbing for so long and looks at it from there, in metres from the bird. Any word of `Doing` will do.
- `EVEREST_KTM_PARADE` lines looks or clips up for a close look at clothes and hands.
- `EVEREST_KTM_WATCH=60` counts what an eye would catch in a minute: headings that twitch, people held up, feet off the ground, bodies in bodies or in vehicles. It prints the counts and a map of the free ground. It runs with `--headless` too.
- With the software renderer under `xvfb` the game does not exit by itself. Stop it once it prints `BAZAAR done`.

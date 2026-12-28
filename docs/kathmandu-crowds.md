# Kathmandu's crowds

[Asan's people](kathmandu-asan.md#the-crowd) · [Everyday life](kathmandu-life.md) · [Animation inventory](kathmandu-animation.md) · [Traffic](kathmandu-traffic.md) · [Player controls](../godot/KATHMANDU.md)

The player and the people of the city share the ground they walk on. People see the player come, make the room they have, and feel it when somebody pushes past. The rules are plain C# without the engine ([Core/Kathmandu/Crowds](../godot/src/Core/Kathmandu/Crowds)), so a walk through a crowd runs in a test in milliseconds. Asan's 200 people, the 300 who come to the Boudhanath Stupa and the 670 of the other streets follow the same ones.

## Walking through people

The keys, the camera and the pace of a free walk are as they were. What comes of holding a key depends on who stands there:

| What happens | When | What it looks like |
| --- | --- | --- |
| **Nothing** | There are 60 cm or more between two people | The player walks through as if alone. |
| **Brush** | A shoulder or an elbow just touches | The near shoulder goes back a little, the elbow comes in, and whoever was touched sways. Nobody stops. |
| **Squeeze** | The player keeps walking towards a gap of 33 to 60 cm, or one that the people beside it can make that wide | The torso turns by up to 79° while the feet go on in short steps and the eyes stay on the way. The shoulder on the open side leads with its arm, the other arm lies close. The pace falls to 0.9 m/s at the least. |
| **Push** | The player runs into somebody, or presses on for a quarter of a second | One firm step with a forearm up. They are moved by one short step, 27 cm at a walk and 40 cm from a run, catch themselves, and turn to look. |
| **Blocked** | Nobody there has room | The player stands against them, a forearm half raised, and can turn, wait or back out. |

- **The player stays in charge.** The rules only ever take speed away. They don't steer to a gap, pull through it or carry on when the key is let go: the player stands within 3 cm, still sideways if there is no room to square up, and back is back out, the same shoulder last.
- **Bodies are solid.** Seen from above everybody is a rounded bar, as wide as their shoulders and as deep as their chest, a basket or a sack on the back included. Nobody gets nearer than 8 mm to anybody. A gap that closes stops the player; the collision shape follows the shoulders and is never made thinner than the body.
- **One reaction at a time.** After a shove somebody doesn't react again for 2 to 2.6 s, after a brush for about 2 s, and nobody is ever more than half a metre from their place. They walk back when the player is well past.

## Who makes room, and how

They give what costs least first: the shoulders, then the weight on the other leg, then half a step. Each looks first whether the wall, the stall or the next person behind leaves room for it. Where one side has none, the other makes up for it.

| Busy with | What they give |
| --- | --- |
| Walking | See below |
| Standing about, talking | All of it: shoulders by up to 49°, 7 cm in the hips, a step of 30 cm at most |
| Looking at goods, both hands at something | Shoulders by up to 32°, 5 cm, a small shuffle; a whole step only when shoved |
| A hand on the prayer wheels | A small turn. They lean in to the wall and finish the stroke |
| Selling, sitting, working | Next to nothing |

Men mostly turn their chest to whoever squeezes past and women their back, as was counted at a crossing in London ([Collett and Marsh, 1974](https://philpapers.org/rec/COLPOP-2)).

**Somebody who comes the other way** ([Press.Oncoming](../godot/src/Core/Kathmandu/Crowds/Press.Oncoming.cs)) looks 1.9 s ahead, 7.4 m at most. They keep left, as the traffic does, unless they are well over on the other side or somebody stands in the way there, and stay with that side. They are out of the way half a second before the two meet, at 0.42 m/s sideways and with slightly shorter steps. Where it is too tight they slow down so that the two meet at a wider place, such as the mouth of an alley, or wait there. Whoever stands about notices the player from 3.4 m, and from behind only at arm's length.

People also keep out of each other's way: round whoever stands on the pavement, whoever comes over the zebra crossing or waits at the kerb. Whoever stops to look at a window or to talk does so by the wall, not in the middle.

## Round the stupa

Up to 300 people are at the [Boudhanath Stupa](kathmandu-boudhanath.md), and each of them came for something ([Kora](../godot/src/Core/Kathmandu/Crowds/Kora.cs), which knows nothing of the engine).

| Hour | On the square | Who comes most |
| --- | --- | --- |
| 5:30 to 8:30 | 300 | The devout, elders, monks and nuns |
| 10:30 to 15:00 | 160 | Visitors from abroad, neighbours |
| 17:00 to 19:00 | 300 | Everybody; from half past three till after five also children on their way home |
| After 22:00 | 10 | A few of the devout |

Rain keeps nearly half of them away.

- **The walk round** goes clockwise, with the stupa on the right, each at their own pace from 0.6 to 1.25 m/s. Half of them came with somebody: two walk side by side, three or four in a loose bunch, and they slow down or wait for whoever falls back. Some pray on their way, with beads or a prayer wheel of their own. Some of those alone go close along the wall, a hand on its wheels.
- **The stops** are beside the path and never across it: a niche of the wheel wall, the great wheel, the butter lamps, the shrine, the figurines, a table or a window of the shops, a bench, a picture of the stupa. A company finds a place where nobody has to walk through it and stands in a ring; one speaks and the others look at them, and then it is another's turn.
- **What is begun is finished.** Somebody with a taper in a lamp or a palm on a wheel looks round when the player squeezes by, but ends the stroke first. After a stop they go on round, and after as many rounds as they meant to walk they leave.
- **Coming and going.** They come in by the four lanes from 88 m away. Nobody appears or vanishes where the player can see it.
- **Making way for each other** ([Kora.Walk](../godot/src/Core/Kathmandu/Crowds/Kora.Walk.cs)). Everybody looks ahead along a few ways to go and takes the one that costs least: off the others, not far from their own track, not to and fro.

## Figures

Nobody slides, and nobody snaps into a pose.

- **Feet.** [Footing](../godot/src/Core/Kathmandu/Crowds/Footing.cs) keeps each shoe where it was put down until the body has gone far enough, then lifts and places it. A turn on the spot, half a step aside and the step after a shove are all made this way. A walk is played by the distance covered, and a shoe is never set down on somebody else's.
- **From one thing to the next.** The nearest people are posed on the spot by [Live](../godot/src/Kathmandu/Crowds/Live.cs): starting, stopping and changing what they do are blended over the feet that stand. What the contact does comes on top: the shoulders against the hips, the lean, the elbows, the eyes before the head before the chest.
- **Arms** ([Elbow](../godot/src/Kathmandu/Crowds/Elbow.cs)) lie on what each person wears, measured on their own clothes, and bend round whoever is next to them. The player's own arms do the same.
- **Small things** go on by themselves, each with its own clock: a glance at a window or at whoever speaks, a hand at the bag strap or the shawl, folded arms, the weight on the other leg.
- **Clothes.** 106 looks from 43 figures, made by Asan's [Wardrobe](kathmandu-asan.md#the-crowd). Besides Asan's saris, kurtas and school uniforms there are Tibetan dresses with the striped apron, the robes of monks and nuns, topis and felt hats, down jackets, knitted caps and shawls, and visitors with a daypack. Who wears what goes by where they are and what they do there. Sizes differ by a few centimetres, dyes and skin from person to person, and two who look alike aren't put next to each other.
- **A skirt** hangs from the hips and the knees and not from the shins: it falls straight in front of a bent leg, follows a heel only part of the way, and sinks into the lap of whoever sits down.

| Distance | How they are drawn |
| --- | --- |
| Up to 8.5 m | Posed live, eyes and fingers too |
| Up to 24 m | The poses of a texture, whole faces, a simpler mesh |
| Up to 114 m | The poses of a texture, simple mesh. Beyond 65 m the streets' people walk their way without collisions, so nobody appears or stops at the edge |

The distances grow with a narrower field of view.

## Files

| File | What it does |
| --- | --- |
| Core/…/Crowds: `Press`, `Press.People`, `Press.Oncoming` | The gap ahead, the player's shoulders and pace, who gives what, brush, push and blocked |
| `Passer`, `Body`, `Footing` | One of the people near the player; the bar seen from above; where the feet go |
| src/Kathmandu/Crowds: `Passage` | The rules at the engine's walls: the capsule, the slide along a wall, `IThrong` for whoever has people to offer |
| `Figure`, `Troupe`, `Live`, `Elbow` | Somebody to draw, everybody drawn, the near ones posed |
| `Traveller.Crowd` | The player's own body: short sideways steps, leading shoulder, forearm |
| `Asan/Crowd.Near`, `StreetLife.People`, `StreetLife.Round` | Asan and the streets |
| Core/…/Crowds: `Kora`, `Kora.Stops`, `Kora.Walk` | The people at the stupa: who comes when, where they stop, how they walk |
| `Visitors`, `Visitors.Manner`, `Handful` | How they look: clothes, gestures, what is in their hands |
| `Asan/Looks`, `Asan/Wardrobe`, `.Cut`, `.Worn`, `.Trims` | The looks; cloth cut from the body, draped over what is worn, hats and packs |

A new crowd implements `IThrong`: it says who is near and what each is busy with, adds `Off` and the turn to where it draws them, and lets `Press.Past` have a say in every step near the player.

## Checks

- **Tests:** `dotnet test tests --filter Crowds` walks the player through gaps, groups, walls and oncoming people, with keys in and positions out.
- **In the city:** six cases played with the keys, and people watched for jumps, spins, jerks, walls, each other and look-alikes. Hosted CI runs the first line on every pull request.

  ```sh
  EVEREST_KTM_HOUR=10 EVEREST_KTM_CROWD=20,cases,road,stupa godot --headless --fixed-fps 60 --path . res://scenes/kathmandu.tscn   # KTM CROWD PASS
  EVEREST_KTM_CROWD="0,cases:gap-left+dense" EVEREST_KTM_BAZAAR=/tmp/film …   # a picture every 1/20 s; EVEREST_KTM_VIEW=own or out films through the game's own camera
  ```

  Cases: `sparse`, `gap` (each shoulder from both sides), `back`, `dense`, `wall`, `busy`. Places: `thamel`, `road`, `durbar`, `stupa`, `hall`.
- **Close up:** the lab (build with `-p:CheckBazaar=true`) puts a few people on an empty floor and starts in seconds. `tell` measures how far limbs reach into each other. [CrowdLab](../godot/tools/CrowdLab.cs) lists its steps.

  ```sh
  EVEREST_LAB=/tmp/lab EVEREST_LAB_DO="man:m013w:-.45,0:180 man:f003k:.45,0:0 you:0,2.4:0 film:gap:W2:3:side" godot res://tools/crowd-lab.tscn
  ```

| Performance | Checked how |
| --- | --- |
| Squeeze, both shoulders, both ways | Case `gap`: 1.0 to 1.2 s at 1.4 m/s with the shoulders turned 62 to 70°, 8 mm between them. Films frame by frame. Lab: no limb in another in five of six arrangements, 10 mm of a sleeve in one |
| Stop and back out in the gap | Case `back`: stands within 35 mm, 4.7 m back after 2 s |
| Run into a group | Case `dense`: from 5.6 to about 1 m/s on contact, 5 to 8 of 16 react, nobody moved more than 45 cm. In the lab a thigh or a forearm goes up to 7 cm into another for a moment |
| Somebody by a wall | Case `wall`: the player stops 35 cm before them, who stay out of the wall, and backs away |
| Sparse and busy streets | Case `sparse`: 2.50 of 2.55 m/s kept past three walkers and two who stand. Case `busy`: 25 m across Asan in 10 s without a stop |

## Limits

- Bicycles and motorbikes in Asan don't feel the player's shoulders, only their own brakes.
- The outside camera goes through people behind the player.
- Whoever walks up behind the player only notices late.
- No frame time has been measured on a real graphics card.

## Sources

- Shoulders start to turn where a gap is narrower than about 1.3 shoulder widths between walls ([Warren and Whang, 1987, as summed up here](https://pmc.ncbi.nlm.nih.gov/articles/PMC3298356)), and 1.7 between people ([Hackney and others, 2015, cited here](https://pmc.ncbi.nlm.nih.gov/articles/PMC6904335/)). The game starts at 1.1, so that the player isn't sideways all day.

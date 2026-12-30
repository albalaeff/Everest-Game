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
- **Bodies are solid.** Seen from above everybody is a rounded bar, as wide as their shoulders and as deep as their chest. Whatever they carry is part of it: a sack, a basket or a daypack behind, a porter's bent head in front. How far those reach is measured from the finished figure (`Look.Room`). Nobody gets nearer than 8 mm to anybody. A gap that closes stops the player; the collision shape follows the shoulders and is never made thinner than the body.
- **Behind something slower.** A cart, a cow or a car that goes on ahead is followed at its pace, 5 cm off. Whatever stands is as hard as a wall.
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

**Somebody who comes the other way** ([Press.Oncoming](../godot/src/Core/Kathmandu/Crowds/Press.Oncoming.cs)) looks 1.9 s ahead, 7.4 m at most. They keep left, as the traffic does, unless they are well over on the other side or somebody stands in the way there, and stay with that side. They are out of the way half a second before the two meet, at 0.42 m/s sideways and with slightly shorter steps. Whoever stands about notices the player from 3.4 m, and from behind only at arm's length.

**In an alley** too narrow for both they look for a wider place along the way they walk: a doorway, or the ground before the narrow part begins. They stop there with their back to the wall, let the player by, and then step out again to where they walked before. They choose once and stay with it, so nobody dodges to and fro.

**The dog** Rudi goes with the player and has no body of his own in the engine. Whoever comes his way steps round him on the side away from the player (`Press.Dog`). Where there is no room for that they stop before him, and he gets up and goes. When the player squeezes between two people, he looks for his own way round them.

People also keep out of each other's way: round whoever stands on the pavement, whoever comes over the zebra crossing or waits at the kerb, and round a dog that lies in their way, also while they make room for the player. Whoever stops to look at a window or to talk does so by the wall, not in the middle.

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
- **Making way for each other** ([Kora.Walk](../godot/src/Core/Kathmandu/Crowds/Kora.Walk.cs)). Everybody looks ahead along a few ways to go and takes the one that costs least: off the others, not far from their own track, not to and fro. Two who stand together count as one, so nobody tries to get through between them. A table, a rack, a bench or a hut is kept 30 cm away from.

## A word with somebody

Not everybody has something to say. Those who do are people who wait somewhere in the streets, about half of those who have stopped by themselves at the stupa, the old people on its benches, visitors, whoever keeps a shop, and in Asan whoever sells or sits over their tea.

1. The player comes within 2.4 m and looks at them, with nobody and nothing in between. **They look up.**
2. After a third of a second the prompt comes: **E   Say hello**.
3. They turn, no further than they have to, put their palms together or nod, and say a word aloud. Half a second later the line stands at the bottom of the screen, with their name.
4. After six and a half seconds, or as soon as the player walks away, they go back to what they were at: the same place, the same figurine, the same bench.

**In Asan** ([Crowd.Talk](../godot/src/Kathmandu/Asan/Crowd.Talk.cs)) one talks over the goods, so the prompt comes from a little further off. Sellers with free hands greet with them and talk along. Those with goods in their hands put them down first. Whoever fries, polishes or strings flowers goes on with it, and only their eyes come up.

Nobody in the middle of a prayer, a purchase or a talk can be asked, and nobody through somebody else's shoulder ([Greeting](../godot/src/Kathmandu/Crowds/Greeting.cs)). It is one at a time: while an answer can still be read, the prompt doesn't come for the next one, unless the player turns to them. What they say goes with who they are, where they stand and the hour ([Tales](../godot/src/Core/Kathmandu/Crowds/Tales.cs)), and in a shop or at a stall with what it sells ([Patter](../godot/src/Core/Kathmandu/Crowds/Patter.cs)). Asked again, they say something else. A crowd whose people can be talked to implements `IHosts`.

**Aloud** they say 42 short words in seven voices, in Nepali or, if they are visitors, in English ([Remarks](../godot/src/Core/Kathmandu/Crowds/Remarks.cs), [recordings](../godot/sounds/city/CREDITS.md#words-in-the-crowd)). Besides a greeting they answer a shove, a brush, or having made room, but not each time: nobody says anything twice in a row, no two speak at once, and monks are never cross. From 1.4 m a word is 6 to 14 dB louder than the street. A few steps on it is lost.

### Faces and hands at conversation distance

[Viseme](../godot/src/Core/Kathmandu/Crowds/Viseme.cs) follows the playback position of each short recording. The five [Asan calls](../godot/src/Core/Kathmandu/Crowds/MarketVisemes.cs) have longer tracks. Each cue marks a mouth shape or a rest in source milliseconds. Consonant positions between measured peaks are estimates. On a silent test driver, simulated time and pitch advance the track. A recorded pause keeps the lips at rest. After the greeting, the full reply exists only in writing. Its visible timing comes from letters and punctuation. Unscripted group exchanges use short, quiet syllables.

The speaker looks towards a named landmark before raising the nearer hand. When the destination is behind the speaker, the hand stays down. The other person can nod, look away and shift their weight during the pause between turns. Hands that hold beads, a wheel or goods keep their existing task. At a counter a seller may nod, lift one hand or join both palms.

The nearest 24 live poses share one texture. Three extra texels per pose carry mouth, expression and gaze controls. In the head mesh, six four-bit weights occupy the unused tint RGB bytes. Eye and lower lid weights use the fractional part of the part number. The source skeleton supplies these weights before facial joints are merged for batching. Hair tint, garment data and the skinning indices remain separate.

### Vendor gestures

A seller keeps a preferred hand, pace, head tilt and response to customers. Each has four or five takes from a sweep across the display, an edge-on beat, indicating a detail, a small inward invitation, a downward settling motion and showing a width. The last two choices sit out the next draw. Idle time has a separate sequence. The shop retains the seller’s place in the conversation sequence when the street streams back in.

In a walk-in shop, approach the counter and pause. The keeper acknowledges one arrival, lets the customer browse and releases the pose on departure. At Boudha ask a keeper twice with E. Follow the glance towards the display and the return of the hand. In Asan try a free seller and someone busy with a pan or string. Busy hands finish their task, with the response visible in the face. Mira uses her right hand to quote a price, leaving the fruit and the scale to her left.

The conversation workflow records `shop+inside`, `stall` and `work` on Windows. It samples the palm normal after live corrections and checks the staged sales frames on each build. In the replay look for a short, readable accent, relaxed fingers on return and room between the forearm and the counter. Check interrupted turns and verify that only the actor who was addressed responds.

## Who keeps the shops

Every small shop whose goods are set out ([the shops](kathmandu-goods.md#the-small-shops-under-the-houses)) has somebody in it, if there is room to stand. [ShopFront.gd](../godot/src/Kathmandu/ShopFront.gd) looks for the place among the goods it has just laid out (`_tend`): behind the counter where both hands can lie on it, behind a lower one with their hands at their sides, or beside the goods. [Keepers](../godot/src/Kathmandu/Crowds/Keepers.cs) puts them there, dressed for the trade, and the same one every time. They come and go with the shop's hours. They look round their goods, watch whoever stops at the window, and ask the player in now and then. In the evening the shop's lamp hangs before them, so that their face is lit.

## Figures

Nobody slides, and nobody snaps into a pose.

- **Feet.** [Footing](../godot/src/Core/Kathmandu/Crowds/Footing.cs) keeps each shoe where it was put down until the body has gone far enough, then lifts and places it. A turn on the spot, half a step aside and the step after a shove are all made this way. A walk is played by the distance covered, and a shoe is never set down on somebody else's.
- **From one thing to the next.** The nearest people are posed on the spot by [Live](../godot/src/Kathmandu/Crowds/Live.cs): starting, stopping and changing what they do are blended over the feet that stand. What the contact does comes on top: the shoulders against the hips, the lean, the elbows, the eyes before the head before the chest.
- **Arms** ([Elbow](../godot/src/Kathmandu/Crowds/Elbow.cs)) lie on what each person wears, measured on their own clothes, and bend round whoever is next to them. The player's own arms do the same.
- **Small things** go on by themselves, each with its own clock: a glance at a window or at whoever speaks, a hand at the bag strap or the shawl, the weight on the other leg.
- **Clothes.** 106 looks from 43 figures, made by Asan's [Wardrobe](kathmandu-asan.md#the-crowd). Besides Asan's saris, kurtas and school uniforms there are Tibetan dresses with the striped apron, the robes of monks and nuns, topis and felt hats, down jackets, knitted caps and shawls, and visitors with a daypack. A hem lies close to what is under it and gives way only where that would look through. A wool shawl goes round both arms, one end thrown back over the shoulder. Who wears what goes by where they are and what they do there. Sizes differ by a few centimetres, dyes and skin from person to person, and two who look alike aren't put next to each other.
- **A skirt** hangs from the hips and the knees and not from the shins: it falls straight in front of a bent leg, follows a heel only part of the way, and sinks into the lap of whoever sits down and lies flat on the bench under them. Its front and its back keep to their own sides, of a stride as of a lap, or the one would look through the other. For the same reason a striped apron isn't a second sheet: it takes the place of the skirt's front.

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
| `Greeting`, `Sight`, `IHosts`, `Asan/Crowd.Talk`; Core/…/Crowds: `Tales`, `Patter`, `Kora.Talk` | A word with somebody: who can be asked, what they say, how they go back to what they did |
| Core/…/Crowds: `Remarks`; `Mouths` | What is said aloud, by whom and when; the voice from where the mouth is |
| `Keepers`, `Valley.Fronts` (`Till`), `ShopFront.gd` (`keeper`) | Who keeps the small shops, and where they stand |
| Core/…/Crowds: `Kora`, `Kora.Stops`, `Kora.Walk` | The people at the stupa: who comes when, where they stop, how they walk |
| `Visitors`, `Visitors.Manner`, `Handful` | How they look: clothes, gestures, what is in their hands |
| `Asan/Looks`, `Asan/Wardrobe`, `.Cut`, `.Worn`, `.Trims` | The looks; cloth cut from the body, draped over what is worn, hats and packs |

A new crowd implements `IThrong`: it says who is near and what each is busy with, adds `Off` and the turn to where it draws them, and lets `Press.Past` have a say in every step near the player.

## Checks

- **Tests:** `dotnet test tests --filter Crowds` walks the player through gaps, groups, walls and oncoming people, with keys in and positions out.
- **In the city:** cases played with the keys, and people watched for jumps, spins, jerks, walls, each other and look-alikes. Hosted CI runs the first line on every pull request.

  ```sh
  EVEREST_KTM_HOUR=10 EVEREST_KTM_CROWD=20,cases,talk,road,stupa godot --headless --fixed-fps 60 --path . res://scenes/kathmandu.tscn   # KTM CROWD PASS
  EVEREST_KTM_CROWD="0,cases:gap-left+dense" EVEREST_KTM_BAZAAR=/tmp/film …   # a picture every 1/20 s; EVEREST_KTM_VIEW=own or out films through the game's own camera
  ```

  Cases: `sparse`, `gap` (each shoulder from both sides), `back`, `dense`, `wall`, `alleys` (room for two, room for one and a half, room for one with a doorway), `dog`, `cart`, `busy`. Places: `thamel`, `road`, `durbar`, `stupa`, `hall`. `EVEREST_KTM_EVERY=1` films every tick, `EVEREST_KTM_TRACE=1` prints where everybody was.
- **A word:** `EVEREST_KTM_CROWD=0,talk` greets one who waits in the street, one who stands and one who sits at the stupa, a visitor, somebody behind a counter, and in Asan a seller with free hands, one at work and one over their tea, and sees that they look up first, turn, speak, and are back at the same thing afterwards to the millimetre ([City.TalkCheck.cs](../godot/src/Kathmandu/City.TalkCheck.cs)). `0,talk:shop` does one of them (`street`, `stands`, `sits`, `guest`, `shop`, `stall`, `work`, `tea`), and `asan` goes up to everybody who sells there: all 98 can be asked, at eight and ten in the morning and at five.
- **Shops:** `tools/check-shop-fronts.gd` sees that nobody stands in the goods.
- **Close up:** the lab (build with `-p:CheckBazaar=true`) puts a few people on an empty floor and starts in seconds. `tell` measures how far limbs reach into each other. A look is cut and dyed there as in the city. [CrowdLab](../godot/tools/CrowdLab.cs) lists its steps.

  ```sh
  EVEREST_LAB=/tmp/lab EVEREST_LAB_DO="man:m013w:-.45,0:180 man:f003k:.45,0:0 you:0,2.4:0 film:gap:W2:3:side" godot res://tools/crowd-lab.tscn
  ```

| Performance | Checked how |
| --- | --- |
| Squeeze, both shoulders, both ways | Case `gap`: 1.0 to 1.2 s at 1.4 m/s with the shoulders turned 62 to 70°, 8 mm between them. Films frame by frame. Lab: no limb in another in five of six arrangements, 10 mm of a sleeve in one |
| Stop and back out in the gap | Case `back`: stands within 35 mm, 4.7 m back after 2 s |
| Run into a group | Case `dense`: from 5.6 to about 1 m/s on contact, 5 to 8 of 16 react, nobody moved more than 45 cm. In the lab a thigh or a forearm goes up to 7 cm into another for a moment |
| Somebody by a wall | Case `wall`: the player stops 35 cm before them, who stay out of the wall, and backs away |
| Somebody comes the other way in an alley | Case `alleys`: the player goes on at 2.4 to 2.5 m/s, nobody stops them and nobody dodges twice. The other gives up to half a metre and walks on |
| The dog | Case `dog`: passers-by keep 4 cm or more from him, half a metre out of their way. After a gap he can't get through he is back at the player's side |
| Behind a cart | Case `cart`: eases from 2.55 to its 1.20 m/s in half a second and keeps that pace in every tick. One that edges the player aside in passing doesn't take them along |
| Sparse and busy streets | Case `sparse`: 2.50 of 2.55 m/s kept past three walkers and two who stand. Case `busy`: 25 m across Asan in 10 s without a stop |

The [conversation review](../.github/workflows/conversation-review.yml) runs `0,talk:stands+shop+company+guide` on Windows. Compare the first-person frames with the per-speaker readings for jaw, lids, hands and direction. The GIFs show one second of game time per second at ten samples per second. The fixed-step capture uses a silent audio driver and cannot measure a hardware frame rate or speaker latency.

## Limits

- Asan's motorbike, bicycle and rickshaw are solid and stop for the player, and after a moment find a way round. A shoulder doesn't move them.
- The outside camera goes through people behind the player.
- Whoever walks up behind the player only notices late.
- No frame time has been measured on a real graphics card.

## Sources

- Shoulders start to turn where a gap is narrower than about 1.3 shoulder widths between walls ([Warren and Whang, 1987, as summed up here](https://pmc.ncbi.nlm.nih.gov/articles/PMC3298356)), and 1.7 between people ([Hackney and others, 2015, cited here](https://pmc.ncbi.nlm.nih.gov/articles/PMC6904335/)). The game starts at 1.1, so that the player isn't sideways all day.

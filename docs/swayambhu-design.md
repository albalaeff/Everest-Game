# Swayambhu: design

A first-person walk up the Monkey Temple, one day from dawn to dusk. The facts behind it: [the research brief](swayambhu-research.md).

## Why Godot, and why inside this game

Godot 4.8 with C#. The Everest game already runs on it, with its sky, weather, people, sounds, settings and Windows builds, and its Kathmandu is one menu entry away. Swayambhu is a **level of its own** (`scenes/swayambhu.tscn`), because the real hill does not fit the shortened city: 365 steps and 60 m of height against 8.5 m there. Alone it also leaves the frame's budget to the monkeys. You reach it from the main menu's places, and from the foot of Swayambhu's stair in the city.

## The visit

You arrive at the foot of the eastern stair at first light, with sunglasses on your head, a water bottle, a camera and a bag of peanuts. There is no timer and no score to beat; a **pilgrim's notebook** fills as you go.

| You can | What it does |
|---|---|
| Climb the 365 steps | Breath and bells set the pace. Rest places have views and monkeys. |
| Turn prayer wheels | Clockwise, one after the other along the walk round the stupa. |
| Collect offerings | Marigolds, rice, butter lamps from the stalls; leave them at a shrine for the notebook. |
| Take photos (camera up) | The notebook knows what is in the frame: a slide, a mother with her baby, a grooming pair, the eyes at sunset. |
| Offer food | Hold out a peanut. Who dares to come depends on rank, boldness and how still you are. |
| Get robbed | Glasses, bottle, food or a shiny offering. Chase, and the thief climbs. Hold out food, wait, and it may trade. |

Five seconds are one minute of the day, as in the city: the valley fills with mist at dawn, burns clear by ten, turns gold at five; lamps are lit at dusk.

## The monkeys

**Each monkey** has a role (alpha, beta male, matriarch, mother with infant, female, juvenile, loner), a rank, a family, four traits (bold, playful, greedy, sociable: 0–1) and four needs that rise with time and fall by acting: *hunger, curiosity, fear, company*.

**Deciding** (utility AI). Every 0.3–0.8 s a monkey scores its possible acts, need × trait × chance (distance, rank, who holds the place) and takes the best, with a bonus for what it is already doing, so that it does not dither. The act then runs as a small state machine: *go, arrive, do, leave*. A threat interrupts anything.

| Act | When | What you see |
|---|---|---|
| Rest, sun, look out | content | sits on a rail, the vajra or the dome; dozes; scratches |
| Groom, be groomed | company | parts the fur, picks, eats; partners swap |
| Forage, take an offering | hunger | picks from the paving; snatches from a shrine and eats up high |
| Play-fight, chase, slide, hang from flags | playful, young | wrestling, tag round a chaitya, a run at the handrail |
| Displace, threaten, chase a rival | rank | stare, open mouth, lunge; the other grins and goes |
| Beg, steal, barter | greedy, bold | sits before you, palm out; circles behind you; keeps the loot in sight |
| Flee, scream, mob | fear | up the nearest wall; the alarm passes on |

**Your part.** Speed, distance, gaze, food in hand and noise feed *fear* and *curiosity*. A steady stare at an adult male brings a threat; look away and it ends. Running at one monkey scatters those round it; stamping (a loud noise) scatters more, and the bold come back first.

**The troop** moves as one: a loose pull towards the family and the leader's next place, a push away from anyone of higher rank inside their space (2.5 m round the alpha, none between mother and child). Panic spreads by sight and by scream, weaker with each step, and dies out in seconds.

**Moving.** Godot's navigation mesh covers the ground, roofs and tiers. Links between its parts are found from the geometry: *climb* (walls, trunks, the dome), *leap* (up to 3.5 m across), *drop*, *slide* (handrails), *walk along* (rails, wall tops), *hang* (flag lines). Paths are smoothed into curves with each monkey's own drift.

**The body** is posed in code, not played back: 34 bones, a foot planner that plants each hand and foot on the real surface, walk and gallop taken from measured gaits, springs for spine, head and tail, and blends between all of them. Seeds change size, colour, stride and timing, so that no two match.

**Cost.** One texture holds every monkey's bones and the graphics card does the bending, so the troop is a few draws. Four levels of detail, fur shells only near you. Far animals think and pose less often; unseen ones are not posed. Target: 50 monkeys at 60 frames a second, under 2 ms of processor time.

**Tunables** (`Settings → Monkeys` and `TroopSettings`): number 0–50, aggression, boldness, greed, playfulness, thefts on or off, one seed.

## Structure

- `src/Core/Swayambhu/`: rules without the engine, unit-tested. `Hill` (plan, heights, steps), `Troop/` (needs, choice, acts, links), `Body/` (skeleton, gaits, poses, mesh).
- `src/Swayambhu/`: the Godot side. `Temple` (level root), `Build/` (stair, stupa, shrines, trees), `Monkeys` (drawing, navigation), `Visitor` (player), `Hands` (interaction), `Notebook`, `Ambience`.
- `tests/Swayambhu/`: rules. `tools/swayambhu-lab.tscn`: close pictures and films of any act.

## Order of work, each part tested before the next

1. Hill, stair, platform. 2. Bodies and movement. 3. Minds and troop. 4. The visitor: food, theft, wheels, photos. 5. People, sound, light. 6. Measuring, films, fixes.

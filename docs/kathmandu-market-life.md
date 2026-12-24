# The walk between Indra Chowk and Asan

The new market shifts use the existing five seconds per city minute and the same [resident schedules](../godot/src/Core/Kathmandu/Resident.cs). They are fictional appointments. For the performances and provenance see [the animation inventory](kathmandu-animation.md) and [the licensed standing clips](kathmandu-animation-sources.md).

## Street plan and evidence

Checked on 22 December 2026 against map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright). The [Yogbir Singh Marg line](https://www.openstreetmap.org/way/351924481) passes northeast from the Makhan end near 27.70524, 85.30826 through [Indrachowk](https://www.openstreetmap.org/#map=19/27.70589/85.30948) near 27.70589, 85.30948 to [Asan Tol](https://www.openstreetmap.org/node/31019262) near 27.70748, 85.31226. The [Nepal Tourism Board](https://ntb.gov.np/asan) describes Asan’s diagonal trade route and the range of goods. The [walking account](https://www.jatralaya.com/walks/asan-to-indra-chowk/) records shawls and a bead lane. Compare the [street photography](kathmandu-street-photos.md#asan-and-indra-chowk) and the existing sign atlas, including its Nepali grain board.

The walk goes north past the west palace gate, then east and northeast. The game keeps the original Asan and Durbar anchors, shortens the last shop row to 65 m and exaggerates the bend to delay the market reveal. The square itself, its six lanes and its crowd are described in [Asan Tole](kathmandu-asan.md). This is a compressed interpretation. The parcel counter, tailor, neighbouring courtyard, delivery and opening hours are invented. The route adds no festival practice or additional public access to sacred interiors.

## In the street

Stations in this table are metres from Asan towards Indra along the shop row. Positive offsets are on the courtyard side. The anchors use the same coordinate system as the shopfronts.

| Station | What to look for |
| --- | --- |
| Junction to 60 | [Asan's own stalls and crowd](kathmandu-asan.md): vegetables, brass, pots, textiles, puja goods and snacks on both sides, with motorbikes, bicycles and carts between them. |
| 21.34 | Take the passage and turn towards the two neighbours. Face the resident nearer the lattice and press **E**. The conversation records the sheltered sill in the journal. |
| 28.7 | The carved bay. The stalls leave the door clear for the parcel. |
| 45.2 | A morning sweeper. Watch for a long draw, a corner flick and a gathering pull. Approaching the broom interrupts the sweep. |
| 56.64 | Mira checks the weight of an orange. Jo buys from the footway. Hari pulls a handcart of oranges in from the Indra Chowk side, parks it, carries the crates over to the stall one by one, takes the empties back and pulls on towards Asan. |

StreetLife adds the actors after the traffic and airport groups. Hari walks and works with [Asan's cart men](kathmandu-asan.md#the-cart-men), so the crowd makes way for him. StreetLife decides when he is due, pays him when he has parked, and shows Mira's new oranges once the first crate stands by her stall. Actor and prop poses use the same physics tick. Sampled hand, head and torso rotations are restored before the next animation seek or a return to the cast pool. The spring scale moves one instance from the physical tray. Only successful trades change the stock count or the NPCs’ balances.

The sales and deliveries use appointment slots. A visit outside trading hours or during a shutdown can be quieter. For a fresh shift, leave the area until the actors are outside their normal visibility range. Crowd admission applies the new time of day without deleting a person on screen.

## Hosted checks

The [Kathmandu street life workflow](../.github/workflows/life645.yml) already observes the first 20 seconds at Mira’s stall in the game. It requires the buyer, vendor and supplier to remain supported, two successful exchanges, eight oranges left and the buyer more than three metres away. Its 10 fps images use the ordinary 60 Hz simulation. Inspect the hand contacts, crates, needle, walking and changes of direction there. Also approach the broom from the street, block and release the cart, talk to the resident, then return after closing. A passing economy check does not verify these gestures, rattle playback or target-machine frame times.

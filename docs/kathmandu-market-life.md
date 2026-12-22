# The walk between Indra Chowk and Asan

The new market shifts use the existing five seconds per city minute and the same [resident schedules](../godot/src/Core/Kathmandu/Resident.cs). They are fictional appointments. For the performances and provenance see [the animation inventory](kathmandu-animation.md) and [the licensed standing clips](kathmandu-animation-sources.md).

## Street plan and evidence

Checked on 22 December 2026 against map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright). The [Yogbir Singh Marg line](https://www.openstreetmap.org/way/351924481) passes northeast from the Makhan end near 27.70524, 85.30826 through [Indrachowk](https://www.openstreetmap.org/#map=19/27.70589/85.30948) near 27.70589, 85.30948 to [Asan Tol](https://www.openstreetmap.org/node/31019262) near 27.70748, 85.31226. The [Nepal Tourism Board](https://ntb.gov.np/asan) describes Asan’s diagonal trade route and the range of goods. The [walking account](https://www.jatralaya.com/walks/asan-to-indra-chowk/) records shawls and a bead lane. Compare the [street photography](kathmandu-street-photos.md#asan-and-indra-chowk) and the existing sign atlas, including its Nepali grain board.

The walk goes north past the west palace gate, then east and northeast. The game keeps the original Asan and Durbar anchors, shortens the last shop row to 65 m and exaggerates the bend to delay the market reveal. The two short spurs at Asan suggest the remaining junction approaches. This is a compressed interpretation. The parcel counter, tailor, neighbouring courtyard, delivery and opening hours are invented. The route adds no festival practice or additional public access to sacred interiors.

## In the street

Stations in this table are metres from Asan towards Indra along the shop row. Positive offsets are on the courtyard side. The anchors use the same coordinate system as the shopfronts.

| Station | What to look for |
| --- | --- |
| Junction | The spice, grain and chilli counters face three different approaches. A visitor walks along the Ratna footway to the grain counter. |
| 12.86 and 14.2 | A flower seller and a visitor. When present together the visitor approaches the flower baskets, compares the display and talks to the seller. |
| 21.34 | Take the passage and turn towards the two neighbours. Face the resident nearer the lattice and press **E**. The conversation records the sheltered sill in the journal. |
| 28.7 | A short shopping trip stops beside the carved bay and leaves the door clear for the parcel. |
| 42.8 and 45.2 | Textiles, a second browsing stop and a morning sweeper. Watch for a long draw, a corner flick and a gathering pull. Approaching the broom interrupts the sweep. |
| 56.64 | Mira checks the weight of an orange. Jo buys from the footway. Hari pushes a handcart of produce from the junction, delivers to this stall and backs away with one crate emptied. A passing walker moves towards the centre when the cart approaches. |

StreetLife adds the actors after the traffic and airport groups. The handcart and its pusher test separate collision volumes. The wheels follow the two road heights, spin by signed travel and trigger a positional rattle at uneven intervals measured along the path. Actor and prop poses use the same physics tick. Sampled hand, head and torso rotations are restored before the next animation seek or a return to the cast pool. The spring scale moves one instance from the physical tray. Only successful trades change the stock count or the NPCs’ balances.

The porter leans into the load, rests at the counter and looks back on the return. Shoppers can turn a palm up, indicate a high shelf or draw a hand back. The sales and deliveries use appointment slots. A visit outside trading hours or during a shutdown can be quieter. For a fresh shift, leave the area until the actors are outside their normal visibility range. Crowd admission applies the new time of day without deleting a person on screen.

## Hosted checks

The [Kathmandu street life workflow](../.github/workflows/life645.yml) already observes the first 20 seconds at Mira’s stall in the game. It requires the buyer, vendor and supplier to remain supported, two successful exchanges, eight oranges left and the buyer more than three metres away. Its 10 fps images use the ordinary 60 Hz simulation. Inspect the hand contacts, empty crate, needle, walking and changes of direction there. Also approach the broom from the street, block and release the cart, talk to the resident, then return after closing. A passing economy check does not verify these gestures, rattle playback or target-machine frame times.

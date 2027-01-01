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

## Following the walk

Stow the suitcase and stay on foot. Choose **Esc → Locations → Old city walk**. Use **C** for the first-person view if the traveller is visible. The parcel is optional. At the north end of the palace, turn right through Makhan. Follow the cloth street towards Asan. The teal door on the right, under the projecting lattice, is the parcel address. The walk-in tailor and the parcel address are separate.

Cross to the sweet shop and look for the little brass flower above the adjacent passage. Walk through the shade to the pair of oil lamps, turn left and step down into the yard. Return the same way and follow the stalls to the junction. The lamp table under the iron hood stands in front of Annapurna.

### References and interpretation

Checked 1 January 2027. [Kathmandu Metropolitan City](https://metronews.kathmandu.gov.np/news/detail/355) gives the names असन, इन्द्रचोक and हनुमानढोका along a route in the opposite direction. The [Nepal Tourism Board](https://ntb.gov.np/en/asan) describes the market. The [Kathmandu Valley Preservation Trust](https://www.kvptnepal.org/project/buddhist-kathmandu-campaign) describes narrow approaches to the old courts. Its [Itumbaha account](https://www.kvptnepal.org/project/itumbaha-monastery) describes the timber work and votive structures. This residential passage, the flower, the relief and the lamps are original designs. No photograph, map tile, sign or sound was imported for this pass.

The [palace](kathmandu-palace-views.md), [outer square](kathmandu-outer-views.md), [market](kathmandu-asan.md) and [street references](kathmandu-street-photos.md) document the previous work. See the [sign artwork](../godot/textures/kt_signs.svg), [bazaar lettering](../godot/tools/paint-asan-signs.mjs) and [font credits](../godot/fonts/CREDITS.md). The existing boards include हस्तकरघा, सिलाइ केन्द्र and तरकारी बजार. From Durbar, the hill of [Swayambhu](https://ntb.gov.np/swayambhunath) is northwest and [Boudhanath](https://ntb.gov.np/en/boudha) east-northeast. Check the views from both ends of the street along the game bearings. Roofs, haze and draw distance can hide either landmark. The street and hill anchors stay fixed.

## Hosted checks

Run [Kathmandu architecture review](../.github/workflows/kathmandu-architecture.yml) on the task revision. The first-person walk uses physical W at normal speed with 60 Hz physics. Intermediate 3D draws are suppressed on long stretches. Inspect the shop approaches, the consecutive lintel frames, the day and night votive, the four sightlines and the end of the walk in Asan. Each walk-in door on this row also gets three player-capsule sweeps from three metres outside to just over one metre inside. Check the sweet shop, walk-in tailor, produce shop and barber separately from the parcel recess.

Listen to the separate 60 Hz recording in `court-audio/passage.wav`. The player starts in the lane, goes under the timber beam and around the corner, waits by the neighbours and walks out. Compare the market bed and the Asan bell settings at the entrance, inside and on return. Those decibel values are source gains before spatial mixing. The recording uses the game mixer. It does not measure the player's speakers or hardware performance.


The [Kathmandu street life workflow](../.github/workflows/life645.yml) already observes the first 20 seconds at Mira’s stall in the game. It requires the buyer, vendor and supplier to remain supported, two successful exchanges, eight oranges left and the buyer more than three metres away. Its 10 fps images use the ordinary 60 Hz simulation. Inspect the hand contacts, crates, needle, walking and changes of direction there. Also approach the broom from the street, block and release the cart, talk to the resident, then return after closing. A passing economy check does not verify these gestures, rattle playback or target-machine frame times.

# Kathmandu on foot

**Try the south edge of Boudha, then the Asan road to Durbar.** At Boudha people should come past you heading west and continue around the stupa, some with a hand on the prayer wheels. In Asan look for the three painted shutters on the right as you walk from Ason towards Durbar. A buyer and a supplier approach a vendor from different sides. Stand clear, wait for the exchange, then face the vendor and press **E** to see the current price.

## 1 · What felt empty

This audit uses [the preview before this change](https://github.com/albalaeff/Everest-Game/blob/1c541dae8c4269a4b18331093912b5dd53772494/godot/src/Kathmandu/StreetLife.cs). There were already 649 people, three shops, a taxi rank, a courtyard and a street market. The problem was what happened after someone arrived.

| What the player could notice | Cause in the preview | Change in this branch |
| --- | --- | --- |
| A pedestrian immediately retraces a few metres. | The target flips at either end of a short segment or after 0.7 seconds of blockage. | Give the person a timed errand and a stopping place. Obstructions delay the task. Arrival has a separate duration and outcome. |
| Walkers reverse partway round Boudha. | Twelve disconnected chords each have their own turnarounds. | One clockwise circuit, 52 m from the centre since the stupa has its real size. Up to 300 people [come and go by the hour](kathmandu-crowds.md#round-the-stupa). |
| The shutters look busy but nobody needs anything. | Market stock is part of the scenery. | A shopper comes for an orange and a porter brings fresh stock. A delivery increases supply, a sale reduces it and prices respond. |
| A busy street sounds and looks the same all day. | Static lighting, distance-only crowd activation and mostly player-centred sound. | Local showers, fog and light variation, a timed shop power dip, traffic queues, restrained positional horns and time-dependent admission to the visible crowd. |

**Scope in the running game.** The preview uses adult rigs, their existing walk and standing poses, turns, pauses and short written replies. Roles share ten adjustable appointments with a small offset per person. People stay on their own pavement or at their post. A residential doorway or the end of a local footway stands for a trip beyond the visible area. The new Asan transaction runs on a compact timetable so it is possible to see it during one visit. A scenario day starts at 07:30, with one city minute per five seconds of play. A fictional six-day rotation exercises attendance, greetings and temporary closure rules. It makes no claim about Nepal’s festival dates. City life resets with the visit. The player’s NPR balance, prices, passport and climbing save are separate.

**Design beyond the current build.** Sections 2–5 describe target scenes, including human contact animation, actual groups, animals, sound recording, day-specific calendars and districts that still need geometry. The sample days are examples for writers and animators. The pseudocode extends the simpler trade in the preview. Keep the existing map and all three purchases usable through interruptions.

## 2 · Districts at street level

These are proposed scenes. The links document local places and customs. The people, hours, props, lighting, sounds and outcomes are design examples. Each smell has a source the player can see. Check the approach, stopping space and exit before staging a scene.

### Places with a preview destination

**[Thamel](https://ntb.gov.np/en/thamel) · 07:00.** A rolling shutter rattles up. Light from a bakery falls across rows of packs and a tray of steaming rolls. A guide spots a split buckle before pickup, takes the pack to the repair bench beside Khumbu Alpine and pulls hard on the replacement. The waiting group leaves together. After dusk the shop switches on a narrow neon sign below tangled service cables. A rooftop band checks its radio feed. One tour seller offers a walk, accepts a refusal and returns to a booking.

**[Kathmandu Durbar Square and Basantapur](https://ntb.gov.np/kathmandu-durbar-square) · 16:00.** Sun catches the carved window frames above the deep shade of a tea stall. Ginger simmers in an open pot. Two glasses clink on a tray. A tea seller spots a craft worker too busy to take a break, crosses the square with tea and collects yesterday’s empties. A guide steers the group around a family placing flowers. Pigeons settle on the vacated paving.

**[Asan](https://ntb.gov.np/en/asan) (Ason) and [Indra Chowk](https://trade.ntb.gov.np/tourist-destination/around-kathmandu/) · 08:00.** A brass scoop scrapes through cumin under a red awning. Across the lane a cloth seller unrolls a length of cotton beneath a hand-painted sign. Hard light picks out the scales where the lanes meet. A cook buys the last measure for lunch service and carries a paper packet toward a kitchen in Indra Chowk. The vendor opens a fresh sack. Only Ason has a map pin. The second leg needs a mapped lane.

**[Boudhanath](https://ntb.gov.np/boudha) (Boudha Stupa) · dusk.** The white dome holds the last light. Incense curls from a burner and prayer wheels click past. Two neighbours meet at the edge for their [clockwise circuit](https://trade.ntb.gov.np/travel-essentials/cultural-etiquette). One slows for the other. Butter lamps glow behind glass. If a monastery consents to a recording, keep its chanting within earshot of its doorway. They finish at the same entrance and step clear to talk.

### Places that need their own geometry

**[Swayambhunath](https://ntb.gov.np/en/swayambhunath) · dawn.** Footsteps slow on the hill stairs. A vendor slices oranges at the shaded foot of the climb. A visitor carrying two bags stops at a sunlit landing. A companion catches up, takes one bag and climbs alongside. Monkeys move away from the rising stream of pilgrims into the trees.

**[Pashupatinath](https://ntb.gov.np/pashupatinath) · morning.** Bells carry over the Bagmati. Sunlight ripples under the shade of a flower stall where a seller threads marigolds. A relative waiting on the public approach recognises an arriving family, folds a newspaper and walks with them to their meeting point. Respect the Hindu-only boundary at the main temple. Keep the route outside it. Give people using the ghats privacy. Never turn a funeral into a photo objective.

**[Patan](https://ntb.gov.np/patan) (Lalitpur) · noon.** A hammer rings in a brick lane. A pot of beeswax warms beside a workshop window. An apprentice brings a copper panel to the doorway and tilts it into the light. A missed line shows up. The hammer starts again in the Newar workshop courtyard.

**[Bhaktapur outskirts](https://ntb.gov.np/bhaktapur) · afternoon.** A potter’s wheel squeaks. A bucket of wet clay stands beside it. The potter spots the first drops on a sunlit tile and calls a neighbour over. Together they lift a board of drying cups under the eaves before the rain sets in. Nearby two neighbours finish sorting grain on a mat and carry it inside.

**[Residential bahal](https://www.kvptnepal.org/project/buddhist-kathmandu-campaign) · 17:00.** Voices echo through a narrow passage into a Newar Buddhist courtyard. Garlic sizzles in a pan by an open kitchen window. As the last patch of sun shrinks, a resident takes in the washing and draws the line back. Keep the shrine approach clear and respect the courtyard’s semi-public status. Through traffic stays on the street. In the adjoining lane, children finish a carrom game before a tea stall closes. The shopkeeper shows a child how to count the change while steam rises from a momo pot.

## 3 · A day in Kathmandu

These are fictional people and proposed encounters. Read each time as a local appointment. The schedule gives the place, purpose and result of a successful visit. Allow travel time, and apply the result only when the participants actually meet or the activity finishes. A missed sale leaves the fruit on the tray.

Routes use the compressed [street plan](../godot/src/Kathmandu/Streets.cs). A name like Ason identifies an area. Pick a clear spot beside the route for a stop. The stall, school gate, family homes, animal perches and other small stops are proposals. Keep unbuilt interiors and off-map trips offstage. Leave doorways, kerb ramps, the airport desk, the expedition car and the path back to the flight clear. The neighbours trade their own supplies, separate from expedition stock and money.

| Role | Schedule | Goal | Route | Interactions | Reactions |
|---|---|---|---|---|---|
| **Mira, 38, street fruit vendor.** Dev’s sister. Hopeful after a brisk morning yesterday. | 06:00 At Ason, sorts remaining fruit for sale.<br>06:30 At the stall, checks Hari’s delivery and pays him.<br>07:00 Sets out ripe fruit and calls out the price.<br>09:25 Serves Jo when her turn comes.<br>12:15 Shares tea with Dev by the stall and learns the pickup plan.<br>15:30 Collects Nisha at the school gate.<br>16:00 Reopens the stall while Nisha draws.<br>18:00 Packs up, counts takings at home and sizes tomorrow’s order. | Earn enough for the next order’s deposit and keep a promise to her niece. | Ason Provisions frontage → stall on the Durbar side of Ason → school gate → stall → family doorway. | Greets regulars by name. Quotes Jo a price, considers one counteroffer and hands over one orange on payment. | Covers the tray in rain. Pauses sales to collect Nisha. If Hari is late, sells only what she has. |
| **Kamal, 46, taxi driver.** New grandfather. Wary of delays after missing a family meal. | 06:30 At Gaushala, checks the car for work.<br>07:15 At the airport rank, joins the fare queue. Settles a disputed turn by checking who arrived first.<br>08:30 Drops a passenger at Maitidevi and collects the fare.<br>10:00 At Ratna, takes a tea break to rest.<br>11:00 Picks up Jo at the kerb.<br>11:30 At Boudha, lets Jo out and settles the ride.<br>17:30 Refuels at the depot and ends his shift for a family visit. | Cover fuel and be home in time for dinner. | Airport → Gate → Bridge → Gaushala → Maitidevi → Dillibazar → Ratna → Kanti → Naxal → Chabahil → Boudha. | Confirms Jo’s destination and price before boarding. Points out the pedestrian approach on arrival. | Brakes for a crossing animal. If a collision blocks the road, waits clear or takes an open motor route. Declines late fares. |
| **Tenzin, 32, Buddhist monk.** Elder brother to a new parent. Content after a letter from home. | 05:45 At Boudha, waits for a gap to enter the circuit.<br>06:00 Completes a clockwise kora, turning prayer wheels in passing.<br>07:00 At the outer edge, meets a friend for breakfast.<br>09:00 At his monastery, joins a chant, receives offerings with the community and writes home.<br>11:40 At the south approach, helps Jo find the entrance.<br>16:30 Walks an evening circuit and leaves at his starting point. | Finish two devotional walks and answer his brother. | Boudha → south edge of Stupa → west → north → east → south. Keep the stupa on his right. | Returns a greeting off the path. Gestures to the flow of walkers when Jo asks where to join. | Falls in behind slower walkers. On a closure, waits outside the flow and resumes clockwise at the last point reached. |
| **Jo, 29, tourist and illustrator.** Travelling solo. Excited to finish a sketchbook her mother started. | 08:00 In Thamel, sets aside the taxi fare and checks a map.<br>09:00 After missing a turn, asks Lila at Khumbu Alpine for directions and compares packs.<br>09:25 At Ason, queues for an orange.<br>10:00 At Durbar, photographs a permitted roof detail and eats her snack if bought.<br>11:00 At Ratna, agrees a ride with Kamal.<br>11:30 Pays at Boudha and gets out.<br>11:40 Asks Tenzin where to join the circuit.<br>12:15 At the outer edge, rests and finishes a page. | Make two drawings, eat and keep enough cash for the ride. | Thamel → Ason → Durbar → New Road → Ratna, then Kamal’s route to Boudha. | Thanks Lila for marking the turn. Offers Mira a price once. Waits for consent before drawing a person. | If the queue runs long, eats packed food. In rain, closes the sketchbook. If no ride arrives, sketches near Ratna instead. |
| **Dev, 42, shopkeeper at Ason Provisions.** Nisha’s father. Relieved that his sister Mira can help on school days. | 06:15 At the shop, checks the day’s orders.<br>08:15 Walks Nisha to the school gate and waves goodbye.<br>09:00 Takes Lila’s call and labels her parcel.<br>10:00 Hands it to her outside the shop.<br>10:30 Checks Hari’s returned baskets and pays the deposit back.<br>12:15 At Mira’s stall, confirms pickup over tea.<br>16:15 Meets Nisha at the shop and checks her drawing.<br>18:15 At home, records the next order. | Reconcile deposits and arrange a trusted handoff for Nisha. | Ason Provisions → Ratna side of Ason → shop → stall → shop. | Trades neighbourhood gossip with Mira. Marks a basket returned only after Hari hands it over. | If Mira cannot collect Nisha, sets off himself. Moves a festival queue along the frontage to leave the door clear. |
| **Nisha, 10, schoolchild.** Dev’s daughter. Proud that her class chose her picture for a display. | 07:30 At home, packs pencils for school.<br>08:15 At the gate, says goodbye to Dev and joins classmates.<br>12:00 At school, shares a lunch break with a friend.<br>15:30 At the gate, meets her aunt for the walk back.<br>16:00 At Mira’s stall, finishes a drawing of the street dog.<br>16:15 At the shop, shows Dev the picture.<br>18:30 At home, packs it for tomorrow. | Get the picture home dry and ready for display. | Family doorway → school gate on the Ratna side of Ason → stall → shop. | Recognises her father or aunt at pickup. Waves to the dog and leaves it space. | Waits with school staff if her escort is late. Keeps the picture inside her bag in rain. Stays with her escort if the player approaches. |
| **Hari, 35, market porter.** Shares a home with his cousin. Cautious after a basket strap broke last week. | 05:45 At New Road, checks his namlo forehead strap and secures the load.<br>06:30 At Ason, unloads fruit for Mira and collects his fee.<br>07:00 At the stall edge, sets the basket down to rest.<br>10:30 At Dev’s shop, greets Kali and swaps empty baskets for the deposit.<br>12:00 At Ratna, eats lunch to recover.<br>15:00 At New Road, accepts tomorrow’s job if rested. | Earn a delivery fee and recover the basket deposit. | New Road → Durbar → Ason → Ratna → New Road. | Calls ahead before a narrow turn. Waits for Mira to count the fruit before releasing the load. | Sets the load down before adjusting the strap. Takes a longer pause if tired. If the festival route closes, approaches via Ratna. |
| **Arun, 61, sadhu.** His sister lives outside the valley. Reflective on returning to a place they visited as children. | 05:30 At the Gaushala approach, leaves for morning worship offstage.<br>07:30 Back at Gaushala, meets a companion for tea.<br>09:00 In a quiet spot, settles into meditation.<br>11:30 At the meeting point, joins friends for a meal.<br>14:00 In the shade, writes to his sister.<br>17:00 Leaves the approach for evening prayer. | Keep time for worship and reconnect with friends. | Gaushala footway → offstage Pashupatinath visit → Gaushala meeting point. | Acknowledges greetings between activities. Politely declines a photograph. | Steps aside for a procession. Moves to a quieter spot if crowded. Saves conversation until after prayer. |
| **Lila, 33, trekking guide.** Her younger brother runs their bookings. Focused after a client missed a turn yesterday. | 07:30 In Thamel, checks the day’s bookings.<br>08:30 At Khumbu Alpine, checks a client’s kit list.<br>09:00 Marks Jo’s route and calls Dev to confirm a parcel.<br>09:25 At Ason, shows Jo the Durbar turn.<br>10:00 At the shop, collects the labelled parcel.<br>13:00 Back in Thamel, eats with her brother and updates the list.<br>16:00 At the meeting point, briefs tomorrow’s group. | Get clients to the right turn and account for each parcel. | Khumbu Alpine → Thamel → Ason → Ason Provisions → Thamel. | Offers the player directions when free. If Jo is unsure, walks with her as far as the junction. | Marks a dry meeting spot in rain. If a procession closes the turn, points to Ratna and New Road. Delays extra calls when socially tired. |
| **Kali, street dog.** A regular near Mira’s stall. | 06:15 By Ason, sniffs the morning deliveries for scraps.<br>07:30 At the stall edge, drinks from a bowl.<br>10:30 By the shop, greets Hari as he returns the baskets.<br>12:30 In the shade, naps to recover.<br>16:00 Near the stall, settles while Nisha draws.<br>19:00 At a recessed doorway, curls up for the night. | Find water, food and a quiet sleeping spot. | Ason loading spot → stall edge → shaded frontage → recess. | Approaches Hari with a loose tail. Keeps a gap from the queue. | A horn sends her away from the kerb. Backs off if the player crowds her. Seeks a dry recess in rain. |
| **Pip, monkey.** Follows a small troop on Swayambhunath hill. | 06:00 At a tree, calls to locate the troop.<br>07:30 From a branch, watches the tea gathering.<br>09:30 In the canopy, forages for fruit.<br>12:00 In shade, rests beside a companion.<br>15:00 At the tree fork, grooms a troop mate.<br>17:30 In the crown, settles with the group. | Eat and stay within reach of the troop. | Swayambhunath tree base → connected branches → roost, only with climbable geometry. | Watches passing pilgrims from a distance. Follows the troop’s call back to the tree. | Retreats above a crowd. Shelters in foliage in rain. Leaves player inventory alone. |
| **Durbar pigeon flock.** Returns to the same ledge. | 06:00 At the roost, gathers before flight.<br>07:00 On the plaza, pecks at loose grain.<br>09:00 At a shallow puddle, drinks if water remains.<br>10:00 At the square edge, preens near Jo.<br>13:00 On a shaded ledge, rests together.<br>17:30 At the roost, regroups for the night. | Forage together and reach a protected ledge. | Durbar ledge → open paving → shaded edge → roost. | Nearest birds lift first. The rest follow and settle together once the paving clears. | A rushing player or a procession prompts one retreat to a clear ledge. Waits for quiet before landing. |
| **Gauri, cow.** Accompanies a familiar handler. | 06:30 At the park edge, meets the handler.<br>07:00 On grass, grazes until full.<br>09:30 At a water pail, drinks.<br>12:00 In tree shade, lies down to chew cud.<br>15:30 On a fresh patch, grazes again.<br>17:00 At the park edge, follows the handler home offstage. | Find forage, water and room to rest. | Ratna Park edge → grass → water stop → shade → same edge. | The handler waits for her to rise. Nearby walkers give her room. | A dog or a horn makes her pause. If traffic approaches the exit, both wait inside the park. In rain, seek cover together. |

### When plans change

Give danger first priority. Witnesses step clear of an accident. One available adult calls for help and the others keep an access lane open. Recheck the route once the obstruction clears. A festival changes only announced blocks and hours. If rain removes a meeting place, use a shared fallback or cancel the appointment for both people. Keep the next firm commitment, such as school pickup, ahead of optional chat.

Track money, hunger, mood, need for company and fatigue separately. A sale changes balances. Eating changes hunger. Tea with a friend can lift mood and satisfy a wish for company, while another long conversation can tire a busy guide. Hunger brings lunch forward if the next appointment allows. A tired porter rests before accepting another load. A player greeting gets one reply per encounter when the person is free. Returning to a queue after leaving means taking a new place.

## 4 · Two routines sharing one sale

At 09:25, Jo wants one orange. A ticket identifies one visit by day, buyer and visit number. Limit the queue to the available standing places. Refuse arrivals when full or closed. Order tickets by arrival tick, then stable actor ID. The stall owns the queue, the active quote and the receipt.

Start Mira in Away and Jo in Approaching. Run one state transition per actor per simulation tick. Read the other actor’s decision on the following tick. Set the visit deadline when Jo leaves for Ason. Expire the quote by that deadline or Mira’s next commitment, whichever comes first. No transition extends a deadline. An arrow ends the tick. Otherwise keep the current state.

**Mira at the stall**

```text
on vendor tick
    if outside trading hours or due away from stall
        cancel outstanding tickets, release holds, cover tray → Away
    if danger or stall exposed to rain
        cancel outstanding tickets, release holds, cover tray → Shelter
    if state in {Away, Shelter}
        if away from stall, walk to it → Away
        uncover tray → Ready
    if Ready and first ticket exists
        if buyer absent or visit deadline reached or no fruit
            mark first ticket refused and remove it → Ready
        hold one orange for first ticket and send asking price → Quoted
    if Quoted
        if buyer left or declined or either deadline reached
            release hold, cancel ticket and remove it → Ready
        if new counteroffer and no final quote sent
            send final price = max(cost, min(ask, offer)) → Quoted
        if buyer accepted current price and both still present
            settle once by ticket, release hold and finish ticket → Ready
```

**Jo in the queue**

```text
on visitor tick
    if Continue, return control to the daily schedule
    if ticket has a paid receipt
        keep the purchased orange for Durbar and leave the queue → Continue
    if danger or visit deadline reached or ticket status in {refused, cancelled}
        withdraw any live ticket and keep packed food for later → Continue
    if Approaching
        if away from queue, walk to its tail → Approaching
        request one ticket with visit deadline → Waiting
    if Waiting and first quote received
        if price fits snack budget
            accept that quote → AwaitReceipt
        if snack budget is positive
            counter once with snack budget → AwaitFinal
        decline and leave → Continue
    if AwaitFinal and final quote received
        if price fits snack budget
            accept that quote → AwaitReceipt
        decline and leave → Continue
    if AwaitReceipt and sale failed
        leave with packed food → Continue
```

Resolve withdrawals and closures before settlement. In one operation, check the ticket, hold, accepted price and available money after reserving the fare. Debit Jo, credit Mira, move one orange from tray to bag and record the receipt together. Failure changes none of them. A repeated request returns the recorded result. Retire completed tickets after both actors have moved on and ignore stale messages. If Jo arrives behind a buyer who takes the last orange, she keeps her fare, Mira records one sale and neither waits indefinitely.

## 5 · Events and triggers

These are proposed triggers and visible end states. Use a dated local calendar for festivals and a scheduled group for ceremonies. Run a scene only where everyone has room to leave. Keep the airport, shops, expedition vehicle and climbing handoff accessible.

| Trigger | What the player sees or hears | How it ends |
| --- | --- | --- |
| Dust on a dry, loose shoulder | A passing tyre throws up grit. A vendor covers the produce. | Dust settles or rain damps the surface. The cover comes off. |
| [Smog](https://www.icimod.org/latest/news/no-respite-from-choking-air-for-valley-dwellers/) or morning fog | In sustained haze, a stallholder moves inside. In fog, headlights soften and drivers leave more space. | Air quality and visibility recover independently. Each response clears with its own cause. |
| [Monsoon](https://ntb.gov.np/en/plan-your-trip/about-nepal/climate) shower | Rain drums on awnings. Couriers protect parcels and wait beside doorways. Traffic slows on wet streets. | Couriers resume the same delivery as rain eases. Roads dry later. |
| [Dashain](https://ntb.gov.np/en/dashain) visits and kites | Relatives arrive with parcels. On a breezy afternoon, a rooftop pair pay out kite string. | They reel it in for the family meal or when wind drops. |
| [Tihar](https://ntb.gov.np/en/tihar), evening of Laxmi Puja | Households light small oil lamps along thresholds. Visitors step around the flames. | The last visitors leave and the lamps burn down. |
| [Holi](https://kathmandupost.com/visual-stories/2026/02/24/phagu-purnima-celebrations-begin-with-chir-installation), local celebration day | Near Basantapur’s cloth-decked pole, friends offer colour and wait for assent. Passers-by have a clear route. | Friends disperse. Colour lingers on sleeves and paving. |
| [Indra Jatra](https://ntb.gov.np/en/indra-jatra), scheduled procession | Drums carry ahead of the chariot. Onlookers gather at the edges of the reviewed route. Drivers yield before the crossing. | Each crossing reopens behind the last participant. |
| Local power cut | A sign goes dark and a fan winds down. The clerk switches on a battery lamp. | Power returns. The clerk finishes the same sale once. |
| Traffic jam at a full junction | Brake lights bunch up. Drivers wait upstream and a courier misses a crossing. | Space opens downstream. Vehicles move off in order and the courier takes the next safe gap. |
| Announced bandh (shutdown) | Participating stalls lower shutters and fewer vehicles depart. Suppliers hold their loads. | The announced period ends. Stalls reopen in stages and deliveries resume. |
| Wedding party leaves its meeting point | Music draws guests together. A late arrival follows the group to the reception gate. | The host ushers them in and the lane clears. |
| Funeral party approaches | Bystanders make room. The group passes quietly out of public view. | Ordinary movement resumes. Keep rites private and omit camera cues, rewards and spectator crowds. |
| Argument over a short delivery | Two workers point at a tally and recount the crates together. | They correct the slip and unload once. If unresolved, set the disputed crate aside and release the queue. |

### Traffic at the edges of a crowd

Use the existing left-hand traffic circuits. At the Ratna approach a microbus should pull into a validated stop only with room to rejoin. A taxi behind it waits outside the crossing. A motorbike can filter at walking pace only through a measured gap clear of passengers. A cycle rickshaw uses an approved slow street and waits upstream of a crowd. The first driver with a free exit gets the turn. Recheck pedestrians before releasing every following vehicle. A short horn signals a delayed queue once. Use silhouettes, stopping distances and turning radii verified separately for each vehicle class before adding it. The current moving fleet uses its existing car bodies.

For optional everyday incidents, draw from the district’s available people and resources at a shift change. For instance, a short delivery can produce a recount only when a delivery is actually short. Weight by time, weather and availability. Remember the choice until the next shift. Allow one gathering per block, reserve its exit and release it on completion, obstruction or timeout. Private or religious events require an approved context and a specific time.

## 6 · Keeping the city responsive

| Distance or frequency | Runtime work | What to check |
| --- | --- | --- |
| Under 14 m | Existing face and blink updates, nearby greetings and turns. | The speaker faces the listener. Test with the car, a wall and a closed counter between them. |
| Enter at 65 m, leave at 73 m | Most people are drawn [together with Asan's](kathmandu-crowds.md#figures), the ten with a trade of their own from a pool by model. Only near people have a body and hold conversations. Admit fewer passers-by at midday, late at night and in heavy rain. | A change of hour must never remove someone in front of the player. A model change must never reset a receipt. |
| Beyond 73 m | Seen up to 114 m, they walk on without collisions. Keep the person, current intent, location and last decision. On return, advance missed needs and re-evaluate the current appointment. | No offscreen sale, no replay of missed walks and no burst of overlapping visits. |
| 0.34–0.52 s per nearby planner | Stagger need and encounter checks. Keep collision and stride at physics cadence. | Block a path, stop beside a counter, return in a different time slot. Check no immediate reversal and no double debit. |
| Weather and traffic | Reuse a single 384-drop batch and cache nearby roof bounds. Limit distant car work, positional horns and close social checks. | Profile overdraw, allocations, street density and frame-time tails on a representative desktop. A hosted software render cannot establish a 60 FPS hardware result. |

**Acceptance route.** Check arrivals and lane 03 first. Watch a taxi without obstructing the crossing, enter and leave the 4×4, visit all three counters and return to the menu. At Boudha sample the change in angle and radius every frame. At Asan check the vendor and visitor are physically present when an exchange completes. Revisit after a shower and after a missed appointment. Inspect the walk, head turn, foot contacts and the return to standing at playback speed and in individual frames.

### Local references


The Nepal Tourism Board describes [Asan market](https://ntb.gov.np/en/asan), [clockwise walking at Boudha](https://trade.ntb.gov.np/tourist-destination/pilgrimage-sites-2/), [Pashupatinath and its access rules](https://ntb.gov.np/pashupatinath) and [Indra Jatra at Durbar Square](https://ntb.gov.np/en/indra-jatra). *Nepali Times* explains [the namlo forehead strap](https://nepalitimes.com/porter-power). These sources inform the setting. The appointments, families, traffic diversions and individual choices are invented for play.

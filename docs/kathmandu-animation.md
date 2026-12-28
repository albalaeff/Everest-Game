# Kathmandu animation inventory

A player waiting at lane 03 should see a guard breathe without his boots turning, a passenger close the gap only when the queue moves, and an officer give back the same passport that left the traveller’s hand. Follow the same rule across the city. Motion needs a reason, a point of support and a believable end. A parked wheel, a bolted sign bracket and a resting animal can be still.

[People](#people) · [Work and social performances](#work-and-social-performances) · [Animals](#animals) · [Vehicles](#vehicles) · [Streets and weather](#streets-and-weather) · [Interface](#interface) · [Production notes](#production-notes)

## What is in play

This is a **production specification** for [#648](https://github.com/albalaeff/Everest-Game/issues/648). Each row describes a target performance. Only credit a clip as shipped after checking the merged revision in the game. Timings are proposed production ranges unless a named source or a shared interaction supplies the timing.

- The [baseline](https://github.com/albalaeff/Everest-Game/tree/1c541dae8c4269a4b18331093912b5dd53772494/godot/src/Kathmandu) has 64 loadable adult scenes, distance-sampled walking, a final standing pose, blinking, an active airport taxi, traffic circuits and four suspension rays on the expedition car. A scene count is different from a count of performances. The [first-visit guide](../godot/KATHMANDU.md) identifies the playable shops and landmarks.
- The [standing motion change](https://github.com/albalaeff/Everest-Game/commit/7f07c1671932b0c73912a8d4aca68f44e72c55ab) uses four breathing clips and four blink profiles. [Daily routines](https://github.com/albalaeff/Everest-Game/pull/650), [passport](https://github.com/albalaeff/Everest-Game/pull/646), [grades](https://github.com/albalaeff/Everest-Game/pull/649) and [valley wildlife](https://github.com/albalaeff/Everest-Game/pull/647) have their own acceptance checks. Check the linked revisions when combining them.
- Use this inventory at actual, reachable places. Additional districts, age-specific rigs, species, vehicles, tools and weather are conditional on their supporting geometry and systems. Never dress an unrelated person, landmark or animal as a substitute.

**Reading the tables.** A loop exits on a supported beat. A one-shot runs once per accepted event. A blend continuously follows a speed, target or state. Arrows mark entry, sustained action or contact, then release. The last column gives three distinct performances or physical responses. For each eligible NPC give every core action three to five compatible takes. Changing only phase, mirror or tempo does not count. A variant requiring a prop, role, consent or cultural context is available only when that condition is true. Provide equivalent takes with the actual equipment before shipping.

## People

### Locomotion and support

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Pedestrian | Start walking | blend | Shift over stance foot for 0.18–0.32 s → release opposite heel → match first contact to travel direction. | Direct push, glance and step, side clearance before turning |
| Pedestrian | Walk | loop | Accept heel or midfoot load → pass hips over support through a 0.9–1.4 s stride → roll off toe into next support. | Relaxed arm swing, purposeful close swing, wary short stride |
| Pedestrian | Run | loop | Tip from ankles → alternate brief contacts and flight over a 0.55–0.85 s stride → lengthen support to brake. | Easy jog, hurried acceleration, guarded run with bag |
| Pedestrian | Slow to stop | blend | Look at destination → shorten last two steps over 0.45–0.9 s → let trailing foot collect and chest settle. | Even halt, offset stance, side-on arrival |
| Pedestrian | Turn in place | blend | Lead with gaze → unload one foot and step around in 0.35–1.2 s → square second foot. | Quarter turn, two-step reversal, tight-space shuffle |
| Stationary adult | Breathe and settle | loop | Capture supported stand → play chest lift and delayed shoulders → return through neutral before changing take. | Quick quiet breath, two-stage shoulder rise, longer irregular recovery |
| Stationary adult | Change support | blend | Check available width → translate hips laterally over 0.7–1.5 s → soften unloaded knee and hold. | Heel ease, weight onto near leg, gather stance before moving |
| Stair user | Ascend | blend | Scan tread → plant whole available sole and drive through lead leg over 0.5–1 s → clear trailing toe. | Alternating ascent, one tread at a time, rail assist |
| Stair user | Descend | blend | Approach edge → lower pelvis by bending supporting knee for 0.45–0.9 s → accept load below before lifting rear foot. | Forward descent, sideways narrow step, rail-supported descent |
| Market walker | Cross uneven stone | blend | Find viable contact → raise toe and land on stable stone in 0.5–0.85 s → settle ankle without rolling through the edge. | Short reach, split-level stance, route around gap |
| Walker in rain | Cross mud | blend | Shorten reach → widen support and load flat over 0.6–1 s → heel peels free with material drag. | Test with toe, skirt rut, recover shallow slip |
| Crowd member | Yield and pass | blend | Read converging path → narrow shoulders over 0.3–0.7 s while side-stepping → restore width after clearance. | Give way at shop, trail partner, pass side-on |
| Porter | Carry with namlo | loop | Seat forehead strap and establish balance → short supported steps over 1.1–1.7 s per stride → stop under load before unloading. | Steady level carry, measured uphill drive, cautious downhill braking |
| Porter | Rest a doko | one-shot | Set tokma tip on stable ground → lower basket onto support over 1–2 s → recover tension before moving stick. | Brief pause, longer strap adjustment, steady basket with free hand |
| Older adult | Walk with stick | loop | Place tip on clear ground → coordinate stick and assisted step over 1.3–2 s per stride → unload before advancing tip. | Light touch, deliberate support, pause before kerb |
| Child | Run | loop | Pick a clear path → short fast contacts with light flight for a 0.45–0.75 s stride → collect feet before stop. | Race beside friend, run to adult, quick curved run |
| Child | Skip | loop | Step then hop on same foot → change lead and repeat over 0.9–1.5 s → return to walking. | Low hop, broad swing, short skipping burst |
| Monk or other pilgrim | Walk kora | loop | Join a clear gap → walk clockwise with stupa at right for a 1.1–1.6 s stride → peel away without cutting across others. | Unhurried circuit, measured pause, gentle drift toward reachable wheel |
| Visitor | Look around | blend | Acquire a real point of interest → eyes then head turn over 0.18–0.55 s → torso follows only if feet can adjust. | Shop window, upper-storey sign, companion behind |
| Visitor | Check map | one-shot | Clear walking lane and unfold → trace route for 2–6 s → refold and look up before stepping. | Trace with finger, orient map to street, share view with companion |
| Visitor | Stop suddenly | blend | Notice obstacle → brake over 0.25–0.6 s with catch step → balance baggage and either resume or yield. | Close queue gap, miss a turn, yield to crossing child |
| First-person traveller | Stop and look back | blend | Decouple look from body → step hips around after 0.3–0.7 s if space permits → settle gaze and trailing case. | Shoulder check, two-step landing pivot, narrow turn with parked case |

### Face, hands and secondary motion

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Face | Blink | one-shot | Lower lids together over 0.07–0.11 s → hold briefly → reopen over 0.15–0.24 s. | Partial blink, quick full blink, slower full blink |
| Eyes | Fixate and redirect | blend | Select visible target → eyes lead neck by 0.06–0.15 s → hold until relevance falls, then return. | Read product, track partner, check approaching vehicle |
| Speaker | Lip-sync | blend | Anticipate active speech by up to 0.08 s → weight jaw and lip shapes across adjacent phonemes → release on pause. | Soft reply, projected call, low conversational voice |
| Face | React | blend | Notice event → shape brow, cheek and mouth over 0.2–0.6 s → let response fade through a listening pause. | Recognition, uncertainty, patient concern |
| Hand | Grip a real object | blend | Spread fingers to object width → seat palm and close in 0.15–0.4 s → open fingers before wrist retreats. | Pinch edge, wrap handle, palm support |
| Hair and clothing | Follow the wearer | blend | Read head or body acceleration → let ends lag 0.08–0.25 s → damp into gravity and wind. | Short hair tips, tied hair, loose sleeve |
| Load and straps | Settle after a stop | blend | Anchor strap ends → permit small inertial overtravel for 0.2–0.6 s → lose energy against the body. | Soft shoulder bag, taut basket strap, daypack webbing |

## Work and social performances

### Food, tea and trade

Times describe a performance beat or a single repeat. The state of the batch, sale or conversation determines when it ends. An interrupted pour rights the vessel before releasing it.

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Momo cook | Fill and pleat momos | loop | Cup wrapper → spoon filling and pinch seam over 5–9 s → set on a free tray spot and release. | Crescent pleats, gathered crown, double pinch on a weak seam |
| Momo cook | Steam and serve a batch | one-shot | Seat tray and cover → at batch ready, tilt lid away and vent for 1.5 s → lift cooked pieces onto plate. | Lift single tier, swap stacked trays, portion last few with tongs |
| Tea seller | Pour tea | one-shot | Brace kettle and align spout → tilt through a 1.6–3 s stream → stop flow, set kettle down and slide cup across. | Low single pour, split between glasses, short top-up |
| Sel roti cook | Fry sel roti | loop | Stir and scoop → pour one continuous ring over 1–2 s, wait for the set and turn with tool → drain over pan and stack. | Cupped palm, spouted vessel, small ring with early cutoff |
| Produce seller | Weigh goods | loop | Seat pan and clear hands → add or remove a scoop over 1.2–2 s and let scale settle → tip measured goods into bag. | Small top-up, remove excess, split a large order |
| Cashier | Count money | loop | Square notes in one hand → peel a note every 0.4–0.8 s → square again and pass change after recipient reaches. | Thumb fan, lay notes on counter, separate denominations and recount |
| Buyer and seller | Bargain | blend | Indicate item → exchange 1–3 s offers with a listening gap → accept and reach for goods or withdraw. | Finger count, compare two bundles, slide one item back |

### Household and workshop

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Shopkeeper | Sweep threshold | loop | Lower bristles → shift through a 0.8–1.5 s loaded arc → lift for return and finish at the dust pile. | Wide pull, short corner flick, gather into pan |
| Resident | Carry water | blend | Grip and brace before lift → counterbalance vessel through each support change, liquid settles 0.5–1 s after stop → lower onto support. | Two equal pails, offset single pail, pot against hip |
| Resident | Wash clothes | loop | Immerse fabric → scrub folded layers for 1–2 s against basin → rinse, wring and place in basket. | Palm rub, short board strokes, work along long hem |
| Resident | Hang laundry | loop | Unfold damp cloth → drape and secure in 2–4 s → test hold, release weight into line and reach down. | Pin two corners, fold towel over line, straighten a sleeve |
| Patan metalworker | Hammer repoussé | loop | Fix sheet in pitch and locate tool → tap back of sheet at 0.25–0.6 s per strike → lift hammer, shift point and inspect relief. | Broad shaping taps, tight curve, light finishing taps |
| Woodworker | Carve timber | loop | Clamp stock and set edge → cut with the grain for 0.7–1.6 s → clear tool and brush shavings aside. | Two-hand push, mallet tap, shallow paring pass |
| Weaver | Weave cloth | loop | Open shed → pass shuttle, change shed and beat weft over 1.5–3 s → check edge tension before next pass. | Long throw, short hand pass, stop to correct selvedge |

### Devotional activity

Keep acts independent and site-specific. At Boudha the stupa stays on the participant’s right. Skip unreachable wheels. Avoid assigning the same worship sequence to everyone or staging private ceremonies as ambient loops.

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Kora participant | Spin prayer wheel | blend | Enter reach along the clockwise path → brush rim tangentially for 0.2–0.5 s → release fingers and let wheel coast. | Single brush, successive light touches, pause to turn one wheel at hand height |
| Worshipper | Light butter lamp | one-shot | Steady taper → touch wick for 0.8–2 s until flame catches → withdraw without crossing lit rows. | Near lamp, shield from draught, relight after failed catch |
| Worshipper | Offer flowers | one-shot | Lift flowers from tray → lower to permitted surface over 1–2 s → open fingers, leave flowers supported and withdraw. | Single blossom, loose petals, lay a small garland |
| Worshipper | Pray quietly | loop | Settle on support → hold through 4–7 s breath cycles → lower hands before leaving. | Standing palms together, seated stillness, quiet pause with beads |
| Worshipper | Bow | one-shot | Establish balance → hinge and pause for 0.6–1.4 s → unfold over planted feet. | Small head dip, upper trunk inclination, sustained bow with palms together |
| Temple visitor | Ring temple bell | one-shot | Reach suitable bell → displace clapper and release in 0.4–0.9 s → lower hand as resonance decays. | Low reach, raised elbow, short cord pull on a fitted bell |

### Social encounters and seating

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Greeter | Namaste | one-shot | Orient to partner → meet palms at chest for 0.6–1.5 s → separate and resume prior task. | Brief acknowledgment, slight inclination, delayed returned gesture |
| Acquaintances | Shake hands | one-shot | Offer and wait for acceptance → align palms and share a 0.7–1.4 s grip → open fingers before separating. | Single pump, still clasp, two small pumps |
| Two speakers | Argue | blend | Square toward issue → alternate 1–3 s gestures with listening beats → lower hands and restore distance. | Open palm objection, indicate disputed item, restrained folded-arm reply |
| Listener | Laugh | one-shot | Inhale → release 1–3 uneven pulses over 0.7–2 s → settle shoulders on exhale. | Closed chuckle, hand near mouth, forward fold and recovery |
| Tea companions | Gossip | blend | Turn into shared space → trade 2–5 s turns with partner response → lean out or resume tea. | Confidential lean, amused retelling, listening pause with cup held |
| Waiting customer | Queue | blend | Join at free tail position → hold until space opens, advance over 0.6–1.5 s → settle behind next person or approach counter. | Compact shuffle, gather bag before advancing, half-turn to companion then rejoin |
| Local guide | Point directions | one-shot | Locate actual route → indicate first turn for 1–2 s → retract after listener responds. | Open hand sweep, elbow tucked in a crowd, trace two successive turns |
| Waiting passenger | Hail taxi | one-shot | Find approaching cab from kerb → raise arm for 1–2 s → lower on acknowledgment or missed pass. | High still palm, brief outward sweep, low signal to nearby driver |
| Diner | Sit down | blend | Align back of legs with seat → shift hips back and lower over 0.8–1.6 s → load seat before freeing hands. | Brace armrest, scoot onto bench, turn sideways onto stool |
| Diner | Eat | loop | Stabilise dish → bring one portion to lips, withdraw and chew over 4–9 s → return hand or utensil to plate. | Forked momo, spoonful of broth, small piece taken by hand |
| Diner | Stand up | blend | Set down food and draw feet in → lean over feet and unload seat over 0.8–1.6 s → extend hips and settle before moving. | Push off armrest, hands on knees, rise from high stool |

### Arrivals and luggage

The [lane 03 proposal](https://github.com/albalaeff/Everest-Game/pull/646) supplies the desk timing below. Its shared contacts stay fixed across the proposed takes. Save success alone permits the barrier to open. On cancellation restore a single booklet to its owner. [Luggage](https://github.com/albalaeff/Everest-Game/issues/608) keeps one case throughout. Match the hinge and wheel takes to the actual fittings. A blocked lift returns the case to its last stable support.

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Traveller | Present passport | one-shot | Free hand from parked case → draw booklet from hip pouch → meet officer’s right hand at 3.20 s before releasing. | Thumb finds edge, steady pouch with free hand, rotate cover outward |
| Officer | Inspect and scan passport | one-shot | Receive at 3.20 s → open with left hand, read spread, position on reader and check computer → close and meet returning hand at 10.40 s. | Trace page edge, adjust spread angle, steady spine before closing |
| Traveller | Recover passport | one-shot | Reach toward return → secure at 10.40 s → clear officer’s grip and stow by 13.50 s. | Check cover, guide pouch opening, press flap closed |
| Traveller | Take suitcase handle | one-shot | Brace grounded case → press catch and extend over 0.6–1 s → confirm detent before loading grip. | Overhand grasp, brace case with knee, steady shell with second hand |
| Traveller | Roll and park suitcase | blend | Take up slack → tow with wheel travel matched to floor distance → brake over 0.4–0.9 s, stand case on supports and release. | Pull behind, guide alongside on four casters, pivot into desk-side space |
| Traveller | Open luggage compartment | one-shot | Park case clear of hatch → release latch and guide hinge for 1.2–2 s → remove hand once supported. | Centre grip, offset step clear of arc, follow edge to full height |
| Traveller | Load suitcase into trunk | one-shot | Retract handle, bend and grip both sides → lift over sill in 1.5–2.5 s → transfer onto cargo floor, slide clear and release. | Base-first tip, level two-hand lift, turn lengthwise on sill |
| Traveller | Close luggage compartment | one-shot | Check case and hands clear → draw hatch down over 1–1.8 s → release outside pinch zone and confirm latch. | Two-hand start, inner pull then outer push, one-hand guided close |

### Performance references

- [Nepal Tourism Board etiquette](https://trade.ntb.gov.np/travel-essentials/cultural-etiquette/) and [Bauddhanath, section 1.12](https://trade.ntb.gov.np/tourist-destination/pilgrimage-sites-2/) support joined palms and clockwise wheel circuits. Confirm site-specific offerings, tools and gestures locally before baking.
- [The Kathmandu Post on sel roti](https://kathmandupost.com/food/2019/10/25/getting-to-know-selroti) describes releasing batter from the heel of a cupped hand. [Frying chapter, 03:35](https://www.youtube.com/watch?v=rVT2AY9LARw&t=215s) is a cooking reference.
- [Nepali Times on Patan workshops](https://nepalitimes.com/preserving-patan-post-earthquake) describes pitch support and working the reverse. [Workshop footage, 05:34 and 06:12](https://www.youtube.com/watch?v=AnBZacTTk-8&t=334s) separates workshop context and technique.
- [Asan morning reporting](https://kathmandupost.com/miscellaneous/2017/12/02/the-morning-air) places tea and newspaper conversations beside opening stalls. [Asan and Indra Chowk walk, 02:25 and 13:35](https://www.youtube.com/watch?v=cTXABHfbDSY&t=145s) gives district references.

Video times are publisher chapter markers. Durations outside lane 03 are authored starting points. Footage is reference only and supplies no licensed animation tracks.

## Animals

The street dogs, cows and calves are built: see [Kathmandu's dogs and cows](kathmandu-animals.md).

### Street dogs

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Dog | Walk | loop | Nose leads → four separate paw beats in 0.8–1.2 s → shorten steps before a stop. | Loose patrol, wary sidestep, head-low search |
| Dog | Trot | loop | Push from behind → alternate diagonal pairs every 0.24–0.36 s → load forepaws to brake. | Easy straight, bank around a cart, brief catch-up |
| Dog | Sniff | blend | Catch scent → sweep muzzle just above the target for 1–3 s → follow or lift to sample air. | Drain edge, bag seam, fading ground trail |
| Dog | Scratch | one-shot | Sit onto one hip → brace front paws and rake behind ear for 1–2 s → replant hind paw and shake. | Ear flick, collar itch, long neck scratch |
| Dog | Sleep | loop | Circle and fold elbows → breathe through ribs and flank over 3–5 s → ear turns before head lifts. | Curled nose, stretched side, chin on paws |
| Dog | Bark | one-shot | Orient ears and brace → time chest thrust, jaw and sound to one 0.2–0.45 s pulse → listen. | Single alert, paired warning, retreating call |
| Dog | Follow food | blend | Locate food → trail its last reachable point in 1–3 s bouts → stop short and sniff or lose interest. | Follow a moving bag, arc around a stall, retrace crumbs |

### Rhesus macaques

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Rhesus macaque | Traverse | loop | Inspect ledge → alternate hand and foot plants over 0.65–1.0 s per cycle → sit back to scan. | Low wall, branch fork, stair edge |
| Rhesus macaque | Climb | loop | Test a hold → pull and drive from a hind foot over 0.5–0.9 s per reach → swing hips onto support. Tail stays free. | Trunk hug, ledge mantle, side scramble |
| Rhesus macaque | Leap | one-shot | Fix landing and compress for 0.2–0.4 s → launch on a gravity arc → catch, flex and bring hind feet through. | Gap crossing, rising shelf, short drop |
| Rhesus macaque | Steal food | one-shot | Check escape → brace one hand and snatch one loose morsel in 0.3–0.6 s → withdraw on confirmed grip. | Lateral scoop, overhead reach, aborted grab |
| Rhesus macaque | Groom | loop | Partner presents fur → part and pick with fingertips in 1–3 s clusters → release when partner turns. | Shoulder inspection, back comb, self-groom forearm |
| Rhesus macaque | Fight over space | one-shot | Stare and stiffen → exchange a lunge and recoil over 0.5–1.2 s → separate to different perches. | Threat and yield, checked swat, short chase |

### Cattle and yard animals

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Cow | Slow walk | loop | Shift off leading hoof → four weighted hoof contacts per 1.3–1.9 s cycle → gather hind legs. | Straight amble, wide turn, tentative gutter crossing |
| Cow | Chew cud | loop | Relax neck → roll jaw laterally every 0.8–1.2 s → pause to swallow. | Standing with ear flick, lying upright, head turned to shade |
| Cow | Lie down | one-shot | Test clear ground → fold forelegs onto carpi then lower hindquarters over 4–7 s → settle on sternum. | Left hip tuck, right hip tuck, extended foreleg after settling |
| Cow | Rise | one-shot | Bring knees under chest → lunge head forward and lift hindquarters in 3–6 s → straighten forelegs in turn. | Direct rise, preparatory rock, pause before first step |
| Cow | Block traffic | blend | Enter a clear gap → stand across the lane for 3–8 s while traffic yields → step clear along a reserved exit. | Look back, pause mid-crossing, follow herd mate |
| Goat | Pick a path | loop | Dip muzzle → place split hooves individually through a 0.8–1.2 s walk cycle → gather on sound footing. | Level walk, short descent, uphill push |
| Goat | Step onto a ledge | one-shot | Sight edge → plant forehooves and drive hindquarters up in 0.6–1.1 s → rebalance with neck. | One step, offset forefeet, small hop |
| Goat | Browse | loop | Stretch neck → grasp leaves with mobile lips and tug for 0.6–1.5 s → chew as the stem springs back. | Low shoot, sideways nibble, high reach |
| Goat | Startle | blend | Prick ears → plant, lift head and turn for 0.4–1 s → backstep or resume browsing. | Freeze, sideways hop, turn toward herd |
| Hen | Walk | loop | Look ahead → alternate feet and hold the head steady between thrusts over 0.45–0.75 s → gather toes. | Slow search, quick crossing, curved approach |
| Hen | Scratch ground | loop | Brace on one foot → rake loose litter backwards for 0.3–0.6 s → step back and inspect. | Single scrape, repeated same foot, alternating digs |
| Hen | Peck | loop | Fix a grain → dart beak to its exact point in 0.15–0.3 s → raise head to swallow or search again. | Single grain, scattered seeds, pull a leaf |
| Hen | Dust bathe | loop | Settle into dry soil → roll shoulder and flick loose dust through feathers over 2–4 s → stand and shake. | Shallow shuffle, side roll, wing flutter |

### Pigeons, kites and shelducks

The shelducks and kites are built: [how they are made and live](kathmandu-birds.md).

[Valley wildlife work](https://github.com/albalaeff/Everest-Game/pull/647) provides a design context for airborne flocks, soaring kites and swimming pairs. Close ground contacts need separate leg, foot and neck controls. Preserve individual flight phase outside the camera view.

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Rock pigeon | Flock takeoff | one-shot | Crouch → push off and drive hard downstrokes for 0.4–0.7 s → join a clear flight lane. Stagger by distance from disturbance. | Vertical burst, forward launch, roof-edge drop |
| Rock pigeon | Flock flight | loop | Join a neighbour → beat wings over 0.14–0.22 s per cycle with tips lagging shoulders → bank away to keep spacing. | Close a gap, coast briefly, split around a roof |
| Rock pigeon | Land | one-shot | Reserve perch → pitch up, fan tail and lower feet over 0.5–0.9 s → absorb on toes before folding wings. | Ledge grip, paving hop, go around if crowded |
| Rock pigeon | Peck | loop | Sight grain → thrust beak down for 0.15–0.3 s and retract → turn one eye toward the next target. | Isolated seed, clustered grain, interrupted by footsteps |
| Rock pigeon | Bathe | loop | Wade into shallow water → crouch and scoop water with wings for 1–3 s → step out and shake. | One wing dip, two-sided splash, low breast soak |
| Black kite | Soar | blend | Enter lift → bank on extended wings and trim with tail for 6–15 s → roll level to glide away. | Tight rising circle, drifting broad turn, straight slope lift |
| Black kite | Regain speed | one-shot | Lose lift → flex wrists on recovery and drive 2–4 beats over 1–2 s → spread primaries to glide. | Shallow correction, strong climb, turn exit |
| Shelduck | Paddle | loop | Face the reach → alternate webbed feet over 0.7–1.2 s per cycle → coast and let the wake decay with water-relative speed. | Pair following, asymmetric turn, hold against flow |
| Shelduck | Dabble | one-shot | Slow near shallows → dip bill and tip body for 0.8–2 s → lift, shed drops and resume paddling. | Surface skim, neck dip, brief upending |

### Animal movement references

Use [dog force measurements](https://pubmed.ncbi.nlm.nih.gov/10574733/), [Kathmandu macaque observations](https://elibrary.tucl.edu.np/items/fc8c38de-b766-452b-9a85-2079c2f88a9d), [cattle rising posture](https://afs.mgcafe.uky.edu/sites/afs.ca.uky.edu/files/observing_dairy_cattle_in_freestalls.pdf), [goat slope trials](https://pmc.ncbi.nlm.nih.gov/articles/PMC9776361/) and [hen foraging observations](https://www.sciencedirect.com/science/article/abs/pii/S0168159113002438) to review support and behaviour. Compare [pigeon braking](https://pubmed.ncbi.nlm.nih.gov/20435815/), [kite tracks](https://pmc.ncbi.nlm.nih.gov/articles/PMC5526945/) and [ruddy shelducks feeding in Bhutan](https://www.youtube.com/watch?v=cFc-hsHEwZo). Timings above are animation targets. The shelduck footage supplies behavioural reference only.

For motion reuse, inspect [dudecon’s pigeon](https://sketchfab.com/3d-models/animated-bird-pigeon-797d27b68af3453e865149435df6aa30) for launch, flap, glide, landing and idle and [Artsiom Savelyeu’s dog](https://sketchfab.com/3d-models/free-shar-pei-animated-dog-ed151fd59a894b3290d9eee3f716f0bf) for walking and seated or standing rest. Both listings show CC Attribution. Retain creator, title, source, applicable licence link and changes. Quaternius offers animated CC0 [cow](https://poly.pizza/m/26zM1outCr) and [chicken](https://poly.pizza/m/Z3RCoCYss4) rigs. These are candidates. Inspect the downloaded licence, skeletons and individual clips before use. Verify foot contacts on the final anatomy and author missing behaviours from reference.

## Vehicles

Use the [vehicle guide](vehicles.md) for physics checks. The drivable 4×4, rank taxi and through traffic have separate controllers. Sample their actual wheel and body transforms. The other classes below require suitable vehicles, contact geometry and riders. Door, exhaust and conductor actions apply only to vehicles fitted for them.

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Expedition 4×4 | Suspension travel | blend | Follow four ray contacts → load and rebound by actual suspension travel → damp back to ride height. | Diagonal kerb, full-width crest, loaded stop |
| Expedition 4×4 | Brake dive and recovery | blend | Brake force rises → follow measured pitch and load transfer → settle when speed stabilises. | Light pedal, emergency stop, downhill hold |
| Driver | Steer and look through turn | blend | Look toward exit → grip rim at moving sockets through turn → unwind wheel and hands together. | Small correction, junction turn, reverse parking |
| Occupant | Enter and leave | one-shot | Check door arc → open, pivot and transfer through seat over 1.8–3.5 s → clear feet and shut door. | Kerb-height pickup, level ground, tight neighbouring car |
| Vehicle wheels | Roll and steer | blend | Establish rolling contact → integrate signed hub travel divided by rolling radius in radians → stop at last angle. | Inside turn, outer arc, reverse roll |
| Through traffic | Ride a grade | blend | Front axle reaches break → sample both axles at their actual positions → body settles without wheel lift. | Bridge approach, patched lane, shallow junction |
| Motorbike | Pull away and bank | blend | Ground supporting foot → catch balance, raise foot to peg and lean into arc → straighten before stop. | Gentle pull-away, low-speed weave, broad turn |
| Motorbike | Brake and support | blend | Rider braces → fork compresses with braking → extend supporting leg only near halt. | Rolling yield, firm stop, two-foot hold on uneven surface |
| Taxi | Pull in and dwell | blend | Signal and check kerb → slow parallel to edge, stop and settle → rejoin only after door closes and lane clears. | Short pickup, wait behind queue, abandon occupied bay |
| Taxi | Passenger door | one-shot | Release latch when clear → swing over 0.6–1.2 s, hold through boarding → close and latch once. | Wide kerb opening, narrow opening, pause for bag |
| Microbus | Pull up and settle under load | blend | Feather brake → front compresses, cabin rocks gently as passengers shift → level out at departure. | Empty, standing passengers, uneven kerb |
| Microbus | Slide door | one-shot | Unlatch outward → slide on rail over 0.7–1.4 s → hold at stop and reverse only on clearance. | Full travel, interrupted close, check latch twice |
| Conductor | Announce and board | blend | Brace on rail at rest → call route and indicate entrance for 1–3 s → check last foot, step inside and secure door. | Call to waiting group, guide luggage, signal driver |
| Cycle rickshaw | Pedal and coast | blend | Load pedal → alternate knee extension with crank angle and chain drive → coast with crank still. | Seated start, uphill stand, freewheel |
| Cycle rickshaw | Turn with passenger | blend | Check clearance → steer fork and shift torso against lateral load → settle passenger springs. | Empty U-turn, loaded corner, slow alley entry |
| Combustion engine | Exhaust | blend | Sample running state and air conditions → pulse faint plume on cold start or load change → advect and disperse. | Cold condensation, brief throttle change, warm clear outlet |
| Cab and body fittings | Rattle and settle | blend | Road impulse excites mount → vibrate with limits for 0.15–0.8 s → damp to rest. | Loose mirror, handle, suspended ornament |
| Body panel | React to impact | one-shot | Use accepted contact → short local flex and trim shake over 0.12–0.45 s → settle with existing cosmetic state. | Glance along side, square bumper contact, separate second hit |

**Wheel check.** Accumulate each wheel’s signed path around curves. Use actual angular velocity when slipping. A wheel of radius 0.38 m rolls one turn in about 2.388 m without slip. Looping a route must preserve the residual angle. Reset history at teleport or recovery. Measure suspension from physical travel only once. Tie passenger feet to the bus floor while moving. No cycle rickshaw exhaust, engine shake on a parked bicycle or ornamental bounce over smooth tarmac.

## Streets and weather

### Flexible and mechanical props

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Prayer flags | Catch a gust | blend | Pin line and sewn edge → wave runs to free corners with delayed neighbours → sag under gravity. | Sheltered flutter, gust along string, damp heavy release |
| Hanging sign | Swing | blend | Load real bracket → swing about chain or hinge for 1–4 s → damp without entering wall. | Passing bus wake, wind gust, shutter vibration |
| Overhead wires | Sway | blend | Fix pole and junction points → bow slack spans with delayed lateral motion → return to sag. | Short taut lead, heavy bundled span, loose service drop |
| Laundry | Dry on line | blend | Pin at pegs → gust lifts hem after body → fold back against weight of fabric. | Heavy wet sheet, light shirt, sleeve tangling then dropping |
| Curtain | Billow | blend | Keep rail fixed → open doorway draws hem through a 0.6–2 s arc → fall clear of threshold. | Narrow gap, hand pull, cross-draught |
| Awning | Flex | blend | Preserve frame → pressure lifts fabric between supports → valance ripples once after release. | Taut canvas, pooling rain, shopfront gust |
| Shop shutter | Open or close | one-shot | Grip rail and unlock → lift or pull slats along guides in 2–5 s → engage stop before letting go. | Half-open setup, full opening, interrupted closure |
| Prayer wheel | Coast after touch | blend | Receive tangential impulse at contact → spin around spindle → lose speed through bearing friction. | Short push, consecutive touches, residual spin |
| Hanging bell | Swing and ring | blend | Transfer hand or cord impulse → clapper contacts wall once per real strike → decay through smaller arcs. | Light touch, larger pull, second contact during swing |
| Balance scale | Settle | blend | Weight changes → pan deflects with load for 0.4–1.2 s → settle before reading. | Scoop added, goods removed, bag lifted |
| Tea and water | Pour and slosh | blend | Accelerate vessel → free surface lags, stream starts at lip crossing → volume transfers and last drops separate. | Thin tea stream, near-full bucket, abrupt stop |
| Tree canopy | Move in wind | blend | Anchor trunks → branch bend precedes leaf flutter → spring back at different rates. | Sheltered courtyard, roadside wake, exposed ridge |

### Light, air and water

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Electric lamp | Start and settle | one-shot | Switch on → small intensity dip over 0.15–0.4 s → steady illumination. | Warm filament rise, aged tube warm-up, immediate LED |
| Thamel neon | Illuminate frontage | blend | Shop opens at dusk → letters brighten with slight ballast variation → hold steady and dim at closing. | Whole sign, sequential sections, faint ageing segment |
| Candle | Flicker | blend | Wick catches → lean luminous core along local flow → shorten, extinguish and leave smoke. | Still room, doorway draught, shielded flame |
| Butter lamp | Burn | blend | Light at wick → low flame bends above bowl and casts local glow → diminish at fuel loss. | Single sheltered wick, nearby hand shields, gust crossing a row |
| Incense | Curl and disperse | loop | Emit only at lit tip → rise in thin column, then curl in crossflow over 2–6 s → dissipate below roof. | Still alcove, passing person, courtyard air |
| Momo steamer | Release steam | blend | Leak around lid → lift releases denser plume for 0.6–2 s → fade as lid reseats. | Small seam, full vent, second tier removed |
| Dry road | Raise dust | one-shot | Read dry tyre or foot impulse → ground-hugging burst trails source for 0.4–2 s → settle downwind. | Heel scuff, cycle tyre, bus wake |
| Puddle | Ripple | one-shot | Intersect water surface → spread rings with fading amplitude over 0.3–1.4 s → clip at bank. | Drop, boot displacement, tyre wake |
| Monsoon | Rain and runoff | blend | Ramp wetness and shelter mask → slant drops in wind, collect along eaves → taper to drips and drying. | Fine shower, heavy crosswind, receding rain |
| Marigold | Shed petals | one-shot | Detach only from handled flowers or loosened garland → tumble for 0.5–2 s → settle on paving or float. | Dropped petal, disturbed garland, damp clump |
| Bagmati | Flow around obstacles | blend | Take local direction → split surface streaks at piers and banks → rejoin downstream. | Quiet edge, faster channel, brief rain swell |
| Valley sky | Cloud shadow | blend | Advance with city weather → soften sun and shadows over 5–30 s → recover without exposure jump. | Broken cloud, low monsoon layer, dusk haze |

Wind is one spatial field sampled at the object, attenuated by buildings and modified by passing traffic. A sign, smoke plume and flag in one gust should agree on direction and differ in inertia. Stop rain under intact roofs, steam from cold pots and dust on wet ground. Feed matching events to positional sound once, including clapper contact, pan movement, slat stop and tyre splash. Avoid synchronised flashing, screen-wide brightness pulses and sound without a source.

## Interface

The game state changes first. Keep text readable from the first frame and leave hitboxes fixed. Use the existing input and focus ownership, menu pause behaviour, language and contrast guidelines. A reduced-motion presentation uses a steady outline, instant text and the same state cue. No camera kick, repetitive flashing, compulsory wait or extra meter.

| Subject | Animation name | Type | Performance and contact | Three takes |
|---|---|---|---|---|
| Interaction prompt | Enter or lose range | blend | Valid target appears → opacity settles in 90–140 ms → clear as soon as use becomes invalid. | Desk, vehicle, shop |
| Menu focus | Change selection | one-shot | Move focus immediately → highlight settles over 80–120 ms → stop on latest input. | Single step, held repeat, pointer hover |
| Passport panel | Show progress | blend | Begin on accepted action → show current physical step → indicate clearance only after return, stow and save. | Check in progress, cancellation, retry after failed save |
| Map | Set destination | one-shot | Select real destination → accent first route segment over 120–180 ms → hold static route until reroute. | On foot, driving, newly parked vehicle |
| Checkout | Confirm purchase | one-shot | Check stock and funds → on saved purchase accent receipt and balance together for 150–240 ms → retain saved state or show refusal with unchanged funds. | New purchase, already owned, insufficient funds |
| Inventory | Reveal item | one-shot | Open on actual contents → accent newest saved line for 180 ms if present → settle on list or empty message. | Tool, consumable, empty list |
| Notice | Acknowledge result | one-shot | Display result immediately → hold for existing notice duration → soften final 150 ms unless replaced. | Receipt saved, save failed, destination set |
| Pause and resume | Return control | one-shot | Freeze world immediately → settle panel opacity over 100 ms → restore view and pointer on explicit resume. | Manual pause, focus loss, recovery |

## Production notes

### Connecting current work

| Work | Where to apply the direction | Check at the point of use |
|---|---|---|
| [City surfaces and actors #598](https://github.com/albalaeff/Everest-Game/issues/598) | Sample actual ground under feet, tyres, foliage roots and door thresholds. Keep upper-body motion independent of ground alignment. | Cross the bridge in both directions. Recheck contact after changing terrain or replacing a vehicle. |
| [Durbar to Asan #599](https://github.com/albalaeff/Everest-Game/issues/599) | Fit seller, scale, bag, money and buyer to one counter. Align canopy and signs with real fixings. | Cancel an exchange midway. Count exactly one bag and ensure a clear return path. |
| [Ambience #604](https://github.com/albalaeff/Everest-Game/issues/604) | Trigger footsteps, bells, engine, shutter and cup sounds from contact events. | Walk indoors and out. Check one sound per contact through a blend and no rain splashes indoors. |
| [Impact #605](https://github.com/albalaeff/Everest-Game/issues/605) and [handling #606](https://github.com/albalaeff/Everest-Game/issues/606) | Keep cosmetic shake on fittings. Wheel travel, pitch and steering follow existing physics. | Compare parked, braking, reverse, grade, recovery, brush, sustained contact and separated re-hit. |
| [Passport #607](https://github.com/albalaeff/Everest-Game/issues/607) and [traveller #608](https://github.com/albalaeff/Everest-Game/issues/608) | Reserve right hand for booklet, park case first and reacquire handle after stow. Keep existing camera and clearance logic. | Inspect both grip changes, cover hinge, scanner dwell, cancellation, save failure, retry and reload. One booklet, one case. |
| [Taxi #609](https://github.com/albalaeff/Everest-Game/issues/609) and [walking #610](https://github.com/albalaeff/Everest-Game/issues/610) | Use the actual left-traffic path. Let the passenger wait at the kerb and the driver check a gap. Drive gait by accepted travel. | Check approach, hold, departure, obstruction, tight turns, backward walking and camera views down and back. |
| [Daily routines #645](https://github.com/albalaeff/Everest-Game/issues/645) | The appointment chooses a task. Animation owns pose, never prices, navigation or time. Blend the same standing layer after settling, remove root oscillation, release before walking and pooling. | Watch a full clockwise circuit and an Asan sale. Verify feet during conversation, action interruptions, resume after rain and no duplicate trade. |
| [Standing cast #651](https://github.com/albalaeff/Everest-Game/pull/651) | Apply the four breathing takes to waiting actors. Both thighs descend from Bip01 Spine. Keep that bone out of additive breathing. | Inspect the lane and counters. Check lids, foot transforms and appearance before and after the rig returns to its pool. |

### Choosing and blending a performance

1. **Resolve the task first.** Reserve the target, available hands and a reachable standing or seated position. Choose a clip by rig, handedness, support leg, surface, load, destination and prop. A failed reach calls for another step, a new partner slot or a declined action. Never stretch an arm through a wall.
2. **Choose takes deterministically.** Seed a separate shuffled set by actor ID, action and occurrence. Avoid an immediate repeat across refills. Pick tempo and starting phase independently of the appearance and route random streams. Allow roughly ±6% tempo change for unconstrained motion. Start mid-cycle only when an event is already underway. Lock shared events to a common clock.
3. **Vary the mechanics.** Use actual leg length and shoulder clearance for step size and turns. A wide load constrains arm swing and passing space. A tired person takes longer to accept weight. Someone in a hurry focuses down the route and takes fewer observation pauses. Use age-appropriate proportions, reach and balance for children. An older person may walk without an aid. Fit the cane tip and hand to the chosen performance.
4. **Blend by support.** In a Godot AnimationTree, use ground speed and heading in a locomotion blend space. Keep explicit starts, stops, turns and seated transitions. Match left/right support and pelvis velocity before blending. Begin with 0.12–0.25 s for gait changes and 0.25–0.45 s under load. Shorten preceding steps if the destination falls between contacts. The body owns translation. Remove planar root travel from in-place clips after measuring the real stride. A blocked capsule stops cycle advancement.
5. **Lock the contacts.** Probe heel and forefoot on the same support, store their transform in support-local space, constrain ankle slope and pelvis height, then solve hip, knee and ankle. The current rigs need virtual forefoot markers. Release the heel before the toe on push-off. When a step exceeds reach, shorten or replan it. Keep the centre of mass over support during quiet holds and transfer momentum into the next landing during walking. Run and leap flight phases follow gravity.
6. **Layer the acting.** Sample base pose, then contact-preserving torso and arm motion, gaze, hand and foot IK, facial performance and cloth. Use elbow and knee targets. Keep a single object owner through socket handoff. Drive lips from recorded speech timing and language-specific sounds. Use jaw and lip bones on the current faces, keep a quiet mouth without speech and release eye targets behind obstructions. Settle hair and fabric against shoulders and baggage.
7. **Interrupt cleanly.** Before contact, yield and withdraw. After contact, finish the safe release or return the object to its previous support. A resume keeps event identity and ownership. On pooling remove actor-specific offsets. Recover from lost targets without double-selling, repeated sounds or a teleport.

**Example transition.** A tea customer decelerates at the bench, steps to face the cup, plants both feet, reaches back if a support exists, lowers until the seat carries the hips, then frees the hand and lifts the cup. A passing pedestrian can interrupt the approach. Once sitting, the customer puts the cup down before rising. The kettle, customer and cup never play unrelated loops.

### Twelve principles in the review

| Principle | Observable check |
|---|---|
| Squash and stretch | Compress knees, tyres and soft bags under weight. Hold bone lengths and rigid object volume. |
| Anticipation | A hand opens before grasp, a pigeon crouches before launch. |
| Staging | A player can see who holds the passport and which way the taxi will leave. |
| Straight ahead and pose to pose | Key the transfer poses. Integrate trailing fabric, smoke and loose parts forward between them. |
| Follow-through and overlapping action | The basket, shoulders and loose strap settle in that order where supported. |
| Slow in and slow out | Ease a reaching hand into contact and preserve the sharp impulse of hammer impact. |
| Arcs | Track a wrist, beak or kettle spout through its natural arc. Respect hinges and slide rails. |
| Secondary action | A guard checks the queue with the eyes while the chest continues breathing. |
| Timing | Inspect the split between preparation, force and recovery in real time. |
| Exaggeration | Separate silhouettes or lengthen a glance slightly for readability without adding false force. |
| Solid drawing | Check joint planes, mass, balance and silhouette from front, side and first person. |
| Appeal | Give each subject an intelligible intention and a distinct rhythm without caricature. |

### References and reuse

- [Microsoft’s Rocketbox library](https://github.com/microsoft/Microsoft-Rocketbox/tree/0943055db6ec570bcef9f2c8b41c9e5467c808f9/Assets/Animations) supplies compatible source material under [MIT](https://github.com/microsoft/Microsoft-Rocketbox/blob/0943055db6ec570bcef9f2c8b41c9e5467c808f9/LICENSE.md). Use [the standing conversion](https://github.com/albalaeff/Everest-Game/blob/7f07c1671932b0c73912a8d4aca68f44e72c55ab/docs/kathmandu-animation-sources.md) for precise file identities. The measured blink reference covers full and partial blinks with different closing and recovery speeds.
- Use the [measured clip selection](#measured-clip-selection) for walks, suitcase waits, document handling and conversational gestures.
- [Field measurements of Himalayan porters](https://pmc.ncbi.nlm.nih.gov/articles/PMC1635507/) include trunk rotation measured at 100 Hz. Use a coordinated forward inclination with restrained wobble. [Level walking measurements](https://pubmed.ncbi.nlm.nih.gov/27852764/) cover different loads and speeds. Neither establishes one universal city pace. Use the local references beside the tables to review hand positions, activity and district context. Confirm specific observances with practitioners. Keep cremation and intimate rites outside routine background activity.
- For each new donor record source revision, licence, credit, conversion, bone mapping, cadence, start and stop frames, prop constraints and contact markers. Keep library selection explicit so another clip cannot become the default walk. Preserve every required credit in the Windows build. Use original key poses when no licensed take fits.

### Verification

Check normal speed and step through frames at source and presentation rates. Compare standing, slow and fast movement, a pause and resume, two different arrival angles, tight clearance, interruption before and after contact, and return after leaving the area. Inspect a crowd with distinct actor phases. Test supported ground, kerbs, stairs, rain, obstructed doors and daylight changes where present.

Aim for zero visible slide. Flag planted-foot drift over 5 mm relative to its support, visible mesh penetration, shared handoffs over 10 mm apart, skipped ownership or double events for correction. Use these as review tolerances. Record measured results separately. Record the rig, commit, location, views, time range and any failed check. Verify pause, focus and UI with keyboard and mouse. Preserve the same meaning for both language settings where available. Review near and distant actors with the same simulation seed and report frame times separately from animation quality.

### Measured clip selection

Start with `m_walk_start` → `m_walk_neutral_03` → `m_walk_stop` on a compatible rig. Its hand and foot positions meet within 0.01 mm at the source joins. Check orientation and velocity before adopting it. The other walks need a contact-aware transition. Even the best sampled join for `f_walk_neutral_02` differs by 53 mm at one foot.

These 18 original source files are **candidates for retargeting**. They are separate from the four breathing takes. Names refer to files ending in `.max.fbx` in the pinned [XY](https://github.com/microsoft/Microsoft-Rocketbox/tree/0943055db6ec570bcef9f2c8b41c9e5467c808f9/Assets/Animations/all_animations_max_motextr_xy) and [static](https://github.com/microsoft/Microsoft-Rocketbox/tree/0943055db6ec570bcef9f2c8b41c9e5467c808f9/Assets/Animations/all_animations_max_motextr_static) folders. The prefixes describe donor files. Match performances by rig, movement and the task at hand.

| XY take | Seconds | Travel (m) | Mean m/s | Best sample | Larger foot gap (mm) |
|---|---:|---:|---:|---:|---:|
| f_walk_neutral_01 | 1.200 | 1.4565 | 1.214 | 1 | 56.9 |
| f_walk_neutral_02 | 1.233 | 1.6305 | 1.322 | 1 | 53.1 |
| f_walk_neutral_03 | 1.367 | 1.2774 | 0.935 | 2 | 67.6 |
| m_walk_neutral_01 | 1.200 | 1.2140 | 1.012 | 17 | 46.9 |
| m_walk_neutral_02 | 1.067 | 1.4383 | 1.348 | 1 | 12.2 |
| m_walk_neutral_03 | 1.067 | 1.4959 | 1.402 | 0 | <0.01 |
| f_walk_start | 0.933 | 0.7683 | 0.823 | End | Reference |
| f_walk_stop | 1.767 | 0.6736 | 0.381 | Start | Reference |
| m_walk_start | 0.967 | 0.6070 | 0.628 | End | Reference |
| m_walk_stop | 2.000 | 1.3913 | 0.696 | Start | Reference |

**How to reproduce.** Verify the Git blob of each FBX against the pinned source. Import into an empty Blender 4.3.2 scene with its source rate of 30 Hz. Take the difference between the last and first armature action frames for duration in frame intervals. Measure the horizontal endpoint displacement of MotionExtractionHelper in metres. Subtract the helper’s horizontal position from each world-space foot bone origin. Compare each zero-based walk sample, excluding the duplicate endpoint, with the last start pose and the first stop pose of the same prefix. For each join choose the sample that minimises the larger of the two foot distances. Both joins select the same sample and agree to the precision shown. This measures a difference in source poses. Sliding during the planted interval must be tested separately in the game.

| Static take | Seconds | Left / right hand excursion (m) | Application |
|---|---:|---:|---|
| f_trolley_idle | 24.733 | 0.0449 / 0.0841 | Smaller arm motion for a parked case. Verify real handle height and reach. |
| m_trolley_idle | 32.267 | 0.1825 / 0.3077 | Inspect grip changes before pinning the wrist. |
| m_documents_take | 5.000 | 0.3586 / 0.3359 | Sample a reach and return around the shared contact. |
| m_documents_in | 3.667 | 0.1973 / 0.2158 | Check a change in stance before the desk. |
| m_documents_check | 16.100 | 0.7122 / 0.4534 | Longer than the whole 13.5 s desk sequence. Select reading beats and keep the authored scan. |
| m_documents_out | 4.000 | 0.1645 / 0.179 | Settle on the correct foot after the handback. |
| f_gestic_talk_neutral_01 | 27.333 | 0.2862 / 0.3246 | Extract short speaking turns with clear elbow space. |
| m_gestic_listen_neutral_01 | 32.533 | 0.095 / 0.1585 | Use quieter response beats during the partner’s speech. |

Hand excursion is the greatest change from the first hand-minus-Spine2 position vector in world axes. It includes torso turning. It does not measure grip error. The extraction helper stays in place on all eight static files, yet the pelvis moves about 109 mm horizontally between the endpoints of both documents_in and documents_out. Check leg support before layering these onto a fixed desk pose.

**Cast coverage.** The [standing revision](https://github.com/albalaeff/Everest-Game/tree/7f07c1671932b0c73912a8d4aca68f44e72c55ab/godot/src/Kathmandu) was exercised in Godot 4.8 headless with 64 loadable glTF skeletons. Of these, 61 have 68 bones and three have 69. The wider probe used the original binary data and omitted material and image references. For each actor, vary the test address and sample 65 seconds at 60 Hz. All four takes played on every rig. Both foot transforms stayed identical to their initial transforms across 249,600 samples. Maximum head displacement from the initial sample ranged from 5.86 to 6.93 mm. This isolates rig behaviour from scene placement, collision and rendering.

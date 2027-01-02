# Kathmandu shop interiors

[Audit](#1-audit-and-quality-target) · [Shop plans](#2-shop-plans-and-budgets) · [Prop library](#3-prop-library) · [Production](#4-production-pipeline) · [Godot](#5-godot-setup) · [Tests](#6-acceptance-checklist)

Production guide for [#655](https://github.com/albalaeff/Everest-Game/issues/655). Section 1 records the starting build. Sections 2–6 specify design targets and how to verify them. The 48 original plans describe 15 requested trades and the oxygen supplier. The playable city adapts the arrangements to existing plots and adds five local trades.

### Playable rooms

**63 rooms cover 21 trades, with three layouts per trade.** The three expedition stores retain their original locations, seller rigs, prices and receipts. [ShopInteriors](../godot/src/Kathmandu/ShopInteriors.cs) assigns 39 neighbourhood shops first, then 15 local-product shops, then six supplier showrooms. All use the same grade, spacing and crossing checks. The 60 showrooms offer named samples. Press **E** at the counter to examine one, then press **E** again or step away. Only the three original expedition stores take payment.

[ShopRoom](../godot/src/Kathmandu/ShopRoom.gd) uses three modular arrangements within the existing shells. The layout changes the working side, position of the window display and arrangement of fittings within a bay. [ShopStock](../godot/src/Kathmandu/ShopStock.gd) supplies trade-specific displays from a library of [modelled goods](kathmandu-goods.md), and [ShopKit](../godot/src/Kathmandu/ShopKit.gd) batches them by good, and the joinery by primitive shape. One wall changes function with the trade. [Service furniture](../godot/src/Kathmandu/ShopService.gd) includes barber chairs, repair benches and pharmacy drawers. [Food service](../godot/src/Kathmandu/ShopDining.gd) includes the momo pass, tea bench, sweets counter and café bar. [Market fixtures](../godot/src/Kathmandu/ShopMarket.gd) include padded cloth platforms, tiered banks and chilled cases. Contact follows cabinet joints, crate edges or seven half-metre sections, taking the furthest projection of either the frame or its stock below head height.

The [expedition fittings](../godot/src/Kathmandu/ShopExpedition.gd) occupy one 3.5 m wall bay in each of the original stores. Directions below face in from the street. The two window tables stay in place. An offset island on the opposite side leaves a 1.30 m browsing strip to the counter. Khumbu Alpine uses layout A, Summit Oxygen B and Ason Provisions C. Their showrooms use the two remaining layouts per trade. Look for a different position for the fitting seat, a gap between return cages or a weighing desk taking the place of four grain sacks.

| Shop | What to look for | Where to stand |
|---|---|---|
| Khumbu Alpine | A padded boot-fitting seat between paired boot stands, with a high pack shelf and a measuring strip | On the right, facing away from the pack island |
| Summit Oxygen | Braced return racks with separate bottle positions, a rubber-lined service top and latched cases | Left of the counter approach, looking across the return lane |
| Ason Provisions | Two raised rows of open grain sacks, scoops and a line of hanging packets above a jar shelf | On the left, beside the weighing display |

The [shop counters](../godot/src/Kathmandu/ShopCounter.gd) share one checkout height and footprint. From the street, look below the worktop for Khumbu's open helmet and headlamp shelves, Summit's case compartments above vented metal lockers, and Ason's jars and brass-handled drawers. The centre of each counter carries the existing shop sign. All merchandise in these recesses is display stock.

The joinery and contacts persist. Distance is measured from the room centre. On approach the shell appears at 72 m, stock loads inside 68 m, fittings show inside 52 m and the task light switches on inside 24 m. Leaving hides fittings at 58 m, replaces the shell beyond 80 m and unloads showroom stock beyond 86 m. The separate window panes, moving shutters, labels and enclosing building are outside the distant batch.

The [city day](../godot/src/Core/Kathmandu/CityDay.cs) drives night lighting, rain and outages. Neighbourhood shutters open between 06:00 and 07:10 and close between 18:00 and 22:10, depending on trade and layout. Closing blocks new visits and waits for occupants. The three expedition shops stay accessible. [Customers](../godot/src/Kathmandu/StreetLife.ShopVisits.cs) leave their normal path to look at a display, turn to the keeper and return to the pavement. Entry, the paper liner moving on the tray, and a confirmed sale use separate [recordings](../godot/sounds/city/CREDITS.md). Detailed hand work, breakage and the proposed lighting bake remain art targets.

### Service counters and workrooms

The references below informed the choice of equipment and stock. Dimensions, worktop positions and shop names are game designs. The fittings use original geometry and the existing goods library.

| Trade | What changes between rooms | Reference |
|---|---|---|
| Barber | Two cutting stations, a single chair with waiting space, or a separate wash basin. Look for towel cubbies and clippers under the mirror lamps. | [Bakhundole barbershop](https://kathmandupost.com/art-entertainment/2018/01/24/the-barbershop) |
| Phone repairs | The repair mat moves between a parts wall, a display of handsets and a collection case. The opened handset has a separate screen and screw dish. | [New Road service centre](https://nepalitimes.com/samsung-service-centre) |
| Pharmacy | The work surface moves between drawer banks, a waiting area and a screened collection point. Cartons have no dosage instructions. | [Nepal Pharmacy Council, premises and fittings](https://www.nepalpharmacycouncil.org.np/storage/publication/c794d265-2481-48a6-874a-9a254e0a6c4e.pdf#page=8) |
| Handloom | Bolts, folded shawls and hanging cloth frame the fabric selection area. | [Bhimsen Textiles](https://bhimsentextiles.com/) |
| Tailor | Cutting and fitting areas share the wall with one machine or a paired sewing bench. | [Suitmandu](https://suitmandu.com.np/services/) |
| Meat counter | A recessed scale separates two chilled displays or sits at one end of the run. | [Panga Meat Shop](https://pangameat.com.np/behind-the-counter/) |
| Café | Follow the espresso machine between the pastry case, coffee grinder and stool counter. | [Katmandu Coffee](https://katmanducoffee.com/flagship) and [MountBrew](https://mountbrewcoffee.com/cafe/) |

### Five more neighbourhood trades

After the first 39 neighbourhood rooms the city can open another three of each of these trades. It uses the same spacing, road clearance, sill height and site grade checks. The older shops keep their addresses. Walk up to the rear counter and press **E** to see the named sample. Press **E** again or walk away to return it. These are display samples. The three expedition shops still handle all purchases.

| Street sign | Look for | Product references |
|---|---|---|
| Bhaktapur Pottery | A ghaito on the banding wheel, stamped clay oil lamps, fluted bowls and glazed cups | [Thimi stoneware](https://kathmandupost.com/69/2026/01/02/a-legacy-in-clay-how-laxmi-kumar-prajapati-is-modernising-his-ancestral-profession), [Bhaktapur oil lamps](https://english.onlinekhabar.com/potters-clay-lamps-tihar.html) |
| Nepal Paper | Stitched journals, tied gift boxes, rolled sheets and pleated lanterns on cane frames | [Cottage Paper, Kathmandu](https://www.cottagepaper.com.np/), [Nepal Tourism Board](https://ntb.gov.np/en/shopping) |
| Didi Khaja Ghar | Yomari with pinched tips, rings of sel roti and small earthen bowls of juju dhau | [Newar dumplings](https://kathmandupost.com/art-culture/2019/12/12/the-growing-appetite-for-yomaris), [Valley curd shops](https://kathmandupost.com/food/2019/07/12/how-two-brothers-are-keeping-45-years-of-culture-alive) |
| Mountain Tea | Ilam tea caddies, bowls of loose leaves, teapots and matching cups | [Nepal's tea growers](https://teacoffee.gov.np/pages/description-of-tea-producers-5/), [Ilam green tea](https://nepalteacollective.com/collections/organic-loose-leaf-tea-collection/products/farmers-green) |
| Shrestha Stores | Bronze karuwas with narrow spouts, copper lotas and two-handled karahi | [Asan kitchenware](https://ntb.gov.np/en/asan), [Palpa's bronze work](https://kathmandupost.com/money/2023/10/06/palpa-s-iconic-karuwas-becoming-a-memory) |

These sources inform the choice of products. The shop names, sizes, layouts and artwork are game designs. Run `python valley.py ../../goods/ValleyGoods.glb` from [tools/goods](../godot/tools/goods) with the same dependencies as [the original stock](kathmandu-goods.md). This second library contains 17 original models in two cuts plus two forms of packaging. Shelf models range from 4,680 to 18,752 triangles. The close-ups used for work benches, island centrepieces and tray inspection range from 10,908 to 55,808. They share the materials, baked shading, generated levels of detail and distant batches of the main library.

Look for the raised stock behind the low front row. Each work bay has tools for its trade, including a banding wheel and test tiles, a paper press, a steamer, a slatted tea board or a row of metal lids. The phone workshop has a soldering bench, the barber keeps guards and bowls by the mirror, and the pharmacy has a packing desk with a collection window in layout B.

All 21 trades now use the [printed stock](kathmandu-goods.md#close-up-goods-in-the-walk-in-shops). Each empty shelf slot takes a shallow stand. The six supplier showrooms and the other 54 neighbourhood rooms also have a stepped stand to the left of the till, sized from the counter. Keep the centre open for the moving sample. The three expedition counters keep their working surfaces and sales flow. In wide supplier rooms, a wall rack to the right of the delivery sheet holds packs, cylinders with regulators, or two sizes of spice jars. It ends before the electrical box.

[ShopLocal](../godot/src/Kathmandu/ShopLocal.gd) places the samples, window displays and work bays. The lamp follows the working case when the layout changes. The room check covers all 63 layouts and tests the supported goods, clearances and tray contents of the 15 new layouts. The 24-room street check includes all 21 trades. The shop produce batches resolve the curved surfaces, leaves and stems of the 20 crops more finely across the top and front of each heap. Use the middle mesh underneath. The separate outdoor Asan market keeps its own levels of detail.

### Books, produce and brasswork

Three walk-in trades previously shared the same stepped bank or cloth platform. Each now has a separate [market bay](../godot/src/Kathmandu/ShopMarket.gd) within the existing 3.5 m side wall. Face in from the pavement. The first and third layouts put the bay on the right, the second on the left. Follow the middle aisle to inspect and return the sample.

| Trade | Look across the aisle | Lighting and clearance |
|---|---|---|
| Books & Maps | Six shelves of spines and covers, flat files with label holders and three tiers of folded trekking maps. The map cabinet moves between the middle and the two ends. | The reading light follows the projecting cabinet. The shallower stacks leave room to approach from the side. |
| Vegetable Market | Woven nanglo trays of loose produce in front of slatted crates, with a pan scale on the taller weigh stand. The low tarpaulin edges follow the boxes. | Two bulbs under the shade and a cool pool at crop height. The bank steps back at the scales. |
| Courtyard Crafts | Cushioned singing bowls with strikers, smaller brass bowls, hanging masks and a suspended gong above a demonstration table. | Warm shelf lights above the two wings. The middle opens towards the demonstration bowl. |

**Visual references.** The timber stacks draw on [Kathmandu bookshops](https://nepaltraveller.com/sidetrack/top-5-bookstores-in-kathmandu-valley) and [Pilgrims in Thamel](https://pilgrimsbooks.com/shops). The low grouped displays draw on [Asan and Indrachok in the morning](https://shilapatra.com/detail/172118) and [Asan market photographs](https://risingnepaldaily.com/news/42919). The bowl shelves and gong draw on the [Dabali Marg showroom](https://healingsingingbowls.com/blog/healing-singing-bowls-new-shop-at-dabali-marg-thamel-b42.html) and its [bowl displays](https://healingsingingbowls.com/brand/2-om-sajan). These are design references only. The furniture uses ShopKit finishes and the goods use the existing ShopGoods library and Asan produce meshes. All names and prints remain those of the game.

Each room retains one local light, the fan, power transitions, window stock and distant proxy. Structural parts stay with the shell and small fittings use the existing near tier. The room check exercises all nine arrangements at 5.4 m width, tests the stock against the supporting surfaces and checks the contact sections against the visible edge. The street check still exercises 24 shops. For visual comparison, enter from the pavement, look across the bay, inspect the tray at the rear counter, return it, turn and walk out. The expedition save must stay unchanged.

### Momo, chiya and mithai

Enter from the pavement and look across the aisle at eye level. In layout 0 the working wall is on the right with the main station in the middle. Layout 1 puts it on the left with that station towards the back. Layout 2 moves the station to the back of the right wall and brings a different neighbour to the window. The room boundaries, seating opposite the kitchen or tea bench and the rear inspection counter stay in place.

| Trade | Preparation and service | Light and movement |
|---|---|---|
| Momo & Dal Bhat | An open two-tier steamer on a water pot, a karahi and a parked lid under the hood. Order slips hang over achar pots. Plated momo and dal bhat sit on the raised pass. | A hood strip lights the tiled range. Steam rises from the upper basket. The pass projects beyond the drinks cooler. |
| Chiya Pasal | The kettle shares the stove with a milk pan and strainer. Six glasses sit in a wire carrier by the draining board. Look for the radio by the snacks and the folded newspaper on the bench. | A shaded bulb above the stove, jars on a bracketed shelf and a low seat set back from the glass return. |
| Mithai | Two stepped cases with labelled steel trays. The packing bench has scales, paper, tongs, twine and tied boxes. | Warm strips under the shelves. Stand between the cases or at the end of the run to see the recessed scales. |

The stainless pot and open basket draw on [Kathmandu street service](https://www.tripadvisor.com/AttractionProductReview-g293890-d26862965-Walking_Local_Street_Food_Private_Tour_in_Kathmandu-Kathmandu_Kathmandu_Valley_Bag.html) and [Akabare Jhol Momo](https://www.turantcall.com/Kathmandu/details/akabare-jhol-momo-the-cater-1714995792/restaurants-bars). The tea counter draws on [local chiya pasal photographs](https://kathmandupost.com/art-culture/2022/05/20/over-a-cup-of-tea). The case and wrapping bench draw on [Sangam Sweets](https://www.happycow.net/reviews/sangam-sweets-kathmandu-102799) and [boxing sweets for Tihar](https://www.nepalminute.com/detail/913/doctorspeak-enjoy-tihar-treats-but-avoid-overindulgence-2022-Oct-23-649400). Only the existing ShopGoods meshes, game fonts, glass and original ShopKit geometry are used.

Check all nine food arrangements at 5.4 m width with the room check. It tests stock support and separation, cabinet contact, a 64 cm approach, the single local light and the stock distances on departure and return. Run the street check for the 24 storefronts. These inventory checks do not measure GPU performance. For matched views, use the same pavement position and ordinary walking input, turn at the middle of the bay, inspect and return the sample with **E** at the back counter and walk out. The display fittings do not add purchases.

### Current room budgets

The [Windows room sweep at ea8b8f7b](https://github.com/albalaeff/Everest-Game/actions/runs/53221770253/job/164813877126) exercises A, B and C in a 9 m supplier shell or a 5.4 m neighbourhood shell. Each column reports its own maximum across those three builds. The six narrower supplier showrooms also have separate tray and streaming tests. Keep every build below **2,700,000** fitting triangles and **150** batches. The first two counts include repeated instances under `Fittings` at the finest mesh level. Batches cover the whole room, excluding substitute meshes with a positive starting distance. These conservative submission counts exclude people and the exterior building. Use a rendered profile for visible detail and timing.

| Trade | Fitting instances | Full-detail fitting triangles | Room batches |
|---|---:|---:|---:|
| trek | 606 | 2,031,344 | 94 |
| oxygen | 647 | 1,184,844 | 69 |
| kirana | 1,546 | 2,687,778 | 94 |
| craft | 619 | 2,399,164 | 96 |
| momo | 805 | 1,896,528 | 76 |
| tea | 826 | 1,538,784 | 71 |
| textile | 707 | 1,835,066 | 58 |
| pharmacy | 1,982 | 2,272,212 | 72 |
| mobile | 1,941 | 2,184,892 | 69 |
| barber | 936 | 1,259,200 | 81 |
| tailor | 1,643 | 2,073,124 | 67 |
| butcher | 945 | 1,852,936 | 76 |
| produce | 5,936 | 2,571,400 | 142 |
| mithai | 726 | 1,664,056 | 74 |
| books | 1,169 | 1,558,924 | 45 |
| pottery | 842 | 2,066,520 | 56 |
| lokta | 873 | 2,340,052 | 56 |
| khaja | 915 | 2,494,496 | 52 |
| leaf | 771 | 2,389,560 | 61 |
| utensils | 737 | 2,179,152 | 50 |
| cafe | 477 | 1,093,672 | 61 |

## 1. Audit and quality target

The [starting revision](https://github.com/albalaeff/Everest-Game/tree/79e86cfdd1893b456c199ae01360127a6493b7d1/godot/src/Kathmandu) has **three playable shops**. [Streets](../godot/src/Kathmandu/Streets.cs) places Khumbu Alpine in Thamel, Summit Oxygen in Maitidevi and Ason Provisions in Asan. Keep the spelling **Ason** on the existing map and signs. Other street businesses include shallow [frontage displays](../godot/src/Kathmandu/Frontage.cs) and a [shuttered market facade](../godot/src/Kathmandu/AsonMarket.cs). A shop sign alone gives no evidence of a room behind it.

| What makes the room feel empty | What the starting build actually does | First visible change to look for |
|---|---|---|
| A single broad box | [Valley.Outfitter](../godot/src/Kathmandu/Landmarks.cs) repeats the same 9 × 8 m floor, two long racks and straight till. | The street view reveals a trade and the route into it. From the back, the player can find the door without a marker. |
| Blank windows | Each side window covers solid wood with opaque [glass shading](../godot/shaders/kathmandu.gdshader). The centre entrance is open. | Stock moves against the background as the player walks past either window. Frames, sills and clear panes still stop the player. |
| Indistinct goods | There are 88 colour blocks across the side racks, some rear stock and four samples at the counter. Shelf heights and spacing barely vary. | Show what is sold at three distances. For example, a hanging pack at 12 m, a coil and buckles at 4 m, a frayed strap end within reach. |
| Flat light | Two long emissive strips accompany the same warm central light in every shop. | Directional daylight falls off into the room. One local pool of light reveals hands, goods and wear. |
| Little visible work | [StreetLife](../godot/src/Kathmandu/StreetLife.cs) already stations one seller per till. The monitor, paper and pen do little to explain the job. | The owner interrupts a recognisable task, acknowledges a customer and resumes from a consistent object state. |

**Visual bar.** Use the fidelity of an enterable GTA V shop as the close-view benchmark and the street readability of GTA IV as the minimum for a distant frontage. Keep Everest's scale, sky, filmic exposure, colour range and first-person camera. Use original artwork and licensed resources. Judge the room in motion, from the opposite pavement through checkout and back outside. The player should be able to explore every public aisle continuously. Give any staff-only area a visible physical boundary.

## 2. Shop plans and budgets

Dimensions are **frontage × depth** in metres, seen from the street facing in. They are proposed game dimensions, not measured buildings. The triangle and prop budgets below predate the [modelled goods](kathmandu-goods.md), which keep to the limits in `tools/check-shop-rooms.gd` instead. All three expedition stores occupy 9 × 8 m sites. Their smaller showrooms use the existing eight-metre-deep shop houses. A deep layout changes the sequence of browsing and service, so changing a wall colour alone never selects a new variant.

| Shop | Size | Layout variants A / B / C | Key props | Lighting | NPCs | Triangle and prop budget |
|---|---|---|---|---|---|---|
| Thamel · Khumbu Alpine | Large | Pack fitting / boot lane / map room | Parkas, boots, axes | Cool wall wash, warm bench | Fitter and trekker | 78k / 200 |
| Maitidevi · Summit Oxygen | Large | Collection desk / service lane / parts counter | Secured cylinders, cases | Neutral strips, task lamp | Clerk and collector | 58k / 134 |
| Asan · Ason Provisions, kirana | Large | Sack court / weigh lane / twin bays | Grain, spices, packets | Daylit bins, shaded bulb | Grocer, helper and shopper | 74k / 240 |
| Tibetan and handicraft shop | Standard | Bowl gallery / hanging art / scarf island | Bowls, painted cloth, brass | Warm shelf pools, diffuse art wall | Dealer and visitor | 44k / 145 |
| Momo and dal bhat restaurant | Large | Open pass / tea room / courtyard seating | Steamer, thali, drinks fridge | Bright prep, warm tables | Cook, server and two diners | 76k / 210 |
| Chiya pasal | Small | Bench / window ledge / corner kettle | Glasses, biscuit jars | Door light, bare bulb | Tea maker and regular | 17k / 62 |
| Asan · textiles and clothing | Standard | Floor service / garment rail / swatch table | Bolts, mattress, mirror | Neutral bounce, shaded window | Seated owner and buyer | 43k / 152 |
| Pharmacy | Standard | Waiting rail / collection hatch / corner desk | Drawer banks, opaque cartons | Even cool tubes | Dispenser and visitor | 32k / 118 |
| Phones and electronics | Small | Repairs / display case / pickup shelf | Handsets, tools, cords | Narrow task strip, dim screens | Technician | 20k / 70 |
| Barber | Standard | Twin chairs / single station / wash alcove | Mirror, basin, chair | Soft light either side of faces | Barber and client | 39k / 96 |
| Tailor | Standard | Cutting table / fitting bay / paired machines | Treadle, cut cloth, chalk | Daylight at needle, lamp at hem | Tailor and customer | 41k / 124 |
| Butcher | Standard | Cold case / side service / collection bay | Chilled case, scales, tiles | Neutral case strip, lit sink | Seller and shopper | 36k / 94 |
| Vegetable stall | Small | Tiered bank / crate lane / island | Woven baskets, greens | Awning shade, dusk lamp | Grower and buyer | 20k / 78 |
| Mithai shop | Standard | Tray arc / boxing lane / tasting end | Sweet trays, tongs, boxes | Warm case, neutral back bench | Seller and packer | 42k / 150 |
| Bookshop | Standard | Map rail / reading nook / central stacks | Books, maps, stool | Even shelf light, warm desk | Bookseller and reader | 37k / 156 |
| Thamel · café and evening bar | Large | Window seats / back bar / listening room | Grinder, cups, booth | Pendant pools, low backlight | Barista, server and two guests | 77k / 198 |

**Count the work the camera sees.** Triangle caps include shell, fixtures and every submitted prop instance in the full room, even repeated meshes. Size classes refer to plan A. For B and C use the lower of the trade cap and the new footprint's class cap. Count one prop per separately placed item or permanently joined cluster such as a row of book spines. A movable cup counts separately. Track skinned people, glass overdraw, shadow passes, texture residency and draw calls separately. The following limits are starting estimates for profiling.

| Class | Typical floor area | Full room | Window view | Far proxy | Full-detail people / local lights | Incremental texture allowance |
|---|---|---|---|---|---|---|
| Small stall | Up to 16 m² | 20k triangles, 80 props | 4k | 600 | 2 / 1 | 8 MiB |
| Standard shop | Over 16 to 45 m² | 45k triangles, 160 props | 9k | 1,200 | 2 / 1 | 16 MiB |
| Large store | Over 45 to 90 m² | 80k triangles, 240 props | 16k | 2,000 | 4 / 2 | 32 MiB |

### Buildable alternatives

Keep a continuous 1.2 m clear route to service, a 1.5 m turning pocket where the plan permits and space for the owner to reach stock. These are playtest goals. Expand a real pinch point before placing another basket. Keep loose seating, open drawer travel and waiting customers out of the clear route. In the three existing stores keep the central entrance and tested counter approach.

| Trade | A | B | C |
|---|---|---|---|
| Trekking | 9 × 8. Left pack wall, right boot bench, rear till with axe display. | 4 × 10. Boots and seats alternate down the left. Jackets end at a rear fitting mirror. Right side till. | 6 × 9. Map table behind the left window divides two routes to a pack rack. Fitting bay at rear right. |
| Oxygen | 9 × 8. Left return racks, right displays, rear desk. Leave a clean sight line to the clerk. | 4.5 × 9. Side counter separates a staff workbench from the public lane. Pickup at far end. | 6 × 8. Low parts island with a loop around it. Cylinder cages behind a corner desk. |
| Kirana | 9 × 8. Raised sacks left, hanging snacks right, scale at far counter. Bars and water face the queue. | 3.6 × 9. Jars in a full-height spine behind a long side counter. Floor bins opposite. | 6 × 8. Front produce nook and back dry-goods bay linked by a right aisle. Weigh at the junction. |
| Handicraft | 3.6 × 8. Bowl tiers opposite ceiling-high wrapped stock. Quiet demonstration pad at back. | 4 × 7. A short return wall turns visitors towards hanging thangkas. Brass in a side case. | 5 × 7. Low scarf island, high perimeter cabinets and rear packing ledge. |
| Restaurant | 5 × 10. Side kitchen behind a pass. Two-seat tables at opposite wall. | 6 × 9. Window benches, family table and rear kitchen with separate plate return. | 7 × 11. Dining wraps an open light well. Fridge by till. Covered route to the back pass. |
| Tea | 2.8 × 4. Long bench opposite kettle shelf, glass return at end. | 3.5 × 3. Facing street ledge, rear brewing bench, side entry. | 3 × 5. Corner stove behind a short counter, neighbours face each other on two short benches. |
| Textiles | 4 × 8. Side mattress below stacked bolts, mirror opposite, rear wrapping bench. | 3.5 × 9. High rail down the left, right fitting recess and raised rear seat. | 5 × 7. Low sample table between two routes, seated owner in a side alcove, mirror at end. |
| Pharmacy | 3.5 × 7. Short waiting rail, full rear counter, back drawers. | 4 × 8. Side collection hatch near door, recessed waiting behind it, private rear bench. | 5 × 6. Corner counter and screened consultation seat. Clear central approach. |
| Phones | 2.6 × 4. Peg wall above side repair bench, pickup tray at rear. | 3 × 4.5. Glazed display peninsula projects from left. Seated repairer at back. | 3.5 × 4. Two short wall cases lead to a rear collection shelf. Tools behind screen. |
| Barber | 4 × 7. Two stations down one wall with a waiting bench opposite. | 3.5 × 6. Single angled chair faces a corner mirror. Coats and queue near door. | 4.5 × 8. Front cutting station, partitioned rear wash bay, wall route between. |
| Tailor | 4.5 × 8. Central cutting table, machine at window, rear pickup. | 3.6 × 8. Front measure point, side curtain and a narrow rear pressing room. | 5 × 7. Paired machines along front windows, long cutting bench at back. |
| Butcher | 4 × 7. Back cold case across the room. Wash wall beyond. | 3.4 × 8. Continuous left case with scale near door, staff prep at back. | 5 × 6. Two cases meet in an L. Wrapped pickup on the short end. |
| Vegetables | 3 × 3. Tiered baskets across back, scales at right edge. | 2.8 × 5. Low left crates lead to a rear weigh point. Empty returns opposite. | 4 × 4. Narrow central cart between two clear lanes. Greens in the shade behind it. |
| Mithai | 4 × 7. Faceted case bends around the seller. Boxes on rear ledge. | 3.5 × 8. Side trays progress from selection to weighing to boxing. | 5 × 6. Window tasting ledge, rear case, parcel shelf by side exit where verified. |
| Books | 3.5 × 9. Maps at entrance, deep wall stacks and rear till. | 4 × 8. Shoulder-high divider shelters a window seat. Checkout opposite. | 5 × 7. Low double-sided stack splits the route. Map drawers at rear. |
| Café | 5 × 10. Street stools, side coffee bar and back booth. | 6 × 9. Front communal table, rear bar, service lane on left. | 7 × 9. Short entry screen turns into lounge seating. Record shelf and side bar beyond. |

## 3. Prop library

Place large items against real walls and supports first. Group medium goods by how the seller handles them. Let small objects record one event, such as a customer trying on boots or a parcel being wrapped. Leave the working surface for the next action clear.

| Shop | Large furniture and fittings | Medium stock and tools | Small traces of use |
|---|---|---|---|
| Trekking | Slotted wall, jacket rail, fitting bench, cashier counter | Baffled down jackets, sleeping bags in compression sacks, boot pairs, ice axes, backpacks, rescue pouches, folded maps, original Everest poster | One unlaced boot, price tabs, spare buckle, map crease, receipt roll |
| Oxygen | Braced racks, partition, collection desk, locked cabinet | Secured cylinders, padded cases, display masks, coiled hoses | Numbered return tags, cap tray, checked docket, carbon-copy pad |
| Kirana | Sack cradles, timber shelves, scale bench, hanging packet wire | Open spice bins, lentil and rice sacks, glass jars, snack strips, balance, bottled water | Scoop groove, calculator, twine, trail bars, coin dish, curled tally sheet |
| Handicraft | Full-height cabinets, display plinth, hanging rails | Singing bowls, thangkas, masks, prayer wheels, pashmina, brass statues, incense packets | Felt bowl rests, striker, wrapping tissue, hand-lettered stock tags |
| Restaurant | Kitchen pass, drinks fridge, wood tables, plastic chairs, menu board, optional separate shrine niche | Tiered momo steamers, pots, steel plates and bowls, water jugs, condiment rack | Order slips, chutney spoons, wiping cloth, condensation rings |
| Tea | Benches, kettle stand, draining board | Kettle, biscuit jars, portable radio, milk pan | Tea glasses, folded newspaper, mesh strainer, sugar spoon, tea stains |
| Textiles | Bolt cubbies, floor mattress, tall mirror, hanging rail | Stacked fabric rolls, hanging garments, folded shawls, swatch books | Cotton ties, pins in cushion, tape measure, offcuts, wrapping paper |
| Pharmacy | Drawer wall, counter, privacy screen | Closed generic cartons, paper bags, small trays | Number tabs, receipt tape, pen, queue slips. No dosage or treatment text. |
| Phones | Glass case, workbench, lockable drawers | Plain phones, case rack, magnifier lamp, tool mat | Screw tray, charging leads, tape dispenser, numbered repair slips |
| Barber | Reclining chair, mirror station, basin, waiting bench | Towel stack, clippers, cape, spray bottle | Comb, neck strip, brush, coiled cord, swept hair pile by dustpan |
| Tailor | Sewing table, fitting curtain, cutting bench, wall rail | Treadle machine, iron, garment forms, pattern sheets | Tailor's chalk, bobbins, snips, loose thread, pinned ticket |
| Butcher | Chilled cabinet, tiled splashback, sink, washable counter | Covered trays, wrapped cuts, scales, carry crates | Price clips, paper roll, clean cloth, drain grille, parcel tie |
| Vegetables | Sloped stands, cart, weighing table, awning | Woven baskets, greens, tomatoes, onions, potatoes, cauliflower | Loose outer leaves, string, bag roll, weights, water beads |
| Mithai | Glazed case, packing bench, box shelves | Trays of laddus, barfi and jalebi, scales, lidded tins | Tongs, paper cups, box string, crumb gap, greaseproof sheets |
| Books | Tall shelving, flat files, reading seat, cash desk | Mixed-height books, trekking maps, notebooks, map tubes | Bookmarks, pencilled stock numbers, repaired spine, paper bands |
| Café | Coffee counter, booths, window ledge, service sink | Grinder, espresso machine, cups, glass rack, speaker | Saucer, spoon, folded bill, coaster ring, menu insert, cable clip |

### Shared kit and materials

- Build 0.6, 0.9 and 1.2 m shelf bays on one pitch. Use 0.25–0.4 m depth for small stock and 0.5–0.65 m for packs and folded bolts. Start standing worktops at 0.9 m and seats near 0.45 m. Match final contact to the actor. Preserve the existing checkout sight line.
- Use timber lintels, painted columns, exposed conduits, a switchboard, cable loops clipped near the ceiling, a dusty fan and a rolled shutter only where supported. Aim for 2.6–3 m clear height in new narrow rooms. Frame a steep stair along a party wall only where an upper landing and a valid route exist. Check headroom under beams and fan blades.
- Pair a half-sold row with one deep reserve stack. A removed packet leaves a hole, a tilt or a faded rectangle. Use a seed per shop, category and shelf so moving a jar never rearranges the street. Leave the display facing into the light.
- Keep devotional spaces owner-specific. Agree placement, iconography and any ritual animation with a local practitioner before use. An elevated private ledge with fresh flowers, a framed image and a small offering can sit away from food preparation, shoes and sales. Use tika or incense only in an appropriate context. Keep sacred objects out of pickup, damage, scoring and random clutter systems. Use an ordinary old calendar or family photograph where no shrine belongs.
- Reuse the [credited brick, plaster, shutter and fonts](../godot/KATHMANDU.md#references-and-credits). Make original package marks and calendars. Have Nepali lettering checked by a fluent reader before release. Never trace a logo, sacred painting or shop photograph.

| Material group | PBR treatment | Where wear belongs |
|---|---|---|
| Timber, plaster, concrete | Align wood grain to the cut. Use broad plaster colour patches, shallow normal detail and a matte base. | Polished counter edge, flaked door reveal, rubbed wall behind a bench. |
| Tile, stone, wet floor | Keep grout recessed. Let roughness carry most of the dry-to-wet change. | Worn track at the sill, darker rain prints that fade inward, water only near a drain or leak. |
| Shutter, steel, brass | Mask exposed metal separately from paint and tarnish. Use rounded rims to catch highlights. | Abraded guides, handled brass lip, cleaned working steel. |
| Fabric, paper, plastic | Break silhouettes with folds and curled corners. Separate matte paper, cloth weave and shiny mould seams. | Compressed folds on lower bolts, bleached window stock, tape residue at the register. |
| Glass, mirror | Thin clear panes with a grazing highlight. Keep opacity low enough to read stock. Reserve a planar reflection for a near working mirror if affordable. | Fingerprints around a pull, clean centre on the barber mirror. |

## 4. Production pipeline

1. **Collect references.** Start with Nepal Tourism Board guides to [Thamel](https://ntb.gov.np/thamel), [Asan](https://ntb.gov.np/asan) and [crafts](https://ntb.gov.np/en/shopping). Use them for district and trade context. Gather licensed or permission-cleared front, counter and reverse views for each trade. Record provenance, author and licence with each production asset. Decide what was just sold and what the owner will do next.
2. **Block out the visit.** Record the real opening width, yaw, grade, street clearance, ceiling, window sight lines and any adjoining solids. Mark the player's route, working area, queue, foot positions and hand targets. Walk it both ways before dressing. Keep genuine depth behind glass even for a view-only display.
3. **Model in passes.** Start with the shell, support planes, solid furniture, shutter guides and door swing. Place trade silhouettes next, then grouped goods, then contact detail. Model the parts seen in profile, including boot soles, packet hems, pot rims and folded fabric edges. Give moving objects real pivots, a home pose and a safe travel limit.
4. **Texture and dress.** Use shared trim sheets for shelf fronts, tiles and paint. Pack related labels and wear into padded atlases with mipmaps. Keep lettering sharp only at reading range. Put dust on quiet ledges, stains below their source and polish where fingers travel. Judge colour in the city, with the original sky and exposure.
5. **Light the workspace.** Check the unlit daytime room first. Add one fixture over the principal task, then secondary bounce and reflections. Keep an unobstructed view of hands and faces from the buyer's side. Check from bright pavement and from the dark rear corner. Test the lighting states below.
6. **Stage work and sound.** Build from the existing rig pool and [animation inventory](kathmandu-animation.md). Use three to five compatible takes per core job. For weighing, vary a small top-up, a careful removal and a second parcel. Each starts from support, hits a measurable contact, then releases. Vary phase separately. A customer claims a clear waiting point and yields the exit. Skip the visit if there is no space.
7. **Optimise and approve.** Compare full and reduced rooms at matched cameras. Collapse repeated goods into local batches, retain named moving pieces, then profile the busy block. Archive before and after frames, path and timing evidence for the exact build. Approve an individual layout only after its routes and transitions pass.

### A working day

Times below are proposed local game hours for staging. The owner arrives 15 minutes before service and leaves after the last handoff. A helper covers the busy interval. A visitor either completes a short purchase, browses and leaves, or yields a blocked route. Do not advance the expedition clock to run a shop. Keep the three essential sellers available during the current shopping flow until there is an accessible wait or return option.

| Trade | Service / busy interval | Work between visitors | Customer or staff response |
|---|---|---|---|
| Trekking | 09–20 / 16–19 | Thread a buckle and set the pack upright. | Customer tries the strap, fitter points out the adjustment. |
| Oxygen | 09–18 / 10–12 | Match a return tag to a docket. | Collector checks a case number and signs. |
| Kirana | 07–20 / 17–19 | Scoop, settle scale, correct weight and tie. | Shopper indicates quantity. Helper replenishes the empty bin. |
| Handicraft | 10–19 / 14–17 | Unwrap a bowl and seat it on felt. | Visitor asks a price. Seller considers a counteroffer and rewraps. |
| Restaurant | 10–21 / 12–14 | Fill, pleat, load and cover a steamer. | Server collects a plate on cue. Diner makes space for it. |
| Tea | 06–19 / 07–09 | Strain tea into a glass, tap sieve and return kettle. | Regular folds a newspaper and takes the glass by its rim. |
| Textiles | 09–19 / 15–18 | Seated owner spreads, smooths and refolds cloth. | Buyer compares swatches or checks the mirror. |
| Pharmacy | 08–20 / 17–19 | Check a shelf code, open a drawer and close it. | Visitor hands over a slip and waits. |
| Phones | 10–19 / 16–18 | Sort screws on a mat and refit a cover. | A short pickup interrupts repairs only after the tool is down. |
| Barber | 08–19 / 16–18 | Sweep clippings and reset chair. | Client sits before cape placement and rises after removal. |
| Tailor | 09–19 / 14–17 | Feed cloth, ease treadle, snip and press seam. | Customer holds still for measurement and steps clear. |
| Butcher | 07–18 / 08–10 | Weigh, wrap and move parcel to handoff. | Buyer takes the closed parcel. Seller wipes bench. |
| Vegetables | 06–18 / 07–10 | Turn a basket and remove bruised leaves. | Buyer points, negotiates quantity and waits for weighing. |
| Mithai | 09–20 / 16–19 | Lift sweets with tongs and fill the tray gap. | Packer folds the lid and ties a parcel. |
| Books | 10–20 / 15–18 | Check a stock slip and file a returned book. | Reader opens a map and follows a route with one finger. |
| Café | 08–22 / 18–21 | Grind, tamp, pour and wipe the wand. | Server calls a table and collects cups after guests leave. |

**Open.** Unlock and raise the shutter, sweep the threshold, bring out one display, switch on the work light and tend the owner's shrine if applicable. Give each prop one owner through contact and release. **Serve.** Put tools down before reaching for money. Count change onto the tray and close the drawer before resuming. **Close.** Finish sales, collect signs, check for occupants, lower the shutter along its guides and lock. An occupied threshold interrupts the motion and reopens it. Closing time never traps a player.

**Interactions.** Test the door swing and drawer sweep against the player before each move. Let a nearby sample turn in hand, return to its reserved spot on cancel and stay out of inventory. Only an accepted, saved purchase changes expedition stock. Restrict breakage to designated ordinary props such as an empty tea glass. Replace one intact instance with a bounded fragment effect once, retire fragments and let staff clean up. Exclude sacred items, medical stock, cylinders and essential route objects.

## 5. Godot setup

The [Windows project](../godot/project.godot) uses Godot 4.8 .NET, Vulkan and the **Mobile** renderer. Keep [Valley](../godot/src/Kathmandu/Valley.cs) responsible for city placement, [City](../godot/src/Kathmandu/City.cs) for input and [Arrival](../godot/src/Core/Kathmandu/Arrival.cs) for purchases. The extensions below are production recommendations.

### Preserve the playable room

- Author in metres from the door centre. Positive X goes right, negative Z enters the shop. Rotate by the actual shop yaw. Apply the level pad height once. When using [StreetMesh](../godot/src/Kathmandu/StreetMesh.cs), `Level` already offsets its geometry and solids. Standalone lights and nodes need their own world elevation.
- In the starting layout, keep the 2.78 m centre gap and the path from local (0, 0.1, 0.8) to (0, 0.1, −3.2) clear. The buyer check stands at (1, 0.01, −4.88). The seller stands at X 1.02, Z −6.66. Test with the real 0.296 m radius, 1.76 m tall capsule and 1.63 m walking eye height. The buyer should see the owner's hands over the till.
- Recess stock behind actual openings. Use solid frames and a separate transparent material or an open, guarded display bay. The street shader encodes finish in the instance colour's alpha channel. Changing it globally can affect every building. An opaque wall behind transparent glass will still block the view.
- Preserve the original five stock entries and their indices. The starting `StreetLife` assigns three seller models by shop index, and `CityRelief` reserves three shop pads. Adding a fourth trading location requires new placement, actor and service data. Keep scenery-only shops outside the expedition purchase list. Preserve the city random sequence when replacing the original 88 colour draws per room.

### Stream and cull by room

1. **Keep the shell resident.** Retain floor, walls, actual openings, simplified solid furniture and essential service anchors independently of render detail. Save the selected layout and transient state outside disposable visual nodes. Keep checkout, occupancy and exit detection alive throughout a swap.
2. **Estimate visibility.** Check distance to the nearest opening and project door and window bounds into the camera frustum. Include peripheral windows and both sides of corners. The room containing the player or an active interaction always wins. Start prefetch on approach within 45 m, including the direction of travel from the 4×4.
3. **Choose detail.** Beyond 30 m start with a recessed display, major silhouettes and one rear plane. From 12–30 m keep front stock, rear furniture and a seller silhouette where visible. Within 12 m or when the opening fills a substantial part of the view, show the full room. Retain the current tier for another 3 m on retreat. Pin full detail inside. Tune these thresholds with actual windows and the [visibility range](https://docs.godotengine.org/en/stable/tutorials/3d/visibility_ranges.html) settings and matched captures.
4. **Load without stalls.** If the authored kit uses packed scenes, call [ResourceLoader.LoadThreadedRequest](https://docs.godotengine.org/en/stable/tutorials/io/background_loading.html), poll `LoadThreadedGetStatus` and call `LoadThreadedGet` only when loaded. Attach nodes on the main thread in small batches. Keep the previous tier until the replacement is ready. On failure retain the working shell and retry when the player next approaches. Retire unseen detail after a short cooldown.
5. **Batch locally.** StreetMesh groups by 72 m block, mesh and range. For independently unloaded goods, create separate [MultiMesh](https://docs.godotengine.org/en/stable/tutorials/performance/using_multimesh.html) batches per room, mesh, material and tier. Keep their bounds tight. A whole batch is culled together. Leave animated drawers, fans, shutters and pickups separate. Remove the static instance when ownership passes to a hand.
6. **Cull conservatively.** Profile [occlusion culling](https://docs.godotengine.org/en/stable/tutorials/3d/occlusion_culling.html) on and off. Place `OccluderInstance3D` inside opaque party walls, solid roof slabs and the wall strips around apertures. Leave doors and glazing open to visibility. Deactivate lights, audio loops, particle emitters and detailed skeletal evaluation for unseen rooms. Keep a lightweight schedule and restore it at a supported pose before exposure. A visible reflection also counts as exposure.

### Light, air and sound

- **Static light.** Use [LightmapGI](https://docs.godotengine.org/en/stable/tutorials/3d/global_illumination/using_lightmap_gi.html) on authored static sections with clean UV2 charts and stable placement. Bake only invariant contributions. Runtime-built merchandise needs its own contact shading. Put ambient occlusion into material maps and vertex shading beneath shelves and at joints. Keep moving silhouettes out of fixed shadows.
- **Local light.** Start with one short-range task light in the occupied room. Use emissive geometry for the visible tube or bulb. Restrict a box-projected [ReflectionProbe](https://docs.godotengine.org/en/stable/classes/class_reflectionprobe.html) to the room and capture stable surroundings once. Exclude actors and temporary effects. Avoid recapturing a whole street when a fan moves. The [Mobile renderer](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html) lacks screen-space ambient occlusion, screen-space reflections and volumetric fog. Use a restrained soft mesh for a dusty sun shaft only when direct light crosses an opening.
- **Day and night.** Let the sun and sky establish daylight direction. At night, dim the outside contribution and let warm task light reach the pavement through openings. Check the reverse view for transparent sorting and light leaks. Use the same exposure as the street. Compare controlled transitions with the same events on the city clock.
- **Rain and outage.** Trigger a finite wet print only on a planted foot following a wet crossing. Fade by distance and drying time. On a power cut, use one gentle ballast dip, fade fixture and light together, coast the fan down and stop mains-powered sound. Leave daylight, battery devices and an intelligible way out. Restore once without repeated flashes. Avoid baking a permanent glow into switchable fixtures.
- **Air and sound.** Tie steam to lid position and heat, a short incense curl to the lit stick, and dust to a light beam. Keep them out of faces and adjacent rooms. Place a short-range `AudioStreamPlayer3D` at each audible source. Ring the entrance bell once per actual door movement. Vary quiet conversation, licensed radio music, fan ticks, kitchen sizzle and kettle hiss with their causes. Crossfade a low-pass filter on street ambience deeper inside. [CitySound](../godot/src/Kathmandu/CitySound.cs) uses an indoor flag to lower road noise in shops and the terminal. Keep the horn, UI and footsteps independent.

## 6. Acceptance checklist

The Godot workflow runs [all 63 dressings](../godot/tools/check-shop-rooms.gd) and the [24-shop street](../godot/tools/check-shop-street.gd) after the build. These check physical clearances, support, lighting, stock counts and streaming. The headless checks count frustum coverage, rays, resident instances and scene visibility flags. Their full-mesh triangle budgets precede renderer culling and mesh LOD selection.

### Rendered shop street

Use [profile-shop-street.gd](../godot/tools/profile-shop-street.gd) on a hosted Windows desktop with the imported Godot 4.8 .NET debug build. From `godot/`, supply the console executable in `GODOT` and a new output directory. A headless run cannot supply these counters.

```powershell
$out = (New-Item -ItemType Directory (Join-Path $env:RUNNER_TEMP "shop-views")).FullName
& $env:GODOT --path . --display-driver windows --rendering-method mobile --rendering-driver d3d12 --audio-driver Dummy --windowed --resolution 960x540 --fixed-fps 60 --script res://tools/profile-shop-street.gd -- "--shop-output=$out"
```

This earlier staged daytime view covered 16 trades and three layouts in 24 production rooms. The current fixture includes 21 trades. The original rows gave 24 clear centre rays but only [14 qualifying openings](https://github.com/albalaeff/Everest-Game/actions/runs/52703500744/job/163108335963) at the player's field of view. The profiling script alone moves the rows to x = ±14.6 m, starting at z = −13.7 m with 7.85 m spacing and ∓81.5° yaw towards the street. Each doorway retains its original width.

- **Camera.** Standing eye at (0, 1.63, 0) facing −Z, zero pitch, no input, vertical FOV 71°, near/far 0.045/18,000 m, seed 655. The 960 × 540 window presents a 1920 × 1080 render target. The script checks the captured dimensions.
- **Quality.** High viewport settings with native 3D scale, 4× MSAA, no FXAA, mesh LOD threshold 1 px and occlusion culling enabled. One sun at (−44°, −30°, 0°), four blended splits to 160 m, 4096 shadow atlas. Fixed filmic daylight isolates the shops from city scenery, traffic and weather.
- **Matched views.** Enter from z = 100 m, call the existing room visitor once at the eye, wait eight drawn frames and read three consecutive frames after drawing. Unload at z = 100 m and repeat. Compare each room's active tier, resident stock and both render passes. The fixed 60 Hz step controls the clock. The room visitor advances only on the staged position changes.
- **Aperture test.** After saving the clean frames, switch unshaded, depth-tested cards 13 cm behind the doors from red to green. Their projected spans must be disjoint. An opening counts only if both channels change in the expected directions by at least 0.55 over a continuous 2 × 6 pixel patch at eye height. The cards cast no shadows and appear only in the diagnostic frames. A visible opening does not imply a fully furnished interior at that distance.

#### Windows profile with the stocked rooms

The [hosted run at ea8b8f7b](https://github.com/albalaeff/Everest-Game/actions/runs/53221770253/job/164813877126) saw all 24 apertures in the rendered image. Godot 4.8 .NET used Mobile D3D12 on the Microsoft Basic Render Driver, a 1920 × 1080 viewport and seed 655. Ten rooms showed fittings, six showed only their shells, and eight used the distant exterior. Two local lights were active. On approach and after unloading and returning, all three unmarked frames matched.

| Viewport pass | Objects | Primitives | Draws reported |
|---|---:|---:|---:|
| Visible | 404 | 507,608 | 404 |
| Shadow | 89 | 98,524 | 89 |

These are renderer counters in a staged view. The number of visible interiors differs from the older setup below. This run does not establish frame rates on a gaming PC.

#### Windows baseline

[Source `837a3ed5`](https://github.com/albalaeff/Everest-Game/tree/837a3ed50028f8b16b1598be48d22a6c9271c31a) · [Profiling script used for the run](https://github.com/albalaeff/Everest-Game/blob/a84fd3879331169b37e52bda6e706535437f13cd/godot/tools/profile-shop-street.gd) · [Windows log and frames](https://github.com/albalaeff/Everest-Game/actions/runs/52704028139/job/163110022880)

Godot 4.8 .NET (`6b1d9928d`), Mobile, D3D12, Microsoft Basic Render Driver. **24 of 24 openings** passed. The four most distant openings each passed with a two-pixel strip. The three clean readings on approach and the three on return matched.

| Viewport pass | Objects | Primitives | Draws reported |
|---|---:|---:|---:|
| Visible | 148 | 202,036 | 148 |
| Shadow | 52 | 136,084 | 52 |

Four rooms had fittings active, six had the full shell only and fourteen used the distant exterior. Two local lights were active. At the baseline revision the room visitor measured distance to the room centre at local (0, 1.5, −3.8). On approach the proxy yields to the shell at 54 m or less, fittings activate inside 32 m and lights inside 24 m. On departure the corresponding shell and fitting limits are 60 and 38 m. Non-expedition stock unloads beyond 55 m. The fitting instance count before renderer culling was 4,429, with 15,858 resident. Leaving returned residency to 12,811. The two exterior tiers were mutually exclusive at both observations. No duplicate batch was established, so the rendering policy stays unchanged.

Interpret these as **Godot Mobile viewport counters**. In [the Windows build's renderer](https://github.com/godotengine/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/servers/rendering/renderer_rd/forward_mobile/render_forward_mobile.cpp#L982-L985), visible objects and draws both use the culled geometry list size. [Each shadow pass writes its own list size](https://github.com/godotengine/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/servers/rendering/renderer_rd/forward_mobile/render_forward_mobile.cpp#L1641-L1647), so only the last pass's draw value survives. It does not give a four-cascade draw total. The [primitive counter](https://github.com/godotengine/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/servers/rendering/renderer_rd/forward_mobile/render_forward_mobile.cpp#L2339-L2359) accumulates surface primitives, but the mesh LOD path does not multiply the selected count by the instance count. These fields cannot establish exact D3D12 calls, expanded triangle totals, visible fragments, or hardware frame times.

### Remaining acceptance checks

On a pull request the [grade check](../godot/tools/check-kathmandu-grade.gd) sweeps the player capsule through each new side aisle and uses normal input for entry, payment and exit. In the Windows scene artifact each seller sheet shows the doorway view, the seller and then the side bay at eye height. Compare the full sheets with their corresponding exterior views.

Use hosted tests with an isolated save and a bounded runtime. Record the exact revision, scene, layout, seed, camera, graphics preset, resolution, hardware, frame pacing and exit code. Record **pass**, **fail** or **unavailable** per state. A build or export alone proves none of the visual checks.

- [ ] **Outside.** Approach from both directions on foot and in a vehicle. Stop at 30, 12, 7 and 2 m. Check each window from centre and oblique angles. Identify the trade without its sign. Verify parallax, contact shadows, apparent depth, stock persistence and readable faces. Check the return view looking out.
- [ ] **Enter and exit.** Walk, stop, turn and reverse through each public aisle, including either jamb and the tightest display corner. Try an open drawer, another customer, a closing shutter and a cancelled interaction. Check for collision gaps, clipping, eye-height jumps, blocked exits and buyer prompts through walls.
- [ ] **Trade.** Run the [scene check](../godot/src/Kathmandu/City.Check.cs) following the [development notes](../godot/KATHMANDU.md#development-checks). Confirm front and seller captures, the two-way entrance sweep and checkout for all three shops. Starting at NPR 24,000, buying the first item at each leaves **NPR 3,400**. Reload, reject duplicate and unaffordable purchases, test save failure and inspect the next climb's pack. A pickup or cancellation never alters that balance.
- [ ] **People.** Observe opening, busy service, a quiet spell and closing. Inspect normal speed and individual frames for foot support, reach, grip, believable weight, handoff and release. Interrupt work at each stage. Walk away and return. Look for duplicated goods, snapped shoulders, floating hands and synchronised loops.
- [ ] **Day and night.** Match exterior, doorway, sales desk and reverse cameras. Inspect skin, paper, steel and glass. Check that the rear wall retains detail, mirrors reflect the intended room and signs do not wash out the footpath.
- [ ] **Power cut and restoration.** Trigger outages at noon and after dark during checkout. Check fan deceleration, light and audio synchronisation, usable exits, unchanged receipts and no repeated flashes. Repeat after streaming the room out and back.
- [ ] **Rain and sound.** Cross the wet sill in both directions. Check footprint support and decay. Stand behind a wall, by an open door and beside the source. Verify street attenuation, overlapping voices, one bell per movement and no sound or steam in the next shop.
- [ ] **Stress test with 20+ visible shops.** Use a separate test block with 24 visible openings, mixed trades and all three layout families. Verify the count in the camera view. Include a long oblique street view, a drive past, a fast turn, a full-room visit and a return after unloading. Repeat at night and in rain. This fixture exceeds the three-shop gameplay route.
- [ ] **Performance evidence.** Compare an unchanged street and the dressed version on identical hardware, seed and camera path. Record cold activation separately, then three warmed passes of at least 60 seconds each. Log median, p95 and p99 CPU/GPU frame times, worst streaming stall, draw calls, submitted triangles, peak and post-return memory, active rigs, probes and lights. Check for rising memory and repeated shell swaps over ten laps. For a 60 fps target, start with a 16.7 ms frame budget on the named target machine. Report software captures separately from real-time hardware measurements.

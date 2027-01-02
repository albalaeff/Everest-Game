# What Kathmandu's shops sell

The shared library supplies 250 products and four fittings for walk-in shops and about 4,900 small shops under the houses. It ranges from noodle packets and singing bowls to ice axes, gold necklaces and barber's chairs. The walk-in rooms themselves are in [kathmandu-shops.md](kathmandu-shops.md), the bazaar's goods in [kathmandu-asan.md](kathmandu-asan.md).

## How a good is made

- **Shape**: a Python function for each good in [godot/tools/goods](../godot/tools/goods) (`mountain`, `grocery`, `craft_food`, `textiles`, `paper_phones`, `barber_butcher`, `wear`, `household`, `works`, `square`). [form.py](../godot/tools/goods/form.py) has the tools they share: turned and swept forms, rounded and crushed boxes, folded cloth, and solids blended together and meshed.
- **Stuff**: each point says what it is made of (one of 21: film, tin, brass, nylon, leather, jute, dough, meat, …). [shop_goods.gdshader](../godot/shaders/shop_goods.gdshader) draws the weave, grain, crinkle or beaten facets of each in metres, so a good stays sharp at arm's length. Glass has a [shader](../godot/shaders/shop_glass.gdshader) of its own.
- **Print**: labels, book covers, cloth patterns, dials and screens are one picture, `textures/shop_goods.jpg`, painted by [paint-shop-goods.mjs](../godot/tools/paint-shop-goods.mjs). Every brand and title is invented: keep it so. The painter also writes `shop_prints.gdshaderinc`, which says where each print lies. A second picture, `textures/shop_walls.jpg` by [paint-shop-walls.mjs](../godot/tools/paint-shop-walls.mjs), holds what hangs on a shop's walls and the larger labels: posters, menus, price boards, sacks and shoe boxes. Both painters share [print-kit.mjs](../godot/tools/print-kit.mjs).
- **Shade**: `bake.py` casts rays from every point to see how open it lies and keeps the answer in the colour's alpha.

A piece on a shelf then has a print, a dye, the light its place gets and a seed of its own, so one jar mesh is eight products.

```sh
cd godot/tools/goods
python bake.py ../../goods/ShopGoods.glb [names]   # needs numpy, scikit-image and bpy (Blender as a module)
python check_jars.py ../../goods/ShopGoods.glb
cd ../.. && godot --headless --import
```

[check_jars.py](../godot/tools/goods/check_jars.py) reads the exported mesh. The nearest version of each product must have at least 1,000 triangles. Window glass, price cards, posters and wall tiles are fittings. Every edge of each jar needs a matching edge in the opposite direction, even where a label or crease splits the normals.

For a visual check, face the grain shelf in Ason Provisions. Look at the jars from above the lids, level with the shoulders and up from the sacks. The grain should follow the glass into the neck with no sliver of wall visible across it. The lid has a solid underside, and the glass wall rolls into the base.

The common shapes in [form.py](../godot/tools/goods/form.py) refine angular samples, swept sections, bevels and cloth folds before ambient shading. A design that specifies final counts can subclass `Good` and set `refine = False`. Invalidate the entire cache after changing common geometry.

Pass names to rebuild just those items. The remaining items come from the cache in `/tmp/shop-goods` (`GOODS_CACHE`), so the first run on a machine takes no names. The import also rewrites `sounds/city/*.import`: restore those.

Two traps: Godot turns a node whose name ends in `_wheel`, `_col` or another of its [suffixes](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/node_type_customization.html) into something else, and the good is gone; and a surface wound the wrong way looks whole from one side, so look at a new good from both.

## Close-up goods in the walk-in shops

The 17 [Valley products](../godot/tools/goods/valley.py) have two cuts. The shopkeeper's tray, a centrepiece on each island and the working bench use the fine cut. The surrounding rows use the shelf cut. Godot builds intermediate distance levels for both. Each cut stands on its own measured footprint. The bake checks that the two envelopes agree within 2 mm.

- Thrown vessels have 128 angular samples on the fine model, with a return into the interior. The raised bands follow a closed periodic curve. Look into the mouth of the karuwa, along the spout of a diyo and down through the top hoop of a lokta lantern.
- The sel roti rings have a rippled, browned skin. The yomari taper into a curved pinch. The surface of the curd carries individual air bubbles. In the tea bowls, look for separate rolled leaves above the granular base.
- [Cartons and pouches](../godot/tools/goods/parcels.py) have distinct front and reverse UVs. Cartons have a lap, a tuck flap and a foil seal. Pouches have a recessed base, a crease below the crimp and press lines. The same two-sided artwork wraps around the Ilam caddy.
- The [print sheet](../godot/tools/goods/labels.py) pairs 24 original fronts with 24 backs. It uses the game's Inter and Noto Sans Devanagari fonts. Keep the order aligned with [ShopParcels.gd](../godot/src/Kathmandu/ShopParcels.gd), including tea at indices 4 and 7. On the sheet, each 512 × 640 panel has its reverse three rows below. The stock number is decorative.

From `godot/tools/goods` on a hosted Linux runner with the dependencies above and Pillow 11.3.0 with RAQM support, run

```sh
python valley.py ../../goods/ValleyGoods.glb
python labels.py ../../textures/shop_parcels.jpg
```

After import, run the [room and street checks](kathmandu-shops.md#6-acceptance-checklist). Look across the counter at the stepped packs from the narrowest layout and check the edges of the tray while it slides. Move back through the 13 m transition and check that the printed facing persists. A customer must still have room to reach the seller.

## How a shop is filled

[ShopStock.gd](../godot/src/Kathmandu/ShopStock.gd) says which goods, prints and colours each trade has and sets them out: `shelf` fills a 52 cm bay, `feature` a display table and `under` the spare stock on the board below it. `fill` lays straight facings from the front edge back, `pegs` hangs cards on hooks, `rail` hangs clothes. Backed racks in small shop fronts use the front row to show each print and colour. Gaps in a single row reveal a reserve pack set back one place. Open displays keep multiple rows. Selected stacks of groceries and medicine boxes go two deep in both shop fronts and walk-in rooms. The fruit and vegetables are Asan's own (`Asan/Wares.cs`), lent to the shops by `Produce.cs`.

[ShopKit.gd](../godot/src/Kathmandu/ShopKit.gd) draws them: `thing` places one, and each part of a room makes one batch for each good, so the engine picks the detail by that part's distance. Beyond 13 m a batch of plain printed blocks stands in, seen through the window from across the street.

`tools/check-shop-rooms.gd` counts the pieces, triangles and batches of every room layout and checks that the aisles stay clear.

## The small shops under the houses

[ShopFront.gd](../godot/src/Kathmandu/ShopFront.gd) sets out a shop 1.8 m deep behind each open front of a house: `_lay_out` lays out each of the 80 trades on the [boards](kathmandu-houses.md) with fittings and goods of its own. Close trades, such as the three offices, share a plan and differ in what is shown. Each trade has six **looks**, which change the plan, the side the counter stands on, the joinery, the walls and what is in stock. The house picks one by its place.

[Valley.Fronts.cs](../godot/src/Kathmandu/Valley.Fronts.cs) sets out a shop when you come within 46 m and can see its face, for at most 3 ms a frame, and clears it beyond 54 m. From farther off, a photograph of the same trade and look hangs at the back of the front. The four nearest open shops have a lamp each after dark. Somebody keeps the shop, if there is room to stand among the goods ([who keeps the shops](kathmandu-crowds.md#who-keeps-the-shops)).

The photographs are one picture, `textures/shop_windows.jpg`. Take them again after any change to a layout or a good:

```sh
cd godot
xvfb-run -a -s "-screen 0 256x208x24" godot --path . --audio-driver Dummy --resolution 256x208 --script tools/shoot-shop-windows.gd
godot --headless --import
```

Round the [Boudhanath Stupa](kathmandu-boudhanath.md) a shop also hangs goods by its door and stands some on its step (`_outside`: thangkas, masks, shawls, jerseys, strings of beads, paper lamps, a menu). [SquareTable.gd](../godot/src/Kathmandu/SquareTable.gd) lays the ten tables in that square, each with what the shop behind it sells.

The two wide counters of the market lane, cloth and vegetables, are [MarketStall.gd](../godot/src/Kathmandu/MarketStall.gd)'s.

`tools/check-shop-fronts.gd` sets out every trade and look at three widths. It checks that each holds enough goods, inside its walls and behind its glass, that whoever keeps it doesn't stand in them, and that no two looks are the same.

## What it costs

The shared library occupies about 48.5 MB before import and contains 1,310,899 triangles. Godot generates lower levels of detail. The room check limits a full set of near fittings to 2.7 million triangles and the small-front check to 2.2 million. These counts cover every instance at its highest detail, including stock behind the camera. They do not measure graphics card performance.

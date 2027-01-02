extends Node3D
## The inside of one small shop under a house: 1.8 m deep, open to the street or behind glass. Every
## trade of Trading.cs has a way of its own to set out what it sells, in one of six looks: the plan,
## which way round it lies, the joinery and the paint. The seed moves the stock about, so two of a
## trade and a look differ too. Valley.Fronts.cs calls build when somebody comes near.
## x runs along the front, y up from the shop's floor, z from -1.8 at the back wall to 0 at the step.
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const FAR := 88.
# From the street a shop's goods are made out as far as this, and are blocks in their own colours beyond.
const NEAR := 9.
# The finished walls stand this far in from the shell's, and the back one this far from the step.
const LINING := .1
const BACK := -1.72
const FLOOR := .04
const JOINERY := {
    "walnut": ["6b3f28", "wood"], "pine": ["b98a58", "wood"], "teak": ["8a5632", "wood"], "ebony": ["3a261c", "wood"],
    "white": ["e4e4de", "paint"], "cream": ["d8c7a0", "paint"], "teal": ["2f6f6a", "paint"], "green": ["4c7a55", "paint"],
    "blue": ["35608a", "paint"], "red": ["8a2a24", "paint"], "pink": ["d08aa0", "paint"], "steel": ["8d9598", "metal"], "black": ["26282c", "metal"]
}
# How many arrangements of a shelf each trade of ShopStock.gd has.
const SHELVES := {"trek": 10, "oxygen": 6, "kirana": 11, "craft": 9, "momo": 6, "tea": 6, "textile": 5, "pharmacy": 6, "mobile": 5,
    "barber": 5, "tailor": 6, "butcher": 6, "produce": 9, "mithai": 6, "books": 7, "cafe": 6}
# How a good is set on a shelf: the options of ShopStock.fill, and how many high it is piled at most.
const WAYS := {
    "shoe_sport": {"deep": 1, "lack": .04, "loose_turn": .12, "gap": .03}, "shoe_leather": {"deep": 1, "lack": .04, "loose_turn": .12, "gap": .03},
    "shoe_lady": {"deep": 1, "lack": .04, "loose_turn": .14, "gap": .03}, "slipper": {"deep": 1, "lack": .04, "gap": .02}, "sandal": {"deep": 1, "lack": .04, "gap": .02},
    "shoe_box": {"pile": 4, "deep": 1, "gap": .004, "each": 2}, "jeans_fold": {"pile": 7, "deep": 1, "loose_turn": .06}, "fleece_fold": {"pile": 6, "deep": 1},
    "shawl_fold": {"pile": 8, "deep": 1, "loose_turn": .06}, "towel_fold": {"pile": 7, "deep": 1}, "bolt_flat": {"deep": 1, "gap": .004, "lack": .04, "loose_turn": .03},
    "topi": {"pile": 3, "deep": 1, "loose_turn": .5}, "handbag": {"deep": 1, "lack": .0, "loose_turn": .2}, "satchel": {"deep": 1, "lack": .0, "loose_turn": .2, "size": .86},
    "rice_cooker": {"deep": 1, "lack": .0, "loose_turn": .3}, "blender": {"deep": 1, "lack": .0, "loose_turn": .4}, "iron": {"deep": 1, "gap": .03}, "radio": {"deep": 1, "lack": .0},
    "speaker": {"deep": 1, "size": .5}, "clock": {"deep": 1}, "camera": {"deep": 1, "gap": .04, "loose_turn": .5}, "lens": {"deep": 2, "gap": .02}, "laptop": {"deep": 1, "lack": .0, "loose_turn": .2},
    "watch": {"deep": 3, "gap": .025, "lack": .05}, "glasses": {"deep": 2, "gap": .02, "lack": .03, "loose_turn": .12}, "bust": {"deep": 1, "gap": .03, "lack": .0}, "bangles": {"deep": 3, "gap": .012, "pile": 1},
    "rings": {"deep": 2, "gap": .02}, "cosmetics": {"deep": 2, "gap": .02}, "polish": {"deep": 3, "gap": .012}, "bear": {"deep": 1, "gap": .01, "loose_turn": .4, "lack": .02},
    "toy_car": {"deep": 1, "gap": .03, "loose_turn": .7}, "doll_box": {"deep": 1, "gap": .006}, "football": {"deep": 1, "gap": .02}, "globe": {"deep": 1, "loose_turn": .8, "lack": .0},
    "trophy": {"deep": 1, "gap": .02, "loose_turn": .2}, "binders": {"deep": 1, "gap": .002, "loose": .0, "lack": .15, "loose_turn": .0}, "pots": {"deep": 1, "lack": .0}, "clay_pot": {"deep": 1, "gap": .02, "loose_turn": 3.}, "planter": {"deep": 1, "gap": .03},
    "paint_tin": {"pile": 2, "deep": 1, "gap": .01, "loose_turn": .1, "each": 1}, "paint_small": {"pile": 3, "deep": 2, "each": 2, "gap": .008, "loose_turn": .1},
    "tap": {"deep": 1, "gap": .05, "lack": .0}, "tap_garden": {"deep": 2, "gap": .03}, "drill": {"deep": 1, "gap": .03, "loose_turn": .2}, "wire_coil": {"pile": 2, "deep": 1, "gap": .01, "loose": .0},
    "padlock": {"deep": 3, "gap": .02}, "switches": {"pile": 3, "deep": 1, "gap": .02}, "bulb": {"deep": 3, "gap": .012, "lack": .05}, "oil_can": {"deep": 2, "gap": .008, "each": 2}, "helmet_bike": {"deep": 1, "gap": .02, "loose_turn": .3, "lack": .0},
    "headlight": {"deep": 1, "gap": .02}, "battery": {"deep": 1, "gap": .03, "lack": .0}, "inverter": {"deep": 1, "gap": .04, "pile": 2}, "stove": {"deep": 1}, "tile_box": {"deep": 1, "pile": 3, "gap": .01},
    "loaves": {"deep": 1, "gap": .02, "lack": .0}, "cake": {"deep": 1, "gap": .03, "lack": .0}, "juice": {"deep": 2, "gap": .03, "lack": .0}, "water_jar": {"deep": 1, "gap": .02}, "cards": {"deep": 1, "gap": .02}, "tooth": {"deep": 1, "gap": .06},
    "bucket": {"deep": 1, "gap": .02}, "money": {"deep": 1}, "tray_cake": {"deep": 1}, "tray_croissant": {"deep": 1}, "sweet_box": {"pile": 4, "deep": 1}, "notebook": {"tip": -90, "pile": 7, "deep": 1, "loose_turn": .1},
    "gear_box": {"pile": 2, "deep": 1}, "case_hard": {"pile": 2, "deep": 1}, "phone_box": {"pile": 2, "deep": 3, "gap": .004}, "phone": {"deep": 2, "gap": .05, "lack": .0}, "charger": {"deep": 2, "gap": .02},
    "spray": {"deep": 3, "gap": .012}, "shampoo": {"deep": 3, "gap": .008}, "medicine_box": {"pile": 6, "deep": 4, "gap": .003, "loose_turn": .03}, "carton": {"pile": 2, "deep": 3}, "tin": {"pile": 3, "deep": 3}, "noodles": {"pile": 2, "deep": 4},
    "bottle_drink": {"deep": 3, "each": 2, "lack": .06}, "tumbler": {"deep": 4, "gap": .014}, "book": {"deep": 1, "gap": .001, "loose": .0, "lack": .0}, "pens": {"deep": 1, "gap": .04}, "soap": {"pile": 5, "deep": 3}, "coffee_bag": {"deep": 3, "each": 2},
    "lantern": {}, "dryer": {"deep": 1, "gap": .03}, "clippers": {"deep": 1, "gap": .04}, "eggs": {"pile": 4, "deep": 1}, "poly_bag": {"deep": 2}, "bowls": {"pile": 2, "deep": 2}, "plates": {"pile": 2, "deep": 1},
    "sewing": {"deep": 1}, "thread": {"deep": 3, "gap": .01}, "cone": {"deep": 3, "gap": .016}, "buddha": {"deep": 1, "gap": .02}, "mask": {"deep": 1}, "first_aid": {"deep": 1}, "trolley": {"deep": 1},
    "pills": {"deep": 3, "pile": 2}, "syrup": {"deep": 3, "each": 2}, "jar_big": {"deep": 2, "gap": .02}, "kettle": {"deep": 1, "gap": .03, "loose_turn": .4}, "cooker": {"deep": 1, "gap": .03, "loose_turn": .3}, "flask": {"deep": 2, "gap": .014},
    "bowl_sing": {"deep": 1, "gap": .03, "size": 1.3}, "biscuits": {"pile": 5, "deep": 3, "gap": .004}, "sack_rice": {"deep": 1}, "jar_label": {"pile": 2, "deep": 3, "each": 2}, "incense": {"deep": 4, "gap": .012}
}
# What a wall of the room is painted, by the kind of shop.
const PLAIN := ["d8cfb8", "c9d3cc", "d9c3a8", "b9c9cf", "cfc6d3", "dcd8c6"]
const WARM := ["c98f5a", "b5644a", "d3b27a", "a8b08a", "c7a08a"]
const CLEAN := ["e6eae8", "d5e4e4", "e9e4d8", "dfe6ee"]
const RICH := ["7a2f34", "2f5f5a", "8a6a3a", "4a3a5a", "a8573a", "2f4a63"]

var k: RefCounted
var s := Stock.new()
var w := 3.
# Half the width between the finished walls.
var h := 1.4
var trade := 0
var glass := false
var wood := "walnut"
var mirrored := 1.
var plan := 0
var first := 0
# Where whoever keeps the shop stands: x, z, which way they look, how high the counter before them is, if there is one, and
# 1 if it has the height and the room for both hands on it. Empty in a shop that leaves nobody room to stand.
var keeper := PackedFloat32Array()
# Every counter as it is put up: the middle of its top, how wide and how deep.
var _counters: Array[AABB] = []
var _look := 0
var _asked := 0
var _table := false

func build(trade_: int, width: float, glazed: bool, look: int, seed_: int, outside := -1., awning := false) -> void:
    arrange(trade_, width, glazed, look, seed_, outside, awning)
    finish_stock()

# Streamed fronts can spend a frame hidden between layout and submission.
func finish_stock() -> void:
    k.flush()

# Everything in its place, not yet in the scene: tools/check-shop-fronts.gd looks it over there.
# outside: how far the door posts stand out from the wall, for a shop that hangs goods by its door.
func arrange(trade_: int, width: float, glazed: bool, look: int, seed_: int, outside := -1., awning := false) -> void:
    trade = trade_
    glass = glazed
    w = width
    h = width*.5 - LINING
    _look = look
    mirrored = 1. if look % 2 == 0 else -1.
    plan = look % 3
    first = (seed_ + look*61) % 400
    k = Kit.new(self, FAR, NEAR)
    _lay_out()
    if glazed:
        _glaze()
    if outside >= 0.:
        _outside(outside, awning)
    _tend()

# Somebody keeps the shop: behind the longest counter, as near its middle as what stands about there allows, and rather
# where nothing on it is in the way of the hands. Without a counter, or hidden behind what stands on it, beside the goods.
func _tend() -> void:
    var around: Array[AABB] = k.inside(AABB(Vector3(-h, FLOOR + .05, BACK), Vector3(2*h, 1.66, -BACK)))
    var best := INF
    for top in _counters:
        for i in floori((top.size.x - .4)/.16) + 1:
            for x in ([top.get_center().x] if i == 0 else [top.get_center().x - i*.08, top.get_center().x + i*.08]):
                for off in [.19, .25]:
                    var z: float = top.position.z - off
                    if absf(x) > h - .27 or not _free(around, x, z):
                        continue
                    var hands: bool = off < .2 and top.end.y > .9 and _bare(around, AABB(Vector3(x - .33, top.end.y + .015, top.position.z), Vector3(.66, .1, .2)))
                    var cost: float = 2. - top.size.x + absf(x - top.get_center().x)*.3 + off + (0. if hands else .5) + (0. if _seen(around, x, z) else 1.)
                    if cost < best:
                        best = cost
                        keeper = [x, z, 0., top.end.y, 1. if hands else 0.]
                    break
    if not keeper.is_empty() and _seen(around, keeper[0], keeper[1]):
        return
    best = 1. if not keeper.is_empty() else INF
    for i in 8:
        for j in ceili(2*h/.12):
            var x := -h + .3 + j*.12
            var z := -.46 - i*.12
            if x > h - .3 or not _free(around, x, z):
                continue
            var cost := absf(z + .94)*.6 + absf(x - mirrored*(h - .5))*.2 + (0. if _seen(around, x, z) else 1.)
            if cost < best:
                best = cost
                keeper = [x, z, -signf(x)*minf(.35, absf(x)*.3), 0., 0.]

# Room for the legs with their shoes, and for shoulders and elbows.
func _free(around: Array[AABB], x: float, z: float) -> bool:
    return _bare(around, AABB(Vector3(x - .19, FLOOR + .05, z - .14), Vector3(.38, .78, .31))) and _bare(around, AABB(Vector3(x - .27, .86, z - .16), Vector3(.54, .82, .32)))

func _seen(around: Array[AABB], x: float, z: float) -> bool:
    return _bare(around, AABB(Vector3(x - .1, 1.38, z + .16), Vector3(.2, .28, -.08 - z - .16)))

func _bare(around: Array[AABB], room: AABB) -> bool:
    for own in around:
        if own.intersects(room):
            return false
    return true

# How the goods' shine sees the street, and whether the lamps are lit.
func tell(yaw: float, supply: float, daylight: float, reach := 0.) -> void:
    for batch in get_children():
        if batch is MultiMeshInstance3D:
            # Set once when a streamed shop is built. Permanent stalls and rooms keep full coverage.
            if reach > 0.:
                batch.set_instance_shader_parameter("shop_edge", Vector4(position.x, position.y, position.z, reach))
            batch.set_instance_shader_parameter("supply", supply)
            if batch.is_in_group("shop_goods"):
                batch.set_instance_shader_parameter("room_yaw", yaw)
                batch.set_instance_shader_parameter("daylight", daylight)

# One of a few. The joinery and the walls, asked for first, change with every look.
func _pick(from: Array) -> Variant:
    _asked += 1
    var which := trade*7 + _look + _asked*(_look/from.size()) if _asked < 3 else posmod(hash(Vector3i(trade, _asked, _look)), 1000)
    return from[which % from.size()]

# Rooms and fittings ------------------------------------------------------------------------

func _shell(walls: Array, floors := ["9a9284", "8a5a44", "6f7a78", "b5a78a"], light := "", plinth := "") -> void:
    var paint: String = _pick(walls)
    k.box(Vector3(0, 1.24, BACK - .025), Vector3(w - .02, 2.44, .05), paint, "plaster")
    for e in [-1, 1]:
        k.box(Vector3(e*(h + .02), 1.24, -.93), Vector3(.04, 2.44, 1.56), Color(paint).darkened(.08).to_html(false), "plaster")
        if plinth:
            k.box(Vector3(e*(h - .02), .64, -.93), Vector3(.04, 1.2, 1.54), plinth, "tile")
    if plinth:
        k.box(Vector3(0, .64, BACK + .02), Vector3(2*h, 1.2, .04), plinth, "tile")
    # A glass front stands .07 m in from the step.
    var ends := -.09 if glass else -.03
    k.box(Vector3(0, .02, (ends - 1.75)/2), Vector3(w - .02, .04, ends + 1.75), _pick(floors), "tile")
    if light == "":
        light = _pick(["tube", "tube", "bulbs", "panel"])
    match light:
        "tube":
            k.box(Vector3(0, 2.36, -.95), Vector3(1.24, .05, .06), "e8e8e4")
            k.tube(Vector3(0, 2.325, -.95), Vector3(.032, 1.18, .032), "fffaf0", "light", Vector3(0, 0, PI/2))
        "bulbs":
            for x in ([-.55, .55] if h > 1.2 else [0.]):
                k.rod(Vector3(x*h, 2.44, -.9), Vector3(x*h, 2.2, -.9), .008, "26282c")
                k.tube(Vector3(x*h, 2.2, -.9), Vector3(.18, .07, .18), _pick(["3f6a4a", "8a2a24", "26282c", "d8a63a"]))
                k.oval(Vector3(x*h, 2.15, -.9), Vector3.ONE*.075, "fff2d0", "light")
        "panel":
            for x in ([-.5, .5] if h > 1.3 else [0.]):
                k.box(Vector3(x*h, 2.42, -.95), Vector3(.5, .04, .5), "ffffff", "light")

# Go to a wall: 0 the back one, -1 the left, 1 the right one. used: how far fittings on the back wall
# come out. Gives half the wall's length; on it x runs along the wall and z into the room.
func _wall(which: int, used := .38) -> float:
    if which == 0:
        k.turn_to(Vector3(0, 0, BACK))
        return h
    var from := BACK + used
    k.turn_to(Vector3(which*h, 0, (from - .36)*.5), -which*PI/2)
    return (-.36 - from)*.5

func _open() -> void:
    k.turn_to()

func _wooden() -> Array:
    return JOINERY[wood]

# Shelves from a to b along the wall, a board at each height in ys. goods name what lies on them, going
# on from cell to cell by step.
func _rack(a: float, b: float, ys: Array, goods: Array, o := {}) -> void:
    var deep: float = o.get("deep", .34)
    var top: float = o.get("top", 2.08)
    var fin := _wooden()
    var n := maxi(1, roundi((b - a)/.56))
    var cell := (b - a)/n
    var base: float = ys[0]
    if base > FLOOR + .06:
        k.box(Vector3((a + b)/2, (FLOOR + base)/2 - .02, deep/2), Vector3(b - a, base - FLOOR, deep - .03), Color(fin[0]).darkened(.12).to_html(false), fin[1])
        for c in n:
            k.box(Vector3(a + (c + .5)*cell, (FLOOR + base)/2, deep - .008), Vector3(cell - .03, base - FLOOR - .06, .016), fin[0], fin[1])
            k.box(Vector3(a + (c + .5)*cell, base - .1, deep + .006), Vector3(.1, .012, .014), "c9cdcf", "metal")
    if o.get("closed", true):
        k.box(Vector3((a + b)/2, (base + top)/2, .022), Vector3(b - a, top - base, .044), Color(fin[0]).lightened(.12 if fin[1] == "wood" else .0).to_html(false), fin[1])
    for c in n + 1:
        var x := a + c*cell
        if fin[1] == "metal":
            for z in [.07, deep - .02]:
                k.box(Vector3(clampf(x, a + .015, b - .015), top/2, z), Vector3(.03, top, .03), fin[0], "metal")
        elif c == 0 or c == n or c % 2 == 0:
            k.box(Vector3(clampf(x, a + .012, b - .012), (base + top)/2, deep/2 + .01), Vector3(.024, top - base, deep - .02), fin[0], fin[1])
    if fin[1] != "metal":
        k.box(Vector3((a + b)/2, top + .012, deep/2 + .008), Vector3(b - a + .03, .03, deep + .02), fin[0], fin[1])
    s.backed_bay = o.get("closed", true)
    var step: int = o.get("step", 1)
    var across: int = o.get("across", 1)
    for l in ys.size():
        var y: float = ys[l]
        k.box(Vector3((a + b)/2, y - .012, deep/2 + .012), Vector3(b - a - .02, .024, deep - .012), fin[0], fin[1])
        if o.get("lip", false):
            k.box(Vector3((a + b)/2, y + .012, deep + .004), Vector3(b - a - .02, .05, .01), Color(fin[0]).lightened(.1).to_html(false), fin[1])
        var next: float = ys[l + 1] if l + 1 < ys.size() else top
        for c in n:
            var kind: String = goods[posmod(l*step + c*across + (first if o.get("any", false) else 0), goods.size())]
            _cell(kind, Vector3(a + (c + .5)*cell, y + .001, deep/2 + .03), cell - .03, deep - .06, next - y - .035, first + l*7 + c*3)
    s.backed_bay = false

# A cell of a shelf: "trade" or "trade:n" for one of ShopStock's arrangements, else a good.
func _cell(kind: String, p: Vector3, wide: float, deep: float, high: float, i: int) -> void:
    if kind == "":
        return
    var parts := kind.split(":")
    if SHELVES.has(parts[0]):
        # Those arrangements fill a shelf of .53 m by .36.
        var many: int = SHELVES[parts[0]]
        var kept: Transform3D = k.shrink(Vector3(p.x, p.y, p.z - deep/2 + .18*minf(1., wide/.53)), minf(1., wide/.53))
        s.shelf(k, parts[0], Vector3.ZERO, i if parts.size() == 1 else int(parts[1]) + many*(i % 23))
        k.restore(kept)
        return
    var o: Dictionary = WAYS.get(kind, {}).duplicate()
    var own: AABB = k.bounds(kind)
    if own.position.y < -.05:
        for c in maxi(1, floori(wide/(own.size.x + .03))):
            s.put(k, kind, p + Vector3((c - (floori(wide/(own.size.x + .03)) - 1)*.5)*(own.size.x + .03), high, 0), 0, i + c, minf(1., high/own.size.y))
        return
    var tall := own.size.y
    if o.has("tip"):
        tall = own.size.z
    o.size = minf(o.get("size", 1.), minf(high/tall, wide/minf(own.size.x, own.size.z if own.size.x > wide else own.size.x)))
    o.high = clampi(floori(high/(tall*float(o.size))), 1, o.get("pile", 1))
    o.i = i
    s.against_wall = not _table
    s.fill(k, kind, p, Vector2(wide, deep), o)
    s.against_wall = true

# A rail on brackets with garments along it, edge on, or face on when they are to be looked at.
func _rail(goods: Array, a: float, b: float, y: float, face := false, out := .3, pitch := .075) -> void:
    k.rod(Vector3(a, y, out), Vector3(b, y, out), .022, "b6c1bd", "metal")
    for x in [a + .04, b - .04]:
        k.rod(Vector3(x, y, .03), Vector3(x, y, out), .018, "b6c1bd", "metal")
    if face:
        var x := a + .06
        var i := first
        while x < b:
            var good: String = goods[i % goods.size()]
            var wide: float = k.bounds(good).size.x
            if x + wide > b + .08:
                break
            s.put(k, good, Vector3(x + wide/2, y, out), 0, i)
            x += wide + .025
            i += 1
        return
    var many := maxi(1, floori((b - a - .1)/pitch))
    for j in many:
        s.put(k, goods[(j/5 + first) % goods.size()], Vector3(a + .05 + (j + .5)*(b - a - .1)/many, y, out), 90 + (s._r(first + j*2.) - .5)*12., first + j/2)

# Things hung flat on the wall in one row or more: posters, thangkas, clocks, tools.
func _hang(good: String, prints: Array, a: float, b: float, y: float, rows := 1, gap := .06, size := 1., out := .012) -> void:
    var own: AABB = k.bounds(good)
    var wide := own.size.x*size
    var n := maxi(1, floori((b - a + gap)/(wide + gap)))
    # A poster wider than the wall is narrow is left out.
    if wide > b - a + .04:
        return
    var hues: Array = Stock.HUES.get(good, ["ffffff"])
    for r in rows:
        for c in n:
            var i := first + r*5 + c
            var x := (a + b)/2 + (c - (n - 1)*.5)*maxf(wide + gap, minf((b - a)/n, wide*1.35))
            k.thing(good, Vector3(x, y - r*(own.size.y*size + gap), out - own.position.z*size + .04), Vector3.ZERO, prints[posmod(r*n + c + first % 7, prints.size())], hues[i % hues.size()], 1., size)

# A board of hooks with cards, tools or belts on it.
func _hooks(goods: Array, a: float, b: float, y: float, drop: float, rows: int, back := "a98457") -> void:
    k.box(Vector3((a + b)/2, y - drop*rows/2 + .06, .024), Vector3(b - a, drop*rows + .1, .048), back, "wood" if back == "a98457" else "paint")
    for r in rows:
        s.pegs(k, goods[r % goods.size()], Vector3((a + b)/2, 0, .24), b - a - .06, y - r*drop, {"i": first + r*3, "deep": .1, "pitch": k.bounds(goods[r % goods.size()]).size.x + .03})

# A show case: a plinth, two lit shelves behind glass and a top to lean on.
func _case(x: float, z: float, wide: float, goods: Array, over: Array, tall := .92) -> void:
    var fin := _wooden()
    var deep := .46
    var base := .3
    k.box(Vector3(x, (FLOOR + base)/2, z), Vector3(wide, base - FLOOR, deep), fin[0], fin[1])
    var mid := (base + tall)/2
    k.box(Vector3(x, (base + tall)/2, z - deep/2 + .01), Vector3(wide, tall - base, .02), Color(fin[0]).lightened(.15).to_html(false), fin[1])
    k.box(Vector3(x, mid, z), Vector3(wide - .03, .012, deep - .07), "cfdcdc", "ceramic")
    for e in [-1, 1]:
        for f in [-1, 1]:
            k.box(Vector3(x + e*(wide/2 - .01), (base + tall)/2, z + f*(deep/2 - .01)), Vector3(.02, tall - base, .02), "c9cdcf", "metal")
        k.pane(Vector3(x + e*(wide/2 - .004), base, z), Vector3(.005, tall - base, deep - .05))
        k.box(Vector3(x + e*(wide/2 - .01), tall, z), Vector3(.022, .022, deep), "c9cdcf", "metal")
        k.box(Vector3(x, tall, z + e*(deep/2 - .01)), Vector3(wide, .022, .022), "c9cdcf", "metal")
    k.pane(Vector3(x, base, z + deep/2 - .006), Vector3(wide - .04, tall - base, .005))
    k.box(Vector3(x, tall - .014, z - deep/2 + .045), Vector3(wide - .08, .018, .022), "fffaf0", "light")
    var n := maxi(1, roundi((wide - .06)/.52))
    var cell := (wide - .06)/n
    _table = true
    for c in n:
        for l in 2:
            _cell(goods[(l*n + c) % goods.size()], Vector3(x + (c - (n - 1)*.5)*cell, (base if l == 0 else mid + .006) + .002, z), cell - .02, deep - .1, (tall - base)/2 - .045, first + c*5 + l*11)
    _table = false
    k.pane(Vector3(x, tall + .008, z), Vector3(wide, .008, deep))
    _on(over, x, tall + .017, z, wide)
    _counters.append(AABB(Vector3(x - wide/2, 0, z - deep/2), Vector3(wide, tall + .016, deep)))

# A counter with something of its own on the front: planks, tiles, a cloth or bright laminate.
func _counter(x: float, z: float, wide: float, over: Array, front := "", tall := .88) -> void:
    var fin := _wooden()
    var deep := .46
    if front == "":
        front = _pick(["planks", "tiles", "laminate", "panels"])
    k.box(Vector3(x, (FLOOR + tall)/2, z), Vector3(wide, tall - FLOOR, deep - .04), Color(fin[0]).darkened(.1).to_html(false), fin[1])
    k.box(Vector3(x, tall + .018, z), Vector3(wide + .05, .036, deep + .04), _pick(["6b3f28", "d8d8d0", "3a3f44", fin[0]]), "ceramic" if front != "planks" else "wood")
    var face := z + deep/2 - .012
    match front:
        "planks":
            for j in roundi(wide/.14):
                k.box(Vector3(x - wide/2 + (j + .5)*wide/roundi(wide/.14), (FLOOR + tall)/2, face), Vector3(wide/roundi(wide/.14) - .008, tall - FLOOR - .05, .02), Color(fin[0]).lightened(.08*(j % 3)).to_html(false), "wood")
        "tiles":
            var print_: int = _pick([0, 2, 4, 6])
            var many := maxi(1, roundi(wide/.42))
            for j in many:
                for r in 2:
                    k.thing("tile_panel", Vector3(x + (j - (many - 1)*.5)*wide/many, FLOOR + .42*(r + 1) - .01, face), Vector3.ZERO, print_, "ffffff", 1., .84)
        "laminate":
            k.box(Vector3(x, (FLOOR + tall)/2, face), Vector3(wide - .02, tall - FLOOR - .04, .02), _pick(["c8202a", "1f5aa8", "e0a31c", "2f7a5a", "e8e8e4", "d9601c"]), "ceramic")
            k.box(Vector3(x, tall*.55, face + .012), Vector3(wide - .02, .05, .012), "c9cdcf", "metal")
        "panels":
            var many := maxi(1, roundi(wide/.5))
            for j in many:
                k.box(Vector3(x + (j - (many - 1)*.5)*wide/many, (FLOOR + tall)/2, face), Vector3(wide/many - .07, tall - FLOOR - .16, .022), fin[0], fin[1])
    _on(over, x, tall + .037, z, wide)
    _counters.append(AABB(Vector3(x - wide/2, 0, z - deep/2 - .02), Vector3(wide, tall + .036, deep + .04)))

# What stands on a counter: a trade's own display ("*momo:0", 1.5 m wide) or goods side by side.
func _on(over: Array, x: float, y: float, z: float, wide: float) -> void:
    var plain := []
    for one in over:
        if one is String and one.begins_with("*"):
            var parts: PackedStringArray = one.substr(1).split(":")
            if wide > 1.42:
                s.against_wall = false
                s.feature(k, parts[0], Vector3(x, y, z), int(parts[1]))
                s.against_wall = true
                return
            _table = true
            _cell(parts[0], Vector3(x, y, z), minf(.56, wide), .4, .4, first)
            _table = false
            return
        plain.append(one)
    if plain.is_empty():
        return
    var total := 0.
    for one in plain:
        total += k.bounds(one).size.x
    var gap := (wide - total)/plain.size()
    if gap < .0:
        plain.pop_back()
        _on(plain, x, y, z, wide)
        return
    var at := x - wide/2
    for one in plain:
        var own: AABB = k.bounds(one)
        s.put(k, one, Vector3(at + gap/2 - own.position.x, y, z), (s._r(first + at*9.) - .5)*24., first + int(at*10.))
        at += own.size.x + gap

# An office desk with its computer, the clerk's chair behind it and visitors' chairs before it.
func _desk(x: float, z: float, wide: float, over := [], visitors := 2) -> void:
    var fin := _wooden()
    k.box(Vector3(x, .745, z), Vector3(wide, .03, .56), Color(fin[0]).lightened(.06).to_html(false), fin[1])
    for e in [-1, 1]:
        k.box(Vector3(x + e*(wide/2 - .17), .385, z), Vector3(.32, .69, .5), fin[0], fin[1])
    k.box(Vector3(x, .46, z + .22), Vector3(wide - .6, .52, .02), Color(fin[0]).darkened(.1).to_html(false), fin[1])
    s.put(k, "computer", Vector3(x - wide*.18, .761, z - .02), 160, first % 2)
    _on(over, x + wide*.27, .761, z + .02, wide*.42)
    s.put(k, "chair_office", Vector3(x - wide*.1, FLOOR, z - .52), 6, first)
    for j in visitors:
        s.put(k, "chair_wood", Vector3(x + (j - (visitors - 1)*.5)*.56, FLOOR, z + .5), 180 + (j - .5)*16., first)

# A table with stools or chairs and a meal on it.
func _dine(x: float, z: float, meal: Array, chairs := "stool", cloth := "") -> void:
    var top: String = cloth if cloth else _pick(["d8d8d0", "7a4a2c", "b3202c", "2f6f6a"])
    k.box(Vector3(x, .73, z), Vector3(.72, .03, .5), top, "ceramic" if not cloth else "fabric")
    if cloth:
        for e in [-1, 1]:
            k.box(Vector3(x, .63, z + e*.252), Vector3(.72, .2, .008), Color(cloth).darkened(.06).to_html(false), "fabric")
            k.box(Vector3(x + e*.362, .63, z), Vector3(.008, .2, .5), Color(cloth).darkened(.1).to_html(false), "fabric")
    for a in [-1, 1]:
        for b in [-1, 1]:
            k.rod(Vector3(x + a*.31, FLOOR, z + b*.2), Vector3(x + a*.31, .72, z + b*.2), .028, "3a3e44", "metal")
        s.put(k, chairs, Vector3(x + a*(.5 if chairs == "stool" else .56), FLOOR, z + .02), -a*90 + 8, first)
    for j in meal.size():
        s.put(k, meal[j], Vector3(x + (j - (meal.size() - 1)*.5)*(.66/meal.size()), .746, z + .05*(1 - 2*(j % 2))), 30.*j, first + j)

# Crates of greens or fruit on steps up to the back.
func _tiers(a: float, b: float, z: float, steps := 3) -> void:
    var n := maxi(1, floori((b - a)/.53))
    var cell := (b - a)/n
    for r in steps:
        var y := .12 + r*.24
        k.box(Vector3((a + b)/2, y - .02, z - r*.37), Vector3(b - a, .03, .37), "8f6a40", "wood")
        k.box(Vector3((a + b)/2, (FLOOR + y)/2 - .02, z - r*.37 + .17), Vector3(b - a, y - FLOOR, .02), "7a5a38", "wood")
        for c in n:
            var i := first + r*5 + c
            var p := Vector3(a + (c + .5)*cell, y - .004, z - r*.37)
            s.slats(k, p, minf(.5, cell - .02), .12, .35)
            k.heap(_crop(i), p + Vector3.UP*.012, Vector2(minf(.475, cell - .045), .325), .19)

func _crop(i: int) -> int:
    return Stock.GREENS[(i*4) % 19]

func _floor_row(goods: Array, a: float, b: float, z: float, yaw := 0., gap := .06) -> void:
    var x := a
    var i := first
    for turn in 24:
        var good: String = goods[turn % goods.size()]
        var own: AABB = Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), Vector3.ZERO)*k.bounds(good)
        if x + own.size.x > b + .02:
            return
        s.put(k, good, Vector3(x - own.position.x, FLOOR, z), yaw + (s._r(i*1.7) - .5)*6., i)
        x += own.size.x + gap
        i += 1

func _posters(which: Array, a: float, b: float, y := 2.1, rows := 1, size := 1.) -> void:
    _hang("poster", which, a, b, y, rows, .05, size)

func _menu(number: int, x: float, y := 2.16, size := 1.) -> void:
    size = minf(size, (2*h - .1)/1.05)
    k.thing("board", Vector3(x, y, .05), Vector3.ZERO, number, "ffffff", 1., size)

# Strings of small packets across the opening, as every corner shop hangs them.
func _strings(goods: Array, z := -.4) -> void:
    k.rod(Vector3(-h, 2.12, z), Vector3(h, 2.12, z), .014, "7a5a38", "wood")
    var n := floori(2*h/.11)
    for j in n:
        # Umbrellas take the end by the wall, packets the whole width.
        if s._r(first + j) > .72 or goods[0] == "umbrella" and (j*2 > n*.8) == (mirrored > 0.):
            continue
        s.put(k, goods[(j/4) % goods.size()], Vector3(-h + (j + .5)*2*h/n, 2.11, z), 0, first + j/2, 1.)

func _glaze() -> void:
    # The frame is the house's own (Fittings.cs): a door left of the middle and a sill of .42 m.
    _open()
    for e in [-1, 1]:
        k.pane(Vector3(e*w*.335, .44, -.145), Vector3(w*.31, 1.55, .006))
    k.pane(Vector3(0, .2, -.145), Vector3(w*.32, 1.8, .006))
    k.pane(Vector3(0, 2.05, -.145), Vector3(w - .08, .36, .006))

# Outside ------------------------------------------------------------------------------------

# Round the stupa the shops come out to the street: goods by the door and under the awning, a menu or a few pots on the
# paving. Whoever looks in still sees the middle of the shop, and nothing comes out as far as the awning.
func _outside(out: float, awning: bool) -> void:
    _open()
    k.part()
    var m := mirrored
    var e := w*.5
    match trade:
        25: # Thangkas over one another, on both sides if there is room.
            for side in ([-1, 1] if w > 2.1 else [m]):
                for j in 2:
                    k.thing("thangka", Vector3(side*(e - .36), 2.36 - j*.84, out + .035), Vector3.ZERO, posmod(first + j*2 + int(side), 6), "ffffff", 1., .95 - j*.13)
        139: # Masks one under another, flags and beads across from them.
            for j in 5:
                s.put(k, Stock.MASKS[(j*3 + first) % 4], Vector3(m*(e - .13), 2.3 - j*.27, out + .01), (s._r(first + j*2.) - .5)*12., 0, 1.08)
            for j in 2:
                s.put(k, "flags_hang", Vector3(-m*(e - .14 - j*.23), 2.36 - .06*j, out + .02), 0, first + j)
            _beaded(-m*(e - .56), out, 3)
        145: # Flags on one side, a mandala on the other.
            s.put(k, "flags_hang", Vector3(-m*(e - .15), 2.36, out + .02))
            k.thing("thangka", Vector3(m*(e - .32), 2.34, out + .035), Vector3.ZERO, [1, 3, 5][first % 3], "ffffff", 1., .82)
            _beaded(-m*(e - .34), out, 2)
        11: # Masks and paper lamps.
            for j in 4:
                s.put(k, Stock.MASKS[(j + first) % 4], Vector3(m*(e - .13), 2.2 - j*.28, out + .01), (s._r(first + j*2.) - .5)*12., 0, 1.1)
            _lanterns(out, awning)
        23:
            _lanterns(out, awning)
            # Sheets of dyed paper over a rod.
            k.rod(Vector3(m*(e - .52), 2.1, out + .03), Vector3(m*(e - .02), 2.1, out + .03), .012, "7a5a38", "wood")
            for j in 3:
                k.box(Vector3(m*(e - .1 - j*.17), 1.72, out + .03 + .011*(j % 2)), Vector3(.16, .74, .007), ["d9542c", "e3b63a", "2f6a6a", "8a2f5a", "6a8a4a"][(j*2 + first) % 5], "paper")
        9, 10, 14, 135: # Shawls on a rail on both sides.
            for side in [-1, 1]:
                var from: float = side*(e - .04)
                var to: float = side*(e - (.84 if w > 2.4 else .46))
                k.rod(Vector3(from, 2.24, out + .27), Vector3(to, 2.24, out + .27), .022, "b6c1bd", "metal")
                for x in [from, to]:
                    k.rod(Vector3(x*.99, 2.24, 0), Vector3(x*.99, 2.24, out + .275), .016, "b6c1bd", "metal")
                for j in 2 if w > 2.4 else 1:
                    s.put(k, "shawl_hang", Vector3(side*(e - .24 - j*.38), 2.235, out + .27), (s._r(first + j*3. + side) - .5)*16., first + j*2 + int(side) + 1)
        3: # Yak wool: jerseys, caps and socks.
            for side in ([-1, 1] if w > 2.1 else [m]):
                s.put(k, "sweater", Vector3(side*(e - .35), 2.34, out + .09), 0, first + int(side) + 1)
                k.rod(Vector3(side*(e - .66), 2.35, out + .09), Vector3(side*(e - .02), 2.35, out + .09), .018, "7a5a38", "wood")
            for j in 5:
                s.put(k, "socks", Vector3(m*(e - .1 - j*.13), 1.56, out + .04), 0, first + j, 1.1)
        28, 110:
            for side in [-1, 1]:
                _beaded(side*(e - .06), out, 4 if w > 2.1 else 2)
        7: # Second-hand books in boxes on the step.
            for j in 2:
                var c := Vector3(m*(e - .3 - j*.5), -.12, .2)
                s.crate(k, c, .44, .17, .27)
                s.fill(k, "book", c + Vector3(0, .008, 0), Vector2(.41, .22), {"i": first + j*7, "deep": 1, "gap": .001, "loose": .0, "lack": .1})
                _bulk(c + Vector3(0, .12, 0), Vector3(.46, .24, .28))
        1, 8, 12, 20, 22, 126, 131, 133, 143: # The menu on a stand.
            _easel(-m*(e - .42), {1: 0, 143: 0, 8: 1, 22: 1, 126: 1}.get(trade, 2))
            if trade in [8, 22, 126]:
                _pot(m*(e - .18), 1.7)
        2, 5, 30, 116:
            _pot(-m*(e - .18), 1.9)
            if w > 1.9:
                _pot(m*(e - .18), 1.6)
        0: # Pots stacked by the door.
            for j in 5:
                var up := j/3
                s.put(k, "clay_pot" if (j + first) % 3 else "planter", Vector3(m*(e - .17 - (j % 3)*.29 - up*.14), -.12 + up*.225, .19), j*50, first + j, 1. + .12*s._r(first + j))
            _bulk(Vector3(m*(e - .46), .1, .19), Vector3(.88, .46, .28))
        100, 118: # Fruit and vegetables in crates on the step.
            for j in 2:
                var c := Vector3(m*(e - .28 - j*.52), -.12, .2)
                s.slats(k, c, .48, .13, .3)
                k.heap(_crop(first + j) if trade == 100 else [3, 0][j], c + Vector3.UP*.014, Vector2(.45, .27), .19)
                _bulk(c + Vector3(0, .1, 0), Vector3(.5, .24, .31))

# Strings of beads on nails, from x towards the middle of the shop.
func _beaded(x: float, out: float, many: int) -> void:
    for j in many:
        s.put(k, "mala", Vector3(x - signf(x)*j*.085, 2.02 - .03*(j % 2), out + .012), (s._r(first + j*1.7) - .5)*14., first + j*3 + j/2)

# Paper lamps in a row on a rod that two brackets hold.
func _lanterns(out: float, awning: bool) -> void:
    var z := out + (.42 if awning else .26)
    var e := w*.5 - .12
    k.rod(Vector3(-e, 2.41, z), Vector3(e, 2.41, z), .018, "7a5a38", "wood")
    for side in [-1, 1]:
        k.rod(Vector3(side*(e - .05), 2.41, 0), Vector3(side*(e - .05), 2.41, z), .014, "26282c", "metal")
    var many := maxi(2, floori(2*e/.42))
    for j in many:
        s.put(k, "lantern", Vector3((j - (many - 1)*.5)*2*e/many, 2.405 - .05*(j % 2), z), j*30, first + j, .8 + .2*s._r(first + j*1.3))

# A bill of fare on two boards that lean on each other.
func _easel(x: float, menu: int) -> void:
    const LEAN := .16
    for side in [-1, 1]:
        for e in [-1, 1]:
            k.rod(Vector3(x + e*.35, -.14, .62 + side*.13), Vector3(x + e*.35, .72, .62), .026, "6b4a2c", "wood")
    k.box(Vector3(x, .46, .672), Vector3(.72, .40, .016), "5a3d24", "wood", Vector3(-LEAN, 0, 0))
    k.thing("board", Vector3(x, .635, .665), Vector3(-LEAN, 0, 0), menu, "ffffff", 1., .67)
    _bulk(Vector3(x, .3, .62), Vector3(.76, .88, .34))

func _pot(x: float, size: float) -> void:
    s.put(k, "planter", Vector3(x, -.12, .19), first*40., first + int(x > 0.), size)
    _bulk(Vector3(x, .1, .19), Vector3(.14*size, .5, .14*size))

# What stands on the paving can be walked into.
func _bulk(p: Vector3, size: Vector3) -> void:
    var body := get_node_or_null("Outside") as StaticBody3D
    if body == null:
        body = StaticBody3D.new()
        body.name = "Outside"
        add_child(body)
    var shape := CollisionShape3D.new()
    shape.shape = BoxShape3D.new()
    shape.shape.size = size
    shape.position = p
    body.add_child(shape)

# The trades --------------------------------------------------------------------------------

func _lay_out() -> void:
    var m := mirrored
    var L := -h
    var R := h
    match trade:
        27, 100: # Groceries.
            wood = _pick(["teal", "green", "walnut", "blue", "steel"])
            _shell(PLAIN)
            _wall(0)
            _rack(L, R, [.36, .74, 1.1, 1.46, 1.8], ["kirana:0", "kirana:4", "kirana:3", "kirana:2", "kirana:6", "kirana:1", "kirana:7", "kirana:8", "kirana:9", "kirana:5", "kirana:10"], {"step": 3 + plan, "top": 2.16})
            for e in ([-1, 1] if plan else [m]):
                var a := _wall(e)
                _rack(-a, a, [.4, .8, 1.2, 1.6], ["kirana"], {"step": 5, "across": 1, "deep": .32})
            _open()
            _case(m*(h - .62), -.56, 1.2, ["biscuits", "soap", "noodles", "sweet_box"], ["jar_big", "scale", "jar_big"])
            var x := -m*(h - .3)
            for j in 2:
                k.thing("sack_jute", Vector3(x + m*j*.46, FLOOR, -.35 - .05*j), Vector3(0, j, 0), 0, Stock.HUES.sack_jute[(first + j) % 6])
            s.put(k, "sack_rice", Vector3(x, FLOOR, -.86), 10*m, first)
            match plan:
                0:
                    _strings(["sachets"])
                    s.put(k, "broom", Vector3(-m*(h - .1), FLOOR, -.12), 20, 0)
                1:
                    # Cold drinks, water and bananas.
                    if h > 1.2:
                        s.put(k, "fridge", Vector3(x - m*.02, FLOOR, -1.0), 90*m, first)
                    for j in 3:
                        s.put(k, "banana", Vector3(m*(h - .3 - j*.3), 2.3, -.42), j*40, 0, 1.2)
                    k.rod(Vector3(-h, 2.3, -.42), Vector3(h, 2.3, -.42), .016, "7a5a38", "wood")
                    s.put(k, "water_jar", Vector3(-m*(h - .82), FLOOR, -.24), 0)
                2:
                    # Vegetables of the day by the step.
                    for j in 2:
                        var c := Vector3(-m*(h - .28 - j*.52), .16, .04)
                        s.crate(k, c, .48, .13, .34)
                        k.heap(_crop(first + j), c + Vector3.UP*.02, Vector2(.42, .28), .18)
                    s.put(k, "broom", Vector3(m*(h - .1), FLOOR, -.2), 20, 0)
        112: # The fancy store: toys, bags, cosmetics.
            wood = _pick(["pink", "white", "teal"])
            _shell(["f0c8d4", "cfe0ec", "f2e2b0", "d8cbe8"], ["d8c8b8", "8a5a6a"])
            _wall(0)
            _rack(L, R, [.36, .72, 1.1, 1.5], [["bear", "doll_box", "toy_car", "football"], ["doll_box", "handbag", "bear", "cosmetics"], ["toy_car", "globe", "bear", "trophy", "football"]][plan], {"step": 1, "top": 2.0})
            var a := _wall(-int(m))
            _hooks(["socks", "card_buds", "socks"], -a, a, 1.98, .34, 4, "e4e4de")
            a = _wall(int(m))
            _rack(-a, a, [.4, .78, 1.16, 1.56], ["polish", "cosmetics", "shampoo", "spray", "bangles"], {"deep": .3})
            _open()
            _case(-m*.1, -.56, minf(1.5, w - .9), ["bangles", "cosmetics", "polish", "watch"], ["cosmetics", "bear"])
            _strings(["umbrella"], -.42)
        120: # The savings co-operative.
            _bank()
        117: # Money exchange.
            wood = _pick(["walnut", "steel", "blue"])
            _shell(CLEAN, ["8a8f92", "b5a78a"], "tube")
            _wall(0)
            _menu(3, 0, 2.2, 1.5 if h > .9 else 1.)
            _hang("clock", [3], L, R, 1.3, 1, .35, .8)
            _wall(int(m), .05)
            _posters([4, 0, 18], -.6, .6)
            _open()
            _counter(0, -.72, 2*h - .1, ["counter_machine", "money", "pens"], "panels", .98)
            for j in 3:
                k.pane(Vector3((j - 1)*(2*h - .1)/3, 1.06, -.52), Vector3((2*h - .1)/3 - .03, .62, .008))
                k.rod(Vector3((j - 1.5)*(2*h - .1)/3, 1.0, -.52), Vector3((j - 1.5)*(2*h - .1)/3, 1.7, -.52), .024, "c9cdcf", "metal")
            s.put(k, "chair_office", Vector3(.1, FLOOR, -1.2), 10, first)
        141, 103, 123: # Law, study abroad, the Korean class.
            _office({141: [], 103: [6, 7, 9, 8], 123: [8, 7, 22]}[trade])
        132, 134: # Schools and the computer institute.
            wood = _pick(["cream", "pine", "steel"])
            _shell(CLEAN + ["b9c9cf"])
            _wall(0)
            if trade == 134:
                _posters([22, 9, 16, 7, 18], L, R, 2.16, 1, .82)
            else:
                k.box(Vector3(0, 1.62, .045), Vector3(minf(1.9, 2*h - .2), .95, .03), "1f3a30", "plaster")
                k.box(Vector3(0, 1.13, .07), Vector3(minf(1.94, 2*h - .16), .03, .08), "b98a58", "wood")
                k.label(Vector3(0, 1.75, .065), "अ आ इ ई उ ऊ", .16, "f1efe8", Kit.Lettering.CHALK, minf(1.8, 2*h - .3))
                k.label(Vector3(0, 1.45, .065), "1 + 2 = 3    A  B  C", .11, "f1efe8", Kit.Lettering.CHALK, minf(1.8, 2*h - .3))
            for e in [-1, 1]:
                _wall(e, .1)
                _posters([22, 18, 4, 13] if trade == 132 else [22, 16, 9], -.62, .62)
            _open()
            var many := maxi(2, floori(2*h/.68))
            for j in many:
                var x := (j - (many - 1)*.5)*2*h/many
                k.box(Vector3(x, .7, -1.02), Vector3(2*h/many - .06, .03, .46), JOINERY[wood][0], JOINERY[wood][1])
                for e in [-1, 1]:
                    k.box(Vector3(x + e*(h/many - .06), .36, -1.02), Vector3(.03, .66, .4), JOINERY[wood][0], JOINERY[wood][1])
                if trade == 134:
                    s.put(k, "computer", Vector3(x, .716, -1.04), 0, first + j)
                    s.put(k, "tower_pc", Vector3(x + .02, FLOOR, -1.24), 0)
                else:
                    s.put(k, _pick(["globe", "notebook", "binders", "trophy"]), Vector3(x, .716, -1.02), 12*j, first + j)
                s.put(k, "chair_plastic", Vector3(x, FLOOR, -.5), 180 + 14*(j - 1), first)
        111: # Photocopies and the cyber café.
            wood = _pick(["white", "steel", "pine"])
            _shell(PLAIN)
            _wall(0)
            _menu(5, -m*(h - .56), 2.2)
            _rack(L if m > 0 else 0., 0. if m > 0 else R, [1.36, 1.72], ["binders", "gear_box"], {"top": 2.0} ) if h > 1.5 else _posters([22], L, R, 1.6)
            _open()
            s.put(k, "printer", Vector3(-m*(h - .34), FLOOR, -1.38), 0)
            if h > 1.25:
                s.put(k, "printer", Vector3(-m*(h - .98), FLOOR, -1.38), 0)
            _counter(-m*(h*.5), -.5, h*.9, ["binders", "pens"], "laminate")
            k.box(Vector3(m*(h - .5), .74, -1.1), Vector3(.96, .03, .5), "b98a58", "wood")
            for e in [-1, 1]:
                k.box(Vector3(m*(h - .5) + e*.46, .38, -1.1), Vector3(.03, .7, .46), "b98a58", "wood")
            s.put(k, "computer", Vector3(m*(h - .5), .756, -1.1), 0, first)
            s.put(k, "chair_plastic", Vector3(m*(h - .5), FLOOR, -.62), 176, first)
        2, 127: # Travels.
            wood = _pick(["walnut", "white", "teak"])
            _shell(["2f6f9f", "d8cfb8", "c9d3cc", "e0a04a"])
            _wall(0)
            _posters([[0, 1, 4, 2, 5, 3], [5, 3, 0, 4], [2, 1, 3, 0]][plan], L, R, 2.24, 1, 1.15)
            _posters([4, 5, 1, 2, 3, 0], L, R, 1.46, 1, .74)
            _wall(int(m), .1)
            _posters([3, 0, 1, 4], -.62, .62, 2.1)
            _wall(-int(m), .1)
            _menu(6, 0, 2.05, 1.1)
            _open()
            _desk(m*(h - .75), -.85, 1.3, ["model_plane"], 2 if h > 1. else 1)
            s.put(k, "globe", Vector3(m*(h - .2), .761, -.72), 0)
            if h > 1.3:
                s.put(k, "planter", Vector3(-m*(h - .2), FLOOR, -1.45), 0, first, 1.7)
                s.put(k, "backpack", Vector3(-m*(h - .55), FLOOR, -1.4), 12, first)
        5, 30, 116: # A guest house's reception.
            wood = {5: "walnut", 30: "pine", 116: "teak"}[trade]
            _shell({5: ["a8573a", "d3b27a"], 30: ["c98f5a", "8aa08a"], 116: ["e9e4d8", "7a2f34"]}[trade], ["7a4a34", "8a5a44"], "bulbs")
            _wall(0)
            k.thing("key_rack", Vector3(-m*h*.45, 2.02, .045), Vector3.ZERO)
            if h > 1.15:
                _hang("clock", [3], minf(.0, m*(h - .16)), maxf(0., m*(h - .16)), 2.06, 1, .1, .72)
            _wall(int(m), .06)
            _posters([4, 1, 0] if trade != 30 else [0, 5, 3], -.62, .62, 2.12)
            _wall(-int(m), .06)
            _hang("thangka", [0, 1, 2, 4], -.6, .6, 2.15, 1, .1, .95)
            _open()
            _counter(-m*(h*.4), -.95, h*1.15, ["computer", "planter"] if h > 1.2 else ["pens", "planter"], "planks" if trade == 30 else "panels", .98)
            if h > 1.25:
                s.put(k, "sofa", Vector3(m*(h - .42), FLOOR, -.92), -m*90, first, .82)
            else:
                s.put(k, "chair_wood", Vector3(m*(h - .3), FLOOR, -.6), -m*70, first)
            s.put(k, "planter", Vector3(m*(h - .22), FLOOR, -.4), 0, first + 1, 1.5)
            s.put(k, "backpack", Vector3(-m*(h - .24), FLOOR, -.5), 10, first)
        1, 131, 143, 6, 12, 26, 107, 133: # Momo, chowmein, Thakali and khaja kitchens.
            _kitchen()
        13: # Tea and biscuits on two benches.
            wood = _pick(["blue", "green", "teak"])
            _shell(WARM, ["8a5a44", "6f7a78"], "bulbs")
            _wall(0)
            _rack(L, R, [1.02, 1.42, 1.8], ["tea:1", "tea:0", "tea:2", "kirana:2", "tea:4"], {"step": 2 + plan, "closed": plan > 0, "top": 2.12}) if plan else _rack(L, R, [1.0, 1.46], ["jar_big", "tumbler", "biscuits"], {"step": 1, "top": 1.9})
            _wall(int(m), .3)
            _posters([18, 4], -.55, .55)
            _open()
            _counter(-m*(h*.36), -.78, h*1.1, ["*tea:%d" % (plan*2)] if h > 1.35 else ["kettle", "tray_steel"], _pick(["tiles", "planks"]), .82)
            for z in [-.3, -1.1]:
                k.box(Vector3(m*(h - .24), .44, z), Vector3(.3, .035, .62), "8a5632", "wood")
                for e in [-1, 1]:
                    k.box(Vector3(m*(h - .24), .23, z + e*.26), Vector3(.26, .39, .035), "7a4a2c", "wood")
            s.put(k, "tea_glass", Vector3(m*(h - .24), .46, -.4), 0)
            s.put(k, "tea_glass", Vector3(m*(h - .2), .46, -1.05), 0)
        22, 126, 8: # Coffee and bread.
            wood = _pick(["walnut", "pine", "black"])
            _shell(["3a4a44", "c98f5a", "e0d2b8", "7a4a3a"], ["6b4a34", "8f8a80"], "bulbs")
            _wall(0)
            _menu(1, -m*(h - .62), 2.2, 1.12)
            if trade == 8:
                _rack(L, R, [.9, 1.26], ["loaves", "tray_croissant", "loaves", "cafe:0"], {"step": 1, "top": 1.58})
            else:
                _rack(minf(m*.1, m*h), maxf(m*.1, m*h), [1.0, 1.36, 1.72], ["cafe:0", "cafe:1", "cafe:4", "cafe:2"], {"top": 2.08, "closed": false})
                _posters([21], -m*(h - .3) - .3, -m*(h - .3) + .3, 1.6, 1, .8) if h > 1.3 else null
            _open()
            _case(-m*(h*.36), -.6, h*1.2, ["cake", "tray_cake", "tray_croissant", "loaves"] if trade != 22 else ["tray_cake", "cake", "tray_croissant"], ["*cafe:0"] if h > 1.25 else ["espresso"], 1.0)
            if h > 1.1:
                _dine(m*(h - .64), -.5, ["cup", "cup"], "stool")
        3: # Yak wool.
            wood = _pick(["pine", "teak", "ebony"])
            _shell(WARM + ["8a6a3a"], ["7a4a34"], "bulbs")
            _garments(["sweater"], ["beanie", "gloves", "shawl_fold", "fleece_fold"], ["beanie", "gloves", "socks"])
            _open()
            _heap_table(-m*.1, ["beanie", "gloves", "shawl_fold", "beanie"])
        10: # Pashmina.
            wood = _pick(["ebony", "walnut", "white"])
            _shell(RICH + ["e9e4d8"], ["7a4a34", "b5a78a"])
            _wall(0)
            _rack(L, R, [.5, .82, 1.14, 1.46, 1.78], ["shawl_fold"], {"top": 2.1})
            for e in [-1, 1]:
                var a := _wall(e)
                _rail(["shawl_hang"], -a, a, 2.02, plan == 0, .2, .11)
                _rack(-a, a, [.36, .66], ["shawl_fold"], {"top": .98, "deep": .32})
            _open()
            _case(m*.25, -.55, minf(1.5, h*1.3), ["shawl_fold"], ["shawl_fold", "shawl_fold"])
            s.put(k, "mannequin", Vector3(-m*(h - .3), FLOOR, -.34), 14*m, first)
        9, 14, 135: # Handlooms and cloth by the metre.
            wood = _pick(["teak", "walnut", "cream", "green"])
            _shell(WARM + PLAIN)
            _wall(0)
            if trade == 135 or plan == 2:
                _rack(L, R, [.32, .78, 1.24, 1.7], ["bolt_flat", "textile:2", "bolt_flat", "textile:0"], {"top": 2.16, "step": 1})
            else:
                _rack(L, R, [.4, .76, 1.12, 1.48, 1.82], ["shawl_fold", "textile:2", "topi", "bolt_flat", "textile:1"], {"top": 2.14, "step": 2})
            for e in [-1, 1]:
                var a := _wall(e)
                if (e == int(m)) == (plan != 1):
                    _rack(-a, a, [.34, .82, 1.3, 1.76], ["bolt_flat"], {"top": 2.16, "deep": .32})
                else:
                    _rail(["sari", "shawl_hang"] if trade == 135 else ["shawl_hang"], -a, a, 2.08, true, .16)
            _open()
            _cutting(m, ["*textile:%d" % (1 + plan % 2)])
        105: # Saris.
            wood = _pick(["white", "red", "ebony"])
            _shell(["f0dcc8", "e8c8d0", "d8c0e0", "f0e2b8"], ["b5a78a", "8a3a3a"])
            _wall(0)
            _rail(["sari"], L, R, 2.2, true, .14)
            _rack(L, R, [.3, .56], ["shawl_fold"], {"top": .84})
            for e in [-1, 1]:
                var a := _wall(e, .3)
                _rack(-a, a, [.4, .74, 1.08, 1.42, 1.76], ["shawl_fold"], {"top": 2.1, "deep": .32})
            _open()
            s.put(k, "mannequin", Vector3(m*(h - .34), FLOOR, -.3), -12*m, first)
            if h > 1.2:
                s.put(k, "mannequin", Vector3(-m*(h - .34), FLOOR, -.32), 12*m, first + 1)
            # White mattresses on which the cloth is thrown open.
            k.box(Vector3(-m*.1, .16, -.86), Vector3(h*1.1, .24, .62), "f1efe8", "fabric")
            for j in 3:
                s.put(k, "shawl_fold", Vector3(-m*.1 + (j - 1)*.34, .28, -.84), 20*j, first + j*2)
        119, 137: # Fashion and readymades.
            wood = _pick(["white", "black", "steel", "pine"])
            _shell(["e8e4dc", "2f4a63", "e0a04a", "c9d3cc", "3a3a3e"], ["b5a78a", "6f7a78"], _pick(["tube", "panel"]))
            if trade == 119:
                _garments([["kurti", "tee"], ["kurti"], ["tee", "kurti", "jeans"]][plan], ["jeans_fold", "shawl_fold", "handbag"], ["belts", "socks"])
                _open()
                s.put(k, "mannequin", Vector3(m*(h - .34), FLOOR, -.3), -14*m, first)
                if h > 1.15:
                    s.put(k, "mannequin", Vector3(-m*(h - .34), FLOOR, -.34), 14*m, first + 2)
                    _wall(-int(m), .1)
                    _posters([15, 19], .2, .66, 1.98, 1, .9)
            else:
                _garments([["blazer", "trousers"], ["tee", "jeans"], ["blazer", "tee", "trousers"]][plan], ["jeans_fold", "fleece_fold", "jeans_fold"], ["belts", "socks"])
                _open()
                _heap_table(m*.15, ["jeans_fold", "fleece_fold", "jeans_fold"])
                k.thing("poster", Vector3(-m*(h - .3), 1.9, -.38), Vector3.ZERO, 19, "ffffff", 1., .8)
        18, 128: # Tailors.
            wood = _pick(["teak", "green", "walnut"])
            _shell(PLAIN + WARM)
            _wall(0)
            _rack(L, R, [.98, 1.34, 1.72], ["bolt_flat", "tailor:0", "tailor:2", "tailor:1"], {"top": 2.12})
            var a := _wall(int(m))
            _rail(["blazer", "shirt", "trousers"], -a, a, 2.02, plan == 1, .22, .1)
            a = _wall(-int(m), .1)
            _posters([15], -.55, 0., 2.05)
            _hang("mirror", [0], .0, .68, 2.0)
            _open()
            _counter(-m*(h*.3), -.52, h*1.1, ["*tailor:%d" % plan] if h > 1.32 else ["shawl_fold", "scissors"], "planks")
            k.box(Vector3(m*(h - .4), .72, -.72), Vector3(.7, .04, .42), "8a5632", "wood")
            for e in [-1, 1]:
                k.rod(Vector3(m*(h - .4) + e*.3, FLOOR, -.88), Vector3(m*(h - .4) + e*.3, .7, -.6), .03, "26282c", "metal")
                k.rod(Vector3(m*(h - .4) + e*.3, FLOOR, -.58), Vector3(m*(h - .4) + e*.3, .7, -.86), .03, "26282c", "metal")
            s.put(k, "sewing", Vector3(m*(h - .4), .74, -.72), 0, first)
            s.put(k, "stool", Vector3(m*(h - .4), FLOOR, -1.14), 0, first)
        24: # Peak Outfitters: packs, down and boots.
            wood = _pick(["pine", "black", "teak"])
            _shell(["3a5a6a", "c9d3cc", "b5644a", "d8cfb8"], ["7a4a34", "6f7a78"])
            _wall(0)
            var split := L + 2*h*(.42 if plan else .55)
            _rail(["jacket"], L, split, 2.1, true, .2)
            _rack(L, split, [.34, .7], ["boots", "trek:0", "sack_down", "trek:3"], {"top": 1.08})
            _rack(split + .02, R, [.34, .74, 1.14, 1.54], ["trek:2", "trek:6", "trek:4", "trek:7", "trek:3", "trek:9", "trek:1"], {"top": 2.0, "step": 2})
            var a := _wall(int(m))
            _rail(["jacket"], -a, a, 2.04, false, .28, .09)
            _floor_row(["backpack"], -a, a, .22, 0, .02)
            a = _wall(-int(m))
            k.box(Vector3(0, 1.42, .03), Vector3(2*a, 1.3, .05), "a98457", "wood")
            for j in 3:
                s.put(k, "rope", Vector3(-a + .16 + j*.27, 1.96, .13), 0, first + j)
                k.rod(Vector3(-a + .16 + j*.27, 1.95, .05), Vector3(-a + .16 + j*.27, 1.95, .16), .012, "26282c", "metal")
            for j in 4:
                k.thing("ice_axe", Vector3(-a + .14 + j*.2, 1.0, .11), Vector3(0, .1, 0), 0, Stock.HUES.ice_axe[j % 3])
            _floor_row(["cylinder"], -a, a, .2, 0, .03) if plan == 0 else _floor_row(["backpack"], -a, a, .22, 0, .02)
            _open()
            _case(-m*.05, -.52, minf(1.5, h*1.1), ["goggles", "headlamp", "sunglasses", "gloves", "crampons"], ["helmet", "helmet", "flask"])
            s.put(k, "poles", Vector3(m*(h - .1), FLOOR, -.2), 0, first)
        31, 122: # Shoes; with bags and belts next door.
            wood = _pick(["white", "red", "pine", "steel"])
            _shell(["d8cfb8", "e0a04a", "b9c9cf", "c98f8a", "e8e4dc"], ["b5a78a", "8a8f92"], _pick(["tube", "panel"]))
            var shoes: Array = [["shoe_sport", "shoe_leather", "shoe_sport", "sandal", "shoe_lady"], ["shoe_leather", "shoe_lady", "shoe_leather", "slipper", "shoe_sport"], ["shoe_lady", "sandal", "shoe_sport", "slipper", "shoe_leather"]][plan]
            _wall(0)
            if trade == 122:
                _rack(L, R, [.3, .56, .82, 1.08, 1.34], shoes, {"top": 1.6, "step": 1, "across": 0})
                k.rod(Vector3(L, 2.16, .2), Vector3(R, 2.16, .2), .02, "b6c1bd", "metal")
                for j in floori(2*h/.34):
                    s.put(k, "handbag", Vector3(L + .17 + j*.34, 1.8, .2), 0, first + j)
            else:
                _rack(L, R, [.3, .58, .86, 1.14, 1.42, 1.7], shoes + ["shoe_box"], {"top": 2.1, "step": 1, "across": 0})
            for e in [-1, 1]:
                var a := _wall(e)
                if trade == 122 and e == int(m):
                    _hooks(["belts"], -a, a, 2.04, 1.06, 1)
                    _floor_row(["trolley"], -a, a, .2, 0, .02)
                elif trade == 122:
                    _rack(-a, a, [.34, .84, 1.34], ["satchel", "handbag", "trolley"], {"top": 1.84, "deep": .32})
                elif e == int(m):
                    _rack(-a, a, [.3, .7, 1.1, 1.5], ["shoe_box"], {"top": 1.92})
                else:
                    _rack(-a, a, [.34, .62, .9, 1.18, 1.46], ["slipper", "sandal", "shoe_sport"], {"top": 1.74, "deep": .32})
            _open()
            # A sloping stand of the best pairs, and a stool to try them on.
            for r in 3:
                k.box(Vector3(-m*.05, .2 + r*.17, -.4 - r*.2), Vector3(h*1.1, .02, .3), JOINERY[wood][0], JOINERY[wood][1], Vector3(.32, 0, 0))
                for j in floori(h*1.1/.27):
                    k.thing(shoes[(r + j/2) % 5], Vector3(-m*.05 - h*.55 + (j + .5)*h*1.1/floori(h*1.1/.27), .215 + r*.17, -.4 - r*.2), Vector3(.32, (j % 2)*.1, 0), 0, Stock.HUES[shoes[(r + j/2) % 5]][(first + r*2 + j) % Stock.HUES[shoes[(r + j/2) % 5]].size()])
            for e in [-1, 1]:
                k.box(Vector3(-m*.05 + e*h*.54, .32, -.6), Vector3(.03, .56, .5), JOINERY[wood][0], JOINERY[wood][1])
            s.put(k, "stool", Vector3(m*(h - .2), FLOOR, -.3), 0, first)
        144: # The dry cleaner.
            wood = _pick(["white", "blue", "steel"])
            _shell(CLEAN)
            _wall(0)
            _rail(["garment_bag"], L, R, 2.24, false, .3, .13)
            _rack(L, R, [.34, .74], ["towel_fold", "fleece_fold", "shawl_fold"], {"top": 1.1})
            var a := _wall(int(m))
            _rail(["garment_bag", "shirt"], -a, a, 2.1, false, .28, .12)
            _wall(-int(m), .3)
            _hang("clock", [3], -.3, .3, 2.0)
            _open()
            _counter(-m*.1, -.55, h*1.35, ["iron", "towel_fold", "fleece_fold"], "laminate")
        146: # Tents, chairs and pots for hire.
            wood = "steel"
            _shell(PLAIN, ["6f7a78"], "bulbs")
            _wall(0)
            _rack(L, R, [.3, .8, 1.3], ["pots", "mat_roll", "bolt_flat", "pots"], {"top": 1.8, "step": 1, "deep": .4})
            _wall(int(m), .5)
            _hang("lantern", [0], -.5, .5, 2.2, 1, .06)
            _open()
            for c in 2:
                for j in 7:
                    s.put(k, "chair_plastic", Vector3(-m*(h - .32 - c*.52), FLOOR + j*.075, -.5 - j*.012), 0, c + first)
            for j in 3:
                s.put(k, "pots", Vector3(m*(h - .22 - j*.38), FLOOR, -.42 - .06*j), 0, 0, 1. + .12*j)
            _hang("garland", [0], -.1, h, 2.1, 1, .12, 1., -.42)
        11, 139: # Handicraft.
            wood = _pick(["ebony", "walnut", "teak"])
            _shell(RICH + WARM, ["7a4a34"], "bulbs")
            _wall(0)
            _rack(L, R, [.42, .78, 1.12, 1.46, 1.78], ["craft:0", "craft:8", "craft:2", "craft:1", "craft:7", "craft:3", "craft:5", "craft:6"], {"top": 2.12, "step": 3})
            var a := _wall(int(m))
            _hang("thangka", [0, 3, 5, 1], -a, a, 2.14, 1, .04, minf(.92, 2*a/.66))
            _rack(-a, a, [.42, .8], ["craft:3", "craft:5", "craft:6"], {"top": 1.14, "deep": .32})
            a = _wall(-int(m))
            k.box(Vector3(0, 1.4, .03), Vector3(2*a, 1.36, .05), "5a3424", "wood")
            for j in 9:
                s.put(k, Stock.MASKS[(j + first) % 4], Vector3(-a + .15 + (j % 3)*(2*a - .3)/2, 2.02 - (j/3)*.44, .07), 0, 0, 1.1)
            _open()
            _counter(m*.05, -.52, minf(1.6, h*1.4), ["*craft:%d" % plan] if h > 1.1 else ["buddha", "bowl_sing"], "planks")
            _hang("lantern", [0], L, R, 2.42, 1, .3, .8, -.5)
        145: # Singing bowls.
            wood = _pick(["ebony", "red", "walnut"])
            _shell(["7a2f34", "8a5a2a", "2f3a4a"], ["5a3424"], "bulbs")
            _wall(0)
            _rack(L, R, [.42, .74, 1.06, 1.38, 1.7], ["bowl_sing", "craft:7", "craft:0", "bowl_sing", "craft:8"], {"top": 2.04, "step": 2})
            for e in [-1, 1]:
                var a := _wall(e)
                _hang("thangka", [1, 3, 5, 2], -a, a, 2.14, 1, .04, minf(.92, 2*a/.66))
                _rack(-a, a, [.4, .74], ["bowl_sing", "craft:1"], {"top": 1.06, "deep": .32})
            _open()
            # Bowls in rows on a red cloth, the great one in the middle.
            k.box(Vector3(0, .25, -.55), Vector3(h*1.25, .42, .62), "8a2230", "fabric")
            s.put(k, "bowl_sing", Vector3(0, .46, -.62), 0, first, 2.6)
            for e in [-1, 1]:
                for j in floori((h*.62 - .24)/.17):
                    for r in 2:
                        s.put(k, "bowl_sing", Vector3(e*(.3 + j*.17), .46, -.42 - r*.24), j*40, first + j + r, .85 + .5*s._r(j + r*3. + e))
        25: # Thangkas and mandala art.
            wood = _pick(["ebony", "white", "teak"])
            _shell(["e9e4d8", "d3b27a", "7a2f34"], ["7a4a34"], "bulbs")
            _wall(0)
            _hang("thangka", [0, 1, 2, 3, 4, 5], L, R, 2.22, 1, .07, 1.05)
            _hang("thangka", [3, 5, 1, 4, 0, 2], L, R, 1.34, 1, .07, .8)
            for e in [-1, 1]:
                var a := _wall(e, .1)
                _hang("thangka", [5, 2, 0, 3], -a, a, 2.16, 1, .05, .9)
                _hang("thangka", [1, 4, 5], -a, a, 1.38, 1, .05, .78)
            _open()
            _counter(m*.2, -.75, h*.95, ["buddha", "butter_lamp", "notebook"], "planks", .74)
            s.put(k, "stool", Vector3(m*.2, FLOOR, -1.22), 0, first)
        0: # The potter.
            wood = _pick(["pine", "teak"])
            _shell(["b5644a", "c98f5a", "d8cfb8"], ["8a5a44"], "bulbs")
            _wall(0)
            _rack(L, R, [.36, .72, 1.08, 1.44], ["clay_pot", "planter", "clay_pot", "bowls", "clay_pot"], {"top": 1.8, "step": 2, "closed": false})
            _wall(int(m))
            _rack(-.46, .46, [.36, .72, 1.08], ["planter", "clay_pot"], {"top": 1.44, "deep": .32})
            _open()
            for j in 9:
                var r := j/5
                s.put(k, "clay_pot" if (j + plan) % 4 else "planter", Vector3(-m*(h - .2 - (j % 5)*.31 - r*.15), FLOOR + (.2 if r else 0.), -.32 - r*.02), j*50, first + j, .95 + .5*s._r(first + j))
            for j in floori(h/.33):
                k.rod(Vector3(-h*.8 + j*.55, 2.44, -.5), Vector3(-h*.8 + j*.55, 2.1, -.5), .006, "7a5a38", "fabric")
                s.put(k, "planter", Vector3(-h*.8 + j*.55, 1.94, -.5), j*70, j)
        23: # Lokta paper.
            wood = _pick(["pine", "white", "teak"])
            _shell(["e0d2b8", "a8b08a", "c98f5a"], ["8a5a44"], "bulbs")
            _wall(0)
            _rack(L, R, [.36, .72, 1.08, 1.44], ["notebook", "coffee_bag", "notebook", "incense", "cards"], {"top": 1.8, "step": 2})
            for e in [-1, 1]:
                var a := _wall(e)
                if e == int(m):
                    _rack(-a, a, [.36, .72, 1.08, 1.44], ["notebook", "cards"], {"top": 1.8, "deep": .32})
                else:
                    # Dyed sheets over a rod.
                    k.rod(Vector3(-a, 1.96, .1), Vector3(a, 1.96, .1), .014, "7a5a38", "wood")
                    for j in 6:
                        k.box(Vector3(-a + (j + .5)*a/3, 1.58, .1 + .012*(j % 2)), Vector3(a/3 - .012, .78, .008), ["d9542c", "f2c62e", "2f6a6a", "e8dcc0", "8a2f5a", "6a8a4a"][j], "paper")
            _open()
            _heap_table(m*.1, ["notebook", "incense", "notebook", "cards"])
            _hang("lantern", [0], L, R, 2.42, 1, .06, 1., -.42)
        7: # Books and maps.
            wood = _pick(["walnut", "pine", "green"])
            _shell(WARM + PLAIN)
            _wall(0)
            _rack(L, R, [.34, .68, 1.02, 1.36, 1.7], ["books"], {"top": 2.04})
            for e in [-1, 1]:
                var a := _wall(e)
                _rack(-a, a, [.34, .68, 1.02, 1.36, 1.7], ["books"], {"top": 2.04, "deep": .32})
            _open()
            _counter(m*.1, -.52, minf(1.62, h*1.4), ["*books:%d" % plan], "planks", .7)
        113: # Stationery.
            wood = _pick(["blue", "cream", "steel", "green"])
            _shell(PLAIN + ["f2e2b0"])
            _wall(0)
            _rack(L, R, [.34, .72, 1.08, 1.44], ["notebook", "binders", "globe", "notebook", "books:0", "trophy", "football", "gear_box"], {"top": 1.86, "step": 3})
            var a := _wall(int(m))
            _rack(-a, a, [.34, .74, 1.14, 1.5], ["satchel", "binders", "notebook"], {"top": 1.88, "deep": .32})
            _wall(-int(m), .3)
            _posters([13, 22, 18], -.55, .55, 2.1)
            _posters([22, 4], -.55, .55, 1.44)
            _open()
            _case(-m*(h*.2), -.55, h*1.3, ["pens", "notebook", "cards", "gear_box"], ["pens", "globe", "pens"] if h > 1. else ["pens"])
            _strings(["umbrella"], -.42)
        15, 104: # The pharmacy.
            wood = _pick(["white", "steel", "green", "cream"])
            _shell(CLEAN, ["b5a78a", "8a8f92"], "tube")
            _wall(0)
            _rack(L, R, [.38, .68, .98, 1.28, 1.58, 1.88], ["pharmacy:0", "pharmacy:1", "pharmacy:3", "pharmacy:2", "pharmacy:0", "pharmacy:5", "pharmacy:4"], {"top": 2.18, "step": 3})
            var a := _wall(int(m))
            _rack(-a, a, [.38, .74, 1.1, 1.46], ["pharmacy:5", "pharmacy:1", "pharmacy:2"], {"top": 1.82, "deep": .32})
            _wall(-int(m), .38)
            k.box(Vector3(0, 1.72, .045), Vector3(.5, .16, .03), "1a9a4a", "light")
            k.box(Vector3(0, 1.72, .05), Vector3(.16, .5, .03), "1a9a4a", "light")
            _open()
            _case(-m*(h*.12), -.55, h*1.5, ["ointment", "pills", "medicine_box", "syrup"], ["*pharmacy:%d" % (plan % 2)] if h > .98 else ["first_aid"])
        114: # The dentist.
            wood = "white"
            _shell(["d5e4e4", "e6eae8"], ["b9c4c4", "8a8f92"], "panel")
            _wall(0)
            _posters([14, 18, 14], -m*h if m > 0 else 0., 0. if m > 0 else h, 2.16)
            _rack(minf(0., m*h), maxf(0., m*h), [.86, 1.3], ["tooth", "first_aid", "pharmacy:2"], {"top": 1.7})
            _wall(-int(m), .1)
            _posters([14], -.6, 0.)
            _open()
            s.put(k, "chair", Vector3(-m*(h*.3), FLOOR, -.92), 24*m, 1)
            k.turn_to(Vector3(0, 0, BACK))
            k.thing("lamp_dental", Vector3(-m*(h*.3), 2.3, .06))
            _open()
            s.put(k, "stool", Vector3(-m*(h*.3) + m*.62, FLOOR, -1.0), 0, 2)
            k.box(Vector3(m*(h - .24), .46, -.62), Vector3(.4, .84, .4), "e8ecec", "ceramic")
            s.put(k, "tooth", Vector3(m*(h - .24), .885, -.6), 10, 0)
            s.put(k, "planter", Vector3(-m*(h - .16), FLOOR, -.36), 0, 2, 1.4)
            s.put(k, "washbasin", Vector3(-m*(h - .3), FLOOR, -1.5), 0)
        109: # The optician.
            wood = _pick(["white", "black", "walnut"])
            _shell(CLEAN, ["b5a78a"], "panel")
            _wall(0)
            _rack(L, R, [.9, 1.08, 1.26, 1.44, 1.62, 1.8], ["glasses", "glasses", "sunglasses"], {"top": 1.98, "deep": .2, "step": 1})
            for e in [-1, 1]:
                var a := _wall(e, .3)
                if e == int(m):
                    _rack(-a, a, [.9, 1.08, 1.26, 1.44, 1.62, 1.8], ["sunglasses", "glasses"], {"top": 1.98, "deep": .18})
                else:
                    _posters([13], -a, a, 2.1)
            _open()
            _case(m*.1, -.62, h*1.3, ["glasses", "sunglasses", "glasses"], ["glasses", "pens"])
            s.put(k, "stool", Vector3(m*.1, FLOOR, -.24), 0, 2)
        108: # The beauty parlour.
            wood = _pick(["pink", "white"])
            _shell(["f0c8d4", "e0c8e4", "f0e0d0"], ["d8c8b8", "8a5a6a"], "bulbs")
            _salon([11, 12], ["cosmetics", "polish", "shampoo", "spray"])
        17: # The barber.
            wood = _pick(["walnut", "blue", "cream"])
            _shell(["6a9a9a", "d3b27a", "c9d3cc", "3a5a7a"], ["6f7a78", "2f3338"], "tube")
            _salon([10], ["barber:0", "barber:2", "barber:1", "barber:4"])
        16, 102: # Phones, and their repair.
            wood = _pick(["white", "black", "blue"])
            _shell(["e6eae8", "d8d0e8", "2f3a4a", "f2e2b0"], ["8a8f92", "b5a78a"], _pick(["panel", "tube"]))
            _wall(0)
            if plan == 1:
                _hooks(["card_case", "card_buds", "card_cable", "card_case", "card_case"], L + .02, R - .02, 2.08, .21, 6, "e4e4de")
            else:
                _posters([16, 16, 19], L, R, 2.22, 1, .9)
                _rack(L, R, [.84, 1.1, 1.36], ["phone_box", "mobile:0", "charger", "phone_box"], {"top": 1.62})
            var a := _wall(int(m))
            _hooks(["card_case", "card_case", "card_cable", "card_buds"], -a, a, 2.02, .21, 5, "e4e4de")
            _wall(-int(m), .1)
            _posters([16], -.6, 0., 2.05)
            _open()
            _case(-m*.05, -.55, h*1.45, ["phone", "phone_box", "phone", "charger"], ["*mobile:%d" % (plan % 2 if trade == 102 else 1)] if h > 1.0 and trade == 102 else ["clippers", "phone", "phone", "case_hard"])
        101: # Electronics.
            wood = _pick(["white", "steel", "black"])
            _shell(["e6eae8", "b9c9cf", "e0a04a"], ["8a8f92", "b5a78a"], _pick(["panel", "tube"]))
            _wall(0)
            _hang("tv", [0, 1, 2, 3], L, R, 1.62, 1, .08, 1., .03)
            _rack(L, R, [.36, .72, 1.04], ["rice_cooker", "blender", "speaker", "iron", "kettle", "radio", "rice_cooker"], {"top": 1.4, "step": 2})
            _open()
            _floor_row(["fridge"], minf(m*h, m*(h - .6)), maxf(m*h, m*(h - .6)), -.95, 0.)
            _floor_row(["fridge", "washer"][plan % 2].split(","), minf(-m*h, -m*(h - .62)), maxf(-m*h, -m*(h - .62)), -.95, 0.)
            _case(0, -.56, clampf(2*h - 1.5, .7, 1.4), ["iron", "blender", "radio", "clock"], ["blender", "rice_cooker"])
            s.put(k, "fan", Vector3(-m*(h - .22), FLOOR, -.36), 14*m, first)
            s.put(k, "speaker", Vector3(m*(h - .16), FLOOR, -.4), -10*m)
        130: # Watches and clocks.
            wood = _pick(["walnut", "black", "white"])
            _shell(["e9e4d8", "2f4a63", "7a2f34"], ["b5a78a"], "panel")
            _wall(0)
            _hang("clock", [3], L, R, 2.24, 2, .1, 1.)
            _rack(L, R, [1.02, 1.24], ["watch"], {"top": 1.44, "deep": .24})
            for e in [-1, 1]:
                var a := _wall(e, .26)
                _hang("clock", [3], -a, a, 2.2, 3, .08, 1.)
            _open()
            _case(m*.05, -.55, h*1.5, ["watch"], ["watch", "watch"])
        29: # The photo studio.
            wood = _pick(["black", "white"])
            _shell(["3a3a3e", "d8cfb8", "7a2f34"], ["6f7a78"], "panel")
            _wall(0)
            k.box(Vector3(m*(h*.5), 1.3, .05), Vector3(h*.86, 1.86, .02), _pick(["3a6ab0", "c8d4dc", "8a2230"]), "fabric")
            _posters([10, 12, 11, 15], minf(0., -m*h), maxf(0., -m*h), 2.16, 1, .9)
            _posters([4, 1, 15], minf(0., -m*h), maxf(0., -m*h), 1.5, 1, .7)
            _wall(-int(m), .1)
            _posters([12, 11], -.6, .6)
            _open()
            s.put(k, "stool", Vector3(m*(h*.5), FLOOR, -1.3), 0, 2)
            # An umbrella lamp and the camera on its legs.
            var x := m*(h - .24)
            for j in 3:
                k.rod(Vector3(x, .7, -.8), Vector3(x + .2*sin(j*2.09), FLOOR, -.8 + .2*cos(j*2.09)), .018, "26282c", "metal")
                k.rod(Vector3(m*(h*.42), 1.1, -.42), Vector3(m*(h*.42) + .24*sin(j*2.09), FLOOR, -.42 + .24*cos(j*2.09)), .02, "26282c", "metal")
            k.rod(Vector3(x, .7, -.8), Vector3(x, 1.8, -.8), .018, "26282c", "metal")
            k.box(Vector3(x, 1.86, -.82), Vector3(.4, .4, .12), "f4f2ea", "light", Vector3(.2, -m*.5, 0))
            s.put(k, "camera", Vector3(m*(h*.42), 1.1, -.42), 180, 0, 1.3)
            _case(-m*(h*.5), -.56, h*.9, ["camera", "lens", "camera"], ["pens", "binders"])
        28, 110: # Jewellers.
            wood = _pick(["ebony", "red", "white"])
            _shell(["7a2f34", "e9e4d8", "d8c08a", "3a2a3a"], ["8a3a3a", "b5a78a"], "panel")
            _wall(0)
            if h > .9:
                _menu(7, 0, 2.26, .92)
            _rack(L, R, [.92, 1.2, 1.48] if h > .9 else [.92, 1.2, 1.48, 1.76], ["bust", "bust", "bangles", "bust"], {"top": 1.76 if h > .9 else 2.04, "deep": .24, "step": 1})
            for e in [-1, 1]:
                var a := _wall(e, .28)
                _rack(-a, a, [.92, 1.2, 1.48, 1.76], ["bust", "rings", "bangles"], {"top": 2.04, "deep": .22})
            _open()
            _case(0, -.55, h*1.62, ["rings", "bangles", "bust", "rings"], ["bust", "rings", "bust"])
            s.put(k, "stool", Vector3(m*.3, FLOOR, -.27), 0, 0)
        106: # Hardware and paint.
            wood = _pick(["steel", "blue", "green"])
            _shell(PLAIN, ["6f7a78"], "tube")
            _wall(0)
            _rack(L, R, [.12, .8, 1.16, 1.52, 1.86], ["paint_tin", "paint_small", "wire_coil", "paint_small", "bulb", "switches", "drill", "padlock"], {"top": 2.16, "step": 3})
            var a := _wall(int(m))
            _hooks(["spanners", "pliers", "hammer", "saw"].slice(plan % 2), -a, a, 2.06, .4, 3)
            a = _wall(-int(m), .38)
            _posters([17], -a, a, 2.1)
            _rack(-a, a, [.3, .66, 1.02], ["paint_small", "wire_coil"], {"top": 1.36, "deep": .32})
            _open()
            _counter(m*.15, -.56, h*1.15, ["scale", "drill", "wire_coil", "padlock"], "planks")
            k.thing("pipes", Vector3(-m*(h - .2), FLOOR, -.2), Vector3(0, -m*.3, 0))
            for j in 3:
                s.put(k, "paint_tin", Vector3(m*(h - .18 - (j % 2)*.31), FLOOR + (j/2)*.34, -.2 + .02*j), 0, first + j)
            s.put(k, "bucket", Vector3(m*(h - .82), FLOOR, -.18), 0, first)
        136: # Plywood, glass and aluminium.
            wood = "steel"
            _shell(PLAIN, ["6f7a78"], "tube")
            _wall(0)
            # Boards of every veneer lean on the wall, each a little lower than the one behind.
            var wide := minf(1.22, h*1.05)
            for j in 11:
                var high := 2.1 - .085*j
                k.box(Vector3(-m*(h - wide/2 - .035*j), FLOOR + high/2, .07 + .034*j), Vector3(wide, high, .02), ["c9a06a", "8a5632", "d8c09a", "5a3424", "e4e4de", "b98a58", "a8573a"][(j + first) % 7], "wood" if (j + first) % 7 != 4 else "ceramic")
            for j in 5:
                var high := 1.6 - .12*j
                var x := m*(h - .5 - .05*j)
                k.pane(Vector3(x, FLOOR, .12 + .06*j), Vector3(.9, high, .008))
                k.box(Vector3(x, FLOOR + high, .12 + .06*j), Vector3(.9, .008, .009), "5fa898", "ceramic")
                for e in [-1, 1]:
                    k.box(Vector3(x + e*.45, FLOOR + high/2, .12 + .06*j), Vector3(.008, high, .009), "5fa898", "ceramic")
            var a := _wall(int(m), .5)
            for j in 11:
                k.box(Vector3(-a + .05 + j*.075, 1.08, .08 + .03*(j % 3)), Vector3(.05, 2. - .12*(j % 4), .025), ["c9cdcf", "8a6a3a", "3a3e44"][(j/3) % 3], "metal", Vector3(-.03, 0, .01*(j % 3)))
            _wall(-int(m), .4)
            _hang("tile_panel", [3, 1, 7], -.4, .4, 2.1, 3, .04, .7)
            _open()
            _counter(-m*(h*.3), -.45, h*.95, ["drill", "tape"], "planks", .78)
        129: # Sanitary ware and tiles.
            wood = "white"
            _shell(CLEAN, ["b9c4c4"], "panel")
            _wall(0)
            _hang("tile_panel", [0, 0, 4, 4, 1, 1, 6, 6].slice(plan*2, plan*2 + 4), L, R, 2.32, 4, .012, 1.)
            var a := _wall(int(m), .1)
            k.box(Vector3(0, 1.5, .03), Vector3(2*a, 1.1, .05), "e8ecec", "ceramic")
            for j in 12:
                s.put(k, "tap" if j % 2 else "tap_garden", Vector3(-a + .16 + (j % 4)*(2*a - .32)/3, 1.76 - (j/4)*.34, .1), 0)
                k.box(Vector3(-a + .16 + (j % 4)*(2*a - .32)/3, 1.75 - (j/4)*.34, .1), Vector3(.14, .012, .1), "c9cdcf", "metal")
            a = _wall(-int(m), .1)
            _hang("tile_panel", [2, 6, 5, 3], -a, a, 2.2, 2, .02, 1.)
            _open()
            s.put(k, "toilet", Vector3(-m*(h*.55), FLOOR, -1.34), 0)
            s.put(k, "washbasin", Vector3(m*(h*.3), FLOOR, -1.4), 0)
            if h > 1.3:
                s.put(k, "toilet", Vector3(-m*(h*.55 - .56), FLOOR, -1.32), 0)
            for j in 2:
                s.put(k, "tile_stand", Vector3((m if j else -m)*(h - .3), FLOOR, -.42), (10 if j else -10)*-m, first + j)
            for j in 3:
                s.put(k, "tile_box", Vector3(m*.1, FLOOR + .14*j, -.36), 6*j, first)
        140: # Water tanks.
            wood = "steel"
            _shell(PLAIN, ["6f7a78"], "tube")
            _wall(0)
            _rack(L, R, [1.5], ["bucket", "tap_garden", "wire_coil"], {"top": 1.92, "closed": false})
            _open()
            for j in floori(2*h/.8):
                s.put(k, "water_tank", Vector3(-h + .42 + j*.82, FLOOR, -1.24), j*40, first + j)
            k.thing("pipes", Vector3(m*(h - .22), FLOOR, -.62), Vector3(0, m*.3, 0))
            s.put(k, "water_tank", Vector3(-m*(h - .38), FLOOR, -.4), 20, first + 1, .92)
            for j in 3:
                s.put(k, "bucket", Vector3(m*.2, FLOOR + j*.055, -.3), 0, first + j)
        138: # Gas and stoves.
            wood = _pick(["steel", "red"])
            _shell(PLAIN + ["b9c9cf"], ["6f7a78"], "tube")
            _wall(0)
            _rack(L, R, [.9, 1.26, 1.62], ["stove", "cooker", "kettle", "stove", "rice_cooker"], {"top": 2.0, "step": 1, "deep": .4})
            _open()
            var many := floori(2*h/.36)
            for r in 2:
                for j in many - r*2:
                    s.put(k, "gas_bottle", Vector3(-m*(h - .18 - j*.36), FLOOR, -1.12 + r*.34), j*50, 0)
            for j in 3:
                s.put(k, "gas_bottle", Vector3(-m*(h - .18 - j*.36), FLOOR, -.3), j*30, first)
            _counter(m*(h - .5), -.5, .9, ["stove"], "laminate", .78)
        115: # Tyres.
            wood = "steel"
            _shell(["b9c9cf", "e0a04a", "d8cfb8"], ["5f6668"], "tube")
            _wall(0)
            for y in [1.16, 1.86]:
                k.rod(Vector3(-h, y - .32, .2), Vector3(h, y - .32, .2), .03, "8d9598", "metal")
                k.rod(Vector3(-h, y - .32, .42), Vector3(h, y - .32, .42), .03, "8d9598", "metal")
                var n := floori(2*h/.21)
                for j in n:
                    k.thing("tyre", Vector3(-h + .02 + (j + .5)*2*h/n - .095, y, .31), Vector3(0, 0, -PI/2), 0, "ffffff", .9)
            _open()
            for c in floori(2*h/.68):
                for j in 3 + (c*2 + first) % 3:
                    s.put(k, "tyre", Vector3(-h + .34 + c*.68, FLOOR + j*.19, -.98), j*33 + c*11)
            for j in 2:
                s.put(k, "tyre", Vector3(-m*(h - .345), FLOOR + j*.19, -.26), j*50)
            for j in 3:
                k.thing("alloy", Vector3(m*(h - .24), .26 + .42*(j/2), -.12 - .2*(j % 2)), Vector3(PI/2 - .12, 0, 0))
        125: # Motor parts.
            wood = _pick(["steel", "red", "blue"])
            _shell(PLAIN, ["6f7a78"], "tube")
            _wall(0)
            _rack(L, R, [.34, .74, 1.12, 1.5], ["helmet_bike", "oil_can", "gear_box", "headlight", "battery", "helmet_bike", "oil_can"], {"top": 1.88, "step": 2})
            var a := _wall(int(m))
            _hooks(["chain_set"], -a, a, 2.0, .46, 2)
            a = _wall(-int(m))
            _rack(-a, a, [.34, .74, 1.12, 1.5], ["oil_can", "helmet_bike", "gear_box"], {"top": 1.9, "deep": .32})
            _open()
            _case(m*.1, -.55, h*1.2, ["headlight", "padlock", "gear_box"], ["helmet_bike", "oil_can", "helmet_bike"])
            for j in 5:
                s.put(k, "tyre_bike", Vector3(-m*(h - .31), FLOOR + j*.101, -.28), j*40)
        142: # Batteries, inverters and solar.
            wood = _pick(["steel", "green", "blue"])
            _shell(["d8cfb8", "a8b08a", "c9d3cc"], ["6f7a78"], "tube")
            _wall(0)
            _rack(L, R, [.3, .68, 1.04, 1.4], ["battery", "inverter", "battery", "bulb", "inverter", "wire_coil"], {"top": 1.76, "step": 1})
            _wall(int(m), .38)
            _posters([23], -.46, .46, 2.1)
            _open()
            _counter(-m*(h*.1), -.6, h*1.05, ["inverter", "battery", "bulb"], "laminate")
            s.put(k, "solar", Vector3(m*(h - .34), FLOOR, -.32), -12*m)
            s.put(k, "solar", Vector3(m*(h - .4), FLOOR, -.44), -8*m)
            s.put(k, "battery", Vector3(-m*(h - .16), FLOOR, -.24), 0, first)
            s.put(k, "battery", Vector3(-m*(h - .16), FLOOR + .21, -.24), 6, first)
        147: # The car wash.
            wood = "blue"
            _shell(["6a9ab8", "b9c9cf"], ["5f6668"], "tube", "4a8ab0")
            _wall(0)
            _rack(L, R, [1.34, 1.66], ["spray", "shampoo", "oil_can", "spray"], {"top": 2.0, "closed": false})
            _wall(int(m), .1)
            for r in 2:
                for j in 8:
                    k.rod(Vector3(.34*sin(j*.785 + .02)*(1. - r*.18), 1.5 + .34*cos(j*.785)*(1. - r*.18), .1), Vector3(.34*sin((j + 1)*.785)*(1. - r*.18), 1.5 + .34*cos((j + 1)*.785)*(1. - r*.18), .1), .03, ["e0a31c", "26282c"][r], "rubber")
            _open()
            for j in 4:
                s.put(k, "bucket", Vector3(-m*(h - .2 - (j % 2)*.34), FLOOR + (j/2)*.05, -.5), 0, first + j)
            # A pressure washer: tank, pump and wheels.
            var x := m*(h - .5)
            k.box(Vector3(x, .34, -.7), Vector3(.62, .3, .36), "c8202a", "paint")
            k.tube(Vector3(x, .6, -.7), Vector3(.24, .5, .24), "3a3e44", "metal", Vector3(0, 0, PI/2))
            for e in [-1, 1]:
                k.tube(Vector3(x + e*.24, .14, -.5), Vector3(.2, .05, .2), "202124", "rubber", Vector3(PI/2, 0, 0))
                k.tube(Vector3(x + e*.24, .14, -.9), Vector3(.2, .05, .2), "202124", "rubber", Vector3(PI/2, 0, 0))
            s.put(k, "water_tank", Vector3(-m*(h - .42), FLOOR, -1.24), 0, 2)
            s.put(k, "chair_plastic", Vector3(m*.1, FLOOR, -1.1), 10, first)
        121: # Furniture.
            wood = _pick(["teak", "walnut"])
            _shell(["e0d2b8", "a8b08a", "c98f8a", "c9d3cc"], ["7a4a34", "8f8a80"], "bulbs")
            _wall(0)
            _hang("mirror", [0], L, L + .8 if h > 1.2 else L, 2.2)
            _posters([4, 5], 0., R, 2.2)
            _open()
            var sofa := h > .95
            if sofa:
                s.put(k, "sofa", Vector3(-m*(h - .88), FLOOR, -1.28), 0, first)
            for j in (floori((2*h - 1.72)/.5) if sofa else floori(2*h/.5)):
                s.put(k, "chair_wood" if j % 2 == plan % 2 else "chair_office", Vector3(m*(h - .27 - j*.52), FLOOR, -1.25), -10, first + j)
            s.put(k, "chair_wood", Vector3(-m*(h - .26), FLOOR, -.36), 24*m, first)
            # A tea table and a chest of drawers.
            k.box(Vector3(-m*(h*.12), .42, -.52), Vector3(.86, .04, .46), "8a5632", "wood")
            for a in [-1, 1]:
                for b in [-1, 1]:
                    k.box(Vector3(-m*(h*.12) + a*.38, .22, -.52 + b*.18), Vector3(.05, .37, .05), "7a4a2c", "wood")
            s.put(k, "planter", Vector3(-m*(h*.12), .44, -.52), 0, first)
            k.box(Vector3(m*(h - .34), .5, -.5), Vector3(.6, .9, .4), "8a5632", "wood")
            for r in 4:
                k.box(Vector3(m*(h - .34), .17 + r*.215, -.295), Vector3(.54, .19, .02), "a06a40", "wood")
                k.oval(Vector3(m*(h - .34), .17 + r*.215, -.27), Vector3.ONE*.03, "c89a45", "brass")
            s.put(k, "trophy", Vector3(m*(h - .34), .95, -.5), 0)
        19, 124: # The butcher.
            wood = _pick(["white", "steel"])
            _shell(["d5e4e4", "e9e4d8", "c98f8a"], ["8a8f92", "6f7a78"], "tube", _pick(["e4ecec", "8ab8b8", "e8d8d0"]))
            _wall(0)
            _rack(L, R, [1.4, 1.78], ["butcher:0", "butcher:1", "butcher:3", "butcher:4"], {"top": 2.14, "closed": false})
            _open()
            k.rod(Vector3(-h, 2.12, -.72), Vector3(h, 2.12, -.72), .03, "b6c1bd", "metal")
            for j in floori(2*h/.3):
                s.put(k, ["leg", "ribs", "leg", "sausages", "ribs"][(j + plan) % 5], Vector3(-h + .15 + j*.3, 2.1, -.72), 10*(j % 3 - 1), j)
            _counter(-m*(h*.12), -.4, h*1.6, ["*butcher:%d" % (plan % 2)] if h > .92 else ["block_wood"], "tiles")
            s.put(k, "block_wood", Vector3(m*(h - .3), .5, -1.1), 0)
            k.tube(Vector3(m*(h - .3), .27, -1.1), Vector3(.4, .46, .4), "8a5a34", "wood")
        20: # Vegetables.
            wood = _pick(["green", "pine"])
            _shell(["a8b08a", "d8cfb8", "c9d3cc"], ["6f7a78"], "bulbs")
            _tiers(L, R, -.42, 3)
            _wall(0)
            _posters([18], -.3, .3, 2.1) if plan == 0 else null
            _rack(L, R, [1.3], ["eggs", "produce:4", "eggs"], {"top": 1.74, "closed": false})
            _open()
            for j in 2:
                s.put(k, "nanglo", Vector3((j*2 - 1)*h*.45, FLOOR + .01, .0), 0)
                k.heap(Stock.ROUND[(first + j) % 6], Vector3((j*2 - 1)*h*.45, FLOOR + .02, .0), Vector2(.43, .43), .16, true)
            _hang("garland", [0], L + .1, L + .5, 2.14, 1, .1, 1., -.38)
        118: # Fruit and juice.
            wood = _pick(["pine", "red", "teal"])
            _shell(["e0a04a", "a8b08a", "f2e2b0"], ["6f7a78"], "bulbs")
            var a0 := -h if m > 0 else -.12*h
            var a1 := .12*h if m > 0 else h
            _fruit(a0, a1)
            _wall(0)
            _rack(minf(m*.2*h, m*h), maxf(m*.2*h, m*h), [1.2, 1.56], ["bottle_drink", "juice", "tumbler"], {"top": 1.92})
            _open()
            _counter(m*(h*.58), -.62, h*.78, ["juicer", "juice", "juice"] if h > 1.2 else ["juicer"], "laminate")
            k.rod(Vector3(-h, 2.12, -.45), Vector3(h, 2.12, -.45), .024, "7a5a38", "wood")
            for j in floori(2*h/.34):
                s.put(k, "banana", Vector3(-h + .17 + j*.34, 2.12, -.45), j*31, 0, 1.25)
        21: # Sweets.
            wood = _pick(["red", "cream", "teak"])
            _shell(["f2e2b0", "e8c8a0", "c98f5a"], ["8a5a44", "b5a78a"], "tube")
            _wall(0)
            _rack(L, R, [.9, 1.26, 1.62], ["mithai:0", "mithai:2", "mithai:3", "mithai:4"], {"top": 2.0, "step": 1})
            _wall(int(m), .38)
            _hang("garland", [0], -.4, .4, 2.1, 1, .1)
            _open()
            _case(0, -.62, h*1.72, ["mithai:1", "tray_laddu", "tray_barfi", "tray_jalebi", "tray_peda", "tray_rasgulla", "tray_samosa"], ["*mithai:%d" % (plan % 2)] if h > .9 else ["sweet_box"], 1.0)
        4: # Tea to take home.
            wood = _pick(["teak", "walnut", "green"])
            _shell(["2f5f5a", "d3b27a", "e0d2b8"], ["7a4a34"], "bulbs")
            _wall(0)
            _rack(L, R, [.42, .8, 1.16, 1.52], ["tea:3", "tea:0", "tea:5", "tea:3", "tea:4"], {"top": 1.92, "step": 2})
            var a := _wall(int(m))
            _rack(-a, a, [.42, .8, 1.16, 1.52], ["tea:0", "tea:3"], {"top": 1.92, "deep": .32})
            _open()
            _counter(-m*(h*.12), -.62, h*1.1, ["*tea:1"] if h > 1.32 else ["scale", "tin"], "planks")
            for j in 3:
                k.thing("sack_jute", Vector3(m*(h - .26 - j*.47), FLOOR, -.22 - .04*(j % 2)), Vector3(0, j, 0), 0, ["5b3a28", "8f9c4a", "3a2a1e"][j])
        _:
            _shell(PLAIN)
            _wall(0)
            _rack(L, R, [.36, .74, 1.1, 1.46], ["kirana"], {"top": 1.84})

func _garments(hung: Array, folded: Array, small: Array) -> void:
    var m := mirrored
    _wall(0)
    var low := .96
    _rail(hung, -h, h, 2.24, true, .2)
    if plan != 1 or k.bounds(hung[0]).size.y < .8:
        _rack(-h, h, [.32, .64], folded, {"top": low, "step": 1})
    for e in [-1, 1]:
        var a := _wall(e, .38)
        if e == int(m) or plan == 2:
            _rail(hung, -a, a, 2.1, false, .28, .085)
            _rack(-a, a, [.32], folded, {"top": .68, "deep": .32})
        else:
            _rack(-a, a, [.34, .68, 1.02, 1.36, 1.7], folded, {"top": 2.04, "deep": .32})
    _open()
    if plan == 1 and h > 1.:
        _case(-m*.2, -.56, minf(1.2, h), folded, [])
    if small.has("belts") and h > 1.2:
        k.rod(Vector3(-m*(h - .1), 2.0, -.4), Vector3(-m*(h - .5), 2.0, -.4), .016, "b6c1bd", "metal")
        for j in 6:
            s.put(k, "belts", Vector3(-m*(h - .14 - j*.065), 2.0, -.4), 0, first + j)

# A low table near the street with the bargains.
func _heap_table(x: float, goods: Array) -> void:
    var wide := h*1.15
    var fin := _wooden()
    k.box(Vector3(x, .62, -.5), Vector3(wide, .035, .52), fin[0], fin[1])
    k.box(Vector3(x, .3, -.5), Vector3(wide - .1, .03, .44), fin[0], fin[1])
    for a in [-1, 1]:
        for b in [-1, 1]:
            k.box(Vector3(x + a*(wide/2 - .03), .33, -.5 + b*.22), Vector3(.045, .58, .045), fin[0], fin[1])
    var n := maxi(1, roundi(wide/.42))
    _table = true
    for c in n:
        _cell(goods[c % goods.size()], Vector3(x + (c - (n - 1)*.5)*wide/n, .64, -.5), wide/n - .03, .46, .26, first + c*4)
        _cell(goods[(c + 1) % goods.size()], Vector3(x + (c - (n - 1)*.5)*wide/n, .32, -.5), wide/n - .05, .4, .24, first + c*4 + 9)
    _table = false

# A low cutting table with cloth on it.
func _cutting(m: float, over: Array) -> void:
    if h > .98:
        _counter(m*.1, -.52, minf(1.62, h*1.5), over, "planks", .74)
    else:
        _heap_table(0, ["shawl_fold", "bolt_flat"])

func _office(which: Array) -> void:
    var m := mirrored
    wood = _pick(["walnut", "white", "teak", "steel"])
    _shell(["d8cfb8", "c9d3cc", "e9e4d8", "b9c9cf"] if which.is_empty() else ["e6eae8", "2f4a63", "e0a04a", "c9d3cc"], ["8a8f92", "7a4a34"], _pick(["tube", "panel"]))
    _wall(0)
    if which.is_empty():
        _rack(-h, h, [.36, .74, 1.12, 1.5], ["binders", "books:0", "binders", "binders", "books:1"], {"top": 1.9, "step": 2})
    else:
        _posters(which, -h, h, 2.24, 1, 1.1)
        _posters(which.slice(1) + [22, 0, 4], -h, h, 1.5, 1, .74)
    _wall(int(m), .38 if which.is_empty() else .1)
    _posters([18] if which.is_empty() else which.slice(1), -.46, .46, 2.08)
    var a := _wall(-int(m), .38 if which.is_empty() else .1)
    if h > 1.1:
        _rack(-a, a, [.36, .76, 1.16], ["binders", "trophy", "globe"] if which.size() else ["binders", "books:2"], {"top": 1.56, "deep": .32})
    _open()
    _desk(m*(h - .74), -.88, 1.24, ["pens"] if which.is_empty() else ["globe"], 2 if h > 1. else 1)
    s.put(k, "planter", Vector3(-m*(h - .22), FLOOR, -.42), 0, first, 1.5)

func _bank() -> void:
    var m := mirrored
    wood = _pick(["walnut", "teak", "green"])
    _shell(["c9d3cc", "d8cfb8", "a8b08a"], ["8a8f92", "b5a78a"], "tube")
    _wall(0)
    _rack(-h, h, [.36, .74, 1.12], ["binders", "binders", "trophy", "binders"], {"top": 1.5, "step": 3})
    _posters([18, 4], -h, h, 2.24, 1, .9)
    _wall(int(m))
    _hang("clock", [3], -.3, .3, 2.0)
    _open()
    _counter(0, -.62, 2*h - .7, ["computer", "counter_machine", "money"] if h > 1.2 else ["counter_machine", "money"], "panels", .96)
    s.put(k, "chair_office", Vector3(0, FLOOR, -1.12), 8, first)
    s.put(k, "chair_plastic", Vector3(m*(h - .3), FLOOR, -.48), 200, first)

func _kitchen() -> void:
    var m := mirrored
    var noodle := trade == 143
    var momo: bool = trade in [1, 131, 12]
    wood = _pick(["steel", "teak", "red", "green"])
    _shell({6: ["d3b27a", "b5644a"], 26: ["a8b08a", "c98f5a"], 107: ["c9d3cc", "e0a04a"], 133: ["b9c9cf", "d9c3a8"]}.get(trade, ["d8cfb8", "e0a04a", "c98f8a", "f2e2b0"]), ["8a5a44", "6f7a78"], _pick(["tube", "bulbs"]), _pick(["", "", "e4ecec", "c8d8c0", "e8c8a0"]))
    _wall(0)
    var big := h > 1.35
    _menu(0 if momo else 2, -m*(h - .56) if big else 0., 2.26, 1.05)
    if big:
        _posters([20, 18] if momo else [4, 18], minf(m*.15, m*h), maxf(m*.15, m*h), 2.2, 1, .86)
    _rack(-h, h, [1.0, 1.32], ["momo:0", "bottle_drink", "momo:5", "momo:3", "momo:1", "noodles"], {"top": 1.64, "step": 2, "closed": false}) if plan != 2 else _rack(-h, h, [.4, .84, 1.24], ["momo:0", "bottle_drink", "pots", "momo:3"], {"top": 1.62, "step": 1})
    if momo and not big:
        _wall(int(m), .38)
        _posters([20], -.46, .46, 2.1)
    _open()
    var wide := h*1.05 if h > 1. else h*1.5
    var over := []
    if momo:
        over = ["steamer", "steamer", "momo_plate", "momo_plate"]
    elif noodle:
        over = ["stove", "chowmein", "chowmein"]
    else:
        over = [["thali", "stove", "thali"], ["pots", "thali", "chowmein"], ["stove", "tray_samosa", "bowls"]][plan]
    _counter(-m*(h - wide/2 - .03), -.55, wide, over, _pick(["tiles", "laminate", "tiles"]), .84)
    if noodle:
        s.put(k, "wok", Vector3(-m*(h - wide/2 - .03) - wide*.2, .985, -.56), 0)
    if h > 1.:
        var seats: String = _pick(["stool", "stool", "chair_plastic"]) if h > 1.55 else "stool"
        _dine(m*(h - (.62 if seats == "stool" else .86)), -.56, ["momo_plate", "tumbler"] if momo else (["chowmein", "tumbler"] if noodle else ["thali", "tumbler"]), seats, "" if trade != 6 else "8a2a24")
    if h > 1.6:
        _dine(m*(h - 1.0), -1.1, ["bowls"], "stool")
    s.put(k, "water_jar", Vector3(m*(h - .16), FLOOR, -1.34), 0)

func _salon(which: Array, goods: Array) -> void:
    var m := mirrored
    _wall(0)
    var many := maxi(1, floori(2*h/1.0))
    for j in many:
        var x := (j - (many - 1)*.5)*2*h/many
        k.thing("mirror", Vector3(x, 2.1, .05), Vector3.ZERO, 0, Stock.HUES.mirror[plan], 1., 1.)
        k.box(Vector3(x, .98, .16), Vector3(2*h/many - .12, .035, .26), JOINERY[wood][0], JOINERY[wood][1])
        _cell(goods[j % goods.size()], Vector3(x + .16, 1.0, .16), .5, .2, .2, first + j)
    var a := _wall(int(m), .3)
    _rack(-a, a, [.5, .86, 1.22, 1.58], goods, {"top": 1.94, "deep": .24, "step": 1})
    _wall(-int(m), .1)
    _posters(which, -.62, .62, 2.12, 1, 1.05)
    _menu(4, 0, 1.42, .8) if trade == 17 else null
    _open()
    for j in many:
        var x := (j - (many - 1)*.5)*2*h/many
        s.put(k, "chair", Vector3(x, FLOOR, -.86), 180 + 12*(j*2 - 1), first)

func _fruit(a: float, b: float) -> void:
    var n := maxi(1, floori((b - a)/.5))
    var cell := (b - a)/n
    for r in 3:
        var y := .3 + r*.24
        k.box(Vector3((a + b)/2, (FLOOR + y)/2, -.42 - r*.36), Vector3(b - a, y - FLOOR, .36), "b3202c" if plan == 0 else "2f7a4a", "paint")
        for c in n:
            var p := Vector3(a + (c + .5)*cell, y, -.42 - r*.36)
            k.box(p + Vector3(0, .05, .172), Vector3(cell - .01, .1, .016), "8f6a40", "wood")
            k.heap(Stock.ROUND[(first + r*2 + c) % 6] if r < 2 else 3, p + Vector3.UP*.004, Vector2(cell - .03, .33), .2)

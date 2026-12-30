extends RefCounted

# What each trade sells and how it is set out. The goods are modelled (tools/goods); this file only
# places them. One shelf bay is 520 x 380 mm with 420 mm headroom. A display table allows
# 1500 x 620 mm and 1240 mm above its top. +Z faces the shopper. All placements are relative to
# the supporting surface. No city RNG draws.
const CLOTH := ["8f3452", "d09744", "307471", "c15238", "3a5a86", "e2c6a0", "7f4a2c"]
const PAPER := ["e4d7b6", "e7d8c0", "d5b38a", "efe5d2"]
const INK := "242c31"
const STEEL := "b6c1bd"
const WALNUT := "754633"
const CARTON := "b98f5f"
const MASKS := ["mask_wood", "mask_blue", "mask_white", "mask_green"]
# What stands side by side with a good of that name, each made after another model.
const KIN := {"buddha": ["buddha", "buddha_giving", "buddha_halo", "buddha_teaching"]}
# What the vegetable market has in, by place in Produce.cs's list: tomatoes, cauliflowers, carrots, oranges, ...
const GREENS := [0, 5, 8, 3, 9, 1, 14, 6, 2, 10, 16, 4, 7, 12, 15, 17, 13, 19, 11]
# Those that sit well in a round tray.
const ROUND := [3, 0, 17, 4, 2, 11]
# A book turned cover to the shopper, leaning back a little.
const COVER := Vector3(0, -PI / 2, 0.17)

# Which of its family's prints (textures/shop_goods.jpg) each good may carry.
const PRINTS := {
    "noodles": [0, 1, 2, 3, 4, 5, 6, 7], "biscuits": [0, 1, 2, 3, 4, 5, 6, 7], "carton": [0, 1, 2, 3, 5, 6, 4, 7],
    "soap": [0, 1, 2, 5, 3, 6, 7], "tin": [0, 1, 2], "jar_label": [0, 1, 2, 3, 4, 5, 6, 7],
    "bottle_drink": [0, 1, 2, 3, 6], "bottle_oil": [4, 7], "coffee_bag": [0, 1, 2, 3], "sachets": [0, 1, 2, 3, 4, 5, 6, 7],
    "shampoo": [5], "medicine_box": [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15], "syrup": [7, 14, 5, 2],
    "ointment": [9, 4, 13], "pills": [3, 12, 0, 1], "book": [0, 4, 9, 2, 13, 6, 11, 1, 7, 15, 3, 10, 5, 12, 8, 14],
    "book_thick": [14, 6, 0, 11, 2, 9, 5, 12], "map_folded": [0, 1, 2, 3], "phone": [0, 1, 2, 3], "phone_box": [0, 1, 2, 3],
    "bolt_flat": [5, 1, 3, 0, 4, 5, 8, 2, 9, 6], "bolt_roll": [5, 3, 1, 5, 8, 4], "shawl_fold": [2, 9, 5, 0, 3, 7],
    "shawl_hang": [2, 9, 7, 5, 0, 6], "shirt": [3, 1, 5, 8], "notebook": [7, 4, 0, 9], "gas": [4, 0, 1], "gear_box": [0, 1, 4, 6, 3, 5],
    "rice_bag": [0, 1, 2, 3], "sack_rice": [0, 1, 2, 3], "incense": [4], "bowl_sing": [0, 7, 9], "dummy": [3, 0, 5],
    "tee": [0, 1, 2, 3, 4, 5, 6, 7], "kurti": [4, 0, 2, 7, 1, 9, 6], "sari": [2, 7, 4, 0, 9, 6], "mannequin": [4, 7, 0, 2, 9],
    "topi": [0, 9, 6], "shoe_box": [0, 1, 2, 3, 4], "socks": [1, 3, 6], "thangka": [0, 1, 2, 3, 4, 5], "clock": [3], "watch": [3],
    "paint_tin": [0, 1, 2, 3], "paint_small": [2, 0, 1, 3], "tile_stand": [0, 4, 1, 2, 5, 6], "tile_box": [1, 3, 7, 4], "tile_panel": [0, 1, 4, 6, 2, 3],
    "tv": [0, 1, 2, 3], "laptop": [4, 5], "computer": [4, 5], "oil_can": [1, 6, 2, 4], "battery": [4, 1, 6], "water_tank": [1, 0, 3], "wire_coil": [5, 2, 1],
    "poster": [0], "board": [0]
}
# The colours each good comes in. Under a print with a filling of its own, one for each print.
const HUES := {
    "bottle_drink": ["35100a", "dcecf0", "e47c18", "a5cf52", "a8651a"], "bottle_oil": ["dba41e", "b0230f"],
    "jar_label": ["c97a1c", "6b3a1e", "c98c1c", "ecd68a", "a5260f", "2c170c", "eee6d4", "a8713c"],
    "jar_big": ["d9a03f", "b5482a", "8a6335", "e8dab4", "6f8a3e", "c23a55", "f0e4e0", "4b2d1a"],
    "poly_bag": ["d9752e", "e6b34a", "94a04e", "efe3c6", "4a3226", "b98c52", "e8d9a0"],
    "sack_jute": ["e9dfc8", "d0672e", "e2ad45", "8f9c4a", "5b3a28", "cf9f5e"],
    "boots": ["c4521c", "26343f", "7c5a34", "d6a31c", "31586e"], "backpack": ["b5381f", "1f5f8a", "3b4a3a", "d58a1c", "26292e"],
    "jacket": ["c4421c", "1f5f9a", "e3a91c", "22282e", "2f7a4a", "8a1f3a", "d9701c"], "fleece_fold": ["2c4256", "7a2c34", "5a6b42", "8d9298", "2f5f86"],
    "sack_down": ["c4521c", "1f5f8a", "2f7a3a", "8a1f3a", "e0a31c"], "mat_roll": ["d9701c", "3a7f98", "4f7a3a", "8c8f94"],
    "helmet": ["e6e8ea", "d9501c", "1f6fa8", "e3b01c", "26292e"], "headlamp": ["d9501c", "26292e", "3f8f3a", "1f6fa8"],
    "flask": ["8a1f28", "20567a", "3a6a4a", "d9dde0", "26292e"], "bottle_wide": ["7fb8cf", "e08a4a", "93bf6a", "c8ccd0", "cf6a86"],
    "gloves": ["26292e", "a5371c", "24506e", "6a5a3a"], "beanie": ["a5371c", "24506e", "d9a83c", "5a6a4a", "7a3a6a", "8d9298"],
    "goggles": ["d9701c", "26292e", "e6e8ea"], "rope": ["2f7fbf", "d9501c", "8fbf2f", "c83a6a", "e0b01c"],
    "ice_axe": ["d9701c", "2f6fa0", "c02a2a"], "crampons": ["d9501c", "26292e", "e0a31c"], "poles": ["c02a2a", "26292e", "2f6fa0"],
    "cylinder": ["e0951c", "d8dcdc", "2f6f9f"], "mask": ["26343f", "4f7f94", "3a3a3a"], "hose": ["8fc0c8", "3a4a4a"],
    "case_hard": ["e0a31c", "2f3a3c", "d9601c"], "bolt_flat": CLOTH, "bolt_roll": CLOTH, "shawl_fold": CLOTH, "shawl_hang": CLOTH,
    "towel_fold": ["f0ece2", "7fa6b0", "e2b8a0", "8a3a4a", "cfd8d0"], "shirt": ["e8ecef", "8fa9c8", "d8c8a8", "9a4a4a", "5a7a6a"],
    "thread": ["b52a2a", "e0a31c", "2f6f9f", "2f7a4a", "f0ece2", "26292e", "7a3a7a", "d9701c", "d58aa0", "5a9aa0"],
    "cone": ["f0ece2", "b52a2a", "26343f", "d9a83c", "3a7a5a", "7a3a6a"], "dummy": ["8a3a34", "304968", "e2c6a0"],
    "cup": ["efeae0", "efeae0", "8a3a2a", "3a6a72", "e0d2b4"], "cup_dry": ["efeae0", "efeae0", "8a3a2a", "3a6a72", "e0d2b4"], "card_case": ["c02a4a", "26292e", "3a7fbf", "4fa07a", "e0a83c", "8a6ac0"],
    "card_cable": ["f0f0f0", "26292e", "c02a2a"], "card_buds": ["f0f0f0", "26292e", "d58aa0"], "charger": ["f0f0f0", "26292e"],
    "shampoo": ["e58fb4", "4f9a5a", "3a7fbf", "f0ece2", "d9a83c", "8a4a8a"], "spray": ["2f6f9f", "26292e", "8a1f2a", "3a7a5a"],
    "aftershave": ["4f9fbf", "5aa06a", "c99a3a"], "clippers": ["26292e", "8a1f2a", "2f4f6a"], "dryer": ["26292e", "a52a4a"],
    "sweet_box": ["b5231c", "e0a31c", "8a1f4a", "2f7a4a"], "notebook": ["8a3a2a", "2f5a5a", "c08a3a", "4a3a5a"],
    "bowl_sing": ["8a2230", "2f3f6a", "a86a1c"], "pens": ["3a4a6a", "8a3a2a"], "radio": ["8a3426", "2f4f4a"], "iron": ["2f5f8a", "8a2a2a"],
    "mala": ["6b3a22", "d8bd90", "a5281f", "2f8f8a", "241c1a", "c98a2e", "8a5230", "e4d8c4"], "buddha": ["c49545", "96652f", "d2a552", "7c5230", "b98238"],
    "sewing": ["8a3a34", "d9a83c"], "scale": ["3f7f6a", "9a3a2a", "3a6a9a"], "espresso": ["a52a1c", "26292e", "2f5f5a"],
    "grinder": ["26292e", "8a2a1c"], "chair": ["7a2620", "2c5558", "4a342c"], "basin": ["f0ece2"], "sack_rice": ["2f7a3a", "b5231c", "2f5f9a"],
    "tee": ["f0eee8", "e3b01c", "8fb8d0", "d8d2c4", "e58f6a", "a8c49a"], "kurti": ["b5284a", "1f6a6a", "d9861c", "4a3a8a", "2f7a3a", "a02a7a"],
    "sari": ["9a1f3a", "1f5f7a", "7a2a7a", "c8541c", "1f6a4a", "c8285a"], "mannequin": ["2f6a5a", "9a2a4a", "c87a1c", "3a4a8a"],
    "sweater": ["2c4a6a", "8a2f2a", "4f6a4a", "8d8478", "5a3a5a", "c8a878"], "blazer": ["2a3448", "3a3a3e", "5a4a3a", "26282c"],
    "garment_bag": ["3a3f48", "5a4a3a", "2a3448"], "jeans": ["3a5a86", "26344a", "7a9ab8", "2c2e33"], "trousers": ["8a7a5c", "3a3d42", "5a5a48", "a89a80"],
    "jeans_fold": ["3a5a86", "26344a", "7a9ab8", "8a7a5c", "2c2e33"], "shoe_sport": ["2f6fb0", "c8202a", "26282c", "e8e8e4", "3f8a5a", "e07a1c"],
    "shoe_leather": ["5a2c18", "1f1714", "8a5228"], "shoe_lady": ["b3202c", "1f1a1c", "d9a07a", "8a2a5a", "c8a24a"], "slipper": ["e8a81c", "2f6fb0", "c8202a", "3f8a5a", "26282c"],
    "sandal": ["d8c09a", "8a5a34", "3a2a20"], "handbag": ["a5402c", "26282c", "c8a070", "8a1f3a", "3a5a5a", "d8c8b0"], "belts": ["3a2016", "1a1614", "8a5228"],
    "trolley": ["2f7a7a", "8a1f2a", "26343f", "c87a2c", "5a4a7a"], "satchel": ["2c5a8a", "8a1f3a", "3f4a3a", "c8541c", "4a3a7a"], "topi": ["d8a63a", "8a2f3a", "3a5a7a"],
    "socks": ["26282c", "8a8d92", "2c4a6a", "c8432c"], "fridge": ["8a1f2c", "c9cdd0", "2f4f7a", "5a1f4a", "e6e8ea"], "fan": ["e8f0f4", "2f6fb0", "26282c"],
    "rice_cooker": ["c8202a", "f0f0ee", "d98aa0", "3f8a6a"], "blender": ["f0f0ee", "c8202a", "2f6fa0"], "clock": ["c8202a", "26282c", "c89a45", "f0f0ee", "2f6fb0"],
    "watch": ["5a2c18", "1a1614", "2c4a6a", "8a1f2a"], "glasses": ["26282c", "6a3a1e", "8a1f2a", "3a5a8a", "c8a24a"], "bust": ["4a1220", "26282c", "ece6da", "1f3a5a"],
    "bangles": ["b3202c", "2f8a4a", "d9861c", "8a2a7a", "2f6fb0"], "mirror": ["e8dcc4", "6a3f24", "26282c"], "bear": ["c89a6a", "f0e0d0", "d98aa0", "8a5a34"],
    "toy_car": ["c8202a", "2f6fb0", "e8b81c", "3f8a5a"], "doll_box": ["f2c0d8", "8ac0e0", "f2e08a"], "sofa": ["7a4a3a", "3a5a5a", "8a7a68", "5a2a34"],
    "chair_plastic": ["b3202c", "2f6fb0", "f0f0ee", "3f8a5a"], "chair_wood": ["2f5a4a", "7a2620", "3a2a20"], "chair_office": ["26343f", "26282c", "7a2620"],
    "stool": ["b3202c", "2f6fb0", "26282c", "e0a31c"], "planter": ["2f6f9f", "b5583a", "f0ece2", "3f6a4a"], "lantern": ["f2c62e", "f0ece2", "d9542c", "8ab0a0"],
    "cake": ["f7d3dc", "fbf4e6", "5a3018", "d8ecd0"], "juice": ["f0a02c", "c8283a", "8ac03a", "f0d04a"], "paint_tin": ["f1efe8", "c8202a", "2f6fb0"],
    "pliers": ["c8202a", "2f6fb0", "e0a31c"], "drill": ["2f8a8a", "e0a31c", "2f5fa0"], "wire_coil": ["c8202a", "2f6fb0", "e0b81c", "26282c", "3f8a5a"],
    "oil_can": ["c8202a", "e0a31c", "26282c", "2f6fb0"], "helmet_bike": ["c8202a", "26282c", "f0f0ee", "2f6fb0", "e0a31c"], "battery": ["c8202a", "2f6fb0", "3f8a5a"],
    "inverter": ["2f3a44", "2f6fb0"], "gas_bottle": ["c8202a", "c8202a", "2f6fb0"], "bucket": ["2f6fb0", "c8202a", "3f8a5a", "e07a1c", "8a4a9a"],
    "water_tank": ["1c1d1f", "1c1d1f", "2f6ea8", "e8e4d8"], "umbrella": ["1f3f7a", "26282c", "8a1f2a", "3f6a4a"],
}

# What waits under the display tables: low things, for the board is 22 cm under the lowest top.
const UNDER := {
    "trek": ["gear_box", "sack_down"], "oxygen": ["case_hard", "gear_box"], "kirana": ["noodles", "tin"],
    "craft": ["bowl_sing", "shawl_fold"], "momo": ["plates", "tumblers"], "tea": ["biscuits", "bowls"],
    "textile": ["fleece_fold", "shawl_fold"], "pharmacy": ["carton", "first_aid"], "mobile": ["phone_box", "charger"],
    "barber": ["towel_fold", "aftershave"], "tailor": ["fleece_fold", "cone"], "butcher": ["poly_bag", "tray_steel"],
    "produce": ["eggs", "poly_bag"], "mithai": ["sweet_box", "biscuits"], "books": ["notebook", "book"],
    "cafe": ["coffee_bag", "cup_dry"],
}


# Close-packed merchandise in a backed bay. Keep every facing and a reserve
# behind a missing front pack. Open displays retain their walk-around depth.
const FACINGS := ["noodles","biscuits","carton","tin","soap","jar_label","jar_big",
    "poly_bag","coffee_bag","bottle_drink","bottle_oil","shampoo","medicine_box",
    "syrup","pills","ointment","charger","phone_box","buddha","incense","prayer_drum",
    "butter_lamp","bowl_plain"]

var against_wall := true
var _in_bay := false


func _r(i: float) -> float:
    return fposmod(sin(i * 12.9898 + 4.1) * 43758.5453, 1.0)


# Fill an area with one kind of good, in straight facings from the front edge back, the way a
# shopkeeper does: like by like, a pack missing here and there. p is the middle of the area.
# Options: turn (degrees), high and deep and wide (the most of each), gap, each (packs side by side of one
# print), prints, hues, lack (how often a front pack is gone), size, tip (lies on its back, degrees), i (which to begin with).
func fill(k, good: String, p: Vector3, area: Vector2, o := {}) -> void:
    var turn: float = deg_to_rad(o.get("turn", 0.0))
    var basis := Basis.from_euler(Vector3(deg_to_rad(o.get("tip", 0.0)), turn, deg_to_rad(o.get("roll", 0.0))))
    var size: float = o.get("size", 1.0)
    var own: AABB = Transform3D(basis.scaled(Vector3.ONE * size), Vector3.ZERO) * k.bounds(good)
    var gap: float = o.get("gap", 0.006)
    var step := own.size + Vector3(gap, 0.0, gap)
    var cols := clampi(floori((area.x + gap) / step.x), 1, o.get("wide", 99))
    var rows := clampi(floori((area.y + gap) / step.z), 1, o.get("deep", 3))
    var faced: bool = (_in_bay or o.get("bay", false)) and against_wall and rows > 1 and good in FACINGS
    var high: int = o.get("high", 1)
    var each: int = o.get("each", 1)
    var prints: Array = o.get("prints", PRINTS.get(good, [0]))
    var hues: Array = o.get("hues", HUES.get(good, ["ffffff"]))
    var first: int = o.get("i", 0)
    var lack: float = o.get("lack", 0.12)
    var paired := prints.size() == hues.size() and good in ["bottle_drink", "bottle_oil", "jar_label"]
    # Spread what is left of the width evenly between the pieces, but no wider than a hand's width.
    var pitch := step.x + minf((area.x - cols * step.x) / cols, float(o.get("loose", 0.03)))
    var middle := own.get_center()
    var kin: Array = KIN.get(good, [good])
    for c in cols:
        var kind := first + c / each
        var label: int = prints[kind % prints.size()]
        var hue: String = hues[(kind if paired or prints.size() == 1 else kind * 2 + first / 3) % hues.size()]
        var reserve := faced and high == 1 and _r(first * 31.0 + c * 7.0) < lack
        for row in (1 if faced else rows):
            var d: int = 1 if reserve else row
            for h in high:
                var n := first * 31.0 + c * 7.0 + d * 3.0 + h
                if h == high - 1 and d == 0 and _r(n) < lack and cols * rows * high > 1:
                    continue
                # Nobody sees the heart of a stack: behind the front only its top and its ends, and its
                # back where one can walk round it.
                if d > 0 and (against_wall or d < rows - 1) and h < high - 1 and c > 0 and c < cols - 1:
                    continue
                var place := p + Vector3((c - (cols - 1) * 0.5) * pitch, h * own.size.y, area.y * 0.5 - own.size.z * 0.5 - d * step.z)
                place += Vector3(_r(n + 0.3) - 0.5, 0.0, _r(n + 0.7) - 0.5) * gap * 0.7
                place -= Vector3(middle.x, own.position.y, middle.z)
                var yaw := (_r(n + 0.9) - 0.5) * float(o.get("loose_turn", 0.07))
                # The board above shades the back of a shelf; a table stands in the open.
                var light := maxf(0.35, 1.0 - (0.2 if against_wall else 0.03) * d) * float(o.get("light", 1.0))
                k.thing(kin[(kind + d) % kin.size()], place, (Basis(Vector3.UP, yaw) * basis).get_euler(), label, hue, light, size)


# One good, on p.
func put(k, good: String, p: Vector3, yaw := 0.0, i := 0, size := 1.0) -> void:
    var prints: Array = PRINTS.get(good, [0])
    var hues: Array = HUES.get(good, ["ffffff"])
    var kin: Array = KIN.get(good, [good])
    k.thing(kin[i % kin.size()], p, Vector3(0, deg_to_rad(yaw), 0), prints[i % prints.size()], hues[i % hues.size()], 1.0, size)


# Goods sold on hooks: a peg from the back board, the same card five deep.
func pegs(k, good: String, p: Vector3, width: float, high: float, o := {}) -> void:
    var own: AABB = k.bounds(good)
    var pitch: float = o.get("pitch", own.size.x + 0.012)
    var cols := clampi(floori(width / pitch), 1, o.get("wide", 99))
    var first: int = o.get("i", 0)
    var prints: Array = PRINTS.get(good, [0])
    var hues: Array = HUES.get(good, ["ffffff"])
    var deep: float = o.get("deep", 0.16)
    for c in cols:
        var x := (c - (cols - 1) * 0.5) * pitch
        k.rod(p + Vector3(x, high, -0.19), p + Vector3(x, high, -0.19 + deep + 0.035), 0.005, STEEL, "metal")
        k.oval(p + Vector3(x, high, -0.19 + deep + 0.035), Vector3.ONE * 0.011, STEEL, "metal")
        var many := 2 + int(_r(first * 5.0 + c) * 4.0)
        for d in many:
            var z := -0.19 + deep - d * (own.size.z + 0.004)
            k.thing(good, p + Vector3(x, high, z), Vector3(0, (_r(first + c * 9.0 + d) - 0.5) * 0.09, 0),
                prints[(first + c) % prints.size()], hues[(first + c) % hues.size()], 1.0 - 0.13 * d)


# A paper card with a price standing before the goods.
func price(k, p: Vector3, i: int, yaw := 0.0) -> void:
    k.thing("price_card", p, Vector3(0, deg_to_rad(yaw), 0), posmod(i, 8))


# A wooden riser, planed, with a darker lip.
func riser(k, p: Vector3, w: float, h: float, d: float) -> void:
    k.box(p + Vector3.UP * (h / 2), Vector3(w, h, d), WALNUT, "wood")
    k.box(p + Vector3(0, h - 0.006, d / 2 + 0.002), Vector3(w, 0.012, 0.004), "8f5f43", "wood")


# An open carton the packs came in, its flaps folded down.
func crate(k, p: Vector3, w: float, h: float, d: float) -> void:
    k.box(p + Vector3.UP * 0.003, Vector3(w, 0.006, d), CARTON, "paper")
    for s in [-1, 1]:
        k.box(p + Vector3(s * (w / 2 - 0.002), h / 2, 0), Vector3(0.004, h, d), CARTON, "paper")
        k.box(p + Vector3(0, h / 2, s * (d / 2 - 0.002)), Vector3(w, h, 0.004), CARTON, "paper")
        k.box(p + Vector3(s * (w / 2 + 0.012), h - 0.03, 0), Vector3(0.003, 0.07, d - 0.01), "a87f50", "paper", Vector3(0, 0, s * 0.42))


# A carton as it came from the depot, taped shut.
func carton(k, p: Vector3, size: Vector3, yaw: float) -> void:
    var turn := Vector3(0, yaw, 0)
    k.box(p + Vector3.UP * (size.y / 2), size, CARTON, "paper", turn)
    k.box(p + Vector3.UP * (size.y / 2), Vector3(0.05, size.y + 0.002, size.z + 0.002), "c9a877", "paper", turn)
    k.box(p + Vector3.UP * (size.y + 0.0006), Vector3(size.x - 0.01, 0.0012, 0.003), "6b4d2e", "paper", turn)


# The spare stock on the board under a display table: cartons and more of what the shop sells.
func under(k, trade: String, p: Vector3, i: int) -> void:
    var goods: Array = UNDER[trade]
    for j in 3:
        var at := p + Vector3((j - 1) * 0.42, 0, 0)
        var what := (i + j) % 3
        if what == 2:
            var size := Vector3(0.34 + 0.05 * _r(i + 3.0), 0.17 + 0.03 * _r(i + 5.0), 0.36)
            carton(k, at, size, (_r(i * 3.0 + j) - 0.5) * 0.2)
            continue
        var good: String = goods[what % goods.size()]
        var boxed: bool = j == 1 and k.bounds(good).size.x < 0.2
        if boxed:
            crate(k, at, 0.37, 0.11, 0.42)
        var high: int = maxi(1, floori(0.2 / k.bounds(good).size.y))
        fill(k, good, at + Vector3.UP * (0.008 if boxed else 0.0), Vector2(0.35, 0.4) if boxed else Vector2(0.4, 0.46),
            {"i": i * 2 + j, "high": high, "each": 2, "light": 0.62, "loose": 0.01, "lack": 0.3})


# A slatted market crate.
func slats(k, p: Vector3, w: float, h: float, d: float) -> void:
    for j in 5:
        k.box(p + Vector3(0, 0.006, (j - 2) * d * 0.2), Vector3(w - 0.02, 0.009, d * 0.17), "b8915f", "wood")
    for y in [0.028, h - 0.02]:
        for s in [-1, 1]:
            k.box(p + Vector3(0, y, s * (d / 2 - 0.005)), Vector3(w, h * 0.38, 0.009), "c09a68" if y < 0.05 else "b58c58", "wood")
            k.box(p + Vector3(s * (w / 2 - 0.005), y, 0), Vector3(0.009, h * 0.38, d - 0.02), "ba935f", "wood")
    for x in [-1, 1]:
        for z in [-1, 1]:
            k.box(p + Vector3(x * (w / 2 - 0.02), h / 2, z * (d / 2 - 0.02)), Vector3(0.022, h, 0.022), "8f6a40", "wood")


func shelf(k, trade: String, p: Vector3, slot: int) -> void:
    _in_bay = true
    var i := posmod(slot, 420)
    # Which colours and labels this bay starts with, unlike its neighbours'.
    var v := int(_r(i * 0.37 + 2.0) * 90.0)
    var all := Vector2(0.53, 0.36)
    var half := Vector2(0.255, 0.36)
    var a := p + Vector3(-0.133, 0, 0)
    var b := p + Vector3(0.133, 0, 0)
    match trade:
        "trek":
            match i % 10:
                0, 5:
                    fill(k, "boots", p, all, {"i": v, "deep": 1, "lack": 0.0, "loose_turn": 0.2})
                1:
                    fill(k, "fleece_fold", a, Vector2(0.3, 0.3), {"i": v, "high": 5, "deep": 1, "hues": [HUES.fleece_fold[v % 5]]})
                    fill(k, "beanie", b + Vector3(0.03, 0, 0), Vector2(0.2, 0.36), {"i": v, "size": 0.85, "deep": 2})
                2:
                    fill(k, "helmet", p, all, {"i": v, "deep": 1, "loose_turn": 0.5, "lack": 0.0, "loose": 0.05})
                3:
                    fill(k, "sack_down", p, all, {"i": v, "turn": 90, "high": 2, "deep": 1, "loose_turn": 0.12})
                4:
                    fill(k, "gas", p, all, {"i": v, "each": 2, "high": 3, "gap": 0.004})
                6:
                    fill(k, "flask", a, half, {"i": v, "gap": 0.014})
                    fill(k, "bottle_wide", b, half, {"i": v, "gap": 0.012})
                7:
                    fill(k, "mat_roll", p, all, {"i": v, "turn": 90, "high": 2, "deep": 1, "gap": 0.004, "loose": 0.0})
                8:
                    fill(k, "gear_box", a, half, {"i": v, "high": 2, "deep": 1, "wide": 1, "prints": [4, 0, 6]})
                    fill(k, "headlamp", b, half, {"i": v, "wide": 1, "deep": 2, "gap": 0.02, "loose_turn": 0.4})
                9:
                    fill(k, "gloves", a, half, {"i": v, "deep": 2, "size": 0.9})
                    fill(k, "goggles", b + Vector3(0.02, 0, 0), half, {"i": v, "deep": 2, "gap": 0.02, "loose_turn": 0.3})
        "oxygen":
            match i % 6:
                0, 3:
                    fill(k, "gear_box", p, all, {"i": v, "each": 3, "high": 2, "deep": 1, "prints": [2, 7], "size": 1.0})
                1:
                    fill(k, "regulator", p, all, {"i": v, "deep": 2, "gap": 0.012, "loose_turn": 0.3})
                2:
                    fill(k, "mask", p, all, {"i": v, "each": 2, "deep": 2, "gap": 0.02, "loose_turn": 0.35})
                4:
                    k.rod(p + Vector3(-0.27, 0.385, 0.03), p + Vector3(0.27, 0.385, 0.03), 0.016, STEEL, "metal")
                    for c in 5:
                        put(k, "hose", p + Vector3(-0.21 + c * 0.105, 0.38, 0.03), 58, c / 3 + v)
                5:
                    fill(k, "case_hard", p, all, {"i": v, "high": 2, "deep": 1, "lack": 0.3})
        "kirana":
            _grocery(k, p, i)
        "craft":
            match i % 9:
                0:
                    for c in 3:
                        put(k, "bowl_sing", p + Vector3(-0.18 + c * 0.18, 0, 0.05 - 0.05 * (c % 2)), 20.0 * c, i + c, [1.12, 0.92, 0.78][c])
                    fill(k, "bowl_plain", p + Vector3(0.06, 0, -0.13), Vector2(0.4, 0.1), {"high": 2, "deep": 1, "size": 0.8})
                1:
                    fill(k, "prayer_drum", p, all, {"deep": 2, "gap": 0.03, "loose_turn": 0.6})
                2:
                    fill(k, "buddha", a, half, {"deep": 2, "gap": 0.02, "loose_turn": 0.2})
                    fill(k, "butter_lamp", b, half, {"deep": 3, "gap": 0.02})
                3:
                    fill(k, "notebook", p, all, {"i": v, "tip": -90, "high": 6, "deep": 1, "loose_turn": 0.12})
                4:
                    for c in 2:
                        put(k, MASKS[(v + c) % 4], p + Vector3(-0.13 + 0.26 * c, 0.33, -0.12), 0, 0, 1.15)
                    fill(k, "khukuri", p + Vector3(0, 0, 0.1), Vector2(0.5, 0.16), {"deep": 2, "gap": 0.02})
                5:
                    fill(k, "flags", p, all, {"high": 5, "deep": 1, "loose_turn": 0.12})
                6:
                    fill(k, "incense", a, half, {"i": v, "gap": 0.01, "deep": 4})
                    fill(k, "coffee_bag", b, half, {"i": 3, "deep": 2, "prints": [2]})
                7:
                    fill(k, "bowl_plain", a, half, {"high": 3, "deep": 2, "size": 0.9})
                    put(k, "bowl_sing", b + Vector3(0, 0, 0.02), 15, i, 1.35)
                8:
                    fill(k, "buddha", p, all, {"deep": 1, "size": 1.35, "gap": 0.03, "loose_turn": 0.1})
        "momo":
            match i % 6:
                0:
                    fill(k, "plates", a + Vector3(0.02, 0, 0), Vector2(0.31, 0.34), {"high": 2, "deep": 1})
                    fill(k, "bowls", b + Vector3(0.06, 0, 0), Vector2(0.13, 0.34), {"high": 2, "deep": 2})
                1:
                    fill(k, "tumblers", a, half, {"gap": 0.012, "deep": 4})
                    fill(k, "bowls", b, half, {"high": 1, "deep": 3, "gap": 0.01})
                2:
                    fill(k, "bottle_oil", p, all, {"i": v, "each": 3, "gap": 0.008})
                3:
                    fill(k, "jar_label", p, all, {"i": v, "each": 3, "high": 2, "prints": [4, 0, 1], "hues": ["a5260f", "c97a1c", "6b3a1e"]})
                4:
                    fill(k, "carton", a, half, {"i": v, "each": 3, "prints": [0, 3, 6, 5], "high": 2})
                    fill(k, "tin", b, half, {"i": v, "high": 2, "each": 2})
                5:
                    fill(k, "plates", p, all, {"high": 3, "deep": 1, "wide": 1, "lack": 0.0})
                    fill(k, "noodles", b + Vector3(0.08, 0, 0), Vector2(0.13, 0.3), {"i": v, "deep": 4})
        "tea":
            match i % 6:
                0:
                    fill(k, "jar_big", p, all, {"i": v, "deep": 2, "gap": 0.02})
                1:
                    fill(k, "tumbler", p, all, {"gap": 0.012, "deep": 4, "high": 1})
                2:
                    fill(k, "biscuits", p, all, {"i": v, "high": 5, "deep": 3, "gap": 0.004})
                3:
                    fill(k, "coffee_bag", p, all, {"i": v, "each": 2, "prints": [2, 1, 2, 3], "deep": 3})
                4:
                    fill(k, "cup_dry", a, half, {"i": v, "gap": 0.012, "deep": 3})
                    fill(k, "carton", b, half, {"i": v, "each": 3, "prints": [4, 7], "high": 2})
                5:
                    fill(k, "tin", a, half, {"i": 2, "prints": [2], "high": 2})
                    fill(k, "jar_label", b, half, {"i": 2, "prints": [2, 5, 6], "hues": ["c98c1c", "2c170c", "eee6d4"], "high": 2})
        "textile":
            match i % 5:
                0:
                    fill(k, "bolt_flat", p, all, {"i": v, "deep": 1, "gap": 0.004, "lack": 0.05, "loose_turn": 0.03})
                1:
                    fill(k, "shawl_fold", p, Vector2(0.62, 0.3), {"i": v, "high": 7, "deep": 1, "wide": 1, "loose_turn": 0.08})
                    fill(k, "bolt_flat", p + Vector3(0.215, 0, 0), Vector2(0.14, 0.3), {"i": v + 3, "deep": 1})
                2:
                    _logs(k, "bolt_roll", p, i)
                3:
                    fill(k, "towel_fold", p, all, {"i": v, "high": 7, "deep": 1, "loose_turn": 0.06})
                4:
                    fill(k, "fleece_fold", p + Vector3(-0.1, 0, 0), Vector2(0.31, 0.3), {"i": v, "high": 5, "deep": 1, "hues": [CLOTH[v % 7]]})
                    fill(k, "shawl_fold", p + Vector3(0.17, 0, 0), Vector2(0.24, 0.32), {"i": v, "turn": 90, "high": 6, "deep": 1})
        "pharmacy":
            match i % 6:
                0, 3:
                    fill(k, "medicine_box", p, all, {"i": v, "high": 5, "gap": 0.003, "deep": 5, "loose_turn": 0.03})
                1:
                    fill(k, "syrup", p, all, {"i": v, "each": 3, "gap": 0.006})
                2:
                    fill(k, "ointment", a, half, {"i": v, "each": 2, "deep": 4})
                    fill(k, "pills", b, half, {"i": v, "each": 2, "deep": 4, "high": 2})
                4:
                    fill(k, "first_aid", a, half, {"high": 1, "deep": 2})
                    fill(k, "medicine_box", b, half, {"i": v, "high": 6, "deep": 4, "gap": 0.003, "loose_turn": 0.03})
                5:
                    fill(k, "tin", a, half, {"prints": [3, 2], "each": 1, "high": 2})
                    fill(k, "soap", b, half, {"i": v, "prints": [0, 5], "each": 1, "high": 4, "deep": 4})
        "mobile":
            match i % 5:
                0:
                    fill(k, "phone_box", p, all, {"i": v, "high": 2, "deep": 3, "gap": 0.004})
                1:
                    pegs(k, "card_case", p, 0.52, 0.4, {"i": v})
                    pegs(k, "card_case", p, 0.52, 0.2, {"i": v + 4})
                2:
                    fill(k, "phone", p + Vector3(0, 0, 0.05), Vector2(0.52, 0.2), {"i": v, "deep": 1, "gap": 0.03, "lack": 0.0})
                    fill(k, "phone_box", p + Vector3(0, 0, -0.13), Vector2(0.52, 0.06), {"i": v + 1, "high": 2, "deep": 1})
                3:
                    pegs(k, "card_cable", p, 0.52, 0.4, {"i": v})
                    pegs(k, "card_buds", p, 0.52, 0.2, {"i": v})
                4:
                    fill(k, "charger", p, all, {"i": v, "deep": 3, "gap": 0.01, "high": 1})
        "barber":
            match i % 5:
                0:
                    fill(k, "shampoo", p, all, {"i": v, "each": 2, "gap": 0.008})
                1:
                    fill(k, "towel_fold", p, all, {"i": v, "high": 7, "deep": 1, "hues": [HUES.towel_fold[v % 3]]})
                2:
                    fill(k, "spray", a, half, {"i": v, "each": 1, "gap": 0.01})
                    fill(k, "aftershave", b, half, {"i": v, "each": 1, "gap": 0.012, "deep": 4})
                3:
                    fill(k, "clippers", a, half, {"i": v, "deep": 1, "gap": 0.02, "loose_turn": 0.2})
                    put(k, "combs", b + Vector3(-0.05, 0, 0.05))
                    fill(k, "soap", b + Vector3(0.07, 0, 0), Vector2(0.1, 0.3), {"i": 1, "prints": [1, 0], "high": 5})
                4:
                    fill(k, "tin", a, half, {"prints": [3], "high": 2})
                    fill(k, "shampoo", b, half, {"i": v, "hues": ["3a7fbf", "f0ece2"], "gap": 0.008})
        "tailor":
            match i % 6:
                0, 3:
                    for h in 2:
                        riser(k, p + Vector3(0, 0, -0.06 - 0.09 * h), 0.52, 0.07 + 0.09 * h, 0.09)
                        fill(k, "thread", p + Vector3(0, 0.07 + 0.09 * h, -0.06 - 0.09 * h), Vector2(0.52, 0.08), {"i": v + h * 3, "gap": 0.009, "deep": 2})
                    fill(k, "thread", p + Vector3(0, 0, 0.08), Vector2(0.52, 0.16), {"i": v + 6, "gap": 0.009, "deep": 3})
                1:
                    fill(k, "cone", p, all, {"i": v, "gap": 0.016, "deep": 4})
                2:
                    fill(k, "bolt_flat", p, all, {"i": v, "deep": 1, "gap": 0.004, "prints": [5, 5, 3, 1, 8], "lack": 0.0, "loose_turn": 0.03,
                        "hues": ["6a737d", "3f5f8a", "8a7458", "a8adb2", "7a5048", "4a6272"]})
                4:
                    _logs(k, "bolt_roll", p, i)
                5:
                    put(k, "buttons", a + Vector3(0.02, 0, 0.05), 0, i)
                    fill(k, "cone", b + Vector3(0.03, 0, 0), Vector2(0.19, 0.34), {"i": v + 2, "gap": 0.02, "deep": 4})
        "butcher":
            match i % 6:
                0:
                    fill(k, "eggs", a + Vector3(0.01, 0, 0), Vector2(0.29, 0.26), {"high": 4, "deep": 1, "lack": 0.0, "loose_turn": 0.04})
                    fill(k, "poly_bag", b + Vector3(0.03, 0, 0), Vector2(0.2, 0.34), {"i": v, "deep": 3})
                1:
                    fill(k, "carton", p, all, {"i": v, "each": 3, "prints": [5, 0, 6, 1], "high": 2, "deep": 4})
                2:
                    fill(k, "bottle_oil", p, all, {"i": 0, "each": 4, "gap": 0.008})
                3:
                    fill(k, "tray_steel", p + Vector3(-0.03, 0, 0), Vector2(0.44, 0.32), {"high": 7, "deep": 1, "lack": 0.0, "loose_turn": 0.05})
                4:
                    fill(k, "jar_label", a, half, {"prints": [4, 1], "hues": ["a5260f", "6b3a1e"], "high": 2, "each": 1})
                    fill(k, "tin", b, half, {"prints": [0], "high": 2})
                5:
                    fill(k, "bowls", a, half, {"high": 2, "deep": 2, "gap": 0.01})
                    fill(k, "poly_bag", b, half, {"i": v, "deep": 3, "hues": ["efe3c6", "d9752e", "e6b34a"]})
        "produce":
            match i % 9:
                4:
                    fill(k, "poly_bag", p, all, {"i": v, "each": 2, "deep": 2})
                8:
                    fill(k, "eggs", a + Vector3(0.01, 0, 0), Vector2(0.29, 0.26), {"high": 3, "deep": 1, "lack": 0.0})
                    fill(k, "poly_bag", b + Vector3(0.03, 0, 0), Vector2(0.21, 0.34), {"i": v, "deep": 2})
                _:
                    slats(k, p, 0.5, 0.14, 0.35)
                    k.heap(GREENS[(i * 4 + v / 9) % 19], p + Vector3.UP * 0.012, Vector2(0.475, 0.325), 0.2)
        "mithai":
            match i % 6:
                0, 3:
                    fill(k, "sweet_box", p, all, {"i": v, "each": 1, "high": 5, "deep": 2, "lack": 0.3, "gap": 0.01})
                1:
                    _sweets(k, a + Vector3(-0.01, 0, 0.02), i)
                    fill(k, "sweet_box", b + Vector3(0.05, 0, 0), Vector2(0.16, 0.3), {"i": v, "turn": 90, "high": 4, "deep": 1})
                2, 5:
                    fill(k, "jar_big", p, all, {"i": v, "deep": 2, "gap": 0.02})
                4:
                    fill(k, "tin", a, half, {"prints": [0], "high": 2})
                    _sweets(k, b, i)
        "books":
            _books(k, p, i)
        "cafe":
            match i % 6:
                0:
                    fill(k, "coffee_bag", p, all, {"i": v, "each": 2, "prints": [0, 1], "deep": 3})
                1, 4:
                    fill(k, "cup_dry", p, all, {"i": v, "gap": 0.014, "deep": 3, "hues": ["efeae0", "efeae0", "8a3a2a"] if i % 2 else ["3a6a72", "e0d2b4"]})
                2:
                    fill(k, "jar_big", p, all, {"i": v, "deep": 2, "gap": 0.02, "hues": ["3a2115", "4b2d1a", "2c170c"]})
                3:
                    fill(k, "tumbler", a, half, {"gap": 0.012, "deep": 4})
                    fill(k, "coffee_bag", b, half, {"i": 0, "prints": [1, 2], "deep": 3})
                5:
                    fill(k, "book", a, Vector2(0.2, 0.2), {"i": v, "gap": 0.001, "deep": 1, "loose": 0.0, "lack": 0.0})
                    fill(k, "cup_dry", b, half, {"i": v, "gap": 0.014, "deep": 3})
    _in_bay = false


func _grocery(k, p: Vector3, i: int) -> void:
    var v := int(_r(i * 0.37 + 2.0) * 90.0)
    var all := Vector2(0.55, 0.36)
    var half := Vector2(0.27, 0.36)
    var a := p + Vector3(-0.138, 0, 0)
    var b := p + Vector3(0.138, 0, 0)
    match i % 11:
        0:
            fill(k, "noodles", p, all, {"i": v, "each": 2, "deep": 5, "high": 2, "gap": 0.004})
        1:
            fill(k, "jar_label", p, all, {"i": v, "each": 2, "high": 3})
        2:
            fill(k, "biscuits", p, all, {"i": v, "high": 6, "deep": 3, "gap": 0.004})
        3:
            fill(k, "bottle_drink", p, all, {"i": v, "each": 2, "gap": 0.006})
        4:
            fill(k, "carton", p, all, {"i": v, "each": 2, "high": 3, "deep": 4, "gap": 0.003})
        5:
            fill(k, "jar_big", p, all, {"i": v, "deep": 2, "gap": 0.02})
        6:
            fill(k, "tin", p, all, {"i": v, "each": 2, "high": 3})
        7:
            fill(k, "soap", a, half, {"i": v, "high": 5, "deep": 4, "gap": 0.003})
            fill(k, "shampoo", b, half, {"i": v, "gap": 0.006})
        8:
            fill(k, "bottle_oil", p, all, {"i": v, "each": 3})
        9:
            fill(k, "poly_bag", p, all, {"i": v, "each": 1, "deep": 3})
        10:
            fill(k, "coffee_bag", a, half, {"i": v, "each": 1})
            fill(k, "biscuits", b, half, {"i": v, "high": 6, "gap": 0.004})


# Round bolts lie in a pyramid, one roll in the hollow of two.
func _logs(k, good: String, p: Vector3, i: int) -> void:
    var own: AABB = k.bounds(good)
    var r := own.size.y / 2
    var n := 0
    for row in 3:
        for c in 3 - row:
            var z := 0.12 - r * 0.02 - (c + row * 0.5) * r * 2.02
            put(k, good, p + Vector3((_r(i + n) - 0.5) * 0.03, row * r * 1.74 - own.position.y, z) - Vector3(own.get_center().x, 0, own.get_center().z), 0, i + n)
            n += 1


func _sweets(k, p: Vector3, i: int) -> void:
    var kinds := ["laddu", "barfi", "jalebi", "peda", "rasgulla", "samosa"]
    k.thing("tray_" + kinds[posmod(i, 6)], p, Vector3(0, (_r(i) - 0.5) * 0.06, 0))


# Spines of every height and thickness, leaning where the row has a gap, and now and then a stack laid flat.
func _books(k, p: Vector3, i: int) -> void:
    if i % 7 == 5:
        fill(k, "map_folded", p, Vector2(0.53, 0.34), {"i": i, "each": 1, "deep": 5, "gap": 0.008, "lack": 0.2})
        return
    if i % 7 == 3:
        # New titles, covers out.
        for c in 3:
            var n := i + c
            k.thing("book", p + Vector3(-0.175 + c * 0.175, 0.003, 0.11), COVER, PRINTS.book[n % 16], "ffffff", 1.0, 1.05)
            fill(k, "book_thick", p + Vector3(-0.175 + c * 0.175, 0, -0.1), Vector2(0.16, 0.12), {"i": n, "deep": 1, "gap": 0.001, "loose": 0.0, "lack": 0.0, "loose_turn": 0.0})
        return
    var x := -0.262
    var n := i * 5
    var end := 0.262 if i % 4 else 0.08
    while x < end - 0.05:
        n += 1
        var thick := _r(n) > 0.72
        var good := "book_thick" if thick else "book"
        var own: AABB = k.bounds(good)
        var size := 0.88 + 0.26 * _r(n + 0.5) if not thick else 0.9 + 0.2 * _r(n + 0.5)
        var w := own.size.x * size + 0.0012
        k.thing(good, p + Vector3(x + w / 2 - own.get_center().x * size, 0, 0.1 - own.size.z * size / 2 - 0.02 * _r(n + 0.2)),
            Vector3.ZERO, int(_r(n + 0.7) * 28.0), "ffffff", 0.95, size)
        x += w
    if i % 4 == 0:
        # The last one leans; a few more lie flat in the gap.
        var lean := 0.24
        k.thing("book", p + Vector3(x + 0.036, 0.0035, 0.02), Vector3(0, 0, lean), int(_r(n) * 28.0))
        _pile(k, p + Vector3(0.19, 0, 0.01), i, 5)


# Books laid flat on one another, spines to the shopper.
func _pile(k, p: Vector3, i: int, many: int) -> void:
    var y := 0.0
    for j in many:
        var good := "book_thick" if _r(i + j * 3.0) > 0.55 else "book"
        var own: AABB = k.bounds(good)
        k.thing(good, p + Vector3(own.size.y * 0.5, y + own.size.x * 0.5 + own.get_center().x, (_r(i + j) - 0.5) * 0.02),
            Vector3(0, (_r(i * 3 + j) - 0.5) * 0.16, PI / 2), int(_r(i + j * 1.7) * 28.0))
        y += own.size.x + 0.0006


func rack(k, p: Vector3, h: float, base := 0.52, wide := 1.43) -> void:
    for s in [-1, 1]:
        k.rod(p + Vector3(s * (wide / 2 - 0.02), 0.02, 0), p + Vector3(s * (wide / 2 - 0.02), h, 0), 0.028, INK, "metal")
        k.box(p + Vector3(s * (wide / 2 - 0.02), 0.014, 0), Vector3(0.05, 0.028, base), INK, "metal")
        k.oval(p + Vector3(s * wide / 2, h, 0), Vector3.ONE * 0.036, INK, "metal")
    k.rod(p + Vector3(-wide / 2, h, 0), p + Vector3(wide / 2, h, 0), 0.026, STEEL, "metal")


# Side by side on a rail, each a little askew.
func rail(k, good: String, p: Vector3, width: float, count: int, yaw: float, i: int) -> void:
    for j in count:
        put(k, good, p + Vector3((j - (count - 1) * 0.5) * width / maxf(1.0, count - 1), 0, 0), yaw + (_r(i + j * 2.0) - 0.5) * 9.0, i + j)


func feature(k, trade: String, p: Vector3, variant: int) -> void:
    var i := posmod(variant, 3)
    var a := p + Vector3(-0.45, 0, 0)
    var b := p + Vector3(0.45, 0, 0)
    price(k, p + Vector3(0.66, 0, 0.29), i * 3 + trade.length(), -8)
    match trade:
        "trek":
            if i == 0:
                rack(k, p, 1.2)
                rail(k, "jacket", p + Vector3(0.1, 1.19, 0), 1.0, 6, 90, 1)
                put(k, "jacket", p + Vector3(-0.32, 1.19, 0.1), 12, 0)
                fill(k, "boots", p, Vector2(1.36, 0.36), {"deep": 1, "loose": 0.02, "lack": 0.0, "loose_turn": 0.3})
            elif i == 1:
                rack(k, p + Vector3(0, 0, -0.1), 1.2, 0.36)
                k.rod(p + Vector3(-0.69, 0.66, -0.1), p + Vector3(0.69, 0.66, -0.1), 0.02, STEEL, "metal")
                for j in 4:
                    put(k, "rope", p + Vector3(-0.55 + j * 0.24, 1.19, -0.08), 0, j)
                for j in 4:
                    put(k, "carabiners", p + Vector3(0.36 + j * 0.095, 1.18, -0.08), 0, j)
                for j in 5:
                    k.thing("ice_axe", p + Vector3(-0.52 + j * 0.19, 0.67 - k.bounds("ice_axe").end.y, -0.075), Vector3(0, 0.1, 0), 0, HUES.ice_axe[j % 3])
                for j in 2:
                    put(k, "carabiners", p + Vector3(0.44 + j * 0.13, 0.65, -0.08), 0, j)
                fill(k, "crampons", a + Vector3(0.06, 0, 0.13), Vector2(0.44, 0.34), {"deep": 1, "gap": 0.02, "loose_turn": 0.2, "lack": 0.0})
                fill(k, "helmet", b + Vector3(-0.17, 0, 0.12), Vector2(0.5, 0.3), {"i": 1, "deep": 1, "gap": 0.02, "loose_turn": 0.4, "lack": 0.0})
            else:
                for j in 3:
                    put(k, "backpack", p + Vector3(-0.5 + j * 0.49, 0, -0.04), 8.0 - 8.0 * j, j)
                fill(k, "sunglasses", p + Vector3(-0.03, 0, 0.24), Vector2(1.2, 0.14), {"deep": 1, "gap": 0.05, "loose_turn": 0.4, "loose": 0.1})
        "oxygen":
            if i == 0:
                for j in 11:
                    var row := j / 6
                    k.thing("cylinder", p + Vector3(-0.55 + (j % 6) * 0.2 + 0.1 * row, 0.012, 0.12 - 0.19 * row), Vector3(0, _r(j) * 0.5 - 0.25, 0), 0,
                        HUES.cylinder[[0, 0, 0, 0, 2, 2, 0, 0, 1, 1, 2][j]], 1.0 - 0.15 * row)
                for h in [0.06, 0.33]:
                    for s in [-1, 1]:
                        k.rod(p + Vector3(-0.7, h, s * 0.21), p + Vector3(0.7, h, s * 0.21), 0.018, "3e5863", "metal")
                        k.rod(p + Vector3(0.7 * s, h, -0.21), p + Vector3(0.7 * s, h, 0.21), 0.018, "3e5863", "metal")
                for x in [-0.7, 0.7]:
                    for z in [-0.21, 0.21]:
                        k.rod(p + Vector3(x, 0, z), p + Vector3(x, 0.35, z), 0.022, "3e5863", "metal")
                k.box(p + Vector3.UP * 0.006, Vector3(1.4, 0.012, 0.44), INK, "rubber")
            elif i == 1:
                rack(k, p + Vector3(0, 0, -0.14), 0.86, 0.3)
                rail(k, "hose", p + Vector3(-0.2, 0.85, -0.13), 0.9, 8, 60, 0)
                rail(k, "hose", p + Vector3(0.5, 0.85, -0.13), 0.3, 3, 60, 1)
                fill(k, "mask", p + Vector3(-0.22, 0, 0.12), Vector2(0.95, 0.34), {"deep": 1, "each": 2, "gap": 0.03, "loose_turn": 0.4, "lack": 0.0})
                fill(k, "regulator", b + Vector3(0.02, 0, 0.12), Vector2(0.4, 0.34), {"deep": 2, "gap": 0.03, "loose_turn": 0.5})
                fill(k, "gear_box", p + Vector3(0, 0, -0.17), Vector2(1.3, 0.2), {"deep": 1, "prints": [2, 7], "each": 3, "lack": 0.0})
            else:
                fill(k, "case_hard", a, Vector2(0.45, 0.4), {"i": 0, "high": 2, "deep": 1, "lack": 0.0})
                put(k, "case_hard", p + Vector3(0.05, 0, 0), 6, 1)
                fill(k, "mask", p + Vector3(0.05, 0.172, 0), Vector2(0.4, 0.2), {"deep": 1, "gap": 0.02, "lack": 0.0, "loose_turn": 0.4})
                for j in 4:
                    put(k, "cylinder", b + Vector3(-0.06 + (j % 2) * 0.17, 0, 0.09 - 0.18 * (j / 2)), j * 40, 0)
        "kirana":
            if i == 0:
                for j in 3:
                    var q := p + Vector3(-0.49 + j * 0.49, 0, 0.02 * (j % 2))
                    k.thing("sack_jute", q, Vector3(0, j * 1.1, 0), 0, HUES.sack_jute[j])
                    k.thing("scoop", q + Vector3(0.03, k.bounds("sack_jute").end.y - 0.055, 0.02), Vector3(0.35, 0.6 + j, 0))
                    price(k, q + Vector3(-0.06, k.bounds("sack_jute").end.y - 0.06, -0.08), j * 2 + 1, 10)
            elif i == 1:
                put(k, "scale", p + Vector3(-0.02, 0, 0.02), 0, 0)
                put(k, "sack_rice", a + Vector3(-0.03, 0, -0.03), 8, 0)
                fill(k, "jar_big", b + Vector3(-0.02, 0, -0.08), Vector2(0.48, 0.4), {"i": 0, "deep": 2, "gap": 0.02, "lack": 0.0})
                fill(k, "eggs", b + Vector3(0, 0, 0.2), Vector2(0.3, 0.22), {"high": 2, "deep": 1, "lack": 0.0})
            else:
                rack(k, p + Vector3(0, 0, -0.17), 1.12, 0.24)
                for j in 17:
                    put(k, "sachets", p + Vector3(-0.64 + j * 0.08, 1.108 - 0.012 * (j % 2), -0.155 + 0.012 * (j % 2)), 0, j / 2)
                for j in 3:
                    var q := p + Vector3(-0.48 + j * 0.48, 0, 0.09)
                    crate(k, q, 0.43, 0.11, 0.34)
                    fill(k, ["noodles", "biscuits", "noodles"][j], q + Vector3.UP * 0.007, Vector2(0.41, 0.32),
                        {"i": j * 3, "each": 3, "deep": 7, "gap": 0.003, "high": 1 if j != 1 else 3, "lack": 0.25})
        "craft":
            if i == 0:
                put(k, "bowl_sing", a + Vector3(-0.03, 0, -0.02), 10, 0, 2.1)
                put(k, "bowl_sing", p + Vector3(-0.1, 0, 0.13), 40, 1, 1.25)
                put(k, "bowl_sing", p + Vector3(0.12, 0, 0.17), 75, 2, 0.95)
                riser(k, p + Vector3(0.36, 0, -0.14), 0.68, 0.1, 0.26)
                fill(k, "prayer_drum", p + Vector3(0.36, 0.1, -0.14), Vector2(0.64, 0.12), {"deep": 1, "gap": 0.03, "lack": 0.0, "size": 1.25})
                fill(k, "buddha", b + Vector3(0.03, 0, 0.12), Vector2(0.42, 0.2), {"deep": 1, "gap": 0.03, "lack": 0.0})
                put(k, "buddha", p + Vector3(-0.1, 0, -0.16), 5, 0, 1.6)
            elif i == 1:
                rack(k, p + Vector3(0, 0, -0.15), 0.8, 0.3)
                for j in 5:
                    k.rod(p + Vector3(-0.52 + j * 0.26, 0.795, -0.13), p + Vector3(-0.52 + j * 0.26, 0.70, -0.105), 0.003, WALNUT, "fabric")
                    put(k, MASKS[j % 4], p + Vector3(-0.52 + j * 0.26, 0.70, -0.12), 180.0 * (j % 2), 0, 1.2)
                fill(k, "khukuri", a + Vector3(0.1, 0, 0.14), Vector2(0.45, 0.3), {"deep": 3, "gap": 0.03, "lack": 0.0})
                fill(k, "flags", b + Vector3(-0.12, 0, 0.13), Vector2(0.5, 0.28), {"high": 4, "deep": 1, "loose_turn": 0.2})
                fill(k, "butter_lamp", p + Vector3(0, 0, -0.2), Vector2(1.2, 0.16), {"deep": 2, "gap": 0.03, "loose": 0.02})
            else:
                fill(k, "notebook", a, Vector2(0.46, 0.42), {"tip": -90, "high": 7, "deep": 2, "gap": 0.012, "loose_turn": 0.12})
                fill(k, "incense", p + Vector3(0.0, 0, 0), Vector2(0.36, 0.4), {"deep": 6, "gap": 0.014})
                fill(k, "bowl_plain", b, Vector2(0.45, 0.45), {"high": 3, "deep": 3, "gap": 0.014})
        "momo":
            if i == 1:
                fill(k, "plates", a, Vector2(0.34, 0.6), {"high": 3, "deep": 1, "lack": 0.0})
                fill(k, "bowls", p + Vector3(-0.06, 0, 0), Vector2(0.38, 0.5), {"high": 2, "deep": 3, "gap": 0.014})
                fill(k, "tumblers", b + Vector3(-0.09, 0, -0.06), Vector2(0.3, 0.36), {"deep": 4, "gap": 0.014})
                fill(k, "cutlery", b + Vector3(0.18, 0, 0), Vector2(0.13, 0.45), {"deep": 2, "gap": 0.06, "lack": 0.0})
                fill(k, "bottle_oil", b + Vector3(-0.09, 0, 0.23), Vector2(0.3, 0.08), {"i": 1, "deep": 1, "gap": 0.02, "each": 2, "lack": 0.0})
            else:
                put(k, "steamer", a + Vector3(0.0, 0, -0.03), 12, 0, 1.15)
                put(k, "steamer", a + Vector3(0.0, k.bounds("steamer").end.y * 1.15 * 0.55, -0.03), 0, 0, 1.15)
                fill(k, "momo_plate", p + Vector3(0.18, 0, 0.02), Vector2(0.75, 0.5), {"deep": 2, "gap": 0.02, "lack": 0.0, "loose_turn": 0.6})
                fill(k, "jar_label", b + Vector3(0.18, 0, 0), Vector2(0.1, 0.4), {"prints": [4], "hues": ["a5260f"], "deep": 4, "gap": 0.02})
        "tea":
            if i == 1:
                fill(k, "jar_big", p + Vector3(0, 0, -0.17), Vector2(1.36, 0.16), {"deep": 1, "gap": 0.03, "lack": 0.0})
                fill(k, "tumbler", a + Vector3(0.06, 0, 0.12), Vector2(0.44, 0.34), {"deep": 4, "gap": 0.018})
                _sweets(k, p + Vector3(0.15, 0, 0.13), 5)
                fill(k, "biscuits", b + Vector3(0.1, 0, 0.12), Vector2(0.38, 0.3), {"i": 2, "high": 4, "deep": 3})
            else:
                k.tube(a + Vector3(0.0, 0.03, -0.02), Vector3(0.3, 0.06, 0.3), INK, "metal")
                put(k, "kettle", a + Vector3(0.0, 0.06, -0.02), 25, 0, 1.15)
                put(k, "tray_steel", p + Vector3(0.05, 0, 0.1), 0)
                fill(k, "tea_glass", p + Vector3(0.05, 0.008, 0.1), Vector2(0.34, 0.24), {"deep": 3, "gap": 0.02, "lack": 0.0})
                fill(k, "jar_big", b + Vector3(-0.05, 0, -0.16), Vector2(0.56, 0.16), {"i": 1, "deep": 1, "gap": 0.02, "lack": 0.0})
                fill(k, "biscuits", b + Vector3(0.05, 0, 0.12), Vector2(0.4, 0.22), {"i": 1, "high": 3, "deep": 3})
        "textile":
            if i == 0:
                rack(k, p, 1.16)
                rail(k, "shawl_hang", p + Vector3(0, 1.15, 0), 1.16, 8, 42, 0)
                fill(k, "shawl_fold", p + Vector3(0, 0, 0.16), Vector2(1.3, 0.26), {"high": 4, "deep": 1, "lack": 0.0})
            elif i == 1:
                fill(k, "shawl_fold", p, Vector2(1.36, 0.54), {"high": 6, "deep": 2, "gap": 0.02, "lack": 0.4})
            else:
                fill(k, "bolt_flat", p + Vector3(0, 0, -0.14), Vector2(1.36, 0.25), {"deep": 1, "gap": 0.006, "lack": 0.05, "loose_turn": 0.05})
                fill(k, "bolt_roll", p + Vector3(0, 0, 0.16), Vector2(1.4, 0.26), {"deep": 2, "gap": 0.004, "lack": 0.0})
        "pharmacy":
            if i == 0:
                put(k, "scale", p + Vector3(0.02, 0, 0), 0, 2)
                fill(k, "medicine_box", a, Vector2(0.5, 0.5), {"high": 6, "deep": 4, "gap": 0.004, "loose_turn": 0.05})
                fill(k, "syrup", b + Vector3(0, 0, 0.1), Vector2(0.44, 0.24), {"each": 2, "gap": 0.012})
                fill(k, "first_aid", b + Vector3(0, 0, -0.17), Vector2(0.52, 0.12), {"deep": 1, "lack": 0.0})
            else:
                _steps(k, trade, p, i)
        "mobile":
            if i == 0:
                k.box(p + Vector3.UP * 0.06, Vector3(1.38, 0.12, 0.5), INK, "rubber")
                k.box(p + Vector3.UP * 0.124, Vector3(1.4, 0.008, 0.52), "dfe3e4", "ceramic")
                fill(k, "phone", p + Vector3(0, 0.128, 0.12), Vector2(1.3, 0.14), {"deep": 1, "gap": 0.07, "loose": 0.05, "lack": 0.0})
                fill(k, "phone_box", p + Vector3(0, 0.128, -0.14), Vector2(1.3, 0.14), {"i": 1, "high": 2, "deep": 2, "each": 3, "gap": 0.006, "lack": 0.3})
            elif i == 1:
                rack(k, p + Vector3(0, 0, -0.1), 0.78, 0.4)
                k.box(p + Vector3(0, 0.42, -0.125), Vector3(1.36, 0.68, 0.014), "a98457", "wood")
                for row in 3:
                    pegs(k, ["card_case", "card_buds", "card_cable"][row], p + Vector3(0, 0, 0.072), 1.32, 0.735 - row * 0.21, {"i": row * 3, "deep": 0.1})
                fill(k, "charger", p + Vector3(0, 0, 0.2), Vector2(1.3, 0.14), {"deep": 2, "gap": 0.02})
            else:
                _steps(k, trade, p, i)
        "barber":
            if i == 0:
                k.box(p + Vector3(0, 0.53, -0.24), Vector3(0.75, 1.06, 0.05), WALNUT, "wood")
                k.box(p + Vector3(0, 0.55, -0.212), Vector3(0.68, 0.92, 0.012), "9badaf", "metal")
                fill(k, "shampoo", a + Vector3(-0.02, 0, -0.05), Vector2(0.42, 0.34), {"gap": 0.014, "each": 1})
                fill(k, "towel_fold", b + Vector3(0.05, 0, 0), Vector2(0.28, 0.4), {"high": 6, "deep": 2, "hues": ["f0ece2"]})
                put(k, "razor", p + Vector3(-0.1, 0, 0.1), 15)
                put(k, "clippers", p + Vector3(0.12, 0, 0.12), -20, 0)
                fill(k, "aftershave", p + Vector3(0, 0, -0.1), Vector2(0.4, 0.05), {"deep": 1, "gap": 0.03, "lack": 0.0})
            else:
                _steps(k, trade, p, i)
        "tailor":
            if i == 0:
                put(k, "sewing", p + Vector3(-0.02, 0, 0), 0, 0)
                fill(k, "shawl_fold", a + Vector3(-0.03, 0, 0), Vector2(0.32, 0.4), {"high": 5, "deep": 1, "prints": [5, 3, 1, 8], "hues": ["3f5f8a", "a8adb2", "8a7458"]})
                fill(k, "thread", b + Vector3(-0.02, 0, 0.12), Vector2(0.4, 0.24), {"deep": 5, "gap": 0.014})
                put(k, "scissors", p + Vector3(-0.2, 0, 0.24), 60)
                fill(k, "cone", b + Vector3(0, 0, -0.14), Vector2(0.44, 0.2), {"deep": 2, "gap": 0.02})
            elif i == 1:
                fill(k, "bolt_flat", p + Vector3(0, 0, -0.13), Vector2(1.36, 0.25), {"i": 2, "deep": 1, "gap": 0.006, "loose_turn": 0.05})
                fill(k, "cone", a + Vector3(0, 0, 0.17), Vector2(0.44, 0.2), {"deep": 2, "gap": 0.02})
                put(k, "iron", p + Vector3(0.06, 0, 0.14), 70, 0)
                put(k, "buttons", b + Vector3(0.02, 0, 0.17), 0)
            else:
                fill(k, "shawl_fold", p + Vector3(0, 0, -0.12), Vector2(1.36, 0.26), {"i": 3, "high": 6, "deep": 1, "prints": [5, 3, 1, 8], "lack": 0.4})
                put(k, "tape", a + Vector3(0.05, 0, 0.17), 10)
                put(k, "scissors", p + Vector3(0.02, 0, 0.16), 70)
                fill(k, "thread", b + Vector3(-0.05, 0, 0.17), Vector2(0.5, 0.12), {"deep": 3, "gap": 0.014})
        "butcher":
            if i == 0:
                put(k, "scale", a + Vector3(0, 0, 0), 0, 1)
                put(k, "block_wood", b + Vector3(-0.02, 0, 0), 0)
                k.thing("cleaver", b + Vector3(-0.04, k.bounds("block_wood").end.y, 0.05), Vector3(0, 0.5, 0))
                fill(k, "chicken", p + Vector3(0.01, 0, 0.02), Vector2(0.26, 0.34), {"deep": 1, "lack": 0.0})
            elif i == 1:
                for j in 3:
                    put(k, ["cuts", "chicken", "cuts"][j], p + Vector3(-0.47 + j * 0.47, 0, 0.08), 4.0 * j, j)
                fill(k, "eggs", p + Vector3(0, 0, -0.17), Vector2(1.3, 0.24), {"high": 3, "deep": 1, "lack": 0.3, "gap": 0.03})
            else:
                rack(k, p, 1.0)
                for j in 5:
                    var hung: String = ["leg", "ribs", "sausages", "leg", "ribs"][j]
                    put(k, hung, p + Vector3(-0.52 + j * 0.26, 0.985, 0), 10 * (j % 3 - 1), j)
                fill(k, "tray_steel", p, Vector2(1.36, 0.34), {"deep": 1, "lack": 0.0})
        "produce":
            for j in 3:
                var q := p + Vector3(-0.485 + j * 0.485, 0, 0)
                if (i + j) % 3 == 2:
                    put(k, "nanglo", q, j * 30)
                    k.heap(ROUND[(i + j) % 6], q + Vector3.UP * 0.008, Vector2(0.43, 0.43), 0.16, true)
                else:
                    slats(k, q, 0.46, 0.13, 0.54)
                    k.heap(GREENS[(i * 5 + j * 3) % 19], q + Vector3.UP * 0.012, Vector2(0.435, 0.515), 0.18)
        "mithai":
            for j in 8:
                _sweets(k, p + Vector3(-0.51 + (j % 4) * 0.34, 0.002, 0.14 - 0.28 * (j / 4)), j * (1 if i else 5) + i)
        "books":
            if i == 2:
                fill(k, "map_folded", p + Vector3(0, 0, 0.12), Vector2(1.3, 0.2), {"each": 2, "deep": 5, "gap": 0.02, "lack": 0.2})
                for j in 4:
                    _pile(k, p + Vector3(-0.5 + j * 0.34, 0, -0.16), 40 + j * 7, 6 - j % 3)
            else:
                for j in 6:
                    var q := p + Vector3(-0.55 + j * 0.22, 0, 0.16)
                    var title: int = PRINTS.book[(j + i * 6) % 16]
                    for n in 4 + (j * 3 + i) % 4:
                        k.thing("book", q + Vector3((_r(n + j) - 0.5) * 0.006, 0.016 + n * 0.031, 0.1),
                            (Basis(Vector3.UP, -PI / 2 + (_r(n * 3 + j) - 0.5) * 0.1) * Basis(Vector3.BACK, PI / 2)).get_euler(), title)
                for j in 5:
                    # Covers out, propped against the pile behind them.
                    k.thing("book", p + Vector3(-0.45 + j * 0.24, 0.003, -0.06), COVER, PRINTS.book[(j * 3 + i + 2) % 16], "ffffff", 1.0, 1.15)
                    _pile(k, p + Vector3(-0.52 + j * 0.24, 0, -0.23), 11 + j * 5 + i, 4)
        "cafe":
            if i == 0:
                put(k, "espresso", p + Vector3(0.02, 0, -0.04), 0, 0)
                fill(k, "cup_dry", b + Vector3(0.09, 0, 0), Vector2(0.24, 0.5), {"deep": 4, "gap": 0.02, "hues": ["efeae0"]})
                fill(k, "coffee_bag", a + Vector3(-0.1, 0, 0), Vector2(0.24, 0.4), {"deep": 4, "gap": 0.01, "each": 1})
            elif i == 1:
                for j in 3:
                    put(k, ["tray_croissant", "tray_cake", "tray_croissant"][j], p + Vector3(-0.44 + j * 0.44, 0.002, 0.12), 0)
                fill(k, "coffee_bag", p + Vector3(0, 0, -0.17), Vector2(1.3, 0.2), {"deep": 2, "each": 3, "gap": 0.01})
            else:
                fill(k, "jar_big", p + Vector3(0, 0, -0.17), Vector2(1.3, 0.16), {"deep": 1, "gap": 0.03, "hues": ["3a2115", "4b2d1a", "8a6335"], "lack": 0.0})
                fill(k, "cup_dry", p + Vector3(-0.2, 0, 0.12), Vector2(0.9, 0.32), {"deep": 2, "gap": 0.03})
                put(k, "tray_cake", b + Vector3(0.05, 0.002, 0.13), 0)


# Three stepped risers, with the shelf goods of the trade on them.
func _steps(k, trade: String, p: Vector3, i: int) -> void:
    for j in 3:
        var q := p + Vector3((j - 1) * 0.486, 0, 0)
        var h := 0.05 + (2 - j) * 0.07
        riser(k, q, 0.483, h, 0.44)
        shelf(k, trade, q + Vector3.UP * h, i * 2 + j)

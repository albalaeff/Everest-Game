extends Node3D
## What lies on a table in front of a shop round the Boudhanath Stupa (Shrine/Square.cs), and hangs from the bar over some
## of them. x runs along the table, y up from the paving and z out to the square. The tables are Court.glb's.
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const FAR := 160.
const NEAR := 14.
# How high the bar runs, and how far back.
const BAR := 1.98
const BEHIND := -.36
# Which table each kind of goods is set out on, and the steps of those tables: how high, their middles and how deep.
const ON := {"bowls": "Stall", "crafts": "Stall", "beads": "Stall", "masks": "Stall", "shawls": "Trestle", "paper": "Trestle", "lamps": "Trestle"}
const LOW := {"Stall": Vector3(.70, .19, .42), "Trestle": Vector3(.76, 0., .74)}
const HIGH := Vector3(.88, -.25, .38)

var k: RefCounted
var s := Stock.new()


func build(kind: String, first: int) -> void:
    k = Kit.new(self, FAR, NEAR)
    s.against_wall = false
    match kind:
        "bowls":
            _bowls(first)
        "crafts":
            _crafts(first)
        "beads":
            _beads(first)
        "masks":
            _masks(first)
        "shawls":
            _shawls(first)
        "paper":
            _paper(first)
        "lamps":
            _lamps(first)
    k.flush()
    # In the open a thing without a shadow floats. From where they are blocks nobody sees it.
    for batch in get_children():
        if batch is MultiMeshInstance3D and batch.visibility_range_begin == 0.:
            batch.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON


func _at(step: Vector3, x: float, z := 0.) -> Vector3:
    return Vector3(x, step.x, step.y + z)


func _bar(high := BAR) -> void:
    for e in [-1, 1]:
        k.rod(Vector3(e*.94, .72, BEHIND), Vector3(e*.94, high + .05, BEHIND), .032, "8a6a44", "wood")
    k.rod(Vector3(-.99, high, BEHIND + .018), Vector3(.99, high, BEHIND + .018), .026, "9a7a50", "wood")


func _hung(good: String, x: float, i: int, high := BAR, size := 1., yaw := 0.) -> void:
    s.put(k, good, Vector3(x, high - .012, BEHIND + .03), yaw + (s._r(i*1.7) - .5)*14., i, size)


# Every bowl was beaten out by itself. The great ones stand at the back.
func _bowls(first: int) -> void:
    var x := -.9
    var i := first
    while x < .8:
        var size: float = .78 + .5*s._r(i*2.3)
        s.put(k, "bowl_sing", _at(LOW.Stall, x + .08*size, .07 + .05*sin(i*2.1)), i*47., i, size)
        x += .2*size + .035
        i += 1
    s.fill(k, "bell", _at(LOW.Stall, -.42, -.13), Vector2(.7, .13), {"deep": 1, "gap": .05, "lack": .0, "loose_turn": .5})
    s.fill(k, "bowl_plain", _at(LOW.Stall, .42, -.12), Vector2(.62, .16), {"deep": 1, "high": 3, "gap": .02, "size": .92, "i": first})
    x = -.88
    for j in 4:
        var size: float = [2.1, 1.5, 1.75, 1.35][(j + first) % 4]
        s.put(k, "bowl_sing", _at(HIGH, x + .085*size), j*70. + first, first + j, size)
        x += .175*size + .04
    s.fill(k, "prayer_drum", _at(HIGH, (x + .94)/2), Vector2(.92 - x, .2), {"deep": 2, "gap": .04, "loose_turn": .8})
    s.price(k, _at(LOW.Stall, .86, .17), first, -10)


func _crafts(first: int) -> void:
    s.fill(k, "khukuri", _at(LOW.Stall, -.56, .02), Vector2(.7, .34), {"deep": 3, "gap": .03, "lack": .0, "loose_turn": .12})
    s.fill(k, "butter_lamp", _at(LOW.Stall, .05, .02), Vector2(.36, .34), {"deep": 3, "gap": .02})
    s.fill(k, "bell", _at(LOW.Stall, .6, .0), Vector2(.62, .3), {"deep": 2, "gap": .05, "lack": .1, "loose_turn": .5})
    s.fill(k, "buddha", _at(HIGH, -.52), Vector2(.78, .3), {"deep": 2, "gap": .05, "lack": .1, "loose_turn": .3, "i": first})
    s.fill(k, "prayer_drum", _at(HIGH, .22), Vector2(.5, .26), {"deep": 2, "gap": .035, "loose_turn": .8})
    s.fill(k, "flags", _at(HIGH, .72), Vector2(.44, .28), {"high": 3, "deep": 1, "loose_turn": .2})
    s.price(k, _at(LOW.Stall, -.17, .16), first + 2, 8)


# Strings of beads on the bar, and jewellery laid out under them.
func _beads(first: int) -> void:
    _bar(1.62)
    for j in 17:
        _hung("mala", -.88 + j*.11, first + j/2 + j/5, 1.62, .95 + .25*s._r(j + first))
    s.fill(k, "bangles", _at(LOW.Stall, -.5, .08), Vector2(.86, .24), {"deep": 2, "gap": .03, "i": first, "loose_turn": .1})
    s.fill(k, "rings", _at(LOW.Stall, .47, .1), Vector2(.8, .2), {"deep": 1, "gap": .03, "lack": .0, "loose_turn": .08})
    s.fill(k, "incense", _at(LOW.Stall, .47, -.12), Vector2(.8, .1), {"deep": 1, "gap": .05})
    s.fill(k, "bust", _at(HIGH, -.4), Vector2(1.0, .24), {"deep": 1, "gap": .06, "lack": .0, "i": first, "loose_turn": .2})
    s.fill(k, "bangles", _at(HIGH, .5), Vector2(.7, .3), {"deep": 2, "gap": .03, "i": first + 2})


func _masks(first: int) -> void:
    _bar()
    k.rod(Vector3(-.94, BAR - .42, BEHIND + .018), Vector3(.94, BAR - .42, BEHIND + .018), .02, "9a7a50", "wood")
    for row in 2:
        for j in 7:
            if (j + row*3 + first) % 6 == 5:
                continue
            _hung(Stock.MASKS[(j*3 + row + first) % 4], -.78 + j*.26 + row*.04, first + j, BAR - row*.42, 1.02 + .3*s._r(j*3. + row + first))
    s.fill(k, "prayer_drum", _at(LOW.Stall, -.5, .06), Vector2(.8, .26), {"deep": 2, "gap": .05, "loose_turn": .8})
    s.fill(k, "khukuri", _at(LOW.Stall, .56, .02), Vector2(.72, .34), {"deep": 3, "gap": .03, "lack": .0, "loose_turn": .12})
    s.fill(k, "buddha", _at(HIGH, -.3), Vector2(1.1, .24), {"deep": 1, "gap": .07, "loose_turn": .25, "i": first + 1})
    s.fill(k, "bowl_plain", _at(HIGH, .62), Vector2(.5, .3), {"deep": 2, "high": 2, "gap": .03})


func _shawls(first: int) -> void:
    _bar()
    for j in 5:
        _hung("shawl_hang", -.74 + j*.37, first + j*2 + 1)
    for c in 6:
        for row in 2:
            var high := 3 + int(s._r(first + c*3.1 + row)*(4 if row == 0 else 6))
            s.fill(k, "shawl_fold" if (c + row + first) % 7 else "topi", _at(LOW.Trestle, -.81 + c*.324, .21 - row*.30), Vector2(.31, .27), {"high": high, "deep": 1, "lack": .0, "i": first + c*4 + row*9, "loose_turn": .08})


func _paper(first: int) -> void:
    _bar()
    for j in 4:
        _hung("lantern", -.7 + j*.46, first + j, BAR, .82 + .2*s._r(j + first))
    for c in 5:
        s.fill(k, "notebook", _at(LOW.Trestle, -.79 + c*.235, .20), Vector2(.2, .26), {"tip": -90, "high": 3 + (c*3 + first) % 5, "deep": 1, "i": first + c, "loose_turn": .1})
    s.fill(k, "notebook", _at(LOW.Trestle, -.42, -.12), Vector2(1.0, .1), {"deep": 1, "gap": .02, "tip": -12, "i": first + 3})
    s.fill(k, "cards", _at(LOW.Trestle, .62, .16), Vector2(.6, .24), {"deep": 1, "gap": .04, "lack": .0, "loose_turn": .2})
    s.fill(k, "incense", _at(LOW.Trestle, .55, -.12), Vector2(.76, .22), {"deep": 3, "gap": .03})
    s.price(k, _at(LOW.Trestle, .3, .32), first, 6)


# For whoever goes up to the shrines: lamps, incense, garlands, white scarves and flags.
func _lamps(first: int) -> void:
    _bar()
    for j in 9:
        _hung(["flags_hang", "garland", "garland", "khata", "garland", "flags_hang", "khata", "khata", "garland"][j], -.82 + j*.205, first + j)
    s.fill(k, "butter_lamp", _at(LOW.Trestle, -.38, .16), Vector2(1.1, .36), {"deep": 4, "gap": .018, "lack": .05})
    s.fill(k, "incense", _at(LOW.Trestle, .58, .17), Vector2(.66, .34), {"deep": 5, "gap": .02, "lack": .15})
    s.fill(k, "flags", _at(LOW.Trestle, -.5, -.2), Vector2(.8, .28), {"high": 4, "deep": 1, "loose_turn": .2})
    s.fill(k, "biscuits", _at(LOW.Trestle, .42, -.2), Vector2(.8, .2), {"high": 3, "deep": 2, "gap": .01, "i": first})


# How the goods' shine sees the square (ShopFront.gd).
func tell(yaw: float, supply: float, daylight: float) -> void:
    for batch in get_children():
        if batch is MultiMeshInstance3D:
            batch.set_instance_shader_parameter("supply", supply)
            if batch.is_in_group("shop_goods"):
                batch.set_instance_shader_parameter("room_yaw", yaw)
                batch.set_instance_shader_parameter("daylight", daylight)

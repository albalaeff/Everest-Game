extends Node3D
## What lies on the two wide counters of the market lane between Asan and Indra Chowk (Valley.OldTown.cs,
## MarketShop): a handloom's cloth, or a greengrocer's trays. x runs along the front, y up from the
## shop's floor and z out to the street. Posts stand on the counter this far from its middle.
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const HANDLOOM := 9
const FAR := 105.
const NEAR := 13.
const POST := 1.04
const TOP := .835
const RAIL := 2.36
# Pieces of Asan's (Produce.cs), in the order they lie: tomatoes, lemons, onions, cucumbers, aubergines,
# potatoes, marigolds for the temple, chillies, garlic, oranges, beans, apples, ginger.
const TRAYS := [0, 17, 2, 16, 14, 1, 20, 11, 12, 3, 15, 4, 13]

var k: RefCounted


func build(trade: int, width: float) -> void:
    k = Kit.new(self, FAR, NEAR)
    var half := width*.5 - .32
    var bays := [[-half, -POST - .13], [-POST + .13, POST - .13], [POST + .13, half]]
    for i in bays.size():
        k.part()
        if trade == HANDLOOM:
            _cloth(bays[i][0], bays[i][1], i)
        else:
            _greens(bays[i][0], bays[i][1], i)
    k.flush()


func _hue(good: String, i: int) -> String:
    var hues: Array = Stock.HUES.get(good, ["ffffff"])
    return hues[posmod(i*3 + i/hues.size(), hues.size())]


func _print(good: String, i: int) -> int:
    return Stock.PRINTS[good][posmod(i, Stock.PRINTS[good].size())]


# Folded shawls piled along the front, bolts stood on end behind them, and lengths hung from the rail.
func _cloth(a: float, b: float, bay: int) -> void:
    var n := floori((b - a)/.34)
    for c in n:
        var x := a + (c + .5)*(b - a)/n
        for row in 2:
            var i := bay*11 + c*2 + row
            for j in 4 + (i*7) % 5:
                var turn := sin(i*3.1 + j*2.3)*.05
                k.thing("shawl_fold", Vector3(x + turn*.1, TOP + j*k.bounds("shawl_fold").size.y, .33 - row*.29), Vector3(0, turn, 0), _print("shawl_fold", i + j), _hue("shawl_fold", i + j/2))
    n = floori((b - a)/.072)
    for c in n:
        var i := bay*17 + c
        k.thing("bolt_flat", Vector3(a + (c + .5)*(b - a)/n, TOP, -.36), Vector3(0, sin(i*1.9)*.04, 0), _print("bolt_flat", i/3), _hue("bolt_flat", i/3))
    k.rod(Vector3(a, RAIL, .1), Vector3(b, RAIL, .1), .028, "8d9598", "metal")
    n = floori((b - a)/.4)
    for c in n:
        # The seller looks out through the middle.
        if bay == 1 and c > 0 and c < n - 1:
            continue
        var good: String = ["sari", "shawl_hang", "shawl_hang"][(bay + c) % 3]
        k.thing(good, Vector3(a + (c + .5)*(b - a)/n, RAIL, .1), Vector3(0, sin(c*2.7 + bay)*.12, 0), _print(good, bay*5 + c), _hue(good, bay*5 + c))


# Round trays of vegetables, no two neighbours alike, under strings of garlands.
func _greens(a: float, b: float, bay: int) -> void:
    var n := floori((b - a)/.52)
    for c in n:
        var x := a + (c + .5)*(b - a)/n
        for row in 2:
            var p := Vector3(x, TOP + row*.13, .2 - row*.5)
            if row:
                k.box(p - Vector3(0, .065, 0), Vector3((b - a)/n, .13, .5), "70412d", "wood")
            k.thing("nanglo", p, Vector3(0, c*1.3 + row, 0))
            k.heap(TRAYS[(bay*4 + c + row*6) % TRAYS.size()], p + Vector3.UP*.012, Vector2(.43, .43), .2, true)
    k.rod(Vector3(a, RAIL, .1), Vector3(b, RAIL, .1), .028, "7a5a38", "wood")
    n = floori((b - a)/.24)
    for c in n:
        if bay == 1 and absf(c - (n - 1)*.5) < 1.6:
            continue
        k.thing("garland", Vector3(a + (c + .5)*(b - a)/n, RAIL, .1), Vector3(0, sin(c*2.1)*.3, 0), 0, _hue("garland", c + bay), 1., 1.1)
    if bay == 1:
        k.thing("scale", Vector3(0, TOP, .36), Vector3(0, .1, 0))


# How the goods' shine sees the street (ShopFront.gd).
func tell(yaw: float, supply: float, daylight: float) -> void:
    for batch in get_children():
        if batch is MultiMeshInstance3D:
            batch.set_instance_shader_parameter("supply", supply)
            if batch.is_in_group("shop_goods"):
                batch.set_instance_shader_parameter("room_yaw", yaw)
                batch.set_instance_shader_parameter("daylight", daylight)

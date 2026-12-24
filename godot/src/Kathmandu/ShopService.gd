extends RefCounted

# A wall-side work area, viewed from the aisle at +Z. All furniture bears
# on the finish floor. The caller owns the bay transform and collision.
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const STEEL := "b6c1bd"
const INK := "262b2c"
const OAK := "936441"
const WALNUT := "613c29"
const IVORY := "e7dfce"
const BRASS := "c49853"
const TILE := 0.006
const FACE := Vector3(PI / 2, 0, 0)
var _stock := Stock.new()


func build(k, trade: String, layout: int) -> void:
    var i := posmod(layout, 3)
    var side := -1 if i == 2 else 1
    match trade:
        "barber":
            _salon(k, i, side)
        "tailor", "mobile":
            _workshop(k, i, side, trade == "tailor")
        "pharmacy":
            _dispensary(k, i, side)


func _salon(k, i: int, side: int) -> void:
    var vinyl: String = ["813936", "396062", "563c34"][i]
    var x: float = [0., -0.61, 0.61][i]
    var stations := [x] if i else [-0.78, 0.78]
    for station in stations:
        var p := Vector3(station, TILE, 0)
        # A freestanding mirror, clipped into two timber posts on the vanity.
        k.box(p + Vector3(0, 1.49, -0.151), Vector3(1.09, 1.24, 0.068), WALNUT, "wood")
        k.box(p + Vector3(0, 1.49, -0.114), Vector3(0.99, 1.14, 0.015), "9caaaf", "metal")
        k.box(p + Vector3(0, 2.12, -0.065), Vector3(1.22, 0.084, 0.23), vinyl, "metal")
        k.rod(p + Vector3(-0.49, 2.076, 0.029), p + Vector3(0.49, 2.076, 0.029), 0.039, "ffefd1", "light")
        for sign_x in [-1, 1]:
            k.box(p + Vector3(sign_x * 0.58, 1.04, -0.146), Vector3(0.08, 2.08, 0.1), OAK, "wood")
            k.box(p + Vector3(sign_x * 0.552, 0.41, 0.052), Vector3(0.066, 0.82, 0.3), WALNUT, "wood")
        k.box(p + Vector3(0, 0.794, 0.01), Vector3(1.22, 0.134, 0.39), OAK, "wood")
        k.box(p + Vector3(0, 0.879, 0.018), Vector3(1.26, 0.036, 0.428), IVORY, "tile")
        _stock.shelf(k, "barber", p + Vector3(0.344, 0.897, 0.045), 2 + i * 2)
        _stock.shelf(k, "barber", p + Vector3(-0.344, 0.897, 0.045), 1)
        k.thing("chair", p + Vector3(0, 0, 0.8), Vector3(0, PI, 0), 0, vinyl)
        _stock.put(k, "razor", p + Vector3(-0.09, 0.897, 0.1), 20)
        _stock.put(k, "combs", p + Vector3(0.05, 0.897, -0.03))
        k.rod(p + Vector3(0.6, 1.42, -0.1), p + Vector3(0.6, 1.42, 0.0), 0.009, STEEL, "metal")
        _stock.put(k, "dryer", p + Vector3(0.6, 1.415, -0.035), 0, i)
    if i:
        var cart := Vector3(side * 0.82, TILE, 0.22)
        _drawers(k, cart, 0.875, 3, 0.26, vinyl)
        _stock.shelf(k, "barber", cart + Vector3.UP * 0.83, i)
        k.box(cart + Vector3(0, 0.85, 0.33), Vector3(0.69, 0.044, 0.05), STEEL, "metal")


func _drawers(k, p: Vector3, width: float, count: int, pitch: float, colour: String) -> void:
    var h := count * pitch + 0.05
    k.box(p + Vector3.UP * h * 0.5, Vector3(width, h, 0.669), colour)
    for j in count:
        var q := p + Vector3(0, 0.025 + pitch * (j + 0.5), 0.348)
        k.box(q, Vector3(width - 0.034, pitch - 0.013, 0.034), IVORY)
        k.box(q + Vector3(0, 0.024, 0.041), Vector3(width * 0.33, 0.029, 0.061), STEEL, "metal")
        k.box(q + Vector3(0, -0.028, 0.019), Vector3(0.112, 0.041, 0.008), "dfc9a7", "paper")
        k.box(q + Vector3(0, -0.028, 0.024), Vector3(0.08, 0.005, 0.004), INK, "paper")


func _workshop(k, i: int, side: int, sewing: bool) -> void:
    var shift := 0.0 if i == 0 else -side * 0.562
    var p := Vector3(shift, TILE, 0.176)
    var lacquer := "753f35" if sewing else "355975"
    # Pedestal at one end and a metal trestle at the other leave room for knees.
    _drawers(k, p + Vector3(side * 0.626, 0, 0), 0.512, 4, 0.18, lacquer)
    for z in [-0.28, 0.28]:
        k.box(p + Vector3(-side * 0.814, 0.385, z), Vector3(0.078, 0.77, 0.068), INK, "metal")
    k.box(p + Vector3(-side * 0.814, 0.074, 0), Vector3(0.077, 0.061, 0.56), INK, "metal")
    k.box(p + Vector3(0, 0.799, 0), Vector3(1.914, 0.058, 0.788), OAK if sewing else IVORY, "wood")
    var top := p + Vector3.UP * 0.828
    var seat := p + Vector3(-side * 0.198, 0, 0.782)
    for x in [-0.135, 0.135]:
        for z in [-0.125, 0.125]:
            k.rod(seat + Vector3(x, 0.45, z), seat + Vector3(x * 1.38, 0.019, z * 1.4), 0.036, STEEL, "metal")
    k.tube(seat + Vector3.UP * 0.475, Vector3(0.46, 0.086, 0.46), lacquer, "fabric")
    _task_light(k, top + Vector3(side * 0.794, 0, -0.227), side)
    if sewing:
        _stock.put(k, "sewing", top + Vector3(-side * 0.22, 0, -0.03), 0, i, 1.08)
        _stock.put(k, "scissors", top + Vector3(side * 0.16, 0, 0.26), 50)
        _stock.put(k, "tape", top + Vector3(-side * 0.72, 0, 0.2), 80)
        _stock.put(k, "thread", top + Vector3(side * 0.14, 0, 0.12), 0, 2)
        _stock.shelf(k, "tailor", top + Vector3(side * 0.575, 0, 0.144), i)
        _stock.put(k, "dummy", Vector3(-side * 1.36, TILE, 0.3) if i else Vector3(-1.334, TILE + 0.96, 0.02), side * 14, i, 1.0 if i else 0.52)
        _cloth_rail(k, Vector3(side * (1.328 if i == 0 else 1.074), TILE, 0.258), i)
    else:
        _electronics(k, top, side, i)
    if i == 0:
        _drawers(k, Vector3(-1.334, TILE, 0.18), 0.562, 5, 0.182, lacquer)
        _stock.shelf(k, "textile" if sewing else "mobile", Vector3(-1.334, TILE + 0.96, 0.18), 3)


func _task_light(k, p: Vector3, side: int) -> void:
    var elbow := p + Vector3(0.067 * side, 0.479, 0)
    var hood := p + Vector3(-0.406 * side, 0.679, 0.205)
    k.tube(p + Vector3.UP * 0.041, Vector3(0.17, 0.082, 0.17), INK, "metal")
    for offset in [-0.022, 0.022]:
        var by: Vector3 = Vector3.BACK * offset
        k.rod(p + by + Vector3.UP * 0.045, elbow + by, 0.018, STEEL, "metal")
        k.rod(elbow + by, hood + by, 0.019, STEEL, "metal")
    k.oval(elbow, Vector3.ONE * 0.081, INK, "metal")
    k.oval(hood, Vector3(0.288, 0.19, 0.283), "4a5955", "metal")
    k.tube(hood - Vector3.UP * 0.068, Vector3(0.248, 0.029, 0.248), "e8f4ef", "light")


func _cloth_rail(k, p: Vector3, i: int) -> void:
    for s in [-1, 1]:
        k.box(p + Vector3(s * 0.304, 0.024, 0), Vector3(0.056, 0.048, 0.686), INK, "metal")
        k.tube(p + Vector3(s * 0.304, 0.937, 0), Vector3(0.043, 1.874, 0.043), STEEL, "metal")
    k.rod(p + Vector3(-0.33, 1.866, 0), p + Vector3(0.33, 1.866, 0), 0.043, STEEL, "metal")
    _stock.rail(k, "shirt", p + Vector3(0, 1.862, 0), 0.5, 6, 90, i)


func _electronics(k, p: Vector3, side: int, i: int) -> void:
    # Anti-static mat, an open handset and a stripped screen on the bench.
    k.box(p + Vector3(-0.15 * side, 0.006, 0.086), Vector3(0.804, 0.012, 0.53), "316a75", "rubber")
    # A handset in pieces: the frame with its board bared, the glass laid aside, screws in a dish.
    var q := p + Vector3(-0.123 - 0.092 * side, 0.012, 0.078)
    k.box(q + Vector3.UP * 0.004, Vector3(0.076, 0.008, 0.156), "2b2e33", "metal")
    k.box(q + Vector3(-0.012, 0.0085, -0.045), Vector3(0.046, 0.002, 0.052), "1f5a38", "paint")
    for n in 5:
        k.box(q + Vector3(-0.026 + n % 3 * 0.014, 0.0102, -0.058 + n / 3 * 0.022), Vector3(0.009, 0.0016, 0.011), ["26292c", "b6c1bd"][n % 2], "metal")
    k.box(q + Vector3(0.0, 0.009, 0.026), Vector3(0.058, 0.003, 0.076), "1b1c1f", "rubber")
    k.box(q + Vector3(0.0, 0.0107, 0.026), Vector3(0.04, 0.0006, 0.05), IVORY, "paper")
    k.box(q + Vector3(0.12, 0.003, 0.01), Vector3(0.074, 0.003, 0.154), "0d0f12", "ceramic", Vector3(0, 0.22, 0))
    k.tube(q + Vector3(-0.12, 0.005, 0.05), Vector3(0.06, 0.01, 0.06), STEEL, "metal")
    for n in 7:
        k.tube(q + Vector3(-0.12 + 0.017 * sin(n * 2.4), 0.0115, 0.05 + 0.017 * cos(n * 1.9)), Vector3(0.003, 0.004, 0.003), BRASS, "brass", Vector3(0.6 * n, 0, 0.5))
    for n in 3:
        var tool := q + Vector3(0.21 + n * 0.022, 0.006, 0.0)
        k.rod(tool + Vector3(0, 0, 0.07), tool + Vector3(0, 0, -0.01), 0.011, ["a5371c", "24506e", "d9a83c"][n], "rubber")
        k.rod(tool + Vector3(0, 0, -0.01), tool + Vector3(0, 0, -0.06), 0.003, STEEL, "metal")
    var tester := p + Vector3(side * 0.545, 0, 0.133)
    k.box(tester + Vector3.UP * 0.112, Vector3(0.362, 0.224, 0.283), "3a4651", "metal")
    k.box(tester + Vector3(0,0.154,0.143), Vector3(0.306,0.091,0.011), INK)
    for s in [-1,1]:
        k.tube(tester + Vector3(s*0.099,0.06,0.151), Vector3(0.063,0.034,0.063), STEEL, "metal", FACE)
        k.box(tester + Vector3(s*0.074,0.155,0.151), Vector3(0.113,0.046,0.008),"81bc88","light")
    # Leave the access loop behind the test unit and drape the leads on the mat.
    for j in 2:
        var start := tester + Vector3(-side*0.181,0.058+j*0.023,0)
        var a := start
        for n in 10:
            var u := (n+1)*0.1
            var b := start + Vector3(-side*u*0.289,0.018-start.y+p.y,0.07*sin(PI*u)+j*0.04)
            b.y = maxf(b.y, start.y-0.155*u)
            k.rod(a,b,0.011,INK if j else "af482f","rubber")
            a = b
        k.rod(a,a-Vector3(side*0.086,0,0.021),0.02,STEEL,"metal")
    # Removable bin wall with some stock missing.
    var rack := Vector3(side * (1.343 if i == 0 else 1.084), TILE, 0.222)
    k.box(rack + Vector3(0,1.02,-0.312), Vector3(0.62,2.04,0.08), INK, "metal")
    k.box(rack + Vector3.UP * 0.06, Vector3(0.642,0.12,0.684), INK, "metal")
    for j in 7:
        k.box(rack + Vector3(0,0.206+j*0.265,-0.102),Vector3(0.618,0.042,0.39),STEEL,"metal")
        for col in 2:
            if (j*2+col+i)%7 == 3:
                continue
            var bin := rack + Vector3(-0.148+col*0.296,0.305+j*0.265,-0.092)
            k.box(bin,Vector3(0.273,0.156,0.342),"336080" if j%3 else "9f7335")
            k.box(bin+Vector3(0,0,0.173),Vector3(0.14,0.059,0.008),IVORY,"paper")
    _stock.pegs(k, "card_case", rack + Vector3(0, 0, -0.08), 0.56, 1.96, {"i": i})
    _stock.shelf(k,"mobile",p+Vector3(-side*0.69,0,-0.065),1)


func _dispensary(k, i: int, side: int) -> void:
    # White casework, an emerald work surface and a clear spot for bagging.
    var green: String = ["366d58","32635e","415f4b"][i]
    var center := 0 if i == 0 else -side
    for j in range(-1, 2):
        var base := Vector3(j*1.038,TILE,0.165)
        _drawers(k, base, 1.028, 4, 0.2, green)
        k.box(base+Vector3.UP*0.875, Vector3(1.038,0.05,0.78), green, "tile")
        k.box(base+Vector3(0,1.538,-0.197),Vector3(1.036,1.276,0.081), IVORY, "tile")
        if j != center:
            for n in 3:
                var q := base + Vector3(0,0.935 + 0.381*n,0.031)
                k.box(q,Vector3(1.023,0.036,0.417),STEEL,"metal")
                for col in [-1,1]:
                    _stock.shelf(k,"pharmacy",q+Vector3(col*0.237,0.018,0),posmod(9*j+2*n+col+i,13))
            continue
        var q := base + Vector3(0,0.9,0.146)
        k.box(q+Vector3.UP*0.011,Vector3(0.485,0.022,0.285),IVORY,"paper")
        k.box(q+Vector3(0,0.024,0),Vector3(0.374,0.006,0.076),"d7c8a9","paper")
        k.rod(q+Vector3(0.176,0.031,0.075),q+Vector3(0.021,0.031,0.11),0.012,"34465f")
        _stock.fill(k, "syrup", base + Vector3(-0.2, 0.9, -0.06), Vector2(0.5, 0.13), {"i": i, "each": 2, "deep": 2, "gap": 0.01})
        _stock.fill(k, "pills", base + Vector3(0.26, 0.9, -0.06), Vector2(0.4, 0.13), {"i": i, "each": 2, "deep": 2, "gap": 0.012})
        _stock.fill(k, "blister", base + Vector3(-0.37, 0.9, 0.2), Vector2(0.2, 0.2), {"high": 1, "deep": 2, "gap": 0.02, "loose_turn": 0.8, "lack": 0.0})
        _stock.fill(k, "medicine_box", base + Vector3(0.38, 0.9, 0.2), Vector2(0.2, 0.2), {"i": 3, "high": 2, "deep": 3, "gap": 0.012, "loose_turn": 0.4})
    k.box(Vector3(0,2.207,0.039),Vector3(3.21,0.087,0.539),green,"metal")
    k.rod(Vector3(-1.434,2.161,0.26),Vector3(1.434,2.161,0.26),0.047,"eff4ff","light")

extends RefCounted
const Kit := preload("res://src/Kathmandu/ShopKit.gd")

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
const LIGHTS := {"barber":"ffe2be", "mobile":"e3f4ff", "pharmacy":"effffc"}
var _stock := Stock.new()


# All three sections use the cabinet joints at ±0.56 m. Keep the heavy
# joinery in the shell and the small goods in the room's streamed batches.
static func station(layout: int) -> float:
    return [0., -1.12, 1.12][layout]


func furnish(frame, k, trade: String, layout: int) -> void:
    var x := station(layout)
    match trade:
        "barber":
            _salon(frame, k, layout)
        "mobile":
            _repair(frame, k, x)
            _phones(frame, k, [-1.12, 0., -1.12][layout], layout)
            _accessories(frame, k, 0. if layout == 2 else 1.12, layout)
        "pharmacy":
            _dispensary(frame, k, x, layout)


func _drawers(k, p: Vector3, width: float, count: int, pitch: float, colour: String) -> void:
    var h := count * pitch + 0.05
    k.box(p + Vector3.UP * h * 0.5, Vector3(width, h, 0.669), colour)
    for j in count:
        var q := p + Vector3(0, 0.025 + pitch * (j + 0.5), 0.348)
        k.box(q, Vector3(width - 0.034, pitch - 0.013, 0.034), IVORY)
        k.box(q + Vector3(0, 0.024, 0.041), Vector3(width * 0.33, 0.029, 0.061), STEEL, "metal")
        k.box(q + Vector3(0, -0.028, 0.019), Vector3(0.112, 0.041, 0.008), "dfc9a7", "paper")
        k.box(q + Vector3(0, -0.028, 0.024), Vector3(0.08, 0.005, 0.004), INK, "paper")


func _salon(f, k, layout: int) -> void:
    var vinyl: String = ["813936", "396062", "563c34"][layout]
    for side in [-1, 1]:
        var p := Vector3(side * 1.12, TILE, 0)
        if layout == 1 and side == 1:
            # The second station gives way to a waiting chair and coat hooks.
            f.box(p + Vector3(0, .005, .28), Vector3(.82, .01, .88), "523833", "rubber")
            _stock.put(k, "chair_wood", p + Vector3(0, .0135, .28), -12, 1)
            f.box(p + Vector3(0, 1.68, -.255), Vector3(1., .14, .13), OAK, "wood")
            for j in 4:
                var hook := p + Vector3((j - 1.5) * .246, 1.65, -.122)
                f.rod(hook - Vector3.BACK * .08, hook, .018, BRASS, "brass")
                f.rod(hook, hook + Vector3(0, .065, .022), .019, BRASS, "brass")
                f.oval(hook + Vector3(0, .065, .022), Vector3.ONE * .035, BRASS, "brass")
            # A radio above the waiting chair, beside clean linen and neck rolls.
            var ledge := p + Vector3(0, 1.832, -.142)
            f.box(ledge, Vector3(1.016, .044, .413), OAK, "wood")
            _stock.put(k, "radio", ledge + Vector3(-.342, .022, .051), 0, 1)
            _stock.put(k, "towel_fold", ledge + Vector3(.03, .022, .038), 0, 3, 1.13)
            _neck_rolls(k, ledge + Vector3(.329, .022, .036))
        elif layout == 2 and side == -1:
            _wash(f, k, p)
        else:
            _vanity(f, k, p, vinyl, layout)

    # Each clean towel has its own pigeonhole. The narrower centre case
    # leaves room to step up between the two chair backs.
    _drawers(f, Vector3(0, TILE, .065), 1.044, 3, .26, vinyl)
    f.box(Vector3(0, 1.502, -.198), Vector3(1.034, 1.332, .08), WALNUT, "wood")
    for s in [-1, 1]:
        f.box(Vector3(s * .5, 1.502, .056), Vector3(.034, 1.332, .43), OAK, "wood")
    for row in 3:
        var at := Vector3(0, .854 + row * .135, .06)
        f.box(at, Vector3(.97, .036, .446), OAK, "wood")
        for s in [-1, 1]:
            _stock.put(k, "towel_fold", at + Vector3(.223 * s, .018, .06), 0, (row + s + 2) % 5, 1.32)
    f.box(Vector3(0, 1.264, .052), Vector3(.97, .034, .43), OAK, "wood")
    for j in 5:
        _stock.put(k, "shampoo", Vector3(-.388 + .106 * j, 1.281, .111), 0, j)
    # Half shelf to the left of the dryer, clear of its hook and hanging flex.
    f.box(Vector3(-.151, 1.586, .039), Vector3(.67, .032, .396), OAK, "wood")
    k.box(Vector3(-.151, 1.563, .213), Vector3(.608, .014, .028), "fff1d7", "light")
    for j in 6:
        var bottle := Vector3(-.275 + .078 * j, 1.602, .159)
        _stock.put(k, "aftershave", bottle, 0, layout + j / 2)
        _stock.put(k, "shampoo", bottle - Vector3.BACK * .122, 0, layout + j / 2)
    _neck_rolls(k, Vector3(-.394, 1.602, .086))
    # A hooked dryer with its cord loop resting on the brass ledge.
    var dryer := Vector3(.319, 1.6563, .007)
    f.box(Vector3(.319, 1.287, .041), Vector3(.171, .012, .228), BRASS, "brass")
    f.rod(Vector3(.319, 1.562, -.16), Vector3(.319, 1.562, -.009), .018, STEEL, "metal")
    _stock.put(k, "dryer", dryer, 0, layout)
    f.box(Vector3(0, 2.038, .061), Vector3(1.056, .234, .47), vinyl, "wood")
    f.imprint(Vector3(0, 2.038, .299),Vector2(0.996,0.196),Kit.Print.BARBER)


func _neck_rolls(k, p: Vector3) -> void:
    for j in 3:
        var roll := p + Vector3.UP * (.034 + j * .068)
        k.tube(roll, Vector3(.136, .068, .136), IVORY, "paper")
        k.tube(roll, Vector3(.137, .022, .137), "316069" if j != 1 else "813936", "paper")
        k.box(roll + Vector3(.012, -.004, .068), Vector3(.041, .055, .003), "f3efdf", "paper")
    k.tube(p + Vector3.UP * .205, Vector3(.059, .004, .059), OAK, "paper")
    k.tube(p + Vector3.UP * .207, Vector3(.051, .002, .051), INK, "paper")


func _vanity(f, k, p: Vector3, vinyl: String, layout: int) -> void:
    f.box(p + Vector3(0, 1.526, -.256), Vector3(1.045, 1.31, .079), WALNUT, "wood")
    f.box(p + Vector3(0, 1.526, -.211), Vector3(.933, 1.192, .02), "a0b2b4", "metal")
    for s in [-1, 1]:
        var post := p + Vector3(s * .496, 1.08, -.095)
        f.box(post - Vector3.BACK * .02, Vector3(.066, 2.16, .251), OAK, "wood")
        f.tube(post + Vector3(0, .445, .132), Vector3(.038, .967, .038), "fff1d7", "light")
        for y in [-.045, .936]:
            f.box(post + Vector3(0, y, .124), Vector3(.065, .044, .089), BRASS, "brass")
            k.tube(post + Vector3(0, y, .17), Vector3(.015, .006, .015), STEEL, "metal", FACE)
        k.box(p + Vector3(.454 * s, 1.526, -.195), Vector3(.014, 1.194, .015), BRASS, "brass")
        k.box(p + Vector3(0, 1.526 + .59 * s, -.195), Vector3(.896, .014, .015), BRASS, "brass")
    f.box(p + Vector3(0, .799, 0), Vector3(1.058, .128, .394), vinyl, "wood")
    f.box(p + Vector3(0, .881, .018), Vector3(1.09, .036, .441), IVORY, "tile")
    var top := p + Vector3(0, .899, -.031)
    _stock.put(k, "combs", top + Vector3.LEFT * .399)
    _stock.put(k, "clippers", top + Vector3(-.251, 0, -.029), 0, layout)
    _stock.put(k, "razor", top + Vector3(.014, .00045, .006))
    _stock.put(k, "spray", top + Vector3.RIGHT * .221)
    for n in 2:
        _stock.put(k, "aftershave", top + Vector3(.342 + .09 * n, 0, -.04), 0, layout + n)
    _clipper_guards(k, top + Vector3(-.178, 0, .171), vinyl)
    # Steel lather bowl, flared rim, soap and shallow screw-top tins.
    var bowl := top + Vector3(.312, 0, .124)
    k.tube(bowl + Vector3.UP * .009, Vector3(.083, .018, .083), INK, "rubber")
    k.tube(bowl + Vector3.UP * .037, Vector3(.118, .041, .118), STEEL, "metal")
    k.tube(bowl + Vector3.UP * .057, Vector3(.131, .007, .131), STEEL, "metal")
    k.oval(bowl + Vector3.UP * .059, Vector3(.117, .014, .117), IVORY, "ceramic")
    _pomade(k, top + Vector3(.433, 0, .124), vinyl)
    f.box(p + Vector3(0, .005, .533), Vector3(.901, .01, 1.012), "312423", "rubber")
    var turn := .089 if layout == 1 else 0.
    k.thing("chair", p + Vector3(0, .01, .639), Vector3(0, PI - turn, 0), 0, vinyl)


func _clipper_guards(k, p: Vector3, vinyl: String) -> void:
    # Progressively longer combs laid out teeth first on a ribbed rubber tray.
    k.box(p + Vector3.UP * .003, Vector3(.384, .006, .094), INK, "rubber")
    for n in 7:
        k.box(p + Vector3((n - 3) * .061, .008, 0), Vector3(.004, .006, .092), "454b47", "rubber")
    for n in 6:
        var guard := p + Vector3((n - 2.5) * .061, .006, -.022)
        var hue := vinyl if n % 2 else IVORY
        k.box(guard + Vector3.UP * .007, Vector3(.05, .014, .029), hue, "rubber")
        k.box(guard + Vector3(0, .016, -.007), Vector3(.032, .006, .008), STEEL, "metal")
        for tooth in 9:
            var length := .028 + .004 * n - .0015 * absi(tooth - 4)
            k.box(guard + Vector3((tooth - 4) * .0055, .005, .014 + length * .5), Vector3(.003, .009, length), hue, "rubber")


func _pomade(k, p: Vector3, hue: String) -> void:
    for j in 2:
        var base := p + Vector3.UP * (.039 * j)
        k.tube(base + Vector3.UP * .016, Vector3(.082, .032, .082), hue, "metal")
        k.tube(base + Vector3.UP * .034, Vector3(.085, .01, .085), BRASS, "brass")
        k.box(base + Vector3(0, .015, .041), Vector3(.04, .016, .002), IVORY, "paper")
    k.tube(p + Vector3.UP * .079, Vector3(.064, .002, .064), hue, "paint")


func _wash(f, k, p: Vector3) -> void:
    f.box(p + Vector3(0, .871, -.263), Vector3(1.067, 1.742, .095), "a4c7c4", "tile")
    f.box(p + Vector3(.493, .963, .187), Vector3(.083, 1.926, .88), "e1d9ce", "tile")
    f.box(p + Vector3(0, .025, .065), Vector3(.856, .05, .54), IVORY, "tile")
    _stock.put(k, "washbasin", p + Vector3(0, .05, .058))
    f.box(p + Vector3(0, 1.185, -.121), Vector3(.824, .038, .211), IVORY, "tile")
    for n in 6:
        _stock.put(k, "shampoo", p + Vector3((n - 2.5) * .123, 1.204, -.112), 0, n)
    f.box(p + Vector3(0, 1.506, -.076), Vector3(.824, .032, .288), OAK, "wood")
    _stock.put(k, "towel_fold", p + Vector3(-.235, 1.522, -.069), 0, 1, 1.15)
    _neck_rolls(k, p + Vector3(.044, 1.522, -.061))
    _stock.put(k, "spray", p + Vector3(.198, 1.522, -.061), 0, 3)
    _pomade(k, p + Vector3(.311, 1.522, -.061), "316069")


func _stool(f, seat: Vector3, lacquer: String) -> void:
    for x in [-.135, .135]:
        for z in [-.125, .125]:
            f.rod(seat + Vector3(x, .45, z), seat + Vector3(x * 1.38, 0, z * 1.4), .036, STEEL, "metal")
    f.tube(seat + Vector3.UP * .475, Vector3(.46, .086, .46), lacquer, "fabric")


func _repair(f, k, x: float) -> void:
    var p := Vector3(x, TILE, .13)
    _drawers(f, p + Vector3.RIGHT * .375, .324, 4, .18, "355975")
    for z in [-.28, .28]:
        f.box(p + Vector3(-.492, .385, z), Vector3(.078, .77, .068), INK, "metal")
    f.box(p + Vector3(-.492, .074, 0), Vector3(.077, .061, .56), INK, "metal")
    f.box(p + Vector3(0, .799, 0), Vector3(1.09, .058, .79), IVORY, "wood")
    var top := p + Vector3.UP * .828
    _stool(f, Vector3(x - .125, TILE, .828), "355975")
    _task_light(f, top + Vector3(.38, 0, -.265))
    _electronics(k, top)
    f.box(p + Vector3(0, 1.451, -.396), Vector3(1.061, 1.245, .084), INK, "metal")
    f.box(p + Vector3(0, 1.991, -.308), Vector3(1.073, .2, .113), "1f415d", "paint")
    f.imprint(p + Vector3(0, 1.991, -.249),Vector2(1.012,0.179),Kit.Print.REPAIR)
    for row in 3:
        var shelf := p + Vector3(-.147, 1.135 + row * .233, -.262)
        f.box(shelf, Vector3(.735, .031, .207), STEEL, "metal")
        for col in 4:
            if col + row * 4 == 6:
                continue
            var bin := shelf + Vector3((col - 1.5) * .181, .09, 0)
            f.box(bin, Vector3(.17, .149, .183), "336080" if row else "9f7335")
            f.box(bin + Vector3(0, 0, .092), Vector3(.108, .058, .006), IVORY, "paper")
            f.box(bin + Vector3(0, 0, .096), Vector3(.068, .009, .004), INK, "paper")
            k.box(bin + Vector3(0, .061, .091), Vector3(.176, .014, .024), "71888c", "metal")
            k.box(bin + Vector3(0, -.048, .103), Vector3(.077, .016, .027), INK, "rubber")
    # Spools of fine solder and wick hang clear of the lamp arm.
    for row in 2:
        var hub := p + Vector3(.369, 1.594 + .178 * row, -.353)
        k.tube(hub + Vector3.BACK * .055, Vector3(.026, .114, .026), STEEL, "metal", FACE)
        k.tube(hub + Vector3.BACK * .057, Vector3(.106, .064, .106), STEEL if row else "bf7c46", "metal", FACE)
        for z in [.021, .093]:
            k.tube(hub + Vector3.BACK * z, Vector3(.142, .009, .142), "395e78", "paint", FACE)
        for n in 6:
            var mark := Vector3(.045 * cos(n * PI / 3.), .045 * sin(n * PI / 3.), .098)
            k.tube(hub + mark, Vector3(.026, .003, .026), INK, "rubber", FACE)


func _task_light(k, p: Vector3) -> void:
    var elbow := p + Vector3(0.067, 0.479, 0)
    var hood := p + Vector3(-0.406, 0.679, 0.205)
    k.tube(p + Vector3.UP * 0.041, Vector3(0.17, 0.082, 0.17), INK, "metal")
    for offset in [-0.022, 0.022]:
        var by: Vector3 = Vector3.BACK * offset
        k.rod(p + by + Vector3.UP * 0.045, elbow + by, 0.018, STEEL, "metal")
        k.rod(elbow + by, hood + by, 0.019, STEEL, "metal")
    k.oval(elbow, Vector3.ONE * 0.081, INK, "metal")
    k.oval(hood, Vector3(0.288, 0.19, 0.283), "4a5955", "metal")
    k.tube(hood - Vector3.UP * 0.068, Vector3(0.248, 0.029, 0.248), "e8f4ef", "light")


func _electronics(k, p: Vector3) -> void:
    # Anti-static mat, an open handset and a stripped screen on the bench.
    k.box(p + Vector3(-.187, .006, .019), Vector3(.614, .012, .535), "316a75", "rubber")
    # A handset in pieces: the frame with its board bared, the glass laid aside, screws in a dish.
    var q := p + Vector3(-.278, .012, .102)
    k.box(q + Vector3.UP * 0.004, Vector3(0.076, 0.008, 0.156), "2b2e33", "metal")
    k.box(q + Vector3(-0.012, 0.0085, -0.045), Vector3(0.046, 0.002, 0.052), "1f5a38", "paint")
    for n in 5:
        k.box(q + Vector3(-0.026 + n % 3 * 0.014, 0.0102, -0.058 + n / 3 * 0.022), Vector3(0.009, 0.0016, 0.011), ["26292c", "b6c1bd"][n % 2], "metal")
    k.box(q + Vector3(0.0, 0.009, 0.026), Vector3(0.058, 0.003, 0.076), "1b1c1f", "rubber")
    k.box(q + Vector3(0.0, 0.0107, 0.026), Vector3(0.04, 0.0006, 0.05), IVORY, "paper")
    k.box(q + Vector3(0.12, 0.0015, 0.01), Vector3(0.074, 0.003, 0.154), "0d0f12", "ceramic", Vector3(0, 0.22, 0))
    k.tube(q + Vector3(-0.12, 0.005, 0.05), Vector3(0.06, 0.01, 0.06), STEEL, "metal")
    for n in 7:
        k.tube(q + Vector3(-0.12 + 0.017 * sin(n * 2.4), 0.0115, 0.05 + 0.017 * cos(n * 1.9)), Vector3(0.003, 0.004, 0.003), BRASS, "brass", Vector3(0.6 * n, 0, 0.5))
    for n in 3:
        var tool := q + Vector3(0.21 + n * 0.022, 0.006, 0.0)
        k.rod(tool + Vector3(0, 0, 0.07), tool + Vector3(0, 0, -0.01), 0.011, ["a5371c", "24506e", "d9a83c"][n], "rubber")
        k.rod(tool + Vector3(0, 0, -0.01), tool + Vector3(0, 0, -0.06), 0.003, STEEL, "metal")
        for z in [.002, .054, .065]:
            k.tube(tool + Vector3.BACK * z, Vector3(.012, .005, .012), STEEL, "metal", FACE)
    _parts_tray(k, p + Vector3(-.344, .012, -.143))
    var tester := p + Vector3(.316, 0, .102)
    k.box(tester + Vector3.UP * 0.112, Vector3(0.362, 0.224, 0.283), "3a4651", "metal")
    k.box(tester + Vector3(0,0.154,0.143), Vector3(0.306,0.091,0.011), INK)
    for s in [-1,1]:
        k.tube(tester + Vector3(s*0.099,0.06,0.151), Vector3(0.063,0.034,0.063), STEEL, "metal", FACE)
        k.box(tester + Vector3(s*0.074,0.155,0.151), Vector3(0.113,0.046,0.008),"81bc88","light")
        var dial := tester + Vector3(s * .099, .06, .169)
        k.tube(dial, Vector3(.05, .006, .05), INK, "rubber", FACE)
        for n in range(-4, 5):
            var turn := Vector3(0, 0, n * .55)
            k.box(dial + Vector3(0, .04, -.027).rotated(Vector3.BACK, turn.z), Vector3(.002, .007, .003), IVORY, "paint", turn)
        k.box(dial + Vector3(s * .011, .011, .004), Vector3(.003, .018, .002), IVORY, "paint", Vector3(0, 0, -.78 * s))
        var port := tester + Vector3(s * .022, .054, .146)
        k.tube(port, Vector3(.031, .014, .031), INK if s < 0 else "af482f", "rubber", FACE)
        k.tube(port + Vector3.BACK * .008, Vector3(.017, .005, .017), BRASS, "brass", FACE)
        k.tube(port + Vector3.BACK * .011, Vector3(.009, .003, .009), INK, "rubber", FACE)
    for j in 12:
        k.box(tester + Vector3((j - 5.5) * .022, .224, -.044), Vector3(.007, .002, .114), INK, "rubber")
    # Leave the access loop behind the test unit and drape the leads on the mat.
    for j in 2:
        var start := tester + Vector3(-.181,0.058+j*0.023,0)
        var a := start
        for n in 10:
            var u := (n+1)*0.1
            var b := start + Vector3(-u*.224,0.018-start.y+p.y,-.25*sin(PI*u*.5)+j*.056)
            b.y = maxf(b.y, start.y-0.155*u)
            k.rod(a,b,0.011,INK if j else "af482f","rubber")
            a = b
        k.rod(a,a-Vector3(.086,-.004,0.021),0.02,STEEL,"metal")


func _parts_tray(k, at: Vector3) -> void:
    # Moulded wells for spare modules and a two-row rack of interchangeable bits.
    k.box(at + Vector3.UP * .004, Vector3(.264, .008, .164), "233039", "rubber")
    for n in 4:
        k.box(at + Vector3((n - 1.5) * .086, .013, 0), Vector3(.006, .012, .16), "395e78", "rubber")
    for row in 3:
        k.box(at + Vector3(0, .013, (row - 1) * .079), Vector3(.264, .012, .006), "395e78", "rubber")
    for n in 3:
        var board := at + Vector3((n - 1) * .086, .009, .04)
        k.box(board, Vector3(.055, .002, .04), "1f5a38", "paint")
        k.box(board + Vector3(.013, .003, 0), Vector3(.018, .005, .024), INK, "metal")
        k.box(board + Vector3(-.012, .003, .006), Vector3(.016, .004, .013), STEEL, "metal")
        for pin in 6:
            k.box(board + Vector3((pin - 4) * .004, .0014, -.015), Vector3(.002, .001, .009), BRASS, "brass")
    for n in 3:
        var block := at + Vector3((n - 1) * .086, .008, -.04)
        k.box(block + Vector3.UP * .009, Vector3(.064, .018, .043), "355975", "rubber")
        for j in 6:
            var bit := block + Vector3((j % 3 - 1) * .019, .026, (j / 3 - .5) * .02)
            k.tube(bit, Vector3(.009, .017, .009), STEEL, "metal")
            k.tube(bit + Vector3.UP * .011, Vector3(.003 + .001 * n, .007, .003 + .001 * n), INK, "metal")


# The second shop projects a glazed peninsula. The last shop keeps a
# shorter run of stands next to a set of divided pickup cubbies.
func _phones(f, k, x: float, layout: int) -> void:
    var depth: float = [.71, 1.24, .644][layout]
    var p := Vector3(x, TILE, depth * .5 - .272)
    f.box(p + Vector3.UP * .352, Vector3(1.075, .704, depth), "273f53", "metal")
    f.box(p + Vector3.UP * .732, Vector3(1.091, .056, depth + .018), IVORY, "tile")
    for s in [-1, 1]:
        f.box(p + Vector3(.266 * s, .371, depth * .5), Vector3(.511, .603, .035), "395e78")
        f.box(p + Vector3(.061 * s, .52, depth * .5 + .039), Vector3(.024, .176, .049), STEEL, "metal")
    var front := p + Vector3(0, .76, depth * .5 - .131)
    for row in 2:
        var step := front + Vector3(0, .024 + .069 * row, -.215 * row)
        f.box(step, Vector3(.93, .048 + .138 * row, .196), INK, "rubber")
        for col in 3:
            _stock.put(k, "phone", step + Vector3((col - 1) * .291, .024 + .069 * row, 0), 0, row * 3 + col + layout)
    if layout != 2:
        # Leave the glazed peninsula's lid clear. The open stand takes a lower rack.
        _handset_wall(f, k, Vector3(x, 1.332 if layout == 1 else 1.216, -.151), layout)
    if layout == 1:
        for side in [-1, 1]:
            for z in [-.575, .595]:
                f.box(p + Vector3(.503 * side, 1.01, z), Vector3(.041, .5, .044), STEEL, "metal")
        k.pane(front + Vector3(0, 0, .122), Vector3(.984, .493, .008))
        f.box(p + Vector3.UP * 1.27, Vector3(1.088, .043, depth), "23425c", "metal")
        f.box(p + Vector3(0, 1.236, .449), Vector3(.922, .026, .047), "e4faff", "light")
    elif layout == 2:
        f.box(Vector3(x, 1.489, -.251), Vector3(1.056, 1.471, .092), INK, "metal")
        for row in 3:
            var ledge := Vector3(x, 1.245 + row * .294, -.046)
            f.box(ledge, Vector3(1.057, .032, .341), STEEL, "metal")
            for col in 5:
                f.box(ledge + Vector3((col - 2) * .25, .147, 0), Vector3(.029, .267, .321), "345d79")
                if col < 4 and (row + col) % 4 != 1:
                    var order := ledge + Vector3((col - 1.5) * .25, .016, .065)
                    _stock.put(k, "phone_box", order + Vector3.LEFT * .051, 0, col)
                    # A folded collection slip tucked under a coloured band on its parcel.
                    var pack := order + Vector3(.053, 0, -.051)
                    k.box(pack + Vector3.UP * .069, Vector3(.089, .138, .074), "c09b69", "paper")
                    k.box(pack + Vector3(0, .094, .038), Vector3(.068, .068, .003), IVORY, "paper")
                    k.box(pack + Vector3.UP * .073, Vector3(.091, .021, .085), Stock.CLOTH[row], "fabric")
                    for line in 2:
                        k.box(pack + Vector3(-.005, .117 - line * .011, .040), Vector3(.047 - .014 * line, .004, .001), INK, "paper")
        f.box(Vector3(x, 2.156, -.035), Vector3(1.062, .16, .371), "1f415d", "paint")
        f.imprint(Vector3(x, 2.156, .153),Vector2(0.721,0.13),Kit.Print.PICKUP)


func _handset_wall(f, k, p: Vector3, layout: int) -> void:
    # Twin uprights carry three shallow shelves above the six working demos.
    f.box(p + Vector3(0, .36, -.151), Vector3(1.062, .756, .093), "233039", "metal")
    for s in [-1, 1]:
        f.box(p + Vector3(.514 * s, .353, .004), Vector3(.035, .735, .244), "395e78", "metal")
    for row in 3:
        var shelf := p + Vector3(0, .238 * row, .009)
        f.box(shelf, Vector3(1.002, .03, .234), "355975", "metal")
        k.box(shelf + Vector3(0, 0, .119), Vector3(.991, .011, .006), STEEL, "metal")
        for j in 8:
            var model := (j / 2 + layout + row) % 4
            var box_at := shelf + Vector3((j - 3.5) * .121, .015, .058)
            var sold := (j + 2 * row + layout) % 7 == 1
            if not sold:
                _stock.put(k, "phone_box", box_at, 0, model)
            # The back row shows at the ends and wherever a box has been sold.
            if j == 0 or j == 7 or sold:
                _stock.put(k, "phone_box", box_at - Vector3.BACK * .083, 0, model)
        k.box(shelf + Vector3(0, .2175, .096), Vector3(.946, .012, .021), "ddf5ff", "light")
    f.box(p + Vector3(0, .728, .022), Vector3(1.084, .061, .287), "1f415d", "metal")


func _accessories(f, k, x: float, layout: int) -> void:
    var p := Vector3(x, TILE, .041)
    _drawers(f, p, 1.073, 4, .18, "335474")
    f.box(p + Vector3(0, 1.467, -.289), Vector3(1.072, 1.394, .074), "233039", "metal")
    for n in 6:
        _stock.put(k, "charger", p + Vector3((n - 2.5) * .155, .77, .146), 0, n)
    # Card bottoms sit on lips directly below their pegs.
    for row in 4:
        var ledge := p + Vector3(0, .996 + .264 * row, -.125)
        f.box(ledge, Vector3(1.066, .021, .258), "71888c", "metal")
        for col in 8:
            if (row * 8 + col + layout) % 11 == 5:
                continue
            var tab := ledge + Vector3((col - 3.5) * .124, .1805, .066)
            f.rod(tab + Vector3(0, -.019, -.201), tab + Vector3(0, -.019, .05), .006, STEEL, "metal")
            var good: String = ["card_case", "card_cable", "card_buds"][row % 3]
            _stock.put(k, good, tab, 0, layout + col)
            if (col + row + layout) % 3 == 0:
                _stock.put(k, good, tab - Vector3.BACK * .042, 0, layout + col)
            k.rod(tab + Vector3(0, -.019, .05), tab + Vector3(0, -.008, .056), .006, STEEL, "metal")
    f.box(p + Vector3(0, 2.135, -.109), Vector3(1.088, .087, .367), "355975", "metal")
    f.box(p + Vector3(0, 2.081, .051), Vector3(.998, .025, .041), "ddf5ff", "light")


func _dispensary(f, k, x: float, layout: int) -> void:
    var green: String = ["366d58", "32635e", "415f4b"][layout]
    for j in range(-1, 2):
        if not is_equal_approx(x, j * 1.12):
            _stockroom(f, k, j * 1.12, green, j + 1 + layout)
    var p := Vector3(x, TILE, .136)
    _drawers(f, p, 1.054, 4, .2, green)
    f.box(p + Vector3.UP * .875, Vector3(1.079, .05, .783), green, "tile")
    f.box(p + Vector3(0, 1.538, -.348), Vector3(1.054, 1.276, .081), IVORY, "tile")
    # Mount the name on the public side of the grille at the collection window.
    var sign_at := p + Vector3(.035 if layout == 2 else 0., 1.877, .426 if layout == 1 else -.28)
    f.box(sign_at, Vector3(.951, .248, .092), "135047", "paint")
    f.imprint(sign_at + Vector3.BACK * .049,Vector2(0.918,0.218),Kit.Print.PHARMACY)
    var pad := p + Vector3(0, .9, .131)
    k.box(pad + Vector3.UP * .011, Vector3(.485, .022, .285), IVORY, "paper")
    k.box(pad + Vector3.UP * .024, Vector3(.374, .006, .076), "d7c8a9", "paper")
    k.rod(pad + Vector3(.176, .028, .075), pad + Vector3(.021, .028, .11), .012, "34465f")
    _packing_desk(f, k, pad, green, layout)
    _stock.put(k, "blister", pad + Vector3(-.341, -.0012, -.086))
    _stock.put(k, "ointment", pad + Vector3(.334, 0, -.114), 0, layout)
    for j in 4:
        _stock.put(k, "carton", pad + Vector3(-.35 + .084 * j, 0, -.338), 0, j)
    match layout:
        0:
            # A short queue rail follows one drawer bank; the centre stays open.
            for s in [-1, 1]:
                var foot := Vector3(1.12 + .389 * s, TILE, .911)
                f.tube(foot + Vector3.UP * .021, Vector3(.197, .042, .197), STEEL, "metal")
                f.tube(foot + Vector3.UP * .495, Vector3(.043, .97, .043), STEEL, "metal")
                f.oval(foot + Vector3.UP * .982, Vector3.ONE * .073, BRASS, "brass")
            for y in [.396, .982]:
                f.rod(Vector3(.731, TILE + y, .911), Vector3(1.509, TILE + y, .911), .045, STEEL, "metal")
        1:
            # Frame the collection hatch with an open slot below a slatted screen.
            for s in [-1, 1]:
                f.box(p + Vector3(.497 * s, 1.534, .346), Vector3(.073, 1.268, .096), green, "metal")
            f.box(p + Vector3(0, .862, .529), Vector3(1.087, .076, .345), OAK, "wood")
            for n in 6:
                f.box(p + Vector3(0, 1.623 + .092 * n, .345), Vector3(.946, .06, .073), green, "metal")
            f.box(p + Vector3(0, 1.516, .346), Vector3(1.084, .134, .106), "135047", "paint")
            f.imprint(p + Vector3(0, 1.516, .403),Vector2(0.764,0.121),Kit.Print.COLLECTION)
        2:
            # A return beside the stool screens the consultation from the queue.
            f.box(p + Vector3(-.502, .953, .25), Vector3(.067, 1.906, 1.046), "aed1c1", "tile")
            f.box(p + Vector3(-.502, 1.931, .25), Vector3(.081, .05, 1.057), green, "wood")
            f.box(p + Vector3(-.366, .864, .575), Vector3(.257, .072, .371), green, "tile")
            _stool(f, Vector3(x + .113, TILE, .828), green)
    f.box(Vector3(0, 2.219, .084), Vector3(3.335, .087, .694), green, "metal")
    f.rod(Vector3(-1.564, 2.158, .396), Vector3(1.564, 2.158, .396), .047, "eff4ff", "light")


func _packing_desk(f, k, pad: Vector3, green: String, layout: int) -> void:
    # The two rails hold ready packs above the forms, below the shop name.
    for row in 2:
        var rail := pad + Vector3(0, .278 + row * .277, -.327)
        f.box(rail, Vector3(.926, .027, .226), green, "metal")
        k.box(rail + Vector3(0, .012, .113), Vector3(.929, .033, .008), STEEL, "metal")
        for s in [-1, 1]:
            k.rod(rail + Vector3(.401 * s, -.123, -.112), rail + Vector3(.401 * s, -.013, .074), .015, STEEL, "metal")
        var top := rail + Vector3(0, .0135, .038)
        for n in 5:
            var spot := top + Vector3(.077 + n * .081, 0, 0)
            _stock.put(k, "ointment" if row else "syrup", spot, 0, n / 2 + layout)
        # Sealed paper collection bags with folded tops and colour-coded tabs.
        for n in 3:
            var bag := top + Vector3(-.36 + .146 * n, 0, -.018)
            var h := .151 + .013 * ((n + row + layout) % 3)
            k.box(bag + Vector3.UP * h * .5, Vector3(.132, h, .078), "caa87d", "paper")
            k.box(bag + Vector3(0, h - .014, .041), Vector3(.132, .029, .006), "d9bd90", "paper")
            k.box(bag + Vector3(0, h - .024, .046), Vector3(.023, .046, .005), Stock.CLOTH[n + row], "paper")
            k.box(bag + Vector3(0, .058, .04), Vector3(.089, .05, .003), IVORY, "paper")
            for line in 3:
                k.box(bag + Vector3(-.005, .07 - .012 * line, .042), Vector3(.064 - .011 * line, .004, .002), green, "paper")
    # Carbon copy pad, duplicate slips and a small desk calculator.
    for line in 5:
        k.box(pad + Vector3(-.03, .0275, .012 * (line - 2)), Vector3(.276, .001, .002), "8c9489", "paper")
    k.box(pad + Vector3(.128, .0275, 0), Vector3(.002, .001, .066), "a25047", "paper")
    var calc := pad + Vector3(.347, 0, .077)
    k.box(calc + Vector3.UP * .011, Vector3(.152, .022, .198), INK, "rubber")
    k.box(calc + Vector3(0, .023, -.069), Vector3(.125, .004, .041), "86a09c", "ceramic")
    for j in 4:
        for i in 4:
            var key := calc + Vector3((i - 1.5) * .032, .026, -.024 + j * .032)
            k.box(key, Vector3(.025, .009, .024), "a54e35" if i == 3 else IVORY)
    _stock.put(k, "pens", pad + Vector3(.339, 0, -.333), 0, layout)
    _stock.put(k, "pills", pad + Vector3(.214, 0, -.333), 0, layout)
    _stock.put(k, "pills", pad + Vector3(.144, 0, -.333), 0, layout)


func _stockroom(f, k, x: float, green: String, shift: int) -> void:
    _drawers(f, Vector3(x, TILE, .06), 1.063, 4, .2, green)
    f.box(Vector3(x, 1.52, -.227), Vector3(1.069, 1.328, .083), IVORY, "tile")
    for s in [-1, 1]:
        f.box(Vector3(x + s * .518, 1.52, .056), Vector3(.034, 1.328, .52), green, "metal")
    for row in 5:
        var shelf := Vector3(x, .877 + .258 * row, .052)
        f.box(shelf, Vector3(1.022, .042, .497), STEEL, "metal")
        var at := shelf + Vector3(0, .021, .135)
        if row == 4:
            for n in 3:
                _stock.put(k, "first_aid", at + Vector3((n - 1) * .322, .005, 0))
        else:
            # Step reserve stock upward so its prints show over the leading packs.
            # The 144 mm bottles still have 16 mm under the next shelf.
            var rise := .056 if row == 0 else .083
            f.box(at + Vector3(0, rise * .5, -.187), Vector3(.989, rise, .18), green, "metal")
            for n in 9:
                var item := at + Vector3.RIGHT * ((n - 4) * .108)
                var rear := item + Vector3(0, rise, -.141)
                if row == 0:
                    _stock.put(k, "syrup" if n < 5 else "pills", item, 0, shift + n)
                    _stock.put(k, "syrup" if n < 5 else "pills", rear + Vector3.RIGHT * .026, 0, shift + n)
                else:
                    _stock.put(k, "medicine_box", item, 0, shift + 3 * row + n)
                    if (n + shift + row) % 2 == 0:
                        _stock.put(k, "medicine_box", item + Vector3(0, 0, -.059), 0, shift + 3 * row + n)
                    if (n + shift + row) % 4 != 0:
                        _stock.put(k, "carton", rear, 0, shift + n)
                    else:
                        _stock.put(k, "ointment", rear, 0, shift + n)
        for n in 3:
            var tab := shelf + Vector3((n - 1) * .32, 0, .252)
            f.box(tab, Vector3(.173, .032, .011), IVORY, "paper")
            f.box(tab + Vector3.BACK * .007, Vector3(.086, .007, .004), green, "paper")

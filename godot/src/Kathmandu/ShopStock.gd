extends RefCounted

# One shelf bay is 520 x 380 mm with 420 mm headroom. The window table
# allows 1500 x 620 mm and 1240 mm above its top. +Z faces the shopper.
# All placements are relative to the supporting surface. No city RNG draws.
const CLOTH := ["873753", "d09744", "307471", "c15238", "304968", "e2c6a0", "78374a"]
const PAPER := ["e4d7b6", "e7d8c0", "d5b38a", "efe5d2"]
const SPICES := ["d39021", "a63c23", "b19a52", "74382c", "c4a06b", "e4cc97"]
const FRUIT := ["9cad55", "bf4828", "d89032", "6c8c42", "d1b75c"]
const INK := "242c31"
const STEEL := "b6c1bd"
const BRASS := "c49853"
const WALNUT := "754633"
const PORCELAIN := "e7e2d6"
const FACE := Vector3(PI / 2, 0, 0)


func shelf(kit, trade: String, p: Vector3, slot: int) -> void:
    var i := posmod(slot, 420)
    var c: String = CLOTH[i % CLOTH.size()]
    var left := p + Vector3(-0.115, 0, -0.02)
    var right := p + Vector3(0.115, 0, 0.02)
    match trade:
        "trek":
            if i % 3 == 0:
                _boot(kit, left, c)
                _boot(kit, right, c)
            elif i % 3 == 1:
                _roll(kit, left, c)
                _roll(kit, right, CLOTH[(i + 1) % 7])
            else:
                _fold(kit, p, i)
        "oxygen":
            if i % 2:
                _gauge(kit, left, 0.2 * (i % 5))
                _gauge(kit, right, -0.4)
            else:
                _cartons(kit, p, i, "427b94")
        "kirana":
            _jar(kit, left, SPICES[i % 6], 0.24 + 0.03 * (i % 3), "924734")
            if i % 4:
                _jar(kit, right, SPICES[(i + 1) % 6], 0.21, BRASS)
        "craft":
            _bowl(kit, left, 0.21, BRASS)
            if i % 3:
                _bowl(kit, right, 0.16 + 0.02 * (i % 3), "b07a45")
            kit.rod(p + Vector3(-0.18, 0.02, 0.15), p + Vector3(0.05, 0.02, 0.15), 0.032, WALNUT, "wood")
        "momo":
            _plates(kit, p, 2 + i % 5, STEEL)
        "tea":
            if i % 2:
                _jar(kit, left, "af7942", 0.28, c)
                _jar(kit, right, "6c4a31", 0.25, c)
            else:
                _cup(kit, left, c)
                if i % 4:
                    _cup(kit, right, c)
        "textile":
            if i % 2:
                _fold(kit, p, i)
            else:
                _roll(kit, left, c)
                _roll(kit, right, CLOTH[(i + 2) % 7])
        "pharmacy":
            if i % 3:
                _cartons(kit, p, i, ["558974", "7386ad", "b9724d"][i % 3])
            else:
                _jar(kit, left, "855133", 0.22, PORCELAIN)
                _jar(kit, right, "79482c", 0.16, PORCELAIN)
        "mobile":
            _phone(kit, left, c)
            if i % 4:
                _phone(kit, right, CLOTH[(i + 3) % 7])
        "barber":
            if i % 2:
                _fold(kit, p, i, PORCELAIN)
            else:
                _bottle(kit, left, c)
                _bottle(kit, right, "91a797")
        "tailor":
            for j in 3 + i % 2:
                _spool(kit, p + Vector3(-0.18 + j * 0.12, 0, 0), CLOTH[(i + j) % 7])
        "butcher":
            if i % 3:
                _tray(kit, p, 0.42, 0.31, STEEL, "metal")
                kit.oval(p + Vector3(0, 0.09, 0), Vector3(0.35, 0.11, 0.24), ["ac5e51", "ae7365", "8f4335"][i % 3])
            else:
                _plates(kit, p, 3 + i % 4, STEEL)
        "produce":
            _tray(kit, p, 0.47, 0.32, "b78c5c", "wood")
            for j in 3:
                kit.fruit(p + Vector3(-0.144 + j * 0.144, 0.107, 0), Vector3(0.137, 0.15, 0.15), FRUIT[i % 5])
        "mithai":
            _tray(kit, p, 0.45, 0.29, STEEL, "metal")
            for j in 5 + i % 5:
                kit.box(p + Vector3(-0.15 + (j % 5) * 0.075, 0.065, floorf(j / 5.0) * 0.1 - 0.05),
                    Vector3(0.065, 0.063, 0.074), ["e6c997", "aa632f", "db922e"][i % 3])
        "books":
            for j in 4 + i % 4:
                var h := 0.24 + ((i + j * j) % 5) * 0.022
                var q := p + Vector3(-0.19 + j * 0.063, h / 2, 0)
                kit.box(q, Vector3(0.057, h, 0.225), CLOTH[(i + j) % 7], "paper")
                kit.box(q + Vector3(0, h * 0.24, 0.114), Vector3(0.039, 0.035, 0.004), PAPER[j % 4], "paper")
        "cafe":
            if i % 3:
                _cup(kit, left, PORCELAIN)
                _cup(kit, right, c)
            else:
                _jar(kit, left, "593927", 0.29, WALNUT)
                _jar(kit, right, "754a32", 0.23, WALNUT)


func feature(kit, trade: String, p: Vector3, variant: int) -> void:
    var i := posmod(variant, 3)
    var c: String = CLOTH[i]
    var a := p + Vector3(-0.43, 0, 0)
    var b := p + Vector3(0.43, 0, 0)
    # Put complementary goods on the second table, with a different
    # silhouette at the service end of the expedition stores.
    if i == 1 and _second_table(kit, trade, p):
        return
    if i == 2 and _service_table(kit, trade, p):
        return
    match trade:
        "trek":
            _rack(kit, p, 1.17)
            _jacket(kit, p + Vector3(-0.31, 0, 0), c)
            _ice_tool(kit, p + Vector3(0.14, 0, 0.19), "cf8333")
            _pack(kit, b, CLOTH[i + 2])
            _boot(kit, a + Vector3(-0.032, 0, 0.06), WALNUT)
            _boot(kit, a + Vector3(0.148, 0, 0.06), WALNUT)
        "oxygen":
            _rack(kit, p + Vector3(0, 0, -0.162), 0.78, 0.27)
            for j in 4:
                _cylinder(kit, p + Vector3(-0.51 + 0.34 * j, 0, 0), (i + j) % 3)
            for side in [-1, 1]:
                kit.box(p + Vector3(0.688 * side, 0.53, 0), Vector3(0.037, 0.06, 0.32), "3e5863", "metal")
                kit.box(p + Vector3(0, 0.53, 0.15 * side), Vector3(1.43, 0.061, 0.033), "3e5863", "metal")
        "kirana":
            for j in 3:
                _sack(kit, p + Vector3(-0.48 + j * 0.48, 0, 0.04 * (j % 2)), SPICES[(2 * i + j) % 6], j)
        "craft":
            _bowl(kit, a, 0.49, BRASS)
            _bowl(kit, p + Vector3(0, 0, 0.09), 0.23, "b68243")
            for j in 2:
                var q := b + Vector3(j * 0.25 - 0.15, 0, 0)
                kit.tube(q + Vector3.UP * 0.038, Vector3(0.235, 0.076, 0.235), WALNUT, "wood")
                kit.tube(q + Vector3.UP * 0.21, Vector3(0.042, 0.42, 0.042), BRASS, "brass")
                kit.tube(q + Vector3.UP * 0.25, Vector3(0.19, 0.23, 0.19), ["99493b", "a87441", "42695f"][i], "metal")
                for h in [0.13, 0.22, 0.28, 0.37]:
                    kit.tube(q + Vector3.UP * h, Vector3(0.204, 0.018, 0.204), BRASS, "brass")
                kit.oval(q + Vector3.UP * 0.42, Vector3(0.074, 0.085, 0.074), BRASS, "brass")
        "momo":
            _steamer(kit, a, 3 + i)
            _plates(kit, p, 4, STEEL)
            _tray(kit, b, 0.51, 0.4, STEEL, "metal")
            for j in 12:
                var q := b + Vector3(j % 4 * 0.105 - 0.158, 0.065, floorf(j / 4.0) * 0.1 - 0.1)
                kit.oval(q, Vector3(0.09, 0.065, 0.084), "ead9b4")
                kit.tube(q + Vector3.UP * 0.033, Vector3(0.028, 0.026, 0.028), "dac8a3")
        "tea":
            _kettle(kit, a, c)
            _jar(kit, b + Vector3(-0.11, 0, -0.1), "bd8752", 0.34, BRASS)
            _jar(kit, b + Vector3(0.11, 0, -0.06), "835c3d", 0.29, BRASS)
            for j in 5:
                _cup(kit, p + Vector3(-0.06 + j * 0.165, 0, 0.19), PORCELAIN)
        "textile":
            _rack(kit, p, 1.12)
            for j in 5:
                var q := p + Vector3(-0.52 + j * 0.26, 0, 0)
                var h := 0.68 + ((i + j) % 3) * 0.09
                kit.box(q + Vector3.UP * (1.12 - h / 2), Vector3(0.241, h, 0.059), CLOTH[(j + i) % 7], "fabric")
                for dy in [0.033, 0.081]:
                    kit.box(q + Vector3.UP * (1.12 - h + dy), Vector3(0.243, 0.014, 0.064), PAPER[i], "fabric")
            _fold(kit, a, i)
            _fold(kit, b, i + 2)
        "pharmacy":
            _cartons(kit, a, i, "447d66")
            _cartons(kit, a + Vector3.UP * 0.26, i + 2, "6389a4")
            _scale(kit, p, c)
            _jar(kit, b, "a16243", 0.3, PORCELAIN)
            _jar(kit, b + Vector3(0.18, 0, 0.13), "74412e", 0.18, PORCELAIN)
        "mobile":
            kit.box(p + Vector3.UP * 0.08, Vector3(1.34, 0.16, 0.48), INK, "rubber")
            kit.box(p + Vector3.UP * 0.168, Vector3(1.36, 0.016, 0.49), STEEL, "metal")
            for j in 5:
                _phone(kit, p + Vector3(-0.52 + j * 0.26, 0.176, 0), CLOTH[(j + i) % 7])
        "barber":
            kit.box(p + Vector3(0, 0.53, -0.2), Vector3(0.75, 1.06, 0.08), WALNUT, "wood")
            kit.box(p + Vector3(0, 0.55, -0.155), Vector3(0.68, 0.92, 0.018), "9badaf", "metal")
            for j in 3:
                _bottle(kit, a + Vector3(-0.16 + 0.14 * j, 0, 0.1), CLOTH[i + j])
            _fold(kit, b + Vector3(0.04, 0, 0.05), i, PORCELAIN)
            _bowl(kit, p + Vector3(0, 0, 0.12), 0.22, STEEL)
            kit.rod(p + Vector3(0, 0.06, 0.12), p + Vector3(0.1, 0.23, 0.12), 0.046, WALNUT, "wood")
            kit.oval(p + Vector3(0.012, 0.095, 0.12), Vector3(0.078, 0.094, 0.082), "dac9ae", "fabric")
        "tailor":
            _machine(kit, p, c)
            _fold(kit, a, i)
            for j in 3:
                _spool(kit, b + Vector3(j * 0.12, 0, 0.16), CLOTH[i + j])
        "butcher":
            _scale(kit, a, c)
            kit.tube(b + Vector3.UP * 0.102, Vector3(0.55, 0.204, 0.55), WALNUT, "wood")
            kit.box(b + Vector3(-0.06, 0.27, 0), Vector3(0.215, 0.132, 0.012), STEEL, "metal")
            kit.box(b + Vector3(0.133, 0.316, 0), Vector3(0.18, 0.039, 0.035), INK, "rubber")
        "produce", "mithai":
            for j in 3:
                var q := p + Vector3(-0.48 + j * 0.48, 0, 0)
                if trade == "produce":
                    _tray(kit, q, 0.46, 0.51, "b78958", "wood")
                    for n in 9:
                        var pos := q + Vector3(-0.13 + n % 3 * 0.13, 0.1, -0.14 + floorf(n / 3.0) * 0.14)
                        kit.fruit(pos, Vector3(0.126, 0.136, 0.134), FRUIT[(i + j) % 5])
                else:
                    _tray(kit, q, 0.46, 0.51, STEEL, "metal")
                    for n in 16:
                        var pos := q + Vector3(-0.15 + n % 4 * 0.1, 0.068, -0.16 + floorf(n / 4.0) * 0.107)
                        if j == i:
                            kit.oval(pos, Vector3(0.082, 0.072, 0.082), "d38a29")
                        else:
                            kit.box(pos, Vector3(0.085, 0.072, 0.093), PAPER[j])
        "books":
            for j in 3:
                var q := p + Vector3(-0.47 + j * 0.47, 0, 0)
                var n := 3 + (j + i) % 3
                for u in n:
                    var v := q + Vector3(0, 0.02 + 0.04 * u, 0.01 * (u % 2))
                    kit.box(v, Vector3(0.34, 0.04, 0.39), CLOTH[(i + u + j) % 7], "paper")
                    kit.box(v + Vector3(0, 0, 0.196), Vector3(0.32, 0.031, 0.004), PAPER[i], "paper")
                kit.box(q + Vector3(0, 0.04 * n + 0.1875, 0), Vector3(0.265, 0.375, 0.05), CLOTH[i + j], "paper")
                kit.box(q + Vector3(0, 0.04 * n + 0.29, 0.026), Vector3(0.21, 0.082, 0.004), PAPER[j], "paper")
        "cafe":
            _espresso(kit, p, c)
            _jar(kit, a + Vector3(-0.11, 0, 0.05), "55392c", 0.32, INK)
            for j in 3:
                _cup(kit, b + Vector3(0.09, 0, 0.15 * j - 0.16), PORCELAIN)


func _second_table(k, trade: String, p: Vector3) -> bool:
    match trade:
        "trek":
            # Strapped sleeping bags, boots on the fitting step and folded shells.
            var step := p + Vector3(-0.39, 0, 0)
            k.box(step + Vector3.UP * 0.093, Vector3(0.538, 0.186, 0.45), WALNUT, "wood")
            for s in [-1, 1]:
                _boot(k, step + Vector3(0.109 * s, 0.186, 0), "966c40")
            _fold(k, p + Vector3(0.1, 0, 0), 1)
            _roll(k, p + Vector3(0.427, 0, 0), CLOTH[3])
            _roll(k, p + Vector3(0.637, 0, 0), CLOTH[4])
        "oxygen":
            _kit_case(k, p + Vector3(-0.39, 0, 0))
            _cylinder(k, p + Vector3(0.175, 0, 0), 1)
            _cylinder(k, p + Vector3(0.486, 0, 0), 0)
            for s in [-1, 1]:
                k.box(p + Vector3(0.33, 0.41, s * 0.142), Vector3(0.666, 0.052, 0.036), INK, "metal")
                k.box(p + Vector3(0.33 + s * 0.319, 0.24, 0), Vector3(0.036, 0.48, 0.312), INK, "metal")
        "kirana":
            _scale(k, p, "477668")
            _sack(k, p + Vector3(-0.469, 0, 0), SPICES[5], 0)
            _jar(k, p + Vector3(0.362, 0, -0.1), SPICES[2], 0.31, BRASS)
            _jar(k, p + Vector3(0.563, 0, -0.1), SPICES[1], 0.28, "ad4936")
            _jar(k, p + Vector3(0.458, 0, 0.126), SPICES[0], 0.25, BRASS)
        "momo", "tea", "cafe":
            for j in 3:
                var pos := p + Vector3((j - 1) * 0.452, 0, 0)
                if trade == "momo":
                    _plates(k, pos, 3 + j, STEEL)
                    _bowl(k, pos + Vector3.UP * 0.028 * (3 + j), 0.16, STEEL)
                else:
                    _jar(k, pos + Vector3(0, 0, -0.112), ["bd8247", "91603c", "623f29"][j], 0.19 + j * 0.05, INK)
                    for side in [-1, 1]:
                        _cup(k, pos + Vector3(side * 0.086, 0, 0.119), CLOTH[2 + j])
        "tailor", "textile":
            for j in 3:
                var pos := p + Vector3((j - 1) * 0.467, 0, -0.092)
                _fold(k, pos, j)
                for s in [-1, 1]:
                    _spool(k, pos + Vector3(0.092 * s, 0, 0.28), CLOTH[2 + j])
        "craft":
            for j in 3:
                var pos := p + Vector3((j - 1) * 0.467, 0, 0)
                _bowl(k, pos, 0.29 + j * 0.063, BRASS)
                k.rod(pos + Vector3(-0.14, 0.023, 0.244), pos + Vector3(0.14, 0.023, 0.244), 0.046, WALNUT, "wood")
        "barber", "pharmacy", "butcher", "mobile", "books":
            for j in 3:
                var pos := p + Vector3((j - 1) * 0.486, 0, 0)
                var h := 0.064 + (2 - j) * 0.083
                k.box(pos + Vector3.UP * (h / 2), Vector3(0.483, h, 0.398), WALNUT, "wood")
                shelf(k, trade, pos + Vector3.UP * h, 2 + j)
        _:
            return false
    return true


func _service_table(k, trade: String, p: Vector3) -> bool:
    match trade:
        "trek":
            _pack(k, p + Vector3(-0.467, 0, 0), CLOTH[3])
            _pack(k, p, CLOTH[4])
            _ice_tool(k, p + Vector3(0.517, 0, -0.105), "c8934d")
            _ice_tool(k, p + Vector3(0.455, 0, 0.137), "bd4638")
        "oxygen":
            for j in 2:
                _kit_case(k, p + Vector3(0.694 * j - 0.347, 0, 0))
        "kirana":
            for j in 3:
                var pos := p + Vector3((j - 1) * 0.47, 0, 0)
                _tray(k, pos, 0.448, 0.467, WALNUT, "wood")
                for n in 3:
                    var item := pos + Vector3((n - 1) * 0.128, 0.032, 0)
                    _bottle(k, item + Vector3(0, 0, -0.095), "8cb3bb")
                    k.box(item + Vector3(0, 0.082, 0.109), Vector3(0.096, 0.164, 0.069), CLOTH[j + 1], "paper")
                    k.box(item + Vector3(0, 0.102, 0.145), Vector3(0.077, 0.047, 0.005), PAPER[j], "paper")
        _:
            return false
    return true


func _kit_case(k, p: Vector3) -> void:
    k.box(p + Vector3.UP * 0.049, Vector3(0.638, 0.098, 0.398), "3b4a51", "rubber")
    k.box(p + Vector3(0, 0.274, -0.183), Vector3(0.638, 0.352, 0.032), "354448", "metal")
    k.box(p + Vector3(0, 0.267, -0.16), Vector3(0.582, 0.296, 0.028), INK, "rubber")
    for s in [-1, 1]:
        _gauge(k, p + Vector3(s * 0.129, 0.098, -0.065), s * 0.32)
        k.box(p + Vector3(s * 0.231, 0.062, 0.201), Vector3(0.066, 0.05, 0.024), STEEL, "metal")
    k.box(p + Vector3(0, 0.058, 0.218), Vector3(0.179, 0.031, 0.055), INK, "rubber")


func _boot(k, p: Vector3, c: String) -> void:
    k.oval(p + Vector3.UP * 0.032, Vector3(0.16, 0.064, 0.317), INK, "rubber")
    k.oval(p + Vector3.UP * 0.082, Vector3(0.153, 0.126, 0.3), c, "fabric")
    k.tube(p + Vector3(0, 0.148, -0.07), Vector3(0.138, 0.152, 0.15), c, "fabric")
    k.tube(p + Vector3(0, 0.221, -0.07), Vector3(0.149, 0.034, 0.16), INK, "rubber")
    for j in 3:
        k.box(p + Vector3(0, 0.135 + 0.024 * j, 0.015 - 0.004 * j), Vector3(0.1, 0.008, 0.026), BRASS, "fabric")


func _roll(k, p: Vector3, c: String) -> void:
    k.tube(p + Vector3.UP * 0.1035, Vector3(0.20, 0.326, 0.2), c, "fabric", FACE)
    for s in [-1, 1]:
        k.tube(p + Vector3(0, 0.1035, 0.102 * s), Vector3(0.207, 0.025, 0.207), INK, "fabric", FACE)
    k.tube(p + Vector3(0, 0.1035, 0.164), Vector3(0.094, 0.008, 0.094), INK, "fabric", FACE)


func _fold(k, p: Vector3, i: int, colour := "") -> void:
    for j in 3 + i % 2:
        var q := p + Vector3(0.014 * (j % 2), 0.027 + j * 0.054, 0.002 * j)
        var c: String = CLOTH[(i + j) % 7] if colour.is_empty() else colour
        k.box(q, Vector3(0.414, 0.054, 0.296), c, "fabric")
        k.tube(q + Vector3(0, 0, 0.148), Vector3(0.054, 0.414, 0.054), c, "fabric", Vector3(0, 0, PI / 2))
        k.box(q + Vector3(-0.15, 0, 0.174), Vector3(0.045, 0.022, 0.005), PAPER[j], "paper")


func _gauge(k, p: Vector3, angle: float) -> void:
    k.tube(p + Vector3.UP * 0.063, Vector3(0.073, 0.126, 0.073), BRASS, "brass")
    k.tube(p + Vector3.UP * 0.178, Vector3(0.155, 0.069, 0.155), INK, "rubber", FACE)
    k.tube(p + Vector3(0, 0.178, 0.035), Vector3(0.13, 0.005, 0.13), PORCELAIN, "ceramic", FACE)
    k.box(p + Vector3(0, 0.195, 0.039), Vector3(0.008, 0.058, 0.005), "af483a", "metal", Vector3(0, 0, angle))


func _cartons(k, p: Vector3, i: int, c: String) -> void:
    for j in 2 + i % 2:
        var q := p + Vector3(-0.15 + 0.15 * j, 0.13, 0)
        k.box(q, Vector3(0.146, 0.26, 0.182), PAPER[(i + j) % 4], "paper")
        k.box(q + Vector3(0, 0.047, 0.092), Vector3(0.14, 0.068, 0.004), c, "paper")
        k.box(q + Vector3(0, -0.084, 0.092), Vector3(0.103, 0.013, 0.004), INK, "paper")


func _jar(k, p: Vector3, c: String, h: float, lid: String) -> void:
    k.tube(p + Vector3.UP * (h / 2), Vector3(0.174, h, 0.174), c, "ceramic")
    k.tube(p + Vector3.UP * h, Vector3(0.18, 0.031, 0.18), lid, "metal")
    k.tube(p + Vector3.UP * (h * 0.57), Vector3(0.177, 0.068, 0.177), "e1d3b3", "paper")
    k.box(p + Vector3(0, h * 0.57, 0.088), Vector3(0.052, 0.019, 0.003), lid, "paper")


func _bowl(k, p: Vector3, d: float, c: String) -> void:
    var finish := "metal" if c == STEEL else "brass"
    k.tube(p + Vector3.UP * d * 0.068, Vector3(0.48, 0.136, 0.48) * d, c, finish)
    k.oval(p + Vector3.UP * d * 0.3, Vector3(1, 0.52, 1) * d, c, finish)
    k.tube(p + Vector3.UP * d * 0.387, Vector3(0.985, 0.217, 0.985) * d, c, finish)
    k.tube(p + Vector3.UP * d * 0.532, Vector3(0.899, 0.082, 0.899) * d, "66482d" if c == BRASS else "625850", finish)
    k.tube(p + Vector3.UP * d * 0.55, Vector3(0.988, 0.044, 0.988) * d, c, finish)


func _plates(k, p: Vector3, n: int, c: String) -> void:
    for j in n:
        k.tube(p + Vector3.UP * (0.014 + 0.028 * j), Vector3(0.316, 0.028, 0.316), c if j % 2 else "8d9b9e", "metal")


func _cup(k, p: Vector3, c: String) -> void:
    k.tube(p + Vector3.UP * 0.052, Vector3(0.094, 0.104, 0.094), c, "ceramic")
    k.tube(p + Vector3.UP * 0.104, Vector3(0.081, 0.003, 0.081), "593926", "ceramic")
    k.box(p + Vector3(0.077, 0.057, 0), Vector3(0.013, 0.058, 0.013), c, "ceramic")
    for h in [0.03, 0.083]:
        k.box(p + Vector3(0.059, h, 0), Vector3(0.042, 0.014, 0.013), c, "ceramic")


func _phone(k, p: Vector3, c: String) -> void:
    k.box(p + Vector3.UP * 0.015, Vector3(0.135, 0.03, 0.15), STEEL, "metal")
    k.box(p + Vector3.UP * 0.111, Vector3(0.096, 0.17, 0.016), INK, "rubber")
    k.box(p + Vector3(0, 0.113, 0.008), Vector3(0.087, 0.151, 0.003), c, "light")
    for j in 3:
        k.box(p + Vector3((j - 1) * 0.025, 0.056, 0.01), Vector3(0.015, 0.016, 0.002), PAPER[j], "paint")


func _bottle(k, p: Vector3, c: String) -> void:
    k.tube(p + Vector3.UP * 0.115, Vector3(0.104, 0.23, 0.104), c, "ceramic")
    k.oval(p + Vector3.UP * 0.23, Vector3(0.103, 0.063, 0.103), c, "ceramic")
    k.tube(p + Vector3.UP * 0.274, Vector3(0.052, 0.046, 0.052), INK, "rubber")


func _spool(k, p: Vector3, c: String) -> void:
    k.tube(p + Vector3.UP * 0.088, Vector3(0.09, 0.155, 0.09), c, "fabric")
    for h in [0.008, 0.169]:
        k.tube(p + Vector3.UP * h, Vector3(0.105, 0.016, 0.105), PORCELAIN)


func _tray(k, p: Vector3, w: float, d: float, c: String, finish: String) -> void:
    k.box(p + Vector3.UP * 0.016, Vector3(w, 0.032, d), c, finish)
    for s in [-1, 1]:
        k.box(p + Vector3(s * (w / 2 - 0.009), 0.057, 0), Vector3(0.018, 0.05, d), c, finish)
        k.box(p + Vector3(0, 0.057, s * (d / 2 - 0.009)), Vector3(w - 0.036, 0.05, 0.018), c, finish)


func _rack(k, p: Vector3, h: float, base := 0.52) -> void:
    for s in [-1, 1]:
        k.box(p + Vector3(s * 0.689, h / 2, 0), Vector3(0.039, h, 0.04), INK, "metal")
        k.box(p + Vector3(s * 0.689, 0.014, 0), Vector3(0.084, 0.028, base), INK, "metal")
    k.box(p + Vector3.UP * h, Vector3(1.43, 0.034, 0.041), STEEL, "metal")


func _jacket(k, p: Vector3, c: String) -> void:
    k.rod(p + Vector3.UP * 1.06, p + Vector3.UP * 1.17, 0.018, STEEL, "metal")
    k.oval(p + Vector3.UP * 1.028, Vector3(0.22, 0.147, 0.176), INK, "fabric")
    for s in [-1, 1]:
        k.oval(p + Vector3(s * 0.228, 0.752, 0), Vector3(0.14, 0.605, 0.169), c, "fabric", Vector3(0, 0, s * 0.19))
        k.tube(p + Vector3(s * 0.277, 0.473, 0), Vector3(0.102, 0.061, 0.136), INK, "fabric")
    for j in 7:
        k.oval(p + Vector3.UP * (0.403 + 0.095 * j), Vector3(0.43, 0.17, 0.237), c, "fabric")
    k.box(p + Vector3(0, 0.703, 0.113), Vector3(0.018, 0.668, 0.018), INK, "rubber")
    k.box(p + Vector3(-0.105, 0.9, 0.104), Vector3(0.074, 0.022, 0.01), PORCELAIN, "fabric")


func _ice_tool(k, p: Vector3, c: String) -> void:
    k.tube(p + Vector3.UP * 0.015, Vector3(0.129, 0.03, 0.129), INK, "rubber")
    k.rod(p + Vector3.UP * 0.011, p + Vector3.UP * 0.657, 0.022, c, "metal")
    k.tube(p + Vector3.UP * 0.135, Vector3(0.043, 0.247, 0.043), INK, "rubber")
    k.rod(p + Vector3(-0.107, 0.663, 0), p + Vector3(0.075, 0.65, 0), 0.038, STEEL, "metal")
    k.rod(p + Vector3(-0.107, 0.663, 0), p + Vector3(-0.175, 0.591, 0), 0.023, STEEL, "metal")


func _pack(k, p: Vector3, c: String) -> void:
    k.oval(p + Vector3.UP * 0.369, Vector3(0.41, 0.738, 0.302), c, "fabric")
    k.oval(p + Vector3.UP * 0.638, Vector3(0.421, 0.226, 0.318), INK, "fabric")
    k.oval(p + Vector3(0, 0.322, 0.116), Vector3(0.304, 0.355, 0.168), c, "fabric")
    for s in [-1, 1]:
        k.box(p + Vector3(s * 0.109, 0.531, 0.138), Vector3(0.028, 0.222, 0.032), INK, "fabric")
        k.box(p + Vector3(s * 0.109, 0.48, 0.157), Vector3(0.046, 0.045, 0.024), STEEL, "metal")


func _cylinder(k, p: Vector3, i: int) -> void:
    var h := 0.69 + i * 0.072
    k.tube(p + Vector3.UP * (h / 2), Vector3(0.25, h, 0.25), PORCELAIN, "metal")
    k.tube(p + Vector3.UP * 0.05, Vector3(0.268, 0.1, 0.268), INK, "rubber")
    k.oval(p + Vector3.UP * h, Vector3(0.25, 0.245, 0.25), "3a6581", "metal")
    k.tube(p + Vector3.UP * (h - 0.091), Vector3(0.253, 0.071, 0.253), "3a6581", "metal")
    _gauge(k, p + Vector3.UP * (h + 0.101), 0.4 * (i - 1))


func _sack(k, p: Vector3, c: String, i: int) -> void:
    var h := 0.42 + i * 0.079
    k.oval(p + Vector3.UP * h / 2, Vector3(0.45, h, 0.467), "bd9869", "fabric")
    k.tube(p + Vector3.UP * h * 0.48, Vector3(0.389, h * 0.96, 0.401), "c9ac85", "fabric")
    k.tube(p + Vector3.UP * h * 0.91, Vector3(0.428, 0.083, 0.425), "d9c19d", "fabric")
    k.oval(p + Vector3.UP * (h * 0.91 + 0.05), Vector3(0.383, 0.17, 0.381), c, "fabric")
    k.box(p + Vector3(0, h * 0.54, 0.222), Vector3(0.16, 0.084, 0.011), PAPER[i], "paper")
    k.box(p + Vector3(0, h * 0.54, 0.229), Vector3(0.119, 0.015, 0.008), WALNUT, "paper")
    if i == 1:
        k.rod(p + Vector3(0, h + 0.025, 0), p + Vector3(0.14, h + 0.258, 0), 0.032, STEEL, "metal")
        k.oval(p + Vector3(0, h + 0.045, 0), Vector3(0.125, 0.15, 0.124), STEEL, "metal")


func _steamer(k, p: Vector3, n: int) -> void:
    for j in n:
        var q := p + Vector3.UP * j * 0.121
        k.tube(q + Vector3.UP * 0.06, Vector3(0.451, 0.12, 0.451), STEEL, "metal")
        k.tube(q + Vector3.UP * 0.113, Vector3(0.474, 0.021, 0.474), "848c90", "metal")
        for s in [-1, 1]:
            k.box(q + Vector3(s * 0.241, 0.073, 0), Vector3(0.07, 0.036, 0.115), INK, "rubber")
    k.oval(p + Vector3.UP * n * 0.121, Vector3(0.468, 0.109, 0.468), STEEL, "metal")
    k.tube(p + Vector3.UP * (n * 0.121 + 0.067), Vector3(0.077, 0.048, 0.077), INK, "rubber")


func _kettle(k, p: Vector3, c: String) -> void:
    k.tube(p + Vector3.UP * 0.022, Vector3(0.305, 0.044, 0.305), INK, "metal")
    k.oval(p + Vector3.UP * 0.159, Vector3(0.402, 0.313, 0.402), STEEL, "metal")
    k.tube(p + Vector3.UP * 0.29, Vector3(0.268, 0.041, 0.268), STEEL, "metal")
    k.oval(p + Vector3.UP * 0.333, Vector3(0.081, 0.062, 0.081), c, "ceramic")
    for s in [-1, 1]:
        k.rod(p + Vector3(s * 0.17, 0.207, 0), p + Vector3(s * 0.095, 0.47, 0), 0.026, STEEL, "metal")
    k.rod(p + Vector3(-0.109, 0.47, 0), p + Vector3(0.109, 0.47, 0), 0.043, INK, "rubber")
    k.rod(p + Vector3(0.126, 0.123, 0.08), p + Vector3(0.3, 0.317, 0.095), 0.064, STEEL, "metal")


func _scale(k, p: Vector3, c: String) -> void:
    k.box(p + Vector3.UP * 0.045, Vector3(0.32, 0.09, 0.36), c, "metal")
    k.box(p + Vector3.UP * 0.196, Vector3(0.216, 0.27, 0.191), c, "metal")
    k.tube(p + Vector3(0, 0.202, 0.102), Vector3(0.26, 0.122, 0.26), INK, "rubber", FACE)
    k.tube(p + Vector3(0, 0.202, 0.163), Vector3(0.236, 0.009, 0.236), PORCELAIN, "ceramic", FACE)
    for j in 13:
        var t := (j - 6) * 0.34
        k.box(p + Vector3(0.097 * sin(t), 0.202 + 0.097 * cos(t), 0.169), Vector3(0.006, 0.018, 0.006), INK, "paint", Vector3(0, 0, -t))
    k.box(p + Vector3(0, 0.243, 0.173), Vector3(0.009, 0.1, 0.009), "b23e26", "metal")
    k.tube(p + Vector3.UP * 0.35, Vector3(0.088, 0.06, 0.088), STEEL, "metal")
    _tray(k, p + Vector3.UP * 0.38, 0.43, 0.363, STEEL, "metal")


func _machine(k, p: Vector3, c: String) -> void:
    k.box(p + Vector3.UP * 0.031, Vector3(0.542, 0.062, 0.329), WALNUT, "wood")
    k.box(p + Vector3.UP * 0.071, Vector3(0.505, 0.021, 0.291), INK, "metal")
    k.oval(p + Vector3(0.124, 0.24, 0), Vector3(0.165, 0.394, 0.167), INK, "metal")
    k.oval(p + Vector3(0, 0.377, 0), Vector3(0.462, 0.119, 0.16), INK, "metal")
    k.tube(p + Vector3(-0.174, 0.309, 0), Vector3(0.106, 0.201, 0.106), INK, "metal")
    k.tube(p + Vector3(-0.174, 0.158, 0), Vector3(0.012, 0.154, 0.012), STEEL, "metal")
    k.box(p + Vector3(-0.173, 0.085, 0), Vector3(0.07, 0.009, 0.123), c, "fabric")
    k.tube(p + Vector3(0.222, 0.355, 0), Vector3(0.217, 0.043, 0.217), BRASS, "brass", Vector3(0, 0, PI / 2))
    _spool(k, p + Vector3(0.074, 0.423, 0), c)
    k.rod(p + Vector3(0.074, 0.58, 0), p + Vector3(-0.17, 0.404, 0), 0.004, c, "fabric")


func _espresso(k, p: Vector3, c: String) -> void:
    k.box(p + Vector3.UP * 0.042, Vector3(0.739, 0.084, 0.48), INK, "metal")
    k.box(p + Vector3(0, 0.243, -0.162), Vector3(0.727, 0.345, 0.151), STEEL, "metal")
    k.box(p + Vector3.UP * 0.454, Vector3(0.767, 0.17, 0.468), c, "metal")
    for s in [-1, 1]:
        var a := p + Vector3(s * 0.144, 0, 0.118)
        k.tube(a + Vector3.UP * 0.342, Vector3(0.112, 0.062, 0.112), STEEL, "metal")
        k.box(a + Vector3(0, 0.332, 0.104), Vector3(0.037, 0.029, 0.158), INK, "rubber")
        k.tube(a + Vector3(0, 0.452, 0.116), Vector3(0.094, 0.041, 0.094), INK, "rubber", FACE)
        k.tube(a + Vector3(0, 0.452, 0.137), Vector3(0.077, 0.005, 0.077), PORCELAIN, "ceramic", FACE)
        _cup(k, a + Vector3.UP * 0.084, PORCELAIN)
    k.rod(p + Vector3(0.307, 0.38, 0.12), p + Vector3(0.35, 0.215, 0.183), 0.016, STEEL, "metal")

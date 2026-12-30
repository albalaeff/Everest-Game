"""What hardware, plumbing, paint, motor, battery, gas and fruit shops sell."""

import numpy as np
from form import Good, block, curve, drum, ellipsoid, limb, noise, smooth, soften, union

INK, STEEL, BRASS, WHITE = "1c1e21", "c9cdcf", "c89a45", "f1efe8"


def brick(g, w, h, d, colour, stuff):
    """A small sharp-edged block standing on y = 0: far fewer triangles than Good.box."""
    c = np.array([(x, y, z) for x in (-w / 2, w / 2) for y in (0, h) for z in (-d / 2, d / 2)])
    faces = [(1, 5, 7, 3), (4, 0, 2, 6), (5, 4, 6, 7), (0, 1, 3, 2), (3, 7, 6, 2), (0, 4, 5, 1)]
    for f in faces:
        q = c[list(f)]
        n = np.cross(q[1] - q[0], q[2] - q[0])
        g.add(q, np.tile(n, (4, 1)), q[:, [0, 1]], [[0, 1, 2], [0, 2, 3]], colour, stuff)


def paint_tin():
    """A twenty litre pail with its wire handle."""
    g = Good("paint_tin")
    g.lathe(
        [
            (0.0001, 0),
            (0.125, 0),
            (0.128, 0.004),
            (0.138, 0.3),
            (0.142, 0.302),
            (0.142, 0.312),
            (0.138, 0.314),
        ],
        WHITE,
        "plastic",
        seg=36,
        bend=50,
    )
    g.lathe([(0.1325, 0.05), (0.1405, 0.27)], "ffffff", "paper", seg=36, uv="wrap", print_="paint")
    g.lathe(
        [(0.144, 0.312), (0.146, 0.33), (0.138, 0.336), (0.128, 0.328), (0.0001, 0.328)],
        "ffffff",
        "plastic",
        seg=36,
        bend=50,
        dye=True,
    )
    g.tube(
        curve(
            [
                (-0.143, 0.29, 0),
                (-0.12, 0.22, 0.1),
                (0, 0.17, 0.152),
                (0.12, 0.22, 0.1),
                (0.143, 0.29, 0),
            ],
            22,
        ),
        0.0022,
        STEEL,
        "steel",
        sides=6,
    )
    g.at(0, 0.158, 0.153).box(0.09, 0.018, 0.014, "ffffff", "plastic", r=0.005, dye=True)
    return g


def paint_small():
    """A litre tin with a pressed lid."""
    g = Good("paint_small")
    g.lathe(
        [
            (0.0001, 0),
            (0.052, 0),
            (0.054, 0.003),
            (0.052, 0.006),
            (0.052, 0.118),
            (0.054, 0.121),
            (0.054, 0.126),
            (0.049, 0.127),
            (0.046, 0.121),
            (0.0001, 0.121),
        ],
        STEEL,
        "steel",
        seg=44,
        bend=50,
    )
    g.lathe(
        [(0.0526, 0.009), (0.0526, 0.115)], "ffffff", "paper", seg=44, uv="wrap", print_="paint"
    )
    return g


def tap():
    """A basin mixer in chrome."""
    g = Good("tap")
    g.lathe(
        [
            (0.0001, 0),
            (0.028, 0),
            (0.028, 0.006),
            (0.021, 0.01),
            (0.021, 0.1),
            (0.018, 0.108),
            (0.0001, 0.112),
        ],
        STEEL,
        "chrome",
        seg=24,
        bend=50,
    )
    g.at().tube(
        curve([(0, 0.075, 0.01), (0, 0.1, 0.05), (0, 0.105, 0.1), (0, 0.085, 0.125)], 14),
        [0.014, 0.012, 0.011, 0.012],
        STEEL,
        "chrome",
        sides=12,
    )
    g.at(0, 0.112, 0.0, rx=-14).box(0.022, 0.012, 0.075, STEEL, "chrome", r=0.005, seg=2)
    return g


def tap_garden():
    """A brass tap with its cross handle, as it hangs on the board."""
    g = Good("tap_garden")
    g.at(0, 0.04, -0.03, rx=90).lathe(
        [
            (0.0001, 0),
            (0.013, 0),
            (0.013, 0.02),
            (0.019, 0.02),
            (0.019, 0.03),
            (0.014, 0.03),
            (0.013, 0.06),
        ],
        BRASS,
        "brass",
        seg=16,
        bend=50,
    )
    g.at().tube(
        curve([(0, 0.04, 0.02), (0, 0.042, 0.045), (0, 0.02, 0.062), (0, 0, 0.063)], 10),
        0.0125,
        BRASS,
        "brass",
        sides=12,
    )
    g.lathe(
        [
            (0.012, 0.045),
            (0.015, 0.05),
            (0.015, 0.062),
            (0.005, 0.066),
            (0.005, 0.08),
            (0.0001, 0.081),
        ],
        BRASS,
        "brass",
        seg=14,
        bend=50,
    )
    g.at(0, 0.074, 0).box(0.06, 0.009, 0.011, "b3261c", "enamel", r=0.004, seg=2)
    return g


def toilet():
    """A close-coupled pan and cistern."""
    g = Good("toilet", reach=0.2)

    def pan(p):
        q = p * [1, 1, 0.78]
        a = drum(q, (0, 0.36, 0.09), (0, 0.4, 0.09), 0.185, 0.02)
        b = limb(q, (0, 0.33, 0.05), (0, 0.08, 0.0), 0.15, 0.09)
        c = block(p, (0, 0.045, -0.02), (0.1, 0.045, 0.19), 0.03)
        d = union(union(a, b, 0.05), c, 0.05)
        return -union(-d, ellipsoid(q, (0, 0.42, 0.1), (0.135, 0.17, 0.135)), 0.01)

    g.sculpt(pan, (-0.21, -0.005, -0.24), (0.21, 0.42, 0.38), 0.009, "f4f5f3", "glaze", faces=2200)
    g.at(0, 0.4, -0.25).box(0.4, 0.36, 0.17, "f4f5f3", "glaze", r=0.03, seg=3)
    g.at(0, 0.755, -0.25).box(0.42, 0.03, 0.19, "f4f5f3", "glaze", r=0.012, seg=3)
    g.at(0, 0.785, -0.25).lathe(
        [(0.0001, 0.008), (0.022, 0.007), (0.024, 0)], STEEL, "chrome", seg=18
    )
    g.at(0, 0.392, 0.1).box(0.37, 0.028, 0.42, "fbfbfa", "plastic", r=0.013, seg=3)
    return g


def washbasin():
    """A basin on its pedestal, with a tap."""
    g = Good("washbasin", reach=0.2)

    def bowl(p):
        a = ellipsoid(p, (0, 0.82, 0), (0.27, 0.13, 0.21))
        a = np.maximum(
            union(a, block(p, (0, 0.79, -0.13), (0.24, 0.045, 0.08), 0.03), 0.03), p[..., 1] - 0.83
        )
        a = -union(-a, ellipsoid(p, (0, 0.85, 0.035), (0.205, 0.115, 0.135)), 0.012)
        b = limb(p, (0, 0.03, -0.05), (0, 0.72, -0.05), 0.1, 0.075)
        return np.maximum(union(a, b, 0.04), -p[..., 1])

    g.sculpt(bowl, (-0.29, -0.005, -0.24), (0.29, 0.85, 0.23), 0.011, "f4f5f3", "glaze", faces=2200)
    g.copy(tap(), y=0.828, z=-0.145)
    return g


def tile_stand():
    """Four big tiles leaning in a sample rack."""
    g = Good("tile_stand", reach=0.2)
    for s in (-1, 1):
        g.tube(
            [(s * 0.24, 0.0, 0.16), (s * 0.24, 0.0, -0.2), (s * 0.24, 0.62, -0.26)],
            0.012,
            "3a3e44",
            "enamel",
            sides=8,
        )
    g.at(0, 0.03, 0.0).box(0.5, 0.02, 0.32, "3a3e44", "enamel", r=0.004)
    for k in range(4):
        g.at(0, 0.05, 0.11 - k * 0.055, rx=-8).box(
            0.46,
            0.46 + 0.03 * k,
            0.012,
            "ffffff",
            "glaze",
            r=0.002,
            prints=dict(front=("tile", (0, 0, 2, 2))),
        )
    return g


def tile_box():
    """A carton of tiles with one laid on top."""
    g = Good("tile_box")
    g.box(0.31, 0.13, 0.31, "b98f5f", "paper", r=0.003, seg=2)
    g.at(0, 0.13, 0).box(
        0.3, 0.01, 0.3, "ffffff", "glaze", r=0.001, prints=dict(top=("tile", (0, 0, 1, 1)))
    )
    g.at(0, 0.03, 0.1555).box(
        0.2, 0.07, 0.001, "ffffff", "paper", r=0.0003, prints=dict(front=("tile", (0, 0, 1, 0.4)))
    )
    return g


def hammer():
    g = Good("hammer", hangs=True)
    g.tube(
        [(0, -0.01, 0), (0, -0.16, 0), (0, -0.3, 0)],
        [0.009, 0.0105, 0.0145],
        "b98a50",
        "wood",
        sides=14,
        n=8,
        flat=1.3,
    )
    g.at(0.035, -0.025, 0, rz=90).lathe(
        [(0.0001, -0.0), (0.013, 0), (0.0135, 0.018), (0.009, 0.026), (0.012, 0.06)],
        STEEL,
        "steel",
        seg=16,
    )
    g.at(-0.02, -0.036, 0).box(0.045, 0.024, 0.024, STEEL, "steel", r=0.004)
    for s in (-1, 1):
        g.at().tube(
            curve(
                [
                    (-0.035, -0.022, s * 0.005),
                    (-0.06, -0.026, s * 0.009),
                    (-0.08, -0.045, s * 0.013),
                ],
                8,
            ),
            [0.0075, 0.006, 0.003],
            STEEL,
            "steel",
            sides=8,
            flat=0.6,
        )
    return g


def pliers():
    g = Good("pliers", hangs=True)
    for s in (-1, 1):
        o = np.array(
            [
                (s * 0.001, 0),
                (s * 0.011, -0.004),
                (s * 0.017, -0.05),
                (s * 0.006, -0.068),
                (s * 0.001, -0.05),
            ]
        )
        g.at(0, 0, 0).plate(o, 0.01, STEEL, "steel", bevel=0.0015)
        g.tube(
            curve(
                [
                    (s * 0.008, -0.062, 0),
                    (s * 0.028, -0.1, 0),
                    (s * 0.026, -0.15, 0),
                    (s * 0.02, -0.19, 0),
                ],
                14,
            ),
            [0.007, 0.0085, 0.0085, 0.007],
            "ffffff",
            "rubber",
            sides=14,
            dye=True,
        )
    g.at(0, -0.058, 0, rx=90).lathe(
        [(0.0001, -0.008), (0.011, -0.008), (0.012, 0), (0.011, 0.008), (0.0001, 0.008)],
        STEEL,
        "steel",
        seg=16,
    )
    return g


def spanners():
    """Six spanners from small to large on their clip."""
    g = Good("spanners", hangs=True)
    for k in range(6):
        l = 0.1 + k * 0.022
        x = (k - 2.5) * 0.028
        w = 0.005 + k * 0.0007
        for y, s in ((-0.012, 1), (-l, -1)):
            a = np.radians(np.linspace(35, 325, 24)) + (np.pi / 2 if s > 0 else -np.pi / 2)
            r = w * 1.9
            ring = np.stack([np.cos(a) * r, np.sin(a) * r], 1)
            jaw = np.stack([np.cos(a[::-1]) * r * 0.5, np.sin(a[::-1]) * r * 0.5], 1)
            g.at(x, y, 0).plate(np.vstack([ring, jaw]), 0.006, STEEL, "steel")
        g.at(x, -l + w, 0).box(w * 1.5, l - 0.012 - 2 * w, 0.0045, STEEL, "steel", r=0.0015)
    g.at(0, -0.035, -0.003).box(0.18, 0.02, 0.005, "c8202a", "plastic", r=0.002)
    return g


def saw():
    g = Good("saw", hangs=True)
    n = 40
    teeth = [(-0.02 - 0.05 * (1 - k / n) + 0.0, -0.4 + 0.36 * k / n) for k in range(n)]
    teeth = [(x - (0.004 if k % 2 else 0), y) for k, (x, y) in enumerate(teeth)]
    g.plate(np.array([(0.05, -0.4), (0.03, -0.04), *teeth[::-1]]), 0.0016, STEEL, "steel")
    g.at(0, -0.4, 0)
    hole = curve(
        [
            (-0.055, -0.41, 0),
            (-0.06, -0.47, 0),
            (-0.02, -0.52, 0),
            (0.04, -0.5, 0),
            (0.055, -0.44, 0),
            (0.05, -0.4, 0),
            (-0.055, -0.41, 0),
        ],
        28,
    )
    g.at().tube(hole, 0.0125, "9a6234", "wood", sides=14, flat=1.0)
    return g


def drill():
    """A power drill."""
    g = Good("drill")

    def body(p):
        a = drum(p, (-0.03, 0.17, 0), (0.09, 0.17, 0), 0.036, 0.012)
        b = limb(p, (-0.005, 0.15, 0), (-0.03, 0.045, 0), 0.02, 0.021)
        c = block(p, (-0.032, 0.02, 0), (0.05, 0.02, 0.03), 0.008)
        return union(union(a, b, 0.015), c, 0.01)

    g.sculpt(
        body,
        (-0.09, -0.005, -0.045),
        (0.12, 0.215, 0.045),
        0.0045,
        "ffffff",
        "plastic",
        faces=1300,
        dye=True,
    )
    g.at(0.09, 0.17, 0, rz=-90).lathe(
        [
            (0.026, 0),
            (0.026, 0.012),
            (0.021, 0.016),
            (0.02, 0.045),
            (0.008, 0.058),
            (0.0001, 0.058),
        ],
        INK,
        "plastic",
        seg=18,
        bend=50,
    )
    g.lathe([(0.0035, 0.055), (0.0035, 0.12), (0.0001, 0.125)], STEEL, "chrome", seg=8)
    g.at(0.022, 0.12, 0).box(0.012, 0.03, 0.016, "c8202a", "plastic", r=0.004)
    return g


def wire_coil():
    """A coil of electric wire on its card reel, upright."""
    g = Good("wire_coil")
    o = g.at(0, 0.085, 0, rx=90)
    for s in (-1, 1):
        o.lathe(
            [(0.0001, s * 0.034), (0.085, s * 0.034), (0.085, s * 0.037), (0.0001, s * 0.037)][::s],
            "d8b070",
            "paper",
            seg=30,
        )
    o = g.at(0, 0.085, 0, rx=90)
    prof = []
    for k in range(13):
        y = -0.032 + k * 0.00533
        prof += [(0.0695, y - 0.0026), (0.072, y)]
    o.lathe(prof, "ffffff", "plastic", seg=32, dye=True, bend=400)
    g.at(0, 0.055, 0.038).box(
        0.07, 0.06, 0.0006, "ffffff", "paper", r=0.0002, prints=dict(front=("gear", (0, 0.3, 1, 1)))
    )
    return g


def padlock():
    g = Good("padlock")
    g.box(0.052, 0.046, 0.021, BRASS, "brass", r=0.004, seg=2)
    g.tube(
        curve(
            [
                (-0.017, 0.044, 0),
                (-0.017, 0.066, 0),
                (0, 0.084, 0),
                (0.017, 0.066, 0),
                (0.017, 0.044, 0),
            ],
            16,
        ),
        0.0042,
        STEEL,
        "chrome",
        sides=12,
    )
    g.at(0, 0.018, 0.0108, rx=90).lathe(
        [(0.0001, 0.0003), (0.006, 0.0002), (0.0065, 0)], "4a3a20", "brass", seg=12
    )
    return g


def switches():
    """A white switchboard with its sockets."""
    g = Good("switches")
    g.box(0.15, 0.09, 0.012, "f3f3ef", "plastic", r=0.004, seg=2)
    for k in range(3):
        g.at(-0.05 + k * 0.026, 0.025, 0.007, rx=6 if k % 2 else -6).box(
            0.02, 0.04, 0.006, "fbfbf8", "plastic", r=0.002, seg=2
        )
    for dx, dy in ((0, 0.012), (-0.011, -0.007), (0.011, -0.007)):
        g.at(0.045 + dx, 0.043 + dy, 0.0063, rx=90).lathe(
            [(0.0001, 0.0004), (0.0038, 0.0003)], INK, "plastic", seg=10
        )
    return g


def bulb():
    """A lamp in its open carton sleeve."""
    g = Good("bulb")
    g.lathe([(0.0001, 0), (0.008, 0.002), (0.0125, 0.006), (0.013, 0.026)], STEEL, "steel", seg=16)
    g.lathe([(0.013, 0.026), (0.02, 0.045), (0.024, 0.055)], WHITE, "plastic", seg=20)
    g.lathe(
        soften([(0.024, 0.055), (0.031, 0.085), (0.024, 0.108), (0.0001, 0.115)], 2),
        "fbf6e6",
        "glaze",
        seg=22,
    )
    return g


def tyre(name="tyre", r=0.31, w=0.095, hole=0.2, block_=0.026):
    """A tyre lying on its side: tread blocks, lettered wall, a paper band."""
    g = Good(name, reach=0.15)
    k = (r - hole) / 0.11
    prof = curve(
        [
            (hole, 0.012 * k),
            (hole + 0.035 * k, 0.002),
            (r - 0.022 * k, 0.012 * k),
            (r - 0.004, 0.028 * k),
        ],
        10,
    )
    top = prof[::-1] * [1, -1] + [0, w * 2]
    side = np.vstack([prof, top])
    g.lathe(side, "202124", "rubber", seg=60, bend=70)
    g.lathe(
        [(hole, w * 2 - 0.012 * k), (hole + 0.006, w), (hole, 0.012 * k)],
        "17181a",
        "rubber",
        seg=40,
    )
    n = int(2 * np.pi * r / (block_ * 1.45))
    for a in np.arange(n) * 2 * np.pi / n:
        for j in range(3):
            b = a + (j % 2) * np.pi / n
            g.at(
                np.sin(b) * r, w + (j - 1) * (w * 0.55) - w * 0.22, np.cos(b) * r, ry=np.degrees(b)
            )
            brick(g, block_, w * 0.44, 0.011, "26272a", "rubber")
    for a0, a1 in ((0.4, 1.3), (3.5, 4.6)):
        a = np.linspace(a0, a1, 14)
        for i, c in enumerate(a):
            if i % 5 == 4:
                continue
            q = (hole + r) / 2
            g.at(np.sin(c) * q, w * 2 - 0.0035, np.cos(c) * q, ry=np.degrees(c))
            brick(g, 0.013, 0.002, 0.018, "8f9194", "rubber")
    return g


def tyre_bike():
    return tyre("tyre_bike", 0.29, 0.05, 0.225, 0.02)


def wheel():
    """An alloy wheel, face up."""
    g = Good("alloy", reach=0.15)
    g.lathe(
        [
            (0.19, 0.0),
            (0.2, 0.006),
            (0.185, 0.03),
            (0.18, 0.14),
            (0.2, 0.165),
            (0.2, 0.175),
            (0.188, 0.172),
            (0.172, 0.15),
            (0.17, 0.03),
        ],
        STEEL,
        "chrome",
        seg=48,
        bend=60,
    )
    g.lathe([(0.0001, 0.14), (0.035, 0.14), (0.045, 0.13), (0.045, 0.09)], STEEL, "chrome", seg=24)
    for k in range(5):
        a = k * 1.2566
        for e in (-0.13, 0.13):
            p = [
                (np.sin(a + e * t * 1.2) * q, y, np.cos(a + e * t * 1.2) * q)
                for t, q, y in ((0.4, 0.035, 0.122), (0.7, 0.1, 0.136), (1.0, 0.176, 0.146))
            ]
            g.at().tube(curve(p, 8), [0.013, 0.011, 0.013], "d8dbdd", "steel", sides=8)
        g.at(np.sin(a + 0.63) * 0.03, 0.139, np.cos(a + 0.63) * 0.03).lathe(
            [(0.0001, 0.003), (0.0055, 0.002), (0.006, 0)], "3a3e44", "steel", seg=6
        )
    return g


def oil_can():
    """Engine oil in a handled bottle."""
    g = Good("oil_can")

    def body(p):
        a = block(p, (0, 0.1, 0), (0.06, 0.1, 0.032), 0.012)
        b = block(p, (-0.022, 0.215, 0), (0.024, 0.03, 0.024), 0.012)
        d = union(a, b, 0.012)
        return -union(-d, limb(p, (0.035, 0.155, 0), (0.035, 0.185, 0), 0.011) + 0 * d, 0.004)

    g.sculpt(
        body,
        (-0.07, -0.004, -0.04),
        (0.07, 0.25, 0.04),
        0.0042,
        "ffffff",
        "plastic",
        faces=900,
        dye=True,
    )
    g.at(-0.022, 0.243, 0).lathe(
        [(0.017, 0), (0.017, 0.02), (0.0001, 0.022)], INK, "plastic", seg=16
    )
    g.at(0, 0.025, 0.0325).box(
        0.1, 0.1, 0.0008, "ffffff", "paper", r=0.0003, prints=dict(front="gear")
    )
    return g


def helmet_bike():
    """A full-face motorcycle helmet."""
    g = Good("helmet_bike")

    def shell(p):
        a = ellipsoid(p, (0, 0.14, -0.01), (0.125, 0.135, 0.145))
        b = block(p, (0, 0.05, 0.065), (0.085, 0.045, 0.085), 0.045)
        d = np.maximum(union(a, b, 0.04), 0.008 - p[..., 1])
        d = -union(-d, block(p, (0, 0.145, 0.14), (0.098, 0.047, 0.085), 0.025), 0.006)
        return -union(-d, ellipsoid(p, (0, 0.02, -0.01), (0.09, 0.1, 0.1)), 0.004)

    g.sculpt(
        shell,
        (-0.135, 0.0, -0.165),
        (0.135, 0.285, 0.17),
        0.006,
        "ffffff",
        "enamel",
        faces=2300,
        dye=True,
    )

    def visor(u, v):
        a = (u - 0.5) * 2.1
        y = 0.095 + v * 0.1
        k = np.sqrt(np.clip(1 - ((y - 0.14) / 0.135) ** 2, 0.1, 1))
        return np.sin(a) * 0.122 * k, y, -0.01 + np.cos(a) * 0.141 * k

    g.at().sheet(visor, 18, 6, "1a222c", "liquid")
    for s in (-1, 1):
        g.at(s * 0.118, 0.145, 0.03, rz=-s * 90).lathe(
            [(0.018, 0), (0.017, 0.008), (0.0001, 0.009)], INK, "plastic", seg=16
        )
    return g


def chain_set():
    """A sprocket, its chain and two brake discs on hooks."""
    g = Good("chain_set", hangs=True)
    a = np.linspace(0, 2 * np.pi, 73)
    r = 0.09 + 0.006 * (np.arange(73) % 2)
    rim = np.stack([np.sin(a) * r, np.cos(a) * r - 0.1], 1)[:-1]
    g.plate(rim, 0.006, "8f9396", "steel", bevel=0.0012)
    for k in range(6):
        b = k * 1.0472
        g.at(np.sin(b) * 0.055, np.cos(b) * 0.055 - 0.1, 0.0032, rx=90).lathe(
            [(0.0001, 0.0002), (0.016, 0.0001)], "2a2420", "steel", seg=14
        )
    g.at(0, -0.1, 0.0035, rx=90).lathe(
        [(0.0001, 0.0002), (0.022, 0.0001)], "2a2420", "steel", seg=18
    )
    line = curve(
        [
            (-0.03, 0.0, 0.012),
            (-0.05, -0.2, 0.012),
            (0, -0.36, 0.012),
            (0.05, -0.2, 0.012),
            (0.03, 0.0, 0.012),
        ],
        64,
    )
    for k, (p, q) in enumerate(zip(line[:-1], line[1:], strict=True)):
        d = q - p
        ang = np.degrees(np.arctan2(d[1], d[0]))
        g.at(*((p + q) / 2), rz=ang)
        thick, hue = (0.009, "b08a4a") if k % 2 else (0.006, "8f9396")
        brick(g, np.linalg.norm(d) * 1.1, 0.006, thick, hue, "steel")
    return g


def headlight():
    g = Good("headlight")
    g.at(0, 0.08, 0, rx=90).lathe(
        [
            (0.0001, -0.07),
            (0.04, -0.06),
            (0.075, -0.01),
            (0.082, 0.0),
            (0.082, 0.012),
            (0.076, 0.014),
        ],
        STEEL,
        "chrome",
        seg=56,
        bend=60,
    )
    g.lathe([(0.077, 0.012), (0.05, 0.022), (0.0001, 0.027)], "e8eef0", "liquid", seg=56)
    return g


def battery():
    """A lead battery, its terminals and carrying strap."""
    g = Good("battery")
    g.box(0.24, 0.17, 0.17, "1b1c20", "plastic", r=0.004)
    g.at(0, 0.165, 0).box(0.246, 0.035, 0.176, "ffffff", "plastic", r=0.004, dye=True)
    for k in range(6):
        g.at((k - 2.5) * 0.034, 0.2, 0.03).lathe(
            [(0.0001, 0.006), (0.011, 0.005), (0.012, 0)], INK, "plastic", seg=12
        )
    for s in (-1, 1):
        g.at(s * 0.09, 0.2, -0.05).lathe(
            [(0.0001, 0.018), (0.008, 0.018), (0.0095, 0)], "9a9da0", "steel", seg=12
        )
        g.at(s * 0.09, 0.2, -0.05).lathe(
            [(0.0125, 0.004), (0.0125, 0)], "c8202a" if s > 0 else "26282c", "plastic", seg=12
        )
    g.at().tube(
        curve([(-0.122, 0.185, 0), (-0.09, 0.225, 0.0), (0.09, 0.225, 0.0), (0.122, 0.185, 0)], 14),
        0.006,
        INK,
        "nylon",
        sides=6,
        flat=0.5,
    )
    g.at(0, 0.035, 0.0855).box(
        0.17, 0.1, 0.001, "ffffff", "paper", r=0.0003, prints=dict(front=("gear", (0, 0.1, 1, 0.8)))
    )
    return g


def inverter():
    """A home inverter with its meter lights."""
    g = Good("inverter")
    g.box(0.32, 0.16, 0.28, "e6e8e8", "enamel", r=0.012, seg=2)
    g.at(0, 0.02, 0.139).box(0.3, 0.12, 0.01, "ffffff", "plastic", r=0.006, dye=True)
    g.at(-0.05, 0.075, 0.1445).box(0.11, 0.045, 0.002, "7fd0e8", "screen", r=0.001)
    for k in range(4):
        g.at(0.045 + k * 0.024, 0.098, 0.1455).ball(
            0.004, 0.004, 0.002, ["4be07a", "f2c62e", "e2442c", "4be07a"][k], "screen", 8, 5
        )
    g.at(0.08, 0.05, 0.144, rx=90).lathe(
        [(0.0001, 0.012), (0.014, 0.011), (0.016, 0)], INK, "plastic", seg=16
    )
    for k in range(9):
        g.at(0.161, 0.04 + k * 0.01, -0.03).box(0.002, 0.004, 0.13, "8a8f92", "enamel", r=0.0005)
    return g


def solar():
    """A solar panel leaning back."""
    g = Good("solar", reach=0.2)
    o = g.at(0, 0, 0, rx=-12)
    o.box(0.62, 1.1, 0.03, STEEL, "steel", r=0.002)

    for r in range(7):
        for k in range(4):
            g.at(0, 0, 0, rx=-12)
            base = g._at + g._turn @ np.array([(k - 1.5) * 0.147, 0.02 + r * 0.1525, 0.0155])
            g._at = base
            g.box(0.139, 0.1455, 0.001, "12203f", "liquid", r=0.0004)
    return g


def stove():
    """A two-burner gas stove."""
    g = Good("stove")
    g.box(0.62, 0.075, 0.34, STEEL, "steel", r=0.006, seg=2)
    g.at(0, 0.075, -0.0).box(0.6, 0.006, 0.31, "15181b", "liquid", r=0.002)
    for s in (-1, 1):
        o = g.at(s * 0.155, 0.081, -0.01)
        o.lathe(
            [(0.0001, 0.012), (0.036, 0.012), (0.04, 0.006), (0.05, 0.0)],
            BRASS,
            "brass",
            seg=26,
            bend=50,
        )
        for k in range(4):
            a = k * np.pi / 2 + 0.785
            g.at().tube(
                [
                    (s * 0.155 + np.sin(a) * 0.035, 0.103, -0.01 + np.cos(a) * 0.035),
                    (s * 0.155 + np.sin(a) * 0.098, 0.103, -0.01 + np.cos(a) * 0.098),
                    (s * 0.155 + np.sin(a) * 0.102, 0.08, -0.01 + np.cos(a) * 0.102),
                ],
                0.0045,
                INK,
                "enamel",
                sides=6,
            )
        g.at(s * 0.155, 0.036, 0.17, rx=90).lathe(
            [(0.022, 0), (0.021, 0.018), (0.0001, 0.02)], INK, "plastic", seg=18
        )
    return g


def gas_bottle():
    """A household gas cylinder with its collar and foot ring."""
    g = Good("gas_bottle", reach=0.2)
    g.lathe([(0.125, 0.0), (0.125, 0.045)], "ffffff", "enamel", seg=36, dye=True)
    g.lathe(
        soften(
            [
                (0.0001, 0.03),
                (0.1, 0.035),
                (0.155, 0.075),
                (0.16, 0.13),
                (0.16, 0.4),
                (0.15, 0.46),
                (0.09, 0.51),
                (0.0001, 0.525),
            ],
            1,
        ),
        "ffffff",
        "enamel",
        seg=44,
        dye=True,
    )
    g.lathe([(0.161, 0.262), (0.1625, 0.265), (0.161, 0.268)], "ffffff", "enamel", seg=44, dye=True)
    a = np.linspace(-2.5, 2.5, 26)
    rows = [np.stack([np.sin(a) * 0.09, 0 * a + y, -np.cos(a) * 0.09], 1) for y in (0.505, 0.6)]
    g.at().grid(np.array(rows), "ffffff", "enamel", dye=True, both=True)
    g.at(0, 0.52, 0).lathe(
        [
            (0.022, 0),
            (0.018, 0.015),
            (0.012, 0.02),
            (0.012, 0.05),
            (0.016, 0.05),
            (0.016, 0.062),
            (0.0001, 0.064),
        ],
        BRASS,
        "brass",
        seg=16,
        bend=50,
    )
    return g


def bucket():
    g = Good("bucket")
    g.lathe(
        [
            (0.0001, 0),
            (0.1, 0),
            (0.135, 0.24),
            (0.142, 0.243),
            (0.142, 0.25),
            (0.133, 0.25),
            (0.098, 0.008),
            (0.0001, 0.008),
        ],
        "ffffff",
        "plastic",
        seg=36,
        dye=True,
        bend=50,
    )
    g.at().tube(
        curve(
            [
                (-0.14, 0.235, 0),
                (-0.11, 0.17, 0.09),
                (0, 0.13, 0.135),
                (0.11, 0.17, 0.09),
                (0.14, 0.235, 0),
            ],
            20,
        ),
        0.0025,
        STEEL,
        "steel",
        sides=6,
    )
    return g


def broom():
    """A grass broom, bound at the neck."""
    g = Good("broom")
    rng = np.random.default_rng(6)
    for k in range(70):
        a, r = rng.uniform(0, 6.28), rng.uniform(0, 1) ** 0.5
        x, z = np.sin(a) * r, np.cos(a) * r
        long = rng.uniform(0.92, 1.0)
        c = ["c9a24c", "b98f3c", "d8b866"][k % 3]
        g.tube(
            curve(
                [
                    (x * 0.012, 0.0, z * 0.012),
                    (x * 0.013, 0.42, z * 0.013),
                    (x * 0.05 + 0.02, 0.72 * long, z * 0.028),
                    (x * 0.12 + 0.05, 1.0 * long, z * 0.05),
                ],
                7,
            ),
            [0.003, 0.003, 0.0032, 0.0012],
            c,
            "wood",
            sides=4,
            caps=False,
        )
    g.lathe([(0.0001, -0.0), (0.017, 0), (0.018, 0.3), (0.016, 0.42)], "b3261c", "plastic", seg=14)
    return g


def water_tank():
    """A ribbed black roof tank."""
    g = Good("water_tank", reach=0.25)
    r = 0.36
    prof = [(0.0001, 0), (r, 0), (r + 0.01, 0.02)]
    for k in range(5):
        y = 0.05 + k * 0.13
        prof += [(r, y), (r, y + 0.07), (r + 0.016, y + 0.085), (r + 0.016, y + 0.11)]
    prof += [
        (r, 0.74),
        (r * 0.9, 0.82),
        (r * 0.5, 0.88),
        (r * 0.46, 0.885),
        (r * 0.46, 0.92),
        (r * 0.42, 0.935),
        (0.0001, 0.94),
    ]
    g.lathe(prof, "ffffff", "plastic", seg=52, dye=True, bend=55)
    g.at(0, 0.36, r + 0.004).sheet(
        lambda u, v: (
            np.sin((u - 0.5) * 1.1) * (r + 0.02),
            (v - 0.5) * 0.24,
            np.cos((u - 0.5) * 1.1) * (r + 0.02) - r,
        ),
        10,
        1,
        "ffffff",
        "paper",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="paint",
    )
    return g


def pipes():
    """A bundle of lengths of plastic pipe, standing."""
    g = Good("pipes", reach=0.1)
    rng = np.random.default_rng(3)
    k = 0
    for r, c in (
        (0.045, "8d9499"),
        (0.045, "8d9499"),
        (0.03, "f1efe8"),
        (0.03, "f1efe8"),
        (0.03, "2f6fb0"),
        (0.022, "f1efe8"),
        (0.022, "d8702a"),
        (0.045, "f1efe8"),
    ):
        x, z = (k % 4 - 1.5) * 0.085, (k // 4) * -0.085
        long = rng.uniform(1.75, 2.1)
        tilt = rng.uniform(-0.03, 0.03)
        a, b = (x, 0.001, z), (x * 0.8 + tilt, long, z - 0.09)
        g.tube([a, b], r, c, "plastic", sides=24, caps=False)
        g.tube([b, a], r * 0.86, "2a2d30", "plastic", sides=24)
        k += 1
    return g


def banana():
    """A hand of bananas, hung by its stalk."""
    g = Good("banana", hangs=True)
    g.tube(curve([(0, 0, 0), (0.004, -0.06, 0)], 4), 0.009, "7a7a3a", "wood", sides=8)
    rng = np.random.default_rng(1)

    def skin_(p, _n, _uv):
        t = smooth(0.35, 0.75, noise(p, 60, 4))[:, None] * 0.35
        return np.array([0.93, 0.74, 0.16]) * (1 - t) + np.array([0.5, 0.3, 0.08]) * t

    for row, (y, n, k) in enumerate(((-0.05, 6, 1.0), (-0.075, 5, 0.86))):
        for i in range(n):
            a = (i - (n - 1) / 2) * 0.42
            s, c = np.sin(a), np.cos(a) * (1 if row == 0 else 0.7) + 0.2
            q = rng.uniform(0.94, 1.05) * k
            line = curve(
                [
                    (0, y, 0),
                    (s * 0.05 * q, y - 0.012, c * 0.045 * q),
                    (s * 0.085 * q, y - 0.07 * q, c * 0.075 * q),
                    (s * 0.085 * q, y - 0.15 * q, c * 0.07 * q),
                ],
                12,
            )
            g.tube(
                line,
                [0.006, 0.0135, 0.017, 0.0165, 0.012, 0.0045],
                skin_,
                "plastic",
                sides=7,
                value=0.55,
            )
    return g


def water_jar():
    """A twenty litre drinking-water jar."""
    g = Good("water_jar", reach=0.15)
    prof = [(0.0001, 0), (0.125, 0), (0.135, 0.02)]
    for k in range(3):
        y = 0.05 + k * 0.095
        prof += [(0.135, y), (0.135, y + 0.05), (0.127, y + 0.062), (0.127, y + 0.08)]
    prof += [(0.135, 0.345), (0.12, 0.39), (0.05, 0.425), (0.028, 0.44), (0.028, 0.475)]
    g.lathe(prof, "4f9fd8", "liquid", seg=40, bend=60)
    g.lathe([(0.031, 0.455), (0.031, 0.488), (0.0001, 0.491)], "1f5fae", "plastic", seg=20)
    return g


def chowmein():
    """A plate of fried noodles."""
    g = Good("chowmein")
    g.lathe(
        [(0.0001, 0.0), (0.075, 0), (0.12, 0.016), (0.122, 0.018), (0.075, 0.005), (0.0001, 0.005)],
        "f3f1ea",
        "glaze",
        seg=34,
        bend=50,
    )
    rng = np.random.default_rng(8)
    for k in range(46):
        a, r = rng.uniform(0, 6.28), 0.07 * rng.uniform(0, 1) ** 0.6
        p = np.array([np.sin(a) * r, 0, np.cos(a) * r])
        pts = [
            p
            + np.array(
                [
                    rng.uniform(-0.035, 0.035),
                    0.012 + (0.04 * (1 - r / 0.08)) + rng.uniform(-0.004, 0.008),
                    rng.uniform(-0.035, 0.035),
                ]
            )
            for _ in range(4)
        ]
        g.tube(
            curve(pts, 9), 0.0021, ["d8922c", "c67a1e", "e2a848"][k % 3], "food", sides=5, value=0.8
        )
    for k in range(16):
        a, r = rng.uniform(0, 6.28), 0.06 * rng.uniform(0, 1) ** 0.5
        g.at(
            np.sin(a) * r,
            0.022 + 0.04 * (1 - r / 0.08),
            np.cos(a) * r,
            rx=rng.uniform(-40, 40),
            ry=rng.uniform(0, 180),
        ).box(
            0.018,
            0.003,
            0.005,
            ["3f8a2e", "d8562a", "7fae3a", "e8e0c4"][k % 4],
            "food",
            r=0.001,
            value=0.7,
        )
    return g


def cards():
    """Wedding cards fanned out in their tray."""
    g = Good("cards")
    g.box(0.2, 0.012, 0.16, "6a3f24", "wood", r=0.002)
    for k in range(6):
        c = ["b3121c", "d8a63a", "7a1a5a", "1f6a5a", "e8dcc0", "b3121c"][k]
        g.at((k - 2.5) * 0.012, 0.012, 0.05 - k * 0.022, rx=-24).box(
            0.11, 0.15, 0.003, c, "paper", r=0.0006, seg=2
        )
        g.at((k - 2.5) * 0.012, 0.012, 0.05 - k * 0.022, rx=-24)
        g._at = g._at + g._turn @ np.array([0, 0.045, 0.002])
        g.box(0.06, 0.06, 0.0006, "e8b83a", "foil", r=0.0002)
    return g


def umbrella():
    """A furled umbrella on its strap."""
    g = Good("umbrella", hangs=True)
    g.tube(
        curve(
            [
                (0, 0, 0),
                (0.0, -0.02, 0),
                (0.028, -0.035, 0),
                (0.03, -0.005, 0.0),
                (0.012, 0.012, 0),
                (0, -0.01, 0),
                (0, -0.12, 0),
            ],
            26,
        ),
        0.009,
        "5a3420",
        "wood",
        sides=9,
    )
    pleat = lambda a, y: 1 + 0.13 * np.sin(a * 8 + y * 22)
    g.lathe(
        [
            (0.012, -0.12),
            (0.028, -0.15),
            (0.03, -0.3),
            (0.022, -0.55),
            (0.009, -0.74),
            (0.004, -0.78),
        ][::-1],
        "ffffff",
        "nylon",
        seg=40,
        dye=True,
        wide=pleat,
    )
    g.lathe([(0.032, -0.34), (0.032, -0.32)], "26282c", "nylon", seg=24)
    return g


GOODS = {
    f.__name__: f
    for f in (
        paint_tin, paint_small, tap, tap_garden, toilet, washbasin, tile_stand, tile_box, hammer,
        pliers, spanners, saw, drill, wire_coil, padlock, switches, bulb, tyre, tyre_bike,
        oil_can, helmet_bike, chain_set, headlight, battery, inverter, solar, stove, gas_bottle,
        bucket, broom, water_tank, pipes, banana, water_jar, chowmein, cards, umbrella,
    )
}  # fmt: skip
GOODS["alloy"] = wheel

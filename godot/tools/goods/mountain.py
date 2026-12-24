"""Clothes, boots and tools for the mountain, and the oxygen that goes up it."""

import numpy as np
from form import (
    Good,
    block,
    curve,
    cut,
    drum,
    ellipsoid,
    fbm,
    limb,
    noise,
    rgb,
    skin,
    smooth,
    union,
)

INK, STEEL, BRASS, WHITE, GREY = "1c1e21", "c9cdcf", "d0a64e", "f1efe8", "5a5f64"


def squarish(a, k):
    """The radius of a rounded square, 1 at its flats."""
    return 1 / (np.abs(np.sin(a)) ** k + np.abs(np.cos(a)) ** k) ** (1 / k)


def jacket():
    """A down jacket on its hanger: sewn-through baffles, stand-up collar, zip and cuffs."""
    g = Good("jacket", hangs=True, reach=0.1)
    ys = [-0.115, -0.13, -0.165, -0.22, -0.34, -0.52, -0.66, -0.72]
    ws = [0.062, 0.1, 0.19, 0.225, 0.235, 0.232, 0.238, 0.222]
    ds = [0.05, 0.055, 0.068, 0.085, 0.098, 0.1, 0.1, 0.088]
    pitch = 0.054

    def puff(y):
        return np.abs(np.sin((y + 0.17) / pitch * np.pi)) ** 0.55 * smooth(-0.13, -0.18, y)

    def torso(a, t):
        y = -0.72 + 0.605 * t
        w, d = np.interp(-y, -np.array(ys), ws), np.interp(-y, -np.array(ys), ds)
        k = squarish(a, 2.4)
        x, z = np.sin(a) * k, np.cos(a) * k
        fat = puff(y) * (0.018 + 0.006 * noise(np.stack([x * 3, y * 9, z * 2], 2), 2, 4))
        zip_ = np.exp(-((x * w / 0.016) ** 2)) * (np.cos(a) > 0)
        fat = fat * (1 - zip_) - 0.004 * zip_
        fold = 0.006 * np.sin(x * 9 + y * 6) * np.cos(y * 11)
        return x * (w + fat), y, z * (d + fat + fold)

    g.form(torso, 44, 46, "ffffff", "nylon", dye=True)
    # The dark inside, seen under the hem.
    g.form(
        lambda a, t: (np.sin(a) * 0.21 * (1 - t), -0.716 + 0.02 * t, np.cos(a) * 0.082 * (1 - t)),
        24,
        2,
        INK,
        "nylon",
        flip=True,
    )
    for s in (-1, 1):
        line = curve(
            [
                (s * 0.15, -0.178, 0),
                (s * 0.232, -0.245, 0.006),
                (s * 0.275, -0.42, 0.02),
                (s * 0.27, -0.62, 0.042),
                (s * 0.268, -0.68, 0.048),
            ],
            39,
        )
        run = np.linspace(0, 1, 39)
        r = (
            np.interp(run, [0, 0.12, 0.3, 0.6, 1], [0.03, 0.052, 0.064, 0.056, 0.048])
            + 0.011 * np.abs(np.sin(run * np.pi * 9.5)) ** 0.55
        )
        g.tube(line, r, "ffffff", "nylon", sides=13, dye=True)
        g.tube(
            [line[-1] + [0, 0.004, 0], line[-1] - [0, 0.028, -0.002]],
            [0.04, 0.037],
            INK,
            "knit",
            sides=16,
        )
    for k in range(2):
        y = -0.122 + 0.034 * k
        g.form(
            lambda a, t, y=y, k=k: (
                np.sin(a) * (0.066 - 0.002 * k + 0.008 * np.sin(np.pi * t) ** 0.6),
                y + 0.0355 * t,
                np.cos(a) * (0.052 - 0.001 * k + 0.008 * np.sin(np.pi * t) ** 0.6) + 0.004,
            ),
            26,
            6,
            "ffffff",
            "nylon",
            dye=True,
        )
    g.form(
        lambda a, t: (
            np.sin(a) * 0.064 * (1 - t),
            -0.05 - 0.03 * t,
            np.cos(a) * 0.05 * (1 - t) + 0.004,
        ),
        18,
        2,
        INK,
        "nylon",
    )
    front = [
        (0, y, np.interp(-y, -np.array(ys), ds) + 0.001) for y in np.linspace(-0.715, -0.13, 14)
    ]
    g.tube([*front, (0, -0.1, 0.066), (0, -0.056, 0.063)], 0.0065, INK, "plastic", sides=6, flat=1)
    g.at(0, -0.2, 0.093).box(0.008, 0.024, 0.004, STEEL, "chrome", r=0.0015).at()
    g.sheet(
        lambda u, v: (
            0.075 + u * 0.062,
            -0.283 + v * 0.05,
            0.1115 - 0.008 * u + 0.004 * np.sin(v * np.pi),
        ),
        4,
        4,
        WHITE,
        "cloth",
        uv=lambda u, v: np.stack([u, 0.04 + (1 - v) * 0.72], 2),
        print_="gear",
    )
    for s in (-1, 1):
        g.tube(
            [(s * 0.11, -0.56, 0.112), (s * 0.15, -0.46, 0.106)], 0.0045, INK, "plastic", sides=6
        )
    g.tube(
        curve(
            [
                (0, -0.07, 0),
                (0, -0.045, 0),
                (0.017, -0.032, 0),
                (0.015, -0.008, 0),
                (0, 0, 0),
                (-0.013, -0.009, 0),
            ],
            18,
        ),
        0.0019,
        STEEL,
        "chrome",
        sides=7,
    )
    return g


def boots():
    """High mountain boots, a pair a little apart, laced over a snow gaiter's cuff."""
    g = Good("boots")

    def last(p):
        toe = ellipsoid(p, (0, 0.052, 0.085), (0.05, 0.046, 0.082))
        foot = limb(p, (0, 0.06, -0.075), (0, 0.062, 0.05), 0.043, 0.046)
        shaft = limb(p, (0, 0.09, -0.052), (0, 0.27, -0.066), 0.05, 0.057)
        return union(union(toe, foot, 0.03), shaft, 0.045)

    def upper(p):
        d = np.maximum(
            last(p), np.maximum(0.024 - p[..., 1], p[..., 1] - 0.238 + 0.25 * (p[..., 2] + 0.06))
        )
        return cut(d, limb(p, (0, 0.17, -0.062), (0, 0.3, -0.067), 0.044, 0.048), 0.006)

    def sole(p):
        q = p * [1, 0, 1]
        d = limb(q, (0, 0, -0.076), (0.003, 0, 0.1), 0.044, 0.052)
        lug = np.maximum(
            np.abs(((p[..., 2] / 0.021) % 1) - 0.5) * 0.021 - 0.0033,
            np.maximum(p[..., 1] - 0.009, 0.012 - np.abs(p[..., 0])),
        )
        d = np.maximum(
            np.maximum(d, -p[..., 1]), p[..., 1] - 0.032 - 0.05 * np.clip(p[..., 2] - 0.09, 0, 1)
        )
        d = np.maximum(d, -np.maximum(np.abs(p[..., 2] + 0.022) - 0.011, p[..., 1] - 0.01))
        return np.maximum(d, -lug)

    def rand(p):
        wave = 0.05 + 0.02 * smooth(0.05, 0.13, p[..., 2]) + 0.016 * smooth(-0.06, -0.12, p[..., 2])
        return np.maximum(last(p) - 0.0048, np.maximum(0.024 - p[..., 1], p[..., 1] - wave))

    one = Good("one")
    box = (-0.07, -0.004, -0.15), (0.07, 0.262, 0.19)
    one.sculpt(upper, *box, 0.0035, "ffffff", "leather", faces=1500, dye=True)
    one.sculpt(rand, *box, 0.0028, INK, "rubber", faces=1300)
    one.sculpt(sole, *box, 0.003, "26272a", "rubber", faces=1500)
    for y in (0.205, 0.226):
        ring = [
            skin(
                lambda p: last(p) - 0.0015,
                (np.sin(a) * 0.12, y - 0.25 * np.cos(a) * 0.05, -0.062 + np.cos(a) * 0.12),
                (-np.sin(a), 0, -np.cos(a)),
            )
            for a in np.linspace(0, 2 * np.pi, 19)
        ]
        one.tube(ring, 0.0062, "33363a", "nylon", sides=6, caps=False)
    rows = [
        (0.097, 0.055),
        (0.11, 0.035),
        (0.13, 0.018),
        (0.152, 0.008),
        (0.174, 0.002),
        (0.194, -0.002),
    ]
    eye = []
    for y, z in rows:
        pair = []
        for s in (-1, 1):
            q = skin(last, (s * (0.021), y + 0.09, z + 0.09), (0, -0.7071, -0.7071))
            pair.append(q)
            one.at(*q).ball(0.0048, 0.0036, 0.0048, STEEL, "chrome", sides=8, rings=5).at()
        eye.append(pair)
    out = np.array([0, 0.004, 0.0045])
    for (a, b), (c, d) in zip(eye[:-1], eye[1:], strict=True):
        for p, q in ((a, d), (b, c)):
            mid = (p + q) / 2 + out * 1.7
            one.tube(curve([p + out, mid, q + out], 6), 0.0019, "e0a92c", "cloth", sides=5)
    p, q = eye[-1]
    for s in (-1, 1):
        k = (p + q) / 2 + [0, 0.004, 0.006]
        one.tube(
            curve(
                [
                    k,
                    k + [s * 0.018, 0.013, 0.008],
                    k + [s * 0.034, 0.0, 0.008],
                    k + [s * 0.014, -0.004, 0.006],
                    k,
                ],
                12,
            ),
            0.0019,
            "e0a92c",
            "cloth",
            sides=5,
        )
        one.tube(
            curve([k, k + [s * 0.01, -0.02, 0.011], k + [s * 0.024, -0.045, 0.012]], 7),
            0.0019,
            "e0a92c",
            "cloth",
            sides=5,
        )
    g.copy(one, x=-0.062, ry=4)
    g.copy(one, x=0.062, z=-0.006, ry=-7)
    return g


def sack_down():
    """A sleeping bag squeezed into its sack by four straps, lying across the shelf."""
    g = Good("sack_down")
    r, l = 0.105, 0.34

    def at(a, t):
        x = (t - 0.5) * l
        end = np.clip(1 - np.abs(t * 2 - 1) ** 7, 0, 1) ** 0.5
        strap = sum(np.exp(-(((x - s) / 0.011) ** 2)) for s in (-0.1, -0.034, 0.034, 0.1))
        q = np.stack([x, np.sin(a), np.cos(a)], 2)
        k = (
            r
            * end
            * (
                1
                + 0.035 * noise(q, 4, 3)
                - 0.055 * strap
                + 0.012 * np.sin(a * 11 + 9 * x) * (1 - strap)
            )
        )
        y = np.cos(a) * k
        return x, r * 0.9 + np.maximum(y, -r * 0.9), -np.sin(a) * k

    g.form(at, 40, 40, "ffffff", "nylon", dye=True, flip=True)
    for x in (-0.1, -0.034, 0.034, 0.1):
        a = np.linspace(0, 2 * np.pi, 33)
        ring = np.stack(
            [
                0 * a + x,
                r * 0.9 + np.maximum(np.cos(a) * r * 0.968, -r * 0.895),
                np.sin(a) * r * 0.968,
            ],
            1,
        )
        g.grid(np.stack([ring + [-0.009, 0, 0], ring + [0.009, 0, 0]]), INK, "cloth", wrap=True)
        g.at(x, r * 1.32, r * 0.9, rx=-28).box(
            0.026, 0.034, 0.008, INK, "plastic", r=0.003, seg=2
        ).at()
    g.sheet(
        lambda u, v: (
            (u - 0.5) * 0.048,
            r * 0.9 + np.sin(-0.55 + v * 0.62) * r * 1.0,
            np.cos(-0.55 + v * 0.62) * r * 1.035,
        ),
        3,
        6,
        WHITE,
        "cloth",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="gear",
    )
    for s in (-1, 1):
        g.tube(
            curve(
                [
                    (s * l * 0.49, r * 1.35, 0),
                    (s * (l / 2 + 0.02), r * 1.1, 0.0),
                    (s * l * 0.49, r * 0.6, 0),
                ],
                9,
            ),
            0.006,
            INK,
            "cloth",
            sides=6,
        )
    return g


def backpack():
    """An expedition pack: lid, side pockets, daisy chain, compression straps, ice-axe loops."""
    g = Good("backpack", reach=0.16)

    def body(p):
        x, y = p[..., 0], p[..., 1]
        lean = p - np.stack([0 * x, 0 * x, -0.02 * smooth(0, 0.6, y)], -1)
        d = block(lean, (0, 0.27, 0), (0.15 + 0.012, 0.265, 0.105), 0.075)
        d = (
            d
            + 0.007
            * np.sin(y * 40 + 2 * np.sin(x * 14))
            * np.exp(-(((y - 0.33) / 0.14) ** 2))
            * 0.6
        )
        return d + 0.004 * noise(p, 22, 3)

    def lid(p):
        return block(p, (0, 0.575, 0.0), (0.158, 0.06, 0.12), 0.05) + 0.004 * noise(p, 26, 5)

    def pocket(p):
        a = block(p, (0, 0.17, 0.115), (0.108, 0.135, 0.05), 0.042)
        b = block(p, (0.168, 0.12, 0), (0.028, 0.105, 0.066), 0.026)
        c = block(p, (-0.168, 0.12, 0), (0.028, 0.105, 0.066), 0.026)
        return np.minimum(a, np.minimum(b, c)) + 0.003 * noise(p, 30, 6)

    box = (-0.22, -0.01, -0.16), (0.22, 0.66, 0.19)
    g.sculpt(body, *box, 0.008, "ffffff", "nylon", faces=1500, dye=True)
    g.sculpt(lid, *box, 0.007, "ffffff", "nylon", faces=900, dye=True)
    g.sculpt(pocket, *box, 0.006, "3a3e44", "nylon", faces=1400)
    whole = lambda p: np.minimum(np.minimum(body(p), lid(p)), pocket(p))
    for x in (-0.075, 0.075):
        ys = np.linspace(0.06, 0.6, 22)
        line = skin(whole, np.stack([0 * ys + x, ys, 0 * ys + 0.3], 1), (0, 0, -1)) + [0, 0, 0.0045]
        g.grid(np.stack([line - [0.0095, 0, 0], line + [0.0095, 0, 0]], 1), INK, "cloth")
        g.at(x, 0.475, line[17][2]).box(
            0.032, 0.042, 0.011, "2b2d30", "plastic", r=0.004, seg=2
        ).at()
    for y in (0.33, 0.42):
        for s in (-1, 1):
            a = np.linspace(0, 1, 12)
            line = skin(
                body,
                np.stack([s * (0.24 - 0.0 * a), 0 * a + y + 0.02 * a, 0.09 - 0.19 * a], 1),
                (-s, 0, 0),
            ) + [s * 0.004, 0, 0]
            g.grid(
                np.stack([line + [0, 0.008, 0], line - [0, 0.008, 0]], 1), INK, "cloth", both=True
            )
    # Shoulder straps and hip belt at the back, a grab loop on top.
    for s in (-1, 1):
        g.tube(
            curve(
                [
                    (s * 0.05, 0.5, -0.115),
                    (s * 0.075, 0.42, -0.17),
                    (s * 0.1, 0.25, -0.165),
                    (s * 0.12, 0.09, -0.11),
                ],
                14,
            ),
            [0.028, 0.03, 0.024, 0.01],
            "2d3034",
            "nylon",
            sides=8,
            flat=0.4,
        )
        g.tube(
            curve(
                [
                    (s * 0.12, 0.06, -0.1),
                    (s * 0.2, 0.065, -0.05),
                    (s * 0.215, 0.07, 0.04),
                    (s * 0.18, 0.07, 0.1),
                ],
                12,
            ),
            [0.03, 0.036, 0.03, 0.012],
            "2d3034",
            "nylon",
            sides=8,
            flat=0.45,
        )
    g.tube(
        curve(
            [
                (-0.035, 0.63, -0.1),
                (-0.02, 0.67, -0.105),
                (0.02, 0.67, -0.105),
                (0.035, 0.63, -0.1),
            ],
            10,
        ),
        0.007,
        INK,
        "cloth",
        sides=6,
    )
    g.decal(lid, (0, 0.572, 0.25), 0.075, 0.05, "gear", stuff="cloth", n=5)
    g.parts[-1]["uv"][:, 1] = 0.04 + g.parts[-1]["uv"][:, 1] * 0.74
    return g


def rope():
    """Sixty metres of kernmantle, coiled and finished with a wrap. Hangs from y = 0."""
    g = Good("rope", hangs=True, reach=0.05)
    rng = np.random.default_rng(3)

    def fleck(_p, _n, uv):
        a = np.sin(uv[:, 1] * 240 + uv[:, 0] * 260) * np.sin(uv[:, 1] * 240 - uv[:, 0] * 260)
        return np.where((a > 0.32)[:, None], rgb("23262c"), rgb("ffffff"))

    for k in range(17):
        a = np.linspace(0, 2 * np.pi, 45) + rng.uniform(0, 6)
        w, h = rng.uniform(0.088, 0.112), rng.uniform(0.2, 0.225)
        c = np.array([rng.normal(0, 0.006), -h - 0.012, 0])
        pinch = 0.42 + 0.58 * smooth(-1.0, 0.25, -np.cos(a))
        x = np.sin(a) * w * pinch
        y = np.cos(a) * h
        z = (rng.uniform(-1, 1) * 0.026) * (0.55 + 0.45 * np.abs(np.sin(a))) + 0.004 * np.sin(
            3 * a + k
        )
        g.tube(np.stack([x, y, z], 1) + c, 0.0049, fleck, "cloth", sides=6, caps=False, dye=True)
    for k in range(7):
        a = np.linspace(0, 2 * np.pi, 21)
        g.tube(
            np.stack(
                [
                    np.sin(a) * 0.043,
                    0 * a - 0.075 - 0.0098 * k + 0.0049 * a / np.pi,
                    np.cos(a) * 0.036,
                ],
                1,
            ),
            0.0049,
            fleck,
            "cloth",
            sides=6,
            caps=False,
            dye=True,
        )
    g.tube(
        curve(
            [
                (0.02, -0.05, 0.02),
                (0.012, -0.012, 0.012),
                (0, 0.0, 0),
                (-0.012, -0.014, -0.01),
                (-0.018, -0.05, -0.015),
            ],
            14,
        ),
        0.0049,
        fleck,
        "cloth",
        sides=6,
        dye=True,
    )
    return g


def ice_axe():
    """A walking axe leaning on its spike: bent shaft, forged pick with teeth, adze, leash."""
    g = Good("ice_axe")
    line = curve([(0, 0.05, 0), (0, 0.3, 0), (0.004, 0.42, 0), (0.02, 0.53, 0)], 16)
    g.tube(line, 0.0125, "ffffff", "enamel", sides=14, dye=True, flat=1.5)
    g.tube([line[0], line[3]], 0.0142, INK, "rubber", sides=14, flat=1.45)
    g.plate(
        [(-0.011, 0.062), (0.011, 0.062), (0.009, 0.03), (0, 0.0), (-0.009, 0.03)],
        0.006,
        STEEL,
        "steel",
        bevel=0.0015,
    )
    top = [(-0.006, 0.522), (0.044, 0.522), (0.052, 0.545)]
    teeth = []
    for k in range(9):
        x = 0.075 + 0.0125 * k
        y = 0.541 - 0.00072 * (x - 0.06) ** 2 * 6000 / 10
        teeth += [(x, y), (x + 0.009, y - 0.0048 - 0.0006 * k)]
    y = lambda x: 0.573 - 0.0098 * ((x - 0.02) / 0.05) ** 2 * 0.62
    crest = [(x, y(x)) for x in np.linspace(0.19, 0.0, 9)]
    g.plate(
        [*top, *teeth, (0.196, 0.493), *crest, (-0.012, 0.572), (-0.02, 0.56), (-0.016, 0.535)],
        0.0065,
        "aeb4b8",
        "steel",
        bevel=0.0016,
    )
    blade = lambda u, v: (
        -0.014 - v * 0.066,
        0.562 - 0.012 * v - 0.03 * v**2 + 0.006 * (2 * u - 1) ** 2 * v,
        (u - 0.5) * (0.008 + 0.05 * v),
    )
    g.sheet(blade, 6, 7, "aeb4b8", "steel", both=True)
    for y0 in (0.525, 0.55):
        g.at(0.02, y0, 0, rx=90).lathe(
            [(0.0001, -0.017), (0.0045, -0.0165), (0.0045, 0.0165), (0.0001, 0.017)],
            STEEL,
            "chrome",
            seg=8,
        ).at()
    g.tube(
        curve(
            [
                (0.01, 0.555, 0.004),
                (0.045, 0.44, 0.02),
                (0.03, 0.26, 0.026),
                (-0.01, 0.2, 0.02),
                (-0.012, 0.29, 0.02),
                (0.02, 0.42, 0.018),
                (0.012, 0.552, 0.004),
            ],
            34,
        ),
        0.0058,
        "d7261e",
        "cloth",
        sides=6,
        flat=0.4,
    )
    g.tube([(0, 0.22, 0.02), (0.001, 0.245, 0.0235)], 0.009, INK, "plastic", sides=8)
    return g


def crampons():
    """Twelve-point crampons, a pair, points down on the shelf."""
    g = Good("crampons")
    one = Good("one")
    y0 = 0.034

    def frame(z0, z1, w0, w1):
        o, i = [], []
        for z, w in ((z0, w0), ((z0 + z1) / 2, (w0 + w1) / 2 + 0.003), (z1, w1)):
            o.append((w, z))
            i.append((w - 0.012, z + (0.012 if z == z0 else -0.012 if z == z1 else 0)))
        loop = [*o, *[(-x, z) for x, z in o[::-1]], o[0]]
        hole = [*i, *[(-x, z) for x, z in i[::-1]], i[0]]
        for (a, b), (c, d) in zip(
            zip(loop[:-1], loop[1:], strict=True),
            zip(hole[:-1], hole[1:], strict=True),
            strict=True,
        ):
            one.at(0, y0, 0, rx=90).plate(
                [a, b, d, c], 0.0032, "ffffff", "enamel", bevel=0.0006, dye=True
            ).at()

    frame(-0.12, -0.045, 0.03, 0.033)
    frame(0.0, 0.135, 0.037, 0.043)
    one.at(0, y0 + 0.002, -0.02).box(0.02, 0.003, 0.09, STEEL, "steel", r=0.001).at()
    spike = [(-0.011, 0.002), (0.011, 0.002), (0.0035, -0.03), (0, -0.034), (-0.0035, -0.03)]
    for z, w in ((-0.112, 0.029), (-0.055, 0.032), (0.012, 0.037), (0.055, 0.04), (0.1, 0.042)):
        for s in (-1, 1):
            one.at(s * w, y0, z, ry=90).plate(
                spike, 0.003, "ffffff", "enamel", bevel=0.0006, dye=True
            ).at()
    for s in (-1, 1):
        one.at(s * 0.018, y0, 0.134, rx=-62).plate(
            [(-0.008, 0.0), (-0.0028, -0.042), (0.0028, -0.042), (0.008, 0.0)],
            0.003,
            "ffffff",
            "enamel",
            bevel=0.0006,
            dye=True,
        ).at()
    # Toe basket, heel cup and the strap laid over.
    a = np.linspace(-1.75, 1.75, 17)
    one.tube(
        np.stack([np.sin(a) * 0.044, y0 + 0.026 + 0.012 * np.cos(a), 0.075 + np.cos(a) * 0.06], 1),
        0.0045,
        INK,
        "plastic",
        sides=6,
        flat=1.7,
    )
    one.tube(
        np.stack([np.sin(a) * 0.034, y0 + 0.03 + 0.01 * np.cos(a), -0.075 - np.cos(a) * 0.055], 1),
        0.0048,
        INK,
        "plastic",
        sides=6,
        flat=1.9,
    )
    one.tube(
        curve(
            [
                (-0.034, y0 + 0.03, -0.07),
                (-0.02, y0 + 0.012, -0.01),
                (0.012, y0 + 0.016, 0.045),
                (0.036, y0 + 0.03, 0.03),
                (0.03, y0 + 0.01, -0.03),
                (0.0, y0 + 0.018, -0.06),
            ],
            26,
        ),
        0.0072,
        "c02a1c",
        "cloth",
        sides=6,
        flat=0.25,
    )
    one.at(0.012, y0 + 0.016, 0.043, ry=30).box(0.021, 0.005, 0.017, STEEL, "chrome", r=0.0015).at()
    g.copy(one, x=-0.055, ry=3)
    g.copy(one, x=0.055, ry=-4, z=0.008)
    return g


def biner(g, colour, gate, s=1.0):
    a = [
        (0.0, 0.0),
        (0.016, 0.001),
        (0.026, -0.01),
        (0.027, -0.028),
        (0.0215, -0.07),
        (0.012, -0.095),
        (0.0, -0.1),
        (-0.012, -0.095),
        (-0.018, -0.082),
    ]
    g.tube(
        curve([(x * s, y * s, 0) for x, y in [(-0.018, -0.014), (-0.012, -0.003), *a]], 34),
        0.0048 * s,
        colour,
        "chrome",
        sides=8,
        flat=1.25,
    )
    g.tube(
        [(-0.018 * s, -0.014 * s, 0), (-0.018 * s, -0.082 * s, 0)],
        0.0036 * s,
        gate,
        "chrome",
        sides=7,
    )
    g.tube(
        [(-0.018 * s, -0.035 * s, 0), (-0.018 * s, -0.072 * s, 0)],
        [0.0058 * s, 0.0058 * s],
        gate,
        "steel",
        sides=8,
    )
    return g


def carabiners():
    """A sling racked with anodised carabiners and quickdraws. Hangs from y = 0."""
    g = Good("carabiners", hangs=True, reach=0.06)
    g.tube(
        curve(
            [
                (-0.028, -0.052, 0),
                (-0.03, -0.02, 0),
                (0, 0.0, 0),
                (0.03, -0.02, 0),
                (0.028, -0.052, 0),
                (0, -0.064, 0),
                (-0.028, -0.052, 0),
            ],
            26,
        ),
        0.0045,
        "d5b12b",
        "cloth",
        sides=6,
        flat=0.5,
    )
    for k, c in enumerate(["c2241d", "2561b5", "d98e14", "b9bfc4", "268a4c", "6d3c9c"]):
        x = (k - 2.5) * 0.0095
        one = biner(Good("b"), c, "c9cdcf")
        g.copy(
            one,
            x=x,
            y=-0.053 - 0.008 * (1 - (x / 0.028) ** 2),
            rz=(k - 2.5) * 5,
            ry=80 + 9 * (k % 3),
        )
        if k % 2:
            low = -0.155
            g.copy(
                biner(Good("b"), c, "c9cdcf"),
                x=x * 2.1,
                y=low - 0.08,
                ry=70 + 12 * k,
                rz=(k - 2.5) * 5,
            )
            g.tube(
                [(x * 1.55, low + 0.006, 0), (x * 1.8, low - 0.04, 0), (x * 2.1, low - 0.086, 0)],
                0.0095,
                "1f2124",
                "cloth",
                sides=6,
                flat=0.3,
            )
    return g


def helmet():
    g = Good("helmet")

    def shell(p):
        d = ellipsoid(p, (0, 0.045, 0), (0.112, 0.125, 0.145))
        ridge = (
            0.006
            * np.exp(-((np.abs(p[..., 0]) - 0.038) ** 2) / 0.00012)
            * smooth(0.06, 0.12, p[..., 1])
        )
        d = d - ridge
        d = np.maximum(d, -ellipsoid(p, (0, 0.03, 0), (0.1, 0.112, 0.132)))
        d = np.maximum(d, 0.024 + 0.022 * smooth(0.11, 0.0, np.abs(p[..., 2] + 0.01)) - p[..., 1])
        for s in (-1, 1):
            for z in (-0.075, -0.015, 0.045):
                vent = block(
                    p - np.stack([0 * p[..., 0], 0 * p[..., 0], 0.25 * (p[..., 1] - 0.12)], -1),
                    (s * 0.072, 0.13, z),
                    (0.011, 0.07, 0.019),
                    0.01,
                )
                d = cut(d, vent, 0.003)
        return d

    g.sculpt(
        shell,
        (-0.13, 0.0, -0.16),
        (0.13, 0.19, 0.16),
        0.004,
        "ffffff",
        "plastic",
        faces=3200,
        dye=True,
    )
    a = np.linspace(0, 2 * np.pi, 33)
    g.tube(
        np.stack(
            [
                np.sin(a) * 0.107,
                0.028 + 0.02 * smooth(0.11, 0, np.abs(np.cos(a) * 0.14)),
                np.cos(a) * 0.139,
            ],
            1,
        ),
        0.0042,
        INK,
        "rubber",
        sides=6,
        caps=False,
    )
    g.form(
        lambda a, t: (
            np.sin(a) * 0.098 * np.sin(t * np.pi / 2 * 0.98),
            0.03 + 0.108 * np.cos(t * np.pi / 2),
            np.cos(a) * 0.129 * np.sin(t * np.pi / 2 * 0.98),
        ),
        24,
        6,
        "3b3e42",
        "rubber",
        flip=True,
    )
    for s in (-1, 1):
        for z in (0.055, -0.06):
            g.tube(
                curve(
                    [(s * 0.098, 0.05, z), (s * 0.09, 0.012, z * 0.6), (s * 0.05, 0.004, 0.035)], 9
                ),
                0.0062,
                INK,
                "cloth",
                sides=6,
                flat=0.3,
            )
    g.at(0, 0.0, 0.035).box(0.036, 0.009, 0.018, INK, "plastic", r=0.003).at()
    g.decal(lambda p: shell(p), (0, 0.105, 0.2), 0.04, 0.026, "gear", stuff="film", n=4)
    g.parts[-1]["uv"][:, 1] = 0.04 + g.parts[-1]["uv"][:, 1] * 0.74
    return g


def headlamp():
    g = Good("headlamp")
    a = np.linspace(0, 2 * np.pi, 41)
    ring = lambda y: np.stack(
        [np.sin(a) * 0.074, y + 0.004 * np.cos(2 * a), np.cos(a) * 0.06 - 0.02], 1
    )
    g.grid(
        np.stack([ring(0.012), ring(0.04)]),
        lambda p, n, uv: np.where(
            (np.abs((p[:, 1:2] - 0.026)) < 0.005), rgb("f0eee6"), rgb("ffffff") * 0.9
        ),
        "cloth",
        wrap=True,
        both=True,
        dye=True,
    )
    g.at(0, 0.006, 0.05).box(0.062, 0.042, 0.03, "2b2e33", "plastic", r=0.01, seg=3).at()
    g.at(0, 0.028, 0.063, rx=90)
    g.lathe(
        [
            (0.017, 0),
            (0.0175, 0.006),
            (0.016, 0.008),
            (0.0145, 0.0075),
            (0.004, 0.0015),
            (0.0001, 0.0015),
        ],
        STEEL,
        "chrome",
        seg=22,
    )
    g.ball(0.004, 0.002, 0.004, "f4ecc0", "plastic", sides=8, rings=4)
    g.lathe([(0.0146, 0.0072), (0.0001, 0.0085)], "ffffff", "glaze", seg=18, glass=True, value=0.05)
    g.at(0.02, 0.048, 0.05).box(0.013, 0.004, 0.011, "d7261e", "rubber", r=0.0015).at()
    return g


def flask():
    """A steel vacuum flask with a cup for a lid."""
    g = Good("flask")
    r = 0.0375
    g.lathe([(0.0001, 0), (r * 0.94, 0), (r, 0.003), (r, 0.012)], STEEL, "steel", seg=28)
    g.lathe(
        [(r * 1.006, 0.012), (r * 1.006, 0.19), (r * 0.99, 0.197)],
        "ffffff",
        "enamel",
        seg=28,
        dye=True,
    )
    g.lathe(
        [(r * 0.985, 0.196), (r * 0.985, 0.203), (r * 0.97, 0.204), (r * 0.97, 0.21)],
        STEEL,
        "chrome",
        seg=28,
    )
    g.lathe(
        [
            (r * 0.96, 0.207),
            (r * 0.985, 0.209),
            (r * 0.95, 0.262),
            (r * 0.9, 0.268),
            (0.0001, 0.268),
        ],
        STEEL,
        "steel",
        seg=28,
    )
    g.sheet(
        lambda u, v: (
            np.sin((u - 0.5) * 1.2) * r * 1.014,
            0.09 + v * 0.045,
            np.cos((u - 0.5) * 1.2) * r * 1.014,
        ),
        8,
        1,
        WHITE,
        "film",
        uv=lambda u, v: np.stack([u, 0.05 + (1 - v) * 0.72], 2),
        print_="gear",
    )
    return g


def bottle_wide():
    """A wide-mouth trekking bottle in tinted plastic, half the shop's best seller."""
    g = Good("bottle_wide")
    r = 0.0445
    wall = [
        (0.0001, 0.002),
        (r * 0.8, 0.0),
        (r * 0.96, 0.003),
        (r, 0.012),
        (r, 0.15),
        (r * 0.95, 0.166),
        (r * 0.78, 0.174),
        (r * 0.74, 0.186),
    ]
    g.lathe(wall, "ffffff", "glaze", seg=28, glass=True, value=0.3)
    g.lathe([(x * 0.97, y) for x, y in wall[1:6]], "d9e4e6", "liquid", seg=20, dye=True, flip=True)
    g.lathe(
        [(r * 0.82, 0.178), (r * 0.85, 0.18), (r * 0.85, 0.206), (r * 0.8, 0.211), (0.0001, 0.211)],
        INK,
        "plastic",
        seg=40,
        wide=lambda a, _y: 1 + 0.013 * np.sign(np.sin(a * 20)),
    )
    g.tube(
        curve(
            [(r * 0.8, 0.172, 0), (r * 1.2, 0.18, 0), (r * 1.05, 0.214, 0), (0.0, 0.218, 0.004)], 12
        ),
        0.0036,
        INK,
        "plastic",
        sides=6,
        flat=2,
    )
    for k in range(6):
        g.at(0, 0.03 + 0.02 * k, r * 1.003).box(
            0.016 if k % 2 else 0.026, 0.0012, 0.0008, WHITE, "paper", r=0.0002
        ).at()
    g.sheet(
        lambda u, v: (
            np.sin((u - 0.5) * 0.9 + 1.2) * r * 1.004,
            0.055 + v * 0.045,
            np.cos((u - 0.5) * 0.9 + 1.2) * r * 1.004,
        ),
        6,
        1,
        WHITE,
        "film",
        uv=lambda u, v: np.stack([u, 0.05 + (1 - v) * 0.72], 2),
        print_="gear",
    )
    return g


def gas():
    g = Good("gas")
    r = 0.0545
    g.lathe(
        [(0.0001, 0.004), (r * 0.8, 0.0), (r * 0.98, 0.002), (r, 0.006)], STEEL, "steel", seg=30
    )
    for ry in (0, 180):
        g.at(ry=ry).sheet(
            lambda u, v: (
                r * np.sin((u - 0.5) * np.pi),
                0.006 + v * 0.052,
                r * np.cos((u - 0.5) * np.pi),
            ),
            15,
            1,
            WHITE,
            "enamel",
            uv=lambda u, v: np.stack([np.clip(u * 1.9 - 0.45, 0, 1), 0.02 + (1 - v) * 0.76], 2),
            print_="gear",
        )
    g.at().lathe(
        [(r, 0.058), (r * 0.95, 0.07), (r * 0.72, 0.083), (r * 0.42, 0.0885), (r * 0.27, 0.0895)],
        "e8e8e4",
        "enamel",
        seg=30,
    )
    g.lathe(
        [
            (r * 0.27, 0.0885),
            (r * 0.27, 0.093),
            (r * 0.23, 0.094),
            (0.0062, 0.094),
            (0.0062, 0.104),
            (0.0035, 0.105),
            (0.0032, 0.1),
            (0.0001, 0.1),
        ],
        BRASS,
        "brass",
        seg=16,
    )
    return g


def gloves():
    """Insulated gloves with leather palms and a wrist strap."""
    g = Good("gloves", reach=0.08)

    def hand(p):
        d = ellipsoid(p, (0, 0.024, 0), (0.05, 0.022, 0.055))
        tips = [
            (-0.038, 0.108, 0.0112),
            (-0.0135, 0.128, 0.0122),
            (0.0125, 0.124, 0.0122),
            (0.037, 0.1, 0.0108),
        ]
        for x, z, r in tips:
            d = union(d, limb(p, (x * 0.85, 0.022, 0.03), (x * 1.18, 0.018, z), r * 1.1, r), 0.008)
        d = union(d, limb(p, (0.034, 0.022, -0.02), (0.075, 0.017, 0.034), 0.018, 0.0135), 0.014)
        d = union(
            d,
            limb(p, (0, 0.026, -0.05), (0, 0.027, -0.12), 0.034, 0.044)
            + 0.35 * np.abs(p[..., 1] - 0.026),
            0.02,
        )
        for z in (0.052, 0.072):
            d = d + 0.0018 * np.exp(-(((p[..., 2] - z) / 0.0028) ** 2))
        d = np.maximum(d, -0.142 - p[..., 2])
        d = cut(d, limb(p, (0, 0.027, -0.1), (0, 0.027, -0.2), 0.03, 0.036), 0.003)
        return d + 0.0016 * noise(p, 55, 4)

    low, high = (-0.075, -0.006, -0.175), (0.1, 0.085, 0.15)
    one = Good("one")

    def two(p, _n, _uv):
        dark = (p[:, 1] < 0.018) | (p[:, 2] > 0.108) | (np.abs(p[:, 2] + 0.062) < 0.009)
        return np.where(dark[:, None], rgb("202226"), rgb("ffffff"))

    one.sculpt(hand, low, high, 0.0028, two, "nylon", faces=2100, dye=True)
    one.at(0.0, 0.05, -0.062).box(0.03, 0.007, 0.022, INK, "plastic", r=0.003).at()
    # Propped up side by side, the back of one and the palm of the other to the shopper.
    g.copy(one, x=-0.075, y=0.146, z=-0.02, rx=-78, ry=4)
    g.copy(one, x=0.09, y=0.146, z=0.0, rx=-80, ry=183)
    return g


def beanie():
    """A hand-knitted wool hat with ear flaps, a braid and a bobble."""
    g = Good("beanie")
    r = 0.088

    def tint(p, _n, uv):
        y = p[:, 1]
        k = np.floor((np.arctan2(p[:, 0], p[:, 2]) / np.pi * 12) % 2)
        c = np.tile(rgb("ffffff"), (len(p), 1))
        band = np.abs(y - 0.075) < 0.018
        c[band] = rgb("f2ead6")
        zig = (
            np.abs(
                y
                - 0.075
                - 0.009 * (2 * np.abs((np.arctan2(p[:, 0], p[:, 2]) / np.pi * 9) % 1 - 0.5) - 0.5)
            )
            < 0.0042
        )
        c[zig] = rgb("2a2d33")
        dots = (np.abs(y - 0.118) < 0.0045) & (k > 0)
        c[dots] = rgb("f2ead6")
        return c

    def hat(a, t):
        k = np.interp(t, [0, 0.08, 0.35, 0.65, 0.85, 1], [1, 1.02, 1.0, 0.8, 0.45, 0.02])
        return (
            np.sin(a) * r * k,
            0.012 + 0.158 * t**0.9 + 0.003 * np.sin(5 * a) * t,
            np.cos(a) * r * 0.92 * k,
        )

    g.form(hat, 60, 40, tint, "knit", dye=True)
    g.form(
        lambda a, t: (
            np.sin(a)
            * (r * 1.02 + 0.007 * np.sin(np.pi * t) ** 0.5 + 0.0012 * np.sign(np.sin(a * 30))),
            0.004 + 0.03 * t,
            np.cos(a) * (r * 0.94 + 0.007 * np.sin(np.pi * t) ** 0.5),
        ),
        60,
        6,
        "2a2d33",
        "knit",
    )
    for s in (-1, 1):
        g.sheet(
            lambda u, v, s=s: (
                s * (r * 0.98 + 0.012 * v),
                0.02 - 0.018 * v,
                (u - 0.5) * 0.075 * (1 - 0.65 * v**2) + 0.02 * v,
            ),
            6,
            5,
            "ffffff",
            "knit",
            both=True,
            dye=True,
        )
        g.tube(
            curve(
                [
                    (s * (r + 0.01), 0.006, 0.02),
                    (s * (r + 0.026), 0.0045, 0.05),
                    (s * (r + 0.01), 0.0045, 0.085),
                ],
                12,
            ),
            0.0045,
            "f2ead6",
            "knit",
            sides=6,
        )
    rng = np.random.default_rng(2)
    g.at(0, 0.158, 0).ball(
        0.024, 0.022, 0.024, "f2ead6", "knit", sides=18, rings=12, lumps=0.22, scale=9
    )
    for w in rng.normal(size=(60, 3)):
        w = w / np.linalg.norm(w)
        g.tube(
            [w * 0.017 + [0, 0.022, 0], w * 0.0285 + [0, 0.022, 0]],
            [0.0022, 0.0009],
            "f2ead6" if rng.random() < 0.6 else "ffffff",
            "knit",
            sides=3,
            caps=False,
            dye=False,
        )
    return g.at()


def goggles():
    g = Good("goggles")
    w = 0.088

    def edge(a, k=1.0):
        x = np.sign(np.sin(a)) * np.abs(np.sin(a)) ** 0.62 * w * k
        y = np.sign(np.cos(a)) * np.abs(np.cos(a)) ** 0.7 * 0.046 * k
        y = y + 0.016 * np.exp(-((x / 0.017) ** 2)) * (np.cos(a) < 0)
        return x, y

    a = np.linspace(0, 2 * np.pi, 57)
    x, y = edge(a)
    bow = lambda x, f=1: 0.05 - 5.2 * x**2 * f
    line = np.stack([x, y + 0.052, bow(x)], 1)
    g.tube(line, 0.0075, "ffffff", "plastic", sides=8, caps=False, dye=True)
    g.tube(line - [0, 0, 0.012], 0.0072, "26282c", "rubber", sides=6, caps=False)
    g.tube(
        line * [0.97, 0.97, 1] - [0, -0.0015, 0.024], 0.007, "3a3d42", "cloth", sides=6, caps=False
    )
    k = np.linspace(1, 0.001, 9)[:, None]
    lens = np.stack([x * k, y * k + 0.052, bow(x * k) + 0.004], 2)
    g.grid(
        lens,
        lambda p, n, uv: (
            rgb("e08a2c") + (rgb("7b3bd0") - rgb("e08a2c")) * smooth(0.02, 0.09, p[:, 1])[:, None]
        ),
        "chrome",
        wrap=True,
        flip=True,
    )
    a = np.linspace(-1, 1, 25)
    back = np.stack(
        [np.sin(a * np.pi / 2 * 0.98) * 0.092, 0 * a, -0.01 - np.cos(a * np.pi / 2) * 0.075], 1
    )
    g.grid(
        np.stack([back + [0, 0.034, 0], back + [0, 0.07, 0]]),
        lambda p, n, uv: np.where(np.abs(p[:, 1:2] - 0.052) < 0.01, rgb("ffffff"), rgb("23252a")),
        "cloth",
        both=True,
    )
    return g


def poles():
    """Trekking poles standing together, straps hanging."""
    g = Good("poles")
    for s in (-1, 1):
        a, b = np.array([s * 0.045, 0.0, 0.01 * s]), np.array([s * 0.02, 1.12, -0.02])
        at = lambda t, a=a, b=b: a + (b - a) * t
        g.tube([at(0), at(0.035)], [0.0022, 0.0045], STEEL, "steel", sides=8)
        g.tube([at(0.03), at(0.075)], [0.005, 0.0085], INK, "rubber", sides=8)
        g.tube([at(0.07), at(0.36)], 0.0062, "d6d8da", "steel", sides=9)
        g.tube([at(0.34), at(0.62)], 0.0074, "ffffff", "enamel", sides=9, dye=True)
        g.tube([at(0.6), at(0.87)], 0.0086, "2a2c30", "enamel", sides=9)
        for t in (0.35, 0.61):
            g.tube([at(t - 0.014), at(t + 0.014)], 0.012, INK, "plastic", sides=8)
        g.at(*at(0.08)).lathe(
            [(0.007, 0.004), (0.03, 0.0), (0.033, 0.002), (0.03, 0.004), (0.007, 0.009)],
            INK,
            "plastic",
            seg=20,
            bend=80,
        ).at()
        g.tube(
            [at(0.86), at(0.875), at(0.92), at(0.97), at(0.985), at(1.0)],
            [0.0125, 0.0135, 0.0125, 0.016, 0.0185, 0.01],
            "55483a",
            "rubber",
            sides=12,
        )
        p = at(0.975)
        g.tube(
            curve(
                [
                    p,
                    p + [s * 0.03, -0.02, 0.02],
                    p + [s * 0.045, -0.13, 0.03],
                    p + [s * 0.02, -0.17, 0.026],
                    p + [s * 0.012, -0.1, 0.022],
                    p + [0, -0.01, 0.012],
                ],
                22,
            ),
            0.0075,
            INK,
            "cloth",
            sides=6,
            flat=0.25,
        )
    return g


def mat_roll():
    """A foam mat rolled and strapped."""
    g = Good("mat_roll")
    r, l = 0.08, 0.5

    def spiral(p, _n, uv):
        q = p[:, [1, 2]] - [r, 0]
        k = np.hypot(*q.T) / 0.0085 + np.arctan2(q[:, 1], q[:, 0]) / (2 * np.pi)
        return rgb("ffffff") * (0.42 + 0.58 * smooth(0.04, 0.2, np.abs(k % 1 - 0.5)))[:, None]

    a = np.linspace(0, 2 * np.pi, 37)
    ring = lambda x, k: np.stack([0 * a + x, r + np.cos(a) * r * k, -np.sin(a) * r * k], 1)
    g.grid(
        np.stack(
            [
                ring(-l / 2 + l * t, 1 - 0.04 * np.exp(-(((abs(t - 0.5) - 0.28) / 0.03) ** 2)))
                for t in np.linspace(0, 1, 27)
            ]
        ),
        "ffffff",
        "rubber",
        wrap=True,
        dye=True,
        flip=True,
    )
    for s in (-1, 1):
        g.grid(
            np.stack([ring(s * l / 2, k) for k in np.linspace(1, 0.001, 24)]),
            spiral,
            "rubber",
            wrap=True,
            flip=s > 0,
            dye=True,
        )
        g.grid(
            np.stack([ring(s * 0.14 - 0.011, 0.985), ring(s * 0.14 + 0.011, 0.985)]),
            INK,
            "cloth",
            wrap=True,
            flip=True,
        )
        g.at(s * 0.14, r * 1.5, r * 0.84, rx=-32).box(
            0.028, 0.02, 0.007, INK, "plastic", r=0.002
        ).at()
    return g


def sunglasses():
    """Glacier glasses with leather side shields."""
    g = Good("sunglasses")
    for s in (-1, 1):
        a = np.linspace(0, 2 * np.pi, 25)
        c = np.array([s * 0.034, 0.026, 0.045])
        ring = c + np.stack([np.sin(a) * 0.026, np.cos(a) * 0.022, -0.004 * np.abs(np.sin(a))], 1)
        g.tube(ring, 0.0022, "2a1c12", "plastic", sides=6, caps=False)
        g.grid(
            np.stack([c + (ring - c) * k + [0, 0, 0.002 * (1 - k)] for k in (1, 0.6, 0.001)]),
            "3f3323",
            "chrome",
            wrap=True,
            flip=True,
        )
        g.sheet(
            lambda u, v, s=s: (s * (0.06 + 0.006 * v), 0.01 + u * 0.032, 0.042 - v * 0.024),
            3,
            3,
            "5a3620",
            "leather",
            both=True,
        )
        g.tube(
            curve(
                [
                    (s * 0.061, 0.032, 0.043),
                    (s * 0.068, 0.031, 0.0),
                    (s * 0.067, 0.028, -0.05),
                    (s * 0.064, 0.006, -0.082),
                ],
                14,
            ),
            0.0019,
            "2a1c12",
            "plastic",
            sides=6,
        )
    g.tube(
        curve([(-0.009, 0.033, 0.046), (0, 0.037, 0.048), (0.009, 0.033, 0.046)], 6),
        0.0019,
        "2a1c12",
        "plastic",
        sides=6,
    )
    return g


# Oxygen -------------------------------------------------------------------------------------


def valve(g, y, scale=1.0):
    """The brass head of a cylinder: body, handwheel, outlet and a small gauge."""
    s = scale
    g.at(0, y, 0).lathe(
        [
            (0.0145 * s, 0),
            (0.0145 * s, 0.014 * s),
            (0.011 * s, 0.017 * s),
            (0.011 * s, 0.045 * s),
            (0.013 * s, 0.047 * s),
            (0.013 * s, 0.054 * s),
            (0.0001, 0.054 * s),
        ],
        BRASS,
        "brass",
        seg=16,
    )
    g.lathe([(0.004 * s, 0.054 * s), (0.004 * s, 0.063 * s)], STEEL, "chrome", seg=8)
    g.lathe(
        [
            (0.0001, 0.061 * s),
            (0.017 * s, 0.061 * s),
            (0.02 * s, 0.063 * s),
            (0.02 * s, 0.071 * s),
            (0.017 * s, 0.073 * s),
            (0.0001, 0.071 * s),
        ],
        "17191c",
        "plastic",
        seg=36,
        wide=lambda a, _y: 1 + 0.05 * np.sin(a * 9),
    )
    g.at(0.011 * s, y + 0.031 * s, 0, rz=-90).lathe(
        [
            (0.0075 * s, 0),
            (0.0075 * s, 0.012 * s),
            (0.0092 * s, 0.013 * s),
            (0.0092 * s, 0.02 * s),
            (0.005 * s, 0.021 * s),
            (0.0045 * s, 0.017 * s),
            (0.0001, 0.017 * s),
        ],
        BRASS,
        "brass",
        seg=12,
    )
    g.at(0, y + 0.031 * s, 0.01 * s, rx=90).lathe(
        [
            (0.005 * s, 0),
            (0.005 * s, 0.008 * s),
            (0.0135 * s, 0.009 * s),
            (0.0145 * s, 0.017 * s),
            (0.0125 * s, 0.018 * s),
        ],
        STEEL,
        "chrome",
        seg=20,
    )
    g.disc(0.0128 * s, 0.0168 * s, WHITE, "paper", seg=18, print_="dial")
    return g.at()


def cylinder():
    """Four litres at 300 bar: a wound bottle in its painted coat, chalk marks and all."""
    g = Good("cylinder", reach=0.18)
    r, h = 0.0535, 0.44

    def coat(p, _n, _uv):
        worn = fbm(p, 60, 4)
        return rgb("ffffff") * np.where((worn > 0.62) | (p[:, 1] < 0.006), 0.55, 1.0)[:, None]

    g.lathe(
        [
            (0.0001, 0.003),
            (r * 0.7, 0.0),
            (r * 0.9, 0.003),
            (r * 0.99, 0.013),
            (r, 0.024),
            *[(r, y) for y in np.linspace(0.05, h * 0.84, 8)],
            (r * 0.97, h * 0.885),
            (r * 0.84, h * 0.94),
            (r * 0.6, h * 0.978),
            (r * 0.36, h * 0.995),
            (r * 0.31, h),
        ],
        coat,
        "enamel",
        seg=36,
        dye=True,
    )
    g.lathe([(r * 1.004, h * 0.75), (r * 1.004, h * 0.8)], WHITE, "enamel", seg=36)
    g.sheet(
        lambda u, v: (
            np.sin((u - 0.5) * 1.5) * r * 1.006,
            0.15 + v * 0.105,
            np.cos((u - 0.5) * 1.5) * r * 1.006,
        ),
        10,
        1,
        WHITE,
        "film",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="gear",
    )
    for y in (0.09, 0.3):
        g.lathe([(r * 1.012, y - 0.008), (r * 1.012, y + 0.008)], INK, "cloth", seg=30)
    return valve(g, h - 0.002, 1.15)


def regulator():
    """A demand regulator on its stand: two gauges, a bellows and the hose tail."""
    g = Good("regulator")
    g.lathe(
        [(0.0001, 0), (0.042, 0), (0.044, 0.004), (0.04, 0.009), (0.009, 0.012), (0.0085, 0.06)],
        INK,
        "enamel",
        seg=28,
    )
    g.at(0, 0.075, 0, rz=90)
    g.lathe(
        [
            (0.0001, -0.04),
            (0.012, -0.04),
            (0.0135, -0.036),
            (0.0135, -0.026),
            (0.02, -0.024),
            (0.021, 0.0),
            (0.019, 0.003),
            (0.013, 0.004),
            (0.013, 0.02),
            (0.017, 0.021),
            (0.017, 0.034),
            (0.0001, 0.036),
        ],
        BRASS,
        "brass",
        seg=6 * 4,
    )
    g.lathe(
        [
            (0.0001, 0.036),
            (0.025, 0.036),
            (0.029, 0.04),
            (0.029, 0.054),
            (0.025, 0.058),
            (0.0001, 0.058),
        ],
        "20242a",
        "plastic",
        seg=48,
        wide=lambda a, _y: 1 + 0.03 * np.sign(np.sin(a * 12)),
    )
    for x, y, r in ((-0.024, 0.107, 0.027), (0.03, 0.112, 0.024)):
        g.at(x, 0.09, 0).lathe([(0.0055, 0), (0.0055, y - 0.09)], BRASS, "brass", seg=10)
        g.at(x, y + r * 0.6, -0.004, rx=90).lathe(
            [
                (0.0001, -0.008),
                (r * 0.94, -0.008),
                (r, -0.003),
                (r, 0.012),
                (r * 0.93, 0.0135),
                (r * 0.9, 0.0115),
            ],
            STEEL,
            "chrome",
            seg=28,
        )
        g.disc(r * 0.92, 0.0105, WHITE, "paper", seg=26, print_="dial")
        g.box(
            0.0016,
            0.0008,
            r * 1.2,
            "b3130f",
            "enamel",
            r=0.0002,
            skew=lambda p, r=r: (
                (p + [0, 0.0112, -r * 0.3]) @ np.array([[0.6, 0, -0.8], [0, 1, 0], [0.8, 0, 0.6]])
            ),
        )
        g.lathe(
            [(r * 0.92, 0.0128), (0.0001, 0.0142)],
            "ffffff",
            "glaze",
            seg=22,
            glass=True,
            value=0.03,
        )
    g.at()
    line = curve(
        [
            (0.0, 0.055, 0.015),
            (0.02, 0.03, 0.04),
            (0.075, 0.008, 0.045),
            (0.1, 0.007, -0.01),
            (0.05, 0.007, -0.055),
            (-0.03, 0.007, -0.05),
        ],
        60,
    )
    g.tube(
        line, 0.0052 + 0.0006 * np.sign(np.sin(np.arange(60) * 1.6)), "2f7d5c", "rubber", sides=7
    )
    return g


def mask():
    """A climber's oxygen mask with its straps, valve and corrugated tube."""
    g = Good("mask")

    def cup(p):
        d = ellipsoid(p, (0, 0.05, 0.0), (0.046, 0.058, 0.058))
        d = union(d, limb(p, (0, 0.085, 0.01), (0, 0.118, -0.012), 0.022, 0.012), 0.02)
        d = union(d, drum(p, (0, 0.038, 0.03), (0, 0.032, 0.066), 0.021, 0.003), 0.006)
        flare = ellipsoid(p, (0, 0.054, -0.026), (0.062, 0.07, 0.011))
        d = union(d, flare, 0.012)
        return cut(d, ellipsoid(p, (0, 0.052, -0.02), (0.044, 0.056, 0.05)), 0.004)

    g.sculpt(
        cup,
        (-0.075, -0.02, -0.045),
        (0.075, 0.14, 0.08),
        0.0028,
        "ffffff",
        "rubber",
        faces=2600,
        dye=True,
    )
    g.at(0, 0.0325, 0.066, rx=80).lathe(
        [(0.0175, -0.002), (0.0185, 0.004), (0.016, 0.0065), (0.013, 0.005), (0.0001, 0.005)],
        "e9e9e4",
        "plastic",
        seg=24,
    )
    for k in range(6):
        g.at(0, 0.0325, 0.066, rx=80).box(
            0.0016,
            0.0016,
            0.022,
            "3b3f45",
            "plastic",
            r=0.0003,
            skew=lambda p, k=k: p + [0.0035 * (k - 2.5), 0.005, 0],
        )
    g.at()
    for s in (-1, 1):
        for y in (0.085, 0.028):
            g.tube(
                curve(
                    [
                        (s * 0.052, y, -0.016),
                        (s * 0.078, y + 0.004, -0.035),
                        (s * 0.07, y * 0.7, -0.085),
                        (s * 0.018, 0.02 + y * 0.3, -0.105),
                    ],
                    14,
                ),
                0.0066,
                INK,
                "cloth",
                sides=6,
                flat=0.3,
            )
            g.at(s * 0.056, y - 0.006, -0.018, ry=s * 35).box(
                0.014, 0.013, 0.005, STEEL, "chrome", r=0.0015
            ).at()
    n = 70
    line = curve(
        [
            (0.03, 0.03, 0.044),
            (0.055, 0.015, 0.06),
            (0.08, 0.012, 0.03),
            (0.105, 0.012, -0.02),
            (0.08, 0.012, -0.07),
        ],
        n,
    )
    g.tube(
        line,
        0.0098 + 0.0016 * np.sign(np.sin(np.arange(n) * 1.57 + 0.3)),
        "30343a",
        "rubber",
        sides=10,
    )
    return g


def hose():
    """Oxygen tubing on a coil with its fittings. Hangs from y = 0."""
    g = Good("hose", hangs=True, reach=0.05)
    rng = np.random.default_rng(8)
    for k in range(7):
        a = np.linspace(0, 2 * np.pi, 37)
        r = 0.088 + rng.uniform(-0.007, 0.007)
        g.tube(
            np.stack(
                [
                    np.sin(a) * r,
                    -0.095 + np.cos(a) * r - 0.004 * k * 0.3,
                    0 * a + (k - 3) * 0.0068 + 0.003 * np.sin(2 * a + k),
                ],
                1,
            ),
            0.0044,
            "ffffff",
            "liquid",
            sides=7,
            caps=False,
            dye=True,
        )
    g.tube(
        curve([(0.02, -0.18, 0.018), (0.035, -0.21, 0.02), (0.03, -0.25, 0.018)], 10),
        0.0044,
        "ffffff",
        "liquid",
        sides=7,
        dye=True,
    )
    g.at(0.03, -0.275, 0.018).lathe(
        [
            (0.0001, 0),
            (0.0062, 0),
            (0.0062, 0.012),
            (0.008, 0.013),
            (0.008, 0.021),
            (0.0048, 0.026),
        ],
        BRASS,
        "brass",
        seg=12,
    ).at()
    for a in (0.6, 3.4, 5.1):
        g.at(np.sin(a) * 0.088, -0.095 + np.cos(a) * 0.088, 0, rz=-np.degrees(a)).box(
            0.024, 0.007, 0.056, "ece8da", "plastic", r=0.002, skew=lambda p: p - [0, 0.0035, 0]
        ).at()
    return g


def gear_box():
    """A maker's carton of spares, taped down the middle."""
    g = Good("gear_box")
    w, h, d = 0.16, 0.16, 0.2
    dent = lambda p: p + 0.0012 * np.stack([noise(p, 26, 1), 0 * p[:, 0], noise(p, 24, 2)], 1)
    g.box(
        w,
        h,
        d,
        WHITE,
        "paper",
        r=0.0014,
        crisp=3,
        skew=dent,
        prints=dict(front="gear", back="gear", left="gear", right="gear"),
    )
    g.at(0, h, 0).box(0.045, 0.0006, d + 0.0014, "c9b48a", "film", r=0.0002)
    g.at(0, h - 0.045, d / 2 + 0.0008).box(0.045, 0.045, 0.0006, "c9b48a", "film", r=0.0002)
    return g.at()


def case_hard():
    """A ribbed equipment case with two latches."""
    g = Good("case_hard", reach=0.15)
    w, d = 0.42, 0.3
    g.box(w, 0.105, d, "ffffff", "plastic", r=0.016, seg=3, dye=True, value=0.5)
    g.at(0, 0.111, 0).box(w, 0.055, d, "ffffff", "plastic", r=0.016, seg=3, dye=True, value=0.5)
    g.at(0, 0.1, 0).box(w + 0.012, 0.017, d + 0.012, "2a2c2f", "plastic", r=0.004, seg=2)
    for x in (-0.15, -0.05, 0.05, 0.15):
        g.at(x, 0.01, 0).box(
            0.02, 0.08, d + 0.012, "ffffff", "plastic", r=0.004, dye=True, value=0.5
        )
        g.at(x, 0.12, 0).box(
            0.02, 0.05, d + 0.008, "ffffff", "plastic", r=0.004, dye=True, value=0.5
        )
    for x in (-0.115, 0.115):
        g.at(x, 0.082, d / 2 + 0.011).box(0.042, 0.052, 0.012, INK, "plastic", r=0.004, seg=2)
        g.at(x, 0.122, d / 2 + 0.018).box(0.036, 0.006, 0.006, STEEL, "steel", r=0.002)
    g.at().tube(
        curve(
            [
                (-0.06, 0.098, d / 2 + 0.006),
                (-0.055, 0.09, d / 2 + 0.03),
                (0.055, 0.09, d / 2 + 0.03),
                (0.06, 0.098, d / 2 + 0.006),
            ],
            16,
        ),
        0.0085,
        INK,
        "rubber",
        sides=8,
    )
    g.sheet(
        lambda u, v: ((u - 0.5) * 0.13, 0.1712 + 0 * u, (0.5 - v) * 0.13),
        1,
        1,
        WHITE,
        "film",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="gear",
    )
    return g


GOODS = {
    "jacket": jacket,
    "boots": boots,
    "sack_down": sack_down,
    "backpack": backpack,
    "rope": rope,
    "ice_axe": ice_axe,
    "crampons": crampons,
    "carabiners": carabiners,
    "helmet": helmet,
    "headlamp": headlamp,
    "flask": flask,
    "bottle_wide": bottle_wide,
    "gas": gas,
    "gloves": gloves,
    "beanie": beanie,
    "goggles": goggles,
    "poles": poles,
    "mat_roll": mat_roll,
    "sunglasses": sunglasses,
    "cylinder": cylinder,
    "regulator": regulator,
    "mask": mask,
    "hose": hose,
    "gear_box": gear_box,
    "case_hard": case_hard,
}

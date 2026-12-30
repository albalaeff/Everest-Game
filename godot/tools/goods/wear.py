"""What clothes, shoe and bag shops sell: garments on hangers, shoes in pairs, bags and belts."""

import numpy as np
from form import Good, block, curve, cut, ellipsoid, limb, noise, skin, smooth, union

INK, STEEL, BRASS, WHITE = "1c1e21", "c9cdcf", "c89a45", "f1efe8"
REPEAT = 0.2


def hanger(g, wide=0.19, colour="7a5230"):
    """Wood shoulders and a chromed hook. Everything on it hangs from y = 0."""
    hook = [(0.0, -0.085, 0), (0, -0.045, 0), (0.016, -0.03, 0), (0.014, -0.006, 0), (0, 0, 0)]
    g.at().tube(curve([*hook, (-0.014, -0.008, 0)], 16), 0.0019, STEEL, "chrome", sides=6)
    g.tube(
        curve([(-wide, -0.135, 0), (-0.06, -0.092, 0), (0.06, -0.092, 0), (wide, -0.135, 0)], 14),
        [0.006, 0.0085, 0.0085, 0.006],
        colour,
        "wood",
        sides=8,
    )


def worn(
    name,
    rows,
    stuff="cloth",
    colour="ffffff",
    sleeve=((0.14, 0.165), (0.215, 0.235), (0.258, 0.4), (0.27, 0.6)),
    cuff=0.047,
    arm=0.06,
    neck=0.058,
    drop=0.03,
    fold=0.015,
    print_="cloth",
    trim=None,
    dye=True,
    collar=True,
):
    """A garment on a hanger. ``rows`` are (depth below the hook, half width, half thickness)."""
    g = Good(name, hangs=True, reach=0.08)
    hanger(g, min(0.19, rows[2][1] * 0.95))
    ys, ws, ds = np.array(rows, float).T
    foot = ys[-1]
    weave = dict(dye=dye, print_=print_)

    def torso(a, t):
        y = ys[0] + (foot - ys[0]) * (1 - t)
        w, d = np.interp(y, ys, ws), np.interp(y, ys, ds)
        k = 1 / (np.abs(np.sin(a)) ** 2.3 + np.abs(np.cos(a)) ** 2.3) ** (1 / 2.3)
        x, z = np.sin(a) * k, np.cos(a) * k
        low = smooth(0.2, foot * 0.9, y)
        wave = low * fold * (np.sin(x * 11 + 0.7) + 0.45 * np.sin(x * 25 - 5 * y))
        wave += 0.004 * np.sin(x * 7 - y * 26) * (1 - low)
        # The neckline dips in front.
        dip = drop * np.exp(-((x * w / neck) ** 2) * 1.6) * smooth(0.86, 1, t) * (z > 0)
        return x * w, -y - dip, z * d + wave * np.sign(np.cos(a)) * np.abs(np.cos(a)) ** 0.4

    g.at().form(torso, 60, 22, colour, stuff, **weave)
    q = g.parts[-1]
    q["uv"] = np.stack([q["p"][:, 0] * 1.3 / REPEAT + 0.5, -q["p"][:, 1] / REPEAT], 1)
    # Its dark inside, seen from below.
    g.form(
        lambda a, t: (
            np.sin(a) * ws[-1] * 0.93 * (1 - t),
            -foot + 0.004 + 0.02 * t,
            np.cos(a) * ds[-1] * 0.93 * (1 - t),
        ),
        20,
        2,
        "2a2420",
        "cloth",
        flip=True,
    )
    for s in (-1, 1):
        # Set in below the seam, so that the shoulder slopes on into the arm.
        line = curve(
            [(s * (x - 0.016), -y - 0.036 * (k < 2), 0.012 * k) for k, (x, y) in enumerate(sleeve)],
            18,
        )
        run = np.linspace(0, 1, 18)
        thick = np.interp(run, [0, 0.2, 0.55, 1], [arm * 0.55, arm * 0.93, (arm + cuff) / 2, cuff])
        g.tube(
            line,
            thick + 0.002 * np.sin(run * 50),
            colour,
            stuff,
            sides=14,
            flat=0.62,
            caps=False,
            **weave,
        )
        g.parts[-1]["uv"] = g.parts[-1]["uv"] / REPEAT
        way = (line[-1] - line[-2]) / np.linalg.norm(line[-1] - line[-2])
        g.tube(
            [line[-1] - way * 0.012, line[-1] + way * 0.003],
            cuff * 1.035,
            trim or colour,
            stuff,
            sides=14,
            flat=0.63,
            dye=dye and not trim,
        )
    if collar:
        g.form(
            lambda a, t: (
                np.sin(a) * neck * (1.1 - 0.06 * t),
                -ys[0] - 0.008 + 0.024 * t - drop * 0.9 * np.clip(np.cos(a), 0, 1) ** 2,
                np.cos(a) * (ds[0] * 1.12 - 0.003 * t) + 0.002,
            ),
            24,
            3,
            trim or colour,
            stuff,
            dye=dye and not trim,
            both=True,
        )
    return g, (ys, ws, ds)


def front(
    g, rows, x, y, w, h, family, stuff="cloth", n=10, away=0.0016, colour="ffffff", fold=0.015
):
    """A print laid on the chest, following the cloth."""
    ys, ws, ds = rows

    def at(u, v):
        X, Y = x + (u - 0.5) * w, y + (0.5 - v) * -h
        W, D = np.interp(-Y, ys, ws), np.interp(-Y, ys, ds)
        k = np.clip(1 - np.abs(X / W) ** 2.3, 0, 1) ** (1 / 2.3)
        low = smooth(0.2, ys[-1] * 0.9, -Y)
        q = X / W
        wave = low * fold * (np.sin(q * 11 + 0.7) + 0.45 * np.sin(q * 25 + 5 * Y))
        return X, Y, k * D + wave + 0.004 * np.sin(q * 7 + Y * 26) * (1 - low) + away

    g.at().sheet(
        at, n, n, colour, stuff, uv=lambda u, v: np.stack([u, 1 - v], 2), print_=family, dye=True
    )
    g.parts[-1]["thin"] = True


def tee():
    rows = [
        (0.1, 0.07, 0.045), (0.125, 0.12, 0.05), (0.155, 0.2, 0.05), (0.24, 0.225, 0.06),
        (0.45, 0.222, 0.055), (0.7, 0.23, 0.05),
    ]  # fmt: skip
    g, r = worn(
        "tee", rows, sleeve=((0.15, 0.16), (0.225, 0.2), (0.27, 0.27), (0.292, 0.33)), cuff=0.07,
        arm=0.068, neck=0.075, drop=0.045, fold=0.008, print_=None,
    )  # fmt: skip
    front(g, r, 0, -0.335, 0.21, 0.21, "tee", n=14, fold=0.008)
    return g


def kurti():
    rows = [
        (0.1, 0.062, 0.045), (0.125, 0.11, 0.05), (0.16, 0.18, 0.05), (0.25, 0.2, 0.064),
        (0.45, 0.172, 0.055), (0.7, 0.215, 0.056), (1.0, 0.27, 0.05),
    ]  # fmt: skip
    g, (ys, ws, ds) = worn(
        "kurti", rows, sleeve=((0.13, 0.165), (0.2, 0.225), (0.238, 0.36), (0.25, 0.48)), cuff=0.05,
        neck=0.066, drop=0.07, fold=0.021, trim="d2a040",
    )  # fmt: skip
    # Gold braid round the hem and down the breast.
    a = np.linspace(0, 2 * np.pi, 61)
    k = 1 / (np.abs(np.sin(a)) ** 2.3 + np.abs(np.cos(a)) ** 2.3) ** (1 / 2.3)
    x, z = np.sin(a) * k, np.cos(a) * k
    rowsets = []
    for y in (0.955, 0.985, 0.999):
        w, d = np.interp(y, ys, ws), np.interp(y, ys, ds)
        wave = 0.021 * (np.sin(x * 11 + 0.7) + 0.45 * np.sin(x * 25 - 5 * y))
        wave = wave * np.sign(np.cos(a)) * np.abs(np.cos(a)) ** 0.4
        rowsets.append(
            np.stack([x * w * 1.006, 0 * a - y, z * d * 1.03 + wave + 0.002 * np.sign(z)], 1)
        )
    g.at().grid(np.array(rowsets[::-1]), "d2a040", "cloth", wrap=True)
    for s in (-1, 1):
        y = np.linspace(-0.19, -0.42, 14)
        z = np.interp(-y, ys, ds) + 0.006 + 0.004 * np.sin(y * 26)
        g.grid(
            np.stack([np.stack([0 * y + s * 0.022 + e, y, z], 1) for e in (0.004, -0.004)], 1),
            "d2a040",
            "cloth",
        )
    return g


def sweater():
    """Yak wool, thick, with a patterned yoke."""
    rows = [
        (0.095, 0.07, 0.05), (0.12, 0.12, 0.06), (0.155, 0.2, 0.066), (0.25, 0.235, 0.08),
        (0.5, 0.235, 0.075), (0.66, 0.232, 0.07), (0.7, 0.205, 0.06),
    ]  # fmt: skip
    g, (ys, ws, ds) = worn(
        "sweater", rows, "knit", sleeve=((0.15, 0.17), (0.24, 0.24), (0.285, 0.42), (0.298, 0.6)),
        cuff=0.045, arm=0.075, neck=0.07, drop=0.025, fold=0.005, print_=None,
    )  # fmt: skip
    for y, h, c, n in (
        (0.25, 0.016, "efe8d6", 26),
        (0.285, 0.03, "efe8d6", 13),
        (0.32, 0.016, "26303c", 26),
    ):
        # Bands of diamonds knitted in.
        for k in range(n):
            u = (k + 0.5) / n * 2 - 1
            if abs(u) > 0.93:
                continue
            for face in (1, -1):
                w, d = np.interp(y, ys, ws), np.interp(y, ys, ds)
                X = u * w
                z = d * (1 - abs(u) ** 2.3) ** (1 / 2.3) + 0.0045
                s = w / n * 0.86
                pts = np.array([[0, h / 2], [-s, 0], [0, -h / 2], [s, 0]])
                q = np.c_[X + pts[:, 0], -y + pts[:, 1], np.full(4, z * face)]
                g.at().add(
                    q, np.tile([u * 0.6, 0, face], (4, 1)), q[:, :2],
                    [[0, 1, 2], [0, 2, 3]] if face > 0 else [[0, 2, 1], [0, 3, 2]], c, "knit",
                )  # fmt: skip
                g.parts[-1]["thin"] = True
    return g


def blazer():
    """A gentleman's coat with lapels over a shirt."""
    rows = [
        (0.1, 0.07, 0.05), (0.125, 0.13, 0.056), (0.15, 0.215, 0.06), (0.25, 0.225, 0.072),
        (0.46, 0.2, 0.066), (0.78, 0.222, 0.06),
    ]  # fmt: skip
    g, (ys, ws, ds) = worn(
        "blazer", rows, sleeve=((0.17, 0.165), (0.235, 0.225), (0.262, 0.42), (0.262, 0.66)),
        cuff=0.052, arm=0.066, neck=0.062, drop=0.0, fold=0.004, print_=None,
    )  # fmt: skip

    def lay(points, colour, up, stuff="cloth", dye=False):
        p = np.array(points, float)
        w, d = np.interp(-p[:, 1], ys, ws), np.interp(-p[:, 1], ys, ds)
        z = d * np.clip(1 - np.abs(p[:, 0] / w) ** 2.3, 0, 1) ** (1 / 2.3) + up
        q = np.c_[p, z]
        tris = [[0, k, k + 1] for k in range(1, len(p) - 1)]
        a = q[tris[0]]
        n = np.cross(a[1] - a[0], a[2] - a[0])
        if n[2] < 0:
            tris = [t[::-1] for t in tris]
            n = -n
        g.at().add(q, np.tile(n, (len(p), 1)), p, tris, colour, stuff, dye=dye)

    lay([(-0.045, -0.105), (0.045, -0.105), (0.0, -0.4)], WHITE, 0.006)
    lay(
        [(-0.012, -0.13), (0.012, -0.13), (0.018, -0.33), (0, -0.37), (-0.018, -0.33)],
        "7a1f2c",
        0.0095,
    )
    for s in (-1, 1):
        lay(
            [
                (s * 0.04, -0.098),
                (s * 0.075, -0.12),
                (s * 0.1, -0.2),
                (s * 0.078, -0.215),
                (s * 0.085, -0.235),
                (0, -0.42),
            ],
            "ffffff",
            0.0125,
            dye=True,
        )
        lay(
            [(s * 0.1, -0.52), (s * 0.18, -0.515), (s * 0.18, -0.548), (s * 0.1, -0.553)],
            "ffffff",
            0.0065,
            dye=True,
        )
    for y in (-0.46, -0.55):
        g.at(0.012, y - 0.008, np.interp(-y, ys, ds) + 0.004).ball(
            0.008, 0.008, 0.003, INK, "plastic", 10, 6
        )
    return g


def legs(name, stitch=None):
    """Trousers clipped to a bar by the waist, the legs hanging straight."""
    g = Good(name, hangs=True, reach=0.08)
    g.tube(
        curve(
            [
                (0.0, -0.05, 0),
                (0, -0.03, 0),
                (0.016, -0.02, 0),
                (0.013, -0.002, 0),
                (-0.008, -0.002, 0),
            ],
            14,
        ),
        0.0019,
        STEEL,
        "chrome",
        sides=6,
    )
    g.tube([(-0.17, -0.05, 0), (0.17, -0.05, 0)], 0.003, STEEL, "chrome", sides=8)
    for s in (-1, 1):
        g.at(s * 0.13, -0.095, 0).box(0.022, 0.05, 0.05, "2a2c31", "plastic", r=0.004)

    def seat(a, t):
        y = 0.075 + 0.25 * (1 - t)
        w = np.interp(y, [0.075, 0.2, 0.325], [0.178, 0.203, 0.208])
        d = np.interp(y, [0.075, 0.2, 0.325], [0.022, 0.052, 0.055])
        k = 1 / (np.abs(np.sin(a)) ** 2.4 + np.abs(np.cos(a)) ** 2.4) ** (1 / 2.4)
        return np.sin(a) * k * w, -y, np.cos(a) * k * d

    g.at().form(seat, 40, 8, "ffffff", "cloth", dye=True)
    for s in (-1, 1):

        def leg(a, t, s=s):
            y = 0.27 + 0.77 * (1 - t)
            w = np.interp(y, [0.27, 0.45, 0.7, 1.04], [0.104, 0.099, 0.085, 0.082])
            d = np.interp(y, [0.27, 0.45, 0.7, 1.04], [0.053, 0.055, 0.045, 0.04])
            crease = 0.004 * np.sin(y * 38 + s) * np.sin(a + 0.6) + 0.004 * np.sin(y * 17 + 3 * a)
            return s * 0.103 + np.sin(a) * w, -y, np.cos(a) * d + crease

        g.form(leg, 24, 22, "ffffff", "cloth", dye=True)
        g.at(s * 0.103, -1.04, 0).disc(0.076, 0.004, "221d1a", "cloth", seg=16, down=True)
        g.parts[-1]["p"][:, 2] *= 0.45
        g.at()
        for x in (0.05, 0.15):
            g.at(s * x, -0.128, 0.03, rx=-6).box(0.011, 0.055, 0.005, "ffffff", "cloth", dye=True)
        # Slant pockets, and on denim the seams in thread.
        pocket = curve(
            [(s * 0.1, -0.13, 0.034), (s * 0.13, -0.175, 0.045), (s * 0.188, -0.2, 0.022)], 12
        )
        g.at().tube(
            pocket + [0, 0, 0.0035],
            0.0016 if stitch else 0.0024,
            stitch or "ffffff",
            "cloth",
            sides=5,
            dye=not stitch,
        )
    g.tube(
        curve([(0, -0.12, 0.031), (0.002, -0.2, 0.054), (0, -0.28, 0.058)], 12),
        0.0022,
        stitch or "ffffff",
        "cloth",
        sides=5,
        dye=not stitch,
    )
    g.at(0, -0.1, 0.0265).ball(0.008, 0.008, 0.003, BRASS, "brass", 10, 6)
    return g


def jeans():
    return legs("jeans", stitch="c8862e")


def trousers():
    return legs("trousers")


def jeans_fold():
    """Jeans folded in four, the back pocket up."""
    g = Good("jeans_fold")
    g.folded(0.27, 0.042, 0.3, "ffffff", "cloth", layers=3, seed=4, dye=True)
    g.at(0.05, 0.0425, 0.05).box(0.11, 0.003, 0.12, "ffffff", "cloth", r=0.0015, dye=True)
    for s in (-1, 1):
        g.at(0.05 + s * 0.05, 0.045, 0.05).box(0.0016, 0.001, 0.112, "c8862e", "cloth", r=0.0003)
    g.at(0.05, 0.045, 0.105).box(0.1, 0.001, 0.0016, "c8862e", "cloth", r=0.0003)
    g.at(0.075, 0.0455, 0.012).box(0.05, 0.002, 0.034, "8a5a30", "leather", r=0.0008)
    return g


def sari():
    """A sari hung over a rail in even pleats, its woven border and end panel in gold."""
    g = Good("sari", hangs=True, reach=0.08)

    def drape(long, z0, wide):
        def at(u, v):
            m = v * long
            pleat = 0.013 * np.sin(u * np.pi * 9) * smooth(0, 0.16, m)
            return (
                (u - 0.5) * wide * (1 - 0.1 * np.sin(np.pi * v)),
                0.011 - m,
                z0 + pleat + 0.008 * np.sin(u * 7 + m * 4),
            )

        return at

    gold = "d8a63a"

    for long, z, w in ((1.32, 0.02, 0.4), (1.05, -0.02, 0.4)):
        at = drape(long, z, w)
        # The border is a cloth of its own so that the dye leaves it alone.
        for a, b, c, d in (
            (0.09, 0.91, 0.0, 0.85),
            (0.0, 0.09, 0.0, 1.0),
            (0.91, 1.0, 0.0, 1.0),
            (0.09, 0.91, 0.85, 1.0),
        ):
            body = a == 0.09 and c == 0.0
            g.sheet(
                lambda u, v, a=a, b=b, c=c, d=d, at=at: at(a + (b - a) * u, c + (d - c) * (1 - v)),
                36 if b - a > 0.5 else 6,
                26 if d - c > 0.5 else 6,
                "ffffff" if body else gold,
                "cloth",
                uv=lambda u, v, a=a, b=b, c=c, d=d, long=long: np.stack(
                    [(a + (b - a) * u) * 0.8 / REPEAT, (c + (d - c) * (1 - v)) * long / REPEAT], 2
                ),
                dye=body,
                both=True,
                print_="cloth" if body else None,
            )
    t = np.linspace(0, np.pi, 9)
    p = np.stack(
        [
            np.stack([np.full(9, x), 0.011 + 0.012 * np.sin(t), -0.022 * np.cos(t)], 1)
            for x in (0.2, -0.2)
        ],
        1,
    )
    g.grid(p, "ffffff", "cloth", dye=True, both=True)
    return g


def garment_bag():
    """A pressed suit in the cleaner's clear film, with its ticket."""
    g, _ = blazer(), 0
    g.name = "garment_bag"

    def bag(a, t):
        y = -0.98 + 0.88 * t
        w = np.interp(-y, [0.1, 0.13, 0.2, 0.98], [0.02, 0.13, 0.27, 0.285])
        p = np.stack([np.sin(a), y * 2, np.cos(a)], 2)
        return np.sin(a) * w, y, np.cos(a) * (0.09 + 0.012 * noise(p, 7, 2))

    g.at().form(bag, 40, 18, "e8f0f2", "plastic", glass=True, value=0.1)
    g.at(0.05, -0.3, 0.103, rz=4).box(0.05, 0.075, 0.001, "f2d23c", "paper", r=0.0003)
    return g


def shoes(name, last, upper, sole_colour, soles, gap=0.052, **kw):
    """A pair, the left one mirrored."""
    g = Good(name)
    one = Good("one")
    upper(one, last)
    soles(one, last, sole_colour)
    for s in (-1, 1):
        for q in one.parts:
            p, n, t = q["p"] * [s, 1, 1], q["n"] * [s, 1, 1], q["t"]
            g.parts.append(
                {**q, "p": p + [s * gap, 0, 0.004 * s], "n": n, "t": t if s > 0 else t[:, ::-1]}
            )
    return g


BOX = (-0.056, -0.004, -0.15), (0.056, 0.135, 0.15)


def low_last(toe=1.0, high=1.0):
    def last(p):
        a = ellipsoid(p, (0.004, 0.036, 0.085), (0.042 * toe, 0.032, 0.058 * (2 - toe)))
        b = limb(p, (0, 0.045, -0.09), (0.002, 0.046, 0.05), 0.036, 0.038)
        c = limb(p, (0, 0.06, -0.085), (0, 0.085 * high, -0.082), 0.036, 0.034)
        d = limb(p, (0, 0.05, 0.05), (0, 0.082, -0.03), 0.032, 0.033)
        return union(union(union(a, b, 0.03), c, 0.03), d, 0.03)

    return last


def flat_sole(thick, wide=0.004, wave=0.0):
    def soles(one, last, colour):
        def sdf(p):
            q = p.copy()
            q[..., 1] = 0.03
            side = last(q) - wide
            top = (
                thick
                + wave * smooth(-0.02, -0.13, p[..., 2])
                + 0.03 * np.clip(p[..., 2] - 0.09, 0, 1)
            )
            return np.maximum(
                side,
                np.maximum(
                    -p[..., 1] + 0.18 * np.clip(p[..., 2] - 0.09, 0, 1) ** 1.2, p[..., 1] - top
                ),
            )

        one.sculpt(sdf, *BOX, 0.0032, colour, "rubber", faces=700)

    return soles


def laced(one, last, rows, colour="f4f2ec"):
    eyes = []
    for y, z in rows:
        pair = []
        for s in (-1, 1):
            p = np.array([s * 0.017, y + 0.08, z + 0.08])
            for _ in range(60):
                p = p + np.array([0, -0.7071, -0.7071]) * max(float(last(p)), 0) * 0.8
            pair.append(p + [0, 0.0025, 0.0025])
        eyes.append(pair)
    for (a, b), (c, d) in zip(eyes[:-1], eyes[1:], strict=True):
        for p, q in ((a, d), (b, c), (a, b)):
            one.tube(
                curve([p, (p + q) / 2 + [0, 0.003, 0.003], q], 5), 0.0021, colour, "cloth", sides=5
            )
    p, q = eyes[-1]
    for s in (-1, 1):
        k = (p + q) / 2 + [0, 0.002, 0.003]
        one.tube(
            curve(
                [
                    k,
                    k + [s * 0.02, 0.009, 0.004],
                    k + [s * 0.031, -0.004, 0.012],
                    k + [s * 0.012, -0.002, 0.008],
                    k,
                ],
                12,
            ),
            0.002,
            colour,
            "cloth",
            sides=5,
        )


def shoe_sport():
    def upper(one, last):
        def skin_(p):
            open_ = limb(p, (0, 0.105, -0.08), (0, 0.16, -0.08), 0.03, 0.05)
            tongue = np.maximum(p[..., 1] - 0.1 - 0.12 * np.clip(-p[..., 2] - 0.05, 0, 1), last(p))
            return cut(np.maximum(tongue, 0.012 - p[..., 1]), open_, 0.004)

        one.sculpt(skin_, *BOX, 0.003, "ffffff", "nylon", faces=1500, dye=True)
        # Toe cap, heel counter and a flash down the side.
        cap = lambda p: np.maximum(
            last(p) - 0.0018, np.maximum(0.105 - p[..., 2] + 0.4 * p[..., 1], 0.012 - p[..., 1])
        )
        heel = lambda p: np.maximum(
            last(p) - 0.0018, np.maximum(p[..., 2] + 0.098 - 0.35 * p[..., 1], p[..., 1] - 0.09)
        )
        flash = lambda p: np.maximum(
            last(p) - 0.002,
            np.abs(p[..., 1] - 0.05 + 0.45 * (p[..., 2] + 0.02))
            - 0.008
            + 0.09 * np.clip(p[..., 2], 0, 1)
            + 10 * np.clip(np.abs(p[..., 2] + 0.015) - 0.055, 0, 1),
        )
        for f, c in ((cap, "f1f1ee"), (heel, "2a2c31"), (flash, "f4f4f0")):
            one.sculpt(f, *BOX, 0.003, c, "leather", faces=420)
        laced(one, last, [(0.074, 0.052), (0.084, 0.034), (0.094, 0.016), (0.102, -0.002)])

    return shoes("shoe_sport", low_last(), upper, "f3f2ee", flat_sole(0.026, 0.005, 0.012))


def shoe_leather():
    def upper(one, last):
        def skin_(p):
            open_ = limb(p, (0, 0.1, -0.075), (0, 0.16, -0.075), 0.028, 0.05)
            return cut(
                np.maximum(last(p), np.maximum(0.01 - p[..., 1], p[..., 1] - 0.094)), open_, 0.003
            )

        one.sculpt(skin_, *BOX, 0.003, "ffffff", "leather", faces=1700, dye=True, value=0)
        seam = lambda p: np.maximum(
            last(p) - 0.0014, np.abs(p[..., 2] - 0.062 + 0.5 * np.abs(p[..., 0])) - 0.0024
        )
        one.sculpt(seam, *BOX, 0.0028, "ffffff", "leather", faces=300, dye=True)
        laced(one, last, [(0.08, 0.036), (0.088, 0.02), (0.096, 0.004)], "1a1310")

    def soles(one, last, colour):
        flat_sole(0.011, 0.004)(one, last, colour)
        heel = lambda p: np.maximum(
            last(np.stack([p[..., 0], 0 * p[..., 1] + 0.035, p[..., 2]], -1)) - 0.003,
            np.maximum(np.maximum(-p[..., 1], p[..., 1] - 0.02), p[..., 2] + 0.045),
        )
        one.sculpt(heel, *BOX, 0.003, colour, "rubber", faces=200)

    return shoes("shoe_leather", low_last(0.88), upper, "1d1613", soles)


def shoe_lady():
    """Court shoes on a slim heel."""

    def at_foot(p):
        # The foot stands on a wedge: undo the lift before measuring.
        q = p.copy()
        q[..., 1] = p[..., 1] - 0.062 * smooth(0.05, -0.085, p[..., 2])
        return q

    def last(p):
        q = at_foot(p)
        a = ellipsoid(q, (0.003, 0.02, 0.078), (0.036, 0.021, 0.06))
        b = limb(q, (0, 0.028, -0.092), (0.002, 0.024, 0.05), 0.027, 0.031)
        return union(a, b, 0.03) * 0.8

    def upper(one, _last):
        def skin_(p):
            q = at_foot(p)
            well = np.maximum(
                limb(q, (0, 0.05, -0.085), (0, 0.045, 0.042), 0.026, 0.03), 0.009 - q[..., 1]
            )
            return np.maximum(cut(last(p), well, 0.003), 0.003 - q[..., 1]) * 0.9

        one.sculpt(skin_, *BOX, 0.0026, "ffffff", "leather", faces=1700, dye=True)

    def soles(one, _last, colour):
        one.tube(
            curve([(0, 0.07, -0.095), (0, 0.035, -0.104), (0, 0.0, -0.106)], 8),
            [0.017, 0.0075, 0.0062],
            "ffffff",
            "leather",
            sides=10,
            dye=True,
        )
        flat = lambda p: np.maximum(last(p) - 0.001, np.abs(at_foot(p)[..., 1] - 0.0025) - 0.0025)
        one.sculpt(flat, *BOX, 0.0028, colour, "leather", faces=300)

    return shoes("shoe_lady", None, upper, "2a1d18", soles, gap=0.045)


def outline_foot(k=1.0, n=40):
    a = np.linspace(0, 2 * np.pi, n, endpoint=False)
    z = np.cos(a) * 0.13
    x = np.sin(a) * (0.036 + 0.011 * smooth(-0.05, 0.08, z)) * (1 + 0.1 * np.cos(2 * a)) * k
    return np.stack([x + 0.004 * smooth(0, 0.12, z), z], 1)


def slippers(name, strap):
    g = Good(name)
    one = Good("one")
    o = outline_foot()
    for y0, h, c, dye, k in (
        (0.0, 0.007, "26282c", False, 1.0),
        (0.007, 0.011, "ffffff", True, 1.0),
    ):
        one.at(0, y0 + h / 2, 0, rx=90).plate(
            np.c_[o[:, 0] * k, o[:, 1]], h, c, "rubber", bevel=0.002, dye=dye
        )
    strap(one.at())
    for s in (-1, 1):
        g.copy(one, x=s * 0.055, ry=-s * 4)
    return g


def slipper():
    """Rubber flip-flops."""

    def strap(g):
        for s in (-1, 1):
            g.tube(
                curve(
                    [
                        (0.002, 0.018, 0.075),
                        (s * 0.012, 0.036, 0.055),
                        (s * 0.034, 0.042, 0.005),
                        (s * 0.041, 0.016, -0.035),
                    ],
                    14,
                ),
                0.0058,
                "ffffff",
                "rubber",
                sides=8,
                flat=0.6,
                dye=True,
            )
        g.at(0.002, 0.016, 0.076).ball(0.0055, 0.011, 0.0055, "ffffff", "rubber", 8, 6, dye=True)

    return slippers("slipper", strap)


def sandal():
    """Leather sandals with two crossed straps and a buckle."""

    def strap(g):
        for z, w, h in ((0.055, 0.028, 0.034), (0.0, 0.03, 0.046)):

            def band(u, v, z=z, w=w, h=h):
                a = np.pi * u
                return (
                    np.cos(a) * 0.046,
                    0.014 + np.sin(a) ** 0.75 * h,
                    z + (v - 0.5) * w - 0.012 * np.cos(a),
                )

            g.at().sheet(band, 18, 2, "7a4a26", "leather", metres=(0.12, w), both=True)
        g.at(0.03, 0.052, 0.002, rz=-35).box(0.014, 0.003, 0.02, BRASS, "brass", r=0.001)
        g.at(0, 0.0, 0).tube(
            curve(
                [
                    (-0.04, 0.016, -0.06),
                    (-0.036, 0.055, -0.095),
                    (0, 0.06, -0.125),
                    (0.036, 0.055, -0.095),
                    (0.04, 0.016, -0.06),
                ],
                16,
            ),
            0.006,
            "7a4a26",
            "leather",
            sides=8,
            flat=0.5,
        )

    return slippers("sandal", strap)


def shoe_box():
    g = Good("shoe_box")
    g.box(0.19, 0.088, 0.31, "ffffff", "paper", r=0.001, seg=2, prints=dict(front="shoebox"))
    g.at(0, 0.088, 0).box(0.196, 0.028, 0.316, "26282c", "paper", r=0.0015, seg=2)
    return g


def handbag():
    g = Good("handbag")

    def body(a, t):
        k = 1 / (np.abs(np.sin(a)) ** 5 + np.abs(np.cos(a)) ** 5) ** (1 / 5)
        x, z = np.sin(a) * k, np.cos(a) * k
        w = 0.155 - 0.018 * t
        d = (0.062 - 0.03 * t**1.4) * (1 + 0.04 * np.sin(x * 5))
        e = np.minimum(1, (np.minimum(t, 1.02 - t) / 0.05) ** 0.5)
        return x * w * (0.8 + 0.2 * e), 0.004 + t * 0.21, z * d * (0.4 + 0.6 * e)

    g.form(body, 44, 16, "ffffff", "leather", dye=True)
    g.at(0, 0.214, 0).box(0.25, 0.006, 0.02, "2a2320", "leather", r=0.002)
    for s in (-1, 1):
        g.at().tube(
            curve(
                [
                    (-0.085, 0.165, s * 0.043),
                    (-0.082, 0.24, s * 0.036),
                    (-0.05, 0.32, s * 0.024),
                    (0, 0.342, s * 0.02),
                    (0.05, 0.32, s * 0.024),
                    (0.082, 0.24, s * 0.036),
                    (0.085, 0.165, s * 0.043),
                ],
                26,
            ),
            0.0065,
            "ffffff",
            "leather",
            sides=8,
            dye=True,
        )
        for x in (-0.085, 0.085):
            g.at(x, 0.15, s * 0.046, rx=-s * 6).box(
                0.024, 0.032, 0.006, "ffffff", "leather", r=0.003, dye=True
            )
            g.at(x, 0.176, s * 0.049).ball(0.006, 0.004, 0.003, BRASS, "brass", 8, 5)
    g.at(0, 0.09, 0.0575, rx=-7).box(0.12, 0.075, 0.006, "ffffff", "leather", r=0.004, dye=True)
    g.at(0, 0.128, 0.0605, rx=-7).box(0.026, 0.016, 0.006, BRASS, "brass", r=0.002)
    return g


def belts():
    """A belt hanging by its buckle."""
    g = Good("belts", hangs=True, reach=0.05)
    n = 30

    def strap(u, v):
        y = -0.035 - v * 0.98
        return (
            (u - 0.5) * 0.034 * np.where(v > 0.97, 1 - (v - 0.97) * 22, 1) + 0.004 * np.sin(v * 5),
            y,
            0.0035 * np.sin(v * 7),
        )

    g.sheet(
        lambda u, v: strap(u, 1 - v),
        4,
        n,
        "ffffff",
        "leather",
        metres=(0.034, 1),
        both=True,
        dye=True,
    )
    for x in (-0.013, 0.013):
        g.tube(
            curve(
                [
                    (x + 0.004 * np.sin(k), -0.05 - k * 0.19, 0.0035 * np.sin(k * 1.35) + 0.0012)
                    for k in np.linspace(0, 5, 8)
                ],
                24,
            ),
            0.0005,
            "7d6248",
            "cloth",
            sides=4,
            caps=False,
        )
    g.tube(
        np.array(
            [
                (-0.022, 0.0, 0.002),
                (0.022, 0.0, 0.002),
                (0.022, -0.042, 0.004),
                (-0.022, -0.042, 0.004),
                (-0.022, 0.0, 0.002),
            ]
        ),
        0.0032,
        STEEL,
        "chrome",
        sides=8,
    )
    g.tube([(0, -0.04, 0.005), (0, -0.001, 0.007)], 0.0022, STEEL, "chrome", sides=6)
    g.at(0, -0.068, 0.0).box(0.04, 0.011, 0.012, "ffffff", "leather", r=0.002, dye=True)
    return g


def trolley():
    """A hard-shelled travel case on four wheels."""
    g = Good("trolley")

    def ribs(p):
        x = p[:, 0]
        k = (
            np.exp(-(((x / 0.034 + 0.5) % 1 - 0.5) ** 2) * 60)
            * (np.abs(x) < 0.155)
            * (np.abs(p[:, 2]) > 0.08)
        )
        return p - np.stack([0 * x, 0 * x, np.sign(p[:, 2]) * 0.005 * k], 1)

    g.at(0, 0.045, 0).box(
        0.38, 0.55, 0.23, "ffffff", "plastic", r=0.045, seg=3, crisp=20, dye=True, skew=ribs
    )
    g.at(0, 0.045, 0).box(0.384, 0.552, 0.012, "24262a", "rubber", r=0.004)
    for x in (-0.15, 0.15):
        for z in (-0.075, 0.075):
            g.at(x, 0.022, z, rz=90).lathe(
                [
                    (0.0001, -0.011),
                    (0.02, -0.011),
                    (0.022, -0.006),
                    (0.022, 0.006),
                    (0.02, 0.011),
                    (0.0001, 0.011),
                ],
                "26282c",
                "rubber",
                seg=14,
            )
            g.at(x, 0.02, z).box(0.036, 0.034, 0.036, "3a3d42", "plastic", r=0.006)
    for s in (-1, 1):
        g.at().tube(
            [(s * 0.09, 0.59, -0.09), (s * 0.09, 0.79, -0.09)], 0.007, STEEL, "chrome", sides=8
        )
    g.at(0, 0.785, -0.09).box(0.22, 0.026, 0.03, "24262a", "plastic", r=0.009, seg=2)
    g.at(0, 0.592, 0.0).box(0.15, 0.02, 0.026, "24262a", "rubber", r=0.006)
    return g


def satchel():
    """A school rucksack with a front pocket."""
    g = Good("satchel")

    def body(p):
        a = block(p, (0, 0.2, 0), (0.145, 0.195, 0.07), 0.05)
        b = block(p, (0, 0.12, 0.09), (0.115, 0.095, 0.035), 0.03)
        return union(a, b, 0.012) + 0.0018 * noise(p, 26, 4)

    g.sculpt(
        body,
        (-0.17, -0.01, -0.09),
        (0.17, 0.42, 0.15),
        0.006,
        "ffffff",
        "nylon",
        faces=2400,
        dye=True,
    )
    for y, z, w in ((0.2, 0.121, 0.1), (0.33, 0.072, 0.125)):
        a = np.linspace(-1, 1, 20)
        path = np.stack([a * w, y - 0.05 * smooth(0.7, 1, np.abs(a)), 0 * a + 0.3], 1)
        g.at().tube(skin(body, path, (0, 0, -1)), 0.0035, "1c1e21", "plastic", sides=6)
        g.at(w * 0.7, y - 0.026, z + 0.003).box(0.006, 0.026, 0.004, STEEL, "steel", r=0.001)
    g.at(0, 0.09, 0.126).box(0.075, 0.05, 0.003, "e8e4da", "plastic", r=0.001)
    g.at().tube(
        curve(
            [
                (-0.03, 0.385, -0.04),
                (-0.026, 0.43, -0.045),
                (0.026, 0.43, -0.045),
                (0.03, 0.385, -0.04),
            ],
            12,
        ),
        0.007,
        "1c1e21",
        "nylon",
        sides=8,
        flat=0.5,
    )
    for s in (-1, 1):
        g.tube(
            curve(
                [
                    (s * 0.06, 0.38, -0.06),
                    (s * 0.085, 0.33, -0.105),
                    (s * 0.09, 0.16, -0.11),
                    (s * 0.115, 0.04, -0.07),
                ],
                18,
            ),
            0.021,
            "1c1e21",
            "nylon",
            sides=8,
            flat=0.35,
        )
    return g


def topi():
    """A Dhaka cap, higher on one side."""
    g = Good("topi")
    g.form(
        lambda a, t: (
            np.sin(a) * (0.083 - 0.012 * t),
            t * (0.082 + 0.018 * np.sin(a + 0.5)),
            np.cos(a) * (0.1 - 0.014 * t),
        ),
        48,
        8,
        "ffffff",
        "cloth",
        uv=None,
        dye=True,
        print_="cloth",
    )
    g.parts[-1]["uv"] = g.parts[-1]["uv"] / 0.09
    g.form(
        lambda a, t: (
            np.sin(a) * 0.071 * (1 - t),
            0.082 + 0.018 * np.sin(a + 0.5) * (1 - t) - 0.012 * np.sin(np.pi * t),
            np.cos(a) * 0.086 * (1 - t),
        ),
        48,
        8,
        "ffffff",
        "cloth",
        dye=True,
        print_="cloth",
    )
    g.parts[-1]["uv"] = g.parts[-1]["uv"] / 0.09
    return g


def socks():
    """Three pairs on a card, hung by its header."""
    g = Good("socks", hangs=True, reach=0.05)
    g.at(0, -0.055, 0).box(
        0.1,
        0.055,
        0.012,
        "ffffff",
        "paper",
        r=0.001,
        prints=dict(front=("gear", (0, 0.25, 1, 0.8)), back="gear"),
    )
    for k in range(3):
        z, x = 0.004 - k * 0.006, (k - 1) * 0.012
        o = np.array(
            [
                (-0.034, 0),
                (0.034, 0),
                (0.036, -0.13),
                (0.06, -0.185),
                (0.052, -0.215),
                (0.02, -0.21),
                (-0.03, -0.165),
            ]
        ) * [1, 1]
        g.at(x, -0.05, z).plate(
            curve(np.vstack([o, o[:1]]), 30)[:-1], 0.007, "ffffff", "knit", bevel=0.003, dye=True
        )
    for k in range(3):
        g.at(0, -0.075 - k * 0.022, 0.0082).box(
            0.074, 0.008, 0.001, "f1efe8" if k % 2 else "26282c", "knit", r=0.0003
        )
    return g


def mannequin():
    """A shop figure in a kurta and shawl on a chromed foot."""
    g = Good("mannequin", reach=0.2)
    g.lathe(
        [(0.0001, 0), (0.16, 0), (0.165, 0.006), (0.15, 0.012), (0.012, 0.018), (0.011, 0.62)],
        STEEL,
        "chrome",
        seg=32,
        bend=50,
    )
    rows = np.array(
        [
            (0.62, 0.0, 0.0),
            (0.63, 0.27, 0.15),
            (0.8, 0.235, 0.135),
            (1.0, 0.185, 0.125),
            (1.14, 0.155, 0.115),
            (1.24, 0.17, 0.125),
            (1.32, 0.185, 0.12),
            (1.4, 0.19, 0.095),
            (1.45, 0.13, 0.075),
            (1.48, 0.06, 0.058),
        ]
    )

    def figure(a, t):
        y = 0.62 + 0.86 * t
        w, d = np.interp(y, rows[:, 0], rows[:, 1]), np.interp(y, rows[:, 0], rows[:, 2])
        low = smooth(1.1, 0.64, y)
        k = 1 + low * (0.09 * np.sin(a * 9) + 0.04 * np.sin(a * 17 + 2))
        bust = (
            0.028
            * np.exp(-(((y - 1.27) / 0.06) ** 2))
            * np.exp(-(((np.abs(np.sin(a)) - 0.5) / 0.3) ** 2))
            * (np.cos(a) > 0)
        )
        return np.sin(a) * w * k, y, np.cos(a) * d * k + bust

    g.form(figure, 72, 40, "ffffff", "cloth", dye=True, print_="cloth")
    q = g.parts[-1]
    q["uv"] = np.stack(
        [np.arctan2(q["p"][:, 0], q["p"][:, 2]) * 0.2 / REPEAT, -q["p"][:, 1] / REPEAT], 1
    )
    g.lathe([(0.0001, 0.63), (0.26, 0.632)], "2a2420", "cloth", seg=24)
    skin_ = "e6d2be"
    g.lathe(
        [(0.056, 1.465), (0.05, 1.5), (0.046, 1.56), (0.047, 1.6), (0.03, 1.612), (0.0001, 1.614)],
        skin_,
        "plastic",
        seg=24,
    )
    for s in (-1, 1):
        g.at().tube(
            curve(
                [
                    (s * 0.15, 1.375, 0),
                    (s * 0.2, 1.31, 0.005),
                    (s * 0.235, 1.16, 0.012),
                    (s * 0.225, 1.02, 0.05),
                ],
                18,
            ),
            [0.03, 0.05, 0.045, 0.05],
            "ffffff",
            "cloth",
            sides=14,
            dye=True,
            print_="cloth",
        )
        g.parts[-3]["uv"] = g.parts[-3]["uv"] / REPEAT
        g.tube(
            curve([(s * 0.226, 1.04, 0.045), (s * 0.215, 0.9, 0.09), (s * 0.205, 0.8, 0.11)], 10),
            [0.03, 0.022, 0.028],
            skin_,
            "plastic",
            sides=10,
        )
    # A shawl over one shoulder.
    line = curve(
        [
            (-0.13, 0.85, 0.17),
            (-0.135, 1.1, 0.16),
            (-0.12, 1.3, 0.145),
            (-0.115, 1.42, 0.05),
            (-0.12, 1.4, -0.09),
            (-0.13, 1.1, -0.15),
        ],
        34,
    )
    way = np.linspace(0, 1, 34)
    pts = []
    for e in np.linspace(-1, 1, 11):
        pts.append(
            line + np.stack([0 * way + e * 0.05, 0 * way, 0.008 * np.sin(e * 9 + way * 5)], 1)
        )
    g.at().grid(np.stack(pts, 1)[:, ::-1], "b8342c", "cloth", both=True)
    return g


GOODS = {
    f.__name__: f
    for f in (
        tee, kurti, sweater, blazer, jeans, trousers, jeans_fold, sari, garment_bag, shoe_sport,
        shoe_leather, shoe_lady, slipper, sandal, shoe_box, handbag, belts, trolley, satchel, topi,
        socks, mannequin,
    )
}  # fmt: skip

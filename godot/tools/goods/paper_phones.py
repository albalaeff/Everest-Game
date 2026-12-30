"""Books, maps, phones and what a pharmacy keeps."""

import numpy as np
from form import Good, curve, noise, rgb, smooth

INK, STEEL, BRASS, WHITE = "1c1e21", "c9cdcf", "c89a45", "f1efe8"


def leaves(p, _n, _uv):
    """The cut edge of a block of pages."""
    return rgb("ece2cb") * (0.86 + 0.14 * np.sin(p[:, 0] * 9000 + 40 * noise(p, 30, 1)))[:, None]


def book():
    """A paperback standing spine out; turned a quarter it shows its cover."""
    g = Good("book")
    w, h, d = 0.03, 0.2, 0.135
    g.at(0, 0.003, -0.001).box(
        w - 0.003, h - 0.006, d - 0.004, leaves, "paper", r=0.0006, crisp=4
    ).at()
    g.box(
        0.0016,
        h,
        d,
        "ffffff",
        "paper",
        r=0.0006,
        skew=lambda p: p + [w / 2, 0, 0],
        prints=dict(right="cover"),
    )
    g.box(
        0.0016,
        h,
        d,
        "ffffff",
        "paper",
        r=0.0006,
        skew=lambda p: p - [w / 2, 0, 0],
        prints=dict(left=("cover", (0.02, 0.86, 0.98, 0.99))),
    )
    a = np.linspace(-1, 1, 17)
    x, z = np.sin(a * np.pi / 2) * (w / 2 + 0.0008), d / 2 - 0.0012 + 0.0034 * np.cos(a * np.pi / 2)
    p = np.stack([np.stack([x, 0 * a + y, z], 1) for y in (0, h)])
    uv = np.stack([np.stack([(a + 1) / 2, 0 * a + v], 1) for v in (1, 0)])
    g.grid(p, "ffffff", "paper", uv=uv, print_="spine")
    return g


def book_thick():
    g = Good("book_thick")
    w, h, d = 0.05, 0.245, 0.175
    g.at(0, 0.004, -0.002).box(
        w - 0.006, h - 0.008, d - 0.006, leaves, "paper", r=0.0006, crisp=4
    ).at()
    for s in (-1, 1):
        g.at(s * w / 2, 0, 0).box(
            0.003,
            h,
            d,
            "ffffff",
            "cloth" if s < 0 else "paper",
            r=0.0012,
            prints=dict(right="cover") if s > 0 else dict(left=("cover", (0.02, 0.86, 0.98, 0.99))),
        )
    g.at()
    a = np.linspace(-1, 1, 21)
    x, z = np.sin(a * np.pi / 2) * (w / 2 + 0.0015), d / 2 - 0.002 + 0.008 * np.cos(a * np.pi / 2)
    p = np.stack([np.stack([x, 0 * a + y, z], 1) for y in (0, h)])
    uv = np.stack([np.stack([(a + 1) / 2, 0 * a + v], 1) for v in (1, 0)])
    g.grid(p, "ffffff", "paper", uv=uv, print_="spine")
    return g


def map_folded():
    """A folded trekking map."""
    g = Good("map_folded")
    w, h, d = 0.112, 0.225, 0.011
    zig = lambda p, _n, _uv: (
        rgb("efe9da") * (0.72 + 0.28 * (np.abs((p[:, 2] / 0.0022) % 1 - 0.5) * 2))[:, None]
    )
    g.box(
        w - 0.001,
        h - 0.001,
        d,
        zig,
        "paper",
        r=0.0008,
        crisp=8,
        prints=dict(front="map", back="map"),
        skew=lambda p: (
            p
            + np.stack(
                [
                    0 * p[:, 0],
                    0 * p[:, 0],
                    0.0022 * np.sin(p[:, 0] * 40) * np.sign(p[:, 2])
                    + 0.0015 * np.sin(p[:, 1] * 21),
                ],
                1,
            )
        ),
    )
    return g


def pens():
    """Pens and pencils in a printed tin cup."""
    g = Good("pens")
    r, h = 0.036, 0.095
    g.lathe(
        [(0.0001, 0), (r, 0), (r, h), (r * 0.96, h), (r * 0.95, 0.03), (0.0001, 0.03)],
        "ffffff",
        "enamel",
        seg=28,
        dye=True,
    )
    rng = np.random.default_rng(7)
    for k in range(13):
        a = k * 2.4
        q = 0.02 * np.sqrt(k / 13)
        foot = np.array([np.sin(a) * q * 0.6, 0.032, np.cos(a) * q * 0.6])
        way = np.array([np.sin(a) * 0.16, 1, np.cos(a) * 0.16]) / np.hypot(1, 0.16)
        top = foot + way * rng.uniform(0.115, 0.14)
        c = ["1f5f8a", "c4281f", "1c1e21", "e6b422", "2f7a4a", "f0ece0"][k % 6]
        g.tube([foot, top], 0.0036, c, "plastic", sides=6)
        if k % 2:
            g.tube([top, top + way * 0.012], [0.0036, 0.0008], "d9b98a", "wood", sides=6)
        else:
            g.tube([top - way * 0.035, top + way * 0.002], 0.0044, INK, "plastic", sides=8)
    return g


# Phones -------------------------------------------------------------------------------------


def slab(g, w, h, d, colour, stuff, corner=0.009, **kw):
    """A rounded flat body standing on its lower edge."""
    a = np.linspace(0, np.pi / 2, 6)
    c = np.vstack(
        [
            np.c_[
                sx * (w / 2 - corner) + corner * np.cos(a + k * np.pi / 2),
                sy * (h / 2 - corner) + corner * np.sin(a + k * np.pi / 2),
            ]
            for k, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1)))
        ]
    )
    return g.plate(c, d, colour, stuff, bevel=min(0.0016, d * 0.3), **kw)


def phone():
    """A phone lit up on its counter stand, tethered."""
    g = Good("phone")
    g.box(0.07, 0.006, 0.075, "ffffff", "plastic", r=0.002, seg=2, value=0.3)
    g.tube([(0, 0.004, -0.018), (0, 0.055, -0.026)], 0.0075, STEEL, "chrome", sides=12)
    g.at(0, 0.092, 0.0, rx=-16)
    w, h, d = 0.0735, 0.155, 0.0082
    slab(g, w, h, d, "3a3d43", "chrome")
    g.sheet(
        lambda u, v: ((u - 0.5) * (w - 0.004), (v - 0.5) * (h - 0.005), 0 * u + d / 2 + 0.0003),
        1,
        1,
        "ffffff",
        "screen",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="screen",
    )
    g.at().tube(
        curve(
            [(0, 0.05, -0.03), (0.012, 0.02, -0.045), (0.03, 0.004, -0.05), (0.055, 0.003, -0.075)],
            14,
        ),
        0.0016,
        WHITE,
        "rubber",
        sides=5,
    )
    g.at(0, 0.0058, 0.026).box(
        0.046, 0.0006, 0.017, "ffffff", "paper", r=0.0001, prints=dict(top="price")
    ).at()
    return g


def phone_box():
    g = Good("phone_box")
    g.box(
        0.092,
        0.168,
        0.048,
        WHITE,
        "paper",
        r=0.0008,
        seg=3,
        crisp=2,
        prints=dict(
            front="handset",
            back="handset",
            left=("handset", (0.0, 0.03, 0.07, 0.5)),
            right=("handset", (0.0, 0.03, 0.07, 0.5)),
            top=("handset", (0.0, 0.0, 0.3, 0.02)),
        ),
    )
    return g


def carded(name, dress, w=0.085, h=0.17):
    """Something small on a printed card with a hole. Hangs from y = 0."""

    def make():
        g = Good(name, hangs=True, reach=0.04)
        g.at(0, -h, 0).box(w, h - 0.008, 0.0012, "ffffff", "paper", r=0.0003, dye=True)
        g.at(0, -0.032, 0.0008).box(w * 0.9, 0.018, 0.0004, WHITE, "paper", r=0.0001)
        g.at(0, -0.028, 0.0011).box(w * 0.6, 0.004, 0.0004, INK, "paper", r=0.0001)
        g.at(0, -h + 0.004, 0.0009).box(w * 0.75, 0.0035, 0.0003, WHITE, "paper", r=0.0001)
        g.at(0, -0.011, 0.001).box(0.02, 0.004, 0.0006, INK, "plastic", r=0.0002)
        g.at()
        dress(g, w, h)
        return g

    return make


def on_case(g, w, h):
    g.at(0, -h * 0.57, 0.008)
    slab(g, 0.067, 0.115, 0.009, "ffffff", "rubber", corner=0.011, dye=True)
    g.at(-0.019, -h * 0.57 + 0.036, 0.0128).box(0.021, 0.021, 0.0012, INK, "glaze", r=0.0005)
    for x, y in ((-0.0045, 0.0045), (0.0045, 0.0045), (-0.0045, -0.0045)):
        g.at(-0.019 + x, -h * 0.57 + 0.0465 + y, 0.0138, rx=90).lathe(
            [(0.0036, 0), (0.0034, 0.0012), (0.0001, 0.0008)], STEEL, "chrome", seg=10
        )


def on_cable(g, w, h):
    for k in range(4):
        a = np.linspace(0, 2 * np.pi, 21)
        r = 0.026 + 0.0008 * (k % 3)
        g.at().tube(
            np.stack(
                [
                    np.sin(a) * r,
                    -h * 0.55 + np.cos(a) * r * 1.25,
                    0 * a + 0.004 + 0.0032 * (k // 2) + 0.0008 * np.sin(a * 2 + k),
                ],
                1,
            ),
            0.002,
            WHITE,
            "rubber",
            sides=4,
            caps=False,
        )
    g.at(0, -h * 0.55 - 0.012, 0.004).box(0.009, 0.024, 0.012, INK, "plastic", r=0.003)
    for s in (-1, 1):
        g.at(s * 0.024, -h * 0.93, 0.005).box(
            0.0095, 0.021, 0.006, WHITE, "plastic", r=0.002, seg=2
        )
        g.at(s * 0.024, -h * 0.93 - 0.0065, 0.0055).box(
            0.007, 0.008, 0.0035, STEEL, "chrome", r=0.0008
        )


def on_buds(g, w, h):
    g.at(0, -h * 0.62, 0.012).box(0.052, 0.045, 0.022, WHITE, "glaze", r=0.0105, seg=3)
    g.at(0, -h * 0.62 + 0.03, 0.012).box(0.0455, 0.0008, 0.0224, "b9bcbf", "plastic", r=0.0004)
    for s in (-1, 1):
        g.at(s * 0.016, -h * 0.28, 0.01).ball(
            0.0075, 0.0075, 0.007, WHITE, "glaze", sides=9, rings=6
        )
        g.at().tube(
            [(s * 0.016, -h * 0.28 + 0.006, 0.013), (s * 0.018, -h * 0.28 - 0.018, 0.013)],
            0.0028,
            WHITE,
            "glaze",
            sides=6,
        )


def charger():
    """A power bank with a wall charger beside it."""
    g = Good("charger")
    g.at(-0.03, 0, 0).box(
        0.068, 0.142, 0.021, "ffffff", "plastic", r=0.008, seg=2, dye=True, value=0.45
    )
    for k in range(4):
        g.at(-0.05 + 0.007 * k, 0.018, 0.0105).box(
            0.003, 0.003, 0.0006, "58d68a" if k < 3 else "3a4a3f", "screen", r=0.0002
        )
    g.at(0.032, 0, 0.005).box(0.036, 0.046, 0.034, WHITE, "plastic", r=0.006, seg=3, value=0.35)
    for s in (-1, 1):
        g.at(0.032 + s * 0.0065, 0.046, 0.005).box(0.0018, 0.016, 0.006, BRASS, "brass", r=0.0004)
    return g.at()


def till():
    """The shop's till: a sloped screen, keys, a drawer and the last receipt curling out."""
    g = Good("till", reach=0.14)
    g.box(0.36, 0.085, 0.36, "3a3d42", "plastic", r=0.006, seg=2, value=0.55)
    g.at(0, 0.008, 0.1805).box(0.335, 0.066, 0.004, "50545a", "plastic", r=0.0015, value=0.5)
    g.at(0, 0.03, 0.185, rx=90).lathe(
        [(0.0085, 0), (0.0085, 0.003), (0.0001, 0.0032)], STEEL, "chrome", seg=16
    )
    lean = lambda p: np.stack(
        [p[:, 0], np.where(p[:, 1] > 0.02, p[:, 1] - 0.24 * (p[:, 2] + 0.13), p[:, 1]), p[:, 2]], 1
    )
    g.at(0, 0.085, 0.0).box(
        0.34, 0.11, 0.27, "d9d5ca", "plastic", r=0.008, seg=2, crisp=3, skew=lean, value=0.55
    )
    slope = np.degrees(np.arctan(0.24))
    for i in range(6):
        for j in range(5):
            z = 0.095 - 0.031 * j
            y = 0.085 + 0.11 - 0.24 * (z + 0.13)
            c = (
                "f1efe8"
                if i < 4
                else ["4a7fa8", "e6b422", "c4281f", "2f7a4a", "50545a"][(i + j) % 5]
            )
            g.at(-0.115 + 0.033 * i, y - 0.001, z, rx=slope).box(
                0.026, 0.0075, 0.023, c, "plastic", r=0.0022, seg=1, value=0.45
            )
    g.at(0.125, 0.17, -0.02, rx=slope).box(0.056, 0.022, 0.1, "3a3d42", "plastic", r=0.006, seg=2)
    paper = lambda u, v: (
        (u - 0.5) * 0.044 + 0.125,
        0.19 + 0.055 * np.sin(v * 1.9),
        -0.03 + 0.045 * (1 - np.cos(v * 1.9)),
    )
    g.at().sheet(
        paper,
        1,
        12,
        lambda p, n, uv: np.where(
            (np.abs(p[:, :1] - 0.125) < 0.016) & (np.sin(p[:, 1:2] * 1800) > 0.3),
            rgb("7a7a80"),
            rgb("f4f2ea"),
        ),
        "paper",
        both=True,
    )
    g.at(-0.04, 0.2, -0.115, rx=-14).box(0.21, 0.075, 0.02, "2a2c30", "plastic", r=0.005, seg=2)
    g.at(-0.04, 0.2, -0.115, rx=-14).sheet(
        lambda u, v: ((u - 0.5) * 0.185, 0.012 + v * 0.05, 0 * u + 0.0106), 1, 1, "0f3b2c", "screen"
    )
    # The sum, in seven-segment figures.
    seven = {"1": "bc", "2": "abged", "4": "fgbc", "5": "afgcd", "0": "abcdef", "8": "abcdefg"}
    place = dict(
        a=(0, 0.026, 1),
        b=(0.0068, 0.0195, 0),
        c=(0.0068, 0.0065, 0),
        d=(0, 0, 1),
        e=(-0.0068, 0.0065, 0),
        f=(-0.0068, 0.0195, 0),
        g=(0, 0.013, 1),
    )
    for k, n in enumerate("1450"):
        for q in seven[n]:
            x, y, flat = place[q]
            g.at(-0.04, 0.2, -0.115, rx=-14).box(
                0.011 if flat else 0.0026,
                0.0026 if flat else 0.0105,
                0.0006,
                "7dffc0",
                "screen",
                r=0.0002,
                skew=lambda p, x=x, y=y, k=k, flat=flat: (
                    p
                    + [
                        0.0 + 0.021 * k - 0.005 + x,
                        0.0235 + y - (0.0013 if flat else 0.0052),
                        0.0111,
                    ]
                ),
            )
    return g.at()


# Medicine -----------------------------------------------------------------------------------


def medicine_box():
    g = Good("medicine_box")
    g.box(
        0.088,
        0.05,
        0.024,
        WHITE,
        "paper",
        r=0.0008,
        seg=3,
        crisp=2,
        prints=dict(
            front="medicine",
            back="medicine",
            top=("medicine", (0.05, 0.02, 0.95, 0.24)),
            left=("medicine", (0, 0.05, 0.2, 0.9)),
            right=("medicine", (0.8, 0.05, 1, 0.9)),
        ),
    )
    return g


def blister():
    """Strips of tablets fanned on the counter."""
    g = Good("blister")
    for s in range(3):
        g.at(0.012 * s - 0.012, 0.0012 + 0.0052 * s, 0.006 * s, ry=14 * s - 14)
        g.box(0.105, 0.0006, 0.042, "c9ccd0", "foil", r=0.0002)
        for i in range(5):
            for j in range(2):
                x, z = (i - 2) * 0.0195, (j - 0.5) * 0.019
                b = g._at.copy(), g._turn.copy()
                g._at = b[0] + b[1] @ np.array([x, 0.0006, z])
                g.ball(
                    0.0068,
                    0.0021,
                    0.0068,
                    ["ffffff", "e88f3a", "f2c6cf"][s],
                    "plastic",
                    sides=10,
                    rings=4,
                    value=0.12,
                )
                g._at = b[0]
    return g.at()


def syrup():
    """An amber bottle of cough syrup with a measuring cap."""
    g = Good("syrup")
    r = 0.028
    g.lathe(
        [
            (0.0001, 0),
            (r * 0.9, 0),
            (r, 0.004),
            (r, 0.082),
            (r * 0.86, 0.095),
            (r * 0.5, 0.104),
            (r * 0.45, 0.112),
        ],
        "6b2f0e",
        "liquid",
        seg=28,
    )
    g.at(ry=0).sheet(
        lambda u, v: (
            np.sin((u - 0.5) * 3.6) * (r + 0.0005),
            0.014 + v * 0.058,
            np.cos((u - 0.5) * 3.6) * (r + 0.0005),
        ),
        16,
        1,
        WHITE,
        "paper",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="medicine",
    )
    g.at(0, 0.108, 0).lathe(
        [(r * 0.55, 0), (r * 0.58, 0.018), (r * 0.52, 0.02), (0.0001, 0.02)],
        WHITE,
        "plastic",
        seg=36,
        wide=lambda a, _y: 1 + 0.012 * np.sign(np.sin(a * 18)),
    )
    g.lathe(
        [(r * 0.72, 0.003), (r * 0.76, 0.034), (r * 0.72, 0.036), (0.0001, 0.036)],
        "e9f0f2",
        "glaze",
        seg=24,
        glass=True,
        value=0.12,
    )
    return g.at()


def ointment():
    """A tube of cream standing on its cap."""
    g = Good("ointment")
    g.lathe(
        [(0.0001, 0), (0.0125, 0), (0.0135, 0.016), (0.0001, 0.0165)],
        "ffffff",
        "plastic",
        seg=36,
        dye=True,
        wide=lambda a, _y: 1 + 0.015 * np.sign(np.sin(a * 18)),
    )

    def at(a, t):
        flat = smooth(0.1, 1, t)
        x = np.sin(a) * (0.0155 + 0.0075 * flat)
        z = np.cos(a) * (0.0155 * (1 - flat) + 0.0008)
        return x, 0.0165 + 0.1 * t, z

    g.form(at, 28, 10, WHITE, "plastic", value=0.25)
    q = g.parts[-1]
    front = q["n"][:, 2] > -0.05
    q["uv"] = np.stack(
        [q["p"][:, 0] / 0.046 + 0.5, np.where(front, 1 - (q["p"][:, 1] - 0.03) / 0.07, 0.5)], 1
    )
    q["k"][:, 1] = 6
    g.at(0, 0.1155, 0).box(0.046, 0.009, 0.0018, WHITE, "plastic", r=0.0006)
    return g.at()


def pills():
    """A white dispensing bottle of tablets."""
    g = Good("pills")
    r = 0.026
    g.lathe(
        [(0.0001, 0), (r * 0.92, 0), (r, 0.003), (r, 0.056), (r * 0.9, 0.064), (r * 0.74, 0.068)],
        WHITE,
        "plastic",
        seg=32,
        value=0.3,
    )
    g.sheet(
        lambda u, v: (
            np.sin((u - 0.5) * 4.0) * (r + 0.0005),
            0.008 + v * 0.044,
            np.cos((u - 0.5) * 4.0) * (r + 0.0005),
        ),
        16,
        1,
        WHITE,
        "paper",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="medicine",
    )
    g.lathe(
        [
            (r * 0.86, 0.066),
            (r * 0.88, 0.068),
            (r * 0.88, 0.082),
            (r * 0.82, 0.085),
            (0.0001, 0.085),
        ],
        "ffffff",
        "plastic",
        seg=52,
        dye=True,
        wide=lambda a, _y: 1 + 0.012 * np.sign(np.sin(a * 18)),
    )
    return g


def first_aid():
    """A first-aid bag: red cordura, white cross, zip."""
    g = Good("first_aid")
    soft = lambda p: p + 0.003 * np.stack([noise(p, 24, 1), 0 * p[:, 0], noise(p, 26, 2)], 1)
    g.box(0.24, 0.16, 0.085, "c4281f", "nylon", r=0.024, seg=4, crisp=6, skew=soft)
    a = np.linspace(0, 2 * np.pi, 41)
    e = lambda c: np.sign(c) * np.abs(c) ** 0.28
    g.tube(
        np.stack([e(np.sin(a)) * 0.1215, 0.08 + e(np.cos(a)) * 0.0815, 0 * a], 1),
        0.0035,
        INK,
        "plastic",
        sides=5,
        caps=False,
    )
    for w, h in ((0.075, 0.024), (0.024, 0.075)):
        g.at(0, 0.08 - h / 2, 0.0435).box(w, h, 0.0028, WHITE, "cloth", r=0.0006)
    g.at().tube(
        curve([(-0.045, 0.16, 0), (-0.035, 0.188, 0), (0.035, 0.188, 0), (0.045, 0.16, 0)], 14),
        0.006,
        INK,
        "cloth",
        sides=6,
        flat=1.5,
    )
    return g


def price_card():
    """A handwritten price on a folded card."""
    g = Good("price_card")
    g.at(0, 0, 0.0, rx=-14).box(
        0.085, 0.046, 0.0012, WHITE, "paper", r=0.0003, prints=dict(front="price")
    )
    g.at(0, 0.0005, -0.024, rx=14).box(0.085, 0.046, 0.0012, WHITE, "paper", r=0.0003)
    return g.at()


GOODS = {
    "book": book,
    "book_thick": book_thick,
    "map_folded": map_folded,
    "pens": pens,
    "phone": phone,
    "phone_box": phone_box,
    "card_case": carded("card_case", on_case),
    "card_cable": carded("card_cable", on_cable),
    "card_buds": carded("card_buds", on_buds),
    "charger": charger,
    "till": till,
    "medicine_box": medicine_box,
    "blister": blister,
    "syrup": syrup,
    "ointment": ointment,
    "pills": pills,
    "first_aid": first_aid,
    "price_card": price_card,
}

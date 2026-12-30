"""Packets, jars, sacks and tins: what a kirana sells, and what other shops borrow from it."""

import numpy as np
from form import Good, fbm, noise, rgb, smooth

STEEL, INK, WHITE = "c9cdcf", "23262a", "f1efe8"


def pillow(
    g, w, h, d, print_, crimp=0.012, nu=16, nv=20, seed=0, back=True, creases=1.0, stuff="film"
):
    """A bag sealed at both ends, standing on its lower seal with its face to the shopper."""

    def face(sign):
        def at(u, v):
            x, y = (u * 2 - 1) * sign, v * 2 - 1
            seal = crimp / h * 2
            along = np.clip((1 - np.abs(y)) / seal - 1, 0, None) * seal
            fat = np.clip(1 - np.abs(x) ** 3.2, 0, 1) ** 0.6 * np.clip(
                1 - np.exp(-along * 5.5), 0, 1
            )
            draw = 1 - 0.06 * fat
            q = np.stack([x * w / 2, y * h / 2, 0 * x + sign * 0.01], -1)
            pull = np.sin(x * 34 + seed) * smooth(0.35, 0.95, np.abs(y)) * 0.0011
            lump = fbm(q, 60, seed + sign, 2) * 0.0028 * creases
            z = sign * (d / 2 * fat + (pull * creases + lump) * np.clip(fat * 1.6, 0, 1))
            z = z + np.sin(y * h / 2 * 2400) * 0.0005 * (along <= 0)
            return x * w / 2 * draw, h / 2 + y * h / 2, z

        return at

    for sign in (1, -1) if back else (1,):
        g.sheet(
            face(sign),
            nu,
            nv,
            WHITE,
            stuff,
            uv=lambda u, v, s=sign: np.stack([u, 1 - v], 2),
            print_=print_,
        )
    return g


def noodles():
    return pillow(Good("noodles"), 0.115, 0.152, 0.034, "noodles", seed=2)


def biscuits():
    g = Good("biscuits")
    w, h, d = 0.165, 0.062, 0.046
    crush = lambda p: (
        p + np.stack([0 * p[:, 0], 0.0011 * noise(p, 70, 3), 0.0013 * noise(p, 60, 4)], 1)
    )
    side = ("biscuit", (0, 0.86, 1, 1.0))
    g.box(
        w,
        h,
        d,
        WHITE,
        "film",
        r=0.007,
        seg=1,
        crisp=8,
        skew=crush,
        prints=dict(front="biscuit", back="biscuit", top="biscuit", bottom=side),
    )
    for s in (-1, 1):
        g.sheet(
            lambda u, v, s=s: (
                s * (w / 2 - 0.001 + v * 0.011),
                h / 2 + (u - 0.5) * h * 0.96 * (0.72 + 0.28 * v) * s,
                0.0009 * np.sin(v * 30) + 0.004 * v * np.sin(u * 5),
            ),
            5,
            3,
            "b9bcc0",
            "foil",
            both=True,
        )
    return g


def carton():
    g = Good("carton")
    edge = ("carton", (0.02, 0.035, 0.06, 0.97))
    g.box(
        0.066,
        0.098,
        0.032,
        WHITE,
        "paper",
        r=0.0012,
        seg=3,
        prints=dict(
            front="carton",
            back="carton",
            left=edge,
            right=edge,
            top=("carton", (0.02, 0.001, 0.98, 0.02)),
        ),
    )
    g.box(0.05, 0.0006, 0.031, "d8d2c4", "paper", r=0.0002)
    return g


def soap():
    g = Good("soap")
    g.box(
        0.092,
        0.056,
        0.032,
        WHITE,
        "paper",
        r=0.004,
        seg=3,
        crisp=2,
        prints=dict(
            front="soap",
            back="soap",
            top=("soap", (0.4, 0.8, 1, 1)),
            left=("soap", (0, 0, 0.1, 0.3)),
            right=("soap", (0.9, 0, 1, 0.3)),
        ),
    )
    return g


def sachets():
    """A strip of sachets torn off one by one from below. Hangs from y = 0."""
    g = Good("sachets", hangs=True)
    for k in range(9):
        one = pillow(Good("s"), 0.062, 0.072, 0.008, "sachet", crimp=0.006, nu=8, nv=8, seed=k)
        bend = np.sin(k * 0.8) * 1.5
        g.copy(one, y=-0.072 * (k + 1) - 0.01, z=0.002 * np.sin(k), rx=bend, ry=np.sin(k * 1.7) * 7)
    g.tube([(0, -0.012, 0), (0, 0, 0)], 0.0012, INK, "rubber", sides=5)
    return g


def glass_shell(g, profile, seg=28, body=0.05, tint="dfe9e6"):
    g.lathe(profile, tint, "glaze", seg=seg, glass=True, value=body)
    return g


def screw_lid(g, r, y, h, colour, dye=True, stuff="enamel", seg=52):
    # Flutes stop short of the rolled rim. Sample both slopes of each grip.
    def ribs(a, height):
        grip = smooth(y + 0.001, y + 0.004, height) * smooth(y + h - 0.0006, y + h - 0.003, height)
        return 1 + grip * np.cos(a * 24) * (0.015 if stuff == "plastic" else 0.007)

    g.lathe(
        [
            (0, y),
            (r * 0.985, y),
            (r * 1.02, y + 0.0015),
            (r, y + 0.004),
            (r, y + h - 0.003),
            (r * 0.985, y + h - 0.0006),
            (r * 0.93, y + h),
            (r * 0.86, y + h - 0.0012),
            (0, y + h - 0.0012),
        ],
        colour,
        stuff,
        seg=seg,
        wide=ribs,
        dye=dye,
    )
    return g


def jar_big():
    """Thick glass, pressed tin closure and one continuous fill up to the neck."""
    g = Good("jar_big")
    # Both faces of the shoulder follow the same radii as the fill. The shoulder
    # narrows to the lid seat, so a low view cannot see daylight below the cap.
    wall = [
        (0.068, 0.012),
        (0.068, 0.147),
        (0.0674, 0.154),
        (0.065, 0.161),
        (0.062, 0.166),
        (0.055, 0.174),
        (0.053, 0.178),
        (0.053, 0.184),
    ]
    inside = [(r - 0.0024, y) for r, y in wall]
    glass_shell(
        g,
        [
            (0, 0.001),
            (0.055, 0.001),
            (0.06, 0),
            (0.064, 0.001),
            (0.067, 0.005),
            *wall,
            *reversed(inside),
            (0.064, 0.008),
            (0.06, 0.006),
            (0, 0.006),
        ],
        seg=40,
        body=0.09,
    )
    g.lathe(
        [
            (0, 0.0065),
            (0.059, 0.0065),
            (0.063, 0.008),
            *((r - 0.0006, y) for r, y in inside),
            (0, 0.184),
        ],
        "ffffff",
        "grain",
        seg=40,
        dye=True,
        value=0.0085,
    )
    screw_lid(g, 0.05712, 0.182, 0.02, "f2f2f2", seg=68)
    return g


def jar_label():
    """Pickle, honey or ghee in a printed plastic jar."""
    g = Good("jar_label")
    r = 0.042
    g.lathe(
        [(0, 0), (r * 0.88, 0), (r * 0.97, 0.003), (r * 0.985, 0.01), (r, 0.018)],
        "ffffff",
        "liquid",
        dye=True,
    )
    g.lathe([(r, 0.018), (r, 0.082)], WHITE, "paper", uv="wrap", print_="jar")
    g.lathe(
        [
            (r, 0.082),
            (r * 0.985, 0.09),
            (r * 0.93, 0.098),
            (r * 0.84, 0.102),
            (r * 0.84, 0.108),
            (0, 0.108),
        ],
        "ffffff",
        "liquid",
        dye=True,
    )
    screw_lid(g, r * 0.95, 0.102, 0.019, "ffffff", dye=False, stuff="plastic")
    return g


def bottle_drink():
    """A pop or water bottle: five feet, a waist, a printed band and a ribbed cap."""
    g = Good("bottle_drink")
    r = 0.0325
    feet = lambda a, y: 1 - 0.13 * np.clip(1 - y / 0.02, 0, 1) * (0.5 + 0.5 * np.cos(5 * a))
    low = [
        (r * 0.25, 0.006),
        (r * 0.72, 0.0),
        (r * 0.94, 0.008),
        (r, 0.024),
        (r, 0.06),
        (r * 0.95, 0.066),
        (r * 0.95, 0.07),
    ]
    high = [
        (r * 0.95, 0.128),
        (r * 0.95, 0.131),
        (r, 0.137),
        (r, 0.15),
        (r * 0.93, 0.172),
        (r * 0.7, 0.196),
        (r * 0.43, 0.212),
    ]
    neck = [
        (r * 0.42, 0.212),
        (r * 0.42, 0.219),
        (r * 0.52, 0.22),
        (r * 0.52, 0.223),
        (r * 0.42, 0.224),
        (r * 0.42, 0.23),
    ]
    inside = lambda p: [(a * 0.96, y) for a, y in p]
    g.lathe(inside(low), "ffffff", "liquid", seg=30, wide=feet, dye=True)
    g.lathe(
        inside(high[:5]) + [(r * 0.76, 0.1845), (0.0001, 0.1846)],
        "ffffff",
        "liquid",
        seg=24,
        dye=True,
    )
    g.lathe(low, "eef6f8", "glaze", seg=30, wide=feet, glass=True, value=0.04)
    g.lathe(high + neck, "eef6f8", "glaze", seg=24, glass=True, value=0.05)
    g.lathe(
        [(r * 0.962, 0.07), (r * 0.962, 0.128)], WHITE, "film", seg=24, uv="wrap", print_="bottle"
    )
    screw_lid(g, r * 0.47, 0.224, 0.015, "ffffff", stuff="plastic")
    return g


def bottle_oil():
    """A litre of mustard oil: flat sides, a printed face, a handle moulded in the shoulder."""
    g = Good("bottle_oil")
    wide = lambda a, y: (
        1 / np.maximum(np.abs(np.sin(a)) ** 5 + np.abs(np.cos(a) / 0.72) ** 5, 0.02) ** 0.2
    )
    r = 0.042
    body = [
        (0.0001, 0),
        (r * 0.9, 0),
        (r, 0.006),
        (r, 0.05),
        (r * 0.97, 0.054),
        (r * 0.97, 0.128),
        (r, 0.132),
        (r, 0.165),
        (r * 0.86, 0.196),
        (r * 0.5, 0.222),
        (r * 0.36, 0.232),
        (r * 0.36, 0.246),
    ]
    g.lathe(
        body,
        "ffffff",
        "liquid",
        seg=36,
        wide=lambda a, y: 1 + (wide(a, y) - 1) * smooth(0.235, 0.18, y),
        dye=True,
    )
    for s in (1, -1):
        g.sheet(
            lambda u, v, s=s: (
                (u - 0.5) * 0.064 * s,
                0.056 + v * 0.07,
                s * 0.0305 * np.ones_like(u),
            ),
            2,
            1,
            WHITE,
            "film",
            uv=lambda u, v: np.stack([0.17 + u * 0.62, 1 - v], 2),
            print_="bottle",
        )
    screw_lid(g, r * 0.42, 0.24, 0.02, "ffffff", stuff="plastic")
    return g


def tin():
    g = Good("tin")
    r, h = 0.05, 0.128
    rim = lambda y: [
        (r * 0.97, y),
        (r * 1.025, y + 0.001),
        (r * 1.03, y + 0.0035),
        (r * 1.0, y + 0.005),
    ]
    g.lathe([(0.0001, 0.002), (r * 0.95, 0.002), *rim(0.0)], STEEL, "steel", seg=32)
    for ry in (0, 180):
        # The label goes round twice, so that it isn't stretched, and faces the shopper.
        g.at(ry=ry).sheet(
            lambda u, v: (
                r * np.sin((u - 0.5) * np.pi),
                0.005 + v * (h - 0.01),
                r * np.cos((u - 0.5) * np.pi),
            ),
            16,
            1,
            WHITE,
            "enamel",
            uv=lambda u, v: np.stack([u, 1 - v], 2),
            print_="tin",
        )
    g.at()
    g.lathe(
        [
            *rim(h - 0.005),
            (r * 0.96, h - 0.001),
            (r * 0.94, h - 0.003),
            (r * 0.9, h - 0.003),
            (r * 0.88, h + 0.001),
            (0.0001, h + 0.001),
        ],
        STEEL,
        "steel",
        seg=32,
    )
    return g


def poly_bag():
    """Half a kilo of dal in a clear bag, twisted shut."""
    g = Good("poly_bag")

    def at(k):
        def f(a, t):
            belly = np.interp(
                t,
                [0, 0.03, 0.12, 0.3, 0.55, 0.78, 0.92, 1],
                [0.0, 0.72, 0.93, 1, 0.95, 0.72, 0.38, 0.1],
            )
            crease = 1 + 0.035 * np.sin(a * 5 + 3 * t) + 0.02 * np.sin(a * 9)
            r = belly * crease * k
            return (
                np.sin(a) * 0.055 * r,
                np.clip(t - 0.03, 0, 1) / 0.97 * 0.135 * (0.94 + 0.06 * k),
                np.cos(a) * 0.034 * r,
            )

        return f

    g.form(at(0.97), 26, 14, "ffffff", "grain", dye=True, value=0.0055)
    g.form(at(1.03), 26, 14, "e6edf0", "glaze", glass=True, value=0.03)
    neck = [(0.014, 0.128), (0.006, 0.137), (0.0045, 0.142), (0.012, 0.156), (0.021, 0.168)]
    g.lathe(
        neck,
        "e6edf0",
        "glaze",
        seg=18,
        wide=lambda a, y: 1 + 0.35 * np.sin(a * 6) * smooth(0.14, 0.16, y),
        glass=True,
        value=0.16,
    )
    g.lathe([(0.0052, 0.139), (0.0062, 0.1405), (0.0052, 0.142)], "b3201a", "rubber", seg=10)
    return g


def sack(name, skin, printed=False):
    """A tall sack rolled down at the mouth and heaped with grain."""

    def make():
        g = Good(name, reach=0.2)
        r, h = 0.2, 0.44
        slump = lambda a, y: (
            1
            + 0.045 * np.sin(2 * a + 0.6)
            + 0.03 * np.sin(3 * a + 9 * y)
            + 0.022 * np.sin(11 * a + 14 * y) * smooth(0.0, 0.3, y)
            + 0.018 * np.sin(17 * a - 20 * y)
        )
        body = [
            (r * 0.55, 0.0),
            (r * 0.82, 0.004),
            (r * 0.95, 0.03),
            (r * 1.03, 0.1),
            (r * 1.05, 0.2),
            (r * 1.0, 0.3),
            (r * 0.955, 0.36),
            (r * 0.955, 0.385),
        ]
        run = np.linspace(0, 1, 22)
        rows = np.array(body)
        length = np.r_[0, np.cumsum(np.linalg.norm(np.diff(rows, axis=0), axis=1))]
        body = [tuple(np.interp(t * length[-1], length, rows[:, i]) for i in (0, 1)) for t in run]
        rolls = [
            (r * 0.96, 0.372),
            (r * 1.06, 0.366),
            (r * 1.105, 0.38),
            (r * 1.09, 0.4),
            (r * 1.02, 0.41),
            (r * 1.075, 0.414),
            (r * 1.09, 0.43),
            (r * 1.05, 0.446),
            (r * 0.985, h + 0.008),
            (r * 0.93, h),
            (r * 0.91, h - 0.03),
        ]
        colour = lambda p, n, uv: rgb(skin) * (1 + 0.1 * fbm(p, 9, 3)[:, None])
        g.lathe(body, colour, "jute", seg=76, wide=slump, bend=80)
        g.lathe(rolls, colour, "jute", seg=52, wide=slump, bend=80)
        a, k = np.meshgrid(np.linspace(0, 2 * np.pi, 53), np.linspace(1, 0.0001, 14))
        ring = r * 0.925 * slump(a, h) * k
        q = np.stack([np.sin(a) * ring, 0 * a, np.cos(a) * ring], 2)
        q[..., 1] = (
            h
            - 0.022
            + 0.075 * (1 - k**1.7)
            + 0.012 * noise(q, 14, 5) * (1 - k**4)
            + 0.004 * noise(q, 60, 6)
        )
        g.grid(q, "ffffff", "grain", wrap=True, dye=True, value=0.0046)
        if printed:

            def patch(u, v):
                b = (u - 0.5) * 1.5
                y = 0.07 + v * 0.27
                rr = np.interp(y, [p[1] for p in body], [p[0] for p in body]) * slump(b, y) + 0.0028
                return np.sin(b) * rr, y, np.cos(b) * rr

            g.sheet(
                patch, 40, 18, WHITE, "jute", uv=lambda u, v: np.stack([u, 1 - v], 2), print_="sack"
            )
        return g

    return make


def rice_bag():
    """A closed 30 kg bag lying on its side, stitched along the end."""
    g = Good("rice_bag", reach=0.25)
    w, d, h = 0.62, 0.38, 0.13

    def at(top):
        def f(u, v):
            x, z = u * 2 - 1, (1 - v if top else v) * 2 - 1
            fat = (
                np.clip(1 - np.abs(x) ** 5, 0, 1) ** 0.5 * np.clip(1 - np.abs(z) ** 4, 0, 1) ** 0.5
            )
            q = np.stack([x * w / 2, 0 * x, z * d / 2], -1)
            y = h * (0.36 + (0.64 if top else -0.36) * fat) + fbm(q, 9, 4) * 0.012 * fat * top
            y = y + 0.004 * np.sin(z * 40) * smooth(0.7, 1, np.abs(x)) * fat
            return x * w / 2 * (1 - 0.03 * fat), np.maximum(y, 0.001), z * d / 2 * (1 - 0.04 * fat)

        return f

    g.sheet(
        at(True),
        26,
        18,
        WHITE,
        "jute",
        uv=lambda u, v: np.stack([np.clip(u * 1.5 - 0.25, 0, 1), 1 - v], 2),
        print_="sack",
    )
    g.sheet(at(False), 14, 10, "e6e1d3", "jute")
    return g


def eggs():
    """Thirty eggs in a moulded pulp tray."""
    g = Good("eggs")
    n, m, pitch = 6, 5, 0.0465
    w, d = n * pitch, m * pitch

    def tray(u, v):
        x, z = (u - 0.5) * w, (0.5 - v) * d
        cup = np.cos(x / pitch * 2 * np.pi + (np.pi if n % 2 == 0 else 0)) + np.cos(
            z / pitch * 2 * np.pi + (0 if m % 2 else np.pi)
        )
        return x, 0.016 - cup * 0.0075, z

    g.sheet(tray, 18, 15, "a3988a", "paper", both=True)
    rng = np.random.default_rng(4)
    egg = (
        [(0.0001, 0)]
        + [
            (0.0215 * np.sin(t) * (1 + 0.13 * np.cos(t)), 0.0277 * (1 - np.cos(t)))
            for t in np.linspace(0.36, np.pi - 0.36, 6)
        ]
        + [(0.0001, 0.0555)]
    )
    for i in range(n):
        for j in range(m):
            tint = rgb("d9a77c") + (rgb("f1dcc0") - rgb("d9a77c")) * rng.uniform(0, 1)
            g.at(
                (i - (n - 1) / 2) * pitch,
                0.007,
                (j - (m - 1) / 2) * pitch,
                rx=rng.uniform(-7, 7),
                rz=rng.uniform(-7, 7),
            )
            g.lathe(egg, tint, "food", seg=9, bend=60, value=0.45)
    return g.at()


def scale():
    """A counter scale: enamelled body, a sprung dial behind glass, a dished steel pan."""
    g = Good("scale")
    body = lambda p: np.stack(
        [
            p[:, 0] * (1 - 0.32 * smooth(0.02, 0.2, p[:, 1])),
            p[:, 1],
            p[:, 2] * (1 - 0.35 * smooth(0.02, 0.2, p[:, 1])),
        ],
        1,
    )
    g.at(0, 0.012, 0).box(
        0.25, 0.215, 0.21, "ffffff", "enamel", r=0.02, seg=4, crisp=6, skew=body, dye=True
    ).at()
    for x in (-0.095, 0.095):
        for z in (-0.075, 0.075):
            g.at(x, 0, z).lathe(
                [(0.0001, 0), (0.012, 0), (0.013, 0.013), (0.0001, 0.013)], INK, "rubber", seg=10
            )
    g.at(0, 0.123, 0.085, rx=79)
    g.lathe(
        [(0.099, 0), (0.101, 0.012), (0.098, 0.018), (0.09, 0.019), (0.086, 0.014)],
        STEEL,
        "chrome",
        seg=44,
    )
    g.disc(0.09, 0.0125, WHITE, "paper", seg=40, print_="dial")
    g.lathe([(0.0001, 0.02), (0.006, 0.019), (0.007, 0.014)], INK, "plastic", seg=10)
    g.at(0, 0.123, 0.085, rx=79).box(
        0.004,
        0.0014,
        0.1,
        "b3130f",
        "enamel",
        r=0.0004,
        skew=lambda p: (
            (p + [0, 0.015, 0]) @ np.array([[0.75, 0, -0.66], [0, 1, 0], [0.66, 0, 0.75]])
        ),
    )
    g.lathe([(0.087, 0.018), (0.0001, 0.021)], "ffffff", "glaze", seg=32, glass=True, value=0.03)
    g.at(0, 0.226, 0).lathe(
        [(0.024, 0), (0.022, 0.03), (0.04, 0.036), (0.045, 0.04)], INK, "enamel", seg=18
    )
    pan = [
        (0.0001, 0.042),
        (0.09, 0.043),
        (0.135, 0.052),
        (0.158, 0.07),
        (0.162, 0.071),
        (0.16, 0.074),
        (0.133, 0.056),
        (0.088, 0.0465),
        (0.0001, 0.0455),
    ]
    g.lathe(pan, STEEL, "steel", seg=44, bend=70)
    return g.at()


def scoop():
    g = Good("scoop")
    g.at(0, 0.004, 0)

    def half(s):
        def f(u, v):
            a = (u - 0.5) * np.pi * 1.05
            r = 0.036 * (1 - 0.1 * v) - (0.0008 if s else 0)
            z = 0.07 - v * 0.13 - 0.03 * (1 - np.cos(a)) * (1 - v)
            return np.sin(a) * r, 0.036 - np.cos(a) * r, z

        return f

    g.sheet(half(0), 16, 6, STEEL, "steel")
    g.sheet(half(1), 16, 6, STEEL, "steel", flip=True)
    a = np.linspace(-np.pi * 0.525, np.pi * 0.525, 21)
    cap = np.stack(
        [
            np.stack([np.sin(a) * 0.0324, 0.036 - np.cos(a) * 0.0324, 0 * a - 0.06], 1),
            np.stack([np.sin(a) * 0.0324, 0 * a + 0.034, 0 * a - 0.06], 1),
        ]
    )
    g.grid(cap, STEEL, "steel", both=True)
    g.tube(
        [(0, 0.022, -0.06), (0, 0.026, -0.1), (0, 0.03, -0.155)],
        [0.006, 0.008, 0.009, 0.006],
        "7b4a2a",
        "wood",
        sides=14,
        n=9,
    )
    return g.at()


def tray(name, w, d, h, colour, stuff, value=0.0):
    """A shallow tray with a rolled rim."""

    def make():
        g = Good(name)
        inside(g, w, d, h, colour, stuff, value)
        return g

    return make


def inside(g, w, d, h, colour, stuff, value=0.0, dye=False):
    """The tray itself: a rounded rectangle pulled up at the rim and over."""
    a = np.linspace(0, 2 * np.pi, 65)
    corner = 9
    sx = np.sign(np.sin(a)) * np.abs(np.sin(a)) ** (2 / corner)
    sz = np.sign(np.cos(a)) * np.abs(np.cos(a)) ** (2 / corner)
    out = [
        (0.94, 0.0),
        (0.965, 0.001),
        (0.975, 0.004),
        (1.0, h - 0.001),
        (1.02, h),
        (1.025, h + 0.002),
        (1.012, h + 0.0035),
        (0.99, h + 0.002),
        (0.965, 0.005),
        (0.95, 0.0028),
        (0.0001, 0.0028),
    ]
    p = np.stack([np.stack([sx * w / 2 * k, 0 * a + y, sz * d / 2 * k], 1) for k, y in out])
    g.grid(p, colour, stuff, wrap=True, value=value, dye=dye)
    return g


GOODS = {
    "noodles": noodles,
    "biscuits": biscuits,
    "carton": carton,
    "soap": soap,
    "sachets": sachets,
    "jar_big": jar_big,
    "jar_label": jar_label,
    "bottle_drink": bottle_drink,
    "bottle_oil": bottle_oil,
    "tin": tin,
    "poly_bag": poly_bag,
    "sack_jute": sack("sack_jute", "a98a5c"),
    "sack_rice": sack("sack_rice", "ded9cb", True),
    "rice_bag": rice_bag,
    "eggs": eggs,
    "scale": scale,
    "scoop": scoop,
    "tray_steel": tray("tray_steel", 0.42, 0.3, 0.024, STEEL, "steel"),
}

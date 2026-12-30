"""The barber's bottles, tools and chair, and the butcher's cuts and block."""

import numpy as np
from craft_food import wall
from form import Good, curve, ellipsoid, limb, noise, rgb, smooth, union

INK, STEEL, BRASS, WHITE = "1c1e21", "c9cdcf", "c89a45", "f1efe8"


def label(g, r, y, h, spread=3.0, family="bottle"):
    return g.sheet(
        lambda u, v: (
            np.sin((u - 0.5) * spread) * (r + 0.0005),
            y + v * h,
            np.cos((u - 0.5) * spread) * (r + 0.0005),
        ),
        16,
        1,
        WHITE,
        "film",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_=family,
    )


def shampoo():
    """A pump bottle of shampoo."""
    g = Good("shampoo")
    r = 0.031
    oval = lambda a, y: 1 + 0.12 * np.sin(a) ** 2 * smooth(0.17, 0.14, y)
    g.lathe(
        [
            (0.0001, 0),
            (r * 0.92, 0),
            (r, 0.004),
            (r, 0.13),
            (r * 0.9, 0.148),
            (r * 0.5, 0.158),
            (r * 0.42, 0.162),
            (r * 0.42, 0.168),
        ],
        "ffffff",
        "plastic",
        seg=30,
        wide=oval,
        dye=True,
        value=0.2,
    )
    g.sheet(
        lambda u, v: (
            np.sin((u - 0.5) * 2.4) * r * 1.135,
            0.025 + v * 0.062,
            np.cos((u - 0.5) * 2.4) * r * 1.025,
        ),
        14,
        1,
        WHITE,
        "film",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="bottle",
    )
    g.at(0, 0.165, 0).lathe(
        [
            (r * 0.52, 0),
            (r * 0.52, 0.014),
            (r * 0.3, 0.017),
            (r * 0.16, 0.018),
            (r * 0.16, 0.04),
            (r * 0.36, 0.041),
            (r * 0.36, 0.049),
            (0.0001, 0.051),
        ],
        INK,
        "plastic",
        seg=20,
    )
    g.at().tube(
        curve([(0, 0.21, 0), (0, 0.211, 0.02), (0, 0.208, 0.036), (0, 0.202, 0.039)], 8),
        [0.007, 0.0055, 0.0042, 0.0036],
        INK,
        "plastic",
        sides=8,
    )
    return g


def spray():
    """A water sprayer with its trigger."""
    g = Good("spray")
    r = 0.036
    g.lathe(
        [
            (0.0001, 0),
            (r * 0.94, 0),
            (r, 0.004),
            (r, 0.07),
            (r * 0.82, 0.095),
            (r * 0.42, 0.135),
            (r * 0.36, 0.15),
        ],
        "dceaf0",
        "glaze",
        seg=28,
        glass=True,
        value=0.16,
    )
    g.lathe([(r * 0.95, 0.002), (r * 0.955, 0.055), (0.0001, 0.0555)], "9cc7d8", "liquid", seg=24)
    g.tube([(0, 0.01, 0), (0, 0.15, 0)], 0.0022, WHITE, "plastic", sides=5)
    g.at(0, 0.148, 0).lathe(
        [(0.0155, 0), (0.016, 0.014), (0.011, 0.018), (0.0001, 0.018)],
        "ffffff",
        "plastic",
        seg=30,
        dye=True,
        wide=lambda a, _y: 1 + 0.02 * np.sign(np.sin(a * 15)),
    )
    g.at(0, 0.163, 0.006).box(0.022, 0.03, 0.062, "ffffff", "plastic", r=0.006, seg=2, dye=True)
    g.at(0, 0.178, 0.036, rx=90).lathe(
        [(0.007, 0), (0.0085, 0.003), (0.0085, 0.012), (0.003, 0.013), (0.0001, 0.011)],
        INK,
        "plastic",
        seg=12,
    )
    g.at().tube(
        curve([(0, 0.166, 0.028), (0, 0.15, 0.044), (0, 0.128, 0.042), (0, 0.112, 0.05)], 10),
        [0.006, 0.0062, 0.0055, 0.004],
        INK,
        "plastic",
        sides=8,
        flat=1.6,
    )
    return g


def aftershave():
    """A square glass bottle of aftershave."""
    g = Good("aftershave")
    g.at(0, 0.004, 0).box(0.054, 0.072, 0.026, "ffffff", "liquid", r=0.004, seg=2, dye=True)
    g.at().box(0.062, 0.088, 0.034, "eef4f4", "glaze", r=0.007, seg=3, glass=True, value=0.05)
    g.at(0, 0.016, 0.0174).box(
        0.046,
        0.044,
        0.0004,
        WHITE,
        "paper",
        r=0.0001,
        prints=dict(front=("bottle", (0.22, 0, 0.72, 1))),
    )
    g.at(0, 0.088, 0).lathe(
        [
            (0.0075, 0),
            (0.0075, 0.006),
            (0.0125, 0.007),
            (0.0125, 0.03),
            (0.011, 0.032),
            (0.0001, 0.032),
        ],
        BRASS,
        "chrome",
        seg=18,
    )
    return g.at()


def clippers():
    g = Good("clippers")
    g.at(0, 0.021, 0, rx=2)
    g.form(
        lambda a, t: (
            np.sin(a)
            * np.interp(
                t, [0, 0.03, 0.3, 0.75, 0.97, 1], [0.012, 0.021, 0.0245, 0.022, 0.0235, 0.021]
            ),
            np.cos(a) * np.interp(t, [0, 0.03, 0.4, 0.9, 1], [0.01, 0.0175, 0.02, 0.0165, 0.014]),
            -0.085 + 0.155 * t,
        ),
        22,
        16,
        "ffffff",
        "enamel",
        dye=True,
        flip=True,
    )
    g.at(0, 0.008, 0.074).box(0.044, 0.016, 0.018, STEEL, "chrome", r=0.0015)
    for k in range(13):
        g.at(-0.0198 + 0.0033 * k, 0.012, 0.087).box(
            0.0016, 0.004, 0.012, STEEL, "chrome", r=0.0004
        )
    g.at(0, 0.0395, 0.012).box(0.011, 0.004, 0.026, INK, "plastic", r=0.0015)
    g.at(0, 0.036, -0.03).box(0.03, 0.0055, 0.014, WHITE, "film", r=0.0008)
    g.at().tube(
        curve(
            [
                (0, 0.021, -0.084),
                (0.0, 0.018, -0.105),
                (0.03, 0.005, -0.12),
                (0.075, 0.004, -0.07),
                (0.07, 0.004, 0.0),
                (0.1, 0.004, 0.04),
            ],
            30,
        ),
        0.0035,
        INK,
        "rubber",
        sides=6,
    )
    return g


def combs():
    """Combs and brushes standing in a jar of blue disinfectant."""
    g = Good("combs")
    r = 0.041
    g.lathe(
        [(r * 0.95, 0.005), (r * 0.95, 0.105), (0.0001, 0.1052)],
        "2f7fc4",
        "glaze",
        seg=26,
        glass=True,
        value=0.45,
    )
    g.lathe(
        [(0.0001, 0), (r * 0.95, 0), (r, 0.004), (r, 0.16), (r * 1.05, 0.164), (r * 1.02, 0.168)],
        "e6f0f2",
        "glaze",
        seg=30,
        glass=True,
        value=0.05,
    )
    g.lathe(
        [(0.0001, -0.0), (r * 1.08, 0.0), (r * 1.1, 0.004), (r * 1.02, 0.01)],
        STEEL,
        "chrome",
        seg=28,
    )
    for k, c in enumerate(["1c1e21", "6b3a1c", "f0ece0", "c4281f"]):
        a = k * 1.7
        g.at(
            np.sin(a) * 0.014,
            0.012,
            np.cos(a) * 0.014,
            rx=6 * np.cos(a),
            rz=-7 * np.sin(a),
            ry=40 * k,
        )
        g.box(0.009, 0.185, 0.0032, c, "plastic", r=0.001)
        for j in range(16):
            b = g._at.copy()
            g._at = b + g._turn @ np.array([0.011, 0.065 + 0.0072 * j, 0])
            g.box(0.016, 0.0028, 0.0022, c, "plastic", r=0.0003)
            g._at = b
    return g.at()


def razor():
    """A cut-throat razor half open beside a shaving brush."""
    g = Good("razor")
    g.at(-0.035, 0.007, 0.0, rx=-90, rz=62).plate(
        [(-0.008, 0), (0.007, 0), (0.0085, 0.02), (0.0085, 0.075), (-0.008, 0.08), (-0.0085, 0.02)],
        0.0022,
        STEEL,
        "steel",
        bevel=0.0008,
    )
    g.at(0, 0, 0).tube(
        curve(
            [(-0.034, 0.007, 0.0), (0.0, 0.007, 0.022), (0.04, 0.007, 0.03), (0.085, 0.007, 0.022)],
            14,
        ),
        [0.006, 0.0075, 0.0072, 0.005],
        "4a2414",
        "wood",
        sides=10,
        flat=0.8,
    )
    g.at(-0.034, 0.0135, 0.0).lathe(
        [(0.0038, 0), (0.003, 0.0014), (0.0001, 0.0018)], BRASS, "brass", seg=10
    )
    g.at(0.06, 0, -0.035).lathe(
        [
            (0.0001, 0),
            (0.017, 0),
            (0.0185, 0.004),
            (0.0125, 0.018),
            (0.0105, 0.026),
            (0.0145, 0.038),
            (0.0145, 0.048),
            (0.011, 0.05),
        ],
        "6b3216",
        "wood",
        seg=22,
        value=2,
    )
    hair = lambda p, n, uv: (
        rgb("efe3c8")
        * (0.6 + 0.5 * smooth(0.05, 0.085, p[:, 1]) + 0.12 * noise(p * [1, 0.08, 1], 900, 1))[
            :, None
        ]
    )
    g.lathe(
        [
            (0.0105, 0.049),
            (0.0125, 0.058),
            (0.0195, 0.082),
            (0.019, 0.091),
            (0.012, 0.0985),
            (0.0001, 0.101),
        ],
        hair,
        "cloth",
        seg=26,
        bend=80,
    )
    return g.at()


def dryer():
    """A hair dryer on its hook. Hangs from y = 0."""
    g = Good("dryer", hangs=True, reach=0.08)
    g.at(0, -0.07, 0.035, rx=90)
    g.lathe(
        [
            (0.0001, -0.052),
            (0.022, -0.05),
            (0.036, -0.036),
            (0.041, -0.012),
            (0.039, 0.02),
            (0.028, 0.07),
            (0.0255, 0.088),
        ],
        "ffffff",
        "enamel",
        seg=28,
        dye=True,
        bend=70,
    )
    g.lathe(
        [(0.0265, 0.085), (0.0268, 0.12), (0.0245, 0.121), (0.024, 0.095), (0.0001, 0.094)],
        INK,
        "plastic",
        seg=26,
    )
    for k in range(5):
        g.lathe(
            [(0.006 + 0.0045 * k, -0.0535), (0.0085 + 0.0045 * k, -0.0535 + 0.0004)],
            INK,
            "plastic",
            seg=18,
            flip=True,
        )
    g.at().tube(
        curve([(0, -0.095, 0.03), (0, -0.15, 0.022), (0, -0.215, 0.012)], 8),
        [0.0155, 0.0165, 0.014],
        "ffffff",
        "enamel",
        sides=12,
        dye=True,
    )
    g.at(0, -0.145, 0.039).box(0.012, 0.026, 0.004, INK, "plastic", r=0.0015).at()
    g.tube(
        curve(
            [
                (0, -0.215, 0.012),
                (0.0, -0.25, 0.01),
                (0.04, -0.31, 0.01),
                (0.02, -0.36, 0.012),
                (-0.03, -0.31, 0.014),
                (0.0, -0.27, 0.02),
            ],
            34,
        ),
        0.0035,
        INK,
        "rubber",
        sides=6,
    )
    return g


def chair():
    """A hydraulic barber's chair: buttoned seat, arms, headrest, chromed foot and rest."""
    g = Good("chair", reach=0.25)
    g.lathe(
        [
            (0.0001, 0),
            (0.27, 0.0),
            (0.285, 0.006),
            (0.28, 0.02),
            (0.2, 0.04),
            (0.1, 0.055),
            (0.062, 0.07),
            (0.055, 0.1),
            (0.055, 0.24),
        ],
        STEEL,
        "chrome",
        seg=52,
        bend=60,
    )
    g.lathe([(0.04, 0.235), (0.04, 0.4), (0.12, 0.415), (0.12, 0.43)], STEEL, "chrome", seg=26)

    def pad(w, h, d, bx, by, puff):
        """A cushion with its buttons drawn in."""

        def skew(p):
            x, y = p[:, 0], p[:, 2]
            u, v = x / w * bx * np.pi, y / d * by * np.pi
            dimple = np.abs(np.cos(u) * np.cos(v)) ** 0.5
            up = p[:, 1] > h * 0.6
            rim = np.clip(np.minimum(w / 2 - np.abs(x), d / 2 - np.abs(y)) / 0.04, 0, 1)
            return p + np.stack([0 * x, up * puff * (dimple - 0.4) * rim, 0 * x], 1)

        return skew

    g.at(0, 0.43, 0.02).box(
        0.52,
        0.12,
        0.5,
        "ffffff",
        "leather",
        r=0.035,
        seg=3,
        crisp=11,
        dye=True,
        skew=pad(0.52, 0.12, 0.5, 4, 4, 0.016),
    )
    g.at(0, 0.425, 0.02).box(0.5, 0.012, 0.48, STEEL, "chrome", r=0.004)
    # The back lies over by 14 degrees; its cushion's top faces the shopper.
    g.at(0, 0.83, -0.27, rx=76).box(
        0.48,
        0.1,
        0.56,
        "ffffff",
        "leather",
        r=0.035,
        seg=3,
        crisp=11,
        dye=True,
        skew=pad(0.48, 0.1, 0.56, 4, 4, 0.016),
    )
    g.at(0, 1.225, -0.365, rx=76).box(
        0.26, 0.085, 0.15, "ffffff", "leather", r=0.034, seg=4, crisp=6, dye=True
    )
    for s in (-1, 1):
        g.at().tube(
            curve([(s * 0.055, 1.08, -0.375), (s * 0.055, 1.2, -0.405)], 3),
            0.008,
            STEEL,
            "chrome",
            sides=8,
        )
        g.tube(
            curve(
                [
                    (s * 0.285, 0.46, -0.2),
                    (s * 0.292, 0.6, -0.21),
                    (s * 0.292, 0.665, -0.17),
                    (s * 0.292, 0.672, 0.1),
                    (s * 0.29, 0.64, 0.2),
                    (s * 0.285, 0.46, 0.2),
                ],
                34,
            ),
            0.0135,
            STEEL,
            "chrome",
            sides=10,
        )
        g.at(s * 0.292, 0.674, -0.02).box(
            0.062, 0.04, 0.3, "ffffff", "leather", r=0.018, seg=3, crisp=2, dye=True
        )
        g.at().tube(
            curve(
                [
                    (s * 0.17, 0.42, 0.2),
                    (s * 0.17, 0.33, 0.33),
                    (s * 0.165, 0.2, 0.42),
                    (s * 0.165, 0.17, 0.5),
                ],
                18,
            ),
            0.011,
            STEEL,
            "chrome",
            sides=9,
        )
    g.at(0, 0.165, 0.49, rx=12).box(0.4, 0.014, 0.16, STEEL, "steel", r=0.005)
    for k in range(7):
        g.at(0, 0.179, 0.43 + 0.02 * k, rx=12).box(0.37, 0.006, 0.008, INK, "rubber", r=0.002)
    g.at().tube(
        curve([(0.05, 0.2, -0.02), (0.14, 0.24, -0.08), (0.27, 0.3, -0.13)], 10),
        0.0085,
        STEEL,
        "chrome",
        sides=8,
    )
    g.at(0.27, 0.3, -0.13).ball(0.018, 0.018, 0.018, INK, "rubber", sides=12, rings=8)
    return g.at()


# Butcher ------------------------------------------------------------------------------------


def leg():
    """A leg of goat on its hook. Hangs from y = 0."""
    g = Good("leg", hangs=True, reach=0.08)

    def meat(p):
        d = limb(p, (0, -0.16, 0), (0.005, -0.3, 0.0), 0.017, 0.032)
        d = union(d, ellipsoid(p, (0.012, -0.42, 0.006), (0.066, 0.125, 0.052)), 0.05)
        d = union(d, ellipsoid(p, (-0.028, -0.485, 0.0), (0.058, 0.095, 0.05)), 0.04)
        d = union(d, limb(p, (0.03, -0.31, 0.02), (0.045, -0.44, 0.03), 0.018, 0.034), 0.018)
        d = np.maximum(d, -(p[..., 1] + 0.565 + 0.18 * p[..., 0]))
        return (
            d
            + 0.002 * noise(p, 45, 2)
            + 0.0014 * np.sin(p[..., 1] * 150 + p[..., 0] * 260 + 4 * noise(p, 18, 5))
        )

    def hue(p, _n, _uv):
        fat = smooth(
            0.15, 0.5, noise(p * [1, 0.45, 1], 26, 7) + 0.9 * smooth(-0.32, -0.2, p[:, 1])
        )[:, None]
        face = (p[:, 1] < -0.553 - 0.18 * p[:, 0])[:, None]
        c = rgb("9c2a24") * (1 - fat) + rgb("e6cdb8") * fat
        r = np.hypot(p[:, 0] - 0.004, p[:, 2])[:, None]
        cut_ = np.where(r < 0.0135, rgb("f0e2cc"), rgb("a82a26"))
        return np.where(face, cut_, c)

    g.sculpt(
        meat, (-0.11, -0.6, -0.08), (0.11, -0.12, 0.08), 0.0045, hue, "meat", faces=3400, value=0.35
    )
    g.tube(
        [(0, -0.085, 0), (0, -0.1, 0), (0, -0.15, 0), (0.002, -0.2, 0)],
        [0.0125, 0.0145, 0.0095, 0.011],
        "ecdcc2",
        "food",
        sides=10,
        value=0.7,
    )
    g.tube(
        curve(
            [
                (0.014, -0.12, 0.006),
                (0.0, -0.135, 0.0),
                (-0.012, -0.11, 0.0),
                (0.0, -0.075, 0),
                (0.0, -0.03, 0),
                (0.012, -0.008, 0),
                (0, 0, 0),
                (-0.012, -0.012, 0),
            ],
            26,
        ),
        0.0028,
        STEEL,
        "steel",
        sides=7,
    )
    return g


def ribs():
    """A side of ribs on its hook. Hangs from y = 0."""
    g = Good("ribs", hangs=True, reach=0.08)

    def bend(u, v, out):
        x = (u - 0.5) * (0.22 + 0.05 * np.sin(v * np.pi))
        y = -0.1 - 0.42 * v - 0.03 * np.cos((u - 0.3) * 4)
        rib = np.sin(v * 11 * np.pi + u * 2.4)
        z = 0.05 * np.cos((u - 0.5) * 2.6) + (0.0075 * rib if out else -0.017 + 0.005 * rib)
        return x, y, z

    def hue(p, _n, uv):
        rib = np.sin(uv[:, 1] * 11 * np.pi + uv[:, 0] * 2.4)[:, None]
        fat = smooth(0.1, 0.6, noise(p, 24, 3))[:, None]
        c = rgb("9f2f28") * (1 - fat) + rgb("e2c4ae") * fat
        return c + (rgb("ecd9c2") - c) * smooth(0.35, 0.9, rib) * 0.75

    uv = lambda u, v: np.stack([u, v], 2)
    g.sheet(
        lambda u, v: bend(u, 1 - v, True),
        20,
        60,
        hue,
        "meat",
        uv=lambda u, v: uv(u, 1 - v),
        value=0.2,
    )
    g.sheet(
        lambda u, v: bend(u, 1 - v, False),
        14,
        44,
        hue,
        "meat",
        uv=lambda u, v: uv(u, 1 - v),
        flip=True,
        value=0.2,
    )
    k = np.linspace(0, 1, 40)
    for edge in (0.0, 1.0):
        a, b = np.stack(bend(0 * k + edge, k, True), 1), np.stack(bend(0 * k + edge, k, False), 1)
        g.grid(np.stack([a, b], 1), "b0423a", "meat", both=True, value=0.3)
    for edge in (0.0, 1.0):
        a, b = np.stack(bend(k, 0 * k + edge, True), 1), np.stack(bend(k, 0 * k + edge, False), 1)
        g.grid(np.stack([a, b], 1), "b0423a", "meat", both=True, value=0.3)
    g.tube(
        curve(
            [
                (0.02, -0.15, 0.06),
                (0.0, -0.165, 0.045),
                (-0.014, -0.13, 0.024),
                (0.0, -0.085, 0.01),
                (0.0, -0.03, 0),
                (0.012, -0.008, 0),
                (0, 0, 0),
                (-0.012, -0.012, 0),
            ],
            28,
        ),
        0.0028,
        STEEL,
        "steel",
        sides=7,
    )
    return g


def chicken():
    """A plucked chicken, trussed, on its back."""
    g = Good("chicken")

    def bird(p):
        m = np.stack([np.abs(p[..., 0]), p[..., 1], p[..., 2]], -1)
        d = ellipsoid(m, (0, 0.058, -0.01), (0.068, 0.056, 0.098))
        d = union(d, ellipsoid(m, (0.022, 0.082, -0.03), (0.042, 0.036, 0.066)), 0.02)
        d = union(d, limb(m, (0.056, 0.05, 0.035), (0.05, 0.075, 0.095), 0.034, 0.026), 0.012)
        d = union(d, limb(m, (0.05, 0.075, 0.095), (0.022, 0.088, 0.15), 0.021, 0.0085), 0.01)
        d = union(d, ellipsoid(m, (0.02, 0.09, 0.156), (0.0105, 0.0105, 0.0105)), 0.004)
        d = union(d, limb(m, (0.066, 0.055, -0.062), (0.088, 0.045, -0.02), 0.0165, 0.0135), 0.01)
        d = union(d, limb(m, (0.088, 0.045, -0.02), (0.08, 0.05, -0.07), 0.011, 0.007), 0.005)
        d = union(d, limb(m, (0, 0.05, -0.095), (0, 0.035, -0.125), 0.022, 0.014), 0.012)
        d = d + 0.003 * np.exp(-((m[..., 0] / 0.004) ** 2)) * (p[..., 1] > 0.09)
        return np.maximum(d, -p[..., 1])

    skin_ = lambda p, n, uv: (
        rgb("e9c49a") * (0.92 + 0.1 * noise(p, 30, 1))[:, None]
        + (rgb("d99a80") - rgb("e9c49a")) * (0.5 * smooth(0.0, 0.7, noise(p, 16, 4)))[:, None]
    )
    g.sculpt(
        bird,
        (-0.115, -0.004, -0.15),
        (0.115, 0.13, 0.175),
        0.0042,
        skin_,
        "food",
        faces=3000,
        value=0.85,
    )
    return g


def cuts():
    """A steel tray of chops, laid overlapping."""
    from grocery import inside

    g = Good("cuts", reach=0.05)
    inside(g, 0.4, 0.28, 0.022, STEEL, "steel")
    rng = np.random.default_rng(5)
    a = np.linspace(0, 2 * np.pi, 27)
    for row in range(2):
        for k in range(6):
            s = rng.integers(99)
            base = np.stack([np.sin(a) * 0.05, np.cos(a) * 0.042], 1)
            r = 1 + 0.14 * noise(np.c_[np.sin(a), np.cos(a), 0 * a], 1.6, s)[:, None]
            tail = np.exp(-(((a - 2.0) / 0.45) ** 2))[:, None] * np.array([[0.028, -0.008]])
            o = base * r + tail
            c = np.mean(o, 0)

            def face(ks, y0, dome=0.0, c=c, o=o):
                k_ = np.array(ks)[:, None]
                q = c + (o[None] - c) * k_[..., None]
                return np.stack(
                    [q[..., 0], np.broadcast_to(y0 + dome * (1 - k_**2), q.shape[:2]), q[..., 1]], 2
                )

            def hue(p, _n, uv, s=s):
                rr = uv[:, 0]
                cc = np.tile(rgb("a92c26"), (len(p), 1)) * (0.9 + 0.2 * noise(p, 60, s))[:, None]
                cc[rr > 0.86] = rgb("ecd9c4")
                return cc

            ks = [1, 0.95, 0.87, 0.84, 0.6, 0.3, 0.001]
            top = face(ks, 0.0185, 0.0025)
            uv = np.stack(np.broadcast_arrays(np.array(ks)[:, None], a[None]), 2)
            g.at(
                (k - 2.5) * 0.05 - 0.016,
                0.0045,
                (row - 0.5) * 0.118,
                rx=0,
                rz=-19 + rng.uniform(-3, 3),
                ry=rng.uniform(-10, 10),
            )
            g.grid(top, hue, "meat", uv=uv, wrap=True, value=0.5)
            side = np.stack([face([1], 0.0)[0], face([1.03], 0.009)[0], face([1], 0.0185)[0]])
            g.grid(side, "e6cdb6", "meat", wrap=True, value=0.2)
            g.ball(0.0095, 0.0016, 0.007, "efe1ca", "food", sides=10, rings=4, value=0.6)
            g.parts[-1]["p"] = g.parts[-1]["p"] + g._turn @ np.array([0.018, 0.0195, -0.012])
    return g.at()


def sausages():
    """A string of sausages. Hangs from y = 0."""
    g = Good("sausages", hangs=True, reach=0.06)
    pts = curve(
        [
            (-0.055, -0.36, 0.0),
            (-0.06, -0.2, 0.004),
            (-0.03, -0.045, 0),
            (0, -0.006, 0),
            (0.03, -0.045, 0.006),
            (0.058, -0.24, 0.0),
            (0.03, -0.42, 0.006),
            (0.0, -0.3, 0.022),
            (-0.018, -0.46, 0.012),
        ],
        112,
    )
    k = np.arange(112) / 111 * 11
    r = 0.0025 + 0.0125 * np.abs(np.sin(k * np.pi)) ** 0.42
    g.tube(
        pts,
        r,
        lambda p, n, uv: rgb("a5452f") * (0.88 + 0.2 * noise(p, 120, 3))[:, None],
        "meat",
        sides=11,
        value=0.35,
    )
    g.tube(
        curve([(0.0, -0.02, -0.004), (0.0, -0.01, 0.006), (0, 0, 0)], 6),
        0.0025,
        STEEL,
        "steel",
        sides=6,
    )
    return g


def cleaver():
    """A cleaver and a boning knife side by side."""
    g = Good("cleaver")
    g.at(0, 0.004, 0, rx=-90, rz=80)
    g.plate(
        [(-0.02, 0), (0.028, 0), (0.05, 0.012), (0.052, 0.165), (-0.024, 0.172), (-0.026, 0.02)],
        0.0042,
        STEEL,
        "steel",
        bevel=0.0014,
    )
    g.tube(
        [(0.0, 0.004, 0), (0.002, -0.03, 0), (0.002, -0.09, 0), (0.0, -0.122, 0)],
        [0.011, 0.013, 0.0145, 0.0125],
        "4a2a17",
        "wood",
        sides=18,
        n=10,
        flat=0.7,
    )
    base, spin = g._at.copy(), g._turn.copy()
    for y in (-0.03, -0.075):
        p = base + spin @ np.array([0.002, y, 0.0088])
        g.at(*p).lathe([(0.0035, 0), (0.003, 0.001), (0.0001, 0.0012)], BRASS, "brass", seg=16)
    g.at(0.0, 0.003, 0.085, rx=-90, rz=84)
    g.plate(
        [(-0.008, 0), (0.011, 0), (0.012, 0.06), (0.008, 0.13), (-0.006, 0.172), (-0.009, 0.1)],
        0.0024,
        STEEL,
        "steel",
        bevel=0.0009,
    )
    g.tube(
        [(0.001, 0.003, 0), (0.001, -0.05, 0), (0.0, -0.11, 0)],
        [0.0095, 0.0115, 0.0105],
        INK,
        "plastic",
        sides=16,
        n=9,
        flat=0.7,
    )
    return g.at()


def block_wood():
    """The butcher's block: a tamarind trunk, chopped hollow."""
    g = Good("block_wood", reach=0.2)
    r, h = 0.24, 0.3
    trunk = lambda a, y: (
        1 + 0.035 * np.sin(3 * a + 1) + 0.018 * np.sin(8 * a) + 0.012 * np.sin(23 * a)
    )
    bark = lambda p, n, uv: (
        rgb("5a4230")
        * (
            0.75
            + 0.45 * noise(p * [1, 0.15, 1], 45, 2)[:, None] ** 2
            + 0.2 * noise(p, 120, 5)[:, None]
        )
    )
    g.lathe(
        [(0.0001, 0), (r * 0.98, 0), (r, 0.02), (r, h - 0.015), (r * 0.97, h)],
        bark,
        "food",
        seg=72,
        wide=trunk,
        value=0.0,
    )
    a, k = np.meshgrid(np.linspace(0, 2 * np.pi, 73), np.linspace(1, 0.001, 22))
    ring = r * 0.97 * trunk(a, 0) * k
    q = np.stack([np.sin(a) * ring, 0 * a, np.cos(a) * ring], 2)
    q[..., 1] = h - 0.018 * (1 - k**2) + 0.0014 * noise(q, 120, 3)

    def rings(p, _n, _uv):
        d = np.hypot(p[:, 0], p[:, 2])
        t = np.arctan2(p[:, 0], p[:, 2])
        year = 0.5 + 0.5 * np.sin(d / trunk(t, 0) * 330)
        c = rgb("b98d5c") * (0.7 + 0.3 * year)[:, None]
        stain = smooth(0.17, 0.06, d + 0.05 * noise(p, 14, 8))[:, None]
        scar = (noise(p @ np.array([[0.9, 0, 0.4], [0, 0, 0], [-0.04, 0, 0.09]]).T, 300, 6) > 0.55)[
            :, None
        ]
        c = c * (1 - 0.5 * stain) + rgb("5a1c14") * 0.32 * stain
        return np.where(scar, c * 0.72, c)

    g.grid(q, rings, "food", wrap=True, value=0.5)
    g.lathe([(r * 1.012, 0.05), (r * 1.012, 0.078)], "6a6560", "steel", seg=72, wide=trunk)
    g.lathe([(r * 1.012, 0.21), (r * 1.012, 0.238)], "6a6560", "steel", seg=72, wide=trunk)
    return g


def basin():
    """An enamelled basin."""
    g = Good("basin")
    g.lathe(
        wall(
            [
                (0.0001, 0.0),
                (0.09, 0.0),
                (0.1, 0.004),
                (0.145, 0.07),
                (0.165, 0.082),
                (0.17, 0.081),
            ],
            0.0018,
        ),
        WHITE,
        "enamel",
        seg=44,
        bend=60,
    )
    a = np.linspace(0, 2 * np.pi, 45)
    g.tube(
        np.stack([np.sin(a) * 0.1705, 0 * a + 0.0815, np.cos(a) * 0.1705], 1),
        0.0026,
        "1f4f8a",
        "enamel",
        sides=6,
        caps=False,
    )
    return g


GOODS = {
    "shampoo": shampoo,
    "spray": spray,
    "aftershave": aftershave,
    "clippers": clippers,
    "combs": combs,
    "razor": razor,
    "dryer": dryer,
    "chair": chair,
    "leg": leg,
    "ribs": ribs,
    "chicken": chicken,
    "cuts": cuts,
    "sausages": sausages,
    "cleaver": cleaver,
    "block_wood": block_wood,
    "basin": basin,
}

"""Things of the craft shop, the kitchen, the tea shop, the cafe and the sweet shop."""

import numpy as np
from form import Good, block, curve, cut, ellipsoid, limb, noise, rgb, smooth, union
from grocery import inside

INK, STEEL, BRASS, WHITE = "1c1e21", "c9cdcf", "c89a45", "f1efe8"
BRONZE = "b07f3c"


def wall(profile, t):
    """A thin vessel: the outside upwards, a rounded lip, and the inside back down."""
    p = np.asarray(profile, float)
    d = np.gradient(p, axis=0)
    n = np.stack([-d[:, 1], d[:, 0]], 1)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    q = np.maximum(p + n * t, [0.0001, 0])
    tip = (p[-1] + q[-1]) / 2 + d[-1] / max(np.linalg.norm(d[-1]), 1e-9) * t * 0.5
    return np.vstack([p, tip, q[::-1]])


# Crafts -------------------------------------------------------------------------------------


def bowl_sing():
    """A hand-beaten singing bowl on its cushion, the mallet across it."""
    g = Good("bowl_sing")

    def cushion(a, t):
        b = np.pi * t
        k = np.sin(b) ** 0.55
        r = 0.062 * k * (1 + 0.02 * np.cos(8 * a))
        return (
            np.sin(a) * r,
            0.013 - np.cos(b) * 0.0125 - 0.004 * np.exp(-((r / 0.03) ** 2)) * (t > 0.5),
            np.cos(a) * r,
        )

    g.form(cushion, 36, 12, "ffffff", "cloth", dye=True, print_="cloth", uv=None)
    g.parts[-1]["uv"] = g.parts[-1]["p"][:, [0, 2]] / 0.11
    p = wall(
        [
            (0.0001, 0),
            (0.026, 0.0005),
            (0.046, 0.006),
            (0.058, 0.018),
            (0.0655, 0.036),
            (0.068, 0.056),
            (0.067, 0.064),
        ],
        0.0026,
    )
    g.at(0, 0.022, 0).lathe(p, BRONZE, "brass", seg=40, bend=80, value=0.0062)
    g.at(0.0, 0.0885, 0.012, ry=24, rz=0)
    g.tube(
        [(-0.085, 0, 0), (-0.08, 0, 0), (0.0, 0, 0), (0.028, 0, 0)],
        [0.0055, 0.0085, 0.008, 0.0075],
        "6d4022",
        "wood",
        sides=10,
    )
    g.tube(
        [(0.026, 0, 0), (0.03, 0, 0), (0.078, 0, 0), (0.084, 0, 0)],
        [0.0085, 0.0112, 0.0112, 0.007],
        "8a5b3a",
        "leather",
        sides=10,
    )
    return g.at()


def bowl_plain():
    g = Good("bowl_plain")
    g.lathe(
        wall(
            [
                (0.0001, 0),
                (0.03, 0.0005),
                (0.052, 0.008),
                (0.066, 0.026),
                (0.072, 0.052),
                (0.071, 0.066),
            ],
            0.0024,
        ),
        BRONZE,
        "brass",
        seg=40,
        bend=80,
        value=0.0062,
    )
    return g


def prayer_drum():
    """A hand-held prayer wheel: a repousse drum, a turned handle, a weight on its chain."""
    g = Good("prayer_drum")
    g.lathe(
        [
            (0.0001, 0),
            (0.012, 0),
            (0.0135, 0.005),
            (0.0095, 0.02),
            (0.0125, 0.045),
            (0.0125, 0.085),
            (0.0085, 0.11),
            (0.011, 0.118),
            (0.007, 0.124),
            (0.0001, 0.124),
        ],
        "5d3219",
        "wood",
        seg=18,
        bend=80,
        value=2,
    )
    g.at(0, 0.128, 0)

    def relief(a, y):
        band = smooth(0.012, 0.016, y) * smooth(0.062, 0.058, y)
        petals = (
            np.maximum(0, np.sin(a * 10)) ** 0.5
            * (smooth(0.018, 0.012, y) + smooth(0.056, 0.062, y))
            * 0.05
        )
        script = (
            0.055
            * band
            * (np.abs(np.sin(a * 7.0)) * np.abs(np.cos(y * 160 + 1.3 * np.sin(a * 6))) > 0.45)
        )
        return 1 + petals + script

    g.lathe(
        [
            (0.0001, 0),
            (0.026, 0.0),
            (0.0305, 0.002),
            (0.031, 0.007),
            (0.028, 0.0085),
            *[(0.028, y) for y in np.linspace(0.012, 0.062, 16)],
            (0.028, 0.0655),
            (0.031, 0.067),
            (0.0305, 0.072),
            (0.026, 0.075),
            (0.014, 0.085),
            (0.0062, 0.089),
            (0.0075, 0.095),
            (0.005, 0.1),
            (0.0001, 0.108),
        ],
        BRASS,
        "brass",
        seg=64,
        wide=relief,
        bend=80,
    )
    for k in range(5):
        a = k * 1.2566
        g.ball(0.0034, 0.0034, 0.0034, "b22a1f" if k % 2 else "1f8f8a", "glaze", sides=7, rings=5)
        g.parts[-1]["p"] += [np.sin(a) * 0.0312, 0.0615, np.cos(a) * 0.0312]
    line = curve(
        [(0.03, 0.045, 0.01), (0.043, 0.036, 0.016), (0.05, 0.012, 0.018), (0.052, -0.012, 0.018)],
        12,
    )
    for k, p in enumerate(line):
        g.at(p[0], p[1] + 0.128, p[2], ry=90 * (k % 2), rz=30).tube(
            [(0.0022 * np.sin(a), 0.0034 * np.cos(a), 0) for a in np.linspace(0, 2 * np.pi, 9)],
            0.0007,
            BRASS,
            "brass",
            sides=4,
            caps=False,
        )
    g.at(0.052, 0.103, 0.018).ball(0.0068, 0.008, 0.0068, BRASS, "brass", sides=10, rings=7)
    return g.at()


def butter_lamp():
    g = Good("butter_lamp")
    stem = [
        (0.0001, 0),
        (0.03, 0),
        (0.032, 0.003),
        (0.027, 0.008),
        (0.012, 0.014),
        (0.009, 0.02),
        (0.014, 0.026),
        (0.009, 0.032),
        (0.0085, 0.036),
    ]
    g.lathe(stem, BRASS, "brass", seg=30, bend=60)
    cup = wall(
        [(0.0085, 0.036), (0.022, 0.043), (0.031, 0.056), (0.034, 0.071), (0.037, 0.076)], 0.002
    )[:-3]
    g.lathe(
        cup,
        BRASS,
        "brass",
        seg=36,
        bend=80,
        wide=lambda a, y: 1 + 0.02 * np.cos(12 * a) * smooth(0.04, 0.05, y),
    )
    g.disc(0.0322, 0.068, "e8cf7e", "food", seg=24, value=0.9)
    g.tube([(0, 0.067, 0), (0.001, 0.078, 0)], [0.0014, 0.001], "2b2620", "cloth", sides=5)
    return g


def buddha():
    """A seated figure cast in brass on a lotus."""
    g = Good("buddha", reach=0.04)

    def figure(p):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        m = np.stack([np.abs(x), y, z], -1)
        d = ellipsoid(p, (0, 0.074, -0.002), (0.0245, 0.034, 0.0165))
        d = union(d, ellipsoid(p, (0, 0.092, 0), (0.0275, 0.014, 0.0145)), 0.01)
        d = union(d, limb(m, (0.012, 0.047, 0.004), (0.047, 0.044, 0.016), 0.0135, 0.0105), 0.01)
        d = union(d, limb(p, (0.045, 0.041, 0.018), (-0.016, 0.044, 0.031), 0.0095, 0.007), 0.006)
        d = union(d, limb(p, (-0.045, 0.041, 0.018), (0.016, 0.0395, 0.028), 0.0095, 0.007), 0.006)
        d = union(d, limb(m, (0.0275, 0.093, 0), (0.038, 0.069, 0.001), 0.0082, 0.0066), 0.006)
        d = union(
            d, limb(p, (-0.038, 0.069, 0.001), (-0.0345, 0.047, 0.026), 0.0066, 0.0046), 0.004
        )
        d = union(d, limb(p, (0.038, 0.069, 0.001), (0.006, 0.0565, 0.024), 0.0066, 0.0052), 0.004)
        d = union(d, limb(p, (0, 0.1, -0.001), (0, 0.112, 0), 0.0082, 0.0074), 0.005)
        d = union(d, ellipsoid(p, (0, 0.1245, 0.0015), (0.0122, 0.0158, 0.0135)), 0.003)
        curls = 0.0007 * np.sin(x * 1500) * np.sin(y * 1500) * smooth(0.126, 0.131, y - 0.35 * z)
        d = union(d, ellipsoid(p, (0, 0.1312, -0.0015), (0.0132, 0.0118, 0.0138)), 0.0012) - curls
        d = union(d, ellipsoid(p, (0, 0.1432, -0.002), (0.0062, 0.0072, 0.0062)), 0.002)
        d = union(d, ellipsoid(m, (0.0126, 0.118, -0.001), (0.0019, 0.0085, 0.003)), 0.001)
        d = union(d, limb(p, (0, 0.1255, 0.0145), (0, 0.121, 0.0168), 0.0011, 0.0019), 0.002)
        d = cut(d, limb(m, (0.0025, 0.1263, 0.0165), (0.0075, 0.1258, 0.014), 0.0009), 0.0012)
        d = cut(d, limb(m, (0, 0.1165, 0.0162), (0.0038, 0.1172, 0.0152), 0.0006), 0.0008)
        folds = (
            0.0009
            * np.sin((y + 0.75 * x) * 620)
            * smooth(0.105, 0.095, y)
            * smooth(0.05, 0.062, y)
            * smooth(-0.02, 0.0, x + 0.6 * (y - 0.08))
        )
        return d - folds

    g.sculpt(
        figure, (-0.066, 0.025, -0.03), (0.066, 0.158, 0.046), 0.00125, BRASS, "brass", faces=5200
    )
    petal = lambda a, y: (
        1 + 0.1 * np.abs(np.sin(a * 9 + (np.pi / 2 if y.mean() > 0.018 else 0))) ** 0.6
    )
    g.lathe([(0.0001, 0), (0.056, 0), (0.058, 0.003), (0.054, 0.006)], BRASS, "brass", seg=40)
    g.lathe(
        [(0.05, 0.005), (0.055, 0.009), (0.052, 0.0145), (0.046, 0.0165)],
        BRASS,
        "brass",
        seg=72,
        wide=petal,
        bend=90,
    )
    g.lathe(
        [(0.046, 0.0165), (0.053, 0.022), (0.055, 0.028), (0.05, 0.0315), (0.0001, 0.032)],
        BRASS,
        "brass",
        seg=72,
        wide=lambda a, y: 1 + 0.1 * np.abs(np.sin(a * 9)) ** 0.6 * smooth(0.0318, 0.028, y),
        bend=90,
    )
    return g


def khukuri():
    """The bent Gurkha knife laid before its sheath."""
    g = Good("khukuri")
    back = curve([(-0.02, 0.012), (0.06, 0.02), (0.12, 0.012), (0.19, -0.022), (0.25, -0.062)], 18)
    edge = curve(
        [
            (0.25, -0.062),
            (0.215, -0.066),
            (0.16, -0.05),
            (0.09, -0.017),
            (0.045, -0.01),
            (0.018, -0.014),
            (-0.02, -0.012),
        ],
        20,
    )

    def knife(k, colour, stuff, t):
        k.plate(np.vstack([back, edge[1:]]), t, colour, stuff, bevel=t * 0.35)

    stand = 0.075
    g.at(-0.1, stand, 0.018, rx=-14)
    knife(g, "d5d9db", "steel", 0.006)
    g.tube([(-0.02, 0, 0), (-0.03, 0, 0)], [0.0145, 0.0135], BRASS, "brass", sides=14, flat=0.8)
    g.tube(
        [
            (-0.03, 0, 0),
            (-0.05, 0, 0),
            (-0.075, 0.001, 0),
            (-0.078, 0.001, 0),
            (-0.082, 0.001, 0),
            (-0.11, 0, 0),
            (-0.13, -0.002, 0),
        ],
        [0.0125, 0.013, 0.0145, 0.016, 0.0145, 0.013, 0.019],
        "3a2114",
        "wood",
        sides=14,
        flat=0.72,
    )
    g.tube(
        [(-0.13, -0.002, 0), (-0.136, -0.002, 0)],
        [0.0195, 0.0175],
        BRASS,
        "brass",
        sides=14,
        flat=0.72,
    )
    big = lambda p, k: np.mean(p, 0) + (p - np.mean(p, 0)) * k
    g.at(-0.085, stand - 0.004, -0.012, rx=-14).plate(
        big(np.vstack([back, edge[1:]]), 1.06), 0.017, "2b1a12", "leather", bevel=0.005
    )
    g.at(-0.085, stand - 0.004, -0.012, rx=-14).tube(
        [(0.228, -0.054, 0), (0.262, -0.074, 0)], [0.015, 0.005], BRASS, "brass", sides=12, flat=0.7
    )
    for x in (-0.13, 0.08):
        g.at(x, 0, 0.0).box(0.016, 0.052, 0.045, "6d4022", "wood", r=0.003)
    g.at(0, 0, 0).box(0.3, 0.012, 0.07, "6d4022", "wood", r=0.004)
    return g.at()


def incense():
    """A bundle of incense sticks in its printed sleeve, open at the top."""
    g = Good("incense")
    g.box(
        0.052,
        0.15,
        0.03,
        WHITE,
        "paper",
        r=0.0015,
        prints=dict(
            front="coffee",
            back="coffee",
            left=("coffee", (0, 0, 0.2, 1)),
            right=("coffee", (0.8, 0, 1, 1)),
        ),
    )
    rng = np.random.default_rng(1)
    for _ in range(26):
        x, z = rng.uniform(-0.02, 0.02), rng.uniform(-0.01, 0.01)
        tip = (x * 1.2 + rng.normal(0, 0.002), 0.15 + rng.uniform(0.045, 0.06), z * 1.4)
        g.tube(
            [(x, 0.148, z), tip],
            0.0014,
            "5b3a22" if rng.random() < 0.6 else "7a3b1e",
            "food",
            sides=4,
            value=0.0,
        )
    return g


def notebook():
    """A handmade lokta-paper notebook with a deckle edge, tied with a cord."""
    g = Good("notebook")
    w, h, d = 0.13, 0.18, 0.02
    ragged = lambda p: (
        p
        + np.stack(
            [0.0012 * noise(p, 160, 1), 0.0012 * noise(p, 170, 2), 0.0005 * noise(p, 90, 3)], 1
        )
    )
    g.box(w - 0.004, h - 0.006, d - 0.003, "e9dfc4", "paper", r=0.0008, crisp=5, skew=ragged)
    for z in (-1, 1):
        g.at(0, 0, z * (d / 2)).box(
            w,
            h,
            0.0022,
            "ffffff",
            "paper",
            r=0.0008,
            crisp=5,
            skew=ragged,
            dye=True,
            prints=dict(front=("cloth", (0, 0, 1.2, 1.6)), back=("cloth", (0, 0, 1.2, 1.6))),
        )
    g.at(-w / 2, 0, 0).box(0.003, h, d + 0.002, "4a2f1d", "leather", r=0.0012)
    g.at(0.004, h * 0.52, d / 2 + 0.002).box(w * 0.5, h * 0.2, 0.0008, "efe6cd", "paper", r=0.0002)
    g.at().tube(
        [
            (w * 0.5 + 0.001, h * 0.46, -d / 2),
            (w * 0.5 + 0.0025, h * 0.46, 0),
            (w * 0.44, h * 0.46, d / 2 + 0.002),
            (0, h * 0.455, d / 2 + 0.0035),
            (-w * 0.49, h * 0.45, d / 2 + 0.002),
        ],
        0.0014,
        "8a2a1c",
        "cloth",
        sides=5,
    )
    return g


def mask_wood(name="mask_wood", skin="a3231a", trim="d9a63c", brow="1a1512"):
    """A carved and painted Bhairab mask, for the wall. Hangs from y = 0."""
    g = Good(name, hangs=True, reach=0.05)

    def face(p):
        x, y, z = np.abs(p[..., 0]), p[..., 1] + 0.14, p[..., 2]
        m = np.stack([x, y, z], -1)
        d = ellipsoid(m, (0, 0, 0), (0.078, 0.1, 0.048))
        d = union(d, limb(m, (0.018, 0.034, 0.045), (0.058, 0.046, 0.026), 0.0105, 0.006), 0.008)
        d = union(d, limb(m, (0, 0.022, 0.05), (0, -0.012, 0.068), 0.0095, 0.015), 0.008)
        d = union(d, ellipsoid(m, (0.012, -0.013, 0.058), (0.01, 0.0085, 0.01)), 0.005)
        d = union(d, ellipsoid(m, (0.043, -0.014, 0.03), (0.019, 0.015, 0.018)), 0.01)
        d = cut(d, ellipsoid(m, (0.031, 0.022, 0.05), (0.0175, 0.011, 0.014)), 0.004)
        d = union(d, ellipsoid(m, (0.031, 0.022, 0.034), (0.0115, 0.0088, 0.0115)), 0.001)
        d = cut(d, ellipsoid(m, (0, -0.046, 0.046), (0.036, 0.0145, 0.016)), 0.003)
        d = union(d, block(m, (0, -0.0385, 0.038), (0.029, 0.0052, 0.0035), 0.0015), 0.0005)
        d = union(d, limb(m, (0.026, -0.036, 0.041), (0.029, -0.056, 0.046), 0.0045, 0.0012), 0.001)
        d = union(d, limb(m, (0.074, 0.005, 0.0), (0.082, -0.05, -0.002), 0.0095, 0.012), 0.004)
        for a in (0, 0.55, 1.1):
            c = (np.sin(a) * 0.078, 0.1 + 0.018 * np.cos(a) - 0.045 * (a > 1), 0.012)
            d = union(d, ellipsoid(m, c, (0.0135, 0.017, 0.012)), 0.003)
            d = union(
                d,
                limb(m, (np.sin(a) * 0.06, 0.075 * np.cos(a * 0.6), 0.015), c, 0.009, 0.006),
                0.004,
            )
        d = union(d, ellipsoid(m, (0, 0.052, 0.046), (0.0062, 0.0125, 0.006)), 0.002)
        return np.maximum(d, -0.002 - z)

    def paint(p, _n, _uv):
        x, y = np.abs(p[:, 0]), p[:, 1] + 0.14
        z = p[:, 2]
        c = np.tile(rgb(skin), (len(p), 1))
        gold = rgb(trim)
        crown = (y > 0.079) | (x > 0.0735)
        c[crown] = gold
        eye = ((x - 0.031) / 0.0118) ** 2 + ((y - 0.022) / 0.009) ** 2 < 1
        c[eye] = rgb("f6f0dd")
        c[((x - 0.031) / 0.0045) ** 2 + ((y - 0.021) / 0.0045) ** 2 < 1] = rgb("121212")
        c[(x < 0.03) & (np.abs(y + 0.0385) < 0.0058) & (z > 0.03)] = rgb("f6f0dd")
        c[
            (np.abs(y - 0.034 - 0.3 * (x - 0.018)) < 0.0062)
            & (x > 0.012)
            & (x < 0.063)
            & (z > 0.03)
        ] = rgb(brow)
        c[(x < 0.0068) & (np.abs(y - 0.052) < 0.013) & (z > 0.04)] = rgb("f6e6b0")
        c[(x < 0.04) & (np.abs(y + 0.046) < 0.0165) & (z < 0.041)] = rgb("6d0f0f")
        # Bare wood behind.
        c[z < 0.004] = rgb("8a6238")
        return c * (0.93 + 0.1 * noise(p, 60, 2)[:, None])

    g.sculpt(face, (-0.1, -0.275, -0.01), (0.1, -0.005, 0.09), 0.0021, paint, "enamel", faces=5000)
    return g


def flags():
    """A string of prayer flags folded for sale: five colours, block-printed."""
    g = Good("flags")
    for k, c in enumerate(["2459a8", "f0eee6", "c4281f", "2c8b4a", "e6b422"]):
        g.at((k - 2) * 0.004, 0.0085 * k, 0.012 - 0.022 * k, ry=2.0 * (k % 3 - 1)).folded(
            0.18, 0.0085, 0.15, c, "cloth", layers=1, seed=k, crisp=3
        )
        for j in range(5):
            g.at(
                (k - 2) * 0.004 - 0.05 + 0.025 * j, 0.0085 * (k + 1) + 0.0003, 0.06 - 0.022 * k
            ).box(0.016, 0.0003, 0.012, "26242a", "cloth", r=0.0001)
    g.at().tube(
        curve(
            [(-0.095, 0.03, 0.04), (-0.12, 0.004, 0.06), (-0.06, 0.003, 0.1), (0.02, 0.003, 0.095)],
            18,
        ),
        0.0013,
        "f0eee6",
        "cloth",
        sides=4,
    )
    return g


# Kitchen, tea and cafe ----------------------------------------------------------------------


def tea_glass(full=True):
    """Milk tea in a small ribbed tumbler, or the tumbler washed and dried."""
    g = Good("tea_glass" if full else "tumbler")
    ribs = lambda a, y: 1 + 0.018 * np.cos(a * 14) * smooth(0.012, 0.02, y) * smooth(0.06, 0.05, y)
    if full:
        g.lathe(
            [(0.0001, 0.005), (0.022, 0.005), (0.0268, 0.064), (0.0001, 0.0641)],
            "b07843",
            "liquid",
            seg=28,
        )
        g.lathe(
            [(0.0268, 0.0642), (0.0245, 0.0647), (0.0001, 0.0643)],
            "c99a64",
            "food",
            seg=24,
            value=0.9,
        )
    g.lathe(
        [
            (0.0001, 0),
            (0.0235, 0),
            (0.0245, 0.002),
            (0.0292, 0.074),
            (0.0288, 0.0752),
            (0.028, 0.0745),
            (0.0274, 0.066),
        ],
        "e4efec",
        "glaze",
        seg=42,
        wide=ribs,
        glass=True,
        value=0.06,
        bend=80,
    )
    return g


def kettle():
    """The dented aluminium kettle that never leaves a tea shop's burner."""
    g = Good("kettle")
    dent = lambda a, y: (
        1
        + 0.012
        * noise(np.stack(np.broadcast_arrays(np.sin(a) * 2, y * 18, np.cos(a) * 2), 2), 1, 3)
    )
    body = curve(
        [(0.09, 0.004), (0.108, 0.02), (0.112, 0.055), (0.1, 0.1), (0.07, 0.135), (0.052, 0.143)],
        16,
    )
    g.lathe([(0.0001, 0.002), (0.07, 0), *body], STEEL, "steel", seg=40, wide=dent, bend=60)
    soot = lambda p, n, uv: rgb("3a342e") * (0.7 + 0.5 * noise(p, 40, 2)[:, None] ** 2)
    g.lathe([(0.0001, 0.0012), (0.0905, 0.0018), (0.1085, 0.018)], soot, "enamel", seg=36, bend=80)
    g.lathe(
        [
            (0.054, 0.142),
            (0.056, 0.146),
            (0.05, 0.152),
            (0.026, 0.162),
            (0.008, 0.166),
            (0.006, 0.172),
            (0.0135, 0.178),
            (0.0135, 0.186),
            (0.006, 0.191),
            (0.0001, 0.191),
        ],
        STEEL,
        "steel",
        seg=28,
    )
    g.tube(
        curve([(0.09, 0.05, 0), (0.135, 0.07, 0), (0.158, 0.115, 0), (0.185, 0.148, 0)], 14),
        [0.028, 0.02, 0.013, 0.0105],
        STEEL,
        "steel",
        sides=14,
    )
    g.tube([(0.1835, 0.146, 0), (0.1855, 0.149, 0)], 0.0085, "181818", "enamel", sides=12)
    for s in (-1, 1):
        g.at(s * 0.072, 0.128, 0).box(0.012, 0.03, 0.018, STEEL, "steel", r=0.003).at()
    g.tube(
        curve(
            [
                (-0.074, 0.15, 0),
                (-0.085, 0.215, 0),
                (-0.045, 0.262, 0),
                (0.045, 0.262, 0),
                (0.085, 0.215, 0),
                (0.074, 0.15, 0),
            ],
            26,
        ),
        0.0036,
        STEEL,
        "steel",
        sides=8,
    )
    g.tube(
        [(-0.042, 0.2625, 0), (-0.038, 0.2632, 0), (0.038, 0.2632, 0), (0.042, 0.2625, 0)],
        [0.008, 0.0105, 0.0105, 0.008],
        "6d4022",
        "wood",
        sides=12,
    )
    return g


def momo(rng, colour="efe2c6"):
    """One pleated dumpling."""
    m = Good("m")
    n = 11

    def at(a, t):
        k = np.interp(t, [0, 0.12, 0.35, 0.65, 0.88, 1], [0.55, 0.93, 1.0, 0.78, 0.26, 0.05])
        y = np.interp(t, [0, 0.12, 0.35, 0.65, 0.88, 1], [0, 0.003, 0.011, 0.021, 0.0262, 0.0252])
        pleat = 1 + 0.085 * np.sin(a * n + 5.5 * t) * smooth(0.35, 0.8, t)
        return np.sin(a) * 0.023 * k * pleat, y, np.cos(a) * 0.021 * k * pleat

    m.form(
        at,
        26,
        8,
        lambda p, _n, uv: rgb(colour) * (0.96 + 0.06 * noise(p, 90, 3)[:, None]),
        "food",
        value=0.72,
    )
    return m


def steamer():
    """Two tiers of an aluminium momo steamer, the upper one open and full."""
    g = Good("steamer", reach=0.08)
    r = 0.155
    for k in range(2):
        y = 0.075 * k
        g.at(0, y, 0).lathe(
            [
                (r * 0.96, 0),
                (r, 0.002),
                (r, 0.058),
                (r * 1.03, 0.062),
                (r * 1.035, 0.068),
                (r * 1.0, 0.0725),
                (r * 0.97, 0.07),
                (r * 0.965, 0.03),
            ],
            STEEL,
            "steel",
            seg=44,
            bend=70,
        )
        for s in (-1, 1):
            g.at(0, y, 0).tube(
                curve(
                    [
                        (s * r, 0.045, -0.03),
                        (s * (r + 0.026), 0.044, -0.024),
                        (s * (r + 0.026), 0.044, 0.024),
                        (s * r, 0.045, 0.03),
                    ],
                    12,
                ),
                0.004,
                STEEL,
                "steel",
                sides=8,
            )
    g.at(0, 0.075, 0).disc(r * 0.968, 0.032, "b4b8ba", "steel", seg=40)
    g.at(0, 0.058, 0).lathe([(r * 0.975, 0), (r * 0.975, 0.024)], STEEL, "steel", seg=44)
    rng = np.random.default_rng(6)
    spots = (
        [(0, 0)]
        + [(0.052 * np.sin(a), 0.052 * np.cos(a)) for a in np.arange(6) * 1.0472]
        + [(0.106 * np.sin(a), 0.106 * np.cos(a)) for a in np.arange(13) * 0.4833]
    )
    one = momo(rng)
    for x, z in spots:
        g.at().copy(
            one,
            x + rng.normal(0, 0.002),
            0.1075,
            z + rng.normal(0, 0.002),
            ry=rng.uniform(0, 360),
            s=rng.uniform(0.98, 1.08),
        )
    return g


def momo_plate():
    """Ten momos round a bowl of tomato achar."""
    g = Good("momo_plate")
    g.lathe(
        wall(
            [(0.0001, 0.001), (0.06, 0.0), (0.082, 0.004), (0.108, 0.0135), (0.114, 0.015)], 0.0022
        ),
        "f3f1ea",
        "glaze",
        seg=44,
        bend=80,
    )
    rng = np.random.default_rng(9)
    one = momo(rng)
    for k in range(9):
        a = k * 0.698
        g.copy(
            one,
            np.sin(a) * 0.066,
            0.0055,
            np.cos(a) * 0.066,
            ry=rng.uniform(0, 360),
            rx=rng.uniform(-4, 4),
        )
    g.at(0, 0.004, 0).lathe(
        wall([(0.0001, 0), (0.018, 0), (0.028, 0.012), (0.031, 0.024)], 0.0016),
        STEEL,
        "steel",
        seg=26,
        bend=80,
    )
    g.lathe(
        [(0.0275, 0.0175), (0.012, 0.0195), (0.0001, 0.0192)],
        lambda p, n, uv: rgb("c0431a") * (0.8 + 0.4 * noise(p, 190, 2)[:, None] ** 2),
        "food",
        seg=22,
        value=0.95,
    )
    return g.at()


def thali():
    """Dal bhat: rice, dal, saag, curry, pickle and a papad on a steel plate."""
    g = Good("thali")
    g.lathe(
        wall([(0.0001, 0.001), (0.13, 0.0), (0.142, 0.003), (0.149, 0.02), (0.153, 0.022)], 0.0014),
        STEEL,
        "steel",
        seg=52,
        bend=60,
    )
    rng = np.random.default_rng(5)
    a, k = np.meshgrid(np.linspace(0, 2 * np.pi, 33), np.linspace(1, 0.001, 10))
    q = np.stack([np.sin(a) * 0.058 * k, 0.002 + 0.044 * (1 - k**2.2), np.cos(a) * 0.055 * k], 2)
    q[..., 1] += 0.0025 * noise(q, 90, 2) * (k < 0.98)
    g.at(0.0, 0.0, 0.018).grid(q, "f4efe2", "grain", wrap=True, value=0.0034)
    for x, z, c, v in (
        (-0.09, -0.045, "c98f1f", 1.0),
        (0.0, -0.093, "8c4a1a", 0.95),
        (0.09, -0.045, "d9c9a2", 0.95),
    ):
        g.at(x, 0.002, z).lathe(
            wall([(0.0001, 0), (0.025, 0), (0.033, 0.012), (0.036, 0.03)], 0.0013),
            STEEL,
            "steel",
            seg=26,
            bend=70,
        )
        g.lathe(
            [(0.0335, 0.0235), (0.015, 0.0245), (0.0001, 0.024)],
            lambda p, n, uv, c=c: rgb(c) * (0.85 + 0.3 * noise(p, 150, 3)[:, None] ** 2),
            "food",
            seg=22,
            value=v,
        )
        if c == "8c4a1a":
            for _ in range(5):
                u = rng.uniform(-0.018, 0.018, 2)
                g.at(x + u[0], 0.0225, z + u[1]).ball(
                    0.0085,
                    0.006,
                    0.0075,
                    "b57a35",
                    "food",
                    sides=8,
                    rings=5,
                    lumps=0.2,
                    value=0.9,
                    seed=int(rng.integers(99)),
                )
    for _ in range(11):
        u = rng.normal(0, 0.011, 2)
        g.at(0.082 + u[0], 0.002, 0.042 + u[1]).ball(
            0.013,
            0.0055,
            0.011,
            rgb("2f5a24") * rng.uniform(0.7, 1.2),
            "food",
            sides=8,
            rings=4,
            lumps=0.45,
            scale=4,
            value=0.9,
            seed=int(rng.integers(99)),
        )
    for _ in range(7):
        u = rng.normal(0, 0.008, 2)
        g.at(-0.085 + u[0], 0.002, 0.045 + u[1]).ball(
            0.008,
            0.005,
            0.007,
            rgb("b5371a") * rng.uniform(0.8, 1.2),
            "food",
            sides=8,
            rings=4,
            lumps=0.4,
            value=0.95,
            seed=int(rng.integers(99)),
        )
    g.at(0.03, 0.014, 0.1, rx=-38, ry=16).sheet(
        lambda u, v: (
            np.sin(u * 2 * np.pi) * 0.042 * v,
            0.005 * noise(np.stack([np.sin(u * 6.283) * v, 0 * u, np.cos(u * 6.283) * v], 2), 3, 2),
            np.cos(u * 2 * np.pi) * 0.042 * v,
        ),
        24,
        6,
        lambda p, n, uv: rgb("e0b469") * (0.85 + 0.25 * noise(p, 130, 2)[:, None]),
        "food",
        both=True,
        value=0.3,
    )
    return g.at()


def pile(name, profile, t, n, pitch, seg=36, stuff="steel", colour=STEEL):
    """A nested stack of the same turned vessel: each shows its rim and a finger of its side."""

    def make():
        g = Good(name, reach=0.03)
        rng = np.random.default_rng(n)
        p = np.asarray(profile, float)
        for k in range(n):
            g.at(
                rng.normal(0, 0.0009),
                k * pitch,
                rng.normal(0, 0.0009),
                rx=rng.normal(0, 0.35),
                rz=rng.normal(0, 0.35),
            )
            if k == n - 1:
                g.lathe(wall(p, t), colour, stuff, seg=seg, bend=65)
            else:
                rim = wall(p[max(0, len(p) - 3) :] if k else p, t)
                g.lathe(rim, colour, stuff, seg=seg, bend=65)
        return g.at()

    return make


def nanglo():
    """A round woven bamboo tray."""
    g = Good("nanglo", reach=0.05)
    r = 0.235

    def weave(p, _n, _uv):
        u, v = np.floor(p[:, 0] / 0.011), np.floor(p[:, 2] / 0.011)
        over = (u + v) % 2 > 0
        c = np.where(over[:, None], rgb("c9a566"), rgb("a9824a"))
        return c * (0.85 + 0.2 * noise(p, 40, 2))[:, None]

    k, a = np.meshgrid(np.linspace(-1, 1, 43), np.linspace(-1, 1, 43))
    x, z = k * np.sqrt(1 - a**2 / 2) * r, a * np.sqrt(1 - k**2 / 2) * r
    d = np.hypot(x, z) / r
    y = (
        0.006
        + 0.03 * smooth(0.72, 1, d)
        + 0.0012 * (((np.arange(43)[None] + np.arange(43)[:, None]) % 2) - 0.5)
    )
    g.grid(np.stack([x, y, z], 2), weave, "wood", both=True)
    t = np.linspace(0, 2 * np.pi, 61)
    for q, rr in ((0.036, 0.0058), (0.028, 0.005)):
        g.tube(
            np.stack([np.sin(t) * r * 1.005, 0 * t + q, np.cos(t) * r * 1.005], 1),
            rr,
            "8a6231",
            "wood",
            sides=6,
            caps=False,
        )
    for b in np.arange(16) * np.pi / 8:
        g.at(np.sin(b) * r * 1.008, 0.032, np.cos(b) * r * 1.008, ry=np.degrees(b)).box(
            0.008, 0.02, 0.015, "6d4a22", "wood", r=0.002, skew=lambda p: p - [0, 0.01, 0]
        )
    return g.at()


def cutlery():
    """Spoons and forks standing in a steel tumbler."""
    g = Good("cutlery")
    g.lathe(
        wall([(0.0001, 0), (0.036, 0), (0.038, 0.003), (0.043, 0.11)], 0.0012),
        STEEL,
        "steel",
        seg=30,
        bend=60,
    )
    rng = np.random.default_rng(3)
    for k in range(9):
        a = k * 0.7
        lean = np.array([np.sin(a), 0, np.cos(a)])
        foot, top = (
            lean * -0.012 + [0, 0.012, 0],
            lean * rng.uniform(0.03, 0.046) + [0, 0.165 + rng.uniform(-0.006, 0.01), 0],
        )
        g.tube(
            [foot, (foot + top) / 2, top],
            [0.0036, 0.0024, 0.0028],
            STEEL,
            "chrome",
            sides=6,
            flat=0.5,
        )
        g.at(*top, rx=rng.uniform(-12, 12), ry=np.degrees(a) + 90)
        if k % 3:
            g.ball(0.0145, 0.021, 0.0045, STEEL, "chrome", sides=12, rings=7)
        else:
            g.plate(
                [
                    (-0.004, 0),
                    (0.004, 0),
                    (0.0095, 0.012),
                    (0.0095, 0.036),
                    (0.0065, 0.036),
                    (0.006, 0.018),
                    (0.002, 0.018),
                    (0.0018, 0.036),
                    (-0.0018, 0.036),
                    (-0.002, 0.018),
                    (-0.006, 0.018),
                    (-0.0065, 0.036),
                    (-0.0095, 0.036),
                    (-0.0095, 0.012),
                ],
                0.0016,
                STEEL,
                "chrome",
            )
        g.at()
    return g


def cup(full=True):
    """A cappuccino with a poured leaf, on its saucer. Dry, it waits on the shelf."""
    g = Good("cup" if full else "cup_dry")
    g.lathe(
        wall(
            [(0.0001, 0.001), (0.03, 0.0), (0.034, 0.002), (0.06, 0.009), (0.072, 0.0145)], 0.0028
        ),
        "ffffff",
        "glaze",
        seg=40,
        bend=80,
        dye=True,
    )
    g.at(0, 0.0055, 0).lathe(
        wall(
            [
                (0.0001, 0.002),
                (0.021, 0),
                (0.0225, 0.003),
                (0.034, 0.016),
                (0.0415, 0.036),
                (0.0435, 0.055),
            ],
            0.0028,
        ),
        "ffffff",
        "glaze",
        seg=36,
        bend=80,
        dye=True,
    )

    def crema(p, _n, _uv):
        x, z = p[:, 0] / 0.036, -p[:, 2] / 0.036
        r = np.hypot(x, z)
        leaf = np.abs(x) < 0.52 * np.sqrt(np.clip(1 - ((z + 0.02) / 0.72) ** 2, 0, 1))
        vein = np.sin((z + 0.75 * np.abs(x)) * 17) > -0.1
        k = (leaf & vein & (np.abs(x) > 0.03)).astype(float)[:, None]
        return (rgb("9a6032") * (1 - 0.35 * smooth(0.7, 1, r))[:, None]) * (1 - k) + rgb(
            "f4e8d2"
        ) * k

    k, a = np.meshgrid(np.linspace(-1, 1, 41), np.linspace(-1, 1, 41))
    # A round top cut into a fine grid, for the milk's drawing.
    s = np.sqrt(np.clip(1 - k**2 / 2, 0, 1)), np.sqrt(np.clip(1 - a**2 / 2, 0, 1))
    if full:
        g.grid(
            np.stack([k * s[1] * 0.0385, 0 * k + 0.0475, a * s[0] * 0.0385], 2),
            crema,
            "food",
            value=0.95,
        )
    g.tube(
        curve(
            [
                (0.04, 0.044, 0),
                (0.06, 0.045, 0),
                (0.064, 0.03, 0),
                (0.052, 0.018, 0),
                (0.035, 0.018, 0),
            ],
            16,
        ),
        0.004,
        "ffffff",
        "glaze",
        sides=8,
        dye=True,
        flat=1.4,
    )
    if not full:
        return g.at()
    g.at(0, 0.016, 0.052, rz=4).tube(
        [(-0.05, 0, 0), (0.02, 0, 0), (0.035, 0, 0)],
        [0.0022, 0.0016, 0.002],
        STEEL,
        "chrome",
        sides=6,
        flat=0.5,
    )
    g.at(0.047, 0.013, 0.052).ball(0.0135, 0.0032, 0.009, STEEL, "chrome", sides=10, rings=5)
    return g.at()


def espresso():
    """A two-group espresso machine: cups warming on top, gauges, portafilters, drip tray."""
    g = Good("espresso", reach=0.15)
    w = 0.72
    for x in (-0.3, 0.3):
        for z in (-0.17, 0.17):
            g.at(x, 0, z).lathe(
                [(0.0001, 0), (0.022, 0), (0.018, 0.035), (0.0001, 0.035)], INK, "rubber", seg=12
            )
    g.at(0, 0.03, 0).box(w, 0.08, 0.46, "ffffff", "enamel", r=0.016, seg=3, dye=True)
    g.at(0, 0.11, -0.1).box(w - 0.02, 0.24, 0.24, STEEL, "steel", r=0.006, seg=2)
    g.at(0, 0.34, -0.03).box(w, 0.13, 0.4, "ffffff", "enamel", r=0.026, seg=4, dye=True)
    g.at(0, 0.111, 0.105).box(w - 0.07, 0.006, 0.22, INK, "enamel", r=0.002)
    for k in range(22):
        g.at(-0.305 + 0.029 * k, 0.116, 0.105).box(0.012, 0.004, 0.205, STEEL, "steel", r=0.0015)
    for s in (-1, 1):
        for z in (-0.2, 0.14):
            g.at(s * 0.35, 0.47, z).lathe(
                [(0.005, 0), (0.005, 0.045), (0.0001, 0.047)], STEEL, "chrome", seg=8
            )
        g.at().tube(
            [(s * 0.35, 0.508, -0.205), (s * 0.35, 0.508, 0.145)], 0.0045, STEEL, "chrome", sides=8
        )
    g.tube([(-0.35, 0.508, 0.14), (0.35, 0.508, 0.14)], 0.0045, STEEL, "chrome", sides=8)
    for x in (-0.17, 0.17):
        g.at(x, 0.262, 0.1).lathe(
            [
                (0.0001, 0),
                (0.037, 0.0),
                (0.04, 0.006),
                (0.04, 0.026),
                (0.034, 0.03),
                (0.034, 0.05),
                (0.045, 0.056),
                (0.045, 0.08),
            ],
            STEEL,
            "chrome",
            seg=28,
        )
        g.at(x, 0.248, 0.1).lathe(
            [(0.0001, 0), (0.024, 0.001), (0.0335, 0.008), (0.0345, 0.022)], STEEL, "chrome", seg=24
        )
        g.at().tube(
            [
                (x, 0.262, 0.135),
                (x, 0.258, 0.165),
                (x, 0.252, 0.19),
                (x, 0.246, 0.245),
                (x, 0.2435, 0.268),
            ],
            [0.008, 0.009, 0.0135, 0.0155, 0.009],
            INK,
            "rubber",
            sides=12,
        )
        for s in (-1, 1):
            g.tube(
                curve(
                    [(x, 0.25, 0.1), (x + s * 0.012, 0.236, 0.1), (x + s * 0.014, 0.224, 0.1)], 6
                ),
                0.005,
                STEEL,
                "chrome",
                sides=8,
            )
        g.at(x, 0.117, 0.105).lathe(
            wall([(0.0001, 0.0), (0.02, 0), (0.032, 0.02), (0.035, 0.05)], 0.0024),
            WHITE,
            "glaze",
            seg=24,
            bend=80,
        )
        g.lathe([(0.033, 0.042), (0.0001, 0.0425)], "6d3d1c", "liquid", seg=20)
    for s in (-1, 1):
        g.at().tube(
            curve(
                [
                    (s * 0.31, 0.33, 0.13),
                    (s * 0.315, 0.3, 0.16),
                    (s * 0.318, 0.2, 0.165),
                    (s * 0.305, 0.14, 0.175),
                ],
                16,
            ),
            0.005,
            STEEL,
            "chrome",
            sides=8,
        )
        g.at(s * 0.31, 0.405, 0.172, rx=90).lathe(
            [
                (0.008, 0),
                (0.008, 0.012),
                (0.022, 0.013),
                (0.0235, 0.03),
                (0.018, 0.034),
                (0.0001, 0.034),
            ],
            INK,
            "plastic",
            seg=40,
            wide=lambda a, _y: 1 + 0.05 * np.cos(a * 5),
        )
    for x in (-0.045, 0.045):
        g.at(x, 0.405, 0.171, rx=90).lathe(
            [(0.03, 0), (0.0305, 0.007), (0.0275, 0.009), (0.026, 0.006)], STEEL, "chrome", seg=26
        )
        g.disc(0.027, 0.005, WHITE, "paper", seg=24, print_="dial")
    for x in (-0.17, 0.17):
        for k in range(4):
            g.at(x + (k - 1.5) * 0.026, 0.405, 0.17, rx=90).lathe(
                [(0.0085, 0), (0.008, 0.004), (0.0001, 0.0045)],
                STEEL if k else "2b7fd0",
                "chrome" if k else "screen",
                seg=12,
            )
    rng = np.random.default_rng(1)
    for x in np.arange(-0.29, 0.3, 0.083):
        for z in (-0.13, -0.04, 0.05):
            if rng.random() < 0.86:
                g.at(x, 0.47, z).lathe(
                    wall([(0.0001, 0), (0.036, 0), (0.033, 0.02), (0.02, 0.048)], 0.0024)[:7],
                    WHITE,
                    "glaze",
                    seg=16,
                    bend=80,
                )
    return g.at()


def grinder():
    """A burr grinder with a hopper of beans."""
    g = Good("grinder")
    g.box(0.17, 0.03, 0.24, INK, "enamel", r=0.01, seg=2)
    g.at(0, 0.03, -0.03).box(0.15, 0.27, 0.15, "ffffff", "enamel", r=0.03, seg=4, dye=True)
    g.at(0, 0.3, -0.03).lathe(
        [(0.055, 0), (0.06, 0.004), (0.06, 0.02), (0.05, 0.026)], INK, "plastic", seg=32
    )
    cone = [(0.045, 0.026), (0.05, 0.04), (0.084, 0.085), (0.086, 0.1)]
    g.lathe(
        [(x * 0.97, y) for x, y in cone] + [(0.05, 0.118), (0.0001, 0.124)],
        "4a2a17",
        "grain",
        seg=30,
        value=0.009,
        bend=80,
    )
    g.lathe(
        [*cone, (0.088, 0.19), (0.086, 0.192)], "dfe6e6", "glaze", seg=32, glass=True, value=0.06
    )
    g.lathe(
        [(0.0001, 0.198), (0.082, 0.198), (0.09, 0.194), (0.09, 0.188)],
        INK,
        "plastic",
        seg=32,
        flip=True,
    )
    g.at(0, 0.2, 0.045).box(0.05, 0.05, 0.05, INK, "plastic", r=0.008, seg=2)
    g.at(0, 0.17, 0.07).lathe([(0.012, 0), (0.024, 0.03)], STEEL, "chrome", seg=20)
    for s in (-1, 1):
        g.at().tube(
            [(s * 0.02, 0.125, 0.02), (s * 0.028, 0.125, 0.09)], 0.005, STEEL, "chrome", sides=8
        )
    g.at(0.076, 0.12, -0.03, rz=-90).lathe(
        [(0.016, 0), (0.016, 0.01), (0.0001, 0.011)], STEEL, "chrome", seg=18
    )
    return g.at()


def radio():
    """The shopkeeper's transistor radio, still tuned to Radio Nepal's hours."""
    g = Good("radio")
    g.box(0.26, 0.15, 0.07, "ffffff", "plastic", r=0.012, seg=3, dye=True)
    g.at(0, 0.006, 0.034).box(0.246, 0.138, 0.004, "2a2622", "plastic", r=0.0015)
    for k in range(17):
        g.at(-0.05, 0.016 + 0.0068 * k, 0.038).box(0.12, 0.0036, 0.0045, "b9b4a8", "steel", r=0.001)
    g.at(0.066, 0.086, 0.038).box(0.098, 0.036, 0.003, "f0e6c2", "paper", r=0.0008)
    for k in range(13):
        g.at(0.025 + 0.0068 * k, 0.1, 0.0397).box(
            0.0007, 0.014 if k % 3 == 0 else 0.008, 0.0006, "2a2622", "paper", r=0.0001
        )
    g.at(0.058, 0.088, 0.0402).box(0.0014, 0.032, 0.0008, "c4281f", "plastic", r=0.0002)
    for x, r in ((0.045, 0.017), (0.09, 0.0215)):
        g.at(x, 0.047, 0.037, rx=90).lathe(
            [(r, 0), (r, 0.01), (r * 0.9, 0.0125), (0.0001, 0.012)],
            STEEL,
            "chrome",
            seg=40,
            wide=lambda a, _y: 1 + 0.02 * np.sign(np.sin(a * 20)),
        )
        g.box(
            0.0014,
            0.0006,
            r * 0.8,
            INK,
            "plastic",
            r=0.0001,
            skew=lambda p, r=r: p + [0, 0.0122, r * 0.45],
        )
    g.at().tube(
        curve([(-0.11, 0.148, 0), (-0.105, 0.178, 0), (0.105, 0.178, 0), (0.11, 0.148, 0)], 18),
        0.0055,
        "2a2622",
        "leather",
        sides=8,
        flat=1.6,
    )
    g.tube([(0.115, 0.146, -0.028), (0.19, 0.4, -0.05)], [0.0026, 0.0014], STEEL, "chrome", sides=7)
    g.at(0.19, 0.398, -0.05).ball(0.003, 0.003, 0.003, STEEL, "chrome", sides=7, rings=5)
    return g.at()


def coffee_bag():
    """A quarter-kilo gusseted bag with a valve and a tin tie."""
    g = Good("coffee_bag")
    w, h, d = 0.085, 0.19, 0.062

    def slab(p):
        t = np.clip((p[:, 1] - 0.13) / 0.06, 0, 1)
        z = (
            p[:, 2]
            * (1 - 0.94 * t**1.1)
            * (1 + 0.12 * np.sin(np.clip(p[:, 1] / 0.14, 0, 1) * np.pi))
        )
        x = p[:, 0] * (1 - 0.22 * (np.abs(p[:, 2]) < d * 0.2) * smooth(0.1, 0.17, p[:, 1]) * 0.4)
        crush = 0.0022 * noise(p, 55, 4) + 0.001 * noise(p, 130, 6)
        return np.stack([x + crush * 0.4, p[:, 1], z + crush * np.sign(p[:, 2])], 1)

    g.box(
        w,
        h,
        d,
        WHITE,
        "film",
        r=0.003,
        seg=1,
        crisp=9,
        skew=slab,
        prints=dict(
            front="coffee",
            back="coffee",
            left=("coffee", (0, 0, 0.12, 1)),
            right=("coffee", (0.88, 0, 1, 1)),
        ),
    )
    g.at(0, h - 0.012, 0.005).box(w + 0.02, 0.006, 0.003, "e8c65a", "steel", r=0.0008)
    g.at(0, 0.155, 0.021, rx=65).lathe(
        [(0.0001, 0.001), (0.0065, 0.001), (0.007, 0)], "e9e6dc", "plastic", seg=14, flip=True
    )
    return g.at()


def cooker():
    """A pressure cooker with its weight and black handles."""
    g = Good("cooker")
    g.lathe(
        [
            (0.0001, 0.001),
            (0.095, 0),
            (0.104, 0.006),
            (0.106, 0.02),
            (0.106, 0.12),
            (0.11, 0.124),
            (0.11, 0.133),
            (0.1, 0.139),
            (0.05, 0.151),
            (0.016, 0.154),
        ],
        STEEL,
        "steel",
        seg=44,
    )
    g.lathe(
        [
            (0.016, 0.153),
            (0.016, 0.158),
            (0.007, 0.16),
            (0.007, 0.168),
            (0.0125, 0.169),
            (0.013, 0.187),
            (0.009, 0.191),
            (0.0001, 0.191),
        ],
        STEEL,
        "chrome",
        seg=20,
    )
    g.at(0.045, 0.151, 0.02).lathe(
        [(0.006, -0.002), (0.006, 0.006), (0.0001, 0.007)], "b3201a", "rubber", seg=12
    ).at()
    g.tube(
        [(0.1, 0.112, 0), (0.13, 0.116, 0), (0.24, 0.121, 0), (0.258, 0.12, 0)],
        [0.012, 0.0145, 0.0155, 0.009],
        INK,
        "plastic",
        sides=12,
        flat=0.75,
    )
    g.tube(
        [(0.085, 0.146, 0), (0.13, 0.143, 0), (0.24, 0.142, 0), (0.256, 0.139, 0)],
        [0.011, 0.013, 0.013, 0.008],
        INK,
        "plastic",
        sides=12,
        flat=0.7,
    )
    g.tube(
        [(-0.1, 0.11, 0), (-0.12, 0.114, 0), (-0.142, 0.112, 0)],
        [0.012, 0.015, 0.009],
        INK,
        "plastic",
        sides=12,
        flat=1.5,
    )
    return g


def wok():
    """An iron karahi with its ring handles."""
    g = Good("wok")
    iron = lambda p, n, uv: rgb("4a4643") * (0.8 + 0.4 * noise(p, 30, 2)[:, None] ** 2)
    prof = [(0.0001, 0)] + [
        (0.17 * np.sin(t), 0.115 * (1 - np.cos(t)) / (1 - np.cos(1.35)))
        for t in np.linspace(0.2, 1.35, 11)
    ]
    g.lathe(wall(prof, 0.004), iron, "steel", seg=44, bend=80)
    for s in (-1, 1):
        g.tube(
            curve(
                [
                    (s * 0.162, 0.098, -0.035),
                    (s * 0.198, 0.108, -0.03),
                    (s * 0.206, 0.11, 0),
                    (s * 0.198, 0.108, 0.03),
                    (s * 0.162, 0.098, 0.035),
                ],
                16,
            ),
            0.0052,
            iron,
            "steel",
            sides=8,
        )
    return g


# Sweets and bakes ---------------------------------------------------------------------------


def heap(name, piece, spots, w=0.3, d=0.22, colour=STEEL):
    """A tray of one kind of sweet, laid by hand."""

    def make():
        g = Good(name, reach=0.06)
        inside(g, w, d, 0.022, colour, "steel")
        rng = np.random.default_rng(len(name))
        kinds = [piece(rng) for _ in range(4)]
        for x, y, z in spots(rng):
            g.copy(
                kinds[rng.integers(4)],
                x + rng.normal(0, 0.0012),
                0.0028 + y,
                z + rng.normal(0, 0.0012),
                ry=rng.uniform(-9, 9),
            )
        return g

    return make


def tiers(nx, nz, px, pz, py, levels=2):
    def spots(_rng):
        for k in range(levels):
            for i in range(nx - k):
                for j in range(nz - k):
                    yield (i - (nx - k - 1) / 2) * px, py * k, (j - (nz - k - 1) / 2) * pz

    return spots


def laddu(rng):
    g = Good("l")
    s = int(rng.integers(99))
    crumb = lambda p, n, uv: rgb("e39a1c") * (0.78 + 0.35 * noise(p, 260, s)[:, None])
    g.ball(
        0.0205,
        0.0195,
        0.0205,
        crumb,
        "food",
        sides=10,
        rings=7,
        lumps=0.075,
        scale=5,
        seed=s,
        value=0.35,
    )
    g.at(0, 0.0375, 0, ry=rng.uniform(0, 180)).ball(
        0.005, 0.0016, 0.0024, "7fa045", "food", sides=6, rings=3, value=0.3
    )
    return g


def barfi(rng):
    g = Good("b")
    s = int(rng.integers(99))
    rough = lambda p: (
        p + 0.0007 * np.stack([noise(p, 160, s), noise(p, 170, s + 1), noise(p, 180, s + 2)], 1)
    )
    g.box(0.036, 0.0165, 0.036, "eddcb6", "food", r=0.0025, seg=1, crisp=1, skew=rough, value=0.45)
    # A leaf of beaten silver on top.
    g.at(0, 0.0168, 0).sheet(
        lambda u, v: (
            (u - 0.5) * 0.03,
            0.0004 * noise(np.stack([u * 9, v * 9, 0 * u], 2), 1, s),
            (0.5 - v) * 0.03,
        ),
        2,
        2,
        "dfe3e6",
        "plastic",
        value=0.2,
    )
    g.at(0.002, 0.0168, 0.001, ry=rng.uniform(0, 180)).ball(
        0.0052, 0.0017, 0.0026, "7fa045", "food", sides=6, rings=3, value=0.3
    )
    return g


def jalebi(rng):
    g = Good("j")
    a = np.linspace(0, 5.2 * np.pi, 46)
    r = 0.006 + 0.0017 * a + 0.0012 * np.sin(3 * a)
    p = np.stack([np.sin(a) * r, 0.0056 + 0.0022 * np.sin(2.3 * a), np.cos(a) * r], 1)
    g.tube(
        p,
        0.0046,
        lambda q, n, uv: rgb("e4730d") * (0.85 + 0.25 * noise(q, 120, 1)[:, None]),
        "food",
        sides=5,
        value=0.98,
    )
    return g


def peda(rng):
    g = Good("p")
    g.lathe(
        [
            (0.0001, 0),
            (0.0165, 0.0),
            (0.0195, 0.004),
            (0.0185, 0.0095),
            (0.014, 0.0125),
            (0.0075, 0.0105),
            (0.0001, 0.0095),
        ],
        lambda p, n, uv: rgb("c98f4a") * (0.86 + 0.22 * noise(p, 150, 3)[:, None]),
        "food",
        seg=13,
        bend=80,
        value=0.35,
    )
    g.at(0, 0.0095, 0).ball(0.0036, 0.0016, 0.0036, "7fa045", "food", sides=6, rings=3, value=0.3)
    return g


def rasgulla(rng):
    g = Good("r")
    s = int(rng.integers(99))
    g.ball(
        0.018, 0.0168, 0.018, "8a3f14", "food", sides=12, rings=8, lumps=0.03, seed=s, value=0.98
    )
    return g


def samosa(rng):
    g = Good("s")
    s = int(rng.integers(99))

    def at(a, t):
        k = np.interp(t, [0, 0.1, 0.45, 0.8, 1], [0.75, 1, 0.78, 0.34, 0.05])
        three = 1 / np.maximum(np.cos((a + np.pi / 3) % (2 * np.pi / 3) - np.pi / 3), 0.62)
        q = np.stack([np.sin(a), t * 2, np.cos(a)], 2)
        r = 0.024 * k * three * (1 + 0.05 * noise(q, 3, s))
        return np.sin(a) * r, 0.052 * t, np.cos(a) * r

    g.form(
        at,
        18,
        7,
        lambda p, n, uv: rgb("c98436") * (0.8 + 0.35 * noise(p, 95, s)[:, None]),
        "food",
        value=0.5,
    )
    return g


def sweet_box():
    """A tied cardboard sweet box."""
    g = Good("sweet_box")
    g.box(0.2, 0.05, 0.14, "ffffff", "paper", r=0.001, dye=True)
    g.at(0, 0.02, 0).box(
        0.205,
        0.034,
        0.145,
        "ffffff",
        "paper",
        r=0.0012,
        dye=True,
        prints=dict(top=("cloth", (0, 0, 2, 1.4)), front=("cloth", (0, 0, 2, 0.33))),
    )
    g.at(0, 0.0545, 0).box(0.09, 0.0006, 0.05, "f4ead0", "paper", r=0.0002)
    g.at().tube(
        [(0.05, 0.0545, 0.0735), (0.05, 0.0555, 0), (0.05, 0.0545, -0.0735)],
        0.0011,
        "e6b422",
        "cloth",
        sides=5,
    )
    g.tube([(0.05, 0.0545, 0.0732), (0.05, 0.001, 0.0732)], 0.0011, "e6b422", "cloth", sides=5)
    g.tube([(-0.1035, 0.0552, 0.02), (0.1035, 0.0552, 0.02)], 0.0011, "e6b422", "cloth", sides=5)
    for s in (-1, 1):
        g.tube(
            curve(
                [
                    (0.05, 0.056, 0.02),
                    (0.05 + s * 0.014, 0.064, 0.028),
                    (0.05 + s * 0.024, 0.057, 0.034),
                    (0.05, 0.056, 0.02),
                ],
                9,
            ),
            0.0011,
            "e6b422",
            "cloth",
            sides=5,
        )
    return g


def croissant(rng):
    g = Good("c")
    s = int(rng.integers(99))

    def at(a, t):
        u = t * 2 - 1
        ridge = 0.8 + 0.2 * np.abs(np.sin((t * 4.5 + a * 0.12) * np.pi)) ** 0.5
        r = 0.024 * (1 - np.abs(u) ** 1.8) ** 0.75 * ridge + 0.0005
        bend = u * 1.15
        cx, cz = np.sin(bend) * 0.052, -np.cos(bend) * 0.052 + 0.035
        rr = np.cos(a) * r
        return cx + np.sin(bend) * rr, 0.02 + np.sin(a) * r * 0.85, cz - np.cos(bend) * rr

    g.form(
        at,
        16,
        40,
        lambda p, n, uv: (
            rgb("c47a2c")
            * (0.62 + 0.5 * smooth(0.0, 0.04, p[:, 1]) + 0.2 * noise(p, 110, s))[:, None]
        ),
        "food",
        value=0.6,
    )
    return g


def cake(rng):
    """A chocolate layer cake slice."""
    g = Good("k")
    tri = np.array([(-0.03, -0.045), (0.03, -0.045), (0.004, 0.055), (-0.004, 0.055)])
    for k, (c, h, v) in enumerate(
        [
            ("4a2614", 0.017, 0.15),
            ("f1e2c6", 0.006, 0.9),
            ("4a2614", 0.017, 0.15),
            ("f1e2c6", 0.006, 0.9),
            ("4a2614", 0.014, 0.15),
            ("2c130a", 0.006, 0.98),
        ]
    ):
        y = sum([0.017, 0.006, 0.017, 0.006, 0.014, 0.006][:k])
        g.at(0, y + h / 2, 0, rx=90).plate(
            tri * (1.015 if k == 5 else 1), h, c, "food", bevel=0.0012, value=v
        )
    g.at(0, 0.066, -0.03).ball(
        0.008, 0.0085, 0.008, "a3121c", "food", sides=10, rings=7, value=0.98
    )
    return g.at()


GOODS = {
    "bowl_sing": bowl_sing,
    "bowl_plain": bowl_plain,
    "prayer_drum": prayer_drum,
    "butter_lamp": butter_lamp,
    "buddha": buddha,
    "khukuri": khukuri,
    "incense": incense,
    "notebook": notebook,
    "mask_wood": mask_wood,
    "mask_blue": lambda: mask_wood("mask_blue", "1f3f7a", "d9a63c", "f0c848"),
    "mask_white": lambda: mask_wood("mask_white", "e6dcc6", "b5281e", "1a1512"),
    "mask_green": lambda: mask_wood("mask_green", "2f6a44", "d9a63c", "f0e0b0"),
    "flags": flags,
    "tea_glass": tea_glass,
    "tumbler": lambda: tea_glass(False),
    "kettle": kettle,
    "steamer": steamer,
    "momo_plate": momo_plate,
    "thali": thali,
    "cutlery": cutlery,
    "cup": cup,
    "cup_dry": lambda: cup(False),
    "espresso": espresso,
    "grinder": grinder,
    "radio": radio,
    "coffee_bag": coffee_bag,
    "cooker": cooker,
    "wok": wok,
    "sweet_box": sweet_box,
    "nanglo": nanglo,
    "plates": pile(
        "plates",
        [(0.0001, 0.001), (0.13, 0.0), (0.142, 0.003), (0.149, 0.02), (0.153, 0.022)],
        0.0014,
        9,
        0.0075,
        44,
    ),
    "bowls": pile(
        "bowls",
        [(0.0001, 0), (0.03, 0), (0.044, 0.012), (0.052, 0.032), (0.056, 0.05)],
        0.0013,
        7,
        0.0125,
        30,
    ),
    "tumblers": pile(
        "tumblers", [(0.0001, 0), (0.027, 0), (0.029, 0.004), (0.035, 0.09)], 0.0012, 6, 0.017, 26
    ),
    "tray_laddu": heap("tray_laddu", laddu, tiers(6, 5, 0.0425, 0.0405, 0.031, 3)),
    "tray_barfi": heap("tray_barfi", barfi, tiers(7, 5, 0.0385, 0.0385, 0.0175, 2)),
    "tray_jalebi": heap("tray_jalebi", jalebi, tiers(4, 3, 0.064, 0.062, 0.0095, 3)),
    "tray_peda": heap("tray_peda", peda, tiers(6, 5, 0.0425, 0.0405, 0.0125, 2)),
    "tray_rasgulla": heap("tray_rasgulla", rasgulla, tiers(7, 5, 0.0385, 0.0385, 0.026, 2)),
    "tray_samosa": heap("tray_samosa", samosa, tiers(5, 4, 0.052, 0.05, 0.03, 2)),
    "tray_croissant": heap(
        "tray_croissant", croissant, tiers(2, 3, 0.13, 0.07, 0.034, 1), colour="6d4022"
    ),
    "tray_cake": heap(
        "tray_cake", cake, tiers(4, 2, 0.068, 0.108, 0.1, 1), d=0.25, colour="efece4"
    ),
}

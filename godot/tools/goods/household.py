"""What appliance, furniture, toy, jewellery, optical and stationery shops sell, and the things
that fill an office or a counter."""

import numpy as np
from form import Good, block, curve, ellipsoid, noise, skin, smooth, soften, union

INK, STEEL, BRASS, WHITE = "1c1e21", "c9cdcf", "c89a45", "f1efe8"
GOLD = "e0ac3c"


def panel(g, w, h, d, print_, colour="ffffff", stuff="paper", y=0.0, z=0.0, frame=None, rim=0.02):
    """A picture standing up, in a frame if it has one."""
    if frame:
        for s in (-1, 1):
            g.at(s * (w / 2 + rim / 2), y - rim, z).box(
                rim, h + 2 * rim, d + 0.008, frame, "wood", r=0.003
            )
            g.at(0, y + h / 2 + s * (h / 2 + rim / 2) - rim / 2, z).box(
                w, rim, d + 0.008, frame, "wood", r=0.003, value=2
            )
    g.at(0, y, z).box(w, h, d, colour, stuff, r=0.0008, prints=dict(front=print_))
    return g.at()


def poster():
    return panel(Good("poster", hangs=True), 0.45, 0.6, 0.003, "poster", y=-0.6)


def board():
    """A menu, price or rate board."""
    return panel(
        Good("board", hangs=True), 1.0, 0.5, 0.012, "board", y=-0.5, frame="3a2a20", rim=0.022
    )


def pane():
    """A cubic metre of glass, squeezed into window panes and the sides of show cases."""
    g = Good("pane", hangs=True)
    return g.box(1, 1, 1, "dfe8ea", "plastic", r=0.0001, glass=True, value=0.05)


def tile_panel():
    """Half a metre of tiled wall."""
    g = Good("tile_panel", hangs=True)
    return g.at(0, -0.5, 0).box(
        0.5, 0.5, 0.01, "ffffff", "glaze", r=0.0006, prints=dict(front=("tile", (0, 0, 2, 2)))
    )


def thangka():
    """A scroll painting on its brocade, rods at both ends."""
    g = Good("thangka", hangs=True)
    n = 16

    def silk(u, v):
        return (u - 0.5) * (0.52 + 0.03 * (1 - v)), -0.79 + 0.77 * v, 0.004 * np.sin(v * 5 + u * 2)

    g.sheet(
        silk, n, n, "ffffff", "cloth", uv=lambda u, v: np.stack([u, 1 - v], 2), print_="thangka"
    )
    g.sheet(
        lambda u, v: (-silk(u, v)[0], silk(u, v)[1], silk(u, v)[2] - 0.012),
        4,
        6,
        "7a1c2a",
        "cloth",
        metres=(0.5, 0.77),
    )
    for y, r, w in ((-0.02, 0.008, 0.3), (-0.795, 0.012, 0.31)):
        g.tube([(-w, y, 0), (w, y, 0)], r, "4a2a18", "wood", sides=10)
        for s in (-1, 1):
            g.at(s * w, y - r * 1.5, 0).ball(r * 1.4, r * 1.5, r * 1.4, BRASS, "brass", 10, 7).at()
    g.tube(
        curve([(-0.2, -0.015, 0), (0, 0, 0.002), (0.2, -0.015, 0)], 8),
        0.0016,
        "b3261c",
        "cloth",
        sides=5,
    )
    return g


def tv():
    g = Good("tv")
    g.at(0, 0.045, 0).box(0.9, 0.53, 0.045, "17181b", "plastic", r=0.006, seg=2)
    g.at(0, 0.062, 0.0205).box(
        0.876, 0.496, 0.004, "ffffff", "screen", r=0.001, prints=dict(front="tv")
    )
    for s in (-1, 1):
        g.at().tube(
            curve([(s * 0.29, 0.06, 0), (s * 0.31, 0.02, 0.05), (s * 0.33, 0.005, 0.11)], 8),
            0.007,
            "2a2c30",
            "plastic",
            sides=8,
        )
        g.tube(
            curve([(s * 0.29, 0.06, 0), (s * 0.31, 0.02, -0.05), (s * 0.33, 0.005, -0.1)], 8),
            0.007,
            "2a2c30",
            "plastic",
            sides=8,
        )
    return g


def fridge():
    g = Good("fridge", reach=0.25)
    g.at(0, 0.03, 0).box(0.55, 1.42, 0.52, "ffffff", "plastic", r=0.012, seg=2, dye=True)
    for y, h in ((0.035, 0.95), (0.995, 0.45)):
        g.at(0, y, 0.285).box(0.546, h, 0.05, "ffffff", "plastic", r=0.014, seg=3, dye=True)
        g.at(-0.235, y + (h - 0.3 if h > 0.5 else 0.03), 0.325).box(
            0.02, 0.25, 0.024, STEEL, "steel", r=0.006, seg=2
        )
    g.at(0.16, 1.35, 0.311).box(0.09, 0.024, 0.003, STEEL, "chrome", r=0.001)
    g.at(0.1, 0.7, 0.3105).box(
        0.09, 0.11, 0.002, "ffffff", "paper", r=0.0005, prints=dict(front=("gear", (0, 0, 1, 1)))
    )
    for x in (-0.22, 0.22):
        g.at(x, 0, 0.18).lathe([(0.0001, 0), (0.02, 0), (0.02, 0.035)], INK, "rubber", seg=10)
    # Flowers printed on the door, as the shops like them.
    rng = np.random.default_rng(3)
    for _ in range(9):
        x, y, r = rng.uniform(-0.05, 0.2), rng.uniform(0.12, 0.55), rng.uniform(0.018, 0.034)
        for k in range(5):
            a = k * 1.2566 + r * 90
            g.at(x + np.cos(a) * r, y + np.sin(a) * r, 0.3102).ball(
                r * 0.62, r * 0.62, 0.0008, "f3d2dc", "enamel", 9, 4
            )
        g.at(x, y, 0.3106).ball(r * 0.4, r * 0.4, 0.001, GOLD, "enamel", 8, 4)
    return g


def washer():
    g = Good("washer", reach=0.25)
    g.at(0, 0.02, 0).box(0.58, 0.82, 0.55, "e9ebec", "enamel", r=0.014, seg=2)
    g.at(0, 0.7, 0.278).box(0.57, 0.12, 0.01, "d3d7da", "plastic", r=0.004)
    g.at(0.06, 0.725, 0.284).box(0.16, 0.055, 0.004, "15181c", "liquid", r=0.002)
    g.at(0.21, 0.755, 0.28, rx=90).lathe(
        [(0.0001, 0.03), (0.027, 0.03), (0.032, 0.022), (0.034, 0)], STEEL, "chrome", seg=24
    )
    g.at(-0.19, 0.735, 0.284).box(0.15, 0.045, 0.003, "f7f8f8", "plastic", r=0.002)
    ring = g.at(0, 0.38, 0.272, rx=90)
    ring.lathe(
        [(0.225, 0), (0.22, 0.03), (0.2, 0.045), (0.165, 0.04), (0.155, 0.02)],
        STEEL,
        "chrome",
        seg=48,
        bend=60,
    )
    ring.lathe(
        [(0.158, 0.02), (0.14, 0.032), (0.09, 0.05), (0.0001, 0.058)], "10151b", "liquid", seg=36
    )
    g.at(-0.2, 0.35, 0.3).box(0.02, 0.07, 0.018, STEEL, "chrome", r=0.005)
    return g


def fan():
    """A pedestal fan."""
    g = Good("fan", reach=0.15)
    g.lathe(
        [(0.0001, 0), (0.19, 0), (0.195, 0.01), (0.18, 0.024), (0.05, 0.04), (0.022, 0.06)],
        "ffffff",
        "plastic",
        seg=36,
        dye=True,
    )
    g.lathe([(0.013, 0.05), (0.013, 0.95)], STEEL, "chrome", seg=12)
    g.lathe([(0.022, 0.45), (0.022, 0.53)], "ffffff", "plastic", seg=14, dye=True)
    g.at(0, 0.93, 0.0).box(0.1, 0.07, 0.08, "ffffff", "plastic", r=0.02, seg=3, dye=True)
    c = 1.1
    g.at(0, c, -0.07, rx=90).lathe(
        [(0.0001, -0.09), (0.05, -0.085), (0.062, -0.04), (0.06, 0.03)],
        "ffffff",
        "plastic",
        seg=22,
        dye=True,
    )
    for k in range(3):
        a0 = k * 2.0944

        def blade(u, v, a0=a0):
            r = 0.035 + 0.155 * v
            a = a0 + (u - 0.5) * (1.35 - 0.25 * v) + 0.35 * v
            return np.sin(a) * r, c + np.cos(a) * r, 0.015 + (u - 0.5) * 0.05

        g.at().sheet(blade, 8, 8, "9fc0cc", "plastic", both=True)
    a = np.linspace(0, 2 * np.pi, 33)
    for r, z in ((0.21, 0.0), (0.215, 0.02), (0.12, 0.066), (0.19, 0.045)):
        g.tube(
            np.stack([np.sin(a) * r, c + np.cos(a) * r, 0 * a + z], 1),
            0.0024,
            STEEL,
            "chrome",
            sides=5,
            caps=False,
        )
    for k in range(28):
        b = k * 2 * np.pi / 28
        ray = np.array(
            [
                [0.035, 0.074],
                [0.12, 0.066],
                [0.19, 0.045],
                [0.215, 0.015],
                [0.19, -0.045],
                [0.05, -0.062],
            ]
        )
        g.tube(
            np.c_[np.sin(b) * ray[:, 0], c + np.cos(b) * ray[:, 0], ray[:, 1]],
            0.0012,
            STEEL,
            "chrome",
            sides=4,
            caps=False,
        )
    g.at(0, c, 0.07, rx=90).lathe(
        [(0.0001, 0.012), (0.03, 0.01), (0.036, 0)], "ffffff", "plastic", seg=18, dye=True
    )
    return g


def rice_cooker():
    g = Good("rice_cooker")
    body = soften(
        [(0.0001, 0.0), (0.105, 0.0), (0.12, 0.012), (0.13, 0.08), (0.13, 0.15), (0.126, 0.16)], 1
    )
    g.lathe(body, "ffffff", "enamel", seg=40, dye=True)
    g.lathe([(0.134, 0.158), (0.136, 0.165), (0.12, 0.17)], STEEL, "chrome", seg=40, bend=80)
    g.lathe(
        soften([(0.122, 0.168), (0.1, 0.188), (0.04, 0.203), (0.0001, 0.205)], 1),
        "dfe6e8",
        "steel",
        seg=36,
    )
    g.lathe(
        [(0.012, 0.203), (0.01, 0.215), (0.022, 0.222), (0.02, 0.234), (0.0001, 0.237)],
        INK,
        "plastic",
        seg=18,
    )
    for s in (-1, 1):
        g.at().tube(
            curve(
                [
                    (s * 0.126, 0.13, -0.035),
                    (s * 0.165, 0.135, -0.025),
                    (s * 0.165, 0.135, 0.025),
                    (s * 0.126, 0.13, 0.035),
                ],
                12,
            ),
            0.008,
            INK,
            "plastic",
            sides=8,
        )
    g.at(0, 0.03, 0.124, rx=-4).box(0.07, 0.055, 0.014, "26282c", "plastic", r=0.005)
    g.at(0, 0.042, 0.133, rx=-4).box(0.022, 0.012, 0.006, "d0302a", "plastic", r=0.002)
    return g


def blender():
    g = Good("blender")
    g.lathe(
        soften(
            [(0.0001, 0.0), (0.09, 0.0), (0.092, 0.02), (0.075, 0.1), (0.055, 0.118), (0.05, 0.12)],
            1,
        ),
        "ffffff",
        "plastic",
        seg=32,
        dye=True,
    )
    g.at(0, 0.045, 0.078, rx=70).lathe(
        [(0.0001, 0.02), (0.018, 0.018), (0.02, 0)], STEEL, "chrome", seg=16
    )
    g.at().lathe(
        [(0.046, 0.12), (0.046, 0.14), (0.06, 0.2), (0.064, 0.29), (0.066, 0.3)],
        STEEL,
        "steel",
        seg=36,
    )
    g.lathe(
        [
            (0.068, 0.296),
            (0.068, 0.306),
            (0.05, 0.325),
            (0.02, 0.33),
            (0.02, 0.345),
            (0.0001, 0.347),
        ],
        INK,
        "plastic",
        seg=30,
    )
    g.tube(
        curve([(0.058, 0.285, 0), (0.1, 0.28, 0), (0.1, 0.18, 0), (0.055, 0.165, 0)], 14),
        0.009,
        INK,
        "plastic",
        sides=8,
    )
    return g


def speaker():
    """A hi-fi tower with two cones."""
    g = Good("speaker", reach=0.15)
    g.box(0.24, 0.72, 0.26, "2b1d14", "wood", r=0.006)
    g.at(0, 0.02, 0.131).box(0.222, 0.68, 0.006, "15161a", "plastic", r=0.002)
    for y, r in ((0.17, 0.085), (0.385, 0.085), (0.57, 0.042)):
        o = g.at(0, y, 0.133, rx=90)
        o.lathe([(r * 1.12, 0), (r * 1.1, 0.006), (r, 0.007)], STEEL, "chrome", seg=30, bend=80)
        o.lathe(
            [
                (r, 0.005),
                (r * 0.9, 0.012),
                (r * 0.8, 0.006),
                (r * 0.36, -0.002),
                (r * 0.34, 0.004),
                (0.0001, 0.012),
            ],
            "2a2c31",
            "rubber",
            seg=30,
            bend=80,
        )
    return g


def laptop():
    g = Good("laptop")
    g.box(0.33, 0.016, 0.225, "b9bec2", "steel", r=0.004, seg=2)
    for r in range(4):
        for k in range(12):
            g.at((k - 5.5) * 0.0235, 0.0155, -0.055 + r * 0.021).box(
                0.02, 0.002, 0.0175, "1d1f22", "plastic", r=0.0007
            )
    g.at(0, 0.0155, 0.07).box(0.1, 0.0012, 0.06, "a5aaae", "steel", r=0.0005)
    g.at(0, 0.013, -0.112, rx=-14).box(0.33, 0.215, 0.007, "b9bec2", "steel", r=0.003, seg=2)
    g.at(0, 0.024, -0.1105, rx=-14).box(
        0.306, 0.186, 0.002, "ffffff", "screen", r=0.0005, prints=dict(front="tv")
    )
    return g


def computer():
    """A monitor, its keyboard and mouse as they stand on a desk."""
    g = Good("computer")
    g.at(0, 0.11, -0.08).box(0.5, 0.31, 0.03, "17181b", "plastic", r=0.006, seg=2)
    g.at(0, 0.125, -0.0645).box(
        0.48, 0.28, 0.003, "ffffff", "screen", r=0.0005, prints=dict(front="tv")
    )
    g.at(0, 0, -0.1).box(0.2, 0.012, 0.16, "1f2125", "plastic", r=0.004)
    g.at(0, 0.0, -0.115).box(0.045, 0.16, 0.02, "1f2125", "plastic", r=0.004)
    g.at(0, 0, 0.13, rx=3).box(0.43, 0.017, 0.14, "24262a", "plastic", r=0.004)
    for r in range(5):
        for k in range(17):
            g.at((k - 8) * 0.0242, 0.0165, 0.082 + r * 0.0245, rx=3).box(
                0.0208, 0.005, 0.021, "34373c", "plastic", r=0.0012
            )
    g.at(0.28, 0, 0.14).ball(0.03, 0.018, 0.052, "24262a", "plastic", 14, 9)
    return g


def tower_pc():
    g = Good("tower_pc")
    g.box(0.18, 0.4, 0.4, "1f2125", "plastic", r=0.005)
    g.at(0, 0.02, 0.2).box(0.172, 0.36, 0.01, "2b2e33", "plastic", r=0.004)
    g.at(0, 0.32, 0.206).box(0.15, 0.035, 0.004, "15161a", "plastic", r=0.001)
    g.at(0, 0.26, 0.204, rx=90).lathe(
        [(0.0001, 0.008), (0.012, 0.007), (0.014, 0)], "4f9fd0", "screen", seg=14
    )
    for k in range(10):
        g.at(0, 0.045 + k * 0.014, 0.205).box(0.11, 0.006, 0.002, INK, "plastic", r=0.0008)
    return g


def printer():
    """An office copier with its paper trays."""
    g = Good("printer", reach=0.2)
    g.box(0.58, 0.66, 0.56, "dfe1e0", "plastic", r=0.012, seg=2)
    for k in range(3):
        g.at(0, 0.05 + k * 0.17, 0.281).box(0.54, 0.155, 0.012, "eceded", "plastic", r=0.004)
        g.at(0, 0.13 + k * 0.17, 0.288).box(0.16, 0.02, 0.008, "6a7076", "plastic", r=0.003)
    g.at(0, 0.66, -0.01).box(0.5, 0.11, 0.42, "3a3e44", "plastic", r=0.008)
    g.at(0, 0.7, 0.06).box(0.31, 0.012, 0.36, "ffffff", "paper", r=0.001)
    g.at(0, 0.77, -0.01).box(0.6, 0.13, 0.56, "dfe1e0", "plastic", r=0.012, seg=2)
    g.at(0, 0.9, -0.03).box(0.58, 0.075, 0.5, "3a3e44", "plastic", r=0.016, seg=2)
    g.at(0.12, 0.86, 0.27, rx=-60).box(0.3, 0.016, 0.12, "2a2d32", "plastic", r=0.004)
    g.at(0.07, 0.874, 0.277, rx=-60).box(0.13, 0.004, 0.08, "4f8fd0", "screen", r=0.001)
    for k in range(8):
        g.at(0.17 + (k % 4) * 0.022, 0.873 - (k // 4) * 0.012, 0.268 + (k // 4) * 0.02, rx=-60).box(
            0.014, 0.005, 0.012, "3fa05a" if k == 7 else "d3d6d8", "plastic", r=0.001
        )
    return g


def camera():
    g = Good("camera")
    g.box(0.135, 0.085, 0.055, "1a1b1e", "leather", r=0.01, seg=2)
    g.at(0, 0.08, 0).box(0.055, 0.032, 0.05, "1a1b1e", "plastic", r=0.008, seg=2)
    g.at(0, 0.082, 0.026).box(0.12, 0.004, 0.003, STEEL, "steel")
    g.at(0, 0.046, 0.026, rx=90).lathe(
        [
            (0.036, 0),
            (0.036, 0.025),
            (0.038, 0.027),
            (0.038, 0.05),
            (0.036, 0.056),
            (0.031, 0.056),
            (0.029, 0.046),
        ],
        "202226",
        "plastic",
        seg=30,
        bend=60,
    )
    g.lathe([(0.03, 0.046), (0.02, 0.051), (0.0001, 0.053)], "1c2350", "liquid", seg=24)
    g.at(0.048, 0.085, 0.004).lathe(
        [(0.0001, 0.012), (0.009, 0.011), (0.01, 0)], STEEL, "steel", seg=14
    )
    g.at(-0.045, 0.085, 0).lathe(
        [(0.0001, 0.009), (0.013, 0.008), (0.014, 0)], "2a2c30", "plastic", seg=16
    )
    g.at().tube(
        curve(
            [
                (-0.068, 0.07, 0),
                (-0.11, 0.05, 0.05),
                (-0.06, 0.004, 0.13),
                (0.06, 0.004, 0.13),
                (0.11, 0.05, 0.05),
                (0.068, 0.07, 0),
            ],
            26,
        ),
        0.006,
        "8a1f1c",
        "nylon",
        sides=6,
        flat=0.3,
    )
    return g


def lens():
    g = Good("lens")
    g.lathe(
        [
            (0.032, 0),
            (0.034, 0.004),
            (0.034, 0.03),
            (0.037, 0.033),
            (0.037, 0.062),
            (0.035, 0.065),
            (0.035, 0.085),
            (0.04, 0.09),
            (0.04, 0.108),
            (0.036, 0.11),
            (0.034, 0.1),
        ],
        "1c1d20",
        "plastic",
        seg=30,
        bend=50,
    )
    g.lathe([(0.035, 0.1), (0.02, 0.106), (0.0001, 0.108)], "2a1f55", "liquid", seg=24)
    g.lathe([(0.0379, 0.04), (0.0379, 0.043)], "d0302a", "plastic", seg=30)
    return g


def clock():
    g = Good("clock", hangs=True)
    o = g.at(0, -0.15, 0, rx=90)
    o.lathe(
        [(0.15, 0), (0.152, 0.02), (0.146, 0.034), (0.136, 0.03), (0.134, 0.012)],
        "ffffff",
        "plastic",
        seg=80,
        dye=True,
        bend=50,
    )
    g.at(0, -0.15, 0.01).sheet(
        lambda u, v: ((u - 0.5) * 0.27, (v - 0.5) * 0.27, 0.002 + 0 * u),
        1,
        1,
        "ffffff",
        "paper",
        uv=lambda u, v: np.stack([u, 1 - v], 2),
        print_="dial",
    )
    # The square dial's corners go under the rim.
    a = np.linspace(0, 2 * np.pi, 81)
    q = g.parts.pop()
    p = np.stack(
        [np.stack([np.sin(a) * r, np.cos(a) * r, 0 * a + 0.0025], 1) for r in (0.136, 0.0001)]
    )
    uv = np.stack([p[..., 0] / 0.272 + 0.5, 0.5 - p[..., 1] / 0.272], 2)
    g.at(0, -0.15, 0.01).grid(p, "ffffff", "paper", uv=uv, wrap=True, flip=True, print_="dial")
    _ = q
    return g


def watch():
    """A wristwatch on its cushion."""
    g = Good("watch")
    g.at(0, 0, 0).box(0.05, 0.05, 0.046, "ece6da", "cloth", r=0.016, seg=3)
    t = np.linspace(-2.5, 2.5, 22)
    for s, r in ((0, 0.0292),):
        p = np.stack(
            [
                np.stack([0 * t + e, 0.028 + np.cos(t) * r * 0.95 + 0.002, np.sin(t) * r + 0.0], 1)
                for e in (0.0095, -0.0095)
            ],
            1,
        )
        g.at(0, 0, s, rx=38).grid(p, "ffffff", "leather", dye=True, both=True)
    face = g.at(0, 0.028, 0, rx=38).at(0, 0.0515, 0.0195, rx=38)
    face.lathe(
        [(0.0001, 0), (0.018, 0), (0.0195, 0.003), (0.0185, 0.0075), (0.016, 0.0078)],
        STEEL,
        "chrome",
        seg=28,
        bend=60,
    )
    face.disc(0.0165, 0.0076, "ffffff", "paper", seg=24, print_="dial")
    return g


def glasses():
    """Spectacles, folded open towards the shopper."""
    g = Good("glasses")
    a = np.linspace(0, 2 * np.pi, 25)
    for s in (-1, 1):
        k = 1 / (np.abs(np.sin(a)) ** 3 + np.abs(np.cos(a)) ** 3) ** (1 / 3)
        ring = np.stack(
            [
                s * 0.034 + np.sin(a) * k * 0.0245,
                0.021 + np.cos(a) * k * 0.0185,
                0.06 - 0.0 * a - 0.12 * (np.sin(a) * 0.0245 * s + 0.034) ** 1.0 * 0.5,
            ],
            1,
        )
        g.tube(ring, 0.0021, "ffffff", "plastic", sides=7, caps=False, dye=True)
        g.grid(
            np.stack([ring, np.broadcast_to(ring.mean(0) + [0, 0, 0.001], ring.shape)]),
            "dfe8ec",
            "plastic",
            wrap=True,
            flip=True,
            glass=True,
            value=0.12,
        )
        g.tube(
            curve(
                [
                    (s * 0.0585, 0.03, 0.054),
                    (s * 0.066, 0.031, 0.045),
                    (s * 0.067, 0.029, -0.035),
                    (s * 0.064, 0.012, -0.075),
                ],
                16,
            ),
            0.0019,
            "ffffff",
            "plastic",
            sides=7,
            dye=True,
        )
    g.tube(
        curve([(-0.0105, 0.024, 0.058), (0, 0.028, 0.06), (0.0105, 0.024, 0.058)], 8),
        0.002,
        "ffffff",
        "plastic",
        sides=7,
        dye=True,
    )
    return g


def bust():
    """Gold necklaces on a velvet bust."""
    g = Good("bust")

    def body(p):
        chest = ellipsoid(p, (0, 0.05, -0.012), (0.08, 0.1, 0.036))
        shoulders = ellipsoid(p, (0, 0.125, -0.018), (0.104, 0.034, 0.03))
        neck = ellipsoid(p, (0, 0.18, -0.02), (0.033, 0.08, 0.029))
        return np.maximum(
            union(union(chest, shoulders, 0.03), neck, 0.035),
            np.maximum(-p[..., 1], p[..., 1] - 0.215),
        )

    g.sculpt(
        body,
        (-0.12, -0.01, -0.07),
        (0.12, 0.225, 0.05),
        0.005,
        "ffffff",
        "cloth",
        faces=1000,
        dye=True,
    )
    # A close chain, a string of beads and a long one with its pendant.
    for w, low, n, r in (
        (0.036, 0.142, 26, 0.003),
        (0.047, 0.103, 34, 0.0042),
        (0.056, 0.058, 40, 0.0036),
    ):
        t = np.linspace(-1, 1, n)
        q = np.stack(
            [w * np.sin(t * 1.4), 0.178 - (0.178 - low) * np.cos(t * 1.4) ** 0.8, 0 * t + 0.06], 1
        )
        q = skin(lambda p: body(p) * 0.3, q, (0, 0, -1), 160)
        q[:, 2] = np.maximum(q[:, 2], -0.02)
        for i, c in enumerate(q):
            g.at(*(c + [0, -r, r * 0.6])).ball(r, r, r * 0.8, GOLD, "brass", 6, 4, value=0)
            if 0.08 < low < 0.12 and abs(t[i]) < 0.7:
                drop = 1 - 0.5 * abs(t[i])
                g.at(*(c + [0, -r * 2 - 0.006 * drop, r * 0.8])).ball(
                    0.0032,
                    0.0075 * drop,
                    0.0026,
                    "b3202c" if i % 2 else GOLD,
                    "liquid" if i % 2 else "brass",
                    6,
                    5,
                )
        if low < 0.08:
            c = q[n // 2] + [0, -0.018, 0.004]
            g.at(*c).ball(0.015, 0.017, 0.004, GOLD, "brass", 14, 8)
            g.at(*(c + [0, 0, 0.004])).ball(0.007, 0.008, 0.003, "b3202c", "liquid", 10, 6)
    return g


def bangles():
    """Glass bangles, stacked on a roll."""
    g = Good("bangles")
    rng = np.random.default_rng(2)
    a = np.linspace(0, 2 * np.pi, 17)
    g.at(0, 0.034, 0, rz=90).lathe(
        [(0.0001, -0.1), (0.026, -0.1), (0.026, 0.1), (0.0001, 0.1)], "3a1a20", "cloth", seg=18
    )
    x = -0.092
    k = 0
    while x < 0.092:
        gold = k % 6 == 5
        r = 0.0028 if gold else 0.0019
        x += r
        ring = np.stack(
            [0 * a + x, 0.034 + np.cos(a) * 0.032 + rng.uniform(-0.002, 0), np.sin(a) * 0.032], 1
        )
        g.at().tube(
            ring,
            r,
            GOLD if gold else "ffffff",
            "brass" if gold else "glaze",
            sides=4,
            caps=False,
            dye=not gold,
        )
        x += r
        k += 1
    return g


def rings():
    """A tray of rings in velvet slots."""
    g = Good("rings")
    g.box(0.2, 0.022, 0.13, "5a1220", "cloth", r=0.004)
    a = np.linspace(-0.3, np.pi + 0.3, 11)
    for r in range(4):
        for k in range(7):
            x, z = (k - 3) * 0.026, (r - 1.5) * 0.029
            g.at().tube(
                np.stack([x + np.cos(a) * 0.0085, 0.024 + np.sin(a) * 0.0095, 0 * a + z], 1),
                0.0013,
                GOLD if (k + r) % 3 else "dfe3e6",
                "brass" if (k + r) % 3 else "chrome",
                sides=5,
            )
            g.at(x, 0.0325, z).ball(
                0.0032,
                0.0028,
                0.0032,
                ["e8f2f8", "c81f3a", "1f7a4a", "2a4ac0"][(k * 3 + r) % 4],
                "liquid",
                7,
                5,
            )
    return g


def cosmetics():
    """Lipsticks in a clear stand."""
    g = Good("cosmetics")
    g.box(0.18, 0.03, 0.09, "eceef0", "plastic", r=0.004)
    hues = ["b3202c", "d0485a", "8a1f3a", "e07a6a", "c02a6a", "7a2a22"]
    for r in range(3):
        for k in range(6):
            c = hues[(k + r) % 6]
            o = g.at((k - 2.5) * 0.028, 0.03 + r * 0.002, (r - 1) * -0.027)
            o.lathe(
                [(0.0085, 0), (0.0085, 0.03), (0.0068, 0.0305), (0.0068, 0.042)],
                INK if r % 2 else GOLD,
                "plastic" if r % 2 else "brass",
                seg=12,
            )
            o.lathe(
                [(0.0058, 0.042), (0.0058, 0.054), (0.004, 0.06), (0.0001, 0.061)],
                c,
                "plastic",
                seg=10,
            )
    return g


def polish():
    """Six bottles of nail polish in a row."""
    g = Good("polish")
    for k, c in enumerate(["b3202c", "e06a8a", "7a2a6a", "e8a02c", "2f7a8a", "f0d8d0"]):
        o = g.at((k - 2.5) * 0.03, 0, 0)
        o.box(0.025, 0.034, 0.02, c, "liquid", r=0.004, seg=2)
        o.lathe([(0.007, 0.033), (0.0065, 0.066), (0.0001, 0.067)], INK, "plastic", seg=10)
    return g


def mirror():
    """A salon mirror with bulbs round it. Its glass shows the pale room."""
    g = Good("mirror", hangs=True)
    g.at(0, -0.9, 0).box(0.66, 0.9, 0.03, "ffffff", "wood", r=0.006, dye=True)
    g.at(0, -0.85, 0.013).box(0.56, 0.8, 0.006, "c5d2d4", "chrome", r=0.001)
    for s in (-1, 1):
        for k in range(5):
            g.at(s * 0.305, -0.81 + k * 0.18, 0.018).ball(
                0.016, 0.016, 0.018, "fff2d0", "screen", 12, 8
            )
    return g


def bear():
    g = Good("bear")

    def body(p):
        d = ellipsoid(p, (0, 0.11, 0), (0.075, 0.085, 0.065))
        d = union(d, ellipsoid(p, (0, 0.23, 0.005), (0.07, 0.063, 0.06)), 0.012)
        d = union(d, ellipsoid(p, (0, 0.215, 0.058), (0.028, 0.022, 0.022)), 0.008)
        for s in (-1, 1):
            d = union(d, ellipsoid(p, (s * 0.055, 0.285, 0), (0.024, 0.024, 0.014)), 0.006)
            d = union(d, ellipsoid(p, (s * 0.088, 0.14, 0.03), (0.026, 0.05, 0.03)), 0.01)
            d = union(d, ellipsoid(p, (s * 0.055, 0.035, 0.075), (0.033, 0.034, 0.055)), 0.01)
        return d + 0.0014 * noise(p, 90, 2)

    g.sculpt(
        body,
        (-0.13, -0.005, -0.08),
        (0.13, 0.32, 0.15),
        0.005,
        "ffffff",
        "knit",
        faces=2200,
        dye=True,
        value=500,
    )
    for s in (-1, 1):
        g.at(*(skin(body, (s * 0.026, 0.24, 0.2), (0, 0, -1)) - [0, 0.006, 0])).ball(
            0.006, 0.006, 0.004, INK, "liquid", 8, 6
        )
        g.at(*(skin(body, (s * 0.055, 0.035, 0.2), (0, 0, -1)) - [0, 0.02, 0.003])).ball(
            0.02, 0.02, 0.004, "f1dfc4", "cloth", 12, 6
        )
    g.at(0, 0.217, 0.078).ball(0.01, 0.007, 0.006, INK, "leather", 10, 6)
    for s in (-1, 1):
        g.at(s * 0.02, 0.157, 0.06, rz=s * 20).ball(0.024, 0.013, 0.01, "c8202a", "cloth", 10, 6)
    return g


def toy_car():
    g = Good("toy_car")

    def body(p):
        a = block(p, (0, 0.033, 0), (0.048, 0.02, 0.105), 0.012)
        b = block(p, (0, 0.062, -0.012), (0.038, 0.018, 0.052), 0.014)
        d = union(a, b, 0.01)
        for z in (-0.064, 0.064):
            d = -union(-d, block(p, (0, 0.02, z), (0.06, 0.0225, 0.0225), 0.02), 0)
        return np.maximum(
            a * 0 + union(a, b, 0.01),
            -np.minimum(
                *[np.hypot(p[..., 1] - 0.02, p[..., 2] - z) - 0.0235 for z in (-0.064, 0.064)]
            ),
        )

    g.sculpt(
        body,
        (-0.06, 0.005, -0.115),
        (0.06, 0.09, 0.115),
        0.0032,
        "ffffff",
        "enamel",
        faces=1400,
        dye=True,
    )
    for z in (-0.064, 0.064):
        for s in (-1, 1):
            o = g.at(s * 0.036, 0.02, z, rz=-s * 90)
            o.lathe(
                [(0.02, -0.006), (0.02, 0.009), (0.017, 0.011), (0.0115, 0.0105)],
                INK,
                "rubber",
                seg=18,
                bend=60,
            )
            o.lathe([(0.0115, 0.0105), (0.006, 0.008), (0.0001, 0.009)], STEEL, "chrome", seg=12)
    g.at(0, 0.055, 0.033, rx=-38).box(0.064, 0.026, 0.004, "1c2630", "liquid", r=0.001)
    for s in (-1, 1):
        g.at(s * 0.036, 0.052, -0.012).box(0.004, 0.02, 0.07, "1c2630", "liquid", r=0.001)
        g.at(s * 0.032, 0.034, 0.104).ball(0.008, 0.006, 0.004, "fff6d8", "liquid", 8, 5)
    return g


def doll_box():
    """A doll behind the clear window of its box."""
    g = Good("doll_box")
    for x, w in ((-0.075, 0.004), (0.075, 0.004)):
        g.at(x, 0, 0).box(w, 0.32, 0.08, "e0408a", "paper", r=0.0005)
    g.at(0, 0, -0.038).box(0.15, 0.32, 0.004, "f5b8d4", "paper", r=0.0005)
    g.at(0, 0, 0).box(0.15, 0.05, 0.08, "e0408a", "paper", r=0.0005)
    g.at(0, 0.3, 0).box(0.15, 0.02, 0.08, "e0408a", "paper", r=0.0005)
    o = g.at(0, 0.05, 0)
    o.lathe(
        [
            (0.048, 0.0),
            (0.044, 0.03),
            (0.018, 0.105),
            (0.0165, 0.12),
            (0.021, 0.145),
            (0.017, 0.16),
            (0.006, 0.166),
        ],
        "ffffff",
        "cloth",
        seg=26,
        dye=True,
        wide=lambda a, y: 1 + 0.06 * np.sin(a * 9) * (y < 0.1),
    )
    g.at(0, 0.215, 0).ball(0.0165, 0.02, 0.0165, "e2b48e", "plastic", 16, 10)
    g.at(0, 0.208, -0.007).ball(0.023, 0.028, 0.019, "2a1610", "knit", 16, 10)
    for s in (-1, 1):
        g.at().tube(
            curve([(s * 0.02, 0.203, 0), (s * 0.038, 0.17, 0.008), (s * 0.036, 0.135, 0.018)], 8),
            0.0052,
            "e2b48e",
            "plastic",
            sides=7,
        )
        g.at(s * 0.006, 0.234, 0.0155).ball(0.002, 0.0026, 0.0015, INK, "liquid", 6, 4)
    g.at(0, 0.051, 0.038).box(0.146, 0.248, 0.001, "eef4f6", "plastic", glass=True, value=0.06)
    return g


def football():
    g = Good("football")
    r = 0.11
    phi = (1 + 5**0.5) / 2
    v = np.array([(0, a, b * phi) for a in (-1, 1) for b in (-1, 1)])
    v = np.vstack([v, v[:, [2, 0, 1]], v[:, [1, 2, 0]]]) / np.hypot(1, phi)

    def patches(p, _n, _uv):
        q = p - [0, 0.0, 0]
        q = (q - [0, r, 0]) / r
        near = (q @ v.T).max(1)
        seam = np.abs(near - 0.93) < 0.006
        return np.where(
            (near > 0.93)[:, None],
            [0.1, 0.1, 0.12],
            np.where(seam[:, None], [0.4, 0.4, 0.4], [0.93, 0.93, 0.91]),
        )

    g.ball(r, r, r, patches, "leather", sides=48, rings=32)
    return g


def globe():
    g = Good("globe")
    g.lathe(
        [(0.0001, 0), (0.085, 0), (0.088, 0.008), (0.03, 0.022), (0.012, 0.03), (0.01, 0.06)],
        "5a3420",
        "wood",
        seg=30,
        bend=60,
    )

    def earth(p, _n, _uv):
        q = (p - [0, 0.12, 0]) / 0.12
        land = noise(q, 1.7, 5) + 0.5 * noise(q, 3.7, 8) + 0.25 * noise(q, 8, 2)
        hue = 0.5 + 0.5 * noise(q, 4.5, 11)
        c = np.where(
            (land > 0.1)[:, None],
            np.stack([0.75 + 0.15 * hue, 0.68 - 0.2 * hue, 0.35 + 0.1 * hue], 1),
            [0.18, 0.42, 0.62],
        )
        lat = np.abs((np.arcsin(np.clip(q[:, 1], -1, 1)) / 0.5236) % 1 - 0.5) > 0.485
        ice = np.abs(q[:, 1]) > 0.93
        return np.where(ice[:, None], [0.95, 0.96, 0.97], np.where(lat[:, None], c * 0.75, c))

    g.at(0, 0.055, 0, rz=0).ball(0.12, 0.12, 0.12, earth, "plastic", sides=56, rings=36)
    a = np.linspace(-1.95, 1.2, 24)
    g.at().tube(
        np.stack([np.cos(a) * 0.13, 0.175 + np.sin(a) * 0.13, 0 * a], 1),
        0.004,
        BRASS,
        "brass",
        sides=8,
    )
    return g


def model_plane():
    """An airliner on a desk stand."""
    g = Good("model_plane")
    g.lathe([(0.0001, 0), (0.05, 0), (0.052, 0.006), (0.01, 0.014)], "26282c", "plastic", seg=24)
    g.tube(
        curve([(0, 0.01, 0), (0, 0.08, -0.01), (0, 0.15, 0.0)], 8), 0.004, STEEL, "chrome", sides=8
    )
    t = np.linspace(0, 1, 30)
    r = (
        0.026
        * np.minimum(1, (np.minimum(t, 0.12) / 0.12) ** 0.5)
        * np.where(t > 0.72, 1 - (t - 0.72) * 3.1, 1)
    )
    o = g.at(0, 0.165, 0, rx=8, ry=70)
    line = np.stack([0 * t, 0.02 * smooth(0.72, 1, t), 0.21 - 0.42 * t], 1)
    o.tube(line, np.maximum(r, 0.002), "f3f4f4", "enamel", sides=18)
    for s in (-1, 1):
        o.sheet(
            lambda u, v, s=s: (
                s * (0.018 + 0.19 * v),
                -0.008 + 0.018 * v + 0.004 * np.sin(np.pi * u) * (1 - v * 0.6),
                0.055 - 0.12 * v - u * (0.085 - 0.055 * v),
            ),
            8,
            6,
            "e3e6e8",
            "enamel",
            both=True,
        )
        o.sheet(
            lambda u, v, s=s: (
                s * (0.006 + 0.068 * v),
                0.012 + 0.006 * v,
                -0.165 - 0.035 * v - u * (0.034 - 0.016 * v),
            ),
            4,
            4,
            "c8202a",
            "enamel",
            both=True,
        )
        o.tube(
            [(s * 0.075, -0.02, 0.03), (s * 0.075, -0.02, -0.02)],
            [0.0105, 0.0085],
            "c8202a",
            "enamel",
            sides=12,
        )
    o.sheet(
        lambda u, v: (0 * u, 0.018 + 0.075 * v, -0.14 - 0.045 * v - u * (0.05 - 0.024 * v)),
        4,
        6,
        "c8202a",
        "enamel",
        both=True,
    )
    return g


def binders():
    """Five lever files side by side."""
    g = Good("binders")
    for k, c in enumerate(["1f4f8a", "26282c", "8a1f2a", "1f4f8a", "2f6a4a"]):
        x = (k - 2) * 0.062
        g.at(x, 0, 0).box(0.058, 0.31, 0.27, c, "leather", r=0.003)
        g.at(x, 0.13, 0.1352).box(0.042, 0.13, 0.001, "f6f3e8", "paper", r=0.0003)
        for j in range(4):
            g.at(x, 0.155 + j * 0.022, 0.1358).box(
                0.028 - 0.004 * (j % 2), 0.0025, 0.0005, "4a5058", "paper", r=0.0001
            )
        g.at(x, 0.055, 0.128, rx=90).lathe(
            [(0.012, 0.0), (0.012, 0.0085), (0.008, 0.0085)], STEEL, "chrome", seg=14
        )
    return g


def key_rack():
    """The keys of the rooms on their brass hooks, each with its fob."""
    g = Good("key_rack", hangs=True)
    g.at(0, -0.46, 0).box(0.62, 0.46, 0.018, "6a3f24", "wood", r=0.004, value=2)
    for r in range(3):
        for k in range(6):
            x, y = (k - 2.5) * 0.095, -0.06 - r * 0.14
            g.at(x, y - 0.002, 0.0095).box(0.034, 0.02, 0.002, BRASS, "brass", r=0.001)
            g.at().tube(
                curve([(x, y - 0.018, 0.008), (x, y - 0.018, 0.022), (x, y - 0.01, 0.026)], 6),
                0.0017,
                BRASS,
                "brass",
                sides=6,
            )
            if (r * 6 + k * 5) % 7 == 3:
                continue
            g.at(x, y - 0.078, 0.02, rz=(k * 37 % 9) - 4).box(
                0.022, 0.045, 0.006, ["8a1f1c", "1f4f8a", "b98a2c"][r], "plastic", r=0.004, seg=2
            )
            g.at(x + 0.008, y - 0.068, 0.0165, rz=-9).box(
                0.008, 0.046, 0.0018, STEEL, "steel", r=0.0005
            )
    return g


def trophy():
    g = Good("trophy")
    g.box(0.08, 0.045, 0.08, "2a1a14", "wood", r=0.004)
    g.at(0, 0.045, 0).lathe(
        [
            (0.026, 0),
            (0.022, 0.01),
            (0.008, 0.03),
            (0.01, 0.05),
            (0.03, 0.07),
            (0.05, 0.12),
            (0.054, 0.165),
            (0.05, 0.165),
            (0.045, 0.12),
            (0.0001, 0.08),
        ],
        GOLD,
        "brass",
        seg=30,
        bend=60,
    )
    for s in (-1, 1):
        g.at().tube(
            curve(
                [
                    (s * 0.05, 0.195, 0),
                    (s * 0.085, 0.19, 0),
                    (s * 0.08, 0.14, 0),
                    (s * 0.036, 0.122, 0),
                ],
                14,
            ),
            0.004,
            GOLD,
            "brass",
            sides=7,
        )
    return g


def sofa():
    g = Good("sofa", reach=0.25)
    g.at(0, 0.1, 0).box(1.5, 0.2, 0.72, "ffffff", "cloth", r=0.03, seg=2, dye=True)
    for x in (-0.33, 0.33):
        puff = lambda p: (
            p
            + np.stack(
                [
                    0 * p[:, 0],
                    0.03 * np.cos(p[:, 0] * 4.4) * np.cos(p[:, 2] * 4.6) * (p[:, 1] > 0.08),
                    0 * p[:, 0],
                ],
                1,
            )
        )
        g.at(x, 0.29, 0.05).box(
            0.64, 0.14, 0.6, "ffffff", "cloth", r=0.045, seg=3, crisp=6, dye=True, skew=puff
        )
        g.at(x, 0.4, -0.24, rx=78).box(
            0.62, 0.16, 0.42, "ffffff", "cloth", r=0.055, seg=3, crisp=6, dye=True, skew=puff
        )
        g.at(x * 1.05, 0.44, 0.02, rx=62, rz=14).box(
            0.34,
            0.09,
            0.34,
            "e8dcc4",
            "cloth",
            r=0.044,
            seg=3,
            crisp=3,
            prints=dict(top=("cloth", (0, 0, 1.7, 1.7))),
        )
    for s in (-1, 1):
        g.at(s * 0.76, 0.06, 0).box(0.18, 0.5, 0.76, "ffffff", "cloth", r=0.06, seg=3, dye=True)
        for z in (-0.3, 0.3):
            g.at(s * 0.74, 0, z).lathe(
                [(0.0001, 0), (0.016, 0), (0.026, 0.065)], "3a2418", "wood", seg=12
            )
    g.at(0, 0.1, -0.33).box(1.5, 0.66, 0.12, "ffffff", "cloth", r=0.05, seg=3, dye=True)
    return g


def chair_plastic():
    """The moulded stacking chair of every tea shop."""
    g = Good("chair_plastic", reach=0.2)

    def seat(u, v):
        x = (u - 0.5) * 0.43
        s = v * 0.86
        flat = np.clip(0.42 - s, 0, None)
        back = np.clip(s - 0.42, 0, None)
        return (
            x * (1 - 0.18 * back / 0.44 + 0.0),
            0.43
            - 0.012 * np.cos(u * np.pi * 2) * (s < 0.4)
            + back * 0.97
            + 0.02 * np.clip(0.06 - flat, 0, 1),
            flat - 0.2 - back * 0.22 - 0.03 * np.cos((u - 0.5) * np.pi) * (back > 0),
        )

    # The seat, the rail across the top and the slats between, with daylight through them.
    pieces = [
        (0, 1, 0, 0.56, 14, 14),
        (0, 1, 0.9, 1, 14, 3),
        (0, 0.13, 0.56, 0.9, 3, 8),
        (0.87, 1, 0.56, 0.9, 3, 8),
    ]
    pieces += [(0.2 + k * 0.127, 0.292 + k * 0.127, 0.56, 0.9, 2, 8) for k in range(5)]
    for a, b, c, d, nu, nv in pieces:
        g.sheet(
            lambda u, v, a=a, b=b, c=c, d=d: seat(a + (b - a) * u, c + (d - c) * v),
            nu, nv, "ffffff", "plastic", dye=True, both=True,
        )  # fmt: skip
    for s in (-1, 1):
        for z, zz in ((0.2, 0.235), (-0.19, -0.27)):
            g.tube(
                [(s * 0.195, 0.43, z), (s * 0.225, 0.0, zz)],
                [0.022, 0.015],
                "ffffff",
                "plastic",
                sides=8,
                dye=True,
            )
        g.tube(
            curve(
                [
                    (s * 0.2, 0.43, 0.2),
                    (s * 0.235, 0.56, 0.205),
                    (s * 0.24, 0.635, 0.16),
                    (s * 0.24, 0.65, -0.08),
                    (s * 0.205, 0.68, -0.28),
                ],
                20,
            ),
            0.017,
            "ffffff",
            "plastic",
            sides=8,
            dye=True,
        )
    return g


def chair_wood():
    g = Good("chair_wood", reach=0.2)
    g.at(0, 0.43, 0).box(0.42, 0.03, 0.42, "8a5a34", "wood", r=0.008, seg=2, value=2)
    g.at(0, 0.458, 0).box(0.36, 0.03, 0.36, "ffffff", "leather", r=0.014, seg=3, dye=True)
    for s in (-1, 1):
        g.at().tube(
            [(s * 0.18, 0, 0.18), (s * 0.18, 0.43, 0.18)], [0.013, 0.019], "8a5a34", "wood", sides=8
        )
        g.tube(
            curve([(s * 0.18, 0, -0.2), (s * 0.18, 0.45, -0.18), (s * 0.175, 0.92, -0.24)], 14),
            [0.014, 0.019, 0.014],
            "8a5a34",
            "wood",
            sides=8,
        )
        g.tube([(s * 0.18, 0.2, 0.18), (s * 0.18, 0.2, -0.19)], 0.01, "8a5a34", "wood", sides=6)
    for y, z in ((0.88, -0.236), (0.74, -0.217), (0.6, -0.2)):
        g.at(0, y - 0.03, z).box(
            0.35, 0.06 if y > 0.8 else 0.035, 0.016, "8a5a34", "wood", r=0.006, seg=2
        )
    return g


def chair_office():
    g = Good("chair_office", reach=0.2)
    for k in range(5):
        a = k * 1.2566
        g.at().tube(
            [(0, 0.09, 0), (np.sin(a) * 0.27, 0.065, np.cos(a) * 0.27)],
            [0.02, 0.013],
            "26282c",
            "plastic",
            sides=8,
        )
        g.at(np.sin(a) * 0.27, 0, np.cos(a) * 0.27).ball(
            0.026, 0.028, 0.018, "1a1b1e", "rubber", 10, 7
        )
    g.at().lathe(
        [(0.026, 0.08), (0.026, 0.27), (0.016, 0.275), (0.016, 0.43)], STEEL, "chrome", seg=14
    )
    puff = lambda p: (
        p
        + np.stack(
            [
                0 * p[:, 0],
                0.014 * np.cos(p[:, 0] * 6) * np.cos(p[:, 2] * 6) * (p[:, 1] > 0.04),
                0 * p[:, 0],
            ],
            1,
        )
    )
    g.at(0, 0.43, 0).box(
        0.48, 0.09, 0.46, "ffffff", "cloth", r=0.035, seg=3, crisp=5, dye=True, skew=puff
    )
    g.at(0, 0.8, -0.24, rx=82).box(
        0.44, 0.08, 0.5, "ffffff", "cloth", r=0.035, seg=3, crisp=5, dye=True, skew=puff
    )
    g.at().tube(
        curve([(0, 0.44, -0.12), (0, 0.44, -0.29), (0, 0.62, -0.31), (0, 0.8, -0.29)], 14),
        0.02,
        "26282c",
        "plastic",
        sides=8,
        flat=0.5,
    )
    for s in (-1, 1):
        g.tube(
            curve(
                [
                    (s * 0.23, 0.46, 0.05),
                    (s * 0.285, 0.5, 0.05),
                    (s * 0.285, 0.64, 0.04),
                    (s * 0.28, 0.655, -0.12),
                ],
                14,
            ),
            0.013,
            "26282c",
            "plastic",
            sides=8,
        )
    return g


def stool():
    """A round stool with a padded seat."""
    g = Good("stool", reach=0.15)
    g.at(0, 0.42, 0).lathe(
        soften([(0.0001, 0), (0.15, 0.0), (0.16, 0.02), (0.15, 0.05), (0.0001, 0.058)], 1),
        "ffffff",
        "leather",
        seg=28,
        dye=True,
    )
    for k in range(4):
        a = k * np.pi / 2 + 0.785
        g.at().tube(
            [(np.sin(a) * 0.12, 0.425, np.cos(a) * 0.12), (np.sin(a) * 0.17, 0, np.cos(a) * 0.17)],
            0.011,
            "26282c",
            "enamel",
            sides=8,
        )
    a = np.linspace(0, 2 * np.pi, 25)
    g.tube(
        np.stack([np.sin(a) * 0.15, 0 * a + 0.16, np.cos(a) * 0.15], 1),
        0.008,
        "26282c",
        "enamel",
        sides=6,
        caps=False,
    )
    return g


def pots():
    """Aluminium cooking pots nested by size, their lids on."""
    g = Good("pots")
    y = 0.0
    for r in (0.17, 0.145, 0.12, 0.095):
        h = r * 0.8
        o = g.at(0, y, 0)
        o.lathe(
            soften(
                [
                    (0.0001, 0),
                    (r * 0.8, 0),
                    (r * 0.98, h * 0.2),
                    (r, h * 0.85),
                    (r * 0.94, h * 0.92),
                    (r * 1.08, h),
                ],
                1,
            ),
            "d3d7d9",
            "steel",
            seg=40,
            value=0,
        )
        o.lathe(
            [(r * 1.07, h), (r * 1.05, h + 0.006), (r * 0.5, h + 0.018), (0.0001, h + 0.02)],
            "dfe2e4",
            "steel",
            seg=36,
        )
        y += h + 0.02
    g.at(0, y, 0).lathe(
        [(0.006, 0), (0.006, 0.012), (0.014, 0.018), (0.0001, 0.026)], INK, "plastic", seg=12
    )
    return g


def clay_pot():
    """A thrown water jar."""
    g = Good("clay_pot")
    marks = lambda p, _n, _uv: (
        np.array([0.66, 0.36, 0.22])
        * (0.86 + 0.1 * noise(p, 30, 2) + 0.07 * np.sin(p[:, 1] * 900))[:, None]
    )
    prof = curve(
        [
            (0.05, 0),
            (0.095, 0.04),
            (0.12, 0.1),
            (0.1, 0.16),
            (0.052, 0.195),
            (0.05, 0.21),
            (0.072, 0.228),
        ],
        26,
    )
    g.lathe(
        np.vstack([[(0.0001, 0)], prof, [(0.064, 0.228), (0.044, 0.208), (0.0001, 0.19)]]),
        marks,
        "jute",
        seg=38,
        bend=50,
    )
    return g


def planter():
    """A glazed pot with a leafy plant."""
    g = Good("planter")
    g.lathe(
        [
            (0.0001, 0),
            (0.07, 0),
            (0.1, 0.13),
            (0.108, 0.14),
            (0.108, 0.155),
            (0.095, 0.155),
            (0.09, 0.135),
            (0.0001, 0.13),
        ],
        "ffffff",
        "glaze",
        seg=32,
        dye=True,
        bend=50,
    )
    rng = np.random.default_rng(4)
    for k in range(18):
        a, lean, long = k * 2.4, rng.uniform(0.25, 1.0), rng.uniform(0.17, 0.3)

        def leaf(u, v, a=a, lean=lean, long=long):
            r = lean * v * long * 0.8
            y = 0.135 + long * v * (1.25 - lean * 0.55 * v)
            w = 0.028 * np.sin(np.pi * np.clip(v * 0.96 + 0.03, 0, 1)) ** 0.8
            e = (u - 0.5) * 2 * w
            return (
                np.sin(a) * r + np.cos(a) * e,
                y - np.abs(e) * 0.35,
                np.cos(a) * r - np.sin(a) * e,
            )

        g.sheet(leaf, 2, 6, ["3f7a35", "2f6a30", "56903c"][k % 3], "leather", both=True)
    return g


def lantern():
    """A folded lokta paper lantern."""
    g = Good("lantern", hangs=True)
    n = 18
    a = np.linspace(0, 2 * np.pi, n * 2 + 1)
    rows = []
    for t in np.linspace(0, 1, 13):
        r = 0.045 + 0.1 * np.sin(np.pi * (0.06 + 0.88 * t)) ** 0.8
        k = 1 - 0.09 * (np.arange(n * 2 + 1) % 2)
        rows.append(np.stack([np.sin(a) * r * k, 0 * a - 0.4 + 0.29 * t, np.cos(a) * r * k], 1))
    g.grid(np.array(rows), "ffffff", "paper", wrap=True, dye=True)
    g.tube([(0, -0.11, 0), (0, 0, 0)], 0.0015, "2a2420", "cloth", sides=5)
    for y in (-0.402, -0.112):
        g.at(0, y, 0).lathe([(0.05, 0), (0.05, 0.007), (0.02, 0.007)], "3a2418", "wood", seg=20)
    for k in range(7):
        g.at().tube(
            [
                (0.004 * np.sin(k * 0.9), -0.4, 0.004 * np.cos(k * 0.9)),
                (0.013 * np.sin(k * 0.9), -0.49, 0.013 * np.cos(k * 0.9)),
            ],
            0.0014,
            "b3261c",
            "cloth",
            sides=4,
        )
    return g


def money():
    """Banded notes in rows."""
    g = Good("money")
    hues = ["7a9a6a", "b07a8a", "8a7ab0", "c08a4a"]
    for k in range(4):
        x = (k - 1.5) * 0.085
        for j in range(1 + (k * 3) % 4):
            g.at(x, j * 0.0125, 0.0, ry=(k * 7 + j * 5) % 5 - 2).box(
                0.072,
                0.012,
                0.155,
                lambda p, _n, _uv, c=hues[k]: np.clip(
                    np.array([int(c[i : i + 2], 16) / 255 for i in (0, 2, 4)])
                    * (0.85 + 0.2 * noise(p * [60, 1, 60], 1, 3))[:, None]
                    + 0.12 * np.sin(p[:, 1:2] * 6000),
                    0,
                    1,
                ),
                "paper",
                r=0.001,
                crisp=6,
            )
            g.at(x, j * 0.0125 - 0.0003, 0.0, ry=(k * 7 + j * 5) % 5 - 2).box(
                0.0735, 0.0128, 0.024, "f1ead4", "paper", r=0.001
            )
    return g


def counter_machine():
    """The bank's note counter."""
    g = Good("counter_machine")

    def body(p):
        a = block(p, (0, 0.07, 0), (0.13, 0.07, 0.11), 0.02)
        b = block(p, (0, 0.17, -0.05), (0.12, 0.05, 0.06), 0.02)
        return union(a, b, 0.02)

    g.sculpt(body, (-0.15, -0.01, -0.13), (0.15, 0.24, 0.13), 0.006, "d8dbdc", "plastic", faces=900)
    g.at(0, 0.2, -0.05, rx=20).box(0.17, 0.02, 0.075, "17191c", "plastic", r=0.004)
    g.at(0, 0.085, 0.121, rx=-12).box(0.1, 0.034, 0.004, "e2442c", "screen", r=0.001)
    g.at(0, 0.03, 0.115).box(0.17, 0.045, 0.012, "3a3e44", "plastic", r=0.003)
    return g


def tooth():
    """The dentist's plaster model of a jaw."""
    g = Good("tooth")
    gum = lambda p: np.maximum(
        np.abs(np.hypot(p[..., 0], (p[..., 2] + 0.02) * 0.9) - 0.05) - 0.014,
        np.maximum(np.abs(p[..., 1] - 0.017) - 0.017, -p[..., 2] - 0.03),
    )
    g.sculpt(
        gum, (-0.08, -0.005, -0.045), (0.08, 0.045, 0.06), 0.003, "d9707a", "glaze", faces=1800
    )
    for k in range(12):
        a = (k - 5.5) * 0.265
        w = 0.0062 + 0.0022 * abs(k - 5.5) / 5.5
        g.at(np.sin(a) * 0.05, 0.03, np.cos(a) * 0.0545 - 0.02, ry=np.degrees(a)).box(
            w * 2, 0.02, 0.012 + 0.004 * abs(k - 5.5) / 5.5, "f7f4ea", "glaze", r=0.0045, seg=2
        )
    return g


def lamp_dental():
    """A surgery lamp on its jointed arm, hung from the wall."""
    g = Good("lamp_dental", hangs=True)
    g.tube(
        curve([(0, 0, 0), (0, -0.02, 0.15), (0, 0.02, 0.4)], 12),
        0.016,
        "eceef0",
        "enamel",
        sides=18,
    )
    g.tube([(0, 0.02, 0.4), (0, -0.28, 0.52)], 0.013, "eceef0", "enamel", sides=18)
    g.at(0, -0.29, 0.54, rx=28).lathe(
        [(0.11, -0.02), (0.13, 0.0), (0.09, 0.05), (0.03, 0.062), (0.0001, 0.064)],
        "eceef0",
        "enamel",
        seg=52,
    )
    g.disc(0.112, -0.018, "fff6dc", "screen", seg=28, down=True)
    return g


def loaves():
    """Three tin loaves, one cut."""
    g = Good("loaves")
    for k in range(3):

        def crust(p, k=k):
            a = block(p, ((k - 1) * 0.125, 0.045, 0), (0.05, 0.045, 0.1), 0.016)
            b = ellipsoid(p, ((k - 1) * 0.125, 0.085, 0), (0.058, 0.032, 0.103))
            return union(a, b, 0.012) + 0.0016 * noise(p, 40, k)

        def tan(p, n, _uv):
            t = smooth(0.03, 0.12, p[:, 1]) * (0.7 + 0.3 * n[:, 1])
            return (
                np.array([0.86, 0.66, 0.38]) * (1 - t)[:, None]
                + np.array([0.56, 0.28, 0.1]) * t[:, None]
            )

        c = (k - 1) * 0.125
        g.sculpt(
            crust,
            (c - 0.066, -0.005, -0.11),
            (c + 0.066, 0.125, 0.11),
            0.005,
            tan,
            "food",
            faces=700,
            value=0.25,
        )
    return g


def cake():
    """An iced cake with cream roses and a piped rim, on its board."""
    g = Good("cake")
    g.lathe([(0.0001, 0), (0.14, 0), (0.14, 0.004), (0.0001, 0.005)], GOLD, "foil", seg=36)
    g.at(0, 0.004, 0).lathe(
        soften([(0.0001, 0), (0.115, 0), (0.115, 0.085), (0.0001, 0.088)], 1),
        "ffffff",
        "food",
        seg=44,
        dye=True,
        value=0.9,
    )
    for k in range(22):
        a = k * 2 * np.pi / 22
        for y, r in ((0.082, 0.107), (0.002, 0.117)):
            g.at(np.sin(a) * r, y, np.cos(a) * r).form(
                lambda b, t, a=a: (
                    np.sin(b) * 0.013 * (1 - t) ** 0.8 * (1 + 0.16 * np.cos(5 * b + t * 5)),
                    t * 0.017,
                    np.cos(b) * 0.013 * (1 - t) ** 0.8 * (1 + 0.16 * np.cos(5 * b + t * 5)),
                ),
                15,
                4,
                "fdf4ea",
                "food",
                value=0.9,
            )
    for k in range(5):
        a = k * 1.2566
        x, z = (np.sin(a) * 0.05, np.cos(a) * 0.05)
        g.at(x, 0.087, z).ball(
            0.017, 0.012, 0.017, "d8344a", "food", 14, 8, lumps=0.25, scale=3, seed=k, value=0.9
        )
    g.at(0, 0.087, 0).ball(0.013, 0.013, 0.013, "b3121c", "liquid", 14, 9)
    return g


def juice():
    """A tall glass of fresh juice with its straw."""
    g = Good("juice")
    g.lathe(
        [(0.0001, 0.006), (0.025, 0.006), (0.031, 0.112), (0.0001, 0.114)],
        "ffffff",
        "liquid",
        seg=48,
        dye=True,
    )
    g.lathe(
        [(0.0001, 0), (0.027, 0), (0.034, 0.135), (0.032, 0.135), (0.026, 0.006)],
        "dfe9e6",
        "plastic",
        seg=48,
        glass=True,
        value=0.06,
    )
    g.tube(
        curve([(-0.01, 0.03, 0), (0.012, 0.15, 0.004), (0.03, 0.18, 0.01)], 10),
        0.0032,
        "d0302a",
        "plastic",
        sides=8,
    )
    return g


def juicer():
    """A hand press for oranges."""
    g = Good("juicer")
    g.box(0.2, 0.03, 0.22, "3a3e44", "enamel", r=0.008, seg=2)
    g.at().tube([(0, 0.02, -0.08), (0, 0.5, -0.08)], 0.017, STEEL, "chrome", sides=12)
    g.at(0, 0.19, 0.01).lathe(
        [(0.02, 0), (0.05, 0.02), (0.058, 0.06), (0.054, 0.06), (0.03, 0.025), (0.0001, 0.055)],
        STEEL,
        "steel",
        seg=30,
        bend=50,
    )
    g.at(0, 0.21, -0.05).box(0.03, 0.025, 0.07, STEEL, "steel", r=0.005)
    g.at(0, 0.33, 0.01).lathe(
        [(0.0001, 0.0), (0.03, 0.005), (0.056, 0.04), (0.05, 0.055), (0.012, 0.06), (0.012, 0.14)],
        STEEL,
        "steel",
        seg=30,
        bend=50,
    )
    g.at().tube(
        curve([(0.025, 0.48, -0.08), (0.03, 0.5, 0.02), (0.035, 0.6, 0.13)], 10),
        0.009,
        STEEL,
        "chrome",
        sides=10,
    )
    g.at(0.036, 0.6, 0.135).ball(0.018, 0.018, 0.018, INK, "plastic", 14, 9)
    return g


def garland():
    """Marigolds strung for the gods and for guests."""
    g = Good("garland", hangs=True, reach=0.04)
    rng = np.random.default_rng(1)
    t = np.linspace(0, 1, 40)
    line = curve(
        [
            (0, -0.01, 0),
            (-0.06, -0.2, 0.005),
            (-0.05, -0.46, 0.01),
            (0, -0.55, 0.012),
            (0.05, -0.46, 0.01),
            (0.06, -0.2, 0.005),
            (0, -0.01, 0),
        ],
        40,
    )
    for k, p in enumerate(line[:-1]):
        c = "e8780c" if (k // 5) % 2 else "f2b01c"
        r = 0.019 + rng.uniform(-0.002, 0.003)
        g.at(*(p - [0, r, 0]), rz=rng.uniform(0, 180)).ball(
            r, r * 0.86, r, c, "food", 11, 8, lumps=0.32, scale=5, seed=k, value=0.1
        )
    _ = t
    return g


GOODS = {
    f.__name__: f
    for f in (
        pane, tile_panel, poster, board, thangka, tv, fridge, washer, fan, rice_cooker, blender,
        speaker, laptop, computer, tower_pc, printer, camera, lens, clock, watch,
        glasses, bust, bangles, rings,
        cosmetics, polish, mirror, bear, toy_car, doll_box, football, globe, model_plane, binders,
        key_rack, trophy, sofa, chair_plastic, chair_wood, chair_office, stool, pots, clay_pot,
        planter, lantern, money, counter_machine, tooth, lamp_dental, loaves, cake, juice, juicer,
        garland,
    )
}  # fmt: skip

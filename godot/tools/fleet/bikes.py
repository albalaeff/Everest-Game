"""Moto and Scooter: the 150 cc commuter bike and the 110 cc scooter that make up four in five of
Nepal's vehicles, with the leg guards nearly all of them are sold with."""

import numpy as np
import parts
from kit import Build, block, ellipsoid
from solid import drum, flow, join, less, meet

BLACK, STEEL, ALLOY = "18191a", "8d9194", "a6abae"


def hull(p, top, bottom, half, ends, n=2.6, r=0.03):
    """A pod along z between two heights, as wide as ``half``, its section a rounded square."""
    x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
    a, b, w = top(z), bottom(z), np.maximum(half(z), 0.004)
    h = np.maximum((a - b) / 2, 0.004)
    s = ((x / w) ** n + (np.abs(y - (a + b) / 2) / h) ** n) ** (1 / n)
    return meet(
        (s - 1) * np.minimum(w, h), np.abs(z - (ends[0] + ends[1]) / 2) - (ends[1] - ends[0]) / 2, r
    )


def wheel(r, rim, wide, spokes=6, colour="26282a", disc=0.13):
    """A cast wheel turned alike on both sides, a brake disc on the left."""
    w = parts.Wheel("Wheel", r)
    h = wide / 2
    s = r - rim
    a = np.linspace(0.12, np.pi / 2, 9)
    line = [(rim - 0.004, h * 0.62)] + [
        (rim + s * np.sin(t) ** 0.9, h * np.cos(t) ** 0.55) for t in a
    ]
    w.at(rz=-90)
    w.lathe(
        [*[(x, -y) for x, y in line], *reversed(line[:-1])],
        "17181a",
        "tyre",
        seg=44,
        bend=75,
        value=1.3,
    )
    w.lathe(
        [
            (rim + 0.005, -h * 0.60),
            (rim + 0.004, -h * 0.72),
            (rim - 0.008, -h * 0.66),
            (rim - 0.020, -h * 0.30),
            (rim - 0.024, 0),
            (rim - 0.020, h * 0.30),
            (rim - 0.008, h * 0.66),
            (rim + 0.004, h * 0.72),
            (rim + 0.005, h * 0.60),
        ],
        colour,
        "alloy",
        seg=44,
        flip=True,
        bend=60,
    )

    def star(p):
        q = np.hypot(p[..., 0], p[..., 2])
        n = 2 * np.pi / spokes
        t = (np.arctan2(p[..., 2], p[..., 0]) + 0.35 * q / rim + n / 2) % n - n / 2
        u, v = q * np.cos(t), np.abs(q * np.sin(t))
        arm = np.where(u < 0, 1.0, v - 0.0125 + 0.004 * u / rim)
        d = join(np.maximum(arm, q - rim + 0.012), q - rim * 0.24, 0.012)
        d = join(d, np.maximum(rim - 0.032 - q, q - rim + 0.012), 0.010)
        return meet(d, np.abs(p[..., 1]) - 0.012 - 0.010 * (1 - q / rim), 0.004)

    w.shape(star, (-rim, -0.035, -rim), (rim, 0.035, rim), 0.0055, colour, "alloy", error=0.0012)
    w.lathe(
        [
            (0.0, -h - 0.004),
            (0.030, -h - 0.004),
            (0.034, -h * 0.8),
            (0.034, h * 0.8),
            (0.030, h + 0.004),
            (0, h + 0.004),
        ],
        colour,
        "alloy",
        seg=20,
    )
    if disc:
        y = -h * 0.80
        w.lathe(
            [
                (disc * 0.62, y - 0.002),
                (disc, y - 0.002),
                (disc, y + 0.002),
                (disc * 0.62, y + 0.002),
                (disc * 0.62, y - 0.002),
            ],
            "b9bdc0",
            "steel",
            seg=36,
            bend=30,
        )
        for i in range(5):
            t = i * 2 * np.pi / 5
            c = np.array([np.cos(t), 0, np.sin(t)])
            w.tube(
                [c * 0.028 + [0, y, 0], c * disc * 0.64 + [0, y, 0]],
                0.0065,
                "303234",
                "steel",
                sides=6,
                flat=0.5,
            )
    w.at()
    return w


def guard(b, y, z, r, start, end, half, colour, stuff="paint", skirt=0.03, thick=0.004, point=0.0):
    """A mudguard over a wheel at (y, z), from angle ``start`` round to ``end`` (0 back, 90 up)."""

    def at(s, t):
        a = np.radians(start + (end - start) * t)
        u = (s - 0.5) * 2
        taper = (
            1
            - point * np.clip((t - 0.7) / 0.3, 0, 1) ** 2
            - point * np.clip((0.2 - t) / 0.2, 0, 1) ** 2
        )
        x = half * taper * np.sin(u * 1.35) / np.sin(1.35)
        d = r + 0.004 - skirt * (1 - np.cos(u * 1.35)) / (1 - np.cos(1.35))
        return x, y + np.sin(a) * d, z + np.cos(a) * d

    n, m = 15, 27
    s, t = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m))
    p = np.stack(at(s, t), 2)
    inner = p.copy()
    way = np.stack([np.zeros_like(p[..., 0]), p[..., 1] - y, p[..., 2] - z], 2)
    inner -= way / np.linalg.norm(way, axis=2, keepdims=True) * thick
    inner[..., 0] *= 0.96
    b.grid(p, colour, stuff)
    b.grid(inner, "0f0f10", "plastic", flip=True)
    for edge in (
        np.stack([p[:, 0], inner[:, 0]]),
        np.stack([inner[:, -1], p[:, -1]]),
        np.stack([inner[0], p[0]]),
        np.stack([p[-1], inner[-1]]),
    ):
        b.grid(edge, colour, stuff)


def spring(b, a, c, r=0.027, turns=8, wire=0.0055, colour="b32a22"):
    a, c = np.array(a, float), np.array(c, float)
    d = (c - a) / np.linalg.norm(c - a)
    b.tube([a, c], 0.011, "b9bdbf", "chrome", sides=8)
    b.tube([a, a + (c - a) * 0.36], 0.019, BLACK, "steel", sides=10)
    side = np.array([1.0, 0, 0])
    up = np.cross(d, side)
    t = np.linspace(0.10, 0.90, turns * 9)
    w = t * turns * 2 * np.pi / 0.8
    b.tube(
        a + (c - a) * t[:, None] + (np.cos(w)[:, None] * side + np.sin(w)[:, None] * up) * r,
        wire,
        colour,
        "lacquer",
        sides=5,
        caps=False,
    )
    for e in (a, c):
        b.at(*e, rz=90)
        b.lathe(
            [(0, -0.016), (0.017, -0.016), (0.017, 0.016), (0, 0.016)], "2a2b2c", "rubber", seg=12
        )
    b.at()


def looking(b, x, y, z, foot, round_=False):
    """A mirror on its stalk, the right-hand one."""
    b.tube(
        [
            foot,
            [foot[0] + (x - foot[0]) * 0.35, foot[1] + (y - foot[1]) * 0.55, z - 0.02],
            [x, y - 0.02, z - 0.012],
        ],
        0.0055,
        BLACK,
        "plastic",
        sides=7,
        n=8,
    )
    b.at(x, y, z, rz=-8)
    b.shape(
        lambda p: meet(
            ellipsoid(p, (0, 0, 0.012), (0.066, 0.043 + 0.018 * round_, 0.034)),
            p[..., 2] - 0.012,
            0.004,
        ),
        (-0.07, -0.065, -0.03),
        (0.07, 0.065, 0.02),
        0.006,
        BLACK,
        "plastic",
        error=0.0012,
    )
    b.at(x, y, z + 0.013, rz=-8)
    b.form(
        lambda a, t: (np.cos(a) * t * 0.058, np.sin(a) * t * (0.036 + 0.017 * round_), 0.0 * t),
        24,
        2,
        "c6ced4",
        "chrome",
        flip=True,
    )
    b.at()


def blinker(b, x, y, z, foot):
    b.tube([foot, [x - 0.02, y, z]], 0.007, BLACK, "rubber", sides=6)
    b.at(x, y, z)
    b.ball(0.034, 0.019, 0.024, "d8761a", "amber", sides=14, rings=8)
    b.at()


def lens(b, x, y, z, rx, ry, bulge, tilt=0.0):
    """The clear front of a lamp."""
    b.at(x, y, z, rx=-90 + tilt)
    b.form(
        lambda a, t: (
            np.sin(a) * rx * np.cos(t * np.pi / 2),
            bulge * np.sin(t * np.pi / 2),
            np.cos(a) * ry * np.cos(t * np.pi / 2),
        ),
        28,
        6,
        "eef2f4",
        "lens",
        value=0.04,
        glass=True,
    )
    b.at()


def grip(b, line, r=0.0165):
    b.tube(line, r, "141414", "rubber", sides=10)
    for t in np.linspace(0.12, 0.88, 7):
        a, c = np.array(line[0], float), np.array(line[-1], float)
        p = a + (c - a) * t
        b.tube([p, p + (c - a) * 0.05], r * 1.12, "141414", "rubber", sides=10)


# The bike ----------------------------------------------------------------------------------------


def moto():
    b = Build("Moto", reach=0.35)
    R, F, B = 0.315, -0.676, 0.676
    half = dict(half=True, error=0.0011)
    # Tank, with room for the knees, and the shrouds that run from it down to the engine.
    top = flow(
        (-0.42, 0.880), (-0.33, 0.955), (-0.20, 1.000), (-0.08, 0.975), (0.06, 0.880), (0.12, 0.850)
    )
    low = flow((-0.42, 0.82), (-0.30, 0.795), (0.0, 0.775), (0.12, 0.775))
    wide = flow(
        (-0.40, 0.070), (-0.30, 0.125), (-0.18, 0.142), (-0.04, 0.120), (0.08, 0.075), (0.12, 0.066)
    )

    def tank(p):
        d = hull(p, top, low, wide, (-0.385, 0.105), 2.5, 0.045)
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        knee = np.sqrt(((y - 0.86) / 0.075) ** 2 + ((z - 0.00) / 0.15) ** 2)
        d = d + 0.018 * np.clip(1 - knee, 0, 1) * (x > 0.05)
        crease = 0.915 - 0.22 * (z + 0.2)
        return d - 0.005 * np.exp(-(((y - crease) / 0.012) ** 2)) * (x > 0.05)

    b.shape(tank, (0, 0.74, -0.42), (0.17, 1.03, 0.13), 0.0062, "ffffff", "paint", **half)

    # Swept back into the tank's side, with a point towards the wheel.
    blade = np.array(
        [
            (-0.130, 0.905),
            (-0.330, 0.915),
            (-0.470, 0.835),
            (-0.395, 0.715),
            (-0.335, 0.700),
            (-0.250, 0.800),
        ]
    )

    def shroud(p):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        d = np.full(x.shape, -1.0)
        for (z0, y0), (z1, y1) in zip(blade, np.roll(blade, -1, 0), strict=True):
            n = np.array([y1 - y0, z0 - z1]) / np.hypot(y1 - y0, z0 - z1)
            d = meet(d, (z - z0) * n[0] + (y - y0) * n[1], 0.012)
        bulge = (
            0.118
            + 0.040 * np.clip((-0.14 - z) / 0.28, 0, 1)
            - 0.9 * (y - 0.84) ** 2
            - 0.012 * np.clip((y - 0.83) / 0.08, 0, 1)
        )
        rib = 0.004 * np.exp(-(((y - 0.845 - 0.35 * (z + 0.40)) / 0.010) ** 2))
        return meet(np.abs(x - bulge) - 0.013 - rib, d, 0.010)

    with b.both():
        b.shape(
            shroud, (0.07, 0.67, -0.50), (0.19, 0.94, -0.10), 0.0055, "ffffff", "paint", error=0.001
        )
        parts_label(b, 0.147, 0.905, -0.17)
    # Filler cap.
    b.at(0, 0.997, -0.185, rx=2)
    b.lathe(
        [(0.044, -0.002), (0.044, 0.004), (0.036, 0.007), (0, 0.007)], "b9bdc0", "steel", seg=26
    )
    b.at()
    # Side covers and tail in one sweep, the seat over them.
    top = flow((0.02, 0.785), (0.20, 0.785), (0.42, 0.815), (0.62, 0.880), (0.88, 0.925))
    low = flow((0.02, 0.610), (0.16, 0.585), (0.36, 0.640), (0.60, 0.775), (0.88, 0.880))
    wide = flow((0.02, 0.080), (0.16, 0.112), (0.40, 0.118), (0.66, 0.092), (0.88, 0.045))

    def cover(p):
        d = hull(p, top, low, wide, (0.03, 0.865), 3.2, 0.012)
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        fold = 0.735 + 0.20 * (z - 0.2)
        return d - 0.006 * np.exp(-(((y - fold) / 0.014) ** 2)) * (x > 0.04)

    b.shape(cover, (0, 0.56, 0.0), (0.14, 0.95, 0.90), 0.0068, "ffffff", "paint", **half)
    top = flow(
        (-0.02, 0.850),
        (0.10, 0.815),
        (0.26, 0.808),
        (0.38, 0.830),
        (0.45, 0.885),
        (0.56, 0.912),
        (0.78, 0.938),
    )
    low = flow((-0.02, 0.790), (0.26, 0.775), (0.42, 0.800), (0.60, 0.865), (0.78, 0.905))
    wide = flow(
        (-0.02, 0.055), (0.08, 0.095), (0.24, 0.138), (0.40, 0.132), (0.60, 0.112), (0.78, 0.078)
    )
    b.shape(
        lambda p: hull(p, top, low, wide, (0.0, 0.765), 3.0, 0.022),
        (0, 0.75, -0.03),
        (0.16, 0.96, 0.80),
        0.0068,
        "141415",
        "leather",
        **half,
    )
    # Tail lamp, plate and the guard they hang from.
    b.at(0, 0.885, 0.868, rx=-20)
    b.box(0.082, 0.032, 0.020, "a3121a", "tail", r=0.008)
    b.at()
    guard(b, R, B, R + 0.045, 12, 100, 0.062, "161718", "plastic", skirt=0.022)
    b.tube(
        [[0, 0.80, 0.80], [0, 0.72, 0.915], [0, 0.590, 0.968]],
        [0.045, 0.04],
        BLACK,
        "plastic",
        sides=8,
        flat=0.30,
    )
    parts.plate(b, 0, 0.560, 1.010, rear=True, w=0.20, h=0.15, tilt=-14)
    with b.both():
        blinker(b, 0.120, 0.745, 0.915, [0.02, 0.750, 0.90])
        # Grab rails.
        b.tube(
            [
                [0.092, 0.815, 0.46],
                [0.135, 0.862, 0.56],
                [0.130, 0.905, 0.74],
                [0.075, 0.945, 0.875],
                [0.040, 0.945, 0.885],
            ],
            [0.011, 0.012, 0.009],
            ALLOY,
            "alloy",
            sides=8,
            n=14,
            flat=1.2,
        )
        spring(b, [0.112, 0.715, 0.50], [0.112, 0.375, 0.640])
        # Swinging arm.
        b.tube(
            [[0.080, 0.365, 0.10], [0.086, 0.345, 0.40], [0.086, 0.318, 0.72]],
            0.021,
            "2b2d2f",
            "steel",
            sides=8,
            flat=1.3,
        )
        # Pegs for two, on their brackets.
        b.tube([[0.105, 0.300, 0.030], [0.205, 0.298, 0.030]], 0.0125, "1b1b1b", "rubber", sides=8)
        b.tube(
            [[0.100, 0.455, 0.40], [0.115, 0.410, 0.395], [0.225, 0.408, 0.395]],
            [0.012, 0.012, 0.013],
            "1b1b1b",
            "rubber",
            sides=8,
        )
        b.tube(
            [[0.09, 0.30, 0.03], [0.09, 0.44, 0.22], [0.10, 0.455, 0.40], [0.07, 0.76, 0.50]],
            0.0105,
            "222426",
            "steel",
            sides=7,
        )
        # The leg guard, bent from one bar.
        b.tube(
            [
                [0.03, 0.700, -0.330],
                [0.200, 0.690, -0.352],
                [0.262, 0.640, -0.352],
                [0.262, 0.440, -0.330],
                [0.215, 0.380, -0.312],
                [0.05, 0.330, -0.262],
            ],
            0.0115,
            "b7bbbe",
            "chrome",
            sides=9,
            n=24,
        )
        b.tube(
            [[0.05, 0.62, -0.10], [0.055, 0.76, 0.30], [0.055, 0.80, 0.60]],
            0.012,
            "202223",
            "steel",
            sides=7,
        )
    b.tube(
        [[0, 0.80, -0.385], [0, 0.55, -0.310], [0, 0.29, -0.225]], 0.019, "1b1d1e", "steel", sides=9
    )
    engine(b)
    exhaust(
        b,
        [
            [0.045, 0.630, -0.200],
            [0.060, 0.570, -0.315],
            [0.065, 0.380, -0.330],
            [0.075, 0.235, -0.230],
            [0.110, 0.205, 0.00],
            [0.140, 0.240, 0.24],
        ],
        [[0.140, 0.240, 0.24], [0.165, 0.315, 0.42], [0.180, 0.405, 0.78]],
        0.045,
    )
    # Chain case on the left, sari guard behind it.
    b.shape(
        lambda p: meet(
            np.abs(p[..., 0] + 0.108) - 0.014,
            _belt(p, (0.36, 0.02, 0.055), (0.315, 0.676, 0.072)),
            0.006,
        ),
        (-0.13, 0.22, -0.06),
        (-0.085, 0.45, 0.77),
        0.009,
        "1a1b1c",
        "plastic",
        error=0.0015,
    )
    for i in range(7):
        s = i / 6
        b.tube(
            [[-0.150, 0.690 - 0.02 * s, 0.42 + 0.26 * s], [-0.150, 0.420, 0.46 + 0.28 * s]],
            0.0042,
            "b7bbbe",
            "chrome",
            sides=5,
        )
    b.tube(
        [
            [-0.110, 0.72, 0.40],
            [-0.150, 0.690, 0.42],
            [-0.150, 0.670, 0.68],
            [-0.150, 0.420, 0.74],
            [-0.150, 0.420, 0.46],
            [-0.150, 0.690, 0.42],
        ],
        0.0062,
        "b7bbbe",
        "chrome",
        sides=6,
    )
    # Side stand, down only when parked.
    b.mesh = "Stand"
    b.tube([[-0.075, 0.270, 0.06], [-0.200, 0.012, -0.02]], 0.0095, "202223", "steel", sides=7)
    b.at(-0.203, 0.008, -0.022)
    b.box(0.055, 0.008, 0.045, "202223", "steel", r=0.002)
    b.at()
    fork(b, R, F, 0.092, 0.905, "ffffff")
    cockpit(b)
    b.mesh = None
    b.place("HubF", 0, R, F)
    b.place("HubR", 0, R, B)
    b.place("SeatR", 0, 0.808, 0.215)
    b.place("SeatP", 0, 0.915, 0.560)
    b.wheels = dict(Wheel=wheel(R, 0.228, 0.104, colour="232527"))
    return b


def parts_label(b, x, y, z):
    """A little chrome badge on the tank."""
    b.tube(
        [[x, y, z - 0.05], [x + 0.002, y - 0.004, z], [x - 0.004, y - 0.012, z + 0.05]],
        [0.003, 0.0065, 0.002],
        "d2d5d7",
        "chrome",
        sides=6,
        flat=0.5,
    )


def _belt(p, a, c):
    """Round two pulleys (y, z, r), straight between."""
    q = p[..., [1, 2]]
    u, v = np.array(a[:2]), np.array(c[:2])
    t = np.clip(((q - u) @ (v - u)) / ((v - u) @ (v - u)), 0, 1)
    return np.linalg.norm(q - u - t[..., None] * (v - u), axis=-1) - (a[2] + (c[2] - a[2]) * t)


def engine(b):
    def crank(p):
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        d = block(p, (0, 0.355, 0.00), (0.085, 0.085, 0.150), 0.045)
        d = join(d, np.maximum(drum(p, 0.350, -0.055, 0.082), x - 0.135), 0.012)
        d = join(d, np.maximum(drum(p, 0.360, 0.070, 0.070), x - 0.118), 0.012)
        d = join(d, block(p, (0, 0.445, 0.05), (0.075, 0.045, 0.085), 0.03), 0.02)
        ring = np.abs(np.hypot(y - 0.350, z + 0.055) - 0.058) - 0.004
        return less(d, np.maximum(ring, 0.131 - x), 0.003)

    b.shape(
        crank, (-0.15, 0.24, -0.17), (0.15, 0.51, 0.18), 0.0085, "77797b", "alloy", error=0.0014
    )
    with b.both():
        for a in np.linspace(0, 2 * np.pi, 7)[:-1]:
            b.at(0.134, 0.350 + 0.071 * np.sin(a), -0.055 + 0.071 * np.cos(a), rz=-90)
            b.lathe([(0.0062, 0), (0.0062, 0.005), (0, 0.006)], "9b9fa2", "steel", seg=6)
        b.at()
    # The barrel's fins, leaning forward, and the head on top.
    a, c = np.array([0, 0.450, -0.080]), np.array([0, 0.690, -0.140])
    lean = np.degrees(np.arctan2(c[2] - a[2], c[1] - a[1]))
    for i in range(12):
        p = a + (c - a) * (i + 0.5) / 12
        big = 0.168 if i < 8 else 0.150
        b.at(*p, rx=lean)
        b.box(big, 0.0065, big * 0.98, "2c2e30", "steel", r=0.003)
    b.at(*((a + c) / 2 - [0, 0.11, 0.0]), rx=lean)
    b.box(0.118, 0.255, 0.118, "232527", "steel", r=0.02)
    b.at(*(c + [0, 0.0, -0.004]), rx=lean)
    b.box(0.128, 0.055, 0.118, "45484a", "alloy", r=0.02, seg=2)
    b.at(0, 0.520, 0.045)
    b.box(0.130, 0.140, 0.150, "151617", "plastic", r=0.03, seg=2)
    b.at()
    # Kick starter and gear lever.
    b.tube(
        [[0.118, 0.36, 0.09], [0.155, 0.40, 0.11], [0.165, 0.52, 0.13], [0.215, 0.535, 0.13]],
        [0.010, 0.010, 0.009],
        "a6abae",
        "steel",
        sides=7,
        n=10,
    )
    b.tube(
        [[-0.13, 0.30, -0.02], [-0.150, 0.300, -0.13], [-0.200, 0.302, -0.135]],
        0.0075,
        "a6abae",
        "steel",
        sides=6,
    )


def exhaust(b, pipe, can, r):
    b.tube(pipe, 0.0185, "a79a8a", "chrome", sides=10, n=26)
    line = np.array(can, float)
    b.tube(line, [0.020, r, r, r * 0.98, r * 0.80], "1c1d1e", "steel", sides=16, n=18)
    d = (line[-1] - line[-2]) / np.linalg.norm(line[-1] - line[-2])
    b.tube([line[-1] - d * 0.02, line[-1] + d * 0.012], r * 0.62, "a9adb0", "chrome", sides=14)
    b.tube([line[-1] + d * 0.011, line[-1] + d * 0.0135], r * 0.40, "060606", "dark", sides=12)
    # Heat shield.
    e = line[-1] - d * 0.30
    side = np.array([0.72, 0.45, 0.0])
    b.tube(
        [e + side * r, line[-1] - d * 0.09 + side * r],
        0.024,
        "b9bdc0",
        "chrome",
        sides=10,
        flat=0.45,
    )


def fork(b, r, z, half, high, colour):
    """All that turns with the handlebars, from here on in a mesh of its own."""
    b.mesh = "Fork"
    slope = np.tan(np.radians(26))
    at = lambda y, back=0.0: z + 0.045 + (y - r) * slope + back
    with b.both():
        b.tube(
            [[half, r - 0.015, z], [half, r + 0.02, z], [half, r + 0.26, at(r + 0.26) - 0.045]],
            [0.024, 0.026, 0.027],
            "2d2f31",
            "alloy",
            sides=12,
        )
        b.tube(
            [[half, r + 0.24, at(r + 0.24) - 0.045], [half, high + 0.02, at(high + 0.02) - 0.045]],
            0.0175,
            "c5c9cc",
            "chrome",
            sides=12,
        )
        b.tube([[half - 0.03, r, z], [half + 0.030, r, z]], 0.013, "9b9fa2", "steel", sides=10)
    for y in (high - 0.02, high - 0.17):
        b.at(0, y - 0.018, at(y) - 0.030, rx=26)
        b.box(half * 2 + 0.05, 0.034, 0.075, "26282a", "alloy", r=0.012, seg=2)
    b.at()
    guard(b, r, z, r + 0.034, 28, 142, 0.066, colour, skirt=0.034, point=0.35)
    # Caliper.
    b.at(-half + 0.012, r + 0.075, z + 0.085, rx=-40)
    b.box(0.045, 0.085, 0.050, "a02a1e", "lacquer", r=0.012, seg=2)
    b.at()
    b.place("Steer", 0, r, at(r))
    b.place("SteerTop", 0, high, at(high))


def cockpit(b):
    """Headlamp in its cowl, dials, bars and what hangs on them."""
    top = flow((-0.64, 0.850), (-0.60, 0.905), (-0.52, 0.965), (-0.44, 1.000))
    low = flow((-0.64, 0.745), (-0.58, 0.728), (-0.44, 0.775))
    wide = flow((-0.64, 0.088), (-0.60, 0.114), (-0.52, 0.124), (-0.44, 0.098))

    def cowl(p):
        d = hull(p, top, low, wide, (-0.622, -0.445), 2.5, 0.018)
        eye = np.sqrt((p[..., 0] / 0.092) ** 2 + ((p[..., 1] - 0.805) / 0.066) ** 2) - 1
        return less(d, np.maximum(eye * 0.066, p[..., 2] + 0.495), 0.004)

    b.shape(
        cowl,
        (0, 0.70, -0.67),
        (0.15, 1.07, -0.43),
        0.0058,
        "ffffff",
        "paint",
        half=True,
        error=0.001,
    )
    parts.lamp(b, 0, 0.805, -0.560, 0.093, 0.067, deep=0.05)
    lens(b, 0, 0.805, -0.604, 0.090, 0.064, 0.026, tilt=4)
    # Smoked screen.
    s, t = np.meshgrid(np.linspace(-1, 1, 13), np.linspace(0, 1, 7))
    p = np.stack(
        [
            s * (0.092 - 0.030 * t**2),
            0.925 + 0.150 * t - 0.02 * s**2,
            -0.565 + 0.095 * t + 0.050 * s**2,
        ],
        2,
    )
    b.grid(p, "0c0d0f", "gloss", flip=True)
    b.grid(p + [0, -0.002, 0.004], "0c0d0f", "gloss")
    b.at(0, 0.985, -0.462, rx=52)
    b.box(0.165, 0.030, 0.090, BLACK, "plastic", r=0.012, seg=2)
    for x, r in ((-0.035, 0.034), (0.042, 0.026)):
        b.at(x, 0.9985, -0.4455, rx=52)
        b.lathe([(r, 0), (r - 0.003, 0.003)], "8f9294", "chrome", seg=18)
        b.disc(r - 0.002, 0.001, "101317", "gloss", seg=18)
        b.tube(
            [[0, 0.002, 0], [r * 0.5, 0.002, -r * 0.55]],
            0.0012,
            "e2502c",
            "dial",
            sides=3,
            caps=False,
        )
    b.at()
    bar = [
        [-0.225, 1.030, -0.352],
        [-0.120, 1.000, -0.400],
        [-0.055, 0.965, -0.412],
        [0.055, 0.965, -0.412],
        [0.120, 1.000, -0.400],
        [0.225, 1.030, -0.352],
    ]
    b.tube(bar, 0.0112, "b7bbbe", "chrome", sides=9, n=30)
    with b.both():
        grip(b, [[0.225, 1.030, -0.352], [0.345, 1.022, -0.300]])
        b.at(0.212, 1.030, -0.360, ry=24)
        b.box(0.045, 0.038, 0.042, BLACK, "plastic", r=0.010, seg=2)
        b.at()
        b.tube(
            [[0.205, 1.022, -0.385], [0.260, 1.016, -0.390], [0.345, 1.004, -0.345]],
            [0.007, 0.006, 0.005],
            "b9bdc0",
            "steel",
            sides=6,
            n=8,
            flat=0.7,
        )
        looking(b, 0.290, 1.215, -0.395, [0.190, 1.045, -0.375])
        blinker(b, 0.190, 0.800, -0.505, [0.10, 0.800, -0.500])
        b.tube(
            [
                [0.205, 1.015, -0.375],
                [0.150, 0.980, -0.480],
                [0.06, 0.900, -0.450],
                [0.045, 0.74, -0.42],
            ],
            0.0045,
            "111111",
            "rubber",
            sides=5,
            n=14,
        )
    b.at()


# The scooter -------------------------------------------------------------------------------------


def scooter():
    b = Build("Scooter", reach=0.35)
    R, F, B = 0.236, -0.627, 0.627
    half = dict(half=True, error=0.0011)

    def apron(p):
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        # The shield in front of the knees leans back towards its top.
        mid = -0.345 - 0.125 * (y - 0.35) - 0.10 * (x / 0.2) ** 2 * -0.6
        wide = (
            0.150
            + 0.065 * np.clip((y - 0.28) / 0.30, 0, 1)
            - 0.10 * np.clip((y - 0.70) / 0.24, 0, 1) ** 1.6
        )
        shield = meet(
            meet(np.abs(z - mid) - 0.020, x - wide, 0.018), np.abs(y - 0.61) - 0.315, 0.03
        )
        # The nose, from the lamps' shoulders down over the wheel.
        # Lower half set back a little under the crease that runs round from lamp to lamp.
        x = x + 0.007 * np.clip((0.70 - y) / 0.012, 0, 1)
        nose = (
            np.sqrt(
                (x / (0.128 - 0.05 * np.clip((0.55 - y) / 0.25, 0, 1))) ** 2.4
                + ((z + 0.36) / (0.165 + 0.06 * np.clip((y - 0.5) / 0.2, 0, 1))) ** 2
            )
            - 1
        )
        nose = meet(
            nose * 0.11,
            np.maximum(
                0.440 + 0.55 * np.maximum(-0.42 - z, 0) - y,
                y - 0.90 + 0.9 * np.maximum(-0.40 - z, 0),
            ),
            0.025,
        )
        nose = np.maximum(nose, z + 0.34)
        d = join(shield, nose, 0.030)
        return less(d, drum(p, R, F, R + 0.045), 0.01)

    b.shape(apron, (0, 0.28, -0.66), (0.23, 0.95, -0.28), 0.0068, "ffffff", "paint", **half)
    # Intake with its slats under the crease, a chrome badge over it.
    for i in range(2):
        b.at(0, 0.600 - 0.030 * i, -0.561 + 0.016 * i, rx=-20)
        b.box(0.105 - 0.012 * i, 0.011, 0.012, "121313", "plastic", r=0.004)
    b.at()
    b.tube(
        [[-0.030, 0.800, -0.505], [0, 0.795, -0.516], [0.030, 0.800, -0.505]],
        [0.002, 0.006, 0.002],
        "d2d5d7",
        "chrome",
        sides=6,
    )
    # Inner lining with its glove box and hook, then the floor.
    inner = lambda p: meet(
        meet(
            np.abs(p[..., 2] + 0.318 + 0.125 * (p[..., 1] - 0.35)) - 0.022,
            np.abs(p[..., 0]) - 0.140 + 0.15 * np.clip(p[..., 1] - 0.72, 0, 1),
            0.02,
        ),
        np.abs(p[..., 1] - 0.60) - 0.27,
        0.03,
    )
    b.shape(inner, (0, 0.30, -0.45), (0.16, 0.90, -0.26), 0.009, "1b1c1d", "plastic", **half)
    b.at(0, 0.700, -0.335)
    b.box(0.035, 0.030, 0.040, "b9bdc0", "steel", r=0.008)
    b.at()

    def floor(p):
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        return meet(
            meet(np.abs(y - 0.300) - 0.040, x - 0.158, 0.02), np.abs(z + 0.10) - 0.255, 0.03
        )

    b.shape(floor, (0, 0.24, -0.37), (0.17, 0.35, 0.17), 0.009, "ffffff", "paint", **half)
    b.at(0, 0.338, -0.105)
    b.box(0.270, 0.006, 0.360, "151616", "rubber", r=0.003)
    for x in np.linspace(-0.11, 0.11, 8):
        b.at(x, 0.344, -0.105)
        b.box(0.012, 0.005, 0.330, "1d1e1e", "rubber", r=0.002)
    b.at()
    top = flow((0.08, 0.720), (0.30, 0.735), (0.60, 0.785), (0.88, 0.835))
    low = flow((0.08, 0.300), (0.16, 0.320), (0.30, 0.440), (0.55, 0.560), (0.88, 0.735))
    wide = flow((0.08, 0.112), (0.18, 0.148), (0.40, 0.172), (0.62, 0.150), (0.88, 0.062))

    def rear(p):
        y, z = p[..., 1], p[..., 2]
        d = hull(p, top, low, wide, (0.085, 0.870), 2.9, 0.030)
        fold = 0.560 + 0.27 * (z - 0.1)
        d = d - 0.007 * np.exp(-(((y - fold) / 0.016) ** 2)) * np.clip((z - 0.16) / 0.10, 0, 1)
        return less(d, drum(p, R, B, R + 0.050), 0.01)

    b.shape(rear, (0, 0.27, 0.05), (0.19, 0.86, 0.90), 0.0072, "ffffff", "paint", **half)
    top = flow((0.06, 0.775), (0.16, 0.795), (0.34, 0.798), (0.46, 0.825), (0.78, 0.865))
    low = flow((0.06, 0.715), (0.40, 0.735), (0.78, 0.805))
    wide = flow((0.06, 0.080), (0.16, 0.135), (0.34, 0.158), (0.55, 0.142), (0.78, 0.092))
    b.shape(
        lambda p: hull(p, top, low, wide, (0.075, 0.775), 3.0, 0.024),
        (0, 0.70, 0.04),
        (0.18, 0.89, 0.80),
        0.0072,
        "151516",
        "leather",
        **half,
    )
    # Lamps across the tail.
    tail = lambda p: meet(
        np.maximum(rear(p) - 0.004, -(rear(p) + 0.012)),
        np.maximum(0.800 - p[..., 2], np.abs(p[..., 1] - 0.785 + 0.05 * np.abs(p[..., 0])) - 0.026),
        0.003,
    )
    b.shape(
        tail,
        (0, 0.74, 0.78),
        (0.10, 0.83, 0.90),
        0.005,
        lambda p, n, uv: np.where(p[:, :1] > 0.047, [[0.80, 0.42, 0.09]], [[0.64, 0.07, 0.10]]),
        "tail",
        **half,
    )
    b.tube(
        [[0, 0.70, 0.86], [0, 0.60, 0.905], [0, 0.52, 0.928]],
        [0.05, 0.05],
        BLACK,
        "plastic",
        sides=8,
        flat=0.28,
    )
    parts.plate(b, 0, 0.500, 0.962, rear=True, w=0.20, h=0.15, tilt=-12)
    with b.both():
        b.tube(
            [
                [0.105, 0.770, 0.52],
                [0.170, 0.820, 0.62],
                [0.150, 0.860, 0.80],
                [0.070, 0.885, 0.905],
                [0, 0.888, 0.915],
            ],
            [0.011, 0.012, 0.010],
            ALLOY,
            "alloy",
            sides=8,
            n=16,
        )
        blinker(b, 0.128, 0.690, -0.505, [0.10, 0.690, -0.480])
        b.tube([[0.11, 0.326, 0.42], [0.225, 0.326, 0.42]], 0.0125, "1b1b1b", "rubber", sides=7)
        b.tube(
            [
                [0.06, 0.34, -0.36],
                [0.215, 0.36, -0.39],
                [0.240, 0.42, -0.40],
                [0.236, 0.56, -0.415],
                [0.17, 0.60, -0.42],
            ],
            0.0095,
            "b7bbbe",
            "chrome",
            sides=8,
            n=18,
        )
    # Engine and drive on the left of the wheel, muffler on the right.
    b.shape(
        lambda p: meet(
            np.abs(p[..., 0] + 0.105) - 0.040,
            _belt(p, (0.285, 0.18, 0.095), (0.240, 0.627, 0.085)),
            0.02,
        ),
        (-0.16, 0.12, 0.05),
        (-0.05, 0.42, 0.74),
        0.0095,
        "55585a",
        "alloy",
        error=0.0014,
    )
    b.at(0, 0.26, 0.28)
    b.box(0.150, 0.170, 0.220, "2a2c2e", "steel", r=0.03, seg=2)
    b.at()
    exhaust(
        b,
        [[0.05, 0.20, 0.20], [0.100, 0.175, 0.30], [0.130, 0.215, 0.42]],
        [[0.130, 0.215, 0.42], [0.145, 0.260, 0.52], [0.155, 0.345, 0.82]],
        0.050,
    )
    spring(b, [-0.100, 0.560, 0.60], [-0.100, 0.330, 0.690], r=0.028, turns=6)
    guard(b, R, B, R + 0.034, 10, 120, 0.058, "151617", "plastic", skirt=0.02)
    b.mesh = "Stand"
    for x in (-0.13, 0.13):
        b.tube(
            [[x * 0.6, 0.21, 0.30], [x, 0.012, 0.36], [x * 1.15, 0.008, 0.42]],
            0.009,
            "202223",
            "steel",
            sides=7,
        )
    b.mesh = "Fork"
    slope = np.tan(np.radians(17))
    at = lambda y: F + 0.040 + (y - R) * slope
    with b.both():
        b.tube(
            [
                [0.058, R + 0.33, at(R + 0.33)],
                [0.066, R + 0.15, at(R + 0.15) - 0.02],
                [0.066, R, F],
            ],
            [0.018, 0.021, 0.020],
            "2b2d2f",
            "steel",
            sides=9,
        )
    b.tube([[0, 0.50, at(0.50)], [0, 0.99, at(0.99)]], 0.022, "202223", "steel", sides=9)
    guard(b, R, F, R + 0.026, 32, 158, 0.062, "ffffff", skirt=0.036, point=0.45)
    top = flow((-0.56, 0.985), (-0.50, 1.045), (-0.40, 1.062), (-0.28, 1.040))
    low = flow((-0.56, 0.930), (-0.48, 0.912), (-0.36, 0.935), (-0.28, 0.985))
    wide = flow((-0.56, 0.085), (-0.48, 0.140), (-0.38, 0.150), (-0.28, 0.090))

    def cowl(p):
        x = np.abs(p[..., 0])
        d = hull(p, top, low, wide, (-0.545, -0.290), 2.7, 0.025)
        arm = (
            np.linalg.norm(
                np.stack(
                    [p[..., 1] - 1.002, (p[..., 2] + 0.350 - 0.30 * np.maximum(x - 0.13, 0)) * 0.8],
                    -1,
                ),
                axis=-1,
            )
            - 0.028
        )
        d = join(d, np.maximum(arm, x - 0.205), 0.02)
        eye = np.sqrt((p[..., 0] / 0.098) ** 2 + ((p[..., 1] - 0.975) / 0.040) ** 2) - 1
        return less(d, np.maximum(eye * 0.04, p[..., 2] + 0.495), 0.004)

    b.shape(cowl, (0, 0.89, -0.57), (0.21, 1.08, -0.27), 0.0062, "ffffff", "paint", **half)
    parts.lamp(b, 0, 0.975, -0.520, 0.098, 0.040, deep=0.022)
    lens(b, 0, 0.975, -0.522, 0.097, 0.040, 0.018)
    b.at(0, 1.052, -0.365, rx=24)
    b.box(0.150, 0.012, 0.075, "0d0f11", "gloss", r=0.004)
    for x in (-0.035, 0.035):
        b.at(x, 1.066, -0.365, rx=24)
        b.lathe([(0.028, 0), (0.026, 0.002), (0, 0.002)], "1a1e22", "gloss", seg=16)
        b.tube(
            [[0, 0.003, 0], [0.012, 0.003, -0.015]], 0.0012, "e2502c", "dial", sides=3, caps=False
        )
    b.at()
    with b.both():
        grip(b, [[0.205, 1.005, -0.328], [0.325, 1.000, -0.290]])
        b.tube(
            [[0.190, 1.000, -0.360], [0.245, 0.994, -0.365], [0.325, 0.985, -0.328]],
            [0.007, 0.006, 0.005],
            "b9bdc0",
            "steel",
            sides=6,
            n=8,
            flat=0.7,
        )
        looking(b, 0.275, 1.205, -0.375, [0.165, 1.030, -0.365], round_=True)
    b.mesh = None
    b.place("Steer", 0, R, at(R))
    b.place("SteerTop", 0, 0.99, at(0.99))
    b.place("HubF", 0, R, F)
    b.place("HubR", 0, R, B)
    b.place("SeatR", 0, 0.795, 0.235)
    b.place("SeatP", 0, 0.840, 0.560)
    b.wheels = dict(Wheel=wheel(R, 0.155, 0.098, spokes=5, colour="3a3c3e", disc=0.085))
    return b


if __name__ == "__main__":
    import sys

    for one, name in ((moto, "Moto"), (scooter, "Scooter")):
        one().save(f"{sys.argv[1]}/{name}.glb", middle=3500, far=600)

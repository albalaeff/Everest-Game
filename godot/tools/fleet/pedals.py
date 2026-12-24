"""Roadster and Trishaw: the black bicycle with rod brakes that has carried Kathmandu's milk, post
and vegetables for eighty years, and the rickshaw built round the front half of one, its hood folded
over two passengers."""

import numpy as np
import parts
from bikes import guard
from kit import Build

R = 0.345
BLACK, STEEL, CHROME = "17181a", "8f9497", "c3c7ca"
CRANK, PEDAL = 0.165, 0.115


def wheel(wide=0.036, spokes=32):
    """28 inches of rim on thin crossed spokes."""
    w = parts.Wheel("Wheel", R)
    h, rim = wide / 2, R - 0.036
    a = np.linspace(-1.9, 1.9, 13)
    w.at(rz=-90)
    w.lathe(
        [(R - h + np.cos(t) * h, np.sin(t) * h) for t in a], "1a1a1b", "tyre", seg=48, value=1.2
    )
    w.lathe(
        [
            (rim + 0.016, -h * 0.80),
            (rim, -h * 0.86),
            (rim - 0.009, -h * 0.45),
            (rim - 0.011, 0),
            (rim - 0.009, h * 0.45),
            (rim, h * 0.86),
            (rim + 0.016, h * 0.80),
        ],
        CHROME,
        "chrome",
        seg=48,
        flip=True,
        bend=60,
    )
    hub = [(0, -0.055), (0.007, -0.055), (0.009, -0.036), (0.024, -0.034), (0.024, -0.031)]
    hub += [(0.013, -0.027)]
    w.lathe([*hub, *[(r, -y) for r, y in reversed(hub)]], STEEL, "steel", seg=14)
    w.at()
    for i in range(spokes):
        side, lead = (1, -1)[i % 2], (1, -1)[i // 2 % 2]
        out = 2 * np.pi * i / spokes
        root = out + lead * 1.05
        w.tube(
            [
                [side * 0.032, np.sin(root) * 0.021, np.cos(root) * 0.021],
                [side * 0.002, np.sin(out) * (rim - 0.008), np.cos(out) * (rim - 0.008)],
            ],
            0.0016,
            "b4b8ba",
            "steel",
            sides=3,
            caps=False,
        )
    return w


def front(b, z, colour):
    """Fork, guard, lamp and the swept bars: all that turns with the hands. The axle stands at z."""
    b.mesh = "Fork"
    slope = np.tan(np.radians(22))
    at = lambda y: z + 0.055 + (y - R) * slope
    with b.both():
        b.tube(
            [
                [0.052, R, z],
                [0.050, R + 0.10, z + 0.018],
                [0.044, R + 0.25, at(R + 0.25) - 0.006],
                [0.030, R + 0.335, at(R + 0.335)],
            ],
            [0.0085, 0.011, 0.013, 0.014],
            colour,
            "lacquer",
            sides=9,
            n=12,
            flat=1.25,
        )
        # Bars that come back to a straight-backed rider, and the brake rod under them.
        top = at(1.035)
        b.tube(
            [
                [0.0, 1.035, top - 0.030],
                [0.10, 1.040, top - 0.034],
                [0.215, 1.045, top + 0.010],
                [0.262, 1.030, top + 0.100],
                [0.270, 1.005, top + 0.215],
            ],
            0.0112,
            CHROME,
            "chrome",
            sides=9,
            n=20,
        )
        b.tube(
            [[0.2715, 1.009, top + 0.125], [0.273, 1.002, top + 0.235]],
            0.0165,
            "26211c",
            "rubber",
            sides=10,
        )
        b.tube(
            [[0.265, 0.985, top + 0.205], [0.245, 1.005, top + 0.090], [0.20, 1.018, top + 0.012]],
            [0.0055, 0.006, 0.0045],
            CHROME,
            "chrome",
            sides=6,
            n=9,
            flat=0.8,
        )
        b.tube(
            [[0.20, 1.018, top + 0.012], [0.05, 1.010, top - 0.030], [0.028, 0.995, top - 0.040]],
            0.0038,
            CHROME,
            "chrome",
            sides=5,
        )
        # Stays of the guard.
        for a in (40, 118):
            t = np.radians(a)
            b.tube(
                [
                    [0.050, R, z],
                    [0.032, R + np.sin(t) * (R + 0.016), z - np.cos(t) * -(R + 0.016)],
                ],
                0.0026,
                STEEL,
                "steel",
                sides=4,
                caps=False,
            )
    b.tube(
        [[0, 0.99, at(0.99) - 0.026], [0, 0.745, at(0.745) - 0.030]],
        0.0036,
        CHROME,
        "chrome",
        sides=5,
    )
    b.tube([[0, 0.86, at(0.86)], [0, 1.040, at(1.040) - 0.010]], 0.0125, CHROME, "chrome", sides=10)
    b.tube(
        [[0, 1.035, at(1.035)], [0, 1.036, at(1.035) - 0.040]], 0.0145, CHROME, "chrome", sides=9
    )
    guard(b, R, z, R + 0.022, 12, 142, 0.034, colour, "lacquer", skirt=0.016, thick=0.002)
    # A bell on the right, a lamp nobody has found a bulb for in years.
    b.at(0.155, 1.066, at(1.035) - 0.020)
    b.ball(0.026, 0.017, 0.026, CHROME, "chrome", sides=14, rings=8)
    b.at(0, 0.905, at(0.905) - 0.085, rx=-90)
    b.lathe(
        [(0, -0.050), (0.020, -0.046), (0.036, -0.022), (0.040, 0.004), (0.037, 0.007)],
        CHROME,
        "chrome",
        seg=18,
    )
    b.disc(0.036, 0.005, "8f9698", "bowl", seg=18)
    b.at()
    b.tube([[0, 0.905, at(0.905) - 0.045], [0, 0.890, at(0.89)]], 0.006, STEEL, "steel", sides=6)
    b.mesh = None
    b.place("Steer", 0, R, at(R))
    b.place("SteerTop", 0, 1.0, at(1.0))
    return at


def saddle(b, y, z):
    """Leather on two coils, the nose towards the bars. Its top is at y."""

    def hide(p):
        x, h, d = np.abs(p[..., 0]), p[..., 1] - y, p[..., 2] - z
        half = np.interp(d, [-0.155, -0.10, 0.0, 0.07, 0.115], [0.016, 0.024, 0.055, 0.098, 0.092])
        top = 0.0 - 0.55 * np.maximum(x - half * 0.55, 0) ** 1.4 * 2 + 0.10 * np.maximum(d, 0)
        side = np.sqrt((x / half) ** 2 + (np.maximum(np.abs(d + 0.02) - 0.115, 0) / 0.030) ** 2) - 1
        lid = np.maximum(h - top, top - 0.010 - 0.030 * (x / half) ** 3 - h)
        return np.maximum(lid, side * 0.05)

    b.shape(
        hide,
        (-0.115, y - 0.075, z - 0.175),
        (0.115, y + 0.03, z + 0.15),
        0.0052,
        "3a2417",
        "leather",
        error=0.0012,
    )
    with b.both():
        t = np.linspace(0, 1, 46)
        w = t * 5 * 2 * np.pi
        b.tube(
            np.stack(
                [
                    0.055 + np.cos(w) * 0.017,
                    y - 0.080 + 0.066 * t,
                    z + 0.070 + np.sin(w) * 0.017,
                ],
                1,
            ),
            0.0028,
            STEEL,
            "steel",
            sides=5,
            caps=False,
        )
        b.tube(
            [
                [0.055, y - 0.080, z + 0.07],
                [0.030, y - 0.078, z - 0.01],
                [0.010, y - 0.03, z - 0.14],
            ],
            0.0045,
            STEEL,
            "steel",
            sides=5,
        )


def slab(b, at, size, colour, stuff, lean=0.0, **kw):
    """A box about its own middle."""
    t = np.radians(lean)
    b.at(at[0], at[1] - np.cos(t) * size[1] / 2, at[2] - np.sin(t) * size[1] / 2, rx=lean)
    b.box(*size, colour, stuff, **kw)
    b.at()


def cranks(b, y, z, teeth=0.092):
    """Chain ring, cranks and pedals, the left one down. They turn together about (y, z)."""
    b.mesh = "Crank"
    b.at(0.040, y, z, rz=-90)
    b.lathe(
        [(teeth - 0.012, -0.002), (teeth, -0.0015), (teeth, 0.0015), (teeth - 0.012, 0.002)],
        STEEL,
        "steel",
        seg=40,
    )
    b.at()
    for i in range(5):
        a = i * 2 * np.pi / 5
        b.tube(
            [
                [0.040, y, z],
                [0.040, y + np.sin(a) * (teeth - 0.008), z + np.cos(a) * (teeth - 0.008)],
            ],
            0.006,
            STEEL,
            "steel",
            sides=5,
            flat=0.5,
        )
    b.tube([[-0.062, y, z], [0.062, y, z]], 0.011, STEEL, "steel", sides=10)
    for s in (1, -1):
        b.tube(
            [[s * 0.060, y, z], [s * 0.070, y + s * CRANK, z]],
            [0.010, 0.0075],
            CHROME,
            "chrome",
            sides=8,
        )
        slab(b, (s * PEDAL, y + s * CRANK, z), (0.078, 0.024, 0.034), "1b1b1b", "rubber", r=0.004)
        b.tube(
            [[s * 0.066, y + s * CRANK, z], [s * 0.160, y + s * CRANK, z]],
            0.005,
            STEEL,
            "steel",
            sides=6,
        )
    b.mesh = None
    b.place("Pedals", 0, y, z)


def chain(b, a, c, ra, rc, x):
    """The two runs of the chain between the ring at a and the sprocket at c, both (y, z)."""
    for s in (1, -1):
        b.tube(
            [[x, a[0] + s * ra, a[1]], [x, c[0] + s * rc, c[1]]],
            0.0042,
            "4a4643",
            "steel",
            sides=4,
            caps=False,
            flat=0.6,
        )


def roadster():
    b = Build("Roadster", reach=0.30)
    F, B = -0.56, 0.56
    y, z = 0.290, 0.095  # bottom bracket
    front_at = front(b, F, BLACK)
    head, foot = np.array([0, 0.865, front_at(0.865)]), np.array([0, 0.715, front_at(0.715)])
    lug = np.array([0, 0.795, 0.288])
    bar = lambda line, r=0.0142: b.tube(line, r, BLACK, "lacquer", sides=10)
    b.tube([foot - [0, 0.012, 0.004], head + [0, 0.012, 0.004]], 0.0185, BLACK, "lacquer", sides=12)
    bar([foot + [0, 0.018, 0.008], [0, y, z]], 0.0155)
    bar([head - [0, 0.018, 0.007], lug])
    bar([[0, y, z], lug + [0, 0.012, 0.004]], 0.0155)
    b.tube([lug, [0, 0.868, 0.312]], 0.0125, CHROME, "chrome", sides=10)
    b.at(0, y, z, rz=90)
    b.lathe([(0, -0.036), (0.020, -0.036), (0.020, 0.036), (0, 0.036)], BLACK, "lacquer", seg=14)
    b.at()
    with b.both():
        b.tube(
            [[0.016, y, z + 0.01], [0.042, 0.305, 0.27], [0.060, R, B]],
            0.0095,
            BLACK,
            "lacquer",
            sides=8,
            n=8,
        )
        b.tube(
            [[0.012, 0.785, 0.288], [0.040, 0.72, 0.325], [0.060, R, B]],
            0.0075,
            BLACK,
            "lacquer",
            sides=8,
            n=10,
        )
        # The carrier: a tray of bars on four stays.
        b.tube([[0.066, R, B], [0.066, 0.742, 0.690]], 0.0055, STEEL, "steel", sides=6)
        b.tube([[0.066, R, B], [0.066, 0.742, 0.500]], 0.0055, STEEL, "steel", sides=6)
        b.tube(
            [
                [0.020, 0.752, 0.300],
                [0.066, 0.745, 0.40],
                [0.066, 0.745, 0.80],
                [0.030, 0.745, 0.835],
                [0, 0.745, 0.838],
            ],
            0.006,
            STEEL,
            "steel",
            sides=6,
            n=14,
        )
        for a in (28, 70):
            t = np.radians(a)
            b.tube(
                [[0.055, R, B], [0.036, R + np.sin(t) * (R + 0.014), B + np.cos(t) * (R + 0.014)]],
                0.0026,
                STEEL,
                "steel",
                sides=4,
                caps=False,
            )
    for x in (-0.028, 0, 0.028):
        b.tube([[x, 0.745, 0.39], [x, 0.745, 0.825]], 0.0042, STEEL, "steel", sides=5)
    for d in (0.40, 0.56, 0.72):
        b.tube([[-0.066, 0.743, d], [0.066, 0.743, d]], 0.0042, STEEL, "steel", sides=5)
    guard(b, R, B, R + 0.022, 8, 168, 0.034, BLACK, "lacquer", skirt=0.016, thick=0.002)
    # A white patch and a red eye on the tail of the guard.
    t = np.radians(20)
    b.at(0, R + np.sin(t) * (R + 0.030), B + np.cos(t) * (R + 0.030), rx=70)
    b.disc(0.021, 0.004, "8e1712", "plastic", seg=16)
    b.lathe([(0.021, 0.004), (0.023, 0), (0.021, -0.004)], CHROME, "chrome", seg=16)
    b.at()
    # Half a case over the upper run of the chain.
    s = np.linspace(0, 1, 12)
    up = 0.398 - 0.030 * s + 0.018 * np.sin(np.pi * s)
    line = np.stack([np.full(12, 0.062), up, z - 0.085 + (B - z + 0.02) * s], 1)
    side = np.stack([line - [0.0, 0.046, 0], line, line - [0.030, 0, 0]], 0)
    b.grid(side, BLACK, "lacquer", both=True)
    chain(b, (y, z), (R, B), 0.090, 0.034, 0.040)
    cranks(b, y, z)
    saddle(b, 0.905, 0.335)
    b.mesh = "Stand"
    for x in (-0.13, 0.13):
        b.tube([[x * 0.55, R - 0.02, B], [x, 0.010, B + 0.05]], 0.0075, STEEL, "steel", sides=6)
    b.tube([[-0.13, 0.010, B + 0.05], [0.13, 0.010, B + 0.05]], 0.0075, STEEL, "steel", sides=6)
    b.mesh = None
    b.place("HubF", 0, R, F)
    b.place("HubR", 0, R, B)
    b.place("SeatR", 0, 0.900, 0.335)
    b.wheels = dict(Wheel=wheel())
    return b


def flower(b, r, colours):
    """Three rings of painted petals, one over the other."""
    a = np.linspace(0, 2 * np.pi, 97)
    for i, (part, petals, colour) in enumerate(
        zip((1, 0.72, 0.36), (8, 8, 6), colours, strict=True)
    ):
        q = r * part * (0.80 + 0.20 * np.abs(np.cos(a * petals / 2)))
        rim = np.stack([np.sin(a) * q, np.full(97, 0.0010 * (i + 1)), np.cos(a) * q], 1)
        b.grid(np.stack([rim, rim * [0, 1, 0]]), colour, "lacquer", wrap=True)


def trishaw():
    b = Build("Trishaw", reach=0.45)
    F, B, W = -0.92, 0.72, 0.49
    y, z = 0.290, -0.265
    paint, trim, iron = "ffffff", "d9a520", "2a2d30"
    front_at = front(b, F, "1d4f86")
    head, foot = np.array([0, 0.865, front_at(0.865)]), np.array([0, 0.715, front_at(0.715)])
    lug = np.array([0, 0.795, -0.072])
    bar = lambda line, r=0.0155, **k: b.tube(line, r, "1d4f86", "lacquer", sides=10, **k)
    b.tube(
        [foot - [0, 0.012, 0.004], head + [0, 0.012, 0.004]], 0.0195, "1d4f86", "lacquer", sides=12
    )
    bar([foot + [0, 0.018, 0.008], [0, y, z]], 0.017)
    bar([head - [0, 0.018, 0.007], lug])
    bar([[0, y, z], lug + [0, 0.012, 0.004]], 0.017)
    b.tube([lug, [0, 0.868, -0.048]], 0.0125, CHROME, "chrome", sides=10)
    b.at(0, y, z, rz=90)
    b.lathe([(0, -0.036), (0.020, -0.036), (0.020, 0.036), (0, 0.036)], "1d4f86", "lacquer", seg=14)
    b.at()
    with b.both():
        # Two long rails carry the bench. The frame of the cycle is welded between them.
        b.tube(
            [[0.014, y, z + 0.01], [0.20, 0.335, 0.03], [0.36, 0.345, 0.20], [0.36, 0.345, 1.00]],
            0.0155,
            iron,
            "lacquer",
            sides=9,
            n=18,
        )
        b.tube(
            [[0.012, 0.785, -0.070], [0.17, 0.60, 0.03], [0.33, 0.365, 0.14]],
            0.0105,
            iron,
            "lacquer",
            sides=8,
            n=10,
        )
        for d in (0.505, 0.870):
            b.tube(
                [[0.36, 0.345, d], [0.41, 0.52, d], [0.42, 0.70, d]],
                0.012,
                iron,
                "lacquer",
                sides=8,
                n=8,
            )
        # Leaf springs over the axle.
        for i, long in enumerate((0.27, 0.19, 0.11)):
            t = np.linspace(-1, 1, 9)
            leaf = np.stack(
                [
                    np.full(9, 0.36),
                    0.352 - 0.012 * i - 0.030 * (1 - (t * long / 0.27) ** 2),
                    B + t * long,
                ],
                1,
            )
            b.tube(leaf, 0.010, "3b3d3f", "steel", sides=6, flat=0.45)
    for s in (-1, 1):
        b.at(s * W, 0, 0)
        guard(b, R, B, R + 0.030, 14, 166, 0.056, paint, "paint", skirt=0.022, thick=0.003)
        b.at()
        for a in (30, 90, 150):
            t = np.radians(a)
            b.tube(
                [
                    [s * 0.40, 0.52, B + np.cos(t) * 0.24],
                    [s * W, R + np.sin(t) * (R + 0.026), B + np.cos(t) * (R + 0.026)],
                ],
                0.005,
                iron,
                "lacquer",
                sides=5,
            )
    b.tube([[-W, R, B], [W, R, B]], 0.0125, STEEL, "steel", sides=10)
    chain(b, (y, z), (R, B), 0.090, 0.045, 0.040)
    # Footwell: planks bound with tin, a rail at the driver's back.
    slab(b, (0, 0.358, 0.300), (0.78, 0.022, 0.44), "6b4a2c", "canvas", r=0.004)
    slab(b, (0, 0.371, 0.300), (0.70, 0.005, 0.38), "232323", "rubber", r=0.002)
    slab(b, (0, 0.360, 0.076), (0.80, 0.034, 0.010), CHROME, "chrome", r=0.003)
    # The box under the bench, painted all over, a flower on each of its fields.
    slab(b, (0, 0.560, 0.690), (0.84, 0.330, 0.400), paint, "paint", r=0.018, seg=2)
    for x, field in ((-0.27, "c22b36"), (0.0, "e3b43a"), (0.27, "2b7d5a")):
        slab(b, (x, 0.560, 0.4885), (0.225, 0.235, 0.006), field, "lacquer", r=0.003)
        b.at(x, 0.560, 0.4855, rx=-90)
        flower(
            b, 0.080, ("f1ead8", "c22b36" if x >= 0 else "e3b43a", "2b7d5a" if x <= 0 else "e3b43a")
        )
        b.at()
    with b.both():
        b.tube(
            [[0.40, 0.735, 0.470], [0.425, 0.735, 0.500], [0.425, 0.735, 0.905]],
            0.011,
            trim,
            "lacquer",
            sides=8,
            n=10,
        )
        # Arm rests, brass knobs on their ends.
        b.tube(
            [
                [0.445, 0.70, 0.52],
                [0.455, 0.90, 0.48],
                [0.455, 0.955, 0.54],
                [0.455, 0.960, 0.86],
                [0.44, 0.98, 0.94],
            ],
            0.0125,
            CHROME,
            "chrome",
            sides=9,
            n=22,
        )
        b.at(0.455, 0.905, 0.468)
        b.ball(0.018, 0.018, 0.018, "c79a3a", "chrome", sides=12, rings=8)
        b.at()
        b.tube([[0.446, 0.73, 0.70], [0.455, 0.955, 0.70]], 0.008, CHROME, "chrome", sides=7)
    seat = lambda p: np.maximum(
        np.abs(p[..., 1] - 0.765)
        - 0.038
        + 0.010 * np.cos(p[..., 0] * 2 * np.pi / 0.42) ** 8
        + 0.02 * (np.abs(p[..., 2] - 0.665) / 0.22) ** 6,
        np.maximum(np.abs(p[..., 0]) - 0.415, np.abs(p[..., 2] - 0.665) - 0.215),
    )
    b.shape(seat, (-0.43, 0.71, 0.43), (0.43, 0.82, 0.90), 0.010, "8c1f2b", "leather", error=0.0015)
    back = lambda p: np.maximum(
        np.abs(p[..., 2] - 0.905 - 0.16 * (p[..., 1] - 0.80))
        - 0.034
        + 0.010 * np.cos(p[..., 0] * 2 * np.pi / 0.28) ** 8,
        np.maximum(np.abs(p[..., 0]) - 0.415, np.abs(p[..., 1] - 1.020) - 0.225),
    )
    b.shape(back, (-0.43, 0.78, 0.84), (0.43, 1.26, 1.04), 0.010, "8c1f2b", "leather", error=0.0015)
    slab(b, (0, 1.010, 0.985), (0.86, 0.470, 0.022), paint, "paint", lean=9, r=0.008, seg=2)
    slab(b, (0, 1.010, 0.997), (0.60, 0.330, 0.006), "f0e6cf", "lacquer", lean=9, r=0.003)
    b.at(0, 1.010, 1.000, rx=99)
    flower(b, 0.140, ("2b7d5a", "e3b43a", "c22b36"))
    b.at()
    with b.both():
        b.at(0.34, 0.640, 0.889, rx=90)
        b.lathe([(0.026, 0), (0.024, 0.008), (0, 0.010)], "8e1712", "plastic", seg=16)
        b.at()
    # The hood: canvas over four bows that turn on a pin at the arm rest.
    pin = np.array([0.90, 0.80])
    ends = np.radians([24, 60, 96, 134])
    reach = [0.36, 0.76, 0.93, 0.84]

    def bow(a, r, s):
        """Across the seat, square-shouldered, at an angle from the back."""
        u = np.clip(np.abs(s), 0, 1)
        k = (1 - u**5) ** (1 / 5)
        x = np.sign(s) * 0.452 * np.minimum(1, (1 - k**5) ** (1 / 5) if np.ndim(k) else 1)
        return x, pin[0] + np.sin(a) * r * k, pin[1] + np.cos(a) * r * k

    s = np.linspace(-1, 1, 41)
    s = np.sign(s) * (1 - (1 - np.abs(s)) ** 1.6)
    rows, stripes = [], 25
    for t in np.linspace(0, 1, stripes):
        a = np.interp(t, [0, 0.33, 0.67, 1], ends)
        r = np.interp(t, [0, 0.33, 0.67, 1], reach)
        # The canvas sinks a little between the bows.
        r = np.sqrt(r**2) - 0.022 * np.sin(np.pi * ((t * 3) % 1.0))
        rows.append(np.stack(bow(a, r, s), 1))
    p = np.array(rows)
    colour = lambda q, n, uv: np.where(
        (np.floor((q[:, :1] + 0.4643) / 0.1326).astype(int) % 2) == 0,
        [[0.62, 0.10, 0.13]],
        [[0.78, 0.60, 0.20]],
    )
    out = p
    way = np.stack([np.zeros_like(p[..., 0]), p[..., 1] - pin[0], p[..., 2] - pin[1]], 2)
    way = way / np.maximum(np.linalg.norm(way, axis=2, keepdims=True), 1e-6)
    b.grid(out, colour, "canvas")
    b.grid(
        out
        - way * 0.006
        - np.stack([0.006 * p[..., 0] / 0.45, 0 * way[..., 0], 0 * way[..., 0]], 2),
        "4a2420",
        "canvas",
        flip=True,
    )
    for a, r in zip(ends, reach, strict=True):
        b.tube(np.stack(bow(a, r - 0.012, s), 1)[::2], 0.0075, STEEL, "steel", sides=6)
    # Its fringe over the passengers' eyes.
    edge = p[-1][3:-3]
    n = len(edge)
    low = edge + np.stack(
        [
            np.zeros(n),
            -0.045 - 0.022 * np.abs(np.sin(np.arange(n) * np.pi / 2)),
            np.full(n, -0.012),
        ],
        1,
    )
    b.grid(np.stack([low, edge], 0), "d9a520", "canvas", both=True)
    cranks(b, y, z)
    saddle(b, 0.905, -0.025)
    b.place("HubF", 0, R, F)
    b.place("HubRL", -W, R, B)
    b.place("HubRR", W, R, B)
    b.place("SeatR", 0, 0.900, -0.025)
    b.place("SeatBL", -0.205, 0.800, 0.690)
    b.place("SeatBR", 0.205, 0.800, 0.690)
    b.wheels = dict(Wheel=wheel(0.040, 36))
    return b


if __name__ == "__main__":
    import sys

    for one, name in ((roadster, "Roadster"), (trishaw, "Trishaw")):
        one().save(f"{sys.argv[1]}/{name}.glb", middle=3500, far=600)

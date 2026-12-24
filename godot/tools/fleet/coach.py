"""Bus: a Kathmandu city bus, an Indian chassis under a body built and painted in a local yard."""

import numpy as np
import parts
from kit import Build
from shell import CUTS, aside, band, behind, flow, housing, looks, mirrored
from solid import Outline, Skin, drum, less, meet

R, WELL = 0.480, 0.560
FRONT, REAR = -2.52, 2.02
nose = flow((0.3, -4.29), (0.8, -4.325), (1.3, -4.320), (2.0, -4.235), (2.5, -4.130), (2.9, -4.03))
tail = flow((0.3, 4.27), (0.8, 4.315), (1.5, 4.320), (2.2, 4.285), (2.9, 4.21))
lean = flow((0.3, 0.030), (0.7, 0.0), (1.3, 0.0), (2.2, 0.045), (2.9, 0.105))
WINDOWS = [(-2.20 + i * 1.045, -2.20 + i * 1.045 + 0.925) for i in range(6)]


def solid(p):
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    w = x / 1.2
    d = x - 1.205 + lean(y)
    d = meet(d, nose(y) + 0.075 * w**2 + 0.05 * w**6 - z, 0.13)
    d = meet(d, z - tail(y) + 0.045 * w**2 + 0.04 * w**6, 0.12)
    d = meet(d, y - 2.800 + 0.075 * w**2, 0.13)
    d = meet(d, 0.420 - y, 0.03)
    for c in (FRONT, REAR):
        d = less(d, np.maximum(drum(p, R, c, WELL), 0.80 - x), 0.008)
    return d


def build():
    b = Build("Bus", reach=0.8)
    s = Skin(solid, (0, 0.36, -4.40), (1.26, 2.86, 4.38), 0.021)
    for c in (FRONT, REAR):
        s.mark(
            "well",
            lambda p, c=c: drum(p, R, c, WELL + 0.004),
            lambda m, c=c: np.hypot(m[:, 1] - R, m[:, 2] - c) < WELL + 0.04,
        )
    s.mark("under", lambda p: p[..., 1] - 0.46, lambda m: m[:, 4] < -0.72)
    up = lambda m: (m[:, 3] > 0.3) & (m[:, 1] > 1.2)
    panes = [
        Outline("side", [(a, 1.360), (a, 2.090), (e, 2.090), (e, 1.360)], 0.05) for a, e in WINDOWS
    ]
    panes.append(
        Outline("side", [(-3.60, 1.330), (-3.48, 2.090), (-2.36, 2.090), (-2.36, 1.330)], 0.05)
    )
    for o in panes:
        s.mark("frame", o, up, at=0.026)
        s.mark("glass", o, up, over=("frame",))
    half = Outline("front", [(0.035, 1.300), (0.035, 2.170), (0.985, 2.130), (1.055, 1.310)], 0.09)
    ahead = lambda m: (m[:, 5] < -0.15) & (m[:, 2] < -3.5)
    s.mark("seal", half, lambda m: ahead(m) & (m[:, 1] > 1.2), at=0.022)
    s.mark("screen", half, lambda m: ahead(m) & (m[:, 1] > 1.2), over=("seal",))
    back = Outline("front", mirrored([(0.840, 2.100), (0.860, 1.430)]), 0.08)
    s.mark("seal", back, lambda m: behind(m) & (m[:, 1] > 1.2), at=0.022)
    s.mark("rear", back, lambda m: behind(m) & (m[:, 1] > 1.2), over=("seal",))
    # A dark mask round the lamps and grille, two round lamps a side.
    face = Outline("front", mirrored([(1.030, 1.010), (1.060, 0.700)]), 0.06)
    s.mark("mask", face, ahead)
    s.mark(
        "grille",
        Outline("front", mirrored([(0.480, 0.965), (0.480, 0.745)]), 0.03),
        ahead,
        over=("mask",),
    )
    for x in (0.655, 0.885):
        lamp = Outline.ring("front", x, 0.855, 0.086)
        s.mark("ring", lamp, ahead, over=("mask",), at=0.014)
        s.mark("lamp", lamp, ahead, over=("ring",))
    # Colours: the operator's green below, cream above, a red line and a swoosh between.
    s.mark("red", band(1.215, 1.250), lambda m: True | (m[:, 0] > 0))
    s.mark("cream", lambda p: 1.250 - p[..., 1], lambda m: m[:, 1] > 1.18)
    s.mark(
        "swoosh",
        Outline("side", [(0.6, 0.400), (2.6, 1.215), (3.5, 1.215), (1.6, 0.400)], 0.0),
        aside,
    )
    s.mark(
        "red",
        Outline("side", [(1.75, 0.400), (3.65, 1.215), (3.83, 1.215), (1.93, 0.400)], 0.0),
        aside,
    )
    skin = ("paint", "cream", "red", "swoosh")
    for z in (-1.70, -0.60, 0.50, 1.12, 2.92):
        s.gap(
            lambda p, z=z: p[..., 2] - z,
            lambda m, z=z: aside(m) & (m[:, 1] < 1.215) & (np.abs(m[:, 2] - z) < 0.1),
            over=skin,
        )
    s.gap(Outline("front", mirrored([(0.70, 0.66), (0.72, 0.50)]), 0.03), ahead, over=skin)
    s.gap(Outline("front", mirrored([(0.62, 1.15), (0.62, 0.66)]), 0.05), behind, over=skin)
    s.gap(lambda p: p[..., 1] - 2.564, lambda m: m[:, 3] > 0.3, over=skin)
    chrome = dict(colour="b9bec1", stuff="steel", sink=-0.004, wall="8b9093", wall_stuff="steel")
    b.body(
        s,
        looks(
            tint=0.40,
            lamp=housing(0.10, "9da2a5"),
            cream=dict(colour="e9e4d2", stuff="lacquer"),
            red=dict(colour="b22a24", stuff="lacquer"),
            swoosh=dict(colour="e9e4d2", stuff="lacquer"),
            mask=dict(colour="1a1c1e", stuff="gloss"),
            ring=dict(
                colour="c9cdd0", stuff="chrome", sink=-0.008, wall="c9cdd0", wall_stuff="chrome"
            ),
            frame=chrome,
        ),
        error=0.0012,
        longest=0.32,
    )
    b.liner(
        s,
        lambda m: (m[:, 1] > 0.46) | (m[:, 4] < -0.5),
        0.045,
        [
            (0.56, "3c3a37", "plastic"),
            (1.30, "8f8d84", "plastic"),
            (2.12, "c3c0b5", "plastic"),
            (9, "d2cfc4", "plastic"),
        ],
        error=0.005,
        skip=CUTS,
    )
    trim(b)
    inside(b)
    for n, x, z in (
        ("FL", -1.0, FRONT),
        ("FR", 1.0, FRONT),
        ("RL", -0.98, REAR),
        ("RR", 0.98, REAR),
    ):
        b.place("Hub" + n, x, R, z)
    b.wheels = dict(Wheel=lorry_wheel())
    return b


def lorry_wheel(colour="c6c2b4"):
    """A bus or lorry wheel: a deep pressed centre, ten nuts and the hub standing out."""
    w = parts.Wheel("Wheel", R)
    rim, h = 0.262, 0.125
    parts.tyre(w, R, rim, 2 * h, 1.8)
    w.at(rz=-90)
    w.lathe(
        [
            (rim + 0.006, h * 0.72),
            (rim + 0.010, h * 0.86),
            (rim, h * 0.88),
            (rim - 0.018, h * 0.70),
            (rim - 0.030, h * 0.1),
            (rim - 0.045, -h * 0.25),
            (0.150, -h * 0.42),
            (0.120, -h * 0.40),
        ],
        colour,
        "alloy",
        seg=40,
        bend=50,
        flip=False,
    )
    w.lathe(
        [
            (0.120, -h * 0.42),
            (0.115, 0.045),
            (0.100, 0.062),
            (0.062, 0.066),
            (0.055, 0.085),
            (0, 0.088),
        ],
        "8f8b80",
        "alloy",
        seg=26,
        bend=50,
    )
    for i in range(10):
        a = 2 * np.pi * i / 10
        c = np.array([np.cos(a) * 0.168, -h * 0.42, np.sin(a) * 0.168])
        w.tube(
            [c, c + [0, 0.030, 0]], 0.013, "b5a13c" if i % 5 == 0 else "6d6a64", "steel", sides=6
        )
    for i in range(8):
        a = 2 * np.pi * (i + 0.5) / 8
        w.at(np.sin(0), 0, 0, rz=-90)
        c = np.array([np.cos(a) * 0.212, -h * 0.30, np.sin(a) * 0.212])
        w.tube([c, c + [0, 0.004, 0]], 0.020, "0c0c0c", "dark", sides=10)
    w.disc(rim, -h * 0.6, "111111", "dark", seg=26)
    w.at()
    return w


def trim(b):
    black, bright = "1b1c1d", "c9cdd0"
    with b.both():
        for x in (0.655, 0.885):
            z = parts.seat_on(solid, x, 0.855, -6.0)[0][2]
            parts.lamp(b, x, 0.855, z + 0.030, 0.084, 0.084, deep=0.06)
        parts.signal(b, None, 0.880, 0.630, 0.15, 0.055, "d06a14", "amber", solid=solid, end=-1.5)
        for y, c, k in (
            (0.75, "a3121a", "tail"),
            (0.90, "cf6a18", "amber"),
            (1.05, "d9dad6", "clear"),
        ):
            parts.signal(
                b, None, 0.900, y, 0.16, 0.12, c, k, solid=solid, end=1.5, r=0.02, deep=0.03
            )
        # Tall mirrors on hoops ahead of the pillars.
        b.tube(
            [
                [1.10, 2.32, -4.02],
                [1.26, 2.30, -4.32],
                [1.33, 2.10, -4.40],
                [1.33, 1.52, -4.40],
                [1.18, 1.40, -4.24],
            ],
            0.013,
            black,
            "steel",
            sides=8,
            n=20,
        )
        b.at(1.335, 1.62, -4.395, ry=0)
        b.box(0.20, 0.40, 0.055, black, "plastic", r=0.02, seg=2)
        b.at(1.335, 1.64, -4.366)
        b.box(0.17, 0.36, 0.004, "b9c2c8", "chrome", r=0.0015)
        b.at()
        for c in (FRONT, REAR):
            b.at(1.0, 0.16, c + WELL + 0.03, rx=4)
            b.box(0.36, 0.30, 0.008, "141414", "rubber", r=0.002)
        b.at()
        # Sliding panes: the bar where two halves meet, and guard rails outside.
        for a, e in WINDOWS:
            x = 1.205 - 0.022
            b.tube(
                [
                    [x - float(lean(1.36)) + 0.0, 1.36, (a + e) / 2],
                    [x - float(lean(2.09)), 2.09, (a + e) / 2],
                ],
                0.011,
                "b9bec1",
                "steel",
                sides=6,
            )
        for y in (1.46, 1.57):
            b.tube(
                [[1.216 - float(lean(y)), y, -2.18], [1.216 - float(lean(y)), y, 3.98]],
                0.008,
                "b9bec1",
                "steel",
                sides=6,
            )
    # Bumpers of folded steel, painted in warning bars.
    for z, s, y in ((-4.375, -1, 0.555), (4.365, 1, 0.560)):
        b.tube(
            [
                [-1.17, y, z - s * 0.32],
                [-1.10, y, z - s * 0.07],
                [-0.80, y, z],
                [0.80, y, z],
                [1.10, y, z - s * 0.07],
                [1.17, y, z - s * 0.32],
            ],
            0.075,
            "e6e2d4",
            "lacquer",
            sides=12,
            n=34,
            flat=1.25,
        )
        for x in np.linspace(-0.75, 0.75, 7):
            b.at(x, y - 0.096, z + s * 0.004)
            b.box(0.10, 0.192, 0.152, "1a1a1a", "lacquer", r=0.03, seg=2)
        b.at()
    for y in (0.790, 0.830, 0.870, 0.910):
        x = np.linspace(-0.47, 0.47, 9)
        z = nose(np.full(9, y)) + 0.075 * (x / 1.2) ** 2 + 0.008
        b.tube(np.c_[x, np.full(9, y), z], 0.0085, bright, "chrome", sides=6)
    parts.plate(b, 0, 0.555, -4.460, rear=False, w=0.46, h=0.12)
    parts.plate(b, 0, 0.900, 4.330, rear=True, w=0.34, h=0.24)
    parts.decal(b, solid, (0, 2.390, -4.185), 1.65, 0.25, "busfront", 180, 1.5)
    parts.decal(b, solid, (0, 1.125, -4.330), 1.10, 0.120, "busname", 180)
    parts.decal(b, solid, (0, 2.340, 4.285), 1.50, 0.19, "busname")
    for s, turn in ((1, 90), (-1, -90)):
        parts.decal(b, solid, (s * 1.2075, 0.985, -0.75), 2.10, 0.30, "busside", turn)
        parts.decal(b, solid, (s * 1.150, 2.320, 0.60), 4.10, 0.28, "busroute", turn, tilt=0)
    door(b)
    # Roof rack, its ladder, and the spare up there with the luggage.
    top = lambda x: 2.800 - 0.075 * (x / 1.2) ** 2
    for z in np.linspace(-0.6, 3.6, 7):
        b.tube(
            [
                [-0.95, top(0.95) - 0.01, z],
                [-0.95, 2.95, z],
                [0.95, 2.95, z],
                [0.95, top(0.95) - 0.01, z],
            ],
            0.016,
            "b9bcbd",
            "steel",
            sides=7,
        )
    for x in np.linspace(-0.95, 0.95, 7):
        b.tube([[x, 2.968, -0.65], [x, 2.968, 3.65]], 0.013, "b9bcbd", "steel", sides=6)
    for x in (-0.95, 0.95):
        b.tube(
            [[x, 2.95, -0.65], [x, 3.10, -0.62], [x, 3.10, 3.62], [x, 2.95, 3.65]],
            0.014,
            "b9bcbd",
            "steel",
            sides=7,
        )
    for x in (-0.72, -0.34):
        b.tube(
            [[x, 0.80, 4.36], [x, 2.60, 4.33], [x, 3.02, 4.10], [x, 3.00, 3.60]],
            0.015,
            "b9bcbd",
            "steel",
            sides=7,
            n=16,
        )
    for y in np.linspace(0.95, 2.55, 7):
        b.tube(
            [[-0.72, y, 4.358 - (y - 0.8) * 0.016], [-0.34, y, 4.358 - (y - 0.8) * 0.016]],
            0.012,
            "b9bcbd",
            "steel",
            sides=6,
        )
    parts.bundle(b, 0.35, 2.98, 1.0, 0.85, 0.34, 1.25, "3d6b4c", seed=1)
    parts.bundle(b, -0.42, 2.98, 1.5, 0.60, 0.40, 0.80, "a9812f", seed=2)
    parts.bundle(b, 0.10, 2.98, 2.7, 1.20, 0.30, 0.90, "49648f", seed=3)
    parts.wiper(b, lambda p: solid(p), (0.62, 1.300), (0.16, 1.55), away=0.016)
    parts.wiper(b, lambda p: solid(p), (-0.40, 1.300), (-0.90, 1.52), away=0.016)
    parts.pipe(b, [[0.70, 0.36, 2.9], [0.80, 0.36, 3.9], [0.82, 0.34, 4.33]], 0.04)


def door(b):
    """The passengers' folding door, on the kerb side only: Nepal drives on the left."""
    x, z0, z1 = -1.212, -3.62, -2.99
    wide = z1 - z0
    for i in range(2):
        z = z0 + wide * (i + 0.5) / 2
        b.at(x, 0.520, z, ry=-90)
        b.box(wide / 2 - 0.012, 1.60, 0.020, "e9e4d2", "lacquer", r=0.008)
        b.at(x - 0.012, 1.300, z, ry=-90)
        b.box(wide / 2 - 0.085, 0.72, 0.008, "10181b", "gloss", r=0.003)
        b.at(x - 0.012, 0.66, z, ry=-90)
        b.box(wide / 2 - 0.085, 0.50, 0.008, "1c7a5c", "lacquer", r=0.003)
    b.at()
    for z in (z0 - 0.03, z1 + 0.03):
        b.tube(
            [[x - 0.022, 0.75, z], [x - 0.06, 0.80, z], [x - 0.06, 1.55, z], [x - 0.022, 1.60, z]],
            0.014,
            "c9cdd0",
            "chrome",
            sides=8,
        )
    b.at(x + 0.05, 0.360, (z0 + z1) / 2)
    b.box(0.30, 0.03, wide, "505254", "steel", r=0.006)
    b.at()


def inside(b):
    with b.near():
        parts.dash(
            b,
            1.02,
            1.270,
            -4.18,
            -3.72,
            colour="2f3132",
            bow=0.02,
            tall=0.40,
            hood=(0.62, 0.17),
            radio=False,
        )
        parts.steering(b, 0.62, 1.350, -3.50, tilt=32, r=0.235, spokes=2)
        parts.gauges(b, 0.62, 1.280, -3.715, tilt=52)
        parts.seat(b, 0.62, 1.120, -3.05, wide=0.50, colour="2c2f33", back=0.62)
        for i in range(7):
            z = -1.75 + i * 0.82
            for x0, x1 in ((0.24, 1.13), (-1.13, -0.24)):
                if i == 0 and x0 < 0:
                    continue
                parts.bench(
                    b,
                    x0,
                    x1,
                    1.200 if i in (4, 5) else 1.080,
                    z,
                    back=0.66,
                    colour="31538a" if i % 2 else "2d4a7c",
                    lean=12,
                    parts=2,
                    deep=0.38,
                )
        parts.bench(
            b, -1.13, 1.13, 1.120, 3.92, back=0.66, colour="31538a", lean=8, parts=5, deep=0.38
        )
        for x in (-0.30, 0.30):
            b.tube([[x, 2.42, -2.9], [x, 2.42, 3.9]], 0.016, "c6c9cb", "chrome", sides=7)
        # A garland along the driver's screen.
        for k in range(26):
            b.at(-0.9 + k * 0.072, 2.13 - 0.05 * np.sin(k * 0.48) ** 2, -4.05)
            b.ball(0.026, 0.024, 0.020, "e08a1a" if k % 3 else "c9371f", "cloth", sides=6, rings=4)
        b.at()
    b.place("Helm", 0.62, 1.350, -3.50)
    b.place("SeatFR", 0.62, 1.120, -3.05)
    for i in range(7):
        for x, n in ((0.90, "A"), (0.46, "B"), (-0.46, "C"), (-0.90, "D")):
            if i or x > 0:
                b.place(f"Row{i}{n}", x, 1.200 if i in (4, 5) else 1.080, -1.75 + i * 0.82)


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1], middle=9000)

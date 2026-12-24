"""Freight: the painted Indian lorry of every highway into Kathmandu."""

import numpy as np
import parts
from coach import R, lorry_wheel
from kit import Build
from shell import CUTS, aside, band, behind, flow, housing, looks, mirrored
from solid import Outline, Skin, drum, less, meet, plane

FRONT, REAR = -2.62, 1.62
WELL = 0.560
nose = flow((0.6, -3.50), (0.9, -3.535), (1.3, -3.540), (1.6, -3.515), (2.0, -3.46))
BED = (-1.62, 3.42, 1.20, 1.22, 2.30)  # Front, back, half width, floor, top of the sides.
CLOTH = ["d88f1c", "b3282b", "1c6b86", "3f7f3a", "cf5a24"]


def solid(p):
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    w = x / 1.1
    d = x - 1.115 + 0.075 * np.clip((y - 1.45) / 0.8, 0, 1) ** 2
    d = meet(d, nose(y) + 0.075 * w**2 + 0.055 * w**6 - z, 0.09)
    d = meet(
        d,
        plane(
            p,
            (-3.520, 1.55),
            (-3.300, 2.330),
            0.02,
            lambda q: 0.075 * (q / 1.1) ** 2 + 0.055 * (q / 1.1) ** 6,
        ),
        0.05,
    )
    d = meet(d, z + 1.800, 0.07)
    d = meet(d, y - 2.330 + 0.06 * w**2, 0.09)
    d = meet(d, 0.760 - y, 0.03)
    return less(d, np.maximum(drum(p, R, FRONT, WELL), 0.55 - x), 0.008)


def build():
    b = Build("Freight", reach=0.8)
    s = Skin(solid, (0, 0.70, -3.60), (1.16, 2.40, -1.74), 0.015)
    s.mark(
        "well",
        lambda p: drum(p, R, FRONT, WELL + 0.004),
        lambda m: np.hypot(m[:, 1] - R, m[:, 2] - FRONT) < WELL + 0.03,
    )
    s.mark("under", lambda p: p[..., 1] - 0.80, lambda m: m[:, 4] < -0.72)
    up = lambda m: (m[:, 3] > 0.3) & (m[:, 1] > 1.4)
    pane = Outline(
        "side", [(-3.180, 1.555), (-3.080, 2.150), (-2.080, 2.150), (-2.080, 1.555)], 0.05
    )
    s.mark("seal", pane, up, at=0.018)
    s.mark("glass", pane, up, over=("seal",))
    ahead = lambda m: (m[:, 5] < -0.15) & (m[:, 2] < -3.0)
    front = Outline("front", mirrored([(0.900, 2.190), (0.960, 1.590)]), 0.08)
    s.mark("seal", front, lambda m: ahead(m) & (m[:, 1] > 1.5), at=0.022)
    s.mark("screen", front, lambda m: ahead(m) & (m[:, 1] > 1.5), over=("seal",))
    back = Outline("front", mirrored([(0.420, 2.100), (0.420, 1.720)]), 0.05)
    s.mark("seal", back, behind, at=0.018)
    s.mark("rear", back, behind, over=("seal",))
    face = Outline("front", mirrored([(0.980, 1.240), (1.000, 0.930)]), 0.07)
    s.mark("mask", face, ahead)
    s.mark(
        "grille",
        Outline("front", mirrored([(0.500, 1.195), (0.500, 0.975)]), 0.03),
        ahead,
        over=("mask",),
    )
    lamp = Outline.ring("front", 0.755, 1.085, 0.105)
    s.mark("ring", lamp, ahead, over=("mask",), at=0.016)
    s.mark("lamp", lamp, ahead, over=("ring",))
    s.mark("yellow", band(1.330, 1.430), lambda m: m[:, 5] < 0.6)
    s.mark("blue", band(1.447, 1.470), lambda m: m[:, 5] < 0.6)
    s.mark("blue", band(1.290, 1.313), lambda m: m[:, 5] < 0.6)
    skin = ("paint", "seal", "yellow", "blue")
    s.gap(
        Outline(
            "side",
            [
                (-3.270, 1.130),
                (-3.260, 1.52),
                (-3.130, 2.215),
                (-2.020, 2.215),
                (-2.020, 0.900),
                (-2.170, 0.830),
                (-2.330, 1.130),
            ],
            0.06,
        ),
        aside,
        over=skin,
    )
    s.gap(Outline("front", mirrored([(1.00, 1.500), (1.02, 0.86)]), 0.05), ahead, over=skin)
    lac = lambda c: dict(colour=c, stuff="lacquer")
    b.body(
        s,
        looks(
            tint=0.35,
            lamp=housing(0.12, "9da2a5"),
            yellow=lac("e8b02c"),
            blue=lac("1f4f8f"),
            mask=dict(colour="1a1c1e", stuff="gloss"),
            ring=dict(
                colour="c9cdd0", stuff="chrome", sink=-0.008, wall="c9cdd0", wall_stuff="chrome"
            ),
        ),
        error=0.001,
        longest=0.22,
    )
    b.liner(
        s,
        lambda m: (m[:, 1] > 0.80) | (m[:, 4] < -0.5),
        0.045,
        [
            (0.86, "3c3a37", "cloth"),
            (1.52, "7c2f2a", "leather"),
            (2.14, "a5543f", "plastic"),
            (9, "b98a4a", "cloth"),
        ],
        error=0.005,
        skip=CUTS,
    )
    cab(b)
    bed(b)
    under(b)
    for n, x, z in (
        ("FL", -0.98, FRONT),
        ("FR", 0.98, FRONT),
        ("RL", -1.02, REAR),
        ("RR", 1.02, REAR),
        ("IL", -0.72, REAR),
        ("IR", 0.72, REAR),
    ):
        b.place("Hub" + n, x, R, z)
    b.wheels = dict(Wheel=lorry_wheel("c9572f"))
    return b


def cab(b):
    black, bright = "1b1c1d", "c9cdd0"
    with b.both():
        z = parts.seat_on(solid, 0.755, 1.085, -6.0)[0][2]
        parts.lamp(b, 0.755, 1.085, z + 0.030, 0.102, 0.102, deep=0.08)
        parts.signal(b, None, 0.930, 1.085, 0.075, 0.13, "d06a14", "amber", solid=solid, end=-1.5)
        b.tube(
            [
                [1.06, 2.20, -3.36],
                [1.24, 2.18, -3.52],
                [1.30, 2.05, -3.56],
                [1.30, 1.60, -3.56],
                [1.10, 1.52, -3.44],
            ],
            0.013,
            black,
            "steel",
            sides=8,
            n=18,
        )
        b.at(1.305, 1.66, -3.552)
        b.box(0.20, 0.34, 0.05, black, "plastic", r=0.02, seg=2)
        b.at(1.305, 1.68, -3.526)
        b.box(0.17, 0.30, 0.004, "b9c2c8", "chrome", r=0.0015)
        b.at()
        parts.handle(b, solid, -2.13, 1.375, long=0.16, colour=bright, stuff="chrome")
        # Steps up to the door and the guard over the wheel.
        for y in (0.42, 0.66):
            b.at(1.04, y, -1.93)
            b.box(0.16, 0.03, 0.24, "505254", "steel", r=0.006)
        b.at()
        a = np.linspace(0.02 * np.pi, 0.94 * np.pi, 16)
        arc = lambda r, x: np.stack([np.full(16, x), R + np.sin(a) * r, FRONT - np.cos(a) * r], 1)
        b.grid(
            np.stack([arc(0.575, q) for q in (0.82, 0.95, 1.08, 1.15, 1.175)]),
            black,
            "plastic",
            both=True,
        )
        # Black tassels against the evil eye, hung from the mirror arms.
        for dx in (-0.018, 0.0, 0.018):
            b.tube(
                [
                    [1.30 + dx, 1.58, -3.56],
                    [1.30 + dx * 1.6, 1.47, -3.555],
                    [1.30 + dx * 2.0, 1.30, -3.55],
                ],
                [0.010, 0.016, 0.004],
                "0f0f10",
                "cloth",
                sides=6,
                n=8,
            )
    for y in (1.005, 1.047, 1.089, 1.131, 1.168):
        x = np.linspace(-0.485, 0.485, 9)
        b.tube(
            np.c_[x, np.full(9, y), nose(np.full(9, y)) + 0.075 * (x / 1.1) ** 2 + 0.008],
            0.009,
            bright,
            "chrome",
            sides=6,
        )
    # Bumper: a folded beam in warning stripes, words along it.
    b.at(0, 0.590, -3.640)
    b.box(2.26, 0.27, 0.12, "e8b02c", "lacquer", r=0.03, seg=2)
    b.at()
    parts.label(b, (0, 0.725, -3.7015), 1.70, 0.150, "horn", 180)
    for x in (-0.60, 0.60):
        b.at(x, 0.62, -3.50)
        b.box(0.10, 0.18, 0.30, "242424", "steel", r=0.01)
    b.at()
    parts.plate(b, 0, 0.900, -3.565, rear=False, w=0.44, h=0.10)
    # The painted crown over the cab.
    b.at(0, 2.335, -2.90, rx=0)
    b.box(2.20, 0.055, 1.42, "c9572f", "lacquer", r=0.02)
    b.at(0, 2.375, -3.555, rx=-10)
    b.box(2.24, 0.42, 0.05, "e8b02c", "lacquer", r=0.018)
    b.at()
    parts.label(b, (0, 2.585, -3.6235), 2.10, 0.375, "truckhead", 180, tilt=10)
    for s in (-1, 1):
        b.at(s * 1.09, 2.375, -2.95)
        b.box(0.04, 0.24, 1.22, "1f4f8f", "lacquer", r=0.012)
    b.at()
    parts.bundle(b, 0.0, 2.39, -2.95, 1.5, 0.26, 0.85, "5a6b4a", seed=8)
    for s in (-1, 1):
        parts.decal(b, solid, (s * 1.1185, 1.265, -2.62), 0.34, 0.34, "truckdoor", s * 90)
    parts.wiper(b, lambda p: solid(p), (0.55, 1.570), (0.05, 1.70), away=0.016)
    parts.wiper(b, lambda p: solid(p), (-0.35, 1.570), (-0.85, 1.78), away=0.016)
    with b.near():
        parts.dash(
            b,
            0.98,
            1.500,
            -3.40,
            -3.05,
            colour="3a2a26",
            bow=0.02,
            tall=0.36,
            hood=(0.55, 0.15),
            radio=False,
        )
        parts.pane(b, -1.0, 1.0, 0.82, 1.45, -3.38, "141414", "dark", back=True)
        parts.steering(b, 0.55, 1.580, -2.88, tilt=36, r=0.225, spokes=2)
        parts.gauges(b, 0.55, 1.500, -3.045, tilt=56)
        parts.seat(b, 0.55, 1.330, -2.42, wide=0.54, colour="7a2b28", back=0.60, stuff="leather")
        parts.bench(
            b, -0.95, 0.15, 1.330, -2.42, back=0.58, colour="7a2b28", stuff="leather", parts=2
        )
        for k in range(30):
            b.at(-0.85 + k * 0.0586, 2.165 - 0.045 * np.sin(k * 0.42) ** 2, -3.27)
            b.ball(0.025, 0.023, 0.018, "e08a1a" if k % 4 else "c9371f", "cloth", sides=6, rings=4)
        b.at()
    b.place("Helm", 0.55, 1.580, -2.88)
    b.place("SeatFR", 0.55, 1.330, -2.42)
    b.place("SeatFL", -0.50, 1.330, -2.42)


def bed(b):
    z0, z1, w, low, top = BED
    long, mid = z1 - z0, (z0 + z1) / 2
    b.at(0, low - 0.10, mid)
    b.box(2 * w, 0.10, long, "6e5a44", "plastic", r=0.01)
    n = 6
    step = long / n
    for s in (-1, 1):
        b.at(s * (w - 0.02), low, mid)
        b.box(0.04, top - low, long, "b3432a", "lacquer", r=0.006, crisp=6)
        # Posts and rails stand out from the boards; a painted panel fills each bay.
        for i in range(n + 1):
            b.at(
                s * (w + 0.018),
                low - 0.12,
                z0 + i * step + (0.035 if i == 0 else -0.035 if i == n else 0),
            )
            b.box(0.06, top - low + 0.17, 0.07, CLOTH[i % 2 * 2], "lacquer", r=0.008, crisp=4)
        for y in (low - 0.02, low + 0.36, low + 0.70, top - 0.05):
            b.at(s * (w + 0.010), y, mid)
            b.box(0.045, 0.055, long, "e8b02c", "lacquer", r=0.008, crisp=12)
        b.at()
        u0, v0, u1, v1 = parts.PRINTS["truckbay"]
        for i in range(n):
            k = i if s > 0 else n - 1 - i
            a = u0 + (u1 - u0) * k / n
            for y, t0, t1, h in (
                (low + 0.205, 0.5, 1.0, 0.28),
                (low + 0.555, 0.0, 0.5, 0.26),
                (low + 0.900, 0.5, 1.0, 0.24),
            ):
                parts.label(
                    b,
                    (s * (w + 0.0015), y, z0 + (i + 0.5) * step),
                    step - 0.09,
                    h,
                    (a, v0 + (v1 - v0) * t0, a + (u1 - u0) / n, v0 + (v1 - v0) * t1),
                    s * 90,
                )
    b.at(0, low, z0 + 0.03)
    b.box(2 * w, top - low + 0.28, 0.05, "1f4f8f", "lacquer", r=0.008)
    # The tailgate with its painting, hinges, chains and lamps.
    b.at(0, low, z1 - 0.02)
    b.box(2 * w - 0.06, top - low, 0.045, "b3432a", "lacquer", r=0.008, crisp=5)
    b.at()
    parts.label(b, (0, (low + top) / 2 + 0.03, z1 + 0.0040), 2.10, 0.90, "trucktail", 0)
    for x in (-1.13, 1.13, -0.55, 0.55):
        b.at(x, low - 0.06, z1 + 0.012)
        b.box(0.06, 0.20, 0.03, "3a3a3b", "steel", r=0.006)
    b.at()
    with b.both():
        for y, c, k in ((0.86, "a3121a", "tail"), (0.98, "cf6a18", "amber")):
            b.at(0.93, y, z1 - 0.01)
            b.box(0.20, 0.085, 0.05, c, k, r=0.015)
        b.at()
        links = np.array(
            [
                [1.10, top - 0.05, z1 + 0.03],
                [1.05, top - 0.35, z1 + 0.05],
                [0.90, low + 0.10, z1 + 0.035],
            ]
        )
        for k in range(18):
            q = (
                links[0] * (1 - k / 17) ** 2
                + 2 * links[1] * (k / 17) * (1 - k / 17)
                + links[2] * (k / 17) ** 2
            )
            b.at(*q, rx=20, ry=90 * (k % 2))
            b.box(0.016, 0.040, 0.007, "6d7072", "steel", r=0.003)
        b.at()
    parts.label(b, (0, low - 0.085, z1 + 0.003), 1.05, 0.085, "truckname", 0)
    parts.plate(b, -0.55, 0.915, z1 + 0.01, rear=True, w=0.34, h=0.22)

    # Sacks under a tarpaulin, higher in the middle and roped to the posts.
    def load(p):
        from kit import block, noise

        x, z = p[..., 0], (p[..., 2] - mid) / (long / 2)
        crown = (
            0.34 * (1 - (x / w) ** 4) * (1 - z**6)
            + 0.05 * noise(p, 1.9, 5)
            + 0.018 * noise(p, 6.5, 9)
        )
        ribs = 0.026 * np.exp(-(((((p[..., 2] - z0) / step + 0.5) % 1 - 0.5) / 0.05) ** 2))
        d = block(p, (0, top - 0.12, mid), (w - 0.05, 0.22, long / 2 - 0.07), 0.10)
        return np.maximum(
            d * 0 + p[..., 1] - top - 0.02 - crown + ribs,
            np.maximum(np.abs(x) - w + 0.045, np.abs(p[..., 2] - mid) - long / 2 + 0.07),
        )

    b.shape(load, (-w, top - 0.16, z0), (w, top + 0.52, z1), 0.035, "3f6a84", "canvas", error=0.006)
    for i in range(1, n):
        z = z0 + i * step
        x = np.linspace(-w - 0.03, w + 0.03, 13)
        y = [
            top - 0.06
            if abs(q) > w
            else top + 0.035 + 0.34 * (1 - (q / w) ** 4) * (1 - ((z - mid) / (long / 2)) ** 6)
            for q in x
        ]
        b.tube(np.c_[x, y, np.full(13, z)], 0.009, "c9b98a", "canvas", sides=5)


def under(b):
    steel = "2a2725"
    with b.both():
        b.at(0.42, 0.72, 0.0)
        b.box(0.08, 0.22, 6.9, steel, "steel", r=0.01, crisp=8)
        for z in np.linspace(-1.2, 3.1, 7):
            b.at(0.62, 0.95, z)
            b.box(0.95, 0.10, 0.07, steel, "steel", r=0.008)
        b.at()
        # Leaf springs.
        for c in (FRONT, REAR):
            for k in range(4):
                h = 0.62 - k * 0.022
                l = 0.62 - k * 0.12
                b.tube(
                    [[0.50, h + 0.03, c - l], [0.50, h - 0.05, c], [0.50, h + 0.03, c + l]],
                    0.018,
                    "37302b",
                    "steel",
                    sides=5,
                    flat=0.5,
                    n=9,
                )
        b.at(1.0, 0.17, REAR + WELL + 0.05, rx=3)
        b.box(0.50, 0.42, 0.010, "141414", "rubber", r=0.002)
        b.at(1.0, 1.045, REAR)
        b.box(0.46, 0.025, 1.20, "1b1c1d", "plastic", r=0.008)
        b.at()
    for c in (FRONT, REAR):
        b.tube([[-0.95, R, c], [0.95, R, c]], 0.055, steel, "steel", sides=10)
        b.at(0, R - 0.02, c)
        b.ball(0.17, 0.17, 0.17, steel, "steel", sides=12, rings=8) if c == REAR else None
        b.at()
    b.tube([[0, 0.60, -1.7], [0, 0.50, REAR]], 0.045, steel, "steel", sides=8)
    # Fuel tank on one side, tool box and spare on the other.
    b.at(0.98, 0.62, -0.62, rx=90)
    b.lathe(
        [(0.0, -0.44), (0.235, -0.44), (0.25, -0.42), (0.25, 0.42), (0.235, 0.44), (0, 0.44)],
        "a9acab",
        "steel",
        seg=24,
    )
    b.at(-0.98, 0.50, -0.70)
    b.box(0.42, 0.38, 0.80, "1f4f8f", "lacquer", r=0.015)
    b.at()
    parts.pipe(b, [[-0.55, 0.52, -1.2], [-0.62, 0.50, 0.3], [-1.05, 0.48, 0.75]], 0.035)


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1], middle=9000)

"""Tempo: the white electric three-wheeler that has run Kathmandu's short routes since 1993."""

import numpy as np
import parts
from kit import Build, block
from shell import CUTS, aside, band, behind, flow, housing, looks, mirrored
from solid import Outline, Skin, drum, join, less, meet, plane

R, WELL = 0.262, 0.305
REAR, FRONT = 1.03, -1.13
cab_plan = flow((-1.50, 0.428), (-1.25, 0.510), (-0.95, 0.580), (-0.60, 0.650), (-0.3, 0.680))
cab_nose = flow((0.3, -1.40), (0.5, -1.465), (0.75, -1.490), (0.98, -1.470), (1.1, -1.43))
lean = flow((0.9, 0.0), (1.2, 0.020), (1.6, 0.075), (1.8, 0.115))


def screen(p):
    return plane(p, (-1.465, 1.00), (-1.02, 1.690), 0.018, lambda x: 0.16 * (x / 0.5) ** 2)


def solid(p):
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    # The cab: a blunt nose under a raked screen.
    cab = meet(x - cab_plan(z) + lean(y), cab_nose(y) + 0.082 * (x / 0.5) ** 2 - z, 0.065)
    cab = meet(cab, screen(p), 0.05)
    # A folded brow carries the cab roof up to the taller passenger compartment.
    rise = 0.28 * np.clip(z + 1.00, 0, 0.46)
    cab = meet(cab, y - 1.735 + 0.035 * (x / 0.5) ** 2 - rise, 0.045)
    cab = np.maximum(meet(cab, 0.400 - y, 0.04), z + 0.3)
    # The box its passengers sit in, higher and wider.
    side = 0.725 - 0.030 * np.clip((y - 1.0) / 0.9, 0, 1) ** 2
    box = meet(x - side, y - 1.905 + 0.045 * (x / 0.7) ** 2, 0.044)
    box = meet(
        box,
        meet(-0.545 - z + 0.02 * (x / 0.7) ** 2, z - 1.790 + 0.025 * (x / 0.7) ** 2, 0.05),
        0.075,
    )
    box = meet(box, 0.385 - y, 0.03)
    d = join(cab, box, 0.02)
    r = np.hypot(y - R, z - REAR)
    d = d - 0.012 * np.clip(1 - ((r - WELL) / 0.04) ** 2, 0, 1) ** 3 * (x > 0.5)
    d = less(d, np.maximum(drum(p, R, REAR, WELL), 0.42 - x), 0.006)
    return less(d, np.maximum(drum(p, R, FRONT, 0.32), x - 0.17), 0.006)


def build():
    b = Build("Tempo")
    s = Skin(solid, (0, 0.30, -1.56), (0.80, 1.98, 1.86), 0.011)
    s.mark(
        "well",
        lambda p: drum(p, R, REAR, WELL + 0.0035),
        lambda m: np.hypot(m[:, 1] - R, m[:, 2] - REAR) < WELL + 0.03,
    )
    s.mark(
        "well",
        lambda p: drum(p, R, FRONT, 0.3235),
        lambda m: (np.hypot(m[:, 1] - R, m[:, 2] - FRONT) < 0.35) & (m[:, 0] < 0.172),
    )
    s.mark("under", lambda p: p[..., 1] - 0.44, lambda m: m[:, 4] < -0.72)
    up = lambda m: (m[:, 3] > 0.3) & (m[:, 1] > 0.95)
    for o in (
        Outline("side", [(-1.040, 1.060), (-0.860, 1.545), (-0.640, 1.560), (-0.640, 1.050)], 0.04),
        Outline("side", [(-0.430, 1.085), (-0.430, 1.675), (0.560, 1.675), (0.560, 1.085)], 0.07),
        Outline("side", [(0.680, 1.085), (0.680, 1.675), (1.660, 1.675), (1.660, 1.085)], 0.07),
    ):
        s.mark("seal", o, up, at=0.016)
        s.mark("glass", o, up, over=("seal",))
    front = Outline("front", mirrored([(0.440, 1.640), (0.460, 1.060)]), 0.06)
    ahead = lambda m: (m[:, 5] < -0.12) & (m[:, 2] < -0.9) & (m[:, 1] > 0.95)
    s.mark("seal", front, ahead, at=0.016)
    s.mark("screen", front, ahead, over=("seal",))
    door = Outline("front", mirrored([(0.420, 1.720), (0.420, 0.480)]), 0.06)
    s.mark("frame", door, behind, at=0.022)
    s.mark("hole", door, behind, over=("frame",))
    # Small high lights either side of the open rear, above the benches.
    port = Outline(
        "front",
        [(0.486, 1.25), (0.504, 1.45), (0.560, 1.60), (0.630, 1.46), (0.644, 1.25), (0.566, 1.19)],
        0.062,
    )
    rear = lambda m: behind(m) & (m[:, 2] > 1.7)
    s.mark("seal", port, rear, at=0.017)
    s.mark("glass", port, rear, over=("seal",))
    # The two round lamps in the nose, and the livery.
    lamp = Outline.ring("front", 0.282, 0.713, 0.074)
    nose = lambda m: (m[:, 5] < -0.2) & (m[:, 2] < -1.1)
    mount = Outline(
        "front", [(0.181, 0.615), (0.181, 0.811), (0.383, 0.811), (0.383, 0.615)], 0.033
    )
    s.mark("bezel", mount, nose)
    s.mark("ring", lamp, nose, at=0.010, over=("bezel",))
    s.mark("lamp", lamp, nose, over=("ring",))
    lower = lambda m: m[:, 4] > -0.6
    s.mark("green", band(0.600, 0.900), lower, over=("paint", "frame"))
    s.mark("black", band(0.918, 0.934), lower)
    s.mark("black", band(0.566, 0.582), lower)
    skin = ("paint", "seal", "green", "black")
    s.gap(
        Outline(
            "side",
            [
                (-1.180, 0.500),
                (-1.180, 0.98),
                (-0.920, 1.640),
                (-0.590, 1.650),
                (-0.590, 0.450),
                (-0.880, 0.450),
            ],
            0.05,
        ),
        lambda m: aside(m) & (m[:, 2] < -0.56),
        over=skin,
    )
    s.gap(lambda p: p[..., 1] - 1.030, lambda m: aside(m) & (m[:, 2] > -0.5), over=skin)
    b.body(
        s,
        looks(
            tint=0.30,
            lamp=housing(0.11, "9da2a5"),
            green=dict(colour="1f8a4c", stuff="lacquer"),
            black=dict(colour="1a2622", stuff="lacquer"),
            ring=dict(
                colour="c9cdd0", stuff="chrome", sink=-0.006, wall="c9cdd0", wall_stuff="chrome"
            ),
            frame=dict(
                colour="8d9294", stuff="steel", sink=-0.004, wall="8d9294", wall_stuff="steel"
            ),
            hole=dict(open=True, sink=0.0, reveal=0.035, frame="8d9294"),
        ),
    )
    b.liner(
        s,
        lambda m: (m[:, 1] > 0.42) | (m[:, 4] < -0.5),
        0.034,
        [
            (0.46, "4a4742", "plastic"),
            (1.02, "9aa39c", "plastic"),
            (1.70, "c9cdc4", "plastic"),
            (9, "d6d8cf", "plastic"),
        ],
        skip=(*CUTS, "hole"),
    )
    trim(b)
    distant_cabin(b)
    b.place("HubF", 0, R, FRONT)
    b.place("HubRL", -0.600, R, REAR)
    b.place("HubRR", 0.600, R, REAR)
    b.wheels = dict(
        Wheel=parts.steel_wheel(R, 0.150, 0.145, colour="c9cac6", cap="2a2b2c", holes=6)
    )
    return b


def distant_cabin(b):
    # The near liner and glass are one-sided. Keep the road out of the open
    # doorway with an inset floor, benches, side walls, roof and bulkhead.
    section = [
        (-0.665, 1.79),
        (-0.665, 0.85),
        (-0.36, 0.85),
        (-0.36, 0.44),
        (0.36, 0.44),
        (0.36, 0.85),
        (0.665, 0.85),
        (0.665, 1.79),
        (-0.665, 1.79),
    ]
    for i, (a, c) in enumerate(zip(section, section[1:], strict=False)):
        colour = "29354b" if i in (1, 5) else "27292a"
        panel = [[(*a, z), (*c, z)] for z in (1.756, -0.48)]
        b.grid(panel, colour, "cloth", far_only=True)
    bulkhead = [[(-0.67, y, -0.48), (0.67, y, -0.48)] for y in (0.43, 1.8)]
    b.grid(bulkhead, "343938", "plastic", far_only=True)


def coachwork(b):
    # Folded corners, eaves and the joint between the two panels below the windows.
    b.at(0.699, 1.778, 0.619)
    b.box(0.025, 0.035, 2.205, "d0d4ce", "steel", r=0.008)
    b.at(0.719, 0.462, -0.452)
    b.box(
        0.023,
        1.322,
        0.045,
        "ffffff",
        "paint",
        r=0.007,
        skew=lambda p: p - np.array([1, 0, 0]) * (0.030 * np.maximum(p[..., 1:2] - 0.538, 0) ** 2),
    )
    b.at()
    b.tube([(0.725, 0.457, 0.62), (0.725, 1.037, 0.62)], 0.005, "485249", "dark", sides=6)
    # Narrow sliding lights over the two passenger bays.
    for a, end in ((-0.443, 0.573), (0.667, 1.673)):
        b.tube([(0.715, 1.526, a), (0.715, 1.526, end)], 0.012, "212524", "rubber", sides=8)
    with b.near():
        for z in (-0.36, 0.62, 1.58):
            b.tube([(0.330, 1.77, z), (0.330, 1.865, z)], 0.012, "bfc4c0", "steel", sides=8)
        for y in (0.53, 0.947):
            b.at(cab_plan(-1.18) - lean(y + 0.03), y, -1.18, ry=12)
            b.box(0.026, 0.060, 0.091, "b1b6b2", "steel", r=0.005)
        b.at()


def trim(b):
    black, bright = "191a1b", "c9cdd0"
    with b.both():
        parts.lamp(b, 0.282, 0.713, -1.449, 0.071, 0.071, deep=0.052, spin=-10, ribs=310)
        parts.signal(b, None, 0.330, 0.86, 0.107, 0.052, black, "rubber", solid=solid)
        parts.signal(b, None, 0.330, 0.86, 0.090, 0.036, "d0701a", "amber", away=0.008, solid=solid)
        parts.mirror(b, 0.700, 1.225, -1.140, w=0.12, h=0.16, foot=(0.545, 1.13, -1.10))
        parts.handle(b, solid, -0.670, 0.965, long=0.10, colour=black)
        # Tail lamps, a grab rail by the door, and the flaps.
        # At distance the thin black surround can collapse across the red lens.
        with b.near():
            parts.signal(b, None, 0.575, 0.680, 0.208, 0.091, black, "rubber", end=1, solid=solid)
        for x, w, c, k in ((0.537, 0.11, "a3121a", "tail"), (0.630, 0.067, "cf6a18", "amber")):
            with b.near():
                parts.signal(b, None, x, 0.680, w, 0.070, c, k, end=1, away=0.010, solid=solid)
            # A two-triangle face per lens follows the gentle bow of the rear panel.
            u, v = np.meshgrid([x - w / 2, x + w / 2], [0.645, 0.715])
            z = 1.790 - 0.025 * (u / 0.7) ** 2 + 0.017
            b.grid(np.stack((u, v, z), axis=2), c, k, far_only=True)
        b.at()
        b.tube(
            [[0.475, 0.95, 1.79], [0.475, 0.95, 1.835], [0.475, 1.45, 1.835], [0.475, 1.45, 1.79]],
            0.012,
            bright,
            "chrome",
            sides=8,
        )
        b.at(0.600, 0.150, REAR + WELL + 0.02, rx=4)
        b.box(0.18, 0.20, 0.006, "141414", "rubber", r=0.002)
        b.at()
        with b.near():
            # Two benches face each other.
            b.shape(
                lambda p: block(p, (0.520, 0.800, 0.62), (0.165, 0.060, 1.09), 0.03),
                (0.34, 0.72, -0.49),
                (0.70, 0.88, 1.73),
                0.016,
                "2f4c7c",
                "leather",
                error=0.004,
            )
            b.shape(
                lambda p: block(p, (0.655, 1.000, 0.62), (0.022, 0.085, 1.09), 0.02),
                (0.62, 0.90, -0.49),
                (0.69, 1.10, 1.73),
                0.014,
                "2f4c7c",
                "leather",
                error=0.004,
            )
            b.at(0.520, 0.44, 0.62)
            b.box(0.30, 0.29, 2.10, "6b7069", "plastic", r=0.01)
            b.at()
            b.tube([[0.330, 1.77, -0.45], [0.330, 1.77, 1.68]], 0.013, bright, "chrome", sides=8)
        coachwork(b)
    with b.near():
        # Tread bars on the lowered rear boarding step, running across the opening.
        for z in (1.81, 1.855, 1.90):
            b.at(0, 0.328, z)
            b.box(0.81, 0.007, 0.018, "949995", "steel", r=0.003)
        b.at()
    # Mudguard over the single front wheel.
    a = np.linspace(-0.42, np.pi * 0.86, 15)
    for w in np.linspace(-0.055, 0.055, 2):
        b.tube(
            np.stack([np.full(15, w * 1.6), R + np.sin(a) * 0.292, FRONT - np.cos(a) * 0.292], 1),
            0.010,
            black,
            "gloss",
            sides=6,
        )
    u = np.linspace(-1, 1, 7)
    grid = np.array(
        [
            [
                [
                    0.088 * q,
                    R + np.sin(t) * (0.300 - 0.014 * q * q),
                    FRONT - np.cos(t) * (0.300 - 0.014 * q * q),
                ]
                for q in u
            ]
            for t in a
        ]
    )
    b.grid(grid, black, "gloss", both=True)
    # The fork, a bumper bar and the step at the back.
    for x in (-0.095, 0.095):
        b.tube([[x, R, FRONT], [x, 0.50, FRONT + 0.06]], 0.016, "2a2b2c", "steel", sides=8)
    b.tube(
        [[-0.36, 0.475, -1.33], [-0.27, 0.470, -1.52], [0.27, 0.470, -1.52], [0.36, 0.475, -1.33]],
        0.020,
        bright,
        "chrome",
        sides=10,
        n=18,
    )
    b.at(0, 0.300, 1.845)
    b.box(0.86, 0.030, 0.17, "4b4d4e", "steel", r=0.006)
    b.at()
    for x in (-0.36, 0.36):
        b.tube([[x, 0.40, 1.72], [x, 0.315, 1.86]], 0.014, "4b4d4e", "steel", sides=6)
    parts.plate(b, 0, 0.560, -1.512, rear=False, w=0.30, h=0.085)
    parts.plate(b, -0.60, 0.520, 1.788, rear=True, w=0.20, h=0.15)
    for s, turn in ((1, 90), (-1, -90)):
        parts.decal(b, solid, (s * 0.727, 0.765, 0.02), 0.84, 0.31, "tempo", turn)
    parts.decal(b, solid, (0, 0.905, -1.494), 0.30, 0.110, "tempo", 180, fine=0.05)
    parts.decal(b, solid, (0, 1.688, -1.030), 0.56, 0.069, "route3", 180, tilt=-28, fine=0.05)
    parts.wiper(b, solid, (0.10, 1.045), (-0.30, 1.30))
    with b.near():
        parts.dash(
            b,
            0.33,
            1.030,
            -1.36,
            -1.17,
            colour="2a2c2d",
            bow=0.0,
            tall=0.22,
            hood=(0.0, 0.10),
            radio=False,
        )
        parts.gauges(b, 0.0, 1.030, -1.180, tilt=60)
        parts.steering(b, 0.0, 1.090, -1.070, tilt=50, r=0.17, spokes=2)
        parts.seat(
            b,
            0.0,
            0.840,
            -0.700,
            wide=0.52,
            colour="25272b",
            back=0.42,
            head=False,
            deep=0.40,
            lean=6,
            stuff="leather",
        )
        parts.pane(b, -0.62, 0.62, 0.44, 1.20, -0.500, "8c958e", "plastic", back=True)
        parts.pane(b, -0.62, 0.62, 0.44, 1.20, -0.504, "8c958e", "plastic")
    b.place("Helm", 0.0, 1.090, -1.070)
    b.place("SeatFR", 0.0, 0.840, -0.700)
    for i, z in enumerate((-0.18, 0.36, 0.90, 1.42)):
        b.place(f"SideL{i}", -0.50, 0.860, z)
        b.place(f"SideR{i}", 0.50, 0.860, z)


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1])

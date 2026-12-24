"""Volt: an electric crossover on green plates, the car half of Nepal's buyers now choose."""

import numpy as np
import parts
from kit import Build
from shell import (
    CUTS,
    Outline,
    Shell,
    above,
    ahead,
    aside,
    behind,
    cladding,
    flow,
    looks,
    mirrored,
    tight,
)
from solid import swell


class Smooth(Shell):
    def extra(self, p, d):
        # One long fold rising to the rear lamps, and the hollow under it.
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        line = 0.86 + 0.060 * (z + 1.4) / 2.8
        d = d - 0.010 * swell(y, line + 0.02, 0.07) * (x > 0.6) * (np.abs(z) < 2.05)
        return d + 0.009 * swell(y, line - 0.17, 0.12) * (x > 0.6) * swell(z, 0.0, 1.5)


CAR = Smooth(
    axle=1.36,
    radius=0.345,
    well=0.398,
    wide=1.875,
    span=(-2.22, 2.235),
    plan=flow(
        (-2.15, 0.750),
        (-1.85, 0.868),
        (-1.4, 0.918),
        (-0.5, 0.931),
        (0.5, 0.931),
        (1.4, 0.922),
        (1.85, 0.880),
        (2.18, 0.780),
    ),
    profile=flow(
        (0.2, 0.036),
        (0.40, 0.006),
        (0.60, 0.006),
        (0.82, 0.0),
        (0.98, 0.014),
        (1.1, 0.040),
        (1.2, 0.07),
    ),
    deck=tight(
        (-2.22, 0.810),
        (-2.08, 0.895),
        (-1.88, 0.950),
        (-1.5, 1.000),
        (-1.12, 1.040),
        (-0.8, 1.045),
        (0.4, 1.035),
        (1.6, 1.085),
        (2.15, 1.09),
    ),
    nose=flow(
        (0.2, -2.03), (0.32, -2.140), (0.50, -2.200), (0.68, -2.200), (0.82, -2.165), (0.95, -2.09)
    ),
    tail=flow(
        (0.2, 2.05),
        (0.35, 2.165),
        (0.55, 2.205),
        (0.72, 2.180),
        (0.90, 2.190),
        (1.05, 2.15),
        (1.2, 2.05),
    ),
    floor=tight((-2.1, 0.31), (-1.7, 0.24), (-1.0, 0.215), (1.0, 0.215), (1.7, 0.25), (2.1, 0.36)),
    waist=flow((-1.1, 0.850), (-0.3, 0.876), (0.6, 0.868), (1.9, 0.790)),
    tumble=flow((1.02, 0.0), (1.2, 0.042), (1.45, 0.122), (1.62, 0.195)),
    roof=flow((-0.5, 1.505), (-0.1, 1.572), (0.4, 1.605), (1.0, 1.590), (1.9, 1.500)),
    screen=((-1.32, 1.02), (-0.42, 1.535), 0.030, 0.17),
    back=((2.15, 1.07), (1.68, 1.535), 0.022, 0.09),
    start=0.95,
    crown=0.06,
    bow=(0.105, 0.095),
    stern=(0.080, 0.080),
    round_=dict(shoulder=0.06, nose=0.065, tail=0.05, roof=0.09, pillar=0.055, belt=0.022),
    flare=(0.012, 0.06),
)


def build():
    b = Build("Volt")
    s = CAR.skin(under=0.26)
    CAR.windows(
        s,
        [
            ([(-0.950, 1.045), (-0.385, 1.440), (0.150, 1.490), (0.150, 1.048)], 0.03),
            ([(0.232, 1.050), (0.232, 1.490), (0.980, 1.470), (1.210, 1.100)], 0.03),
            ([(1.300, 1.110), (1.080, 1.462), (1.330, 1.430), (1.600, 1.190)], 0.03),
        ],
        (mirrored([(0.660, 1.490), (0.820, 1.055)]), 0.07),
        (mirrored([(0.600, 1.470), (0.720, 1.150)]), 0.08),
        dark=[
            (
                [
                    (-1.060, 1.018),
                    (-0.370, 1.468),
                    (0.20, 1.518),
                    (0.98, 1.498),
                    (1.360, 1.460),
                    (1.710, 1.165),
                    (1.250, 1.050),
                ],
                0.03,
            )
        ],
    )
    corner = lambda m: (m[:, 2] < -1.70) & ((m[:, 5] < -0.3) | (m[:, 3] > 0.55)) & (m[:, 5] < 0.15)
    # A closed nose: slim lamps joined by a bright bar, air taken in low down.
    s.mark("chrome", Outline("front", mirrored([(0.480, 0.800), (0.480, 0.745)]), 0.008), ahead)
    head = Outline(
        "front",
        [
            (0.480, 0.715),
            (0.480, 0.815),
            (0.780, 0.880),
            (0.930, 0.900),
            (0.900, 0.800),
            (0.760, 0.730),
        ],
        0.02,
    )
    s.mark("bezel", head, corner, at=0.004)
    s.mark("lamp", head, corner, over=("bezel",))
    low = Outline("front", mirrored([(0.480, 0.440), (0.590, 0.300)]), 0.03)
    s.mark("trim", low, ahead, at=0.015)
    s.mark("grille", low, ahead, over=("trim",))
    vent = Outline("front", [(0.690, 0.360), (0.730, 0.560), (0.800, 0.560), (0.860, 0.360)], 0.03)
    s.mark("trim", vent, corner)
    end = lambda m: (m[:, 2] > 1.70) & (m[:, 5] > -0.1)
    s.mark(
        "bezel",
        Outline("front", mirrored([(0.950, 1.000), (0.950, 0.935), (0.640, 0.900)]), 0.012),
        end,
        at=0.004,
    )
    s.mark(
        "tail",
        Outline("front", mirrored([(0.950, 1.000), (0.950, 0.935), (0.640, 0.905)]), 0.012),
        end,
        over=("bezel",),
    )
    s.mark("trim", Outline("front", mirrored([(0.950, 0.480), (0.950, 0.240)]), 0.02), end)
    s.mark(
        "skid",
        Outline("front", mirrored([(0.500, 0.400), (0.560, 0.300)]), 0.02),
        behind,
        over=("trim",),
    )
    s.mark(
        "clear",
        Outline("front", [(0.630, 0.500), (0.630, 0.530), (0.790, 0.530), (0.790, 0.500)], 0.008),
        end,
    )
    s.mark(
        "silver",
        Outline("side", [(1.36, 1.462), (1.45, 1.452), (1.86, 1.110), (1.700, 1.130)], 0.01),
        lambda m: aside(m) & (m[:, 1] > 1.0),
        over=("paint", "gloss"),
    )
    cladding(s, CAR, 0.345, 0.040, ends=False)
    skin = ("paint", "seal", "trim", "gloss", "silver")
    s.gap(
        Outline(
            "side",
            [
                (-0.90, 0.270),
                (-0.965, 0.60),
                (-0.960, 1.005),
                (-0.380, 1.485),
                (0.190, 1.535),
                (0.190, 0.270),
            ],
            0.05,
        ),
        lambda m: aside(m) & (m[:, 1] < 1.47),
        over=skin,
    )
    s.gap(
        Outline(
            "side",
            [
                (0.190, 0.270),
                (0.190, 1.535),
                (1.020, 1.510),
                (1.290, 1.060),
                (1.200, 0.86),
                (0.880, 0.56),
                (0.840, 0.270),
            ],
            0.06,
        ),
        lambda m: aside(m) & (m[:, 2] > 0.21) & (m[:, 1] < 1.47),
        over=skin,
    )
    s.gap(
        Outline("top", [(-0.72, -2.4), (0.72, -2.4), (0.840, -1.05), (-0.840, -1.05)], 0.02),
        lambda m: above(m) & (m[:, 2] < -1.24) & (m[:, 2] > -2.02),
    )
    s.gap(
        lambda p: p[..., 2] + 2.075 - 0.16 * (p[..., 0] / 0.8) ** 2,
        lambda m: above(m) & (m[:, 0] < 0.70) & (m[:, 2] < -1.8),
    )
    s.gap(
        Outline(
            "front", mirrored([(0.690, 1.515), (0.780, 1.10), (0.700, 1.050), (0.680, 0.560)]), 0.04
        ),
        lambda m: behind(m) & (m[:, 2] > 1.6),
        over=skin,
    )
    s.gap(
        Outline("side", [(-1.62, 0.76), (-1.62, 0.90), (-1.44, 0.90), (-1.44, 0.76)], 0.02), aside
    )
    b.body(
        s,
        looks(
            tint=0.60,
            skid=dict(colour="aeb2b5", stuff="alloy"),
            silver=dict(colour="b9bdc0", stuff="alloy"),
            chrome=dict(colour="c9cdd0", stuff="chrome"),
        ),
    )
    b.liner(
        s,
        lambda m: (
            (m[:, 2] > -1.26)
            & ((m[:, 2] < 2.0) | (m[:, 1] > 1.13))
            & ((m[:, 1] > 0.26) | (m[:, 4] < -0.5))
        ),
        0.045,
        [
            (0.285, "1f2022", "cloth"),
            (1.02, "31404a", "plastic"),
            (1.48, "9d9b95", "plastic"),
            (9, "c0beb6", "cloth"),
        ],
        skip=CUTS,
    )
    trim(b)
    parts.cabin(
        b,
        CAR,
        (0.395, 0.64, 0.04),
        (0.79, 1.010, -1.26, -0.64),
        "26323b",
        rear=[(0.72, 0.65, 0.92, 0.58)],
        glass=(1.395, -0.50),
        shelf=(0.68, 1.12, 1.92, 0.985),
        second="3f5563",
        stuff="leather",
    )
    b.at(0, 1.03, -0.655, rx=-8)
    with b.near():
        b.box(0.30, 0.18, 0.012, "0a0d10", "gloss", r=0.004)
        b.at(0, 1.045, -0.6485, rx=-8)
        b.box(0.27, 0.15, 0.002, "2b6f86", "dial", r=0.001)
    b.at()
    CAR.hubs(b, 0.800)
    b.wheels = dict(
        Wheel=parts.alloy_wheel(
            CAR.radius, 0.228, 0.215, spokes=5, split=0.0, colour="b9bec1", width=0.052, twist=0.35
        )
    )
    return b


def trim(b):
    paint = dict(colour="ffffff", stuff="paint")
    with b.both():
        for x, y in ((0.590, 0.768), (0.690, 0.795)):
            at, turn = parts.seat_on(CAR.solid, x, y)
            parts.eye(b, x, y, at[2] + 0.042, 0.030, turn=turn * 0.5, deep=0.06)
        line = [(0.495, 0.808), (0.62, 0.838), (0.78, 0.870), (0.88, 0.888)]
        z = [parts.seat_on(CAR.solid, x, y)[0][2] + 0.012 for x, y in line]
        b.tube(
            [[x, y, w] for (x, y), w in zip(line, z, strict=True)], 0.008, "f4f7fa", "head", sides=6
        )
        parts.signal(b, CAR, 0.800, 0.520, 0.05, 0.05, "d98a35", "amber", away=0.002)
        parts.mirror(b, 0.945, 1.095, -0.800, w=0.19, h=0.125, foot=(0.870, 1.045, -0.80), **paint)
        for z in (0.06, 1.00):
            parts.handle(b, CAR.solid, z, 0.925, long=0.16, **paint)
        rail = [
            [0.640, CAR.lift(z, 0.640) + h, z]
            for z, h in (
                (-0.10, 0.002),
                (0.02, 0.028),
                (0.45, 0.030),
                (1.05, 0.028),
                (1.40, 0.022),
                (1.52, -0.002),
            )
        ]
        b.tube(rail, 0.013, "b9bdc0", "alloy", sides=8, n=16)
    parts.bars(b, CAR, (0.335, 0.370, 0.405), 0.52, 0.007)
    parts.plate(b, 0, 0.585, -2.212, rear=False)
    parts.plate(b, 0, 0.745, 2.190, rear=True, tilt=-2)
    parts.wiper(b, CAR.solid, (0.48, 1.050), (-0.18, 1.12))
    parts.wiper(b, CAR.solid, (-0.22, 1.045), (-0.74, 1.20))


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1])

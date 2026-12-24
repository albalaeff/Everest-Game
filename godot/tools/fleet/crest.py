"""Crest: a compact petrol SUV, the shape most new cars in Nepal have had for ten years."""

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
from solid import meet, swell


class Suv(Shell):
    def extra(self, p, d):
        # A pressed line along the flank under the handles, and a roof spoiler.
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        line = 0.905 + 0.028 * (z + 1.3) / 2.6
        return d - 0.008 * swell(y, line, 0.05) * (x > 0.6) * (np.abs(z) < 2.0)


CAR = Suv(
    axle=1.305,
    radius=0.335,
    well=0.392,
    wide=1.79,
    span=(-2.17, 2.15),
    plan=flow(
        (-2.1, 0.740),
        (-1.8, 0.835),
        (-1.35, 0.876),
        (-0.5, 0.888),
        (0.5, 0.889),
        (1.35, 0.880),
        (1.8, 0.845),
        (2.1, 0.770),
    ),
    profile=flow(
        (0.2, 0.030),
        (0.40, 0.006),
        (0.60, 0.004),
        (0.80, 0.0),
        (0.95, 0.010),
        (1.08, 0.030),
        (1.2, 0.055),
    ),
    deck=tight(
        (-2.17, 0.880),
        (-2.05, 0.945),
        (-1.85, 0.985),
        (-1.5, 1.025),
        (-1.12, 1.070),
        (-0.8, 1.075),
        (0.4, 1.060),
        (1.6, 1.095),
        (2.1, 1.08),
    ),
    nose=flow(
        (0.2, -1.98), (0.32, -2.085), (0.50, -2.145), (0.70, -2.150), (0.88, -2.125), (1.0, -2.07)
    ),
    tail=flow(
        (0.2, 1.98),
        (0.35, 2.095),
        (0.55, 2.135),
        (0.70, 2.110),
        (0.88, 2.095),
        (1.05, 2.05),
        (1.2, 1.97),
    ),
    floor=tight((-2.1, 0.34), (-1.7, 0.27), (-1.0, 0.235), (1.0, 0.235), (1.6, 0.27), (2.1, 0.36)),
    waist=flow((-1.0, 0.825), (-0.3, 0.846), (0.6, 0.842), (1.8, 0.785)),
    tumble=flow((1.02, 0.0), (1.2, 0.036), (1.45, 0.105), (1.62, 0.165)),
    roof=flow((-0.5, 1.525), (-0.1, 1.590), (0.4, 1.625), (1.0, 1.618), (1.8, 1.570)),
    screen=((-1.20, 1.05), (-0.40, 1.555), 0.024, 0.14),
    back=((2.03, 1.06), (1.700, 1.56), 0.018, 0.07),
    start=0.96,
    crown=0.05,
    bow=(0.075, 0.085),
    stern=(0.060, 0.070),
    round_=dict(shoulder=0.045, nose=0.045, tail=0.045, roof=0.075, pillar=0.045, belt=0.02),
    flare=(0.012, 0.06),
)


def build():
    b = Build("Crest")
    s = CAR.skin(under=0.28)
    CAR.windows(
        s,
        [
            ([(-0.865, 1.070), (-0.355, 1.478), (0.150, 1.515), (0.150, 1.068)], 0.03),
            ([(0.232, 1.068), (0.232, 1.515), (1.010, 1.498), (1.095, 1.085)], 0.03),
            ([(1.165, 1.090), (1.095, 1.488), (1.400, 1.462), (1.560, 1.180)], 0.03),
        ],
        (mirrored([(0.655, 1.515), (0.790, 1.085)]), 0.06),
        (mirrored([(0.610, 1.500), (0.690, 1.150)]), 0.07),
        dark=[
            (
                [
                    (-0.950, 1.045),
                    (-0.345, 1.505),
                    (0.20, 1.540),
                    (1.05, 1.520),
                    (1.455, 1.490),
                    (1.660, 1.140),
                    (1.180, 1.052),
                ],
                0.03,
            )
        ],
    )
    corner = lambda m: (m[:, 2] < -1.72) & (m[:, 5] < 0.10)
    # A grille like a shield, day lamps like eyebrows over it, headlamps below them.
    face = Outline("front", mirrored([(0.400, 0.905), (0.500, 0.780), (0.420, 0.600)]), 0.03)
    s.mark("chrome", face, ahead, at=0.012)
    s.mark("grille", face, ahead, over=("chrome",))
    brow = Outline(
        "front",
        [(0.520, 0.842), (0.500, 0.880), (0.830, 0.918), (0.900, 0.915), (0.900, 0.885)],
        0.012,
    )
    s.mark("bezel", brow, corner, at=0.008)
    s.mark("lamp", brow, corner, over=("bezel",))
    head = Outline(
        "front",
        [(0.560, 0.600), (0.575, 0.745), (0.830, 0.775), (0.870, 0.740), (0.850, 0.610)],
        0.025,
    )
    s.mark("bezel", head, corner, at=0.010)
    s.mark("lamp", head, corner, over=("bezel",))
    low = Outline("front", mirrored([(0.520, 0.500), (0.600, 0.385)]), 0.025)
    s.mark("trim", low, ahead, at=0.03)
    s.mark("grille", low, ahead, over=("trim",))
    s.mark("skid", Outline("front", mirrored([(0.440, 0.350), (0.520, 0.250)]), 0.02), ahead)
    end = lambda m: (m[:, 2] > 1.70) & (m[:, 5] > -0.1)
    lights = Outline(
        "front",
        [(0.520, 0.885), (0.500, 1.020), (0.700, 1.045), (0.880, 1.030), (0.880, 0.915)],
        0.025,
    )
    s.mark("bezel", lights, end, at=0.005)
    s.mark("tail", lights, end, over=("bezel",))
    s.mark(
        "clear",
        Outline("front", [(0.515, 0.89), (0.51, 0.945), (0.66, 0.945), (0.68, 0.89)], 0.01),
        end,
        over=("tail",),
    )
    s.mark("gloss", Outline("front", mirrored([(0.500, 1.005), (0.505, 0.955)]), 0.01), behind)
    s.mark("skid", Outline("front", mirrored([(0.480, 0.400), (0.540, 0.290)]), 0.02), behind)
    s.mark("trim", Outline("front", mirrored([(0.880, 0.520), (0.880, 0.250)]), 0.02), end)
    s.mark(
        "tail",
        Outline("front", [(0.600, 0.560), (0.600, 0.595), (0.780, 0.595), (0.780, 0.560)], 0.01),
        end,
    )
    cladding(s, CAR, 0.385, 0.052)
    skin = ("paint", "seal", "trim", "gloss")
    s.gap(
        Outline(
            "side",
            [
                (-0.86, 0.300),
                (-0.905, 0.60),
                (-0.900, 1.040),
                (-0.360, 1.518),
                (0.190, 1.555),
                (0.190, 0.300),
            ],
            0.04,
        ),
        lambda m: aside(m) & (m[:, 1] < 1.5),
        over=skin,
    )
    s.gap(
        Outline(
            "side",
            [
                (0.190, 0.300),
                (0.190, 1.555),
                (1.050, 1.535),
                (1.140, 1.060),
                (1.100, 0.86),
                (0.830, 0.56),
                (0.800, 0.300),
            ],
            0.05,
        ),
        lambda m: aside(m) & (m[:, 2] > 0.21) & (m[:, 1] < 1.5),
        over=skin,
    )
    s.gap(
        Outline("top", [(-0.745, -2.3), (0.745, -2.3), (0.800, -1.0), (-0.800, -1.0)], 0.02),
        lambda m: above(m) & (m[:, 2] < -1.14) & (m[:, 2] > -2.02),
    )
    s.gap(lambda p: p[..., 1] - 0.925, lambda m: ahead(m) & (m[:, 0] < 0.74) & (m[:, 2] < -1.9))
    s.gap(
        Outline(
            "front", mirrored([(0.690, 1.535), (0.745, 1.10), (0.620, 1.055), (0.620, 0.560)]), 0.03
        ),
        lambda m: behind(m) & (m[:, 2] > 1.6),
        over=skin,
    )
    s.gap(lambda p: p[..., 1] - 0.795, lambda m: (m[:, 3] > 0.5) & (m[:, 2] < -1.72))
    s.gap(lambda p: p[..., 1] - 0.70, lambda m: (m[:, 3] > 0.5) & (m[:, 2] > 1.72))
    b.body(s, looks(tint=0.55, skid=dict(colour="aeb2b5", stuff="alloy")))
    b.liner(
        s,
        lambda m: (
            (m[:, 2] > -1.16)
            & ((m[:, 2] < 1.92) | (m[:, 1] > 1.13))
            & ((m[:, 1] > 0.28) | (m[:, 4] < -0.5))
        ),
        0.045,
        [
            (0.300, "1f2022", "cloth"),
            (1.05, "2b2c2f", "plastic"),
            (1.50, "9d9b95", "plastic"),
            (9, "c0beb6", "cloth"),
        ],
        skip=CUTS,
    )
    trim(b)
    parts.cabin(
        b,
        CAR,
        (0.385, 0.66, 0.02),
        (0.77, 1.035, -1.16, -0.62),
        "26272b",
        rear=[(0.70, 0.67, 0.88, 0.58)],
        glass=(1.415, -0.47),
        shelf=(0.66, 1.08, 1.86, 0.985),
        stuff="leather",
    )
    CAR.hubs(b, 0.775)
    b.wheels = dict(
        Wheel=parts.alloy_wheel(
            CAR.radius, 0.222, 0.215, spokes=5, split=0.030, colour="aab0b4", width=0.030
        )
    )
    return b


def trim(b):
    paint = dict(colour="ffffff", stuff="paint")
    with b.both():
        for x in (0.640, 0.742):
            at, turn = parts.seat_on(CAR.solid, x, 0.688)
            parts.eye(b, x, 0.688, at[2] + 0.050, 0.038, turn=turn * 0.6, deep=0.06)
        line = [(0.535, 0.862), (0.62, 0.874), (0.72, 0.886), (0.80, 0.896), (0.835, 0.899)]
        z = [parts.seat_on(CAR.solid, x, y)[0][2] + 0.012 for x, y in line]
        b.tube(
            [[x, y, w] for (x, y), w in zip(line, z, strict=True)],
            0.011,
            "f4f7fa",
            "head",
            sides=6,
            flat=0.8,
        )
        parts.signal(b, CAR, 0.720, 0.425, 0.16, 0.020, "d98a35", "amber", away=0.004)
        parts.mirror(b, 0.905, 1.115, -0.735, w=0.19, h=0.135, foot=(0.835, 1.075, -0.74), **paint)
        for z in (0.06, 0.98):
            parts.handle(b, CAR.solid, z, 0.955, long=0.16, **paint)
        # Roof rails on their feet.
        rail = [
            [0.655, CAR.lift(z, 0.655) + h, z]
            for z, h in (
                (-0.18, 0.004),
                (-0.08, 0.040),
                (0.45, 0.045),
                (1.05, 0.042),
                (1.50, 0.036),
                (1.60, 0.0),
            )
        ]
        b.tube(rail, 0.015, "a9adb0", "alloy", sides=8, n=16)
        parts.flaps(b, CAR, 0.780, 0.19, 0.12)
    # Dark studs across the grille instead of bars.
    for y in (0.635, 0.680, 0.725, 0.770, 0.815, 0.860):
        half = np.interp(y, [0.60, 0.78, 0.905], [0.40, 0.475, 0.385])
        parts.bars(b, CAR, (y,), half, 0.0065, "3a3d41", "gloss", away=0.012, flat=1.3)
    parts.bars(b, CAR, (0.415, 0.455), 0.55, 0.008)
    b.at(0, 0.752, -2.146, ry=180)
    b.shape(
        lambda p: meet(
            np.hypot(p[..., 0], p[..., 1] * 1.25) - 0.062, np.abs(p[..., 2]) - 0.006, 0.004
        ),
        (-0.07, -0.06, -0.01),
        (0.07, 0.06, 0.01),
        0.006,
        "c9cdd0",
        "chrome",
        error=0.0008,
    )
    b.at()
    parts.plate(b, 0, 0.555, -2.158, rear=False)
    parts.plate(b, 0, 0.765, 2.118, rear=True, tilt=-2)
    parts.wiper(b, CAR.solid, (0.46, 1.075), (-0.18, 1.14))
    parts.wiper(b, CAR.solid, (-0.20, 1.070), (-0.70, 1.22))
    b.at(0, CAR.lift(1.52), 1.52)
    b.shape(
        lambda p: (
            meet(
                np.abs(p[..., 0]) - 0.024 * np.clip((p[..., 2] + 0.09) / 0.1, 0.05, 1),
                p[..., 1] - 0.055 * np.clip((p[..., 2] + 0.09) / 0.14, 0, 1),
                0.012,
            )
            + np.maximum(p[..., 2] - 0.05, 0)
        ),
        (-0.03, -0.02, -0.09),
        (0.03, 0.06, 0.06),
        0.006,
        "ffffff",
        "paint",
        error=0.001,
    )
    b.at()


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1])

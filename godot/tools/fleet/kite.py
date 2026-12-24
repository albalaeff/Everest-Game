"""Kite: a small rounded family hatchback, the commonest private car of the 2010s in Kathmandu."""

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
    flow,
    housing,
    looks,
    mirrored,
    tight,
)

CAR = Shell(
    axle=1.18,
    radius=0.28,
    well=0.330,
    wide=1.49,
    span=(-1.79, 1.63),
    plan=flow(
        (-1.75, 0.600),
        (-1.5, 0.688),
        (-1.18, 0.728),
        (-0.4, 0.744),
        (0.4, 0.745),
        (1.1, 0.733),
        (1.45, 0.690),
        (1.62, 0.630),
    ),
    profile=flow(
        (0.2, 0.040),
        (0.36, 0.010),
        (0.55, 0.0),
        (0.72, 0.006),
        (0.86, 0.004),
        (0.98, 0.022),
        (1.1, 0.05),
    ),
    deck=tight(
        (-1.80, 0.700),
        (-1.68, 0.775),
        (-1.5, 0.850),
        (-1.25, 0.920),
        (-0.95, 0.985),
        (-0.6, 1.0),
        (0.4, 0.985),
        (1.3, 1.0),
        (1.6, 0.99),
    ),
    nose=flow(
        (0.2, -1.640),
        (0.32, -1.735),
        (0.45, -1.765),
        (0.58, -1.760),
        (0.70, -1.735),
        (0.82, -1.690),
    ),
    tail=flow(
        (0.2, 1.50),
        (0.32, 1.585),
        (0.45, 1.612),
        (0.58, 1.600),
        (0.68, 1.565),
        (0.85, 1.555),
        (1.0, 1.52),
        (1.1, 1.47),
    ),
    floor=tight((-1.75, 0.27), (-1.3, 0.21), (-0.8, 0.20), (0.8, 0.20), (1.3, 0.22), (1.6, 0.30)),
    waist=flow((-1.0, 0.690), (-0.3, 0.706), (0.6, 0.700), (1.4, 0.655)),
    tumble=flow((0.95, 0.0), (1.15, 0.040), (1.38, 0.108), (1.5, 0.155)),
    roof=flow((-0.45, 1.385), (-0.1, 1.445), (0.35, 1.472), (0.8, 1.462), (1.3, 1.418)),
    screen=((-1.04, 0.965), (-0.33, 1.425), 0.022, 0.12),
    back=((1.56, 0.965), (1.255, 1.42), 0.018, 0.06),
    start=0.88,
    bow=(0.090, 0.075),
    stern=(0.050, 0.055),
    round_=dict(shoulder=0.052, nose=0.055, tail=0.05, roof=0.075, pillar=0.045, belt=0.022),
    flare=(0.014, 0.055),
)


def build():
    b = Build("Kite")
    s = CAR.skin(under=0.24)
    CAR.windows(
        s,
        [
            ([(-0.790, 0.975), (-0.325, 1.365), (0.105, 1.385), (0.105, 0.965)], 0.035),
            ([(0.200, 0.965), (0.200, 1.385), (0.86, 1.368), (1.120, 1.10), (1.110, 1.000)], 0.045),
        ],
        (mirrored([(0.530, 1.385), (0.655, 0.985)]), 0.05),
        (mirrored([(0.500, 1.365), (0.560, 1.015)]), 0.06),
    )
    corner = lambda m: (m[:, 2] < -1.30) & (m[:, 5] < 0.15)
    head = Outline(
        "front",
        [
            (0.365, 0.668),
            (0.440, 0.775),
            (0.640, 0.868),
            (0.722, 0.862),
            (0.690, 0.735),
            (0.600, 0.668),
        ],
        0.035,
    )
    s.mark("bezel", head, corner, at=0.006)
    s.mark("lamp", head, corner, over=("bezel",))
    s.mark(
        "grille",
        Outline("front", mirrored([(0.290, 0.725), (0.330, 0.690), (0.300, 0.665)]), 0.012),
        ahead,
    )
    low = Outline("front", mirrored([(0.400, 0.500), (0.470, 0.330)]), 0.035)
    s.mark("bezel", low, ahead, at=0.010)
    s.mark("grille", low, ahead, over=("bezel",))
    fog = Outline("front", [(0.535, 0.395), (0.535, 0.490), (0.635, 0.480), (0.635, 0.395)], 0.03)
    s.mark("bezel", fog, corner)
    lights = Outline(
        "front",
        [(0.545, 0.770), (0.560, 0.985), (0.635, 1.020), (0.735, 1.000), (0.735, 0.770)],
        0.03,
    )
    end = lambda m: (m[:, 2] > 1.30) & (m[:, 5] > -0.1)
    s.mark("bezel", lights, end, at=0.005)
    s.mark("tail", lights, end, over=("bezel",))
    s.mark("amber", lambda p: 0.945 - p[..., 1], end, over=("tail",))
    s.mark("clear", lambda p: p[..., 1] - 0.820, end, over=("tail",))
    skin = ("paint", "seal")
    s.gap(
        Outline(
            "side",
            [
                (-0.800, 0.262),
                (-0.835, 0.60),
                (-0.835, 0.955),
                (-0.345, 1.402),
                (0.152, 1.422),
                (0.152, 0.262),
            ],
            0.04,
        ),
        aside,
        over=skin,
    )
    s.gap(
        Outline(
            "side",
            [
                (0.152, 0.262),
                (0.152, 1.422),
                (0.880, 1.405),
                (1.170, 1.100),
                (1.160, 0.84),
                (0.860, 0.52),
                (0.800, 0.262),
            ],
            0.05,
        ),
        lambda m: aside(m) & (m[:, 2] > 0.17),
        over=skin,
    )
    s.gap(
        Outline("top", [(-0.62, -1.80), (0.62, -1.80), (0.690, -0.80), (-0.690, -0.80)], 0.02),
        lambda m: above(m) & (m[:, 2] < -0.96) & (m[:, 2] > -1.62),
    )
    s.gap(
        lambda p: p[..., 2] + 1.665 - 0.11 * (p[..., 0] / 0.7) ** 2,
        lambda m: above(m) & (m[:, 0] < 0.60) & (m[:, 2] < -1.4),
    )
    s.gap(
        Outline(
            "front", mirrored([(0.560, 1.395), (0.600, 1.02), (0.530, 0.99), (0.520, 0.640)]), 0.03
        ),
        lambda m: behind(m) & (m[:, 2] > 1.0),
        over=skin,
    )
    # The seam between bumper and wing.
    s.gap(lambda p: p[..., 1] - 0.655, lambda m: (m[:, 3] > 0.5) & (m[:, 2] < -1.30))
    s.gap(lambda p: p[..., 1] - 0.655, lambda m: (m[:, 3] > 0.5) & (m[:, 2] > 1.36))
    b.body(s, looks(lamp=housing(0.19, "9da2a5")))
    b.liner(
        s,
        lambda m: (
            (m[:, 2] > -1.0)
            & ((m[:, 2] < 1.44) | (m[:, 1] > 1.02))
            & ((m[:, 1] > 0.24) | (m[:, 4] < -0.5))
        ),
        0.040,
        [
            (0.262, "26272a", "cloth"),
            (0.96, "3a3b3e", "plastic"),
            (1.36, "a7a59d", "plastic"),
            (9, "c3c0b6", "cloth"),
        ],
        skip=CUTS,
    )
    trim(b)
    parts.cabin(
        b,
        CAR,
        (0.345, 0.56, 0.02),
        (0.63, 0.955, -1.0, -0.56),
        "3d4048",
        rear=[(0.61, 0.57, 0.80, 0.52)],
        glass=(1.325, -0.42),
        shelf=(0.56, 1.02, 1.42, 0.93),
        width=0.47,
    )
    CAR.hubs(b, 0.640)
    b.wheels = dict(
        Wheel=parts.steel_wheel(CAR.radius, 0.172, 0.155, colour="c0c3c4", cap="b4b8ba", holes=7)
    )
    return b


def trim(b):
    paint = dict(colour="ffffff", stuff="paint")
    with b.both():
        parts.lamp(b, 0.545, 0.738, -1.585, 0.094, 0.064, deep=0.065, spin=14)
        parts.lamp(
            b,
            0.655,
            0.828,
            -1.435,
            0.034,
            0.028,
            deep=0.02,
            bulb=False,
            colour="e2a05a",
            stuff="amber",
            spin=30,
        )
        at, turn = parts.seat_on(CAR.solid, 0.585, 0.442)
        parts.eye(b, 0.585, 0.442, at[2] - 0.004, 0.030, turn=turn)
        parts.mirror(b, 0.750, 1.005, -0.665, w=0.17, h=0.115, foot=(0.700, 0.965, -0.67), **paint)
        for z in (0.035, 0.86):
            parts.handle(b, CAR.solid, z, 0.865, long=0.13, **paint)
        parts.flaps(b, CAR, 0.635, 0.15, 0.14)
    parts.bars(b, CAR, (0.695,), 0.285, 0.010, "c9cdd0", "chrome", away=0.008, flat=0.6)
    parts.bars(b, CAR, (0.375, 0.415, 0.455), 0.40, 0.007)
    parts.plate(b, 0, 0.560, -1.785, rear=False)
    parts.plate(b, 0, 0.760, 1.575, rear=True, tilt=-3)
    parts.wiper(b, CAR.solid, (0.38, 0.985), (-0.14, 1.06))
    parts.wiper(b, CAR.solid, (-0.16, 0.980), (-0.585, 1.13))
    b.tube([[0, 1.455, 1.12], [0, 1.60, 1.25]], [0.004, 0.0015], "1a1b1c", "rubber", sides=5)
    parts.pipe(b, [[-0.36, 0.22, 0.9], [-0.42, 0.225, 1.4], [-0.43, 0.215, 1.60]], 0.019)


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1])

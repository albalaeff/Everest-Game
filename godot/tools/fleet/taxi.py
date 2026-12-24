"""Rank: the white hatchback of every Kathmandu taxi rank, a small Indian-built five-door."""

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
    band,
    behind,
    flow,
    housing,
    looks,
    mirrored,
    tight,
)
from solid import meet

A, R = 1.0875, 0.262
CAR = Shell(
    axle=A,
    radius=R,
    well=0.305,
    wide=1.434,
    span=(-1.64, 1.64),
    plan=flow(
        (-1.62, 0.612),
        (-1.45, 0.660),
        (-1.09, 0.700),
        (-0.4, 0.716),
        (0.4, 0.717),
        (1.0, 0.704),
        (1.4, 0.668),
        (1.6, 0.628),
    ),
    profile=flow(
        (0.2, 0.045), (0.34, 0.012), (0.52, 0.0), (0.70, 0.004), (0.86, 0.018), (1.0, 0.045)
    ),
    deck=tight(
        (-1.62, 0.725),
        (-1.50, 0.762),
        (-1.30, 0.812),
        (-1.05, 0.866),
        (-0.80, 0.918),
        (-0.5, 0.945),
        (0.3, 0.915),
        (1.3, 0.885),
        (1.5, 0.875),
        (1.7, 0.86),
    ),
    nose=flow((0.2, -1.47), (0.38, -1.525), (0.55, -1.535), (0.68, -1.525), (0.8, -1.505)),
    tail=flow((0.2, 1.44), (0.4, 1.515), (0.6, 1.54), (0.75, 1.532), (0.86, 1.50), (1.0, 1.44)),
    floor=tight((-1.6, 0.30), (-1.2, 0.235), (-0.8, 0.215), (0.8, 0.215), (1.2, 0.24), (1.6, 0.33)),
    waist=flow((-1.0, 0.655), (-0.3, 0.676), (0.6, 0.674), (1.3, 0.630)),
    tumble=flow((0.88, 0.0), (1.1, 0.042), (1.30, 0.098), (1.42, 0.145)),
    roof=flow((-0.45, 1.318), (-0.1, 1.370), (0.35, 1.392), (0.8, 1.383), (1.15, 1.352)),
)


def build():
    b = Build("Rank")
    s = CAR.skin()
    CAR.windows(
        s,
        [
            ([(-0.655, 0.912), (-0.262, 1.292), (0.130, 1.300), (0.130, 0.888)], 0.03),
            ([(0.222, 0.886), (0.222, 1.300), (0.80, 1.286), (0.925, 1.02), (0.925, 0.872)], 0.035),
        ],
        (mirrored([(0.522, 1.318), (0.62, 0.945)]), 0.045),
        (mirrored([(0.500, 1.300), (0.565, 0.925)]), 0.05),
    )
    corner = lambda m: ahead(m) | (m[:, 2] < -1.36)
    head = Outline("front", [(0.375, 0.585), (0.375, 0.722), (0.640, 0.716), (0.640, 0.592)], 0.012)
    s.mark("bezel", head, corner, at=0.008)
    s.mark("lamp", head, corner, over=("bezel",))
    s.mark("grille", Outline("front", mirrored([(0.36, 0.708), (0.36, 0.610)]), 0.010), ahead)
    lights = Outline("front", [(0.500, 0.60), (0.500, 0.815), (0.665, 0.815), (0.665, 0.60)], 0.012)
    end = lambda m: m[:, 2] > 1.36
    s.mark("bezel", lights, end, at=0.006)
    s.mark("tail", lights, end, over=("bezel",))
    s.mark("amber", lambda p: 0.742 - p[..., 1], end, over=("tail",))
    s.mark("clear", lambda p: p[..., 1] - 0.652, end, over=("tail",))
    # The rank's red and grey bands, and the rubbing strip under them.
    flank = lambda m: aside(m) & (np.abs(m[:, 2]) < 1.5) & (m[:, 1] < 0.72)
    s.mark("strip", band(0.500, 0.532), lambda m: flank(m) & (np.abs(m[:, 2]) < 0.80))
    s.mark("red", band(0.545, 0.590), flank)
    s.mark("grey", band(0.603, 0.622), flank)
    skin = ("paint", "seal", "strip", "red", "grey")
    s.gap(
        Outline(
            "side",
            [
                (-0.725, 0.272),
                (-0.725, 0.885),
                (-0.700, 0.925),
                (-0.285, 1.327),
                (0.176, 1.336),
                (0.176, 0.272),
            ],
            0.03,
        ),
        aside,
        over=skin,
    )
    s.gap(
        Outline(
            "side",
            [
                (0.176, 0.272),
                (0.176, 1.336),
                (0.835, 1.322),
                (0.985, 1.02),
                (0.985, 0.74),
                (0.735, 0.44),
                (0.700, 0.272),
            ],
            0.035,
        ),
        lambda m: aside(m) & (m[:, 2] > 0.19),
        over=skin,
    )
    s.gap(
        Outline("top", [(-0.618, -1.60), (0.618, -1.60), (0.640, -0.80), (-0.640, -0.80)], 0.03),
        lambda m: above(m) & (m[:, 2] < -0.815) & (m[:, 2] > -1.50),
    )
    s.gap(lambda p: p[..., 1] - 0.742, lambda m: ahead(m) & (m[:, 2] < -1.3) & (m[:, 0] < 0.63))
    s.gap(
        Outline(
            "front", mirrored([(0.520, 1.328), (0.590, 0.90), (0.485, 0.86), (0.485, 0.545)]), 0.03
        ),
        lambda m: behind(m) & (m[:, 2] > 0.9),
        over=skin,
    )
    band_ = dict(stuff="lacquer")
    b.body(
        s,
        looks(
            lamp=housing(0.13, "9da2a5"),
            red=dict(colour="b3262b", **band_),
            grey=dict(colour="5d636b", **band_),
            strip=dict(
                colour="161718", stuff="plastic", sink=-0.007, wall="161718", wall_stuff="plastic"
            ),
        ),
    )
    b.liner(
        s,
        lambda m: (
            (m[:, 2] > -0.86)
            & ((m[:, 2] < 1.38) | (m[:, 1] > 0.92))
            & ((m[:, 1] > 0.24) | (m[:, 4] < -0.5))
        ),
        0.038,
        [
            (0.262, "2b2a29", "cloth"),
            (0.88, "4b4a48", "plastic"),
            (1.325, "8d8b84", "plastic"),
            (9, "b7b4aa", "cloth"),
        ],
        skip=CUTS,
    )
    trim(b)
    CAR.hubs(b, 0.615)
    for x, n in ((0.335, "R"), (-0.335, "L")):
        b.place("SeatF" + n, x, 0.52, 0.02)
        b.place("SeatR" + n, x, 0.53, 0.76)
    b.place("Helm", 0.335, 0.80, -0.36)
    b.wheels = dict(Wheel=parts.steel_wheel(R, 0.155, 0.150, holes=10))
    return b


def trim(b):
    black, bright = "18191a", "c9cdd0"
    fine = dict(error=0.0015, half=True)
    with b.both():
        b.shape(
            CAR.bumper(-1.8, -1.40, 0.385, 0.565),
            (0, 0.36, -1.70),
            (0.76, 0.60, -1.36),
            0.009,
            black,
            "plastic",
            **fine,
        )
        b.shape(
            CAR.bumper(1.40, 1.8, 0.400, 0.575, True),
            (0, 0.38, 1.36),
            (0.76, 0.60, 1.70),
            0.009,
            black,
            "plastic",
            **fine,
        )
        # Chrome strips let into the bumpers.
        for way, z0, z1, y in ((-1, -1.8, -1.45, 0.520), (1, 1.45, 1.8, 0.530)):
            low = CAR.bumper(z0, z1, y - 0.2, y + 0.2, way > 0)
            strip = lambda p, y=y, low=low: meet(
                low(p) - 0.004, np.abs(p[..., 1] - y) - 0.011, 0.004
            )
            b.shape(
                strip,
                (0, y - 0.03, min(z0, z1) + 0.09),
                (0.77, y + 0.03, max(z0, z1) - 0.09),
                0.007,
                bright,
                "chrome",
                error=0.001,
                half=True,
            )
        parts.lamp(b, 0.508, 0.655, -1.445, 0.135, 0.075, deep=0.07)
        at, turn = parts.seat_on(CAR.bumper(-1.8, -1.40, 0.385, 0.565), 0.53, 0.428)
        b.at(at[0], at[1] - 0.025, at[2], ry=turn)
        b.box(0.13, 0.05, 0.02, "cf6d18", "amber", r=0.006)
        b.at()
        parts.mirror(b, 0.735, 0.955, -0.60, w=0.15, h=0.095, foot=(0.655, 0.925, -0.60))
        for z in (0.075, 0.700):
            parts.handle(b, CAR.solid, z, 0.775, long=0.12)
        parts.flaps(b, CAR, 0.615, 0.17, 0.19)
    parts.bars(b, CAR, (0.628, 0.648, 0.668, 0.688), 0.352, 0.0052)
    parts.bars(b, CAR, (0.7125,), 0.355, 0.006, bright, "chrome", away=-0.002)
    parts.plate(b, 0, 0.475, -1.648, rear=False)
    parts.plate(b, 0, 0.475, 1.612, rear=True)
    parts.wiper(b, CAR.solid, (0.30, 0.935), (-0.16, 1.02))
    parts.wiper(b, CAR.solid, (-0.20, 0.930), (-0.545, 1.10))
    parts.rack(b, CAR, (-0.02, 0.36, 0.76), 0.50, 0.055, "b9bcbd")
    sign(b, 0, CAR.lift(-0.055) + 0.075, -0.055)
    b.tube(
        [[-0.60, 0.93, -0.80], [-0.615, 1.25, -0.72], [-0.62, 1.60, -0.62]],
        [0.004, 0.0012],
        "2a2b2c",
        "steel",
        sides=5,
    )
    parts.pipe(b, [[-0.36, 0.25, 0.9], [-0.40, 0.255, 1.4], [-0.41, 0.25, 1.60]], 0.020)
    inside(b)


def sign(b, x, y, z):
    """The yellow box every taxi carries, TAXI on both its faces."""
    b.at(x, y, z)
    b.box(0.46, 0.135, 0.12, "e9b418", "gloss", r=0.018, seg=3)
    for s in (-1, 1):
        parts.label(
            b,
            (x, y + 0.0675, z + s * 0.0612),
            0.40,
            0.125,
            "taxi",
            0 if s > 0 else 180,
            "e9b418",
            value=2.0,
        )


def inside(b):
    cloth, black = "5a5148", "232426"
    with b.near():
        parts.dash(b, 0.60, 0.885, -0.84, -0.50, colour=black, hood=(0.335, 0.11))
        parts.pane(b, -0.62, 0.62, 0.25, 0.88, -0.80, "141414", "dark", back=True)
        parts.steering(b, 0.335, 0.80, -0.36, tilt=64, r=0.18, spokes=2)
        parts.gauges(b, 0.335, 0.862, -0.515, tilt=70)
        for x in (-0.335, 0.335):
            parts.seat(b, x, 0.52, 0.02, wide=0.46, colour=cloth, back=0.58)
        parts.bench(b, -0.60, 0.60, 0.53, 0.76, back=0.48, colour=cloth, lean=20, parts=2)
        parts.lying(b, -0.55, 0.55, 0.98, 1.36, 0.845, "2c2b2a", "cloth")
        parts.lever(b, 0, 0.26, -0.34)
        parts.looking_glass(b, 0, 1.245, -0.36)
        # Prayer beads from the mirror, a brass charm at their end.
        for k in range(9):
            b.at(0.0, 1.235 - k * 0.017, -0.352)
            b.ball(0.0085, 0.0085, 0.0085, "7b2a1c", "gloss", sides=6, rings=4)
        b.at(0.0, 1.065, -0.352)
        b.ball(0.02, 0.022, 0.008, "d8a21e", "gloss", sides=10, rings=6)
        b.at()


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1])

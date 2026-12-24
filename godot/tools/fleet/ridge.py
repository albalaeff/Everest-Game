"""Ridge: the upright Indian jeep that carries half of Nepal over its hill roads."""

import numpy as np
import parts
from kit import STUFF, Build, block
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
    housing,
    looks,
    mirrored,
    tight,
)
from solid import join, swell


class Jeep(Shell):
    def extra(self, p, d):
        # A scoop on the bonnet and a fold that runs from the lamps to the tail.
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        scoop = block(p, (0, 1.155, -1.52), (0.27, 0.050, 0.30), 0.03)
        d = join(d, np.where(z < -1.0, scoop, 1.0), 0.02)
        return d - 0.009 * swell(y, 0.985, 0.045) * (x > 0.6) * (np.abs(z) < 2.1)


CAR = Jeep(
    axle=1.34,
    radius=0.365,
    well=0.430,
    wide=1.82,
    span=(-2.14, 2.19),
    plan=flow(
        (-2.1, 0.835),
        (-1.7, 0.880),
        (-1.2, 0.898),
        (-0.4, 0.904),
        (0.5, 0.905),
        (1.4, 0.900),
        (2.0, 0.868),
        (2.2, 0.835),
    ),
    profile=flow(
        (0.2, 0.030), (0.42, 0.004), (0.70, 0.0), (1.0, 0.006), (1.15, 0.022), (1.3, 0.045)
    ),
    deck=tight(
        (-2.14, 1.060),
        (-2.02, 1.095),
        (-1.7, 1.125),
        (-1.3, 1.150),
        (-1.0, 1.175),
        (0.0, 1.170),
        (2.2, 1.165),
    ),
    nose=flow((0.3, -2.055), (0.55, -2.075), (0.80, -2.080), (1.00, -2.065), (1.1, -2.045)),
    tail=flow((0.3, 2.09), (0.55, 2.13), (0.80, 2.14), (1.05, 2.125), (1.3, 2.09)),
    floor=tight((-2.1, 0.46), (-1.7, 0.38), (-1.0, 0.34), (1.0, 0.34), (1.7, 0.40), (2.1, 0.48)),
    waist=flow((-1.0, 0.850), (-0.3, 0.868), (0.8, 0.868), (2.1, 0.838)),
    tumble=flow((1.12, 0.0), (1.35, 0.028), (1.62, 0.078), (1.85, 0.135)),
    roof=flow((-0.6, 1.800), (-0.1, 1.850), (0.6, 1.876), (1.3, 1.870), (2.1, 1.830)),
    screen=((-1.02, 1.17), (-0.55, 1.815), 0.022, 0.09),
    back=((2.115, 1.15), (2.02, 1.82), 0.012, 0.035),
    start=1.05,
    crown=0.045,
    bow=(0.035, 0.040),
    stern=(0.025, 0.045),
    round_=dict(
        shoulder=0.040, nose=0.035, tail=0.045, roof=0.06, back=0.05, pillar=0.040, belt=0.018
    ),
    flare=(0.020, 0.075),
    deep=0.28,
)


def build():
    b = Build("Ridge")
    s = CAR.skin(under=0.40)
    CAR.windows(
        s,
        [
            ([(-0.785, 1.190), (-0.505, 1.705), (0.150, 1.735), (0.150, 1.185)], 0.03),
            ([(0.240, 1.185), (0.240, 1.735), (1.020, 1.735), (1.020, 1.185)], 0.03),
            ([(1.150, 1.185), (1.150, 1.735), (1.840, 1.715), (1.900, 1.190)], 0.04),
        ],
        (mirrored([(0.690, 1.760), (0.790, 1.205)]), 0.05),
        (mirrored([(0.620, 1.740), (0.660, 1.230)]), 0.05),
    )
    corner = lambda m: (m[:, 2] < -1.80) & (m[:, 5] < 0.10)
    face = Outline("front", mirrored([(0.420, 1.010), (0.420, 0.790)]), 0.025)
    s.mark("chrome", face, ahead, at=0.010)
    s.mark("grille", face, ahead, over=("chrome",))
    head = Outline(
        "front",
        [(0.500, 0.800), (0.500, 1.005), (0.800, 0.995), (0.835, 0.970), (0.835, 0.805)],
        0.03,
    )
    s.mark("bezel", head, corner, at=0.008)
    s.mark("lamp", head, corner, over=("bezel",))
    end = lambda m: (m[:, 2] > 1.85) & (m[:, 5] > -0.1)
    # Round the corner to an upright edge on the side, whatever the shoulder does there.
    back = Outline("front", [(0.700, 0.820), (0.700, 1.360), (1.200, 1.360), (1.200, 0.820)], 0.02)
    lights = lambda p: np.maximum(back(p), 2.035 - p[..., 2])
    s.mark("bezel", lights, end, at=0.005)
    s.mark("tail", lights, end, over=("bezel",))
    s.mark("amber", lambda p: 1.19 - p[..., 1], end, over=("tail",))
    s.mark("clear", lambda p: p[..., 1] - 0.925, end, over=("tail",))
    cladding(s, CAR, 0.500, 0.065)
    skin = ("paint", "seal", "trim")
    s.gap(
        Outline(
            "side",
            [
                (-0.860, 0.415),
                (-0.885, 0.80),
                (-0.880, 1.165),
                (-0.545, 1.768),
                (0.195, 1.795),
                (0.195, 0.415),
            ],
            0.05,
        ),
        aside,
        over=skin,
    )
    s.gap(
        Outline(
            "side",
            [
                (0.195, 0.415),
                (0.195, 1.795),
                (1.080, 1.795),
                (1.080, 1.12),
                (0.870, 0.72),
                (0.830, 0.415),
            ],
            0.05,
        ),
        lambda m: aside(m) & (m[:, 2] > 0.21),
        over=skin,
    )
    s.gap(
        Outline("top", [(-0.775, -2.4), (0.775, -2.4), (0.800, -0.90), (-0.800, -0.90)], 0.02),
        lambda m: above(m) & (m[:, 2] < -1.01) & (m[:, 2] > -2.04),
    )
    s.gap(lambda p: p[..., 1] - 1.055, lambda m: ahead(m) & (m[:, 0] < 0.78) & (m[:, 2] < -1.9))
    s.gap(
        Outline("front", mirrored([(0.685, 1.795), (0.690, 0.560)]), 0.04),
        lambda m: behind(m) & (m[:, 2] > 1.8),
        over=skin,
    )
    b.body(
        s,
        looks(
            tint=0.45,
            lamp=housing(0.13, "9da2a5"),
            chrome=dict(
                colour="c9cdd0", stuff="chrome", sink=-0.004, wall="c9cdd0", wall_stuff="chrome"
            ),
        ),
    )
    b.liner(
        s,
        lambda m: (m[:, 2] > -1.08) & ((m[:, 1] > 0.40) | (m[:, 4] < -0.5)),
        0.045,
        [
            (0.425, "26231f", "cloth"),
            (1.16, "4d4a45", "plastic"),
            (1.74, "9a978f", "plastic"),
            (9, "bcb9b0", "cloth"),
        ],
        skip=CUTS,
    )
    trim(b)
    parts.cabin(
        b,
        CAR,
        (0.40, 0.80, 0.02),
        (0.80, 1.155, -1.06, -0.60),
        "57534b",
        black="2a2a2b",
        rear=[(0.76, 0.82, 0.86, 0.58), (0.68, 0.84, 1.66, 0.50)],
        glass=(1.655, -0.60),
        floor=0.42,
        helm=(0.195, 4, 60),
    )
    CAR.hubs(b, 0.760)
    b.wheels = dict(
        Wheel=parts.alloy_wheel(
            CAR.radius, 0.205, 0.235, spokes=6, colour="a5aaad", width=0.036, tread=1.6
        )
    )
    return b


def trim(b):
    black = "1a1b1c"
    fine = dict(error=0.002, half=True)
    with b.both():
        b.shape(
            CAR.bumper(-2.4, -1.80, 0.470, 0.735, proud=0.055, wrap=0.02, step=0.012, r=0.03),
            (0, 0.44, -2.24),
            (1.02, 0.78, -1.76),
            0.012,
            black,
            "plastic",
            **fine,
        )
        b.shape(
            CAR.bumper(1.82, 2.4, 0.490, 0.720, True, proud=0.055, wrap=0.02, step=0.012, r=0.03),
            (0, 0.46, 1.78),
            (1.02, 0.76, 2.30),
            0.012,
            black,
            "plastic",
            **fine,
        )
        parts.lamp(b, 0.625, 0.902, -2.005, 0.098, 0.088, deep=0.07)
        parts.lamp(
            b,
            0.780,
            0.900,
            -1.975,
            0.045,
            0.080,
            deep=0.04,
            bulb=False,
            colour="e2a05a",
            stuff="amber",
        )
        low = CAR.bumper(-2.4, -1.80, 0.470, 0.735, proud=0.055, wrap=0.02, step=0.012, r=0.03)
        at, turn = parts.seat_on(low, 0.62, 0.590)
        parts.eye(b, 0.62, 0.590, at[2] - 0.004, 0.052, turn=turn)
        parts.mirror(b, 0.930, 1.255, -0.745, w=0.19, h=0.17, foot=(0.865, 1.20, -0.75))
        for z in (0.065, 0.95):
            parts.handle(b, CAR.solid, z, 1.075, long=0.15, colour=black)
        # Side step on two brackets.
        b.at(0.930, 0.335, 0)
        b.box(0.17, 0.032, 1.55, black, "plastic", r=0.012, crisp=2)
        for z in (-0.55, 0.55):
            b.at(0.86, 0.36, z)
            b.box(0.16, 0.05, 0.04, "202020", "steel", r=0.006)
        b.at()
        parts.flaps(b, CAR, 0.760, 0.24, 0.20)
        rail = [
            [0.690, CAR.lift(z, 0.690) + h, z]
            for z, h in ((-0.20, 0.0), (-0.10, 0.052), (0.6, 0.060), (1.6, 0.055), (1.72, 0.0))
        ]
        b.tube(rail, 0.016, "202122", "plastic", sides=8, n=16)
    # Upright slots in the grille.
    for x in np.linspace(-0.36, 0.36, 7):
        w = x / CAR.half
        z = float(CAR.nose(0.9)) + CAR.bow[0] * w**2 + 0.004
        b.at(x, 0.794, z)
        b.box(0.040, 0.212, 0.020, "ffffff", "paint", r=0.008)
    b.at()
    parts.plate(b, 0, 0.600, -2.180, rear=False)
    parts.plate(b, -0.475, 0.885, 2.142, rear=True, w=0.30, h=0.20)
    # Roof rack with a tarpaulin-covered load, the spare on the tail.
    parts.rack(b, CAR, (0.0, 0.5, 1.0, 1.5), 0.60, 0.085, "2a2b2c", rows=7, r=0.012)
    tyre = parts.Wheel("Spare", CAR.radius)
    parts.tyre(tyre, 0.350, 0.205, 0.215, 1.6)
    b.at()
    for q in tyre.parts:
        turn = np.array([[0, 0, 1], [0, 1, 0], [-1, 0, 0]], float)
        # The shader's tread runs round an axle; this one has none.
        k = np.array(q["k"], float)
        k[k[:, 0] == STUFF["tyre"]] = [STUFF["rubber"], 0]
        b.parts.append(
            {**q, "p": q["p"] @ turn.T + [0.16, 0.985, 2.265], "n": q["n"] @ turn.T, "k": k}
        )
    b.at(0.16, 0.985, 2.36, rx=90)
    b.lathe(
        [(0.235, -0.06), (0.235, 0.004), (0.215, 0.016), (0.08, 0.022), (0, 0.022)],
        "ffffff",
        "paint",
        seg=32,
    )
    b.at()
    b.tube([[0.16, 0.985, 2.13], [0.16, 0.985, 2.26]], 0.06, "202020", "steel", sides=10)
    parts.wiper(b, CAR.solid, (0.44, 1.195), (-0.16, 1.27))
    parts.wiper(b, CAR.solid, (-0.20, 1.190), (-0.66, 1.40))
    parts.pipe(b, [[-0.40, 0.36, 1.0], [-0.52, 0.37, 1.8], [-0.53, 0.36, 2.14]], 0.026)
    b.tube(
        [[-0.80, 1.18, -1.05], [-0.815, 1.55, -0.95], [-0.82, 1.95, -0.84]],
        [0.004, 0.0012],
        "2a2b2c",
        "steel",
        sides=5,
    )


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1])

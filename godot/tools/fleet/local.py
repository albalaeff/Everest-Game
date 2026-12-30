"""Local: the white microbus of Kathmandu's ring road and its ninety other routes."""

import numpy as np
import parts
from kit import Build
from shell import (
    CUTS,
    Outline,
    Shell,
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

CAR = Shell(
    axle=1.285,
    radius=0.325,
    well=0.378,
    wide=1.695,
    span=(-2.30, 2.38),
    plan=flow(
        (-2.28, 0.735),
        (-2.0, 0.805),
        (-1.5, 0.836),
        (-0.5, 0.846),
        (0.8, 0.846),
        (1.8, 0.840),
        (2.2, 0.815),
        (2.4, 0.775),
    ),
    profile=flow(
        (0.2, 0.030), (0.40, 0.006), (0.65, 0.0), (0.90, 0.002), (1.05, 0.010), (1.2, 0.02)
    ),
    deck=tight(
        (-2.32, 0.965), (-2.22, 1.010), (-2.05, 1.050), (-1.8, 1.10), (-1.0, 1.10), (2.4, 1.10)
    ),
    nose=flow(
        (0.2, -2.18), (0.35, -2.255), (0.55, -2.285), (0.75, -2.285), (0.92, -2.255), (1.05, -2.20)
    ),
    tail=flow((0.2, 2.26), (0.40, 2.32), (0.65, 2.345), (0.95, 2.345), (1.15, 2.335), (1.3, 2.32)),
    floor=tight((-2.2, 0.33), (-1.8, 0.27), (-1.0, 0.24), (1.0, 0.24), (1.8, 0.28), (2.3, 0.38)),
    waist=flow((-2.0, 0.800), (-1.4, 0.834), (-0.5, 0.842), (1.4, 0.842), (2.3, 0.815)),
    tumble=flow((1.0, 0.0), (1.2, 0.020), (1.5, 0.062), (1.8, 0.115), (1.95, 0.155)),
    roof=flow((-1.7, 1.890), (-1.2, 1.945), (-0.4, 1.968), (0.8, 1.970), (2.3, 1.945)),
    screen=((-2.135, 1.03), (-1.58, 1.905), 0.030, 0.13),
    back=((2.335, 1.08), (2.235, 1.93), 0.014, 0.045),
    start=0.95,
    crown=0.045,
    bow=(0.075, 0.075),
    stern=(0.030, 0.050),
    round_=dict(
        shoulder=0.05, nose=0.055, tail=0.05, roof=0.085, back=0.055, pillar=0.05, belt=0.02
    ),
    flare=(0.010, 0.05),
)


def build():
    b = Build("Local")
    s = CAR.skin(under=0.29)
    CAR.windows(
        s,
        [
            ([(-1.850, 1.085), (-1.480, 1.695), (-0.880, 1.720), (-0.880, 1.075)], 0.04),
            ([(-0.755, 1.095), (-0.755, 1.700), (0.340, 1.700), (0.340, 1.095)], 0.06),
            ([(0.455, 1.095), (0.455, 1.700), (1.340, 1.700), (1.340, 1.095)], 0.06),
            ([(1.440, 1.095), (1.440, 1.700), (2.070, 1.690), (2.120, 1.100)], 0.06),
        ],
        (mirrored([(0.650, 1.810), (0.745, 1.075)]), 0.07),
        (mirrored([(0.610, 1.760), (0.640, 1.130)]), 0.07),
        seal=0.016,
    )
    corner = lambda m: (m[:, 2] < -1.95) & (m[:, 5] < 0.10)
    head = Outline(
        "front",
        [
            (0.440, 0.665),
            (0.455, 0.815),
            (0.700, 0.870),
            (0.805, 0.860),
            (0.800, 0.700),
            (0.720, 0.665),
        ],
        0.03,
    )
    s.mark("bezel", head, corner, at=0.006)
    s.mark("lamp", head, corner, over=("bezel",))
    face = Outline("front", mirrored([(0.420, 0.810), (0.400, 0.690)]), 0.02)
    s.mark("bezel", face, ahead, at=0.008)
    s.mark("grille", face, ahead, over=("bezel",))
    low = Outline("front", mirrored([(0.420, 0.470), (0.440, 0.350)]), 0.025)
    s.mark("grille", low, ahead)
    end = lambda m: (m[:, 2] > 2.10) & (m[:, 5] > -0.1)
    lights = Outline(
        "front", [(0.665, 0.700), (0.680, 1.150), (0.830, 1.150), (0.830, 0.700)], 0.02
    )
    s.mark("bezel", lights, end, at=0.005)
    s.mark("tail", lights, end, over=("bezel",))
    s.mark("amber", lambda p: 1.02 - p[..., 1], end, over=("tail",))
    s.mark("clear", lambda p: p[..., 1] - 0.79, end, over=("tail",))
    # Stripes swept up towards the tail, as every route paints its own.
    flank = lambda m: aside(m) & (np.abs(m[:, 2]) < 2.16)
    s.mark(
        "green",
        Outline(
            "side",
            [
                (-2.4, 0.555),
                (-2.4, 0.625),
                (0.2, 0.665),
                (1.35, 1.00),
                (2.4, 1.05),
                (2.4, 0.86),
                (1.55, 0.84),
                (0.3, 0.575),
            ],
            0.12,
        ),
        flank,
    )
    s.mark(
        "orange",
        Outline(
            "side",
            [
                (-2.4, 0.640),
                (-2.4, 0.672),
                (0.1, 0.712),
                (1.25, 1.035),
                (1.9, 1.075),
                (2.4, 1.078),
                (2.4, 1.066),
                (1.3, 1.015),
                (0.2, 0.682),
            ],
            0.02,
        ),
        flank,
    )
    s.mark("green", band(1.855, 1.875), lambda m: m[:, 5] < -0.25)
    skin = ("paint", "seal", "green", "orange")
    s.gap(
        Outline(
            "side",
            [
                (-1.02, 0.300),
                (-0.835, 0.560),
                (-0.815, 1.050),
                (-0.815, 1.785),
                (-1.470, 1.765),
                (-1.940, 1.050),
                (-1.940, 0.700),
                (-1.720, 0.690),
            ],
            0.05,
        ),
        lambda m: aside(m) & (m[:, 2] < -0.80) & (m[:, 2] > -2.0),
        over=skin,
    )
    s.gap(
        Outline("side", [(-0.815, 0.300), (-0.815, 1.785), (0.398, 1.785), (0.398, 0.300)], 0.04),
        lambda m: aside(m) & (m[:, 2] > -0.80),
        over=skin,
    )
    s.gap(
        lambda p: p[..., 1] - 1.046,
        lambda m: aside(m) & (m[:, 2] > 0.42) & (m[:, 2] < 2.05),
        over=skin,
    )
    s.gap(
        Outline("front", mirrored([(0.665, 1.875), (0.655, 0.560)]), 0.04),
        lambda m: behind(m) & (m[:, 2] > 2.0),
        over=skin,
    )
    s.gap(Outline("front", mirrored([(0.60, 1.03), (0.64, 0.84), (0.43, 0.835)]), 0.03), ahead)
    s.gap(lambda p: p[..., 1] - 0.625, lambda m: (m[:, 5] < -0.2) & (m[:, 2] < -1.9), over=skin)
    b.body(
        s,
        looks(
            tint=0.42,
            lamp=housing(0.15, "9da2a5"),
            green=dict(colour="1c7a48", stuff="lacquer"),
            orange=dict(colour="e08421", stuff="lacquer"),
        ),
    )
    b.liner(
        s,
        lambda m: (m[:, 2] > -2.08) & ((m[:, 1] > 0.29) | (m[:, 4] < -0.5)),
        0.040,
        [
            (0.330, "3a3835", "cloth"),
            (1.06, "7c7a72", "plastic"),
            (1.72, "b2afa4", "plastic"),
            (9, "c6c3b8", "cloth"),
        ],
        skip=CUTS,
    )
    trim(b)
    inside(b)
    CAR.hubs(b, 0.735)
    b.wheels = dict(
        Wheel=parts.steel_wheel(CAR.radius, 0.192, 0.185, colour="c3c5c6", cap="chrome", holes=8)
    )
    return b


def trim(b):
    black = "18191a"
    fine = dict(error=0.002, half=True)
    front = CAR.bumper(-2.6, -1.72, 0.335, 0.555, proud=0.030, wrap=0.014, step=0.008, r=0.03)
    rear = CAR.bumper(1.75, 2.6, 0.400, 0.600, True, proud=0.040, wrap=0.0, step=0.008, r=0.025)
    with b.both():
        b.shape(front, (0, 0.30, -2.42), (0.94, 0.60, -1.68), 0.011, "33363a", "plastic", **fine)
        b.shape(rear, (0, 0.37, 1.72), (0.94, 0.64, 2.46), 0.011, "33363a", "plastic", **fine)
        parts.lamp(
            b, 0.575, 0.763, -2.222, 0.106, 0.080, deep=0.08, spin=-9, ribs=340, backing=True
        )
        parts.lamp(
            b,
            0.734,
            0.776,
            -2.157,
            0.042,
            0.066,
            deep=0.02,
            bulb=False,
            colour="e2a05a",
            stuff="amber",
            spin=-26,
            backing=True,
        )
        # The clear lens wraps around the corner. A divider backs the indicator
        # when seen from the side, without hiding the reflector from the front.
        with b.near():
            b.at(0.690, 0.658, -2.103)
            b.box(0.006, 0.198, 0.180, "66696b", "plastic", r=0.001)
            b.at()
        parts.signal(b, CAR, 0.62, 0.445, 0.15, 0.05, "d06a14", "amber", solid=front)
        parts.mirror(b, 0.900, 1.155, -1.860, w=0.15, h=0.23, foot=(0.800, 1.10, -1.86))
        parts.handle(b, CAR.solid, -0.955, 0.945, long=0.14, colour=black)
        parts.flaps(b, CAR, 0.735, 0.20, 0.18)
        # Two sliding panes and a fixed rear quarter. Follow the glass inwards at the top.
        for z in (-0.165, 0.915):
            sash = [(CAR.waist(z) - CAR.tumble(y), y, z) for y in (1.08, 1.27, 1.48, 1.715)]
            b.tube(sash, 0.017, black, "rubber", sides=8)
            with b.near():
                lip = [(x + 0.014, y, z - 0.008) for x, y, z in sash]
                b.tube(lip, 0.005, "9c9fa2", "alloy", sides=6)
                b.at(sash[1][0] - 0.013, 1.235, z + 0.024)
                b.box(0.030, 0.062, 0.042, "292c31", "plastic", r=0.006)
                b.at()
        # A drip moulding above the long window openings.
        gutter = [(CAR.waist(z) - CAR.tumble(1.81), 1.81, z) for z in (-1.42, -0.5, 1.4, 2.1)]
        b.tube(gutter, 0.012, "a5a7a5", "alloy", sides=8)
    sliding_door(b)
    parts.bars(b, CAR, (0.715, 0.740, 0.765, 0.790), 0.405, 0.0065, "2b2d30")
    parts.bars(b, CAR, (0.375, 0.410, 0.445), 0.42, 0.007)
    parts.plate(b, 0, 0.440, -2.330, rear=False)
    parts.plate(b, 0, 0.860, 2.352, rear=True, w=0.30, h=0.20)
    parts.decal(b, CAR.solid, (0.0, 1.795, -1.700), 0.86, 0.105, "route", 180, tilt=-30)
    parts.decal(b, CAR.solid, (0.0, 1.000, 2.350), 0.70, 0.086, "route2", 0)
    parts.wiper(b, CAR.solid, (0.44, 1.070), (-0.22, 1.16))
    parts.wiper(b, CAR.solid, (-0.24, 1.065), (-0.68, 1.36))
    parts.rack(b, CAR, (-0.5, 0.15, 0.8, 1.45, 2.05), 0.62, 0.085, "b9bcbd", rows=6, r=0.012)
    # Keep a solid support under the load when the individual rack tubes disappear.
    b.at(0, 1.925, 1.22)
    b.box(1.014, 0.150, 1.323, "51555a", "steel", r=0.024, far_only=True)
    b.at()
    # A blanketed bundle and two sacks tied on the rack.
    parts.bundle(b, 0.14, CAR.lift(1.0) + 0.10, 1.05, 0.62, 0.24, 0.95, "3f5a86")
    parts.bundle(b, -0.34, CAR.lift(1.5) + 0.10, 1.55, 0.36, 0.22, 0.62, "b9a57c", seed=4)
    parts.pipe(b, [[-0.40, 0.27, 1.0], [-0.52, 0.28, 1.9], [-0.53, 0.27, 2.34]], 0.022)


def sliding_door(b):
    # The boarding side faces the left kerb. Its tall latch differs from the cab pulls.
    b.at(-0.842, 0.814, -0.684)
    b.box(0.018, 0.209, 0.093, "25272a", "rubber", r=0.008)
    b.at()
    b.tube(
        [
            (-0.849, 0.84, -0.665),
            (-0.882, 0.86, -0.665),
            (-0.882, 0.975, -0.665),
            (-0.849, 0.995, -0.665),
        ],
        0.014,
        "46484a",
        "plastic",
        sides=8,
    )
    # Recess and guide follow the narrowing of the rear quarter.
    rail = [(-CAR.plan(z) + CAR.profile(1.02), 1.02, z) for z in (0.40, 0.8, 1.45, 1.8, 2.02)]
    b.tube(rail, 0.022, "222529", "dark", sides=8)
    b.tube([(x - 0.018, y + 0.009, z) for x, y, z in rail], 0.009, "afb4b8", "steel", sides=8)
    with b.near():
        b.at(-0.826, 0.263, -0.18)
        b.box(0.091, 0.052, 1.055, "343638", "rubber", r=0.01)
        b.at(-0.871, 0.290, -0.18)
        b.box(0.010, 0.018, 1.015, "adb0b2", "alloy", r=0.004)
        b.at()


def inside(b):
    blue = "3d4f78"
    parts.cabin(
        b,
        CAR,
        (0.42, 0.90, -1.16),
        (0.70, 1.065, -2.02, -1.72),
        "4a4d52",
        black="4b4a47",
        glass=(1.70, -1.66),
        floor=0.36,
        helm=(0.20, 2, 38),
        width=0.46,
    )
    with b.near():
        for i, z in enumerate((-0.28, 0.50, 1.24, 1.94)):
            x0 = -0.76 if i == 3 else -0.42
            parts.bench(
                b,
                x0,
                0.76,
                0.80,
                z,
                back=0.60,
                colour=blue,
                lean=12,
                parts=4 if i == 3 else 3,
                deep=0.40,
            )
        # The aisle rail terminates at the sliding door, with a bent boarding stanchion.
        b.tube(
            [
                (-0.645, 0.275, 0.36),
                (-0.645, 1.46, 0.36),
                (-0.590, 1.65, 0.36),
                (-0.42, 1.80, 0.36),
            ],
            0.017,
            "c6c9cb",
            "chrome",
            sides=8,
        )
        b.tube([(-0.645, 0.98, 0.36), (-0.645, 1.35, 0.36)], 0.021, "db9e32", "plastic")
        for z in (-0.51, 0.78, 1.74):
            b.tube([(-0.42, 1.80, z), (-0.42, 1.92, z)], 0.012, "abafb2", "steel", sides=8)
        b.tube([[-0.42, 1.80, -0.6], [-0.42, 1.80, 1.9]], 0.014, "c6c9cb", "chrome", sides=8)
    for i, z in enumerate((-0.28, 0.50, 1.24, 1.94)):
        for x, n in ((0.55, "R"), (0.12, "M"), (-0.52, "L")):
            if n != "L" or i == 3:
                b.place(f"Seat{'RTUV'[i]}{n}", x, 0.80, z)


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1])

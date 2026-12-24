"""Hero: the expedition's own gold 4x4, a long wagon in the manner of the ones trekking firms run.

Its cabin (Cabin.glb), wheel mounts, wipers and the hinge of its tailgate are the game's, so the
body is drawn round them: src/Kathmandu/ExpeditionBody.cs and Tailgate.cs hold the same numbers."""

import copy

import numpy as np
import parts
from kit import Build, block
from shell import (
    CUTS,
    Outline,
    Shell,
    above,
    ahead,
    aside,
    cladding,
    flow,
    looks,
    mirrored,
    tight,
)
from solid import LIP, meet, swell


class Wagon(Shell):
    def extra(self, p, d):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        # Muscle over the wheels, a waist line between them, a shallow scoop on the bonnet.
        d = d - 0.008 * swell(y, 1.000, 0.05) * (x > 0.6) * (np.abs(z) < 2.05)
        hollow = swell(y, 0.70, 0.16) * swell(z, -0.02, 0.95)
        d = d + 0.013 * hollow * (x > 0.6)
        rise = (
            0.016
            * np.clip((0.62 - x) / 0.10, 0, 1) ** 2
            * (3 - 2 * np.clip((0.62 - x) / 0.10, 0, 1))
        )
        d = d - rise * (z < -1.0) * (y > 0.95) * np.clip((1.18 - y) / 0.06, 0, 1) * np.clip(
            (z + 2.16) / 0.25, 0, 1
        )
        return d


CAR = Wagon(
    axle=1.39,
    radius=0.38,
    well=0.448,
    wide=1.97,
    span=(-2.22, 2.22),
    plan=flow(
        (-2.2, 0.800),
        (-2.0, 0.880),
        (-1.7, 0.945),
        (-1.39, 0.966),
        (-0.6, 0.980),
        (0.5, 0.982),
        (1.39, 0.974),
        (1.9, 0.938),
        (2.2, 0.880),
    ),
    profile=flow(
        (0.2, 0.040),
        (0.42, 0.010),
        (0.62, 0.002),
        (0.85, 0.0),
        (1.0, 0.006),
        (1.12, 0.026),
        (1.3, 0.055),
    ),
    deck=tight(
        (-2.22, 1.022),
        (-2.10, 1.066),
        (-1.85, 1.092),
        (-1.45, 1.106),
        (-1.15, 1.108),
        (0.0, 1.112),
        (2.2, 1.135),
    ),
    nose=flow(
        (0.25, -2.07), (0.42, -2.150), (0.62, -2.195), (0.80, -2.200), (0.97, -2.170), (1.08, -2.11)
    ),
    tail=flow(
        (0.25, 2.09), (0.45, 2.165), (0.65, 2.195), (0.90, 2.200), (1.08, 2.185), (1.25, 2.14)
    ),
    floor=tight((-2.2, 0.42), (-1.8, 0.33), (-1.0, 0.315), (1.0, 0.315), (1.8, 0.37), (2.2, 0.45)),
    waist=flow((-1.0, 0.905), (-0.3, 0.930), (0.8, 0.930), (1.6, 0.912), (2.2, 0.868)),
    tumble=flow((1.08, 0.0), (1.30, 0.024), (1.55, 0.068), (1.78, 0.124), (1.9, 0.160)),
    roof=flow(
        (-0.75, 1.800), (-0.35, 1.868), (0.3, 1.904), (1.1, 1.898), (1.8, 1.862), (2.2, 1.826)
    ),
    screen=((-1.257, 1.0806), (-0.651, 1.80), 0.004, 0.032),
    back=((2.165, 1.12), (2.035, 1.80), 0.014, 0.045),
    start=1.0,
    crown=0.045,
    belly=0.026,
    bow=(0.060, 0.075),
    stern=(0.035, 0.060),
    round_=dict(
        shoulder=0.052, nose=0.045, tail=0.045, roof=0.075, back=0.05, pillar=0.050, belt=0.018
    ),
    flare=(0.024, 0.075),
    deep=0.30,
)
HATCH = Outline("front", mirrored([(0.618, 1.772), (0.668, 1.150), (0.668, 0.745)]), 0.05)
# The front door, seen from the side. The driver's opens: src/Kathmandu/DriverDoor.cs hangs it.
DOOR = Outline(
    "side",
    [
        (-0.905, 0.385),
        (-0.945, 0.75),
        (-0.950, 1.118),
        (-0.560, 1.755),
        (0.330, 1.795),
        (0.330, 0.385),
    ],
    0.05,
)
THICK = 0.045
TRACK = 0.872


def cut():
    s = CAR.skin(under=0.36)
    CAR.windows(
        s,
        [
            (
                [(-0.985, 1.142), (-0.900, 1.235), (-0.505, 1.705), (0.285, 1.742), (0.285, 1.140)],
                0.035,
            ),
            ([(0.375, 1.140), (0.375, 1.742), (1.190, 1.735), (1.265, 1.146)], 0.035),
            (
                [(1.365, 1.148), (1.300, 1.730), (1.835, 1.695), (1.985, 1.300), (1.960, 1.155)],
                0.05,
            ),
        ],
        (mirrored([(0.770, 1.772), (0.850, 1.125)]), 0.06),
        (mirrored([(0.560, 1.715), (0.610, 1.190)]), 0.07),
        dark=[
            ([(0.23, 1.130), (0.23, 1.752), (0.430, 1.752), (0.430, 1.130)], 0.01),
            ([(1.215, 1.135), (1.140, 1.745), (1.345, 1.740), (1.420, 1.137)], 0.01),
        ],
    )
    corner = lambda m: (m[:, 2] < -1.75) & (m[:, 5] < 0.15)
    face = Outline(
        "front", mirrored([(0.420, 1.005), (0.468, 0.950), (0.445, 0.690), (0.400, 0.655)]), 0.045
    )
    s.mark("chrome", face, ahead, at=0.018)
    s.mark("grille", face, ahead, over=("chrome",))
    head = Outline(
        "front",
        [
            (0.505, 0.705),
            (0.535, 0.930),
            (0.600, 0.972),
            (0.905, 1.015),
            (0.950, 0.990),
            (0.940, 0.800),
            (0.860, 0.715),
        ],
        0.045,
    )
    s.mark("bezel", head, corner, at=0.007)
    s.mark("lamp", head, corner, over=("bezel",))
    low = Outline("front", mirrored([(0.440, 0.575), (0.520, 0.440)]), 0.03)
    s.mark("trim", low, ahead, at=0.022)
    s.mark("grille", low, ahead, over=("trim",))
    fog = Outline("front", [(0.625, 0.590), (0.850, 0.610), (0.850, 0.490), (0.640, 0.470)], 0.03)
    s.mark("trim", fog, corner)
    s.mark("skid", Outline("front", mirrored([(0.500, 0.405), (0.570, 0.300)]), 0.02), ahead)
    end = lambda m: (m[:, 2] > 1.85) & (m[:, 5] > -0.15)
    lights = Outline(
        "front",
        [
            (0.712, 0.830),
            (0.705, 1.280),
            (0.760, 1.330),
            (0.900, 1.300),
            (0.960, 1.200),
            (0.960, 0.830),
        ],
        0.03,
    )
    s.mark("bezel", lights, end, at=0.005)
    s.mark("tail", lights, end, over=("bezel",))
    s.mark(
        "amber",
        Outline("front", [(0.69, 0.990), (0.69, 1.070), (0.98, 1.070), (0.98, 0.990)], 0.0),
        end,
        over=("tail",),
    )
    s.mark(
        "clear",
        Outline("front", [(0.69, 0.905), (0.69, 0.982), (0.98, 0.982), (0.98, 0.905)], 0.0),
        end,
        over=("tail",),
    )
    s.mark("trim", Outline("front", mirrored([(0.760, 0.560), (0.760, 0.250)]), 0.03), end)
    cladding(s, CAR, 0.405, 0.050, ends=False)
    skin = ("paint", "seal", "trim", "gloss")
    s.gap(
        Outline(
            "side",
            [
                (0.330, 0.385),
                (0.330, 1.800),
                (1.240, 1.790),
                (1.318, 1.10),
                (1.200, 0.900),
                (0.950, 0.640),
                (0.880, 0.385),
            ],
            0.06,
        ),
        lambda m: aside(m) & (m[:, 2] > 0.345) & (m[:, 1] < 1.775),
        over=skin,
    )
    s.gap(
        Outline("top", [(-0.815, -2.5), (0.815, -2.5), (0.860, -1.135), (-0.860, -1.135)], 0.03),
        lambda m: above(m) & (m[:, 2] < -1.18) & (m[:, 2] > -2.06),
    )
    s.gap(lambda p: p[..., 1] - 1.036, lambda m: ahead(m) & (m[:, 0] < 0.80) & (m[:, 2] < -1.9))
    s.gap(lambda p: p[..., 1] - 0.640, lambda m: (m[:, 3] > 0.45) & (m[:, 2] < -1.86))
    s.gap(
        lambda p: p[..., 1] - 0.700,
        lambda m: ((m[:, 3] > 0.45) | (m[:, 0] > 0.690)) & (m[:, 2] > 1.86) & (m[:, 5] > -0.3),
    )
    s.gap(
        Outline("side", [(1.52, 0.90), (1.52, 1.05), (1.72, 1.05), (1.72, 0.90)], 0.05),
        lambda m: aside(m) & (m[:, 2] > 1.4),
    )
    return s


def build():
    b = Build("Hero")
    b.sided = ("Door",)
    s = cut()
    h, d = copy.deepcopy(s), copy.deepcopy(s)
    every = tuple(dict.fromkeys(n.removesuffix(LIP) for n in s.names))
    back = lambda m: (m[:, 5] > 0.30) & (m[:, 2] > 1.80)
    s.mark("open", HATCH, back, over=every, at=0.0025)
    flank = lambda m: (m[:, 0] > 0.6) & (m[:, 3] > -0.3) & (np.abs(m[:, 2]) < 1.1)
    s.mark("doorway", DOOR, flank, over=every, at=0.0025)
    d.mark("rest", lambda p: -DOOR(p), flank, over=every, at=0.0025)
    d.label[d.of(*every)[...] & ~flank(d.middle)] = d.id("rest")
    h.mark("lid", HATCH, back, over=("paint",), at=-0.0025)
    h.mark(
        "rest",
        lambda p: -HATCH(p),
        lambda m: np.ones(len(m), bool),
        over=tuple(n for n in every if n != "paint"),
        at=0.0025,
    )
    h.label[h.of(*every)[...] & ~back(h.middle)] = h.id("rest")
    skins = looks(
        tint=0.44,
        skid=dict(colour="a9adb0", stuff="alloy"),
        open=dict(open=True, sink=0.0, reveal=0.045, frame="191a1c"),
        doorway=dict(
            open=True,
            bare=True,
            sink=0.010,
            wall="141516",
            wall_stuff="rubber",
            reveal=0.060,
            frame="ffffff",
            frame_stuff="paint",
        ),
        screen=dict(
            colour="8fa6a0", glass=0.16, sink=0.002, reveal=0.03, wall="121313", mesh="Windscreen"
        ),
        chrome=dict(
            colour="c9cdd0", stuff="chrome", sink=-0.006, wall="c9cdd0", wall_stuff="chrome"
        ),
    )
    b.body(s, skins)
    inside = lambda m: (m[:, 2] > -1.12) & (m[:, 2] < 2.05) & ((m[:, 1] > 0.33) | (m[:, 4] < -0.5))
    b.liner(
        s,
        inside,
        0.030,
        [
            (0.36, "17181a", "cloth"),
            (1.14, "26282c", "plastic"),
            (1.70, "3b3c3f", "plastic"),
            (9, "4a4a4b", "cloth"),
        ],
        skip=(*CUTS, "open", "doorway"),
    )
    b.mesh = "Hatch"
    panel = {
        n: {**v, "mesh": "Hatch"}
        for n, v in skins.items()
        if n not in ("open", "doorway", "screen", "paint", "well", "under")
    }
    panel["lid"] = {**skins["paint"], "mesh": "Hatch"}
    b.body(
        h,
        panel,
        edge=(
            h.of(
                *[
                    n
                    for n in h.names
                    if n not in ("paint", "rest", "well", "under") and not n.endswith(LIP)
                ]
            ),
            0.030,
            "ffffff",
            "paint",
        ),
    )
    b.liner(
        h,
        lambda m: np.ones(len(m), bool),
        0.030,
        [(1.16, "26282c", "plastic"), (9, "1d1e20", "plastic")],
        skip=(*CUTS, "paint", "rest", "well", "under", "trim", "gloss", "skid", "chrome", "open"),
    )
    lid(b)
    b.mesh = "Door"
    leaf = [n for n in d.names if n.removesuffix(LIP) not in ("rest", "well", "under")]
    b.body(
        d,
        {n: v for n, v in skins.items() if n not in ("open", "doorway", "screen", "well", "under")},
        edge=(d.of(*leaf), THICK, "ffffff", "paint"),
    )
    b.bare = True
    b.liner(
        d,
        lambda m: np.ones(len(m), bool),
        THICK,
        [(1.14, "26282c", "plastic"), (9, "1d1e20", "plastic")],
        skip=(*CUTS, "rest", "well", "under", "chrome", "skid"),
    )
    b.bare = False
    b.mesh = None
    doorway(b)
    front(b)
    sides(b)
    roof(b)
    CAR.hubs(b, TRACK)
    b.wheels = dict(
        Wheel=parts.alloy_wheel(
            CAR.radius, 0.235, 0.250, spokes=6, split=0.026, colour="b4b9bc", width=0.034, tread=1.6
        )
    )
    return b


def doorway(b):
    """What shows once the front door is open: the sill, the latch and its striker, the hinges."""
    b.bare = True
    with b.both(), b.near():
        b.at(0.815, 0.372, -0.29)
        b.box(0.205, 0.088, 1.215, "17181a", "plastic", r=0.012)
        b.at(0.820, 0.4165, -0.29)
        b.box(0.150, 0.004, 1.06, "8d9194", "alloy", r=0.0015)
        # The striker on the pillar: a plate and the loop the latch closes round.
        b.at(0.930, 0.935, 0.3375)
        b.box(0.030, 0.070, 0.005, "8d9194", "steel", r=0.0015)
        b.at()
        b.tube(
            [
                [0.930, 0.915, 0.337],
                [0.930, 0.917, 0.320],
                [0.930, 0.935, 0.316],
                [0.930, 0.953, 0.320],
                [0.930, 0.955, 0.337],
            ],
            0.004,
            "aeb2b4",
            "steel",
            sides=6,
        )
        b.mesh = "Door"
        b.at(0.930, 0.935, 0.3255)
        b.box(0.034, 0.085, 0.004, "303234", "steel", r=0.0015)
        for y in (0.560, 0.985):
            b.at(0.930, y, -0.925)
            b.box(0.040, 0.060, 0.050, "ffffff", "paint", r=0.008)
        # The loop on the lining a hand pulls it shut by, where DriverDoor.cs reaches for it.
        b.at()
        b.tube(
            [
                [0.842, 0.955, -0.165],
                [0.803, 0.955, -0.157],
                [0.783, 0.955, -0.130],
                [0.782, 0.955, -0.070],
                [0.783, 0.955, -0.010],
                [0.803, 0.955, 0.017],
                [0.842, 0.955, 0.025],
            ],
            0.0115,
            "1d1e20",
            "leather",
            sides=10,
            n=22,
        )
        b.mesh = None
    b.at()
    b.bare = False


def lid(b):
    """What swings up with the tailgate: the grab bar over the plate, wiper and badge."""
    b.at(0, 0.945, 2.205)
    b.box(0.86, 0.040, 0.030, "c9cdd0", "chrome", r=0.012)
    b.at()
    # The handle a hand takes, where Tailgate.cs reaches for it.
    b.at(-0.16, 0.888, 2.200)
    b.box(0.34, 0.080, 0.022, "141516", "plastic", r=0.010)
    b.at()
    b.tube(
        [
            [-0.285, 0.92, 2.205],
            [-0.262, 0.92, 2.272],
            [-0.225, 0.92, 2.281],
            [-0.16, 0.92, 2.282],
            [-0.095, 0.92, 2.281],
            [-0.058, 0.92, 2.272],
            [-0.035, 0.92, 2.205],
        ],
        0.0135,
        "1a1b1c",
        "plastic",
        sides=10,
    )
    b.tube(
        [
            [-0.267, 0.823, 2.150],
            [-0.262, 0.823, 2.105],
            [-0.225, 0.823, 2.098],
            [-0.095, 0.823, 2.098],
            [-0.058, 0.823, 2.105],
            [-0.053, 0.823, 2.150],
        ],
        0.0135,
        "1a1b1c",
        "plastic",
        sides=8,
    )
    parts.plate(b, 0.17, 0.815, 2.212, rear=True, w=0.42, h=0.105)
    b.at(0.04, 1.165, 2.176)
    b.box(0.07, 0.05, 0.05, "151617", "plastic", r=0.012)
    b.at()
    arm = np.array([[0.04, 1.185, 2.206], [0.20, 1.215, 2.196], [0.36, 1.235, 2.186]])
    b.tube(arm, [0.009, 0.006], "151617", "plastic", sides=6)
    b.tube(
        [[0.10, 1.228, 2.181], [0.34, 1.246, 2.176], [0.52, 1.258, 2.164]],
        0.006,
        "0e0f10",
        "rubber",
        sides=5,
    )
    parts.decal(b, CAR.solid, (0.43, 1.045, 2.19), 0.30, 0.080, (0.82, 0.712, 1.0, 0.760), value=-1)


def front(b):
    with b.both():
        # Two lenses like marbles, the indicator under them.
        parts.eye(b, 0.640, 0.852, -2.105, 0.060, turn=-8, deep=0.07)
        parts.eye(b, 0.782, 0.862, -2.060, 0.045, turn=-18, deep=0.07)
        parts.signal(b, CAR, 0.735, 0.742, 0.19, 0.020, "d98a35", "amber", away=-0.004)
        at, turn = parts.seat_on(CAR.solid, 0.735, 0.540)
        parts.eye(b, 0.735, 0.540, at[2] - 0.004, 0.044, turn=turn)
        line = [(0.560, 0.945), (0.640, 0.972), (0.760, 0.988), (0.880, 1.000)]
        z = [parts.seat_on(CAR.solid, x, y)[0][2] + 0.014 for x, y in line]
        b.tube(
            [[x, y, w] for (x, y), w in zip(line, z, strict=True)],
            0.010,
            "f4f7fa",
            "head",
            sides=6,
            flat=0.8,
        )
    # A grille of upright bars.
    for x in np.linspace(-0.36, 0.36, 7):
        w = x / CAR.half
        yy = np.linspace(0.675, 0.988, 7)
        z = CAR.nose(yy) + CAR.bow[0] * w**2 + 0.004
        b.tube(np.c_[np.full(7, x), yy, z], 0.0125, "c9cdd0", "chrome", sides=8, flat=1.4)
    for y in (0.735, 0.822, 0.910):
        parts.bars(b, CAR, (y,), 0.435, 0.0055, "303336", "gloss", away=0.024)
    parts.bars(b, CAR, (0.475, 0.510, 0.545), 0.47, 0.0075, "1c1d1e", "plastic", away=0.010)
    b.at(0, 0.822, -2.208, ry=180)
    b.lathe(
        [(0.062, 0.0), (0.062, 0.010), (0.052, 0.014), (0.048, 0.010), (0, 0.010)],
        "c9cdd0",
        "chrome",
        seg=28,
    )
    b.at()
    ring = np.linspace(0, 2 * np.pi, 33)
    b.tube(
        np.c_[np.sin(ring) * 0.058, 0.822 + np.cos(ring) * 0.050, np.full(33, -2.212)],
        0.008,
        "d3d6d8",
        "chrome",
        sides=8,
        caps=False,
    )
    b.tube(
        [
            [-0.036, 0.800, -2.214],
            [-0.012, 0.846, -2.216],
            [0.004, 0.820, -2.216],
            [0.016, 0.836, -2.216],
            [0.036, 0.800, -2.214],
        ],
        0.0055,
        "d3d6d8",
        "chrome",
        sides=6,
    )
    parts.plate(b, 0, 0.600, -2.206, rear=False)
    # The hollow under the wipers.
    x = np.linspace(-0.80, 0.80, 21)
    z = -1.262 + 0.032 * (x / 0.83) ** 2
    lift = CAR.deck(z) - CAR.belly * (x / CAR.half) ** 2
    b.tube(np.c_[x, lift + 0.006, z - 0.030], 0.038, "131415", "plastic", sides=8, flat=0.35)


def sides(b):
    black = "191a1b"
    with b.both():
        parts.handle(b, CAR.solid, 1.080, 0.985, long=0.17, colour="c9cdd0", stuff="chrome")
        b.mesh = "Door"
        parts.handle(b, CAR.solid, 0.165, 0.985, long=0.17, colour="c9cdd0", stuff="chrome")
        # Mirrors, their glass let into the back. Cabin.cs hangs a live one before it.
        c = np.array([1.072, 1.237, -0.770])

        def pod(p):
            k = np.clip((p[..., 2] + 0.075) / 0.150, 0, 1)
            s = 0.62 + 0.38 * np.sqrt(np.clip(k * 1.6, 0, 1))
            pod = (
                block(
                    np.stack([p[..., 0] / s, p[..., 1] / s, p[..., 2]], -1),
                    (0, 0, 0.06),
                    (0.152, 0.103, 0.130),
                    0.055,
                )
                * 0.8
            )
            pan = block(p, (0, 0, 0.16), (0.136, 0.087, 0.102), 0.044)
            return np.maximum(np.maximum(pod, p[..., 2] - 0.068), -pan)

        b.at(*c)
        b.shape(
            pod,
            (-0.16, -0.11, -0.08),
            (0.16, 0.11, 0.08),
            0.0085,
            lambda p, n, uv: (
                np.where((p[:, 1:2] < -0.045) | (p[:, 2:3] > 0.050), 0.012, 1.0) * np.ones(3)
            ),
            "paint",
            error=0.0014,
        )
        b.at(c[0], c[1] - 0.082, c[2] + 0.058)
        b.box(0.262, 0.164, 0.004, "b9c2c8", "chrome", r=0.0015)
        b.at()
        b.tube(
            [[0.905, 1.165, -0.80], [0.960, 1.168, -0.79], [1.020, 1.185, -0.78]],
            [0.042, 0.030, 0.034],
            black,
            "plastic",
            sides=10,
            flat=0.6,
        )
        b.at(1.072 + 0.118, 1.215, -0.825, ry=-20)
        b.box(0.030, 0.012, 0.050, "d98a35", "amber", r=0.004)
        b.mesh = None
        # A step along the sill on its brackets.
        b.at(0.985, 0.318, -0.02)
        b.box(0.170, 0.034, 1.74, black, "plastic", r=0.014, crisp=3)
        b.at(0.985, 0.354, -0.02)
        b.box(0.115, 0.006, 1.60, "4a4d50", "steel", r=0.002, crisp=3)
        for z in (-0.66, 0.0, 0.62):
            b.at(0.90, 0.345, z)
            b.box(0.18, 0.05, 0.045, "202020", "steel", r=0.006)
        b.at()
        parts.flaps(b, CAR, TRACK, 0.27, 0.19)
        # A bright line under the windows.
        for mesh, z0, z1, n in (("Door", -0.944, 0.3255, 18), (None, 0.3345, 1.96, 22)):
            b.mesh = mesh
            z = np.linspace(z0, z1, n)
            q = parts.ray(
                CAR.solid, np.c_[np.full(n, 2.0), 1.119 + 0.006 * (z + 0.96) / 2.9, z], (-1, 0, 0)
            )
            b.tube(q + [0.001, 0, 0], 0.0065, "c9cdd0", "chrome", sides=5)
    for s in (-1, 1):
        b.mesh = "Door" if s > 0 else None
        parts.decal(b, CAR.solid, (s * 0.98, 0.790, -0.31), 0.50, 0.25, "door", s * 90)
    b.mesh = None
    parts.pipe(b, [[0.42, 0.33, 1.2], [0.60, 0.34, 1.9], [0.62, 0.335, 2.17]], 0.030)
    # The snorkel up the left pillar.
    p = lambda y, z, out: parts.ray(CAR.solid, np.array([[2.0, y, z]]), (-1, 0, 0))[0][0] + out
    line = [
        [p(0.985, -1.34, 0.0), 0.985, -1.34],
        [p(1.02, -1.28, 0.035), 1.035, -1.27],
        [0.945, 1.110, -1.200],
        [0.915, 1.300, -1.030],
        [0.868, 1.560, -0.800],
        [0.832, 1.780, -0.640],
        [0.828, 1.930, -0.590],
    ]
    b.tube([[-x, y, z] for x, y, z in line], 0.031, black, "plastic", sides=10, n=24, flat=1.25)
    b.at(-0.828, 1.955, -0.600)
    b.shape(
        lambda p: block(p, (0, 0, 0), (0.045, 0.060, 0.055), 0.028),
        (-0.05, -0.065, -0.06),
        (0.05, 0.065, 0.06),
        0.008,
        black,
        "plastic",
        error=0.0015,
    )
    b.at(-0.828, 1.965, -0.656)
    b.box(0.066, 0.076, 0.004, "0a0a0a", "dark", r=0.001)
    b.at()


def roof(b):
    """The expedition's roof: a platform, two duffels, a jerrycan and the mast of its radio."""
    bar, y = "202224", 2.010
    ends = (-0.42, 1.80)
    with b.both():
        rail = [[0.700, y, ends[0] - 0.02], [0.700, y, ends[1]]]
        b.tube(rail, 0.021, bar, "plastic", sides=10)
        for z in (-0.25, 0.55, 1.42):
            foot = CAR.lift(z, 0.690) - 0.008
            b.at(0.690, foot, z)
            b.box(0.060, y - foot + 0.01, 0.110, bar, "plastic", r=0.014)
            b.at()
    b.tube(
        [
            [-0.700, y, ends[0] - 0.02],
            [-0.640, y - 0.012, ends[0] - 0.11],
            [0, y - 0.018, ends[0] - 0.14],
            [0.640, y - 0.012, ends[0] - 0.11],
            [0.700, y, ends[0] - 0.02],
        ],
        0.021,
        bar,
        "plastic",
        sides=10,
        n=18,
    )
    for z in np.linspace(ends[0] + 0.06, ends[1], 9):
        b.at(0, y - 0.022, z)
        b.box(1.39, 0.026, 0.055, bar, "plastic", r=0.008, crisp=2)
    b.at()
    # A lamp bar across the front.
    b.at(0, y + 0.012, ends[0] - 0.155)
    b.box(0.82, 0.066, 0.055, bar, "plastic", r=0.012, crisp=2)
    b.at()
    for x in np.linspace(-0.36, 0.36, 10):
        b.at(x, y + 0.045, ends[0] - 0.184, rx=-90)
        b.lathe([(0.026, 0.002), (0.024, 0.005), (0, 0.004)], "e8edf2", "bowl", seg=14)
    b.at()
    duffel(b, (-0.24, y + 0.000, 0.38), 1.02, 0.185, "c4461f", 3)
    duffel(b, (0.22, y + 0.000, 0.44), 1.06, 0.195, "20558a", 8)
    parts.bundle(b, -0.18, y - 0.008, 1.36, 0.92, 0.26, 0.58, "5d6152", seed=5, rope="c9b27a")
    can(b, (0.52, y - 0.008, 1.20), "3f5a34")
    can(b, (0.52, y - 0.008, 1.42), "a5281f")
    b.tube(
        [[0.74, 1.10, -1.16], [0.752, 1.45, -1.10], [0.755, 1.92, -1.00]],
        [0.004, 0.0012],
        "2a2b2c",
        "steel",
        sides=5,
    )


def duffel(b, at, long, r, colour, seed):
    """An expedition duffel: tarpaulin drum, straps, end panels and a grab handle."""
    x, y, z = at
    b.at(x, y, z)

    def bag(p):
        q = np.hypot(p[..., 0] * 0.94, p[..., 1] - r * 0.90)
        end = np.abs(p[..., 2]) - long / 2
        d = meet(q - r * (1 - 0.05 * (2 * p[..., 2] / long) ** 4), end, 0.06)
        d = np.maximum(d, -p[..., 1])
        wave = 0.010 * parts.noise(p * [1, 1, 0.7], 9, seed) + 0.004 * parts.noise(p, 28, seed + 1)
        strap = 0.010 * (swell(np.abs(p[..., 2]), long * 0.24, 0.03))
        return d + wave + strap

    b.shape(
        bag,
        (-r - 0.03, -0.01, -long / 2 - 0.03),
        (r + 0.03, 2 * r + 0.03, long / 2 + 0.03),
        0.013,
        colour,
        "canvas",
        error=0.0022,
    )
    b.at()
    a = np.linspace(-0.25, np.pi + 0.25, 17)
    for s in (-1, 1):
        w = z + s * long * 0.24
        b.tube(
            np.c_[x + np.cos(a) * r * 1.045, y + r * 0.90 + np.sin(a) * r * 0.985, np.full(17, w)],
            0.011,
            "17181a",
            "canvas",
            sides=6,
            flat=0.35,
            caps=False,
        )
    b.tube(
        [
            [x - 0.02, y + r * 1.86, z - 0.16],
            [x - 0.015, y + r * 1.86 + 0.035, z - 0.08],
            [x - 0.015, y + r * 1.86 + 0.035, z + 0.08],
            [x - 0.02, y + r * 1.86, z + 0.16],
        ],
        0.010,
        "17181a",
        "canvas",
        sides=6,
    )


def can(b, at, colour):
    """A pressed steel jerrycan lying in its frame."""
    b.at(*at)

    def tin(p):
        d = block(p, (0, 0.17, 0), (0.115, 0.165, 0.075), 0.030)
        u, v = np.abs(p[..., 0]) - 0.0, p[..., 1] - 0.17
        cross = np.minimum(np.abs(u * 1.4 - np.abs(v)), 1.0)
        return d + 0.006 * np.clip(1 - cross / 0.02, 0, 1) * (np.abs(p[..., 2]) > 0.05)

    b.shape(tin, (-0.12, 0.0, -0.08), (0.12, 0.34, 0.08), 0.010, colour, "lacquer", error=0.0018)
    for z in (-0.028, 0, 0.028):
        b.tube(
            [[-0.075, 0.33, z], [-0.055, 0.368, z], [0.03, 0.368, z], [0.05, 0.33, z]],
            0.0075,
            colour,
            "lacquer",
            sides=6,
        )
    b.tube([[0.085, 0.325, 0], [0.098, 0.360, 0]], 0.022, "b9bdbf", "steel", sides=10)
    b.at()


if __name__ == "__main__":
    import sys

    build().save(sys.argv[1], middle=9000)

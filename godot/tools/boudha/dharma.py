"""The gilt Dharma wheel and the two deer. Both sides share one gilded surface."""

import numpy as np
from shape import Part

GOLD = (1.0, 1.0, 1.0)
OLD = (0.83, 0.74, 0.61)
CUT = (0.63, 0.48, 0.34)
SATIN = (0, 0.57)
HUB = 1.152
TAU = 2 * np.pi


def foot(m, d, centre):
    """Bell-shaped foot for the stem, oval lotus seats for the pair."""
    n = (48, 20, 10)[d]
    if centre:
        profile = [
            (0.235, 0.052),
            (0.24, 0.079),
            (0.223, 0.091),
            (0.224, 0.116),
            (0.17, 0.17),
            (0.12, 0.286),
            (0.14, 0.31),
            (0.135, 0.334),
            (0.086, 0.352),
            (0.077, 0.536),
            (0.102, 0.552),
            (0.10, 0.58),
            (0.15, 0.616),
            (0.132, 0.658),
            (0, 0.682),
        ]
        squash = (1, 0.86)
    else:
        profile = [
            (0.423, 0.052),
            (0.44, 0.065),
            (0.44, 0.081),
            (0.425, 0.095),
            (0.421, 0.12),
            (0.371, 0.189),
            (0.36, 0.217),
            (0.385, 0.23),
            (0.383, 0.247),
            (0.354, 0.26),
            (0, 0.26),
        ]
        squash = (1, 0.5)
    if d == 2:
        profile = [profile[i] for i in ((0, 5, 9, 13, 14) if centre else (0, 6, 9, 10))]
    m.lathe("gilt", profile, n, GOLD, SATIN, band="petal", turns=0.5, squash=squash)
    if d:
        return

    # Raised, individually scalloped lotus leaves. Follow the taper of the casting.
    count = 14 if centre else 20
    t = np.linspace(0, 1, 8)[:, None]
    y = 0.096 + (0.192 if centre else 0.117) * t
    r = np.interp(y, *np.array(profile[:-1]).T[::-1])
    u = np.linspace(-1, 1, 7)[None]
    belly = np.sin(t * np.pi) ** 0.56
    for i in range(count):
        a = (i + 0.48 * u * belly) * TAU / count
        relief = (1 - np.abs(u)) ** 0.6 * belly
        radius = r + 0.023 * relief - 0.002
        p = np.stack([radius * np.sin(a), y + 0 * u, radius * np.cos(a) * squash[1]], -1)
        m.grid(
            "gilt",
            p,
            (0.35, 0.875) + p[..., :2] * 0.1,
            np.array(OLD) + (1 - np.array(OLD)) * np.minimum(relief[..., None] * 3, 1),
        )


def wheel(m, d):
    """A solid chased disc. Turn both faces from the same profile about the horizontal axle."""
    face = Part(42)
    # Ridge after ridge catches a different light. All depths measured from the centre plane.
    profile = [
        (0.534, 0, OLD),
        (0.53, 0.042, GOLD),
        (0.518, 0.053, GOLD),
        (0.499, 0.051, GOLD),
        (0.489, 0.035, OLD),
        (0.351, 0.038, OLD),
        (0.34, 0.056, GOLD),
        (0.328, 0.055, GOLD),
        (0.317, 0.042, CUT),
        (0.304, 0.047, GOLD),
        (0.149, 0.06, GOLD),
        (0.14, 0.078, GOLD),
        (0.122, 0.079, GOLD),
        (0.11, 0.067, OLD),
        (0.094, 0.097, GOLD),
        (0.069, 0.114, GOLD),
        (0, 0.121, GOLD),
    ]
    if d:
        profile = [profile[i] for i in ((0, 2, 5, 6, 9, 11, 13, 16) if d == 1 else (0, 2, 9, 16))]
    # Turn +y into +z so the boss faces out, not skywards.
    face.turn = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]])
    face.lathe("gilt", profile, (72, 32, 18)[d], GOLD, SATIN, band="plain")
    face.turn = np.eye(3)
    if d < 2:
        for i in range(8):
            a = i * TAU / 8
            face.turn = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
            # Tapered spokes with a raised rib and a flared, lotus-shaped end.
            face.tube(
                "gilt",
                [(0, y, 0.051) for y in (0.126, 0.17, 0.222, 0.286, 0.315)],
                [0.019, 0.034, 0.016, 0.033, 0.018],
                (9, 5)[d],
                GOLD,
            )
            if d == 0:
                for side in (-1, 1):
                    face.tube(
                        "gilt",
                        [
                            (x * side, y, 0.052)
                            for x, y in (
                                (0, 0.19),
                                (0.021, 0.232),
                                (0.058, 0.274),
                                (0.065, 0.294),
                                (0.045, 0.29),
                                (0.025, 0.275),
                            )
                        ],
                        [0.005, 0.009, 0.013, 0.006, 0.01, 0.005],
                        6,
                        GOLD,
                    )
        # Scrollwork in the outer annulus, with a chased bead at the centre of each curl.
        for i in range(16):
            a = (i + 0.5) * TAU / 16
            face.turn = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
            face.tube(
                "gilt",
                [(0, 0.422, z) for z in (0.029, 0.053, 0.069, 0.078)],
                [0.037, 0.035, 0.023, 0],
                (10, 5)[d],
                GOLD,
            )
            if d == 0:
                t = np.linspace(0, 1, 20)
                angle = t * 2.62 * np.pi - 0.63
                r = 0.077 - t * 0.046
                path = np.stack([np.sin(angle) * r, 0.422 + np.cos(angle) * r, 0.041 + 0 * t], -1)
                face.tube("gilt", path, 0.006 + 0.011 * np.sin(t * np.pi), 6, GOLD)
                face.tube(
                    "gilt",
                    [
                        (0.063, 0.365, 0.036),
                        (0.079, 0.386, 0.046),
                        (0.081, 0.416, 0.046),
                        (0.068, 0.444, 0.036),
                    ],
                    [0.002, 0.009, 0.014, 0.002],
                    6,
                    GOLD,
                )
    if d == 0:
        # Three curling lobes meet on the domed hub. Follow the metal as it
        # recedes so the ends of the curls remain attached to the boss.
        t = np.linspace(0, 1, 16)
        r = 0.084 * t
        z = np.interp(r, [0, 0.069, 0.094], [0.121, 0.114, 0.097])
        for i in range(3):
            angle = TAU * i / 3 + 2.25 * t
            path = np.stack([r * np.cos(angle), r * np.sin(angle), z], -1)
            face.tube("gilt", path, 0.003 + 0.006 * np.sin(t * np.pi), 6, GOLD)
    for turn in (0, np.pi):
        m.put(face, (0, HUB, 0), turn)

    if d == 0:
        # Embossed hanging garlands framing the central stem.
        for x in (-1, 1):
            for z in (-1, 1):
                path = [
                    (x * a, b, z * 0.063)
                    for a, b in (
                        (0.107, 0.633),
                        (0.098, 0.556),
                        (0.124, 0.461),
                        (0.122, 0.38),
                        (0.093, 0.313),
                    )
                ]
                m.tube("gilt", path, [0.019, 0.026, 0.018, 0.023, 0.012], 8, GOLD, band="bead")


def deer(d):
    """Folded legs, a long, taut throat and a lifted muzzle turned towards the teaching."""
    import bpy  # noqa: F401 - initialise bmesh for the plaster mould
    from build import egg, limb, near

    def field(p):
        s = p.copy()
        s[..., 2] = np.abs(p[..., 2])
        body = near(
            egg(p, (0, 0.392, 0), (0.306, 0.116, 0.129)),
            egg(p, (0.153, 0.41, 0), (0.171, 0.15, 0.149)),
            egg(p, (-0.179, 0.385, 0), (0.121, 0.136, 0.119)),
            limb(p, (-0.172, 0.417, 0), (-0.258, 0.847, 0), 0.106, 0.049),
            s=0.04,
        )
        folded = near(
            egg(s, (0.171, 0.36, 0.082), (0.128, 0.102, 0.074)),
            limb(s, (0.23, 0.308, 0.104), (0.038, 0.285, 0.122), 0.056, 0.03),
            limb(s, (-0.246, 0.302, 0.055), (-0.086, 0.326, 0.104), 0.048, 0.031),
            limb(s, (-0.086, 0.326, 0.104), (0.018, 0.272, 0.118), 0.031, 0.021),
            s=0.013,
        )
        head = near(
            egg(p, (-0.269, 0.888, 0), (0.083, 0.071, 0.068)),
            limb(p, (-0.3, 0.893, 0), (-0.4, 0.948, 0), 0.053, 0.029),
            limb(p, (-0.269, 0.864, 0), (-0.385, 0.925, 0), 0.037, 0.023),
            limb(s, (-0.234, 0.904, 0.027), (-0.164, 0.932, 0.097), 0.022, 0.031),
            limb(s, (-0.164, 0.932, 0.097), (-0.103, 0.956, 0.136), 0.031, 0.003),
            s=0.014,
        )
        tail = limb(p, (0.292, 0.448, 0), (0.35, 0.345, 0), 0.035, 0.012)
        return np.maximum(0.253 - p[..., 1], near(body, folded, head, tail, s=0.018))

    def sliced(p):
        if p.ndim < 4:
            return field(p)
        return np.concatenate([field(row) for row in np.array_split(p, 12)])

    animal = Part(70)
    animal.solid(
        "gilt",
        sliced,
        (-0.46, 0.225, -0.18),
        (0.38, 1, 0.18),
        (0.007, 0.012, 0.016)[d],
        (4550, 780, 175)[d],
        lambda p: np.ones_like(p),
        (0, 0.19),
        uv=(0.44, 0.875),
    )
    if d == 0:
        # Inset almond eyes with a gilded brow. Small dark cuts part lip and nostril.
        for side in (-1, 1):

            def trace(path, radius, colour, side=side):
                animal.tube("gilt", np.array(path) * (1, 1, side), radius, 7, colour)

            trace(
                [
                    (-0.326, 0.914, 0.056),
                    (-0.301, 0.905, 0.065),
                    (-0.284, 0.904, 0.068),
                    (-0.264, 0.909, 0.066),
                ],
                [0.001, 0.009, 0.008, 0.001],
                CUT,
            )
            trace(
                [
                    (-0.324, 0.913, 0.053),
                    (-0.301, 0.918, 0.062),
                    (-0.283, 0.915, 0.066),
                    (-0.265, 0.909, 0.066),
                ],
                [0.001, 0.005, 0.005, 0.001],
                GOLD,
            )
            trace(
                [(-0.4, 0.953, 0.026), (-0.41, 0.956, 0.027), (-0.42, 0.952, 0.019)],
                [0.001, 0.005, 0.001],
                CUT,
            )
            trace(
                [
                    (-0.415, 0.929, 0.008),
                    (-0.39, 0.929, 0.028),
                    (-0.367, 0.915, 0.032),
                    (-0.342, 0.897, 0.04),
                ],
                [0.001, 0.0025, 0.003, 0.001],
                CUT,
            )
            trace(
                [(-0.221, 0.918, 0.054), (-0.176, 0.953, 0.092), (-0.123, 0.953, 0.123)],
                [0.003, 0.012, 0.001],
                OLD,
            )
            trace(
                [
                    (0.15, 0.316, 0.155),
                    (0.053, 0.315, 0.136),
                    (-0.016, 0.307, 0.119),
                    (-0.073, 0.325, 0.134),
                ],
                [0.001, 0.004, 0.003, 0.001],
                OLD,
            )
    return animal


def dharma(d):
    m = Part(52)
    # One narrow gilt sill bridges the fall of the dome cornice under all three feet.
    m.course(
        "gilt",
        [(-1.49, -0.235), (-1.49, 0.235), (1.49, 0.235), (1.49, -0.235)],
        [(0, 0), (0.008, 0.044), (0, 0.06)],
        OLD,
        SATIN,
        long=0.5,
        band="bead",
    )
    m.box("gilt", (0, 0.03, 0), (2.98, 0.06, 0.47), OLD, SATIN, "-x+x-z+z-y", "plain")
    foot(m, d, True)
    wheel(m, d)
    pair = deer(d)
    foot(pair, d, False)
    for side in (-1, 1):
        m.put(pair, (side * 1.041, 0, 0), 0 if side == 1 else np.pi)
    return m

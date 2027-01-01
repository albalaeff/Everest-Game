"""The gilt Dharma wheel and the two deer. Both sides share one gilded surface."""

import numpy as np
from scipy.interpolate import CubicSpline, PchipInterpolator
from shape import Part

GOLD = (1.0, 1.0, 1.0)
OLD = (0.83, 0.74, 0.61)
CUT = (0.63, 0.48, 0.34)
SATIN = (0, 0.57)
HUB = 1.152
TAU = 2 * np.pi


def round_over(profile, bevel):
    """Cut a small quadratic fillet into the corner of each turned moulding."""
    out = [profile[0]]
    for a, b, c in zip(profile, profile[1:], profile[2:], strict=False):
        centre = np.array(b[:2], float)
        left = a[:2] - centre
        right = c[:2] - centre
        # Preserve the full straight part of the band between successive corners.
        left *= min(0.38, bevel / np.linalg.norm(left))
        right *= min(0.38, bevel / np.linalg.norm(right))
        for t in (0, 0.5, 1):
            p = centre + left * (1 - t) ** 2 + right * t**2
            out.append((*p, *b[2:]))
    return [*out, profile[-1]]


def relief(m, p, width, sides):
    """Close both exposed ends of a relief stroke with a rounded cap."""
    offsets = np.array([0.5, 0.866, 1.0])

    def cap(tip, neighbour):
        axis = p[tip] - p[neighbour]
        step = axis * width[tip] / np.linalg.norm(axis)
        return p[tip] + offsets[:, None] * step

    points = np.vstack((cap(0, 1)[::-1], p, cap(-1, -2)))
    taper = np.sqrt(1 - offsets**2)
    radii = np.r_[taper[::-1] * width[0], width, taper * width[-1]]
    m.tube("gilt", points, radii, sides, GOLD, (0, 0.28))


def chase(m, path, radii, sides=10):
    """Follow the tool's curve instead of joining its marks with straight tubes."""
    q = np.column_stack((path, radii))
    t = np.arange(len(q))
    # Interpolate the width separately so it can't overshoot at a tapered tip.
    samples = np.linspace(0, t[-1], 3 * t[-1] + 1)
    p = CubicSpline(t, q[:, :3])(samples)
    width = PchipInterpolator(t, q[:, 3])(samples)
    relief(m, p, width, sides)


def foot(m, d, centre):
    """Bell-shaped foot for the stem, oval lotus seats for the pair."""
    n = (80 if centre else 120, 28, 10)[d]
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
    if d == 0:
        profile = round_over(profile, 0.008)
    m.lathe("gilt", profile, n, GOLD, SATIN, band="plain", turns=0.5, squash=squash)
    if d:
        return

    # Raised, individually scalloped lotus leaves. Follow the taper of the casting.
    count = 14 if centre else 20
    t = np.linspace(0, 1, 11)[:, None]
    y = 0.096 + (0.192 if centre else 0.117) * t
    r = np.interp(y, *np.array(profile[:-1]).T[::-1])
    u = np.linspace(-1, 1, 11)[None]
    belly = np.sin(t * np.pi) ** 0.56
    flutes = (1 - u**2) ** 0.8 * (1 - 0.36 * np.exp(-((u / 0.17) ** 2)))
    for i in range(count):
        a = (i + 0.48 * u * belly) * TAU / count
        relief = flutes * belly
        radius = r + 0.028 * relief - 0.0015
        p = np.stack([radius * np.sin(a), y + 0 * u, radius * np.cos(a) * squash[1]], -1)
        m.grid(
            "gilt",
            p,
            (0.35, 0.875) + p[..., :2] * 0.1,
            np.array(OLD) + (1 - np.array(OLD)) * np.minimum(relief[..., None] * 1.6, 1),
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
    else:
        profile = round_over(profile, 0.006)
    # Turn +y into +z so the boss faces out, not skywards.
    face.turn = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]])
    face.lathe("gilt", profile, (144, 40, 18)[d], GOLD, SATIN, band="plain")
    face.turn = np.eye(3)
    if d < 2:
        for i in range(8):
            a = i * TAU / 8
            face.turn = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
            # Tapered spokes with a raised rib and a flared, lotus-shaped end.
            spoke = [(0, y, 0.051) for y in (0.126, 0.17, 0.222, 0.286, 0.315)]
            widths = [0.019, 0.034, 0.016, 0.033, 0.018]
            if d:
                relief(face, np.array(spoke), widths, 5)
            else:
                chase(face, spoke, widths, sides=16)
                for side in (-1, 1):
                    chase(
                        face,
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
                    )
        # Scrollwork in the outer annulus, with a chased bead at the centre of each curl.
        for i in range(16):
            a = (i + 0.5) * TAU / 16
            face.turn = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
            if d:
                face.tube(
                    "gilt",
                    [(0, 0.422, z) for z in (0.029, 0.053, 0.069, 0.078)],
                    [0.037, 0.035, 0.023, 0],
                    5,
                    GOLD,
                )
            else:
                # Raised cabochon with a fine recessed border.
                face.tube(
                    "gilt",
                    [(0, 0.422, z) for z in (0.029, 0.044, 0.049, 0.058, 0.069, 0.076, 0.078)],
                    [0.038, 0.039, 0.034, 0.032, 0.024, 0.014, 0],
                    16,
                    GOLD,
                )
                t = np.linspace(0, 1, 36)
                angle = t * 2.62 * np.pi - 0.63
                r = 0.077 - t * 0.046
                path = np.stack([np.sin(angle) * r, 0.422 + np.cos(angle) * r, 0.041 + 0 * t], -1)
                relief(face, path, 0.006 + 0.011 * np.sin(t * np.pi), 9)
                chase(
                    face,
                    [
                        (0.063, 0.365, 0.036),
                        (0.079, 0.386, 0.046),
                        (0.081, 0.416, 0.046),
                        (0.068, 0.444, 0.036),
                    ],
                    [0.002, 0.009, 0.014, 0.002],
                )
    if d == 0:
        # Three curling lobes meet on the domed hub. Follow the metal as it
        # recedes so the ends of the curls remain attached to the boss.
        t = np.linspace(0, 1, 28)
        r = 0.084 * t
        z = np.interp(r, [0, 0.069, 0.094], [0.121, 0.114, 0.097])
        for i in range(3):
            angle = TAU * i / 3 + 2.25 * t
            path = np.stack([r * np.cos(angle), r * np.sin(angle), z], -1)
            relief(face, path, 0.003 + 0.006 * np.sin(t * np.pi), 10)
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
                chase(m, path, [0.019, 0.026, 0.018, 0.023, 0.012], sides=12)


def ears(m, d):
    """A curled lip around a dished ear, swept back and splayed from the poll."""
    t = np.linspace(0, 1, (19, 7, 4)[d])[:, None]
    a = np.linspace(0, TAU, (25, 11, 6)[d])[None]
    start = np.array([-0.239, 0.915, 0.029])
    along = np.array([0.125, 0.084, 0.108])
    out = np.array([-along[2], 0, along[0]])
    out /= np.linalg.norm(out)
    across = np.cross(out, along)
    across /= np.linalg.norm(across)
    bell = np.sin(t * np.pi) ** 0.69
    u = np.cos(a)
    bowl = np.maximum(np.sin(a), 0) ** 4 * np.sin(t * np.pi)
    p = (
        start
        + t[..., None] * along
        + (0.047 * bell * u)[..., None] * across
        + (bell * (0.022 * np.sin(a) - 0.032 * bowl))[..., None] * out
    )
    colour = GOLD - (1 - np.array(CUT)) * bowl[..., None]
    for side in (-1, 1):
        m.grid(
            "gilt",
            p * (1, 1, side),
            (0.44, 0.875) + p[..., :2] * 0.02,
            colour,
            SATIN,
            flip=side < 0,
        )


def deer(d):
    """Reclining cast with folded legs and the nose lifted towards the wheel."""
    import bpy  # noqa: F401 - initialise bmesh for the plaster mould
    from build import egg, limb, near

    def field(p):
        s = p.copy()
        s[..., 2] = np.abs(p[..., 2])
        body = near(
            egg(p, (0, 0.407, 0), (0.287, 0.121, 0.119)),
            egg(p, (0.165, 0.411, 0), (0.159, 0.145, 0.138)),
            egg(p, (-0.174, 0.401, 0), (0.111, 0.133, 0.105)),
            egg(s, (-0.147, 0.437, 0.069), (0.081, 0.108, 0.049)),
            s=0.034,
        )
        # The throat curves out below the jaw and broadens into the brisket.
        neck = near(
            limb(p, (-0.167, 0.43, 0), (-0.223, 0.648, 0), 0.108, 0.073),
            limb(p, (-0.223, 0.63, 0), (-0.233, 0.801, 0), 0.073, 0.053),
            limb(p, (-0.233, 0.78, 0), (-0.261, 0.863, 0), 0.053, 0.058),
            s=0.023,
        )
        # Leave a crease between the haunch, the hock and the returning hoof.
        rear = near(
            egg(s, (0.152, 0.382, 0.081), (0.131, 0.106, 0.076)),
            limb(s, (0.115, 0.359, 0.132), (0.249, 0.305, 0.101), 0.036, 0.043),
            limb(s, (0.249, 0.305, 0.101), (0.067, 0.28, 0.121), 0.04, 0.022),
            egg(s, (0.05, 0.278, 0.121), (0.036, 0.025, 0.026)),
            s=0.009,
        )
        fore = near(
            limb(s, (-0.172, 0.42, 0.071), (-0.239, 0.297, 0.083), 0.048, 0.048),
            limb(s, (-0.239, 0.297, 0.083), (-0.1, 0.329, 0.118), 0.043, 0.026),
            limb(s, (-0.1, 0.329, 0.118), (-0.023, 0.282, 0.125), 0.026, 0.018),
            egg(s, (-0.009, 0.276, 0.126), (0.029, 0.024, 0.021)),
            s=0.009,
        )
        head = near(
            egg(p, (-0.273, 0.895, 0), (0.089, 0.078, 0.071)),
            egg(s, (-0.275, 0.873, 0.033), (0.057, 0.056, 0.037)),
            limb(p, (-0.314, 0.904, 0), (-0.4, 0.952, 0), 0.051, 0.029),
            egg(p, (-0.399, 0.953, 0), (0.034, 0.028, 0.038)),
            limb(p, (-0.281, 0.863, 0), (-0.394, 0.927, 0), 0.041, 0.024),
            s=0.013,
        )
        tail = near(
            limb(p, (0.282, 0.456, 0), (0.335, 0.39, 0), 0.037, 0.028),
            limb(p, (0.335, 0.39, 0), (0.329, 0.328, 0), 0.028, 0.006),
            s=0.014,
        )
        torso = near(body, neck, head, s=0.032)
        return np.maximum(0.253 - p[..., 1], near(torso, rear, fore, tail, s=0.011))

    def sliced(p):
        if p.ndim < 4:
            return field(p)
        return np.concatenate([field(row) for row in np.array_split(p, 24)])

    animal = Part(70)
    animal.solid(
        "gilt",
        sliced,
        (-0.46, 0.225, -0.18),
        (0.38, 1, 0.18),
        (0.004, 0.01, 0.016)[d],
        (18600, 1250, 175)[d],
        lambda p: np.ones_like(p),
        (0, 0.29),
        uv=(0.44, 0.875),
    )
    ears(animal, d)
    if d == 0:
        portrait(animal, field)
    return animal


def portrait(m, field):
    """Set the eyes and fine chasing directly into the surface on both faces."""

    def surface(x, y):
        # The face is symmetric about Z. Find the near cheek for each point
        # on a drawn line, including where the muzzle narrows towards the nose.
        lo = np.zeros_like(x)
        hi = np.full_like(x, 0.10)
        for _ in range(12):
            mid = (lo + hi) / 2
            inside = field(np.stack([x, y, mid], -1)) < 0
            lo, hi = np.where(inside, mid, lo), np.where(inside, hi, mid)
        return lo

    t = np.linspace(0, 1, 21)
    x = -0.333 + 0.065 * t
    line = 0.917 - 0.013 * np.sin(t * np.pi) - 0.008 * t
    arch = np.sin(t * np.pi) ** 0.8
    v = np.linspace(-1, 1, 11)[:, None]
    y = line + 0.014 * v * arch
    grid = np.broadcast_to(x, y.shape)
    dome = (1 - v**2) * arch
    z = surface(grid, y) + 0.008 * dome - 0.001
    eye = np.stack([grid, y, z], -1)
    ink = np.array([0.31, 0.21, 0.15])
    colour = ink + (CUT - ink) * (1 - dome[..., None]) ** 3

    for side in (-1, 1):
        m.grid(
            "gilt", eye * (1, 1, side), (0.44, 0.875) + eye[..., :2] * 0.02, colour, flip=side < 0
        )

        def linework(x, y, radius, tint, side=side):
            # Set the tips below the gilding so the groove dies into the metal.
            points = np.stack([x, y, side * (surface(x, y) - 0.001)], -1)
            m.tube("gilt", points, 0.0004 + radius * arch, 10, tint, (0, 0.34))

        linework(x, line + 0.014 * arch, 0.006, GOLD)
        linework(x, line - 0.014 * arch, 0.003, OLD)
        linework(-0.424 + 0.023 * t, 0.95 + 0.009 * arch, 0.006, ink)
        linework(-0.42 + 0.076 * t, 0.937 - 0.035 * t - 0.004 * arch, 0.0026, CUT)


def dharma(d):
    m = Part(52)
    # One narrow gilt sill joins the three feet above the monastery entrance.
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

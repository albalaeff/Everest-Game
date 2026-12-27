"""What stands in the square and by the way in: niches, shrines, bells, benches, the lamp hut, the
great wheel and what is laid before them. build.py makes godot/boudha/Court.glb of it.

Each part stands on the ground at y = 0 with its front towards +z, its back or its middle at z = 0.
"""

import numpy as np
from build import (
    GOLD,
    IRON,
    MAROON,
    OCHRE,
    SQUARE,
    pier,
    size,
    square,
)
from shape import PAINT, SOOT, STONE, WALL, WHITE, Part, gilt_uv, soft, spin

SILL = size("NicheSill", SQUARE)
# The number of a wall that hands have smeared with vermilion.
SMEARED = (WALL, 2)
SANDSTONE, GREY = (0.40, 0.20, 0.15), (0.60, 0.565, 0.51)
VERMILION, MARIGOLD, LEMON = (0.74, 0.085, 0.03), (0.96, 0.46, 0.03), (0.97, 0.73, 0.07)
CRIMSON = (0.47, 0.045, 0.06)
WAX, RICE = (0.95, 0.80, 0.42), (0.93, 0.91, 0.84)


def against(half, out):
    """The outline of what stands against a wall: left side, front, right side."""
    return [(-half, 0), (-half, out), (half, out), (half, 0)]


def bud(m, d, at, high=0.4, c=WHITE, k=(WALL, 0), mat="lime"):
    """The little stupa that ends a post or a gable: a foot, a pot, a ring and a point."""
    line = [(0.30, 0), (0.30, 0.2), (0.27, 0.38), (0.09, 0.68), (0, 1.0)]
    if d == 0:
        line = [(0.300, 0), (0.314, 0.03), (0.314, 0.155), (0.292, 0.190), (0.205, 0.220)]
        line += [(0.186, 0.245), (0.212, 0.280), (0.256, 0.340), (0.273, 0.410), (0.263, 0.490)]
        line += [(0.222, 0.570), (0.156, 0.632), (0.100, 0.668), (0.093, 0.698), (0.122, 0.732)]
        line += [(0.123, 0.764), (0.084, 0.800), (0.052, 0.870), (0.022, 0.950), (0, 1.0)]
    band = {} if mat == "lime" else dict(band="plain", turns=0.2)
    m.lathe(mat, [(r * high, y * high) for r, y in line], (20, 6)[min(d, 1)], c, k, at, **band)


def niche(d):
    """A small house for one figure, built against the terrace: white, its opening painted maroon
    and blue."""
    m = Part()
    half, out = 0.55, 0.50
    foot = [(0.09, -0.05), (0.09, 0.20), (0.0, 0.28), (0.0, SILL - 0.10)]
    head = [(0.0, 1.86), (0.07, 1.90), (0.07, 1.98), (0.02, 2.0), (-0.16, 2.07), (-0.5, 2.09)]
    if d == 2:
        m.course("lime", against(half, out), [(0.04, 0), (0.0, SILL)], WHITE, SMEARED, False, 9)
        m.course(
            "lime",
            against(half, out),
            [(0.0, SILL), (0.0, 1.9), (0.06, 1.98), (-0.5, 2.09)],
            WHITE,
            (WALL, 0),
            False,
            9,
        )
        hole = [
            (-0.32, SILL, out + 0.01),
            (0.32, SILL, out + 0.01),
            (0.26, 1.72, out + 0.01),
            (-0.26, 1.72, out + 0.01),
        ]
        m.quad("lime", *hole, (0.17, 0.09, 0.10), (PAINT, 0.8))
        return m
    m.course(
        "lime",
        against(half, out),
        soft(foot, 0.02) if d == 0 else foot,
        WHITE,
        SMEARED,
        False,
        (0.3, 9)[d],
    )
    for a, b in (((-half, 0), (-half, out)), ((half, out), (half, 0))):
        m.course("lime", [a, b], [(0, SILL - 0.10), (0, 1.86)], WHITE, (WALL, 0), False, 9)
    edge = m.arch(
        "lime",
        (-half, half),
        (SILL - 0.10, 1.86),
        out,
        0.335,
        SILL,
        1.42,
        1.755,
        0.36,
        (18, 5)[d],
        WHITE,
        SMEARED,
        MAROON,
        bend=(1, 1),
        behind=(0.10, 0.17, 0.36),
    )
    m.tube("lime", edge + (0, 0, 0.004), 0.021, (9, 3)[d], OCHRE, (PAINT, 0.6))
    m.course(
        "lime",
        against(half, out),
        soft(head, 0.02) if d == 0 else head,
        WHITE,
        (WALL, 0),
        False,
        (0.4, 9)[d],
    )
    # The ledge, worn round, with room for a lamp and flowers in front of the figure.
    ledge = [(0.0, -0.05), (0.012, -0.045), (0.015, -0.02), (0.008, 0.0), (-0.05, 0.004)]
    m.course(
        "lime",
        [(-0.46, out - 0.2), (-0.46, out + 0.10), (0.46, out + 0.10), (0.46, out - 0.2)],
        [(a, SILL + b) for a, b in ledge],
        GREY,
        (STONE, 0),
        False,
        9,
    )
    m.quad(
        "lime",
        (-0.46, SILL + 0.004, out + 0.10),
        (0.46, SILL + 0.004, out + 0.10),
        (0.46, SILL + 0.004, 0.07),
        (-0.46, SILL + 0.004, 0.07),
        GREY,
        (STONE, 0),
    )
    bud(m, d, (0, 2.05, out * 0.45), 0.34)
    return m


def nook(d):
    return pier(d, True)


def ajima(d):
    """The shrine of Ajima, who guards children: whitewashed brick smeared red, a brass frame round
    its door, a stone of hers within under garlands, and a roof of brass sheets."""
    m = Part()
    base, body, out, deep = 1.05, 0.86, size("AjimaDeep", SQUARE), 1.92
    step = [(0.0, -0.05), (0.0, 0.15), (-0.03, 0.18), (-0.5, 0.185)]
    m.course(
        "lime",
        against(base, out),
        soft(step, 0.02) if d == 0 else step,
        GREY,
        (STONE, 0),
        False,
        (0.5, 9, 9)[d],
    )
    foot = [(0.10, 0.18), (0.10, 0.34), (0.04, 0.40), (0.0, 0.42), (0.0, 0.52)]
    m.course(
        "lime",
        against(body, deep),
        foot if d else soft(foot, 0.02),
        (0.52, 0.17, 0.12),
        SMEARED,
        False,
        (0.35, 9, 9)[d],
    )
    top = 2.0
    for a, b in (((-body, 0), (-body, deep)), ((body, deep), (body, 0))):
        m.course("lime", [a, b], [(0, 0.52), (0, top)], WHITE, SMEARED, False, (0.4, 9, 9)[d])
    half, sill, spring, crown = 0.42, 0.58, 1.34, 1.72
    if d == 2:
        m.quad(
            "lime",
            (-body, 0.52, deep),
            (body, 0.52, deep),
            (body, top, deep),
            (-body, top, deep),
            (0.80, 0.52, 0.44),
            (WALL, 0),
        )
        m.quad(
            "lime",
            (-half, sill, deep + 0.01),
            (half, sill, deep + 0.01),
            (half * 0.8, crown, deep + 0.01),
            (-half * 0.8, crown, deep + 0.01),
            SOOT,
            (PAINT, 0.9),
        )
    else:
        m.arch(
            "lime",
            (-body, body),
            (0.52, top),
            deep,
            half,
            sill,
            spring,
            crown,
            0.95,
            (12, 5)[d],
            WHITE,
            SMEARED,
            (0.42, 0.10, 0.07),
            seg=(3, 1)[d],
            bend=(1, 1),
            behind=(0.20, 0.055, 0.045),
        )
        # The brass frame: beads up both sides, a fan of petals over the door.
        for s in (1, -1):
            m.box(
                "gilt",
                (s * (half + 0.075), (sill + spring) / 2 - 0.02, deep + 0.025),
                (0.15, spring - sill + 0.10, 0.05),
                GOLD,
                (0, 0.6),
                "-z",
                "plain",
            )
            m.lathe(
                "gilt",
                [
                    (0.035, sill - 0.06),
                    (0.042, sill + 0.02),
                    (0.026, sill + 0.07),
                    (0.024, spring - 0.06),
                    (0.040, spring - 0.01),
                    (0.036, spring + 0.04),
                ],
                (12, 6)[d],
                GOLD,
                (0, 0.6),
                (s * (half + 0.075), 0, deep + 0.055),
                "bead",
                0.35,
            )
        t = np.linspace(0, np.pi, (22, 9)[d])
        for r0, r1, z0, z1, band in (
            (half + 0.01, half + 0.06, 0.055, 0.075, "rope"),
            (half + 0.06, half + 0.25, 0.05, 0.035, "petal"),
            (half + 0.25, half + 0.28, 0.035, 0.0, "plain"),
        ):
            p = np.stack(
                [
                    np.stack(
                        [
                            -r * np.cos(t),
                            spring + 0.02 + r * 0.94 * np.sin(t),
                            np.full_like(t, deep + z),
                        ],
                        1,
                    )
                    for r, z in ((r1, z1), (r0, z0))
                ]
            )
            u = np.repeat((t * half * 1.4)[None], 2, 0)
            m.grid("gilt", p, gilt_uv(band, u, [[1.0] * len(t), [0.0] * len(t)]), GOLD, (0, 0.6))
        for y, wide, z in ((sill - 0.05, 0.66, 0.14),):
            m.box(
                "lime",
                (0, y, deep + z / 2 - 0.02),
                (2 * wide, 0.10, z + 0.04),
                GREY,
                (STONE, 0),
                "-z",
            )
        # Her stone: no face, only what five hundred years of hands have left on it.
        if d == 0:
            stone(m, (0, sill, deep - 0.42))
            m.lathe(
                "gilt",
                [(0.20, 0), (0.215, 0.03), (0.20, 0.06), (0.16, 0.10)],
                20,
                GOLD,
                (0, 0.4),
                (0, sill + 0.40, deep - 0.42),
                "petal",
                0.6,
                squash=(1, 0.8),
            )
        else:
            m.lathe(
                "lime",
                [(0.24, 0), (0.25, 0.2), (0.16, 0.42), (0, 0.5)],
                8,
                VERMILION,
                (STONE, 2),
                (0, sill, deep - 0.42),
                squash=(1, 0.8),
            )
        bell(m, d, (-0.27, 1.50, deep + 0.09), 0.055)
    # The roof: brass sheets on two slopes, the front gable white with a sun and a moon.
    eave, ridge, wide, front = 1.95, 2.62, 1.14, deep + 0.24
    for s in (1, -1):
        low, high = (s * wide, eave), (0, ridge)
        rows = np.linspace(0, 1, (5, 2, 2)[d])
        p = [
            [
                (
                    low[0] * (1 - t) + high[0] * t,
                    low[1] * (1 - t) + high[1] * t - 0.05 * np.sin(np.pi * t),
                    z,
                )
                for z in ((front, 0) if s > 0 else (0, front))
            ]
            for t in rows
        ]
        m.grid(
            "gilt",
            p,
            gilt_uv(
                "sheet", np.repeat([[0.0, front]], len(rows), 0), np.repeat(rows[:, None], 2, 1)
            ),
            (0.93, 0.86, 0.76),
            (0, 1),
        )
        if d < 2:
            m.grid(
                "lime",
                [[(x, y - 0.045, z) for x, y, z in row[::-1]] for row in p],
                np.zeros((len(rows), 2, 2)),
                (0.30, 0.13, 0.09),
                (PAINT, 0.7),
            )
            line = [(q[0][0] if s > 0 else q[1][0], q[0][1], front) for q in p]
            m.tube("gilt", [(x, y - 0.02, z) for x, y, z in line], 0.032, (6, 4)[d], GOLD, (0, 0.8))
            m.tube(
                "gilt",
                [(s * wide, eave - 0.02, 0.0), (s * wide, eave - 0.02, front)],
                0.028,
                (6, 4)[d],
                GOLD,
                (0, 0.8),
            )
    if d < 2:
        # A moulding under the gable, and the sun over the door.
        band = [(0.0, top - 0.09), (0.05, top - 0.06), (0.05, top - 0.01), (0.0, top + 0.01)]
        m.course("lime", against(body, deep), band, (0.52, 0.17, 0.12), (PAINT, 0.8), False, 9)
        t = np.linspace(0, 2 * np.pi, (25, 13)[d])
        for r0, r1, z0, z1, motif in (
            (0.001, 0.055, 0.045, 0.030, "plain"),
            (0.055, 0.15, 0.030, 0.012, "petal"),
        ):
            p = [
                np.stack([r * np.sin(t), top + 0.20 + r * np.cos(t), np.full_like(t, deep + z)], 1)
                for r, z in ((r0, z0), (r1, z1))
            ]
            m.grid(
                "gilt",
                p,
                gilt_uv(motif, np.repeat((t * 0.10)[None], 2, 0), [[0.0] * len(t), [1.0] * len(t)]),
                GOLD,
                (0, 0.5),
                flip=True,
            )
    tri = [(-body - 0.02, top - 0.02), (body + 0.02, top - 0.02), (0, ridge - 0.10)]
    m.tris(
        "lime",
        [[(x, y, deep) for x, y in tri]],
        [[(x, y) for x, y in tri]],
        WHITE if d < 2 else (0.80, 0.52, 0.44),
        SMEARED if d < 2 else (WALL, 0),
    )
    m.tris("lime", [[(-x, y, 0.02) for x, y in tri]], [[(x, y) for x, y in tri]], WHITE, (WALL, 0))
    m.tube(
        "gilt",
        [(0, ridge, 0), (0, ridge, front + 0.03)],
        0.05,
        (8, 5, 3)[d],
        GOLD,
        (0, 0.7),
        "rope",
    )
    for z in (front - 0.12, front * 0.5, 0.25):
        bud(m, d, (0, ridge + 0.03, z), 0.30, GOLD, (0, 0.5), "gilt")
    return m


def stone(m, at):
    """A river stone worn smooth, red with vermilion, yellow where flowers and saffron were pressed
    on."""

    def field(p):
        q = (p - (0, 0.20, 0)) / (0.23, 0.30, 0.17)
        n = np.linalg.norm(q, axis=-1)
        lump = 0.012 * (
            np.sin(p[..., 0] * 17 + 1) * np.sin(p[..., 1] * 13)
            + np.sin(p[..., 2] * 21 + p[..., 0] * 9)
        )
        return np.maximum((n - 1) * 0.17 + lump, -p[..., 1])

    def paint(p):
        c = np.repeat(np.array([VERMILION]), len(p), 0)
        drip = np.sin(p[:, 0] * 71) * np.sin(p[:, 0] * 23 + 2) * 0.5 + 0.5
        old = np.clip((0.30 - p[:, 1]) / 0.3 + 0.4 * (drip - 0.5), 0, 1)[:, None]
        c = c * (1 - old * 0.62) + np.array([[0.13, 0.055, 0.045]]) * old * 0.62
        gold = np.clip(
            1 - np.linalg.norm((p - (0.02, 0.34, 0.12)) / (0.10, 0.07, 0.1), axis=1), 0, 1
        )
        gold = np.clip(gold * 1.8, 0, 1)[:, None]
        return c * (1 - gold) + np.array([[0.93, 0.62, 0.10]]) * gold

    part = Part(65)
    part.solid(
        "lime", field, (-0.28, -0.02, -0.22), (0.28, 0.56, 0.22), 0.018, 1500, paint, (PAINT, 0.55)
    )
    m.put(part, at)


def bell(m, d, at, r):
    """A temple bell of so wide a mouth, hung by its crown at ``at``."""
    line = [
        (0.95, 0),
        (1.0, 0.03),
        (0.97, 0.14),
        (0.80, 0.40),
        (0.70, 0.85),
        (0.66, 1.25),
        (0.56, 1.52),
        (0.34, 1.68),
        (0.12, 1.72),
    ]
    if d:
        line = [line[i] for i in (0, 1, 3, 5, 8)]
    x, y, z = at
    y -= 2.1 * r
    age = (0.62, 0.52, 0.36)
    m.lathe(
        "gilt",
        [(a * r, y + b * r) for a, b in line],
        (24, 10)[min(d, 1)],
        age,
        (0, 1),
        (x, 0, z),
        "plain",
        max(0.1, 2 * r),
    )
    if d == 0:
        m.lathe(
            "gilt",
            [(0.12 * r, y + 1.7 * r), (0.93 * r, y + 0.03 * r)][::-1],
            16,
            (0.30, 0.24, 0.18),
            (0, 1),
            (x, 0, z),
            "plain",
            0.1,
        )
        for b, wide in ((0.22, 0.965), (1.16, 0.70)):
            m.lathe(
                "gilt",
                [
                    (wide * r, y + b * r),
                    ((wide + 0.05) * r, y + (b + 0.04) * r),
                    (wide * r, y + (b + 0.08) * r),
                ],
                24,
                age,
                (0, 1),
                (x, 0, z),
                "rope",
                max(0.1, 2 * r),
            )
        a = np.linspace(0, np.pi, 7)
        m.tube(
            "gilt",
            np.stack(
                [x + 0.2 * r * np.cos(a), y + 1.7 * r + 0.42 * r * np.sin(a), np.full_like(a, z)], 1
            ),
            0.075 * r,
            6,
            age,
            (0, 1),
        )
        m.tube(
            "lime",
            [(x, y + 1.5 * r, z), (x + 0.02, y + 0.4 * r, z), (x + 0.03, y - 0.2 * r, z)],
            0.02 * r + 0.004,
            5,
            SOOT,
            (PAINT, 0.6),
        )
        m.lathe(
            "lime",
            [(0.02 * r, 0.0), (0.16 * r, 0.10 * r), (0.16 * r, 0.24 * r), (0.02 * r, 0.36 * r)],
            8,
            SOOT,
            (PAINT, 0.5),
            (x + 0.025, y + 0.02 * r, z),
        )
        # A red cord to ring it by, with a knot and a tassel.
        red, end, k = (0.52, 0.12, 0.09), y - 1.15 * r, min(1, r / 0.17)
        m.tube(
            "lime",
            [(x + 0.03, y - 0.2 * r, z), (x + 0.032, y - 0.7 * r, z), (x + 0.03, end, z)],
            0.0055 * k,
            6,
            red,
            (PAINT, 0.9),
        )
        tassel = [(0, -84), (15, -82), (19, -78), (15, -40), (8, -14), (13, -5), (13, 5), (6, 13)]
        m.lathe(
            "lime",
            [(a * k / 1000, b * k / 1000) for a, b in tassel],
            10,
            red,
            (PAINT, 0.95),
            (x + 0.03, end, z),
        )


def bells(d):
    """Three bells in frames of red stone on one white footing."""
    m = Part()
    foot = [
        (0.08, -0.05),
        (0.08, 0.16),
        (0.0, 0.22),
        (0.0, 0.36),
        (0.05, 0.40),
        (0.05, 0.46),
        (-0.2, 0.47),
    ]
    path = [(-1.3, 0.32), (1.3, 0.32), (1.3, -0.32), (-1.3, -0.32)]
    m.course(
        "lime",
        path,
        soft(foot, 0.02) if d == 0 else foot[:: 1 if d < 2 else 2],
        WHITE,
        (WALL, 0),
        long=(0.6, 9, 9)[d],
    )
    m.quad(
        "lime",
        (-1.3, 0.47, 0.32),
        (1.3, 0.47, 0.32),
        (1.3, 0.47, -0.32),
        (-1.3, 0.47, -0.32),
        WHITE,
        (WALL, 0),
    )
    red = (0.42, 0.185, 0.14)
    for i, (r, high) in enumerate(((0.17, 1.66), (0.215, 1.86), (0.17, 1.66))):
        x = (i - 1) * 0.86
        for s in (1, -1):
            post = [
                (0.02, 0.45),
                (0.02, 0.60),
                (0.0, 0.63),
                (0.0, high - 0.14),
                (0.023, high - 0.10),
                (0.023, high),
            ]
            m.course(
                "lime",
                [(x + s * 0.31 + a, b) for a, b in square(0.055)],
                post if d < 2 else [post[0], post[-1]],
                red,
                (STONE, 1),
                long=9,
            )
        m.box("lime", (x, high + 0.055, 0), (0.80, 0.11, 0.17), red, (STONE, 1))
        if d < 2:
            # Its own small gable, cut from one slab.
            for z in (1, -1):
                tri = [(x - 0.36, high + 0.11), (x + 0.36, high + 0.11), (x, high + 0.34)]
                tri = tri if z > 0 else [tri[1], tri[0], tri[2]]
                m.tris(
                    "lime",
                    [[(a, b, z * 0.06) for a, b in tri]],
                    [[(a, b) for a, b in tri]],
                    red,
                    (STONE, 1),
                )
            for s in (1, -1):
                a, b = (x + s * 0.36, high + 0.11), (x, high + 0.34)
                q = [(*a, 0.06), (*a, -0.06), (*b, -0.06), (*b, 0.06)]
                m.quad("lime", *(q if s > 0 else [q[1], q[0], q[3], q[2]]), red, (STONE, 1))
            bud(m, d, (x, high + 0.31, 0), 0.17, red, (STONE, 1))
            m.box("lime", (x, high - 0.012, 0), (0.04, 0.05, 0.04), IRON, (PAINT, 0.6))
        bell(m, d, (x, high - 0.05, 0), r)
    return m


def bench(d):
    """A stone slab on two white footings, its edge rounded by sitting."""
    m = Part()
    seat = size("Seat", SQUARE)
    for s in (1, -1):
        m.course(
            "lime",
            [
                (s * 0.56 + a, b)
                for a, b in ((-0.15, 0.17), (0.15, 0.17), (0.15, -0.17), (-0.15, -0.17))
            ],
            [(0.02, -0.03), (0.02, 0.08), (0.0, 0.10), (0.0, seat - 0.06)],
            WHITE,
            (WALL, 0),
            long=9,
        )
    slab = [(-0.012, seat - 0.075), (0.0, seat - 0.06), (0.0, seat - 0.018), (-0.018, seat)]
    x, z = 0.83, 0.215
    path = [(-x, z), (x, z), (x, -z), (-x, -z)]
    m.course("lime", path, slab, GREY, (STONE, 1), long=(0.35, 9)[min(d, 1)])
    x, z = x - 0.018, z - 0.018
    m.quad("lime", (-x, seat, z), (x, seat, z), (x, seat, -z), (-x, seat, -z), GREY, (STONE, 1))
    m.box("lime", (0, seat - 0.075, 0), (1.62, 0.002, 0.40), GREY, (STONE, 1), "+y+x-x+z-z")
    return m


def draped(d, tops, cloth, braid):
    """A table under a cloth that falls to the ground. Tops are its steps from the front to the
    back: how high each is, where it begins and where it ends."""
    m = Part()
    half, front, back, last = 1.0, tops[0][1], tops[-1][2], len(tops) - 1
    pleats = (24, 10, 1)[d]
    t = np.linspace(0, 1, pleats * (6, 2, 1)[d] + 1)
    fold = (
        np.sin(t * pleats * 2 * np.pi + 1.3 * np.sin(t * 11))
        if d == 0
        else (np.arange(len(t)) % 2) * 1.6 - 0.8
    )
    fold = fold * (0.75 + 0.25 * np.sin(t * 17 + 2))

    def hang(a, b, top, way):
        """The cloth from an edge down to the ground."""
        a, b, way = (np.asarray(v, float) for v in (a, b, way))
        n = max(2, int(len(t) * np.linalg.norm(b - a) / 2.0))
        s, f = np.linspace(0, 1, n), np.interp(np.linspace(0, 1, n), t, fold)
        rows, ks = [], []
        turn = np.arctan2(way[0], way[1]) / (2 * np.pi) % 1
        for y in (0.03, 0.075, 0.08, top):
            loose = (top - y) / top
            off = 0.019 * loose**0.6 * f * (d < 2) + 0.035 * loose
            q = a[None] * (1 - s[:, None]) + b[None] * s[:, None] + way[None] * off[:, None]
            hem = y + 0.008 * np.sin(s * 23) * (y < top)
            rows.append(np.stack([q[:, 0], np.broadcast_to(hem, n), q[:, 1]], 1))
            ks.append(np.stack([np.full(n, loose * 0.55), np.full(n, turn)], 1))
        for i, c in ((0, braid), (2, cloth)):
            p = np.stack(rows[i : i + 2])
            m.grid(
                "cloth",
                p,
                np.stack([p[..., 0] + p[..., 2], p[..., 1]], 2),
                np.asarray(c) * (0.80 + 0.20 * f[None, :, None]),
                np.stack(ks[i : i + 2]),
            )

    hang((-half, front), (half, front), tops[0][0], (0, 1))
    hang((half, front), (half, back), tops[0][0], (1, 0))
    hang((-half, back), (-half, front), tops[0][0], (-1, 0))
    for i, (y, z0, z1) in enumerate(tops):
        low = tops[i - 1][0] if i else y
        for q in (
            [(-half, y, z0), (half, y, z0), (half, y, z1), (-half, y, z1)],
            [(-half, low, z0), (half, low, z0), (half, y, z0), (-half, y, z0)],
        ):
            if i or q[2][1] == q[0][1]:
                m.quad("cloth", *q, c=cloth if i else tuple(np.array(cloth) * 0.95))
        if i and d < 2:
            m.box(
                "cloth",
                (0, y - 0.012, z0 + 0.002),
                (2 * half, 0.022, 0.004),
                braid,
                (0, 0),
                "-z+x-x-y",
            )
            for s in (1, -1):
                q = [
                    (s * half, tops[0][0], z0),
                    (s * half, tops[0][0], z1 if i == last else back),
                    (s * half, y, z1 if i == last else back),
                    (s * half, y, z0),
                ]
                m.quad("cloth", *(q if s > 0 else [q[1], q[0], q[3], q[2]]), c=cloth)
    m.quad(
        "cloth",
        (half, 0.05, back),
        (-half, 0.05, back),
        (-half, tops[-1][0], back),
        (half, tops[-1][0], back),
        c=tuple(np.array(cloth) * 0.7),
    )
    return m


def table(d):
    """Three steps draped in crimson for a shop's figures."""
    return draped(
        d, ((0.62, 0.42, 0.10), (0.80, 0.10, -0.20), (0.98, -0.20, -0.46)), CRIMSON, BRAID
    )


def stall(d):
    """Two steps in indigo for whatever else is sold in the square."""
    return draped(d, ((0.70, 0.42, -0.04), (0.88, -0.04, -0.46)), (0.13, 0.19, 0.27), BRAID)


def trestle(d):
    """A flat table under a green cloth."""
    return draped(d, ((0.76, 0.40, -0.40),), (0.17, 0.26, 0.17), (0.66, 0.33, 0.16))


BRAID = (0.88, 0.68, 0.26)


def hut(d):
    """The hut where butter lamps are lit: four posts, a tin roof with a valance, boards at the back
    with a shelf for oil and spare cups. The rack of lamps goes into it."""
    m = Part()
    half, front, back = 1.5, 0.72, -1.05
    green, blue = (0.13, 0.30, 0.22), (0.16, 0.27, 0.42)
    high = lambda z: 2.52 - (z - back) / (front - back) * 0.22
    for x in (-half, half):
        for z in (back, front):
            m.box("lime", (x, high(z) / 2, z), (0.075, high(z), 0.075), green, (PAINT, 0.5), "-y+y")
            if d == 0:
                m.box("lime", (x, 0.05, z), (0.13, 0.10, 0.13), GREY, (STONE, 0), "-y")
    if d < 2:
        for z in (back, front):
            m.box(
                "lime", (0, high(z) - 0.05, z), (2 * half, 0.085, 0.05), green, (PAINT, 0.5), "+x-x"
            )
        for x in (-half, half):
            m.tube(
                "lime",
                [(x, high(back) - 0.05, back), (x, high(front) - 0.05, front)],
                0.03,
                4,
                green,
                (PAINT, 0.5),
            )
    # Corrugated sheets, a hand's breadth over the posts all round.
    n = (76, 24, 1)[d]
    x = np.linspace(-half - 0.18, half + 0.18, n + 1)
    wave = 0.012 * np.cos(np.arange(n + 1) * np.pi) * (d < 2)
    rows = [
        np.stack([x, np.full_like(x, high(z)) + 0.03 + wave, np.full_like(x, z)], 1)
        for z in (front + 0.24, back - 0.14)
    ]
    p = np.stack(rows)
    tin = (0.44, 0.46, 0.46)
    m.grid("lime", p, p[..., [0, 2]], tin, (PAINT, 0.42))
    m.grid(
        "lime",
        (p - (0, 0.004, 0))[:, ::-1],
        p[:, ::-1][..., [0, 2]],
        (0.30, 0.31, 0.31),
        (PAINT, 0.6),
    )
    # Boards at the back and half way along the sides.
    planks = (14, 1, 1)[d]
    for i in range(planks):
        w = (2 * half - 0.06) / planks
        tone = 1 - 0.13 * ((i * 7) % 5) / 4
        m.box(
            "lime",
            (-half + 0.03 + (i + 0.5) * w, 1.22, back + 0.012 * (i % 2) * (d == 0)),
            (w - 0.006 * (d == 0), 2.36, 0.024),
            tuple(np.array(blue) * tone),
            (PAINT, 0.6),
            "+y-y" + ("+x-x" if d else ""),
        )
    if d == 0:
        # What is behind the cracks between them.
        m.box(
            "lime",
            (0, 1.22, back - 0.013),
            (2 * half - 0.06, 2.36, 0.002),
            (0.03, 0.04, 0.06),
            (PAINT, 0.95),
            "+x-x+y-y-z",
        )
    for s in (1, -1):
        m.box(
            "lime",
            (s * (half - 0.0), 0.62, back + 0.42),
            (0.03, 1.12, 0.78),
            blue,
            (PAINT, 0.6),
            "-y",
        )
    # The shelf behind the lamps: tins of oil, a kettle, cups stood upside down.
    m.box(
        "lime",
        (0, 1.30, back + 0.17),
        (2 * half - 0.12, 0.03, 0.30),
        (0.34, 0.20, 0.12),
        (PAINT, 0.6),
    )
    if d < 2:
        for px, r, h, c in (
            (-1.2, 0.095, 0.26, (0.80, 0.62, 0.18)),
            (-0.97, 0.095, 0.26, (0.80, 0.62, 0.18)),
            (-0.72, 0.07, 0.20, (0.62, 0.62, 0.60)),
            (0.88, 0.11, 0.15, (0.66, 0.66, 0.64)),
            (1.2, 0.095, 0.26, (0.72, 0.16, 0.10)),
        ):
            m.lathe(
                "lime",
                [(r, 0), (r, h), (r * 0.9, h + 0.012), (0, h + 0.012)],
                (14, 6)[d],
                c,
                (PAINT, 0.35),
                (px, 1.315, back + 0.16),
            )
        if d == 0:
            for i in range(27):
                px, row = -0.48 + (i % 9) * 0.115, i // 9
                m.lathe(
                    "gilt",
                    [
                        (0.036, 0),
                        (0.030, 0.02),
                        (0.012, 0.038),
                        (0.010, 0.05),
                        (0.024, 0.058),
                        (0.0, 0.062),
                    ],
                    8,
                    GOLD,
                    (0, 0.6),
                    (px + 0.03 * (row % 2), 1.315, back + 0.08 + row * 0.09),
                    "plain",
                    0.08,
                )
        # The valance: stripes of red, yellow, white and blue.
        strips = (24, 12)[d]
        x = np.linspace(-half - 0.17, half + 0.17, strips + 1)
        y, z = high(front) + 0.02, front + 0.235
        for i in range(strips):
            c = ((0.66, 0.09, 0.07), (0.90, 0.62, 0.12), (0.90, 0.88, 0.82), (0.12, 0.28, 0.58))[
                i % 4
            ]
            mid = (x[i] + x[i + 1]) / 2
            q = np.array(
                [
                    [(x[i], y - 0.24, z), (mid, y - 0.29, z + 0.012), (x[i + 1], y - 0.24, z)],
                    [(x[i], y, z), (mid, y, z), (x[i + 1], y, z)],
                ]
            )
            m.grid(
                "cloth",
                q,
                q[..., :2],
                c,
                np.broadcast_to(np.array([[[0.6, 0.0]], [[0.0, 0.0]]]), (2, 3, 2)),
            )
    return m


def great_wheel(d):
    """A prayer wheel taller than a man, about its axle: a red drum with gilt letters in three rows.
    It turns, so its shade is even all round."""
    m = Part(50)
    n = (56, 28, 12)[d]
    r = size("GreatWheel", SQUARE)
    a = np.linspace(0, 2 * np.pi, n + 1)
    for row, (y0, y1) in enumerate(((0.52, 1.02), (1.10, 1.60), (1.68, 2.18))):
        p = np.stack(
            [np.stack([r * np.sin(a), np.full_like(a, y), r * np.cos(a)], 1) for y in (y0, y1)]
        )
        u = np.repeat((a / (2 * np.pi))[None] * 5 + row * 0.13, 2, 0)
        m.grid(
            "gilt",
            p,
            gilt_uv("wheel", u, [[0.004] * (n + 1), [0.996] * (n + 1)]),
            (1.0, 0.80, 0.70),
            (0, 0.4),
        )
    for y0, y1, band in ((1.02, 1.10, "bead"), (1.60, 1.68, "bead")):
        m.lathe(
            "gilt",
            [(r, y0), (r + 0.025, (y0 + y1) / 2), (r, y1)],
            n,
            GOLD,
            (0, 0.2),
            band=band,
            turns=5,
        )
    cap = [
        (r, 0),
        (r + 0.035, 0.02),
        (r + 0.035, 0.07),
        (r - 0.03, 0.12),
        (r * 0.55, 0.26),
        (0.10, 0.34),
        (0.055, 0.36),
    ]
    m.lathe("gilt", [(b, 2.18 + y) for b, y in cap], n, GOLD, (0, 0.2), band="petal", turns=3)
    m.lathe(
        "gilt",
        [(b, 0.52 - y * 0.6) for b, y in cap[::-1]],
        n,
        GOLD,
        (0, 0.2),
        band="petal",
        turns=3,
    )
    if d < 2:
        m.lathe("lime", [(0.045, 0.02), (0.045, 0.34)], 8, IRON, (PAINT, 0.4))
        m.lathe("lime", [(0.045, 2.52), (0.045, 3.0)], 8, IRON, (PAINT, 0.4))
        # The rail one pushes it round by, dark and bright from hands.
        ring = np.stack([(r + 0.09) * np.sin(a), np.full_like(a, 0.98), (r + 0.09) * np.cos(a)], 1)
        m.tube("lime", ring, 0.022, (8, 4)[d], (0.36, 0.19, 0.10), (PAINT, 0.32))
        for i in range(8):
            q = spin(i * np.pi / 4) @ (0, 0, 1)
            m.tube(
                "gilt",
                [q * (r - 0.01) + (0, 0.98, 0), q * (r + 0.09) + (0, 0.98, 0)],
                0.014,
                5,
                GOLD,
                (0, 0.2),
            )
        # The peg that rings the striker's bell once a turn.
        m.tube("lime", [(0, 2.34, PEG), (0, 2.57, PEG)], 0.012, 6, IRON, (PAINT, 0.4))
    return m


# How far from its axle the great wheel meets its bell.
PEG = 0.6


def striker(d):
    """The bell that the great wheel rings, hung from the beam over it by a strap."""
    m = Part(50)
    m.box("lime", (PEG, 2.765, 0), (0.035, 0.09, 0.008), IRON, (PAINT, 0.5))
    bell(m, d, (PEG, 2.74, 0), 0.085)
    return m


def beads(m, d, line, r, tints, seed=3):
    """Marigold heads threaded along a line."""
    line = np.asarray(line, float)
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    n = max(2, int(run[-1] / (r * 1.5)))
    rng = np.random.default_rng(seed)
    at = np.stack([np.interp(np.linspace(0, run[-1], n), run, line[:, i]) for i in range(3)], 1)
    if d:
        for i, c in enumerate(tints):
            part = at[i * (n // len(tints)) : (i + 1) * (n // len(tints)) + 1]
            m.tube("lime", part, r * 0.9, 4, c, (PAINT, 0.95))
        return
    for i, p in enumerate(at):
        c = np.array(tints[(i // 3) % len(tints)]) * rng.uniform(0.82, 1.08)
        s, lift = r * rng.uniform(0.86, 1.12), rng.uniform(-0.1, 0.1) * r
        ring = [(0.0, -0.62), (0.72, -0.42), (1.0, 0.02), (0.74, 0.42), (0.0, 0.58)]
        m.lathe(
            "lime",
            [(a * s, b * s) for a, b in ring],
            7,
            tuple(np.clip(c, 0, 1)),
            (PAINT, 0.95),
            p + (0, lift, 0),
            start=rng.uniform(0, 1),
        )


def garland(d):
    """A string of marigolds that hangs from two nails 0.62 m apart."""
    m = Part(60)
    x = np.linspace(-1, 1, 25)
    beads(
        m,
        d,
        np.stack([x * 0.31, -0.24 * (1 - x**2) + 0 * x, 0.02 + 0 * x], 1),
        0.021,
        (MARIGOLD, LEMON, MARIGOLD),
    )
    return m


def plate(d):
    """A brass plate of offerings: rice, vermilion, marigolds, a lamp's wick burnt out."""
    m = Part(50)
    m.lathe(
        "gilt",
        [(0.10, 0.0), (0.135, 0.012), (0.150, 0.024), (0.146, 0.027), (0.128, 0.016), (0.0, 0.010)],
        (24, 10)[min(d, 1)],
        GOLD,
        (0, 0.7),
        band="plain",
        turns=0.3,
    )
    m.lathe(
        "lime",
        [(0.062, 0.012), (0.045, 0.030), (0.018, 0.042), (0, 0.044)],
        (10, 5)[min(d, 1)],
        RICE,
        (PAINT, 0.95),
        (-0.035, 0, 0.012),
    )
    m.lathe(
        "lime",
        [(0.030, 0.012), (0.022, 0.024), (0.006, 0.031), (0, 0.031)],
        (8, 5)[min(d, 1)],
        VERMILION,
        (PAINT, 0.95),
        (0.055, 0, 0.045),
    )
    for i, (x, z, r, c) in enumerate(
        (
            (0.05, -0.04, 0.026, MARIGOLD),
            (0.085, -0.005, 0.022, LEMON),
            (0.012, -0.075, 0.024, MARIGOLD),
        )
    ):
        ring = [(0.0, 0.0), (0.8, 0.12), (1.0, 0.5), (0.74, 0.9), (0.0, 1.05)]
        m.lathe(
            "lime",
            [(a * r, 0.014 + b * r) for a, b in ring],
            (9, 5)[min(d, 1)],
            c,
            (PAINT, 0.95),
            (x, 0, z),
            start=i,
        )
    return m


def waters(d):
    """Seven bowls of water in a row."""
    m = Part(50)
    for i in range(7):
        x = (i - 3) * 0.088
        bowl = [
            (0.016, 0),
            (0.017, 0.006),
            (0.028, 0.012),
            (0.037, 0.030),
            (0.040, 0.040),
            (0.037, 0.040),
            (0.036, 0.033),
        ]
        m.lathe(
            "gilt",
            bowl if d == 0 else bowl[1::2],
            (14, 6)[min(d, 1)],
            GOLD,
            (0, 0.3),
            (x, 0, 0),
            "plain",
            0.08,
        )
        m.lathe(
            "lime",
            [(0.037, 0.034), (0, 0.034)],
            (12, 6)[min(d, 1)],
            (0.16, 0.20, 0.22),
            (PAINT, 0.05),
            (x, 0, 0),
        )
    return m


def incense(d):
    """A brass pot of ash with sticks in it, some burnt down."""
    m = Part(50)
    m.lathe(
        "gilt",
        [
            (0.05, 0),
            (0.052, 0.01),
            (0.038, 0.02),
            (0.060, 0.045),
            (0.068, 0.075),
            (0.060, 0.095),
            (0.066, 0.103),
            (0.060, 0.104),
            (0.057, 0.094),
        ],
        (18, 8)[min(d, 1)],
        (0.75, 0.66, 0.50),
        (0, 0.9),
        band="plain",
        turns=0.15,
    )
    m.lathe(
        "lime",
        [(0.058, 0.094), (0.02, 0.099), (0, 0.099)],
        (12, 6)[min(d, 1)],
        (0.56, 0.53, 0.49),
        (PAINT, 0.95),
    )
    rng = np.random.default_rng(5)
    for _i in range((13, 5)[min(d, 1)]):
        a, r, lean, h = (
            rng.uniform(0, 6.28),
            0.045 * np.sqrt(rng.uniform()),
            rng.uniform(0, 0.03),
            rng.choice([0.03, 0.07, 0.12, 0.17]),
        )
        p = np.array([r * np.sin(a), 0.095, r * np.cos(a)])
        q = p + (lean * np.sin(a), h, lean * np.cos(a))
        m.tube(
            "lime",
            [p, q],
            0.0017 if d == 0 else 0.003,
            3,
            (0.55, 0.10, 0.08) if h < 0.06 else (0.30, 0.19, 0.13),
            (PAINT, 0.9),
        )
    return m


def strewn(d):
    """What a morning leaves before a shrine: petals, rice, a leaf plate, on a square metre of
    ground."""
    m = Part()
    rng = np.random.default_rng(11)
    for _ in range((90, 26)[min(d, 1)]):
        x, z = rng.normal(0, 0.24, 2)
        kind = rng.random()
        c = np.array(
            MARIGOLD
            if kind < 0.45
            else LEMON
            if kind < 0.62
            else (0.72, 0.05, 0.10)
            if kind < 0.72
            else RICE
        ) * rng.uniform(0.75, 1.05)
        long, wide = (
            (rng.uniform(0.010, 0.020), rng.uniform(0.006, 0.010))
            if kind < 0.72
            else (0.0045, 0.0018)
        )
        if d:
            long, wide = long * 1.7, wide * 1.7
        turn = spin(rng.uniform(0, 6.28))
        up = rng.uniform(0.002, 0.006)
        q = (
            np.array(
                [
                    (-long, 0.001, -wide),
                    (long, up * 0.3, -wide),
                    (long, up, wide),
                    (-long, up * 0.6, wide),
                ]
            )
            @ turn.T
        )
        q = q + (np.clip(x, -0.55, 0.55), 0.003, np.clip(z, -0.45, 0.45))
        m.quad("lime", q[3], q[2], q[1], q[0], tuple(np.clip(c, 0, 1)), (PAINT, 0.95))
    return m


# What it is made by, its levels of detail, and how far off other things still shade it.
COURT = dict(
    Niche=(niche, 3, 0.35),
    Nook=(nook, 3, 0.35),
    Ajima=(ajima, 3, 0.8),
    Bells=(bells, 3, 0.5),
    Bench=(bench, 2, 0.4),
    Table=(table, 3, 0.4),
    Stall=(stall, 3, 0.4),
    Trestle=(trestle, 3, 0.4),
    Hut=(hut, 3, 0.9),
    GreatWheel=(great_wheel, 3, 0.4),
    Striker=(striker, 2, 0.1),
    Garland=(garland, 2, 0.05),
    Plate=(plate, 2, 0.06),
    Waters=(waters, 2, 0.05),
    Incense=(incense, 2, 0.06),
    Strewn=(strewn, 2, 0.05),
)

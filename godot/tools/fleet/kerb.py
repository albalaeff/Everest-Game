"""What stands in the road by the kerb and narrows it: Thela, a hawker's barrow on four bicycle
wheels under an umbrella, and Works, a hole in the road with its heap, pipes, drums and barriers."""

import numpy as np
from kit import Build, noise
from pedals import R, slab, wheel

WOOD, IRON, RED, WHITE = "7a5a38", "3a3d40", "b8281f", "e8e4da"


def thela():
    b = Build("Thela", reach=0.40)
    long, half, y = 0.98, 0.50, 0.800
    rng = np.random.default_rng(4)
    # Planks with gaps between them, worn at the edge the seller leans on.
    for i in range(9):
        x = -half + (i + 0.5) * 2 * half / 9
        tone = rng.uniform(0.82, 1.12)
        c = tuple(np.clip(np.array([0.47, 0.35, 0.22]) * tone, 0, 1))
        slab(b, (x, y, 0), (2 * half / 9 - 0.006, 0.024, 2 * long), c, "canvas", r=0.004)
    for z in (-0.80, -0.27, 0.27, 0.80):
        slab(b, (0, y - 0.042, z), (2 * half - 0.02, 0.058, 0.058), WOOD, "canvas", r=0.004)
    # A lip of painted boards keeps the fruit on.
    for s in (-1, 1):
        slab(
            b,
            (s * (half - 0.012), y + 0.052, 0),
            (0.022, 0.085, 2 * long),
            "ffffff",
            "paint",
            r=0.004,
        )
        slab(
            b,
            (0, y + 0.052, s * (long - 0.012)),
            (2 * half - 0.05, 0.085, 0.022),
            "ffffff",
            "paint",
            r=0.004,
        )
        for z in np.linspace(-0.8, 0.8, 9):
            b.at(s * (half + 0.0005), y + 0.052, z, rz=-90 * s)
            b.lathe([(0.026, 0), (0.024, 0.0025), (0, 0.0025)], "e3b43a", "lacquer", seg=8)
            b.at()
    with b.both():
        b.tube(
            [[half - 0.10, y - 0.07, -long + 0.06], [half - 0.10, y - 0.07, long - 0.06]],
            0.017,
            IRON,
            "steel",
            sides=8,
        )
        for z in (-0.56, 0.56):
            b.tube(
                [
                    [half - 0.10, y - 0.07, z - 0.20],
                    [half - 0.10, R + 0.02, z - 0.02],
                    [half - 0.10, R + 0.02, z + 0.02],
                    [half - 0.10, y - 0.07, z + 0.20],
                ],
                0.011,
                IRON,
                "steel",
                sides=7,
            )
        # The handle at the back.
        b.tube(
            [
                [half - 0.12, y - 0.045, long - 0.10],
                [half - 0.12, y + 0.04, long + 0.14],
                [half - 0.14, y + 0.075, long + 0.24],
                [0, y + 0.075, long + 0.25],
            ],
            0.0155,
            IRON,
            "steel",
            sides=9,
            n=16,
        )
    for z in (-0.56, 0.56):
        b.tube([[-half + 0.02, R, z], [half - 0.02, R, z]], 0.012, IRON, "steel", sides=8)
    # The umbrella, tied to the corner on the pavement's side.
    px, pz, top = 0.40, 0.55, 2.42
    b.tube(
        [[px, 0.60, pz], [px * 0.9, top + 0.05, pz * 0.55]],
        [0.017, 0.013],
        "b9bdbf",
        "steel",
        sides=9,
    )
    for h in (y - 0.03, y + 0.06):
        b.tube(
            [
                [px - 0.022, h, pz],
                [px, h, pz + 0.022],
                [px + 0.022, h, pz],
                [px, h, pz - 0.022],
                [px - 0.022, h, pz],
            ],
            0.006,
            "c9b27a",
            "canvas",
            sides=5,
        )
    cx, cz, ribs = px * 0.9, pz * 0.55, 8

    def canopy(a, t, lift=0.0):
        r = 0.98 * t
        # Cloth hangs in a little between the ribs, the more the further out.
        k = np.abs(((a * ribs / (2 * np.pi)) % 1) - 0.5) * 2
        droop = 0.34 * t**2 + 0.05 * t**2 * (1 - k**2)
        q = r * (1 - 0.055 * t * (1 - k**2))
        return cx + np.sin(a) * q, top - droop + lift, cz + np.cos(a) * q

    a, t = np.meshgrid(np.linspace(0, 2 * np.pi, ribs * 6 + 1), np.linspace(1, 0.004, 9))
    tone = lambda q, n, uv: (
        np.where(
            (np.floor(np.arctan2(q[:, :1] - cx, q[:, 2:] - cz) * ribs / (2 * np.pi)) % 2) == 0,
            [[0.70, 0.17, 0.14]],
            [[0.80, 0.66, 0.30]],
        )
        * (0.9 + 0.1 * noise(q, 7.0)[:, None])
    )
    b.grid(np.stack(canopy(a, t), 2), tone, "canvas", wrap=True)
    b.grid(np.stack(canopy(a, t, -0.004), 2), "5a3a26", "canvas", wrap=True, flip=True)
    for i in range(ribs):
        w = i * 2 * np.pi / ribs
        s = np.linspace(0.02, 1, 7)
        b.tube(np.stack(canopy(np.full(7, w), s, -0.010), 1), 0.0035, "c9ccce", "steel", sides=4)
        x, h, z = canopy(np.array([w]), np.array([0.55]), -0.012)
        b.tube(
            [[cx, top - 0.42, cz], [x[0], h[0], z[0]]],
            0.003,
            "c9ccce",
            "steel",
            sides=4,
            caps=False,
        )
    # Scales and a stack of bags on the seller's end.
    slab(b, (-0.26, y + 0.055, 0.80), (0.24, 0.085, 0.20), "2f6f8f", "lacquer", r=0.012, seg=2)
    b.at(-0.26, y + 0.098, 0.80)
    b.lathe(
        [
            (0.03, 0),
            (0.03, 0.03),
            (0.13, 0.035),
            (0.15, 0.055),
            (0.145, 0.055),
            (0.12, 0.040),
            (0, 0.040),
        ],
        "b9bdbf",
        "steel",
        seg=28,
    )
    b.at()
    slab(b, (0.10, y + 0.040, 0.82), (0.24, 0.055, 0.16), "e9e9e4", "plastic", r=0.012, seg=2)
    for i, (x, z) in enumerate(
        ((-half + 0.10, -0.56), (half - 0.10, -0.56), (-half + 0.10, 0.56), (half - 0.10, 0.56))
    ):
        b.place(f"Hub{'FR'[i // 2]}{'LR'[i % 2]}", x, R, z)
    b.place("Fruit", 0, y + 0.012, -0.17)
    b.wheels = dict(Wheel=wheel(0.036, 28))
    return b


def drum(b, x, z, seed):
    """An oil drum, painted once in red and white."""
    b.at(x, 0, z, ry=seed * 77)
    bulge = lambda y: 0.283 + 0.008 * (abs(y - 0.29) < 0.016) + 0.008 * (abs(y - 0.58) < 0.016)
    worn = lambda tone: (
        lambda q, n, uv: np.array([tone]) * (0.86 + 0.18 * noise(q, 9.0, seed)[:, None])
    )
    red, white = (0.66, 0.15, 0.11), (0.84, 0.81, 0.74)
    for i in range(4):
        ys = np.linspace(0.012 + 0.212 * i, 0.224 + 0.212 * i, 9)
        b.lathe([(bulge(y), y) for y in ys], worn((red, white)[i % 2]), "canvas", seg=24, bend=40)
    b.lathe([(0, 0), (0.27, 0), (0.283, 0.012)], worn(red), "canvas", seg=24)
    lid = [(0.283, 0.860), (0.285, 0.868), (0.272, 0.872), (0.265, 0.850), (0, 0.848)]
    b.lathe(lid, worn((0.42, 0.24, 0.17)), "canvas", seg=24, bend=30)
    b.at()


def barrier(b, z, turn, x0, x1):
    """Striped boards on two trestles."""
    c, w = (x0 + x1) / 2, x1 - x0
    t = np.radians(turn)
    at = lambda u, y, d=0.0: [
        c + u * np.cos(t) + d * np.sin(t),
        y,
        z - u * np.sin(t) + d * np.cos(t),
    ]
    n = 11
    for y, h in ((0.98, 0.20), (0.56, 0.14)):
        for i in range(n):
            tone = np.array([[0.70, 0.14, 0.10], [0.86, 0.84, 0.78]][i % 2])
            worn = lambda q, m, uv, tone=tone: tone * (0.90 + 0.14 * noise(q, 8.0)[:, None])
            b.at(*at((i + 0.5) * w / n - w / 2, y - h / 2), ry=turn)
            b.box(w / n, h, 0.022, worn, "canvas", r=0.0015, crisp=2)
        b.at()
    for u in (-w / 2 + 0.22, w / 2 - 0.22):
        for d in (-0.26, 0.26):
            b.tube([at(u, 1.10, d * 0.06), at(u, 0.0, d)], 0.017, "5e6164", "steel", sides=7)
        b.tube([at(u, 0.30, -0.19), at(u, 0.30, 0.19)], 0.011, "5e6164", "steel", sides=6)


def works():
    """8.4 m along z and 2.5 m wide, the kerb at the left, x = -1.25."""
    b = Build("Works", reach=0.6)
    # Broken asphalt and wet clay, heaped higher towards the kerb.
    n, m = 46, 104
    s, t = np.meshgrid(np.linspace(-1, 1, n), np.linspace(-1, 1, m))
    x, z = -0.05 + 1.02 * s, 0.15 + 2.95 * t
    edge = np.clip(1.0 - np.maximum(np.abs(s) ** 3.0, np.abs(t) ** 7.0) * (1 + 0.0 * s), 0, 1)
    q = np.stack([x, 0 * x, z], 2)
    lump = noise(q, 1.5, 3) * 0.5 + noise(q, 4.0, 5) * 0.28 + noise(q, 11.0, 7) * 0.14
    heap = 0.62 * np.exp(-(((x + 0.42) / 0.50) ** 2) - ((z - 1.35) / 0.95) ** 2)
    heap = heap + 0.34 * np.exp(-(((x + 0.30) / 0.55) ** 2) - ((z + 1.30) / 0.80) ** 2)
    y = -0.02 + np.minimum(edge * 3, 1) ** 0.8 * (
        0.055 + heap * (1 + 0.45 * lump) + 0.075 * (lump + 0.35).clip(0)
    )
    x = x + 0.05 * noise(q, 3.0, 9) * (1 - edge)
    z = z + 0.12 * noise(q, 2.0, 12) * (1 - edge)

    def clay(p, normal, uv):
        k = 0.5 + 0.5 * noise(p, 2.2, 21)[:, None]
        fine = 0.5 + 0.5 * noise(p, 34.0, 22)[:, None]
        c = np.array([[0.36, 0.26, 0.17]]) * k + np.array([[0.46, 0.38, 0.29]]) * (1 - k)
        return c * (0.72 + 0.42 * fine)

    b.grid(np.stack([x, y, z], 2), clay, "canvas")
    rng = np.random.default_rng(8)
    # Slabs of the old road, cobbles, and gravel round them.
    for i in range(46):
        big = i < 13
        u, v = rng.uniform(-0.95, 0.85), rng.uniform(-2.8, 2.9)
        r = rng.uniform(0.11, 0.22) if big else rng.uniform(0.025, 0.07)
        k = int(np.argmin((x - u) ** 2 + (z - v) ** 2))
        h = max(0.0, y.flat[k])
        b.at(
            x.flat[k],
            h + (0.01 if big else r * 0.2),
            z.flat[k],
            rx=rng.uniform(-24, 24),
            ry=rng.uniform(0, 360),
            rz=rng.uniform(-24, 24),
        )
        grey = rng.uniform(0.75, 1.15) * np.array(
            [0.23, 0.225, 0.22] if big else [0.44, 0.42, 0.39]
        )
        if big:
            corners = np.sort(rng.uniform(0, 2 * np.pi, 6))
            rim = np.stack(
                [np.sin(corners) * r, 0 * corners, np.cos(corners) * r * 0.8], 1
            ) * rng.uniform(0.8, 1.15, (6, 1))
            rim = np.vstack([rim, rim[:1]])
            up = rim * 0.93 + [0, rng.uniform(0.05, 0.08), 0]
            b.grid(np.stack([rim, up]), tuple(grey * 1.5), "canvas", crease=20)
            b.grid(np.stack([up, up * 0 + up.mean(0)]), tuple(grey), "canvas")
        else:
            b.ball(
                r,
                r * 0.7,
                r * 0.85,
                tuple(grey),
                "canvas",
                sides=8,
                rings=5,
                lumps=0.25,
                scale=9,
                seed=i,
            )
    b.at()
    # New pipes waiting to go down, a shovel left standing in the heap.
    for i, (u, h) in enumerate(((0.72, 0.075), (0.88, 0.075), (0.80, 0.205))):
        b.tube(
            [[u, h + 0.03, -2.0 + 0.10 * i], [u + 0.03, h + 0.03, 0.9 + 0.10 * i]],
            0.075,
            "3f4448",
            "plastic",
            sides=16,
            caps=False,
        )
        b.tube(
            [[u, h + 0.03, -2.0 + 0.10 * i], [u + 0.03, h + 0.03, 0.9 + 0.10 * i]],
            0.066,
            "101112",
            "dark",
            sides=14,
            caps=False,
        )
    b.tube([[-0.36, 0.52, 1.30], [-0.06, 1.62, 1.02]], [0.017, 0.015], "a5804f", "canvas", sides=8)
    b.tube([[-0.14, 1.64, 1.02], [0.02, 1.60, 1.02]], 0.014, "a5804f", "canvas", sides=7)
    barrier(b, -3.85, 6, -1.15, 1.15)
    barrier(b, 3.80, -5, -1.15, 1.15)
    for i, (u, v) in enumerate(((0.92, -3.05), (0.95, 1.72), (0.93, 3.02))):
        drum(b, u, v, i + 1)
    # A rope with rags from drum to drum.
    for a, c in (((0.92, -3.05), (0.95, 1.72)), ((0.95, 1.72), (0.93, 3.02))):
        s = np.linspace(0, 1, 24)
        long = c[1] - a[1]
        rope = np.stack(
            [
                a[0] + (c[0] - a[0]) * s + 0.10,
                0.90 - 0.30 * long / 4.8 * 4 * s * (1 - s),
                a[1] + long * s,
            ],
            1,
        )
        b.tube(rope, 0.006, "c9b27a", "canvas", sides=5)
        for k in range(2, 23, 3):
            p = rope[k]
            w = 0.05
            rag = np.array(
                [
                    [p, p + [0, 0, 2 * w]],
                    [p + [0.004, -0.17, 0.02], p + [0.006, -0.15, 0.02 + 2 * w]],
                ]
            )
            b.grid(rag[::-1], (RED, WHITE)[k % 2], "canvas", both=True)
    # Men at work: the red triangle on its stand, facing whoever comes from behind (towards +z).
    z0 = 4.02
    b.tube([[0.55, 0.0, z0 + 0.02], [0.55, 1.95, z0 - 0.02]], 0.021, "8b8f92", "steel", sides=8)
    for d in (-0.24, 0.24):
        b.tube([[0.55, 0.42, z0], [0.55 + d, 0.0, z0 - 0.10]], 0.013, "8b8f92", "steel", sides=6)
    tri = lambda r, d: np.array(
        [[0.55 + np.sin(a) * r, 1.60 + np.cos(a) * r, z0 + d] for a in np.radians([0, 120, 240])]
    )
    middle = np.array([0.55, 1.60, 0])
    for r, d, c in ((0.40, 0.026, RED), (0.29, 0.029, "e9e6dc")):
        p = tri(r, d)
        ring = np.vstack([p, p[:1]])
        b.grid(np.stack([ring, np.broadcast_to(middle + [0, 0, z0 + d], ring.shape)]), c, "lacquer")
    p = tri(0.40, 0.022)
    ring = np.vstack([p, p[:1]])
    b.grid(
        np.stack([ring, np.broadcast_to(middle + [0, 0, z0 + 0.022], ring.shape)]),
        "7c8083",
        "steel",
        flip=True,
    )
    man = lambda line, r: b.tube(
        [[0.55 + u, 1.60 + v, z0 + 0.031] for u, v in line],
        r,
        "141414",
        "plastic",
        sides=6,
        flat=0.2,
    )
    man([(0.01, 0.10), (-0.03, 0.01)], 0.020)
    man([(-0.03, 0.01), (0.03, -0.05), (0.02, -0.12)], 0.015)
    man([(-0.03, 0.01), (-0.06, -0.06), (-0.08, -0.12)], 0.015)
    man([(0.01, 0.08), (0.05, 0.03), (0.09, 0.02)], 0.011)
    man([(0.00, 0.05), (0.13, -0.09)], 0.007)
    b.at(0.565, 1.745, z0 + 0.031)
    b.ball(0.022, 0.022, 0.004, "141414", "plastic", sides=12, rings=6)
    b.at()
    return b


def podium():
    """The round step a traffic policeman stands on in the middle of a chowk."""
    b = Build("Podium", reach=0.4)
    rough = lambda tone, seed: (
        lambda q, n, uv: np.array([tone]) * (0.84 + 0.2 * noise(q, 6.0, seed)[:, None])
    )
    r, h, n = 0.70, 0.24, 14
    for i in range(n):
        a = np.linspace(i, i + 1, 5) * 2 * np.pi / n
        tone = rough(((0.66, 0.15, 0.11), (0.84, 0.81, 0.74))[i % 2], i)
        ring = lambda q, y, a=a: np.stack([np.sin(a) * q, np.full(5, y), np.cos(a) * q], 1)
        rows = [ring(r, -0.10), ring(r, h - 0.02), ring(r - 0.006, h - 0.006), ring(r - 0.02, h)]
        b.grid(np.stack(rows), tone, "canvas", crease=60)
    b.disc(r - 0.02, h, rough((0.50, 0.49, 0.46), 40), "canvas", seg=42)
    return b


if __name__ == "__main__":
    import sys

    for one, name in ((thela, "Thela"), (works, "Works"), (podium, "Podium")):
        one().save(f"{sys.argv[1]}/{name}.glb", middle=3500, far=600)

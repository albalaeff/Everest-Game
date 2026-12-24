"""Cloth, clothes and a tailor's tools."""

import numpy as np
from form import Good, curve, rgb, smooth

INK, STEEL, BRASS, WHITE = "1c1e21", "c9cdcf", "c89a45", "f1efe8"
REPEAT = 0.2


def bolt_roll():
    """A roll of cloth on its card tube, lying across the shelf, its end turned out."""
    g = Good("bolt_roll")
    r, l = 0.058, 0.46

    def ring(a, k):
        return np.sin(a) * r * k, r + np.cos(a) * r * k

    a = np.linspace(0, 2 * np.pi, 41)
    u = np.linspace(-0.5, 0.5, 9)[:, None]
    z, y = ring(a[None], 1 + 0.012 * np.sin(3 * a + 20 * u) * np.cos(a))
    p = np.stack([np.broadcast_to(u * l, z.shape), np.maximum(y, 0.0008), z], 2)
    uv = np.stack(
        [np.broadcast_to((u * l) / REPEAT, z.shape), np.broadcast_to(a * r / REPEAT, z.shape)], 2
    )
    g.grid(p, "ffffff", "cloth", uv=uv, wrap=True, dye=True, print_="cloth")

    def layers(p, _n, _uv):
        q = p[:, [1, 2]] - [r, 0]
        k = np.hypot(*q.T) / 0.0042 + np.arctan2(q[:, 1], q[:, 0]) / (2 * np.pi)
        return rgb("ffffff") * (0.45 + 0.5 * smooth(0.05, 0.3, np.abs(k % 1 - 0.5)))[:, None]

    for s in (-1, 1):
        k = np.linspace(1, 0.27, 22)[:, None]
        z, y = ring(a[None], k)
        wave = 0.0022 * np.sin(k * 60) + 0.0015 * np.sin(4 * a[None])
        g.grid(
            np.stack([s * (l / 2 + wave - 0.002), y, z], 2),
            layers,
            "cloth",
            wrap=True,
            flip=s < 0,
            dye=True,
        )
        z, y = ring(a[None], np.array([[0.27], [0.22]]))
        g.grid(
            np.stack([np.full_like(z, s * l / 2 + s * 0.004), y, z], 2),
            "a98a5c",
            "paper",
            wrap=True,
            flip=s < 0,
        )
        z, y = ring(a[None], np.array([[0.22], [0.001]]))
        g.grid(
            np.stack([np.full_like(z, s * l / 2 - s * 0.03), y, z], 2),
            "2a2018",
            "paper",
            wrap=True,
            flip=s < 0,
        )
    # The loose edge along the front.
    g.sheet(
        lambda u, v: (
            (u - 0.5) * l * 0.998,
            r + np.cos(1.15 + v * 0.75) * r * (1.02 + 0.03 * v),
            np.sin(1.15 + v * 0.75) * r * (1.02 + 0.05 * v),
        ),
        14,
        4,
        "ffffff",
        "cloth",
        uv=lambda u, v: np.stack([u * l / REPEAT, v * 0.22], 2),
        dye=True,
        both=True,
        print_="cloth",
    )
    return g


def bolt_flat():
    """Cloth wound flat on a board, standing on the shelf like a book."""
    g = Good("bolt_flat")
    w, h, d = 0.062, 0.34, 0.24
    n = 40
    a = np.linspace(0, 2 * np.pi, n + 1)
    e = 7
    sx = np.sign(np.sin(a)) * np.abs(np.sin(a)) ** (2 / 2.6)
    sy = np.sign(np.cos(a)) * np.abs(np.cos(a)) ** (2 / e)
    run = np.r_[0, np.cumsum(np.hypot(np.diff(sx * w / 2), np.diff(sy * d / 2)))]
    v = np.linspace(0, 1, 7)[:, None]
    puff = 1 + 0.03 * np.sin(v * 5 + 2 * a) + 0.02 * np.sin(11 * a)
    p = np.stack(
        [
            sx * w / 2 * puff,
            np.broadcast_to(v * h, (7, n + 1)),
            np.broadcast_to(sy * d / 2, (7, n + 1)),
        ],
        2,
    )
    uv = np.stack(np.broadcast_arrays(run / REPEAT, (1 - v) * h / REPEAT), 2)
    g.grid(p, "ffffff", "cloth", uv=uv, wrap=True, dye=True, print_="cloth")

    def layers(q, _n, _uv):
        k = np.maximum(np.abs(q[:, 0] / (w / 2)), np.abs(q[:, 2] / (d / 2)) - 0.2)
        return rgb("ffffff") * (0.4 + 0.55 * np.abs(np.sin(k * 26)))[:, None]

    k = np.linspace(1, 0.16, 12)[:, None]
    top = np.stack(
        [
            sx * w / 2 * k * puff[-1],
            np.full((12, n + 1), h) + 0.0015 * np.sin(k * 50),
            np.where(k > 0.17, sy * d / 2 * (1 - 0.06 * (1 - k)), sy * d / 2 * 0.94),
        ],
        2,
    )
    g.grid(top, layers, "cloth", wrap=True, dye=True)
    g.at(0, h - 0.004, 0).box(0.007, 0.012, d * 0.93, "b99b6a", "paper", r=0.001).at()
    return g


def folded(name, w, h, d, stuff, layers, print_=None, seed=0, colour="ffffff"):
    def make():
        return Good(name).folded(
            w, h, d, colour, stuff, layers=layers, print_=print_, seed=seed, dye=True
        )

    return make


def shawl_hang():
    """A fringed shawl draped double over a rail. Hangs from y = 0."""
    g = Good("shawl_hang", hangs=True, reach=0.08)
    w, h = 0.36, 0.86

    def drape(side):
        def at(u, v):
            x = u - 0.5
            y = -h * (1 - 0.06 * (side < 0)) * v
            gather = 0.86 + 0.14 * smooth(0, 0.5, v)
            fold = (
                0.016 * np.sin(u * 23 + 1.2 * side + 0.8 * v) + 0.006 * np.sin(u * 51 + 2 * v)
            ) * (0.45 + 0.55 * smooth(0, 0.6, v))
            return (
                x * w * gather,
                y + 0.004 * np.sin(u * 12) * v,
                side * (0.0135 + 0.014 * smooth(0, 0.12, v)) + fold,
            )

        return at

    for side in (1, -1):
        g.sheet(
            drape(side),
            44,
            12,
            "ffffff",
            "cloth",
            uv=lambda u, v: np.stack([u * w * 1.25 / REPEAT, v * h / REPEAT + 0.72], 2),
            dye=True,
            print_="cloth",
            flip=side < 0,
            both=True,
        )
    g.sheet(
        lambda u, v: (
            (u - 0.5) * w * 0.86,
            0.0135 * np.sin(v * np.pi) + 0.001,
            np.cos(v * np.pi) * 0.0135 + 0.007 * np.sin(u * 23 + 1.2),
        ),
        30,
        6,
        "ffffff",
        "cloth",
        uv=lambda u, v: np.stack([u * w * 1.25 / REPEAT, v * 0.2], 2),
        dye=True,
        print_="cloth",
        flip=True,
    )
    k = np.linspace(0, 1, 38)
    x, y, z = drape(1)(k, np.ones_like(k))
    for a, b, c in zip(x, y, z, strict=True):
        g.tube(
            [(a, b + 0.002, c), (a + 0.001, b - 0.055, c + 0.002)],
            [0.0017, 0.001],
            "ffffff",
            "cloth",
            sides=3,
            caps=False,
            dye=True,
        )
    return g


def shirt():
    """A kurta on a hanger: placket, buttons, band collar, side slits. Hangs from y = 0."""
    g = Good("shirt", hangs=True, reach=0.08)
    ys = -np.array([0.1, 0.125, 0.16, 0.24, 0.42, 0.62, 0.86])
    ws = np.array([0.062, 0.115, 0.19, 0.212, 0.205, 0.225, 0.25])
    ds = np.array([0.045, 0.05, 0.05, 0.062, 0.058, 0.056, 0.055])

    def torso(a, t):
        y = -0.86 + 0.76 * t
        w, d = np.interp(-y, -ys, ws), np.interp(-y, -ys, ds)
        k = 1 / (np.abs(np.sin(a)) ** 2.3 + np.abs(np.cos(a)) ** 2.3) ** (1 / 2.3)
        x, z = np.sin(a) * k, np.cos(a) * k
        low = smooth(-0.2, -0.75, y)
        fold = low * (
            0.017 * np.sin(x * 11 + 0.7) + 0.007 * np.sin(x * 25 + 5 * y)
        ) + 0.004 * np.sin(x * 7 + y * 26) * (1 - low)
        return x * w, y, z * d + fold * np.sign(np.cos(a)) * np.abs(np.cos(a)) ** 0.4

    cloth = dict(dye=True, print_="cloth")
    g.form(torso, 60, 22, "ffffff", "cloth", **cloth)
    q = g.parts[-1]
    q["uv"] = np.stack([q["p"][:, 0] * 1.3 / REPEAT + 0.5, -q["p"][:, 1] / REPEAT], 1)
    g.form(
        lambda a, t: (np.sin(a) * 0.23 * (1 - t), -0.855 + 0.02 * t, np.cos(a) * 0.052 * (1 - t)),
        20,
        2,
        "2a2420",
        "cloth",
        flip=True,
    )
    for s in (-1, 1):
        line = curve(
            [
                (s * 0.14, -0.165, 0),
                (s * 0.215, -0.235, 0.006),
                (s * 0.258, -0.4, 0.018),
                (s * 0.27, -0.6, 0.034),
            ],
            20,
        )
        run = np.linspace(0, 1, 20)
        g.tube(
            line,
            np.interp(run, [0, 0.15, 0.5, 1], [0.03, 0.06, 0.05, 0.047])
            + 0.0022 * np.sin(run * 60),
            "ffffff",
            "cloth",
            sides=14,
            flat=0.62,
            **cloth,
        )
        for part in g.parts[-3:]:
            if len(part["p"]) == 20 * 15:
                part["uv"] = part["uv"] / REPEAT
        end = line[-1]
        g.tube(
            [end + [0, 0.02, 0], end - [0, 0.006, -0.001]],
            0.0485,
            "ffffff",
            "cloth",
            sides=14,
            flat=0.64,
            dye=True,
        )
    g.form(
        lambda a, t: (
            np.sin(a) * (0.064 - 0.004 * t),
            -0.108 + 0.034 * t,
            np.cos(a) * (0.05 - 0.004 * t) + 0.003,
        ),
        24,
        3,
        "ffffff",
        "cloth",
        dye=True,
    )
    g.form(
        lambda a, t: (
            np.sin(a) * 0.0595 * (1 - t),
            -0.076 - 0.02 * t,
            np.cos(a) * 0.0455 * (1 - t) + 0.003,
        ),
        18,
        2,
        "2a2420",
        "cloth",
    )
    y = np.linspace(-0.105, -0.4, 14)
    z = np.interp(-y, -ys, ds) + 0.0045 + 0.004 * np.sin(y * 26)
    g.grid(
        np.stack([np.stack([0 * y + s, y, z], 1) for s in (0.0145, -0.0145)], 1),
        "ffffff",
        "cloth",
        dye=True,
    )
    for k in range(5):
        g.at(
            0,
            -0.125 - 0.058 * k,
            np.interp(0.125 + 0.058 * k, -ys, ds)
            + 0.0065
            + 0.004 * np.sin((-0.125 - 0.058 * k) * 26),
            rx=90,
        ).lathe(
            [(0.0055, 0), (0.0055, 0.0012), (0.004, 0.0018), (0.0001, 0.001)],
            "e9dcc0",
            "glaze",
            seg=10,
        ).at()
    g.tube(
        curve(
            [
                (0, -0.07, 0),
                (0, -0.045, 0),
                (0.017, -0.032, 0),
                (0.015, -0.008, 0),
                (0, 0, 0),
                (-0.013, -0.009, 0),
            ],
            18,
        ),
        0.0019,
        STEEL,
        "chrome",
        sides=7,
    )
    return g


def spool(name, h, r, cone):
    """Thread wound on a reel, or on an industrial cone."""

    def make():
        g = Good(name)
        if cone:
            g.lathe(
                [(0.0001, 0), (r, 0), (r, 0.003), (r * 0.93, 0.004)], "e9e3d2", "plastic", seg=22
            )
            n = 16
            y = np.linspace(0.004, h * 0.9, n)
            rr = r * (0.95 - 0.42 * y / h)
            g.lathe(
                np.c_[rr + 0.0004 * (np.arange(n) % 2), y],
                "ffffff",
                "cloth",
                seg=22,
                bend=90,
                dye=True,
                value=900,
            )
            g.lathe(
                [
                    (rr[-1], y[-1]),
                    (r * 0.34, h * 0.915),
                    (r * 0.3, h),
                    (r * 0.2, h),
                    (0.0001, h * 0.95),
                ],
                "e9e3d2",
                "plastic",
                seg=18,
                bend=60,
            )
        else:
            g.lathe(
                [(0.0001, 0), (r, 0), (r, 0.0025), (r * 0.8, 0.005)], "e9e3d2", "plastic", seg=14
            )
            n = 10
            y = np.linspace(0.005, h - 0.005, n)
            g.lathe(
                np.c_[r * 0.86 + 0.0004 * (np.arange(n) % 2), y],
                "ffffff",
                "cloth",
                seg=14,
                bend=90,
                dye=True,
                value=900,
            )
            g.lathe(
                [
                    (r * 0.8, h - 0.005),
                    (r, h - 0.0025),
                    (r, h),
                    (r * 0.3, h),
                    (r * 0.28, h - 0.004),
                    (0.0001, h - 0.004),
                ],
                "e9e3d2",
                "plastic",
                seg=14,
            )
        return g

    return make


def scissors():
    """Tailor's shears, lying open a little."""
    g = Good("scissors")
    for s in (-1, 1):
        g.at(0, 0.006 + 0.0022 * (s > 0), 0, rx=-90, ry=s * 6)
        g.plate(
            [
                (-0.0085, -0.02),
                (0.0085, -0.02),
                (0.0105, 0.01),
                (0.0095, 0.07),
                (0.001, 0.14),
                (-0.0065, 0.07),
                (-0.0085, 0.01),
            ],
            0.0028,
            STEEL,
            "steel",
            bevel=0.0009,
        )
        g.at(0, 0.0055 + 0.0022 * (s > 0), 0, ry=s * 6)
        g.tube([(0, 0, 0.018), (-s * 0.008, 0.001, 0.04)], 0.007, INK, "enamel", sides=8, flat=0.6)
        loop = [
            (
                -s * (0.026 + np.sin(a) * (0.021 if s > 0 else 0.018)),
                0.001,
                0.072 + np.cos(a) * (0.036 if s > 0 else 0.026),
            )
            for a in np.linspace(0, 2 * np.pi, 21)
        ]
        g.tube(loop, 0.0052, INK, "enamel", sides=8, caps=False)
    g.at(0, 0.0085, 0).lathe(
        [(0.0062, 0), (0.0055, 0.0025), (0.0001, 0.003)], BRASS, "brass", seg=12
    )
    return g.at()


def tape():
    """A tape measure, half unrolled."""
    g = Good("tape")
    a = np.linspace(0, 5 * 2 * np.pi, 120)
    r = 0.012 + 0.0019 * a / (2 * np.pi) * 1.6
    coil = np.stack([np.sin(a) * r, 0 * a, np.cos(a) * r], 1)
    tail = curve(
        [
            coil[-1],
            coil[-1] + [0.03, 0, 0.012],
            coil[-1] + [0.08, 0, 0.0],
            coil[-1] + [0.13, 0, 0.022],
            coil[-1] + [0.2, 0, 0.014],
        ],
        40,
    )[1:]
    line = np.vstack([coil, tail])
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    v = np.linspace(0, 1, 4)[:, None, None]
    p = line[None] + v * [0, 0.018, 0]

    def marks(q, _n, uv):
        near = np.abs((uv[:, 0] / 0.01 + 0.5) % 1 - 0.5) < 0.3
        c = np.tile(rgb("f0c93a"), (len(q), 1))
        c[near & (uv[:, 1] < 0.5)] = rgb("2a2622")
        return c

    g.grid(
        p, marks, "plastic", uv=np.stack(np.broadcast_arrays(run[None], v[..., 0]), 2), both=True
    )
    g.at(line[-1][0], 0, line[-1][2]).box(0.004, 0.018, 0.0022, STEEL, "chrome", r=0.0006)
    return g.at()


def iron():
    """A heavy electric iron standing on its heel plate."""
    g = Good("iron")
    n = 33
    a = np.linspace(0, 2 * np.pi, n)
    z = np.cos(a) * 0.115
    x = np.sin(a) * 0.058 * np.clip((0.125 - z) / 0.12, 0, 1) ** 0.55

    def ring(k, y):
        return np.stack([x * k, 0 * a + y, z * k], 1)

    g.grid(
        np.stack(
            [ring(0.001, 0.0), ring(0.98, 0.0), ring(1, 0.003), ring(1, 0.011), ring(0.97, 0.013)]
        ),
        STEEL,
        "chrome",
        wrap=True,
    )
    g.grid(
        np.stack(
            [
                ring(0.93, 0.013),
                ring(0.9, 0.03),
                ring(0.8, 0.052),
                ring(0.6, 0.066),
                ring(0.001, 0.07),
            ]
        ),
        "ffffff",
        "enamel",
        wrap=True,
        dye=True,
    )
    g.tube(
        curve(
            [
                (0, 0.06, -0.08),
                (0, 0.105, -0.085),
                (0, 0.127, -0.05),
                (0, 0.127, 0.02),
                (0, 0.112, 0.055),
                (0, 0.06, 0.06),
            ],
            26,
        ),
        [0.012, 0.013, 0.0145, 0.0145, 0.013, 0.012],
        INK,
        "plastic",
        sides=12,
    )
    g.at(0, 0.069, -0.005).lathe(
        [(0.021, 0), (0.021, 0.009), (0.018, 0.012), (0.0001, 0.012)],
        INK,
        "plastic",
        seg=30,
        wide=lambda b, _y: 1 + 0.03 * np.sign(np.sin(b * 10)),
    )
    g.at().tube(
        curve(
            [
                (0, 0.1, -0.09),
                (0.01, 0.1, -0.125),
                (0.05, 0.02, -0.15),
                (0.09, 0.005, -0.1),
                (0.12, 0.005, -0.02),
            ],
            20,
        ),
        0.0042,
        "3a3430",
        "cloth",
        sides=6,
    )
    return g


def sewing():
    """A black treadle-type machine with gold transfers, a handwheel and its wooden base."""
    g = Good("sewing", reach=0.14)
    g.box(0.46, 0.055, 0.21, "7b4a28", "wood", r=0.006, seg=2)
    g.at(0, 0.055, 0).box(0.42, 0.012, 0.175, INK, "enamel", r=0.004, seg=2)
    enamel = lambda p, n, uv: rgb("15161a")
    g.at()
    g.tube(
        curve(
            [
                (0.15, 0.066, 0),
                (0.15, 0.13, 0),
                (0.148, 0.2, 0),
                (0.12, 0.262, 0),
                (0.05, 0.275, 0),
                (-0.06, 0.268, 0),
                (-0.15, 0.268, 0),
                (-0.172, 0.262, 0),
            ],
            44,
        ),
        [0.047, 0.038, 0.034, 0.037, 0.034, 0.031, 0.033, 0.031],
        enamel,
        "enamel",
        sides=22,
    )
    g.at(-0.17, 0.168, 0).box(0.044, 0.125, 0.056, enamel, "enamel", r=0.012, seg=3)
    g.at(-0.193, 0.18, 0).box(0.004, 0.1, 0.046, STEEL, "chrome", r=0.0015)
    g.at().tube([(-0.17, 0.17, 0), (-0.17, 0.115, 0)], 0.004, STEEL, "chrome", sides=8)
    g.tube([(-0.17, 0.12, 0), (-0.17, 0.07, 0)], [0.0014, 0.0008], STEEL, "chrome", sides=6)
    g.at(-0.17, 0.0675, 0).box(0.05, 0.0022, 0.07, STEEL, "chrome", r=0.0006)
    g.at(-0.17, 0.0705, 0.004).box(0.016, 0.003, 0.034, STEEL, "chrome", r=0.001)
    g.at(0.2, 0.232, 0, rz=-90)
    g.lathe(
        [
            (0.0001, -0.01),
            (0.02, -0.01),
            (0.022, 0.0),
            (0.05, 0.002),
            (0.062, -0.003),
            (0.067, 0.002),
            (0.067, 0.014),
            (0.062, 0.019),
            (0.05, 0.013),
            (0.024, 0.013),
            (0.022, 0.022),
            (0.0001, 0.023),
        ],
        STEEL,
        "chrome",
        seg=36,
    )
    g.at(0.095, 0.306, 0).lathe(
        [(0.0022, -0.02), (0.0022, 0.045), (0.0001, 0.046)], STEEL, "chrome", seg=8
    )
    g.copy(spool("s", 0.036, 0.0135, False)(), 0.095, 0.307, 0)
    g.at().tube(
        curve(
            [
                (0.108, 0.325, 0),
                (0.0, 0.318, 0.012),
                (-0.11, 0.305, 0.03),
                (-0.165, 0.27, 0.035),
                (-0.17, 0.12, 0.012),
                (-0.17, 0.08, 0),
            ],
            24,
        ),
        0.0006,
        "c4281f",
        "cloth",
        sides=4,
    )
    g.at(-0.17, 0.235, 0.029, rx=90).lathe(
        [(0.0001, 0), (0.013, 0), (0.0135, 0.004), (0.009, 0.006), (0.006, 0.014), (0.0001, 0.015)],
        STEEL,
        "chrome",
        seg=18,
    )
    g.at(-0.148, 0.292, 0).lathe(
        [(0.009, 0), (0.01, 0.01), (0.007, 0.016), (0.0001, 0.017)], STEEL, "chrome", seg=16
    )
    # Gold transfers along the arm and the bed.
    for k in range(15):
        x = -0.125 + 0.0145 * k
        g.at(x, 0.273 + 0.004 * np.sin(k * 0.45), 0.0325, rz=45).box(
            0.0062, 0.0062, 0.0016, "d8a93a", "brass", r=0.0004
        )
    for x0, z0, w, d in ((-0.02, 0.078, 0.3, 0.0018), (-0.02, 0.06, 0.3, 0.0008)):
        g.at(x0, 0.0668, z0).box(w, 0.0008, d, "d8a93a", "brass", r=0.0002)
    for x in (-0.17, 0.07):
        g.at(x + 0.05, 0.0672, 0.069, ry=45).box(0.008, 0.0008, 0.008, "d8a93a", "brass", r=0.0002)

    # Work under the needle.
    def work(u, v):
        x, z = -0.17 + (u - 0.55) * 0.2, 0.17 - v * 0.24
        drop = smooth(0.1, 0.19, z)
        return (
            x,
            0.0715
            + 0.0035 * np.sin(u * 14 + v * 4) * (np.abs(x + 0.17) > 0.02)
            - drop * 0.085
            + 0.002,
            z - 0.02 * drop,
        )

    g.at().sheet(
        work,
        24,
        18,
        "ffffff",
        "cloth",
        uv=lambda u, v: np.stack([u, v * 1.2], 2),
        dye=True,
        print_="cloth",
        both=True,
    )
    return g


def dummy():
    """A tailor's dummy in canvas on a turned stand, wearing the start of a waistcoat."""
    g = Good("dummy", reach=0.2)
    for k in range(3):
        a = np.radians(120 * k + 60)
        g.tube(
            curve(
                [
                    (0, 0.16, 0),
                    (np.sin(a) * 0.08, 0.12, np.cos(a) * 0.08),
                    (np.sin(a) * 0.17, 0.02, np.cos(a) * 0.17),
                    (np.sin(a) * 0.2, 0.012, np.cos(a) * 0.2),
                ],
                14,
            ),
            [0.018, 0.017, 0.013, 0.012],
            "6d4022",
            "wood",
            sides=9,
        )
    g.lathe(
        [
            (0.014, 0.12),
            (0.022, 0.15),
            (0.016, 0.2),
            (0.016, 0.5),
            (0.024, 0.53),
            (0.016, 0.56),
            (0.016, 0.76),
        ],
        "6d4022",
        "wood",
        seg=16,
        value=2,
    )
    ys = [0.74, 0.76, 0.86, 0.98, 1.08, 1.2, 1.3, 1.38, 1.42, 1.45, 1.5]
    ws = [0.15, 0.165, 0.178, 0.142, 0.14, 0.165, 0.182, 0.178, 0.12, 0.062, 0.056]
    ds = [0.1, 0.112, 0.122, 0.098, 0.1, 0.122, 0.112, 0.085, 0.07, 0.056, 0.054]

    def bust(k, y0, y1):
        def at(a, t):
            y = y0 + (y1 - y0) * t
            w, d = np.interp(y, ys, ws) + k, np.interp(y, ys, ds) + k
            return (
                np.sin(a) * w,
                y,
                np.cos(a) * d
                + 0.012
                * np.exp(-(((y - 1.22) / 0.08) ** 2))
                * (np.cos(a) > 0)
                * np.abs(np.sin(2 * a)),
            )

        return at

    g.form(bust(0, 0.74, 1.5), 40, 36, "d8c7a2", "cloth", value=500)
    g.at(0, 1.5, 0).lathe(
        [
            (0.055, 0),
            (0.054, 0.012),
            (0.03, 0.02),
            (0.012, 0.022),
            (0.015, 0.036),
            (0.009, 0.048),
            (0.0001, 0.05),
        ],
        "6d4022",
        "wood",
        seg=22,
        value=2,
    )
    g.at(0, 0.735, 0).lathe(
        [(0.0001, 0), (0.15, 0.004)],
        "6d4022",
        "wood",
        seg=24,
        wide=lambda a, y: 1 - 0.32 * np.abs(np.cos(a)),
    )
    a0 = 0.16
    for s in (-1, 1):

        def side(u, v, s=s):
            a = s * (a0 * smooth(1.0, 0.62, v) * 0.4 + 0.06 + u * 2.0)
            top = 1.4 - 0.12 * smooth(0.5, 0.95, u) - 0.1 * (1 - smooth(0, 0.28, u))
            y = 0.86 + (top - 0.86) * v
            x, yy, z = bust(0.006 + 0.002, 0, 1)(a, y)
            return x, yy, z

        g.at().sheet(
            side,
            18,
            18,
            "ffffff",
            "cloth",
            uv=lambda u, v: np.stack([u * 1.8, (1 - v) * 2.6], 2),
            dye=True,
            print_="cloth",
            flip=s < 0,
            both=True,
        )
    for k in range(4):
        y = 0.93 + 0.07 * k
        g.at(0.018, y, np.interp(y, ys, ds) + 0.0115, rx=90).lathe(
            [(0.0065, 0), (0.006, 0.002), (0.0001, 0.0022)], "2a2018", "plastic", seg=10
        )
    return g.at()


def buttons():
    """A partitioned tray of buttons by colour."""
    g = Good("buttons")
    w, d = 0.3, 0.2
    g.box(w, 0.005, d, "8a5b34", "wood", r=0.001)
    for z in (-d / 2 + 0.003, d / 2 - 0.003):
        g.at(0, 0, z).box(w, 0.026, 0.006, "8a5b34", "wood", r=0.001)
    for x in np.linspace(-w / 2 + 0.003, w / 2 - 0.003, 5):
        g.at(x, 0, 0).box(0.005, 0.024, d - 0.01, "8a5b34", "wood", r=0.001, value=2)
    g.at(0, 0, 0).box(w - 0.01, 0.024, 0.005, "8a5b34", "wood", r=0.001)
    rng = np.random.default_rng(12)
    for i in range(4):
        for j in range(2):
            c = ["c4281f", "f0e6cf", "1f5f8a", "e6b422", "2c2f33", "2f7a4a", "8a5b34", "8f3f7a"][
                i * 2 + j
            ]
            for _ in range(15):
                x, z = (
                    (i - 1.5) * 0.0735 + rng.uniform(-0.027, 0.027),
                    (j - 0.5) * 0.094 + rng.uniform(-0.034, 0.034),
                )
                g.at(
                    x,
                    rng.uniform(0.005, 0.014),
                    z,
                    rx=rng.uniform(-28, 28),
                    rz=rng.uniform(-28, 28),
                )
                r = rng.uniform(0.0065, 0.0105)
                g.lathe(
                    [(r, 0), (r, 0.0022), (r * 0.75, 0.0026), (0.0001, 0.0016)],
                    rgb(c) * rng.uniform(0.8, 1.1),
                    "glaze",
                    seg=8,
                )
    return g.at()


GOODS = {
    "bolt_roll": bolt_roll,
    "bolt_flat": bolt_flat,
    "shawl_hang": shawl_hang,
    "shirt": shirt,
    "shawl_fold": folded("shawl_fold", 0.3, 0.036, 0.24, "cloth", 2, "cloth", 1),
    "fleece_fold": folded("fleece_fold", 0.3, 0.055, 0.26, "knit", 2, None, 2),
    "towel_fold": folded("towel_fold", 0.26, 0.04, 0.2, "knit", 2, None, 3),
    "thread": spool("thread", 0.05, 0.0165, False),
    "cone": spool("cone", 0.115, 0.032, True),
    "scissors": scissors,
    "tape": tape,
    "iron": iron,
    "sewing": sewing,
    "dummy": dummy,
    "buttons": buttons,
}

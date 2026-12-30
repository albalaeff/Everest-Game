"""What cars share: wheels, seats, dashboards, mirrors, handles, wipers and plates."""

import numpy as np
from kit import FLIP, Build, block, ellipsoid, noise
from solid import join, less, meet, ramp, ray

# A projector's glass: dark where one looks straight in, bright round the edge.
LENS, RIM = np.array([0.15, 0.18, 0.21]), np.array([0.74, 0.80, 0.86])


def tyre(b, r, rim, wide, tread=1.0, wall="17181a"):
    """A tyre round the x axis: shoulders, bead and two rings on its wall."""
    h = wide / 2
    s = r - rim
    line = [
        (rim - 0.004, h * 0.70),
        (rim + 0.006, h * 0.80),
        (rim + s * 0.20, h * 0.93),
        (rim + s * 0.45, h * 1.0),
        (rim + s * 0.47, h * 1.012),
        (rim + s * 0.52, h * 1.012),
        (rim + s * 0.54, h * 1.0),
        (rim + s * 0.76, h * 0.955),
        (r - 0.013, h * 0.86),
        (r - 0.005, h * 0.79),
        (r - 0.001, h * 0.70),
    ]
    full = [*[(x, -y) for x, y in line], (r, -h * 0.35), (r, 0.0), (r, h * 0.35)]
    full += [(x, y) for x, y in reversed(line)]
    b.at(rz=-90)
    b.lathe(full, wall, "tyre", seg=44, bend=70, value=tread)
    b.at()
    return b


def _outward(b, k):
    """A wheel is turned and lathed about y, then laid on its side: +y becomes +x."""
    b.at(rz=-90)


class Wheel(Build):
    def __init__(self, name, radius):
        super().__init__(name, reach=0.12)
        self.radius = radius


def steel_wheel(r, rim, wide, colour="a9acab", cap="chrome", holes=8, dish=0.02, tread=1.0):
    """A pressed steel wheel with a hub cap, outside towards +x."""
    w = Wheel("Wheel", r)
    tyre(w, r, rim, wide, tread)
    h = wide / 2
    w.at(rz=-90)
    # The barrel, from the inner lip across to the outer one.
    w.lathe(
        [
            (rim + 0.004, h * 0.72),
            (rim + 0.006, h * 0.78),
            (rim, h * 0.82),
            (rim - 0.012, h * 0.74),
            (rim - 0.022, h * 0.35),
            (rim - 0.03, h * 0.1),
        ],
        colour,
        "alloy",
        seg=40,
        flip=True,
        bend=60,
    )
    face = h * 0.35 + dish

    def disc(p):
        q = np.hypot(p[..., 0], p[..., 2])
        y = (
            face
            - 0.02 * ramp(rim * 0.45, rim * 0.75, q)
            + 0.012 * np.exp(-(((q - rim * 0.86) / 0.02) ** 2))
        )
        d = np.abs(p[..., 1] - y) - 0.003
        d = np.maximum(d, q - rim + 0.018)
        a = np.arctan2(p[..., 2], p[..., 0])
        a = (a + np.pi / holes) % (2 * np.pi / holes) - np.pi / holes
        hole = np.hypot(q * np.sin(a), (q * np.cos(a) - rim * 0.71) * 1.3) - rim * 0.09
        return less(d, hole, 0.003)

    w.shape(
        disc,
        (-rim, face - 0.035, -rim),
        (rim, face + 0.02, rim),
        0.0045,
        colour,
        "alloy",
        error=0.0012,
    )
    hub = rim * 0.40
    w.lathe(
        [
            (hub, face - 0.006),
            (hub * 0.98, face + 0.006),
            (hub * 0.9, face + 0.013),
            (hub * 0.82, face + 0.012),
            (hub * 0.55, face + 0.026),
            (hub * 0.3, face + 0.031),
            (0, face + 0.032),
        ],
        "c9ccce" if cap == "chrome" else cap,
        "chrome" if cap == "chrome" else "plastic",
        seg=28,
        bend=50,
        flip=False,
    )
    w.disc(rim, -h * 0.3, "141414", "dark", seg=28)
    w.at()
    return w


def alloy_wheel(
    r,
    rim,
    wide,
    spokes=5,
    colour="b6babd",
    split=0.0,
    twist=0.0,
    dark="1b1c1f",
    tread=1.0,
    width=0.028,
    cap="33363a",
):
    """A cast wheel. ``split`` parts each spoke in two, ``twist`` sweeps them."""
    w = Wheel("Wheel", r)
    tyre(w, r, rim, wide, tread)
    h = wide / 2
    w.at(rz=-90)
    w.lathe(
        [
            (rim + 0.004, h * 0.72),
            (rim + 0.007, h * 0.80),
            (rim + 0.001, h * 0.85),
            (rim - 0.010, h * 0.80),
            (rim - 0.016, h * 0.45),
            (rim - 0.028, 0.0),
            (rim - 0.03, -h * 0.5),
        ],
        colour,
        "alloy",
        seg=44,
        flip=True,
        bend=60,
    )
    face = h * 0.62

    def star(p):
        q = np.hypot(p[..., 0], p[..., 2])
        a = np.arctan2(p[..., 2], p[..., 0]) + twist * (q / rim) ** 1.5
        n = 2 * np.pi / spokes
        a = (a + n / 2) % n - n / 2
        u, v = q * np.cos(a), np.abs(q * np.sin(a))
        if split:
            # Two slim arms that part soon after the hub.
            half = width * (0.47 - 0.10 * u / rim)
            v = np.abs(np.hypot(v, 0.004) - split * (0.35 + 0.95 * u / rim))
        else:
            half = width * (1.25 - 0.45 * u / rim)
        arm = v - half
        arm = np.where(u < 0, 1.0, arm)
        hub = q - rim * 0.27
        ring = (rim - 0.024) - q
        plan = join(join(arm, hub, 0.012), np.maximum(ring, q - rim + 0.002), 0.012)
        top = face - 0.020 * (1 - q / rim) ** 2 * 2 - 0.004
        d = meet(plan, p[..., 1] - top, 0.004)
        return meet(d, top - 0.024 - p[..., 1], 0.004)

    w.shape(
        star,
        (-rim, face - 0.06, -rim),
        (rim, face + 0.012, rim),
        0.0038,
        colour,
        "alloy",
        error=0.0007,
    )
    w.lathe(
        [
            (rim * 0.15, face - 0.045),
            (rim * 0.15, face - 0.036),
            (rim * 0.10, face - 0.031),
            (0, face - 0.030),
        ],
        cap,
        "gloss",
        seg=20,
    )
    for i in range(5):
        a = 2 * np.pi * i / 5 + 0.3
        w.at(np.sin(a) * 0.0, 0, 0, rz=-90)
        c = np.array([np.cos(a) * rim * 0.205, face - 0.045, np.sin(a) * rim * 0.205])
        w.tube([c, c + [0, 0.012, 0]], 0.0065, "6d7174", "steel", sides=6)
    w.disc(rim * 0.62, -h * 0.05, "55585a", "steel", seg=30)
    w.disc(rim, -h * 0.4, "101010", "dark", seg=28)
    w.at()
    return w


def seat(
    b,
    x,
    y,
    z,
    wide=0.50,
    colour="4a4d52",
    back=0.62,
    head=True,
    deep=0.48,
    lean=14,
    second=None,
    stuff="cloth",
):
    """A front seat: cushion, back with bolsters and a head rest. (x, y, z) is where one sits."""
    b.at(x, y, z)
    w = wide / 2
    t = np.radians(lean)

    def cushion(p):
        q = np.stack([p[..., 0], p[..., 1] - 0.10 * (p[..., 2] + 0.1) * -1 * 0.5, p[..., 2]], -1)
        d = block(q, (0, -0.075, -0.13), (w, 0.075, deep / 2), 0.05)
        side = np.abs(p[..., 0]) / w
        return d + 0.022 * np.exp(-((side / 0.55) ** 4)) * ramp(-0.12, 0.0, p[..., 1])

    def rest(p):
        # Lean the space rather than the block.
        yy, zz = p[..., 1], p[..., 2] - 0.09
        u = yy * np.cos(t) + zz * np.sin(t)
        v = -yy * np.sin(t) + zz * np.cos(t)
        half = w - 0.05 * ramp(back * 0.55, back, u)
        q = np.stack([p[..., 0] / half * w, u, v], -1)
        d = block(q, (0, back / 2 - 0.03, 0.045), (w, back / 2, 0.055), 0.045)
        side = np.abs(q[..., 0]) / w
        d = d + 0.026 * np.exp(-((side / 0.55) ** 4)) * (v < 0.04)
        return d

    b.shape(
        cushion,
        (-w, -0.17, -0.13 - deep / 2 - 0.02),
        (w, 0.05, 0.15),
        0.014,
        colour,
        stuff,
        error=0.004,
    )
    b.shape(rest, (-w, -0.08, -0.02), (w, back, 0.34), 0.014, second or colour, stuff, error=0.004)
    if head:
        a = np.array([0, back * np.cos(t), back * -np.sin(t) * -1 + 0.09 + 0.045])
        c = a + np.array([0, 0.115 * np.cos(t), 0.115 * np.sin(t)])

        def pad(p):
            return ellipsoid(p, c, (0.135, 0.085, 0.052)) * 0.6 + 0.4 * block(
                p, c, (0.125, 0.072, 0.042), 0.035
            )

        b.shape(
            pad, c - [0.15, 0.1, 0.07], c + [0.15, 0.1, 0.07], 0.012, colour, stuff, error=0.004
        )
        for s in (-0.05, 0.05):
            b.tube(
                [a + [s, -0.03, 0], c + [s, -0.03, 0]],
                0.006,
                "8b8e90",
                "steel",
                sides=6,
                caps=False,
            )
    b.at()


def bench(b, x0, x1, y, z, back=0.58, colour="4a4d52", lean=16, stuff="cloth", deep=0.46, parts=3):
    """A bench across the car."""
    mid, w = (x0 + x1) / 2, (x1 - x0) / 2
    b.at(mid, y, z)
    t = np.radians(lean)

    def seams(x):
        u = (x + w) / (2 * w) * parts
        return 0.012 * np.exp(-(((u - np.round(u)) / 0.05) ** 2))

    def cushion(p):
        return block(p, (0, -0.07, -0.13), (w, 0.075, deep / 2), 0.05) + seams(p[..., 0])

    def rest(p):
        yy, zz = p[..., 1], p[..., 2] - 0.09
        u = yy * np.cos(t) + zz * np.sin(t)
        v = -yy * np.sin(t) + zz * np.cos(t)
        return block(
            np.stack([p[..., 0], u, v], -1), (0, back / 2 - 0.03, 0.045), (w, back / 2, 0.05), 0.045
        ) + seams(p[..., 0])

    b.shape(
        cushion,
        (-w, -0.16, -0.13 - deep / 2 - 0.02),
        (w, 0.04, 0.13),
        0.018,
        colour,
        stuff,
        error=0.005,
    )
    b.shape(rest, (-w, -0.08, -0.02), (w, back, 0.36), 0.018, colour, stuff, error=0.005)
    b.at()


def steering(b, x, y, z, tilt=62, r=0.185, colour="1a1b1d", spokes=3):
    """A steering wheel; the column runs down and forward from it."""
    b.at(x, y, z, rx=tilt)
    a = np.linspace(0, 2 * np.pi, 37)
    ring = np.stack([np.cos(a) * r, np.zeros_like(a), np.sin(a) * r], 1)
    b.tube(ring, 0.0145, colour, "leather", sides=8, caps=False)
    b.lathe(
        [(0.062, -0.035), (0.062, -0.012), (0.05, 0.0), (0, 0.004)],
        colour,
        "plastic",
        seg=18,
        bend=60,
    )
    way = (
        [0, np.pi]
        if spokes == 2
        else [0.1, np.pi - 0.1, np.pi / 2]
        if spokes == 3
        else [0.35, -0.35, np.pi - 0.35, np.pi + 0.35]
    )
    for w in way:
        c, s = np.cos(w), np.sin(w)
        b.tube(
            [[c * 0.04, -0.016, s * 0.04], [c * r * 0.6, -0.012, s * r * 0.6], [c * r, 0, s * r]],
            [0.019, 0.015, 0.012],
            colour,
            "plastic",
            sides=6,
            flat=0.5,
            caps=False,
        )
    b.tube([[0, -0.03, 0], [0, -0.30, 0]], 0.036, colour, "plastic", sides=10)
    b.at()


def gauges(b, x, y, z, tilt=62, colours=("e8e6da", "e8e6da")):
    """Two dials under their cowl, facing the driver."""
    b.at(x, y, z, rx=tilt + 8)
    for s, r in ((-0.062, 0.045), (0.05, 0.036)):
        b.at(x + s, y, z, rx=tilt + 8)
        b.lathe([(r, 0.0), (r - 0.004, 0.003)], "8f9294", "chrome", seg=20)
        b.disc(r - 0.002, 0.0005, "0d0e10", "gloss", seg=20)
        for i in range(9):
            a = np.radians(-130 + i * 32)
            d = np.array([np.sin(a), 0, -np.cos(a)])
            b.tube(
                [d * r * 0.72 + [0, 0.0015, 0], d * r * 0.9 + [0, 0.0015, 0]],
                0.0011,
                "f0efe4",
                "dial",
                sides=3,
                caps=False,
            )
        d = np.array([np.sin(-1.4), 0, -np.cos(-1.4)])
        b.tube(
            [[0, 0.002, 0], d * r * 0.8 + [0, 0.002, 0]],
            0.0013,
            "e2502c",
            "dial",
            sides=3,
            caps=False,
        )
    b.at()


def wiper(b, solid, hinge, tip, colour="151617", away=0.012):
    """A parked wiper laid on the glass, spindle to tip, both (x, y) seen from in front."""
    h, t = np.array(hinge, float), np.array(tip, float)
    s = np.linspace(0, 1, 9)[:, None]
    xy = h + (t - h) * s
    p = ray(solid, np.c_[xy, np.full(9, -4.0)], (0, 0, 1))
    p = p + np.array([0, 0.25, -1]) * away
    b.tube(p[:6], [0.007, 0.005], colour, "plastic", sides=6)
    mid = p[5]
    along = (t - h) / np.linalg.norm(t - h)
    reach = np.linalg.norm(t - h) * 0.62
    q = np.linspace(-0.62, 0.38, 11)[:, None] * reach
    c = xy[5] + along * q + np.array([along[1], -along[0]]) * 0.0
    e = ray(solid, np.c_[c, np.full(11, -4.0)], (0, 0, 1))
    good = ~np.isnan(e).any(1)
    e = e[good]
    b.tube(e + np.array([0, 0.25, -1]) * (away * 0.72), 0.0042, "0f0f10", "rubber", sides=5)
    b.tube(
        [mid, e[len(e) // 2] + np.array([0, 0.25, -1]) * away], 0.005, colour, "plastic", sides=5
    )
    b.at(*p[0])
    b.ball(0.013, 0.013, 0.013, colour, "plastic", sides=8, rings=5)
    b.at()


def mirror(
    b,
    x,
    y,
    z,
    w=0.16,
    h=0.10,
    d=0.075,
    foot=(0.0, 0.0, 0.0),
    colour="1a1b1c",
    stuff="plastic",
    tuck=0.10,
):
    """A door mirror for the right side, its glass towards the back. ``foot`` is where its arm
    meets the door."""
    c = np.array([x + w / 2 + tuck * 0, y, z])
    b.at(*c)

    def shell(p):
        k = ramp(-1, 1, p[..., 2] / d)
        q = np.stack([p[..., 0], p[..., 1], p[..., 2]], -1)
        s = 0.72 + 0.28 * np.sqrt(np.clip(k, 0, 1))
        return block(
            np.stack([q[..., 0] / s, q[..., 1] / s, q[..., 2]], -1),
            (0, 0, 0),
            (w / 2, h / 2, d / 2),
            min(h, d) * 0.42,
        )

    b.shape(
        shell, (-w / 2, -h / 2, -d / 2), (w / 2, h / 2, d / 2), 0.007, colour, stuff, error=0.0012
    )
    b.at(c[0], c[1] - h * 0.40, c[2] + d / 2 + 0.0015)
    b.box(w * 0.86, h * 0.80, 0.004, "b9c2c8", "chrome", r=0.0015)
    b.at()
    a = np.asarray(foot, float)
    e = c + [-w * 0.42, -h * 0.25, 0]
    b.tube(
        [a, (a + e) / 2 + [0, -0.004, 0], e],
        [0.024, 0.017, 0.018],
        colour,
        "plastic",
        sides=8,
        flat=0.7,
    )


def handle(b, solid, z, y, long=0.13, colour="1a1b1c", stuff="plastic", tall=0.022, away=0.028):
    """A pull handle on the right side."""
    n = 9
    zz = np.linspace(-long / 2, long / 2, n) + z
    p = ray(solid, np.c_[np.full(n, 2.0), np.full(n, y), zz], (-1, 0, 0))
    lift = away * np.array([0.05, 0.6, 0.92, 1, 1, 1, 0.92, 0.6, 0.05])
    p = p + np.c_[lift, np.zeros((n, 2))]
    b.tube(p, tall / 2, colour, stuff, sides=8, flat=1.0)
    c = ray(solid, np.array([[2.0, y, z]]), (-1, 0, 0))[0]
    b.at(c[0] - 0.004, c[1], c[2], rz=-90)
    b.form(
        lambda a, t: (np.cos(a) * tall * 0.85 * (1 - t * 0), 0.006 * t, np.sin(a) * long * 0.36),
        16,
        2,
        "101112",
        "dark",
    )
    b.at()


def lamp(
    b,
    x,
    y,
    z,
    rx,
    ry,
    deep=0.05,
    bulb=True,
    stuff="bowl",
    colour="d5d9dc",
    tilt=0.0,
    spin=0.0,
    ribs=0.0,
    backing=False,
):
    """A pressed reflector open towards -z with its bulb."""
    b.at(x, y, z, rx=-90 + tilt, ry=spin)
    n = 7
    t = np.linspace(1, 0, n)
    line = [(k, -deep * (1 - k * k)) for k in t]

    def at(a, s):
        i = s * (n - 1)
        r = np.interp(i, np.arange(n), [q[0] for q in line])
        h = np.interp(i, np.arange(n), [q[1] for q in line])
        return np.sin(a) * r * rx, h, np.cos(a) * r * ry

    b.form(at, 22, n - 1, colour, stuff, value=ribs)
    if backing:
        # A wraparound lens exposes the back of the reflector from the pavement.
        with b.near():

            def rim(a, s):
                return np.sin(a) * rx, (s - 1) * 0.003, np.cos(a) * ry

            def back(a, s):
                u, h, v = at(a, s)
                return u, h - 0.003, v

            b.form(rim, 22, 1, "797d80", "steel")
            b.form(back, 22, n - 1, "343638", "plastic", flip=True)
    if bulb:
        m = min(rx, ry)
        b.at(x, y, z + deep * 0.75, rx=-90 + tilt, ry=spin)
        b.ball(m * 0.24, deep * 0.38, m * 0.24, "fff6e2", "head", sides=10, rings=6)
    b.at()


def plate(b, x, y, z, w=0.44, h=0.11, rear=True, tilt=0.0, frame="1b1c1d"):
    """A number plate. The prints hold 16 rows of them, a long one and a square one in each."""
    b.at(x, y, z, ry=0 if rear else 180, rx=tilt)
    left, right = (0.0, 0.25) if w / h > 2.5 else (0.25, 0.34375)
    b.at(x, y - h / 2, z, ry=0 if rear else 180, rx=tilt)
    b.box(w, h, 0.006, frame, "plastic", r=0.002)
    q = np.array([[-1, 0], [1, 0], [1, 1], [-1, 1]]) * [w / 2 - 0.004, h - 0.008] + [0, 0.004]
    p = np.c_[q, np.full(4, 0.0042)]
    uv = np.array([[left, 1 / 16], [right, 1 / 16], [right, 0], [left, 0]])
    b.add(
        p, np.tile([0, 0, 1.0], (4, 1)), uv, [[0, 1, 2], [0, 2, 3]], "ffffff", "plate", value=1 / 16
    )
    b.at()


def dash(
    b,
    x,
    y,
    z0,
    z1,
    colour="2a2b2d",
    bow=0.06,
    tall=0.30,
    hood=(0.37, 0.12),
    stuff="plastic",
    radio=True,
):
    """A dashboard from under the screen (z0) to its lip (z1), ``hood`` over the driver's dials."""

    def at(p):
        w = p[..., 0] / x
        zz = p[..., 2] - bow * w**2 * -0.6
        top = y - 0.020 * w**2 - 0.10 * np.clip((p[..., 2] - z1 + 0.05) / 0.1, 0, 1) ** 2
        d = meet(zz - z1, p[..., 1] - top, 0.035)
        d = np.maximum(d, z0 - p[..., 2])
        d = np.maximum(d, np.abs(p[..., 0]) - x)
        low = y - tall + 0.35 * np.maximum(z1 - 0.12 - p[..., 2], 0)
        d = meet(d, low - p[..., 1], 0.03)
        if hood:
            c = block(p, (hood[0], y + 0.012, z1 - 0.075), (hood[1] + 0.05, 0.05, 0.10), 0.045)
            bowl = block(p, (hood[0], y - 0.012, z1 + 0.05), (hood[1], 0.055, 0.10), 0.03)
            d = less(join(d, c, 0.02), bowl, 0.008)
        shelf = block(p, (-0.36, y - 0.14, z1 + 0.02), (0.17, 0.045, 0.09), 0.02)
        return less(d, shelf, 0.008)

    b.shape(
        at, (-x, y - tall - 0.02, z0), (x, y + 0.08, z1 + 0.02), 0.013, colour, stuff, error=0.003
    )
    if radio:
        b.at(0, y - 0.20, z1 + 0.002)
        b.box(0.18, 0.05, 0.012, "111214", "gloss", r=0.003)
        b.at(0, y - 0.115, z1 + 0.0)
        b.box(0.20, 0.055, 0.012, "1c1d1f", "plastic", r=0.004)
        for s in (-0.05, 0.05):
            for k in range(4):
                b.at(s, y - 0.107 + k * 0.011, z1 + 0.008)
                b.box(0.085, 0.004, 0.004, "303236", "plastic", r=0.001)
        for s in (-0.075, 0.075):
            b.at(s, y - 0.176, z1 + 0.012, rx=90)
            b.lathe([(0.009, 0), (0.008, 0.012), (0, 0.013)], "c4c7c9", "chrome", seg=10)
    b.at()


def pane(b, x0, x1, y0, y1, z, colour, stuff, back=False):
    """A plain upright wall across the car."""
    q = np.array([[x0, y0, z], [x1, y0, z], [x1, y1, z], [x0, y1, z]], float)
    s = 1 if back else -1
    t = np.array([[0, 1, 2], [0, 2, 3]])
    b.add(q, np.tile([0, 0, s], (4, 1)), q[:, :2], t if back else t[:, ::-1], colour, stuff)


def lying(b, x0, x1, z0, z1, y, colour, stuff):
    q = np.array([[x0, y, z0], [x0, y, z1], [x1, y, z1], [x1, y, z0]], float)
    b.add(q, np.tile([0, 1.0, 0], (4, 1)), q[:, [0, 2]], [[0, 1, 2], [0, 2, 3]], colour, stuff)


# Where things lie in the prints: left, top, right, bottom. paint-vehicles.mjs keeps the same list.
PRINTS = dict(
    taxi=(0.36, 0.0, 0.50, 0.0625),
    tempo=(0.51, 0.0, 0.68, 0.0625),
    route=(0.69, 0.0, 1.0, 0.038),
    route2=(0.69, 0.040, 1.0, 0.078),
    route3=(0.69, 0.080, 1.0, 0.118),
    busfront=(0.36, 0.125, 0.68, 0.177),
    busname=(0.36, 0.180, 0.68, 0.220),
    busside=(0.36, 0.223, 0.68, 0.269),
    busroute=(0.36, 0.272, 1.0, 0.316),
    truckhead=(0.36, 0.32, 0.80, 0.40),
    trucktail=(0.36, 0.41, 0.70, 0.55),
    truckdoor=(0.71, 0.41, 0.84, 0.55),
    truckbay=(0.36, 0.56, 1.0, 0.70),
    truckname=(0.36, 0.71, 0.80, 0.745),
    horn=(0.36, 0.75, 0.80, 0.785),
    door=(0.82, 0.71, 1.0, 0.80),
)


def label(b, at, w, h, name, turn=0, colour="ffffff", value=0.0, tilt=0.0, fine=0.25):
    """A flat print, its middle at ``at``, facing back unless turned (degrees about y)."""
    b.at(*at, ry=turn, rx=tilt)
    u0, v0, u1, v1 = PRINTS[name] if isinstance(name, str) else name
    s, t = np.linspace(0, 1, 2 + int(w / fine)), np.linspace(0, 1, 2 + int(h / fine))
    s, t = np.meshgrid(s, t)
    p = np.stack([(s - 0.5) * w, (0.5 - t) * h, np.zeros_like(s)], 2)
    uv = np.stack([u0 + (u1 - u0) * s, v0 + (v1 - v0) * t], 2)
    b.grid(p, colour, "print", uv=uv, flip=True, value=value, clear=0.02)
    b.at()


def decal(
    b, solid, at, w, h, name, turn=0, value=-1.0, tilt=0.0, fine=0.09, away=0.0025, colour="ffffff"
):
    """A print that follows the panel it is stuck to."""
    u0, v0, u1, v1 = PRINTS[name] if isinstance(name, str) else name
    s, t = np.meshgrid(np.linspace(0, 1, 2 + int(w / fine)), np.linspace(0, 1, 2 + int(h / fine)))
    a, e = np.radians(turn), np.radians(tilt)
    out = np.array([np.sin(a) * np.cos(e), -np.sin(e), np.cos(a) * np.cos(e)])
    right = np.array([np.cos(a), 0, -np.sin(a)])
    up = np.cross(out, right)
    p = np.asarray(at, float) + ((s - 0.5) * w)[..., None] * right + ((0.5 - t) * h)[..., None] * up
    # The solid is the right half only.
    flip = p[..., 0].mean() < -1e-6
    side = np.where(p[..., :1] < 0, FLIP, 1.0) if not flip else np.broadcast_to(FLIP, p.shape)
    way = -out * side
    q = np.stack(
        [
            ray(solid, r + 0.3 * -w_, w_, far=0.6, steps=120)
            for r, w_ in zip((p * side).reshape(-1, 3), way.reshape(-1, 3), strict=True)
        ]
    )
    assert np.isfinite(q).all(), f"{name} hangs over the panel's edge"
    q = q.reshape(p.shape) * side + out * away
    uv = np.stack([u0 + (u1 - u0) * s, v0 + (v1 - v0) * t], 2)
    b.at()
    b.grid(q, colour, "print", uv=uv, flip=True, value=value, clear=0.02)


def bars(b, car, ys, x, r, colour="202123", stuff="plastic", away=0.006, flat=1.0, lo=None):
    """Level grille bars that follow the nose."""
    for y in ys:
        xx = np.linspace(-x, x, 11) if lo is None else np.linspace(lo, x, 7)
        w = xx / car.half
        z = car.nose(np.full(len(xx), y)) + car.bow[0] * w**2 + car.bow[1] * w**6
        b.tube(np.c_[xx, np.full(len(xx), y), z + away], r, colour, stuff, sides=6, flat=flat)


def rack(b, car, zs, x, high, bar, rows=6, r=0.010):
    """A roof rack: feet and cross bars at ``zs``, slats along."""
    for z in zs:
        h = car.lift(z) + high
        foot = car.lift(z, x) - 0.006
        b.tube([[-x, foot, z], [-x, h, z], [x, h, z], [x, foot, z]], r * 1.1, bar, "steel", sides=8)
    for u in np.linspace(-x, x, rows):
        line = [
            [u, car.lift(z) + high + r, z + (-0.03 if i == 0 else 0.04 if i == len(zs) - 1 else 0)]
            for i, z in enumerate(zs)
        ]
        b.tube(line, r * 0.9, bar, "steel", sides=7)


def seat_on(solid, x, y, z=-4.0):
    """Where something fixed to the nose (z < 0) or the tail lies, and its turn to sit flush."""
    way = np.array([0, 0, -np.sign(z)])
    p = ray(solid, np.array([[x, y, z], [x + 0.03, y, z], [x - 0.03, y, z]]), way)
    turn = np.degrees(np.arctan2(p[1, 2] - p[2, 2], p[1, 0] - p[2, 0]))
    return p[0], -turn


def flaps(b, car, x, w, h):
    for z in (-car.axle, car.axle):
        b.at(x, car.radius - 0.03 - h / 2 - 0.03, z + car.well + 0.012, rx=4)
        b.box(w, h, 0.006, "141414", "rubber", r=0.002)
    b.at()


def pipe(b, line, r):
    b.tube(line, r, "6d6660", "steel", sides=10, caps=False, n=8)
    end = np.array(line[-1], float)
    b.at(end[0], end[1], end[2] - 0.004, rx=90)
    b.disc(r * 0.99, 0, "070707", "dark", seg=10)
    b.at()


def lever(b, x, y, z):
    b.tube([[x, y, z], [x, y + 0.20, z + 0.06]], 0.006, "7c7f81", "steel", sides=6)
    b.at(x, y + 0.19, z + 0.06)
    b.ball(0.022, 0.026, 0.022, "111111", "leather", sides=10, rings=7)
    b.at()


def looking_glass(b, x, y, z, w=0.21):
    b.at(x, y, z)
    b.box(w, 0.052, 0.022, "141516", "plastic", r=0.008)
    b.at(x, y + 0.005, z + 0.0125)
    b.box(w - 0.015, 0.042, 0.002, "b9c2c8", "chrome", r=0.0008)
    b.at()


def cabin(
    b,
    car,
    eye,
    panel,
    cloth,
    black="232426",
    rear=None,
    helm=(0.18, 3, 62),
    glass=None,
    shelf=None,
    floor=0.27,
    width=0.48,
    second=None,
    head=True,
    stuff="cloth",
):
    """Front seats, dashboard and wheel. ``eye`` is the driver's seat (x, y, z), ``panel`` the
    dashboard (half width, top, front, lip), ``rear`` benches as (half width, y, z, back)."""
    x, y, z = eye
    w, top, z0, z1 = panel
    with b.near():
        dash(b, w, top, z0, z1, colour=black, hood=(x, 0.115))
        pane(
            b, -w - 0.03, w + 0.03, floor - 0.02, top - 0.03, z0 + 0.03, "141414", "dark", back=True
        )
        r, spokes, tilt = helm
        at = (x, y + 0.29, z1 + 0.13)
        steering(b, *at, tilt=tilt, r=r, spokes=spokes)
        b.place("Helm", *at)
        gauges(b, x, top - 0.02, z1 - 0.01, tilt=70)
        for s in (-1, 1):
            seat(b, s * x, y, z, wide=width, colour=cloth, second=second, stuff=stuff, head=head)
        for half, yy, zz, back in rear or ():
            bench(b, -half, half, yy, zz, back=back, colour=cloth, lean=18, stuff=stuff)
        if shelf:
            lying(b, -shelf[0], shelf[0], shelf[1], shelf[2], shelf[3], "2c2b2a", "cloth")
        lever(b, 0, floor, z1 + 0.16)
        if glass:
            looking_glass(b, 0, *glass)
    b.place("SeatFR", x, y, z)
    b.place("SeatFL", -x, y, z)
    for i, (half, yy, zz, _) in enumerate(rear or ()):
        for s, n in ((1, "R"), (-1, "L")):
            b.place(f"Seat{'RTU'[i]}{n}", s * half * 0.56, yy, zz)


def signal(b, car, x, y, w, h, colour, stuff, end=-1, away=0.0, deep=0.012, solid=None, r=0.004):
    """A small lens set flush on the nose or the tail."""
    at, turn = seat_on(solid or car.solid, x, y, 4.0 * end)
    b.at(at[0], at[1] - h / 2, at[2] + end * away, ry=turn)
    b.box(w, h, deep, colour, stuff, r=r)
    b.at()


def eye(b, x, y, z, r, turn=0.0, colour="cfd4d8", deep=0.0):
    """A projector lamp: a bright ring round a dark lens like a marble. ``deep`` is the length of
    its barrel, for one that stands free in its housing."""
    b.at(x, y, z, rx=-90, ry=turn)
    if deep:
        b.lathe([(r * 1.16, -deep), (r * 1.10, -0.35 * deep), (r, 0.0)], "3a3d40", "gloss", seg=24)
    b.lathe(
        [(r, 0.0), (r * 1.04, 0.012), (r * 0.9, 0.016), (r * 0.84, 0.002)],
        colour,
        "chrome",
        seg=24,
        flip=False,
    )
    b.disc(r * 0.88, 0.002, "0a0b0c", "gloss", seg=20)
    b.form(
        lambda a, t: (
            np.sin(a) * r * 0.80 * np.cos(t * np.pi / 2),
            0.002 + 0.42 * r * np.sin(t * np.pi / 2),
            np.cos(a) * r * 0.80 * np.cos(t * np.pi / 2),
        ),
        20,
        6,
        lambda p, n, uv: LENS + (RIM - LENS) * np.clip(1.6 - 2.2 * n[:, 1:2], 0, 1),
        "head",
    )
    b.at()


def bundle(b, x, y, z, w, h, d, colour, seed=0, rope="8a7a55", stuff="canvas"):
    """Luggage under cloth, tied down with two turns of rope."""
    b.at(x, y, z)

    def at(p):
        u = p[..., 0] / (w / 2)
        v = p[..., 2] / (d / 2)
        d0 = block(p, (0, h / 2, 0), (w / 2, h / 2, d / 2), min(w, h, d) * 0.40)
        sag = 0.018 * noise(p, 7, seed) + 0.006 * noise(p * [1, 0.3, 1], 26, seed + 2)
        tie = 0.022 * (
            np.exp(-(((v - 0.38) / 0.06) ** 2)) + np.exp(-(((v + 0.42) / 0.06) ** 2))
        ) + 0.012 * np.exp(-((u / 0.05) ** 2))
        return d0 + sag + tie

    b.shape(
        at,
        (-w / 2 - 0.02, -0.02, -d / 2 - 0.02),
        (w / 2 + 0.02, h + 0.04, d / 2 + 0.02),
        0.016,
        colour,
        stuff,
        error=0.003,
    )
    b.at()
    for v in (0.38, -0.42):
        a = np.linspace(0, np.pi * 2, 22)
        line = []
        for t in a:
            q = np.array([x + np.cos(t) * w, y + h / 2 + np.sin(t) * h * 1.2, z + v * d / 2])
            line.append(
                ray(
                    lambda p: at(p - [x, y, z]),
                    q[None],
                    np.array([-np.cos(t) * w, -np.sin(t) * h * 1.2, 0]),
                    far=1.5,
                    steps=200,
                )[0]
            )
        line = np.array(line)
        line = line[~np.isnan(line).any(1)]
        if len(line) > 6:
            b.tube(line, 0.006, rope, "canvas", sides=5, caps=False)

"""The figures of the Buddha for niches, shrines and shop tables, each after one real statue."""

import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree
from sculpt import (
    Body,
    Line,
    Seam,
    ball,
    bell,
    blend,
    curve,
    dome,
    egg,
    frame,
    loft,
    pill,
    pipe,
    rod,
    slab,
    smooth,
    turned,
    unit,
)


class Face:
    """How a face differs from the next one's. Measured on photographs, in heights from the chin to
    the hairline; heights count up from the chin."""

    eye = (0.215, 0.575)  # the middle of an eye
    eye_wide = 0.27
    eye_rise = 0.010  # how much higher the outer corner is
    lid, under = (
        0.010,
        0.036,
    )  # how far the lids' edges stand above and below the line between the corners
    brow = (
        (0.0, 0.640),
        (0.035, 0.672),
        (0.10, 0.722),
        (0.20, 0.750),
        (0.31, 0.735),
        (0.41, 0.672),
    )
    nose_wide, nose_high = 0.046, 0.128
    mouth, mouth_wide = 0.232, 0.132
    smile = 0.016
    upper, lower = 0.036, 0.072
    wide = 1.0
    jaw = 1.0
    curl = 0.030
    top = 1.42
    bun = 1.0  # how wide the knob on the crown is
    lobe = "open"
    mark = 0.0  # how far the mark between the brows stands out


def skull(f):
    """The head without its features: half its width, its front and its back by height."""
    w, j, u = f.wide, f.jaw, f.bun
    y = [
        -0.055,
        -0.035,
        0.0,
        0.05,
        0.11,
        0.18,
        0.27,
        0.40,
        0.55,
        0.70,
        0.86,
        1.0,
        1.10,
        *(1.19 + (f.top - 1.19) * np.array([0, 0.26, 0.52, 0.78, 0.95, 1])),
    ]
    wide = [
        0.03 * j,
        0.105 * j,
        0.178 * j,
        0.243 * j,
        0.298 * j,
        0.345 * j,
        0.386 * w,
        0.426 * w,
        0.450 * w,
        0.460 * w,
        0.452 * w,
        0.418,
        0.365,
        0.288,
        0.222 * u,
        0.196 * u,
        0.150 * u,
        0.05,
        0.01,
    ]
    front = [
        0.21,
        0.30,
        0.352,
        0.376,
        0.381,
        0.384,
        0.394,
        0.410,
        0.424,
        0.438,
        0.434,
        0.376,
        0.300,
        0.200,
        0.135,
        0.105,
        0.055,
        -0.04,
        -0.08,
    ]
    back = [
        0.10,
        0.02,
        -0.08,
        -0.17,
        -0.25,
        -0.32,
        -0.38,
        -0.44,
        -0.475,
        -0.49,
        -0.482,
        -0.448,
        -0.395,
        -0.33,
        -0.285,
        -0.262,
        -0.215,
        -0.13,
        -0.09,
    ]
    return Line(y, wide), Line(y, front), Line(y, back)


def mouth(f):
    """The line between the lips by the way from the middle, a mouth's half being 0.115, and how
    high the upper and the lower lip stand off it."""
    seam = Line(
        [0, 0.026, 0.065, 0.115, 0.2],
        np.array([-0.009, -0.002, -0.003, f.smile, f.smile * 2.4]) + f.mouth,
    )
    bow = Line([0, 0.028, 0.07, 0.115, 0.2], np.array([0.80, 1.0, 0.62, 0.02, 0]) * f.upper)
    full = Line([0, 0.045, 0.085, 0.115, 0.2], np.array([1.0, 0.94, 0.56, 0.02, 0]) * f.lower)
    return seam, bow, full


def features(f):
    """What the features add to the front of the skull, by x and height."""
    ex, ey = f.eye
    inner, outer = ex - f.eye_wide / 2, ex + f.eye_wide / 2
    brow = Line(*zip(*f.brow, strict=True))
    y0 = f.brow[0][1]
    ridge = Line(
        [0.285, 0.315, 0.345, 0.375, 0.405, 0.46, 0.53, 0.60, y0, y0 + 0.05, y0 + 0.10],
        [0, 0.30, 0.80, 0.98, 1.0, 0.86, 0.64, 0.42, 0.24, 0.05, 0],
    )
    flat = Line(
        [0.30, 0.375, 0.42, 0.50, 0.60, y0, y0 + 0.08], [0.2, 0.5, 0.46, 0.44, 0.40, 0.30, 0.2]
    )
    half = Line(
        [0.30, 0.36, 0.40, 0.50, 0.60, y0, y0 + 0.08],
        np.array([1.25, 1.34, 1.22, 0.92, 0.84, 0.9, 1.0]) * f.nose_wide,
    )
    seam, bow, full = mouth(f)

    def height(x, y):
        X = np.abs(x)
        h = np.zeros_like(x)
        # The hollow the eye lies in, and the soft fullness of the cheeks and round the mouth.
        reach = f.brow[-1][0]
        below = brow(np.minimum(X, reach)) - y
        h -= 0.024 * dome((X - ex + 0.02) / 0.20, (y - ey - 0.060) / 0.110)
        h += 0.014 * dome((X - 0.235) / 0.20, (y - 0.385) / 0.20)
        h += 0.022 * dome(X / 0.225, (y - f.mouth + 0.005) / 0.150)
        # The brow is one fine raised line that runs down into the nose.
        side = smooth(reach + 0.012, reach - 0.05, X)
        lean = 1 / np.sqrt(1 + brow.slope(np.minimum(X, reach)) ** 2)
        t = below * lean
        h += side * (
            0.0070 * bell(t / 0.0085)
            - 0.012 * smooth(0.0, 0.026, t) * smooth(0.13, 0.03, t) * smooth(0.02, 0.07, X)
        )
        # The nose: a narrow ridge with an edge to either side, wings, and a round tip.
        w = half(y)
        h += f.nose_high * ridge(y) * (1 - smooth(flat(y) * w, w + 0.012, X))
        wing = np.hypot((X - f.nose_wide * 1.36) / 0.034, (y - 0.366) / 0.036)
        h += 0.030 * np.clip(1 - wing * wing, 0, 1) ** 0.8
        h -= 0.008 * bell((wing - 1.16) / 0.20) * smooth(0.075, 0.09, X) * smooth(0.335, 0.375, y)
        # The groove from the nose to the lip.
        h -= (
            0.008
            * bell(x / 0.013)
            * smooth(f.mouth + f.upper - 0.004, f.mouth + f.upper + 0.014, y)
            * smooth(0.325, 0.30, y)
        )
        h += (
            0.004
            * bell((X - 0.026) / 0.010)
            * smooth(f.mouth + f.upper - 0.004, f.mouth + f.upper + 0.014, y)
            * smooth(0.325, 0.30, y)
        )
        # The lips, with an edge of their own.
        q = np.minimum(X * 0.115 / f.mouth_wide, 0.2)
        s, u, l = seam(q), np.maximum(bow(q), 1e-4), np.maximum(full(q), 1e-4)
        end = smooth(0.119, 0.100, q)
        v = (y - s) / u
        h += end * np.where(
            v >= 0, (0.008 + 0.024 * np.sqrt(np.clip(1 - v * 0.9, 0, 1))) * smooth(1.16, 0.97, v), 0
        )
        v = (s - y) / l
        h += end * np.where(
            v > 0,
            (0.005 + 0.036 * np.sqrt(np.clip(1 - ((v - 0.38) / 0.70) ** 2, 0, 1)))
            * smooth(1.12, 0.94, v),
            0,
        )
        h -= 0.016 * bell((y - s) / 0.0055) * smooth(0.128, 0.108, q)
        h -= 0.009 * bell(np.hypot(q - 0.122, y - s) / 0.012)
        # The chin and the dip above it.
        h += 0.026 * dome(X / 0.13, (y - 0.055) / 0.085)
        h -= 0.008 * bell((y - (f.mouth - f.lower - 0.024)) / 0.018) * smooth(0.12, 0.04, X)
        # The eye: a ball that sinks away under a heavy lid, and the lids' edges over it.
        s = (X - inner) / (outer - inner)
        arch = np.clip(4 * s * (1 - s), 0, 1) ** 0.75
        line = ey + f.eye_rise * (2 * s - 1) + 0.007 * np.sin(np.pi * 2 * np.clip(s, 0, 1))
        top, low = line + f.lid * arch, line - f.under * arch
        h += 0.040 * dome((X - ex) / 0.172, (y - ey - 0.004) / 0.096) ** 0.75
        within = smooth(-0.01, 0.03, s) * smooth(1.01, 0.97, s)
        t = np.clip((y - low) / np.maximum(top - low, 1e-4), 0, 1)
        h -= (
            smooth(0.0, 0.005, top - y) * smooth(0.0, 0.005, y - low) * within * (0.006 + 0.012 * t)
        )
        long = smooth(-0.05, 0.02, s) * smooth(1.09, 1.0, s)
        h += 0.0050 * bell((y - top - 0.004) / 0.0055) * long
        h += 0.0040 * bell((y - low + 0.004) / 0.0055) * long
        crease = top + 0.040 + 0.024 * arch
        h -= 0.0060 * bell((y - crease) / 0.007) * smooth(-0.04, 0.12, s) * smooth(1.06, 0.90, s)
        # The mark between the brows.
        if f.mark:
            h += f.mark * np.sqrt(np.clip(1 - (np.hypot(x, y - 0.745) / 0.021) ** 2, 0, 1))
        return h

    return height


def ear(b, side, f, k=0.010):
    """A leaf with a rim and a second fold within, and a long lobe that hangs open as a loop or
    full."""
    out = turned(y=side * 32, z=-side * 4) @ np.diag([side, 1, 1])
    with b.within((side * 0.432 * f.wide, 0.42, -0.02), out):
        rim = curve(
            [
                (0.030, -0.085),
                (0.004, 0.02),
                (0.006, 0.13),
                (0.052, 0.195),
                (0.118, 0.182),
                (0.150, 0.10),
                (0.142, 0.0),
                (0.112, -0.085),
                (0.085, -0.150),
            ],
            34,
        )
        leaf = np.vstack([rim, [(0.045, -0.150)]])
        b.add(plate(leaf, 0.0, 0.011), 0.02)
        b.add(pipe(np.c_[rim, np.full(34, 0.010)], 0.0135), k)
        fold = curve(
            [
                (0.048, 0.120),
                (0.088, 0.135),
                (0.110, 0.080),
                (0.104, 0.005),
                (0.078, -0.060),
                (0.052, -0.095),
            ],
            22,
        )
        b.add(pipe(np.c_[fold, np.full(22, 0.008)], 0.0095), k)
        b.add(ball((0.026, 0.0, 0.012), 0.014), k)
        if f.lobe == "open":
            loop = curve(
                [
                    (0.040, -0.10),
                    (0.036, -0.20),
                    (0.036, -0.34),
                    (0.044, -0.366),
                    (0.066, -0.374),
                    (0.088, -0.366),
                    (0.096, -0.34),
                    (0.096, -0.20),
                    (0.094, -0.10),
                ],
                40,
            )
            b.add(pipe(np.c_[loop, np.full(40, 0.002)], 0.0125), k)
            b.add(pipe([(0.036, -0.158, 0.002), (0.098, -0.158, 0.002)], 0.012), k)
        else:
            b.add(egg((0.066, -0.20, 0.0), (0.040, 0.185, 0.018), turned(z=2)), 0.02)


def plate(outline, z, thick):
    """A flat leaf with the given outline."""
    p = np.float32(outline)
    q = np.roll(p, -1, 0)
    lo, hi = p.min(0), p.max(0)

    def f(at):
        x = at[:, None, :2]
        e, w = q - p, x - p
        t = np.clip((w * e).sum(2) / (e * e).sum(1), 0, 1)
        d = np.sqrt(((w - t[..., None] * e) ** 2).sum(2)).min(1)
        up, dn = p[:, 1] <= x[..., 1], q[:, 1] > x[..., 1]
        side = e[:, 0] * w[..., 1] - e[:, 1] * w[..., 0]
        turns = ((up & dn & (side > 0)).astype(int) - (~up & ~dn & (side < 0)).astype(int)).sum(1)
        d = np.where(turns != 0, -d, d)
        h = np.abs(at[:, 2] - z) - thick
        return np.minimum(np.maximum(d, h), 0) + np.hypot(np.maximum(d, 0), np.maximum(h, 0))

    return np.float32([*lo, z - thick]), np.float32([*hi, z + thick]), f


def hairline(turn):
    """How high the hair starts, by the bearing from the middle of the brow, in radians."""
    return _HAIRLINE(np.abs(turn))


_HAIRLINE = Line(
    np.radians([0, 30, 50, 64, 76, 88, 100, 125, 180]),
    [1.0, 0.99, 0.955, 0.88, 0.74, 0.60, 0.42, 0.22, 0.12],
)


def hair(b, f):
    """Snail curls in rows, from the hairline to the top of the head."""
    wide, front, back = skull(f)
    thick = 0.022

    def ring(y, turn):
        a, zf, zb = wide(y), front(y), back(y)
        d, c = (zf - zb) / 2, (zf + zb) / 2
        n = POWER(y)
        r = (np.abs(np.sin(turn) / a) ** n + np.abs(np.cos(turn) / d) ** n) ** (-1 / n)
        return np.sin(turn) * r, np.full_like(turn, y), np.cos(turn) * r + c

    # The cap under the curls.
    lo, hi, whole = loft(-0.055, f.top, wide, front, back, POWER)

    def cap(p, d):
        turn = np.arctan2(p[:, 0], p[:, 2] + 0.03)
        t = smooth(-0.004, 0.012, p[:, 1] - hairline(turn))
        return np.where(t > 0, blend(d, whole(p) - thick * t, 0.004), d)

    b.stroke(lo - 0.05, hi + 0.05, cap)
    ys = np.linspace(0.1, f.top - 0.004, 1500)
    side = np.stack([wide(ys), ys], 1)
    long = np.r_[0, np.cumsum(np.linalg.norm(np.diff(side, axis=0), axis=1))]
    start = np.interp(1.0 + f.curl * 0.95, ys, long)
    pitch = f.curl * 1.86
    rows = np.arange(-20, 60) * pitch + start
    rows = rows[(rows > 0) & (rows < long[-1] - 0.3 * pitch)]
    at, axis = [], []
    for i, s in enumerate(rows):
        y = np.interp(s, long, ys)
        turn = np.linspace(-np.pi, np.pi, 721)[:-1]
        p = np.stack(ring(np.full(720, y), turn), 1)
        way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.vstack([p, p[:1]]), axis=0), axis=1))]
        n = max(1, round(way[-1] / (pitch * 1.03)))
        q = ((np.arange(n) + 0.5 * (i % 2)) / n) * way[-1]
        # Counted from the middle of the brow, so that the two sides match.
        q = (q + way[-1] / 2) % way[-1]
        t = np.interp(q, way, np.r_[turn, np.pi])
        keep = y > hairline(t) + f.curl * 0.85
        c = np.stack(ring(np.full(len(t), y), t), 1)[keep]
        at.append(c)
    at = np.vstack(at).astype(np.float32)
    # Outwards from the head at each.
    e = 1e-3
    g = np.stack([whole(at + e * v) - whole(at - e * v) for v in np.eye(3, dtype=np.float32)], 1)
    axis = (g / np.linalg.norm(g, axis=1, keepdims=True)).astype(np.float32)
    at = at + axis * thick
    up = np.float32([0, 1, 0]) - axis * axis[:, 1:2]
    up /= np.maximum(np.linalg.norm(up, axis=1, keepdims=True), 1e-3)
    right = np.cross(up, axis)
    tree = cKDTree(at)
    r0 = f.curl

    def curls(p, d):
        away, i = tree.query(p, k=3, distance_upper_bound=r0 * 2.6)
        for j in range(3):
            m = np.isfinite(away[:, j])
            if not m.any():
                continue
            c = i[m, j]
            q = p[m] - at[c]
            u, v, w = (q * right[c]).sum(1), (q * up[c]).sum(1), (q * axis[c]).sum(1)
            flat = np.hypot(u, v)
            # A little dome that winds up to a point.
            r = np.sqrt(flat**2 + (w / 1.05) ** 2) - r0
            wind = np.cos(np.arctan2(v, np.where(c % 2 == 0, u, -u)) + flat / r0 * 2 * np.pi * 1.55)
            r = (
                r
                + 0.0052
                * (0.5 - 0.5 * wind)
                * smooth(1.0, 0.75, flat / r0)
                * smooth(0.02, 0.2, flat / r0)
                - 0.004 * bell(flat / (r0 * 0.30))
            )
            d[m] = blend(d[m], r, 0.004)
        return d

    b.stroke(at.min(0) - 0.06, at.max(0) + 0.06, curls)


POWER = Line([-0.06, 0.1, 0.4, 0.9, 1.15, 1.5], [2.0, 2.15, 2.4, 2.3, 2.0, 2.0])


def head(b, f):
    """A head on its neck, in its own measure: the chin at nought, the hairline at one."""
    wide, front, back = skull(f)
    b.add(loft(-0.055, f.top, wide, front, back, POWER))
    add = features(f)

    def face(p):
        return add(p[:, 0], p[:, 1]) * smooth(0.02, 0.16, p[:, 2])

    b.push((-0.5, -0.08, 0.0), (0.5, 0.97, 0.75), face)
    for s in (-1, 1):
        ear(b, s, f)
    hair(b, f)
    # The jewel on top.
    y = f.top - 0.02
    turned_ = [
        (y - 0.02, 0.055),
        (y + 0.015, 0.058),
        (y + 0.03, 0.034),
        (y + 0.05, 0.047),
        (y + 0.075, 0.050),
        (y + 0.10, 0.036),
        (y + 0.125, 0.016),
        (y + 0.145, 0.006),
    ]
    b.add(pipe([(0, a, -0.08) for a, _ in turned_], [r for _, r in turned_]), 0.004)


def neck(b, f):
    """Three soft folds round it."""
    b.add(pill((0, 0.1, -0.05), (0, -0.40, -0.07), 0.215, 0.315), 0.012)
    for y, r in ((-0.045, 0.236), (-0.135, 0.258), (-0.235, 0.288)):
        b.add(egg((0, y, -0.040 - 0.08 * (y + 0.05)), (r, 0.075, r * 0.98), turned(x=6)), 0.03)


class Hold:
    """How a hand is held. Degrees; the fingers go from the first to the little one, and each bends
    towards the palm at its three joints."""

    bend = ((8, 10, 6), (8, 10, 6), (8, 10, 6), (8, 10, 6))
    spread = (4, 1, -2, -6)
    # Where the thumb's first bone points: how far it stands off from the hand to the side and to
    # the front.
    aside, front = 38, 24
    thumb = (12, 14)  # how far its two outer joints bend
    roll = 40  # how far it is turned towards the fingers


ROOTS = (
    (0.148, 0.535, 0.0),
    (0.050, 0.555, -0.012),
    (-0.048, 0.535, -0.008),
    (-0.138, 0.485, 0.010),
)
BONES = ((0.185, 0.125, 0.098), (0.205, 0.140, 0.102), (0.190, 0.130, 0.100), (0.145, 0.095, 0.088))


def hand(b, h, k=0.0, slim=1.0):
    """A right hand of length one: the wrist at nought, the fingers up, the palm to the front, the
    thumb to the right. Turned over by a mirror it is a left one."""
    palm = Body()
    for i, (x, y, z) in enumerate(ROOTS):
        # The bones of the middle hand fan out from the wrist.
        a = (x * 0.42, 0.02, -0.004 * (i == 1))
        palm.add(
            pill(a, (x * 0.96, y - 0.025, z), 0.062, 0.057 - 0.005 * (i == 3)),
            0.0 if not i else 0.055,
        )
    palm.add(pill((0, -0.05, 0), (0, 0.05, 0), 0.080, 0.082), 0.06)
    palm.add(
        egg((-0.095, 0.24, 0.036), (0.055, 0.19, 0.045), turned(z=6)), 0.05
    )  # below the little finger
    palm.add(egg((0.005, 0.485, 0.030), (0.175, 0.052, 0.040)), 0.04)  # below the fingers
    fingers = Body()
    tips = []
    for i, (root, bones) in enumerate(zip(ROOTS, BONES, strict=True)):
        a = np.radians(h.spread[i])
        on, toward = np.array([np.sin(a), np.cos(a), 0]), np.array([0, 0, 1.0])
        p, line, thick, bend = np.array(root), [], [], 0
        line.append(p - on * 0.07)
        thick.append(0.052)
        r = (0.0535, 0.0550, 0.0525, 0.0465)[i] * slim
        for j, bone in enumerate(bones):
            # A joint is a short bow, not a corner.
            t0, bend = bend, bend + h.bend[i][j]
            for t in (0.0, 0.5, 1.0):
                q = np.radians(t0 + (bend - t0) * t)
                way = on * np.cos(q) + toward * np.sin(q)
                if t < 1:
                    p = p + way * r * 0.42
                    line.append(p.copy())
                    thick.append(r * (1.045 - 0.07 * j if t else 1.03 - 0.07 * j))
            n = 5
            for m in range(1, n + 1):
                p = p + way * (bone - r * 0.84) / n
                line.append(p.copy())
                u = m / n
                belly = np.sin(np.pi * u)
                thick.append(
                    r
                    * (
                        1.0
                        - 0.07 * j
                        - 0.035 * u
                        + (0.0 if j < 2 else -0.10 * u * u)
                        + (0.045 if j == 2 else -0.012) * belly
                    )
                )
        fingers.add(rod(line, thick))
        out = np.cross(np.cross(way, toward if abs(way @ toward) < 0.9 else -on), way)
        out = out / np.linalg.norm(out)
        if out @ (on * np.sin(np.radians(bend)) - toward * np.cos(np.radians(bend))) < 0:
            out = -out
        tips.append((p, way, out, thick[-1]))
    # The thumb comes off the wrist's side, turned a quarter towards the fingers.
    a, f = np.radians(h.aside), np.radians(h.front)
    way = unit([np.sin(a), np.cos(a), np.tan(f)])
    root = np.array([0.070, 0.085, 0.030])
    side = unit(np.cross(way, [0, 0, 1.0]))  # to the thumb's outer side
    pad = unit(np.cross(side, way))  # to the front
    c, s = np.cos(np.radians(h.roll)), np.sin(np.radians(h.roll))
    pad = pad * c - side * s
    p, line, thick, bend = root.copy(), [root.copy()], [0.066], 0
    bones = (0.225, 0.150, 0.120)
    for j, bone in enumerate(bones):
        t0 = bend
        bend = bend + (h.thumb[j - 1] if j else 0)
        for t in (0.0, 0.5, 1.0):
            q = np.radians(t0 + (bend - t0) * t)
            go = way * np.cos(q) + pad * np.sin(q)
            if t < 1 and j:
                p = p + go * 0.022
                line.append(p.copy())
                thick.append((0.066, 0.0555, 0.052)[j])
        n = 6
        for m in range(1, n + 1):
            p = p + go * (bone - (0.044 if j else 0)) / n
            line.append(p.copy())
            u = m / n
            thick.append(
                (
                    0.066 - 0.011 * u,
                    0.0535 - 0.003 * u - 0.002 * np.sin(np.pi * u),
                    0.0515 - 0.013 * u * u + 0.003 * np.sin(np.pi * u),
                )[j]
            )
    fingers.add(rod(line, np.array(thick) * slim))
    out = -pad * np.cos(np.radians(bend)) + way * np.sin(np.radians(bend))
    tips.append((p, go, out, thick[-1] * slim))
    # The ball of the thumb.
    ball_ = root + way * 0.115 + pad * 0.012
    palm.add(egg(ball_, (0.072, 0.155, 0.066), frame(way, pad)), 0.05)
    b.add(palm.shape, k)
    b.add(fingers.shape, 0.020)
    b.zone(
        "skin",
        lambda p: (
            (p[:, 1] > -0.09)
            & (np.minimum(palm(p), fingers(p)) < 0.02 + 0.05 * smooth(0.16, 0.06, p[:, 1]))
        ),
    )
    for i, (p, way, out, r) in enumerate(tips):
        # A nail: a thin shield let into the back of the tip.
        wide = r * (0.80 if i < 4 else 0.86)
        b.add(
            egg(p + out * r * 0.62 - way * r * 0.10, (wide, r * 1.25, r * 0.44), frame(way, out)),
            0.003,
        )
    return tips


def foot(b, k=0.0):
    """A right foot of length one seen from below: the heel at nought, the toes up, the sole to the
    front, the great toe to the right."""
    sole = Body()
    sole.add(egg((0.0, 0.115, 0.0), (0.118, 0.125, 0.105)))
    sole.add(pill((-0.022, 0.16, -0.02), (-0.045, 0.60, -0.018), 0.098, 0.105), 0.07)
    sole.add(pill((0.030, 0.20, -0.045), (0.062, 0.60, -0.028), 0.085, 0.105), 0.07)
    sole.add(egg((0.010, 0.655, 0.0), (0.200, 0.120, 0.078), turned(z=-10)), 0.05)
    sole.add(egg((0.092, 0.665, 0.018), (0.088, 0.105, 0.070)), 0.04)
    toes = Body()
    for i, (x, y, r, long) in enumerate(
        (
            (0.122, 0.775, 0.068, 0.115),
            (0.022, 0.785, 0.050, 0.108),
            (-0.062, 0.765, 0.046, 0.098),
            (-0.132, 0.728, 0.043, 0.086),
            (-0.190, 0.680, 0.040, 0.072),
        )
    ):
        a = np.radians(-4 + 3.5 * i)
        on = np.array([-np.sin(a), np.cos(a), 0])
        p = np.array([x, y, 0.0])
        toes.add(
            rod(
                [
                    p - on * 0.10,
                    p,
                    p + on * long * 0.55 + [0, 0, 0.012],
                    p + on * long + [0, 0, 0.004],
                ],
                [r * 0.86, r * 0.82, r * 0.92, r * 0.98],
            )
        )
    b.add(sole.shape, k)
    b.add(toes.shape, 0.022)
    b.zone("skin", lambda p: (p[:, 1] > 0.0) & (np.minimum(sole(p), toes(p)) < 0.02))


class Gilt(Face):
    """After the gilt copper Shakyamuni in the Patan Museum: open eyes, large curls, a knob like an
    onion."""

    eye, eye_wide, eye_rise = (0.212, 0.580), 0.262, 0.014
    lid, under = 0.024, 0.030
    brow = (
        (0.0, 0.655),
        (0.035, 0.690),
        (0.10, 0.742),
        (0.20, 0.768),
        (0.31, 0.744),
        (0.405, 0.678),
    )
    nose_wide, nose_high = 0.049, 0.132
    mouth, mouth_wide, smile = 0.225, 0.124, 0.018
    upper, lower = 0.034, 0.066
    wide, jaw = 0.985, 1.03
    curl, top, bun = 0.041, 1.47, 1.02
    lobe, mark = "full", 0.011


class Calm(Face):
    """After the gilt copper Amitabha in the National Museum of Nepal: a round, still face."""

    eye, eye_wide, eye_rise = (0.210, 0.572), 0.275, 0.008
    lid, under = 0.006, 0.030
    brow = (
        (0.0, 0.650),
        (0.035, 0.678),
        (0.10, 0.720),
        (0.20, 0.742),
        (0.31, 0.726),
        (0.41, 0.670),
    )
    nose_wide, nose_high = 0.050, 0.122
    mouth, mouth_wide, smile = 0.236, 0.118, 0.020
    upper, lower = 0.037, 0.070
    wide, jaw = 1.0, 1.08
    curl, top, bun = 0.034, 1.50, 0.92
    lobe, mark = "full", 0.010


class Clay(Face):
    """After the clay Vairocana by the water tank at Boudhanath: broad and young."""

    eye, eye_wide, eye_rise = (0.216, 0.570), 0.262, 0.016
    lid, under = 0.022, 0.034
    nose_wide, nose_high = 0.055, 0.116
    mouth, mouth_wide, smile = 0.232, 0.126, 0.022
    upper, lower = 0.040, 0.074
    wide, jaw = 1.03, 1.12
    curl, top, bun = 0.047, 1.42, 1.15
    lobe, mark = "full", 0.013


class Painted(Face):
    """After the painted stone Buddha in the wall by the prayer wheels at Boudhanath."""

    eye, eye_wide, eye_rise = (0.214, 0.582), 0.268, 0.012
    lid, under = 0.020, 0.032
    nose_wide, nose_high = 0.052, 0.120
    mouth, mouth_wide, smile = 0.238, 0.112, 0.014
    upper, lower = 0.036, 0.062
    wide, jaw = 1.04, 1.10
    curl, top, bun = 0.038, 1.45, 1.08
    lobe, mark = "full", 0.0


class Fearless(Face):
    """Slender, after the Amoghasiddhi in the Patan Museum, without the crown a Buddha in his robe
    does not wear."""

    eye, eye_wide, eye_rise = (0.208, 0.585), 0.272, 0.018
    lid, under = 0.012, 0.030
    brow = (
        (0.0, 0.660),
        (0.035, 0.698),
        (0.10, 0.752),
        (0.20, 0.778),
        (0.31, 0.752),
        (0.40, 0.690),
    )
    nose_wide, nose_high = 0.043, 0.134
    mouth, mouth_wide, smile = 0.228, 0.116, 0.020
    upper, lower = 0.031, 0.060
    wide, jaw = 0.955, 0.97
    curl, top, bun = 0.029, 1.52, 0.84
    mark = 0.009


class Shakya(Face):
    """After the dark bronze of Shakyamuni in the Patan Museum, 17th century: he calls the earth to
    witness. The robe is as thin as a skin, with a hem of cords and a fan of folds on the shoulder.
    """

    lid, under = 0.002, 0.034


TRUNK = dict(
    y=[4, 10, 17, 24, 30, 37, 45, 52, 57, 62, 66, 69],
    wide=[15.5, 15.8, 15.0, 13.4, 12.5, 13.4, 15.8, 17.4, 17.2, 13.6, 8.6, 5.2],
    front=[8.0, 9.2, 9.8, 9.3, 8.5, 8.6, 9.5, 9.8, 8.6, 6.0, 3.6, 2.6],
    back=[-9.0, -9.6, -9.4, -8.6, -8.1, -8.4, -9.3, -9.7, -9.0, -7.4, -5.8, -5.0],
)


def trunk(b, thick=False):
    """Hips, waist, chest and shoulders, as smooth as cast bronze makes them."""
    y = TRUNK["y"]
    b.add(
        loft(
            y[0],
            y[-1],
            Line(y, TRUNK["wide"]),
            Line(y, TRUNK["front"]),
            Line(y, TRUNK["back"]),
            2.25,
        ),
        near=5,
    )
    for s in (-1, 1):
        b.add(pill((s * 4.5, 65.5, -1.8), (s * 17.2, 58.8, -1.4), 4.3, 5.4), 3.5, near=4)

    def flesh(p):
        x, y, X = p[:, 0], p[:, 1], np.abs(p[:, 0])
        front = smooth(0.0, 5.0, p[:, 2])
        h = 0.75 * dome((X - 7.4) / 7.0, (y - 49.5) / 6.5) + 0.55 * dome(x / 11.5, (y - 19.0) / 9.5)
        h -= 0.30 * bell(x / 0.9) * smooth(36, 42, y) * smooth(58, 52, y)
        nipple = np.sqrt(np.clip(1 - ((X - 8.6) ** 2 + (y - 48.2) ** 2) / 0.45, 0, 1))
        h += 0.40 * np.where((x > 0) & thick, 0, nipple)
        # The navel, with the soft fold that runs through it.
        fold = 24.2 + 0.055 * X * X * smooth(7, 2, X)
        h -= 0.30 * bell((y - fold) / 0.60) * smooth(6.5, 2.0, X)
        h -= 0.85 * bell(np.hypot(x, (y - 24.6) * 0.75) / 0.80)
        # The collar bones.
        c = 61.8 + 0.10 * X
        h += 0.12 * bell((y - c) / 1.0) * smooth(1.5, 3.5, X) * smooth(14, 9, X)
        return h * front

    b.push((-17, 8, 0), (17, 66, 14), flesh)
    b.zone("skin", lambda p: p[:, 1] > 26)


def legs(b, hem=True, folds=None):
    """Both legs crossed with the soles up, the right one over the left."""
    left, right = Body(), Body()
    left.add(rod([(8, 10.2, -1), (21, 9.9, 5.5), (32.6, 9.5, 12)], [10.2, 9.9, 9.4]))
    left.add(
        rod(
            [(32.6, 9.5, 12), (20, 8.7, 15.6), (6, 7.6, 17.4), (-6, 8.4, 16.2)],
            [9.4, 8.5, 6.6, 4.6],
        ),
        1.5,
    )
    right.add(rod([(-8, 10.2, -1), (-21, 9.9, 5.5), (-32.6, 9.5, 12)], [10.2, 9.9, 9.4]))
    right.add(
        rod(
            [(-32.6, 9.5, 12), (-20, 9.8, 15.6), (-6, 11.4, 18.3), (6.5, 15.2, 17.4)],
            [9.4, 8.5, 6.4, 4.1],
        ),
        1.5,
    )
    if hem:
        band(left, (20, 8.7, 15.6), (6, 7.6, 17.4), 0.50)
        band(right, (-20, 9.8, 15.6), (-6, 11.4, 18.3), 0.72)
    if folds:
        drape(left, (31, 9.4, 11), (6, 7.8, 17.4), -0.6, *folds)
        drape(right, (-31, 9.6, 11), (-6, 11.4, 18.3), 0.6, *folds)
    b.add(left.shape, 2.5, near=3)
    # The left foot lies on the right thigh, under the shin; only its toes come out behind.
    with b.within(
        (-9.5, 16.0, 11.5), frame((-15.5, 1.6, -5.5), (0.0, 1.0, 0.25)) @ np.diag([-1, 1, 1]), 17.0
    ):
        foot(b, 0.02)
    b.add(right.shape, 0.5, near=3)
    with b.within((7.6, 16.6, 17.2), frame((17.0, 3.2, -6.4), (-0.10, 0.92, 0.42)), 17.6):
        foot(b, 0.05)


def band(b, a, c, t0, wide=1.15, high=0.34, thick=9.0):
    """A hem round a limb from a to c: two cords with beads between. ``thick`` is the limb's own
    half."""
    a, c = np.float32(a), np.float32(c)
    way = np.float32(unit(c - a))
    at = a + (c - a) * t0
    side = np.float32(unit(np.cross(way, (0, 1, 0))))
    up = np.cross(side, way)

    def f(p):
        q = p - at
        t = q @ way
        off = np.sqrt(np.maximum((q * q).sum(1) - t * t, 0))
        turn = np.arctan2(q @ side, q @ up)
        beads = 0.5 + 0.5 * np.cos(turn * 46)
        cloth = smooth(wide + 0.3, wide - 0.3, t) * smooth(-10, -4, t) * 0.10
        return (
            high * (bell((np.abs(t) - wide) / 0.30) + 0.75 * bell(t / 0.42) * beads) + cloth
        ) * smooth(thick + 1.4, thick + 0.6, off)

    b.push(at - 11, at + 11, f)


OPEN = [
    (11.2, 66.8, -0.5),
    (11.0, 63.5, 4.5),
    (8.7, 55.8, 9),
    (4.4, 48.8, 10),
    (-0.8, 44.6, 10),
    (-7.2, 42.8, 9),
    (-13.6, 43.3, 5),
    (-16.2, 44.0, -1),
    (-13.0, 45.4, -7),
    (-6.0, 49.4, -10),
    (1.5, 55.4, -10),
    (7.2, 62.0, -8),
    (10.4, 66.2, -4.5),
]


def fold(x):
    """A row of folds, one to every whole x: round backs that lean over narrow valleys."""
    a = 2 * np.pi * x
    return (0.5 + 0.5 * np.cos(a + 0.55 * np.sin(a))) ** 1.25


def beads(t, high=1.0):
    return high * np.sqrt(np.clip(1 - t * t, 0, 1))


def hem(b, points=OPEN, cords=4, gap=0.85, high=0.42, cloth=0.28, pleats=0.0, every=2.6, down=26.0):
    """The robe leaves the right shoulder bare: its hem and the cloth below it, plain or pleated."""
    line = Seam(b, points, closed=True)
    lo, hi = line.box(down)
    lo, hi = np.maximum(lo, (-19, 6, -15)), np.minimum(hi, (19, 69, 15))
    # Far from the hem the way to it jumps from its front to its back: evened out for the cloth and
    # its folds.
    n = np.ceil(hi - lo).astype(int) + 1
    grid = np.stack(np.meshgrid(*[lo[i] + np.arange(n[i]) for i in range(3)], indexing="ij"), -1)
    even = gaussian_filter(line(np.float32(grid.reshape(-1, 3)))[0].reshape(n), 2.2, mode="nearest")

    def f(p):
        t, s = line(p)
        far = map_coordinates(even, (p - lo).T, order=3, prefilter=False, mode="nearest")
        h = cloth * smooth(-0.1, 0.35, t) * smooth(down - 2, down - 10, far)
        for i in range(cords):
            h = h + beads((t - 0.45 - gap * i) / (gap * 0.47), high * (1 - 0.10 * i))
        if pleats:
            # Folds that follow the hem.
            u = far - cords * gap - 0.4
            sway = 0.35 * np.sin(p[:, 0] * 0.31 + p[:, 1] * 0.12 + 1.3) + 0.25 * np.sin(
                p[:, 0] * 0.23 - p[:, 1] * 0.41
            )
            h = h + pleats * fold((u + sway) / every) * smooth(0, 1.2, u) * smooth(
                down - 2, down - 12, far
            ) * smooth(15.8, 12.8, p[:, 0])
        # It is lost under the right arm and in the left sleeve.
        return h * smooth(-16.6, -14.0, p[:, 0]) * smooth(19.0, 16.6, p[:, 0])

    b.push(lo, hi, f)
    b.zone("robe", lambda p: (p[:, 1] < 69) & (p[:, 1] > 26) & ((line(p)[0] > 0) | (p[:, 0] > 13)))
    b.zone(
        "hem",
        lambda p: (
            (p[:, 1] < 69)
            & (p[:, 1] > 30)
            & (np.abs(line(p)[0] - cords * gap / 2) < cords * gap / 2 + 0.05)
            & (np.abs(p[:, 0]) < 15.6)
        ),
    )
    return line


def fan(b, at=(10.4, 65.8, -0.6), long=9.2, folds=9, spread=78):
    """The robe's end lies on the left shoulder in a fan of folds with a wavy edge."""
    c, a = np.float32(at), np.radians(spread)

    def f(p):
        q = p - c
        r = np.sqrt((q * q).sum(1))
        turn = np.arctan2(q[:, 2], q[:, 0] - 0.35 * q[:, 1])
        wave = np.cos(np.pi * folds * turn / a)
        edge = long + 0.24 * wave
        on = smooth(a + 0.03, a - 0.03, np.abs(turn)) * smooth(0.0, 0.8, q[:, 0] + 0.4)
        ridge = (0.5 + 0.5 * wave) * smooth(1.5, 6.0, r) * 0.42
        return (
            on
            * smooth(edge + 0.10, edge - 0.16, r)
            * (0.34 + ridge + 0.20 * bell((r - edge + 0.42) / 0.22))
        )

    b.push((9, 52, -13), (26, 70, 13), f)


def spill(b, wide=8.0, deep=8.5, folds=9, at=(-0.5, 0.0, 15.0), high=1.0):
    """The robe's end spread out in front of the ankles, a fan of folds on the seat."""
    c = np.float32(at)

    def f(p):
        x, y, z = p[:, 0] - c[0], p[:, 1] - c[1], p[:, 2] - c[2]
        turn = np.arctan2(x / wide, z / deep)
        r = np.hypot(x / wide, z / deep)
        wave = np.cos(turn * folds * 2)
        edge = 1 + 0.035 * wave
        top = high * (
            0.55
            + 0.55 * np.abs(np.cos(turn * folds)) ** 1.4 * smooth(0.25, 0.8, r)
            + 5.5 * np.clip(1 - r, 0, 1) ** 1.6
        )
        rim = 0.25 * bell((r - edge + 0.09) / 0.035)
        d = np.maximum((r - edge) * min(wide, deep) * 0.9, (y - top - rim) * 0.62)
        return np.maximum(d, -y - 0.5)

    b.add(
        (c + [-wide * 1.1, -0.5, -deep * 0.4], c + [wide * 1.1, 6.5 * high + 0.6, deep * 1.1], f),
        0.25,
    )


def drape(b, a, c, at, high=0.32, every=3.0, lean=0.16, reach=11):
    """Folds that run round a limb from a to c, in bows."""
    a, c = np.float32(a), np.float32(c)
    way = np.float32(unit(c - a))
    long = float(np.linalg.norm(c - a))
    side = np.float32(unit(np.cross(way, (0, 1, 0))))
    up = np.cross(side, way)

    def f(p):
        q = p - a
        t = q @ way
        turn = np.arctan2(q @ side, q @ up) - at
        turn = (turn + np.pi) % (2 * np.pi) - np.pi
        x = (t + lean * turn * turn * reach * 0.5 + 0.5 * np.sin(turn * 2.3 + t * 0.4)) / every
        off = np.sqrt(np.maximum((q * q).sum(1) - t * t, 0))
        return (
            high
            * fold(x)
            * smooth(-0.5, 4.0, t)
            * smooth(long + 0.5, long - 3.0, t)
            * smooth(2.8, 1.2, np.abs(turn))
            * smooth(reach - 0.2, reach - 1.2, off)
        )

    b.push(np.minimum(a, c) - reach, np.maximum(a, c) + reach, f)


def lotus(b, rx=40.0, rz=22.5, cz=6.0, high=13.0, n=30, rows=2, bead=True):
    """A lotus to sit on: a rim of beads, a row of petals that point up and one that points down."""
    v = (
        Line(
            [0, 0.10, 0.12, 0.17, 0.20, 0.30, 0.50, 0.54, 0.58, 0.74, 0.88, 0.90, 1.0],
            [
                0.955,
                0.955,
                0.950,
                0.945,
                0.955,
                0.945,
                0.880,
                0.870,
                0.880,
                0.945,
                1.000,
                1.045,
                1.05,
            ],
        )
        if rows == 2
        else Line(
            [0, 0.16, 0.20, 0.30, 0.62, 0.90, 0.94, 1.0],
            [0.955, 0.955, 0.940, 0.95, 0.90, 0.80, 0.90, 0.92],
        )
    )
    y = np.linspace(0, 1, 200)
    k = v(np.float32(y))[::-1]
    low = -high
    ys = low + (y * high)
    b.add(
        loft(low, 0.0, Line(ys, rx * k), Line(ys, cz + rz * k), Line(ys, cz - rz * k), 2.25),
        0.0,
        near=2.5,
    )
    # Round the rim, evenly.
    b.zone("lotus", lambda p: p[:, 1] < -0.02)
    a = np.linspace(-np.pi, np.pi, 1441)
    e = np.stack(
        [
            rx * np.sign(np.sin(a)) * np.abs(np.sin(a)) ** (2 / 2.25),
            rz * np.sign(np.cos(a)) * np.abs(np.cos(a)) ** (2 / 2.25),
        ],
        1,
    )
    way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(e, axis=0), axis=1))]
    turn = np.arctan2(e[:, 0] / rx, e[:, 1] / rz)
    turn[0], turn[-1] = -np.pi, np.pi
    around = Line(turn + np.arange(len(turn)) * 1e-9, way / way[-1])
    pitch = way[-1] / n
    outline = Line(
        [-1.05, -0.9, -0.5, 0.0, 0.45, 0.78, 0.94, 1.0, 1.05],
        [0.62, 0.78, 0.95, 1.0, 0.90, 0.60, 0.26, 0.05, 0.02],
    )

    def petal(u, v, wide, thick):
        w = outline(v) * wide
        r = np.abs(u) / np.maximum(w, 1e-3)
        body = np.clip(1 - r**2.4, 0, 1) ** 0.7 * thick * np.clip((1 - v) / 0.45, 0, 1) ** 0.7
        inner = (
            np.clip(
                1
                - (np.abs(u) / np.maximum(w * 0.62, 1e-3)) ** 2
                - np.clip((v - 0.05) / 0.62, -1.3, 1.3) ** 2,
                0,
                1,
            )
            ** 0.75
        )
        rim = 0.16 * bell((r - 0.86) / 0.10) * smooth(1.0, 0.7, v)
        return np.where(
            (v > -1.05) & (v < 1.0),
            body * (0.72 + 0.28 * smooth(-1, 0.3, v)) + thick * 0.55 * inner + rim,
            0,
        )

    def f(p):
        a = np.arctan2(p[:, 0] / rx, (p[:, 2] - cz) / rz)
        s = around(a) * n
        y = -p[:, 1] / high
        h = np.zeros_like(y)
        spans = (
            ((0.20, 0.52, 0.0, 1), (0.55, 0.89, 0.5, -1)) if rows == 2 else ((0.20, 0.90, 0.0, 1),)
        )
        for top, low_, shift, up in spans:
            t = ((low_ - y) / (low_ - top) * 2 - 1) * up
            if up < 0:
                t = -(((low_ - y) / (low_ - top)) * 2 - 1)
            u = ((s + shift) % 1 - 0.5) * pitch
            q = ((s + shift + 0.5) % 1 - 0.5) * pitch
            thick = pitch * 0.23
            h = np.maximum(h, petal(u, t, pitch * 0.50, thick))
            h = np.maximum(
                h, petal(q, t * 1.0 - 0.02, pitch * 0.36, thick * 0.45) * smooth(0.0, 0.3, t)
            )
        if bead:
            c = 0.10
            u = ((s * 5) % 1 - 0.5) * pitch / 5
            r = pitch / 10.2
            h = np.maximum(
                h, 1.35 * np.sqrt(np.clip(r * r - u * u - (p[:, 1] + c * high) ** 2, 0, None))
            )
        return h

    m = pitch * 0.5
    b.push((-rx * 1.05 - m, low, cz - rz * 1.05 - m), (rx * 1.05 + m, -0.01, cz + rz * 1.05 + m), f)


def flowers(b, line, t0=0.9, wide=2.0, every=2.5, high=0.20):
    """A band of small flowers along a hem."""
    lo, hi = line.box(4)

    def f(p):
        t, s = line(p)
        v = (t - t0 - wide / 2) / (wide / 2)
        u = ((s / every) % 1 - 0.5) * every / (wide / 2)
        r, a = np.hypot(u, v), np.arctan2(v, u)
        leaf = np.clip(1 - (r / (0.62 + 0.24 * np.cos(5 * a))) ** 2, 0, 1) ** 0.5
        bud = np.clip(1 - (np.hypot(np.abs(u) - every / wide, v) / 0.30) ** 2, 0, 1) ** 0.5
        return high * (np.maximum(leaf, bud) - 0.8 * bell(r / 0.16)) * (np.abs(v) < 1.02)

    b.push(lo, hi, f)


def ground(b, y=0.0):
    """Nothing below the seat."""
    b.stroke((-60, -40, -40), (60, y + 1, 60), lambda p, d: np.maximum(d, y - p[:, 1]))


def seat_arm(
    b, side, elbow=(21.8, 36.6, -1.6), wrist=(10.4, 21.6, 13.0), thick=(5.5, 4.9, 4.25, 3.7, 1.75)
):
    """An arm that hangs from the shoulder and bends to the lap or to wherever its hand is."""
    e, w = np.array(elbow, float), np.array(wrist, float)
    s = np.array([18.0, 57.4, -1.2])
    m = (s + e) / 2 + [0.7, -1.0, -1.0]
    n = e + (w - e) * 0.5 + [0.9, -0.6, 0]
    limb = rod(np.array([s, m, e, n, w]) * [side, 1, 1], thick)
    b.add(limb, 2.2)
    b.zone("robe" if side > 0 else "skin", lambda p: limb[2](p) < 0.7)
    return (m * [side, 1, 1], e * [side, 1, 1])


def seat_head(b, f, bow=5):
    with b.within((0, 71.4, 1.0), turned(x=bow), 18.6):
        neck(b, f)
        head(b, f)
        face_zones(b, f)


def face_zones(b, f):
    """What a painter picks out on a face."""
    ex, ey = f.eye
    inner, outer = ex - f.eye_wide / 2, ex + f.eye_wide / 2
    brow = Line(*zip(*f.brow, strict=True))
    front = lambda p: p[:, 2] > 0.1

    def eye(p):
        s = (np.abs(p[:, 0]) - inner) / (outer - inner)
        arch = np.clip(4 * s * (1 - s), 0, 1) ** 0.75
        line = ey + f.eye_rise * (2 * s - 1) + 0.007 * np.sin(np.pi * 2 * np.clip(s, 0, 1))
        return line + f.lid * arch, line - f.under * arch, (s > 0) & (s < 1) & front(p)

    seam, bow, full = mouth(f)

    def lips(p):
        q = np.minimum(np.abs(p[:, 0]) * 0.115 / f.mouth_wide, 0.2)
        y = p[:, 1] - seam(q)
        return (y < bow(q) * 1.04 + 0.002) & (y > -full(q) * 1.02 - 0.002) & (q < 0.119) & front(p)

    def white(p):
        t, u, on = eye(p)
        return on & (p[:, 1] < t + 0.002) & (p[:, 1] > u - 0.002)

    def pupil(p):
        t, u, on = eye(p)
        # Half under the lid: he looks down.
        return white(p) & (np.hypot(np.abs(p[:, 0]) - ex, p[:, 1] - ey + 0.004) < 0.040)

    def lash(p):
        t, u, on = eye(p)
        return on & ((np.abs(p[:, 1] - t - 0.004) < 0.0055) | (np.abs(p[:, 1] - u + 0.004) < 0.003))

    b.zone(
        "skin", lambda p: p[:, 1] > np.where(np.hypot(p[:, 0], p[:, 2] + 0.05) < 0.34, -0.42, -0.06)
    )
    b.zone("lips", lips)
    b.zone("white", white)
    b.zone("dark", pupil)
    b.zone("dark", lash)
    b.zone(
        "dark",
        lambda p: (
            front(p)
            & (np.abs(p[:, 0]) < f.brow[-1][0])
            & (np.abs(p[:, 0]) > 0.03)
            & (np.abs(p[:, 1] - brow(np.minimum(np.abs(p[:, 0]), 0.4))) < 0.010)
        ),
    )
    if f.mark:
        b.zone("mark", lambda p: front(p) & (np.hypot(p[:, 0], p[:, 1] - 0.745) < 0.024))
    bare = loft(-0.055, f.top, *skull(f), POWER)[2]

    def hair(p):
        above = p[:, 1] - hairline(np.arctan2(p[:, 0], p[:, 2] + 0.03))
        # A curl's lower half hangs over the brow.
        return ((above > -0.004) | ((above > -0.07) & (bare(p) > 0.012))) & ~(
            (np.abs(p[:, 0]) > 0.40) & (p[:, 1] < 0.64)
        )

    b.zone("hair", hair)
    b.zone("jewel", lambda p: p[:, 1] > f.top - 0.03)


def held(bend, spread, aside, front, thumb, roll):
    h = Hold()
    h.bend, h.spread, h.aside, h.front, h.thumb, h.roll = bend, spread, aside, front, thumb, roll
    return h


# Thumb and first finger closed to a ring, tip to tip.
RING = held(
    ((69.8, 62.9, 28.7), (10, 14, 9), (7, 9, 7), (5, 8, 6)),
    (4, 0, -5, -12),
    25.0,
    25.9,
    (16.3, 25.3),
    64.3,
)


def lap_hand(
    b,
    hold=None,
    at=(9.9, 21.2, 13.4),
    way=(-17.0, -0.8, 0.8),
    palm=(0.05, 1, 0.12),
    side=1,
    size=18.0,
):
    """A hand that lies in the lap, palm up. ``side`` 1 is the left hand, -1 the right one."""
    h = hold or held(
        ((7, 9, 7), (5, 7, 6), (6, 8, 6), (10, 9, 6)), (3, 1, -1, -4), 26, 30, (10, 12), 50
    )
    with b.within(at, frame(way, palm) @ np.diag([-side, 1, 1]), size):
        hand(b, h, 0.06)


def shakya(b):
    trunk(b)
    legs(b)
    spill(b)
    hem(b)
    # The left hand rests in the lap, the right one reaches over the shin to the ground.
    a, e = seat_arm(b, 1)
    c, g = seat_arm(b, -1, (21.2, 37.2, 1.4), (21.4, 21.0, 20.2))
    fan(b)
    cuff(b, a, e, 0.62)
    cuff(b, c, g, 0.62)
    lap_hand(b)
    down = held(
        ((13, 8, 5), (11, 8, 5), (12, 9, 6), (15, 10, 6)), (3, 1, -1.5, -5), 24, 14, (6, 8), 35
    )
    with b.within((-21.4, 20.4, 21.0), frame((-0.2, -17.0, 7.6), (0, -0.42, -0.9)), 18.6):
        hand(b, down, 0.06)
    seat_head(b, Shakya(), 5)
    ground(b)


def cuff(b, a, c, t0, high=0.30):
    """A sleeve's hem: one cord round the arm."""
    a, c = np.float32(a), np.float32(c)
    way = np.float32(unit(c - a))
    at = a + (c - a) * t0

    def f(p):
        q = p - at
        t = q @ way
        off = np.sqrt(np.maximum((q * q).sum(1) - t * t, 0))
        return (high * bell(t / 0.34) + 0.16 * smooth(0.0, -0.4, t) * smooth(-5, -3, t)) * smooth(
            6.2, 5.6, off
        )

    b.push(at - 7, at + 7, f)


def gilt(b):
    """Calling the earth to witness, gilt copper: a hem of flowers and a wide fan of pleats before
    him."""
    trunk(b, True)
    legs(b, hem=False)
    spill(b, 17.5, 12.0, 13, (0, 0, 14.5), 1.1)
    line = hem(b, cords=2, gap=3.1, high=0.34, cloth=0.30)
    flowers(b, line, 1.05, 2.1, 2.5, 0.24)
    a, e = seat_arm(b, 1)
    c, g = seat_arm(b, -1, (21.2, 37.2, 1.4), (21.4, 21.0, 20.2))
    fan(b, folds=11, long=9.6)
    cuff(b, a, e, 0.60)
    lap_hand(b)
    down = held(
        ((10, 8, 5), (13, 9, 6), (15, 10, 7), (14, 10, 6)), (4, 1, -2, -6), 27, 12, (6, 10), 35
    )
    with b.within((-21.4, 20.4, 21.0), frame((0.6, -17.0, 7.6), (0, -0.42, -0.9)), 18.6):
        hand(b, down, 0.06)
    seat_head(b, Gilt(), 4)
    ground(b)
    lotus(b, 41.5, 23.0, 7.0, 13.5, 32)


def amitabha(b):
    """Deep in meditation, both hands in the lap, in a pleated robe before a halo of flames."""
    trunk(b, True)
    legs(b, hem=False, folds=(0.34, 3.1))
    spill(b, 13.0, 10.5, 11, (0, 0, 14.5), 1.05)
    hem(b, cords=3, gap=0.8, high=0.38, cloth=0.30, pleats=0.42, every=2.7)
    a, e = seat_arm(b, 1, (22.0, 36.0, -0.6), (10.0, 23.0, 13.2))
    seat_arm(b, -1, (22.0, 36.0, -0.6), (10.0, 25.4, 13.6))
    fan(b, folds=11)
    drape(b, a, e, 0.0, 0.30, 2.6, 0.10, 7)
    # The right hand lies on the left one and the tips of the thumbs meet.
    under = held(
        ((7, 9, 7), (5, 7, 6), (6, 8, 6), (10, 9, 6)), (3, 1, -1, -4), 8.8, 33.2, (6.5, 8.5), 55
    )
    over = held(
        ((6, 8, 6), (5, 7, 5), (6, 7, 5), (9, 8, 6)), (2, 0, -1, -3), 5.2, 14.0, (7.4, 9.6), 60
    )
    lap_hand(b, under, (10.2, 21.4, 13.8), (-17, -0.3, 0.7))
    lap_hand(b, over, (-10.0, 24.2, 14.6), (17, -0.5, 0.5), (-0.03, 1, 0.14), -1)
    seat_head(b, Calm(), 7)
    ground(b)
    lotus(b, 41.0, 22.5, 7.0, 12.5, 26)
    halo(b)


def halo(b):
    """Behind him two rings of light, edged with flames."""
    z = -12.6

    def ring(x, y, cx, cy, rx, ry):
        q = np.hypot((x - cx) / rx, (y - cy) / ry)
        g = np.hypot((x - cx) / rx**2, (y - cy) / ry**2)
        return q * (q - 1) / np.maximum(g, 1e-4), np.arctan2((x - cx) / rx, (y - cy) / ry)

    def f(p):
        x, y = p[:, 0], p[:, 1]
        d0, a0 = ring(x, y, 0, 36, 33, 38)
        d1, a1 = ring(x, y, 0, 86, 17.5, 21)
        d, a = np.where(d0 < d1, d0, d1), np.where(d0 < d1, a0 * 1.9, a1)
        n = 9
        lean = a * n - np.sign(a) * d * 0.33
        tongue = np.abs(np.cos(lean))
        edge = 5.6 + 2.0 * tongue**0.8 + 3.5 * bell(np.hypot(x / 4.0, (y - 112) / 5.0))
        t = (
            0.55
            + 0.75 * (0.5 + 0.5 * np.cos(2 * lean)) * smooth(0.4, 2.0, d)
            + 0.9 * bell((d - 0.1) / 0.55)
            + 0.55 * bell((d + 1.7) / 0.4)
            + 0.5 * bell((d - edge + 0.7) / 0.5)
        )
        t = t + 0.22 * np.abs(np.sin(a * 24)) * smooth(-2.4, -3.2, d)
        e = np.maximum(np.maximum((d - edge) * 0.8, (np.abs(p[:, 2] - z) - t) * 0.7), -(y + 11.5))
        return e

    b.add((np.float32([-46, -12, z - 3]), np.float32([46, 124, z + 3]), f), 0.4)
    b.zone("halo", lambda p: (p[:, 2] < z + 3) & (f(p) < 0.12))
    b.add(slab((0, -5, z + 4), (13, 5.5, 4.5), 0.8), 0.5)


def fearless(b):
    """The right hand raised, the palm to whoever comes: have no fear."""
    trunk(b, True)
    legs(b)
    spill(b, 10.5, 9.5, 9, (0, 0, 14.8), 1.0)
    hem(b, cords=3, gap=0.8, high=0.36, cloth=0.28, pleats=0.30, every=3.4)
    seat_arm(b, 1)
    c, g = seat_arm(b, -1, (23.0, 36.8, 2.6), (19.0, 47.5, 16.5), (5.5, 4.9, 4.1, 3.5, 1.75))
    fan(b)
    lap_hand(b)
    up = held(((5, 6, 5), (3, 5, 4), (5, 7, 5), (10, 10, 7)), (3, 1, -1, -4), 24, 26, (14, 16), 45)
    with b.within((-18.9, 48.6, 16.9), frame((0.8, 17.0, 1.4), (0.10, -0.08, 1)), 17.6):
        hand(b, up, 0.06)
    seat_head(b, Fearless(), 3)
    ground(b)
    lotus(b, 40.0, 22.0, 7.0, 12.0, 24, 1)


def bowl(b, at, r=5.6):
    x, y, z = at
    top = y + r * 0.42
    pot = Body()
    pot.add(egg(at, (r, r * 0.86, r)))

    def hollow(p, d):
        near = np.hypot(p[:, 0] - x, p[:, 2] - z)
        inner = r * 0.82 - np.sqrt(near**2 + ((p[:, 1] - top) / 0.75) ** 2)
        d = np.maximum(d, np.maximum(p[:, 1] - top, inner))
        return blend(d, np.hypot(near - r * 0.90, p[:, 1] - top) - 0.42, 0.3)

    pot.stroke((x - r - 1, y - r - 1, z - r - 1), (x + r + 1, y + r + 1, z + r + 1), hollow)
    b.add(pot.shape, 0.1)
    b.zone(
        "bowl",
        lambda p: (
            ((p[:, 0] - x) ** 2 + (p[:, 1] - y) ** 2 + (p[:, 2] - z) ** 2 < (r + 0.7) ** 2)
            & (p[:, 1] > y - r * 0.75)
        ),
    )


def painted(b):
    """The right hand open in giving, a bowl in the left: the painted stone Buddha by the wheels."""
    trunk(b, True)
    legs(b, hem=False, folds=(0.45, 4.4))
    spill(b, 15.0, 11.0, 9, (0, 0, 14.5), 1.2)
    hem(b, cords=2, gap=1.0, high=0.45, cloth=0.40, pleats=0.55, every=3.9)
    a, e = seat_arm(b, 1, (22.0, 36.0, -0.6), (9.6, 21.8, 14.0))
    seat_arm(b, -1, (22.6, 36.0, 2.6), (23.6, 21.6, 20.0))
    fan(b, folds=7)
    drape(b, a, e, 0.0, 0.40, 3.4, 0.10, 7)
    lap_hand(b, None, (9.2, 20.8, 14.6), (-17, -0.3, 0.7))
    bowl(b, (-1.0, 27.0, 14.6))
    give = held(
        ((-4, 6, 6), (-6, 6, 6), (-5, 7, 6), (-2, 8, 6)), (3, 1, -1.5, -5), 30, 18, (8, 12), 40
    )
    with b.within((-23.8, 21.6, 21.6), frame((-0.6, -15.5, 9.0), (0.06, 0.50, 0.87)), 18.2):
        hand(b, give, 0.06)
    seat_head(b, Painted(), 4)
    ground(b)
    lotus(b, 40.0, 23.5, 7.5, 13.5, 20)


def teaching(b):
    """Turning the wheel of the teaching: both hands before the heart."""
    trunk(b, True)
    legs(b, folds=(0.36, 3.6))
    spill(b, 14.0, 10.5, 9, (0, 0, 14.5), 1.1)
    hem(b, cords=3, gap=0.9, high=0.40, cloth=0.32, pleats=0.45, every=3.0)
    a, e = seat_arm(b, 1, (23.4, 37.0, 0.4), (10.6, 42.0, 14.6), (5.5, 4.9, 4.2, 3.5, 1.75))
    seat_arm(b, -1, (23.4, 37.0, 0.4), (9.4, 43.0, 14.8), (5.5, 4.9, 4.2, 3.5, 1.75))
    fan(b, folds=9)
    drape(b, a, e, 0.0, 0.32, 3.0, 0.10, 7)
    with b.within((-9.0, 43.4, 15.6), frame((4.4, 15.0, 1.0), (0.30, -0.10, 1)), 16.6):
        hand(b, RING, 0.06)
    # The left hand turns its palm to the heart and touches the ring.
    left = held(
        ((58, 58, 26), (30, 34, 20), (30, 32, 18), (28, 28, 16)),
        (3, 0, -2, -5),
        22,
        34,
        (14, 22),
        62,
    )
    with b.within(
        (10.6, 40.4, 15.8),
        frame((-13.0, 8.4, 2.6), (0.16, 0.42, -0.88)) @ np.diag([-1, 1, 1]),
        16.6,
    ):
        hand(b, left, 0.06)
    seat_head(b, Clay(), 4)
    ground(b)
    lotus(b, 40.0, 22.5, 7.0, 12.5, 22, 1)


FIGURES = dict(
    shakya=shakya,
    gilt=gilt,
    amitabha=amitabha,
    fearless=fearless,
    painted=painted,
    teaching=teaching,
)

GOLD, BLACK, IVORY, RED = (
    (0.80, 0.56, 0.18),
    (0.035, 0.032, 0.036),
    (0.78, 0.73, 0.62),
    (0.58, 0.11, 0.09),
)
# On metal only the hair, the eyes and the lips are painted; stone and clay are painted all over.
FACE = dict(hair=(0.045, 0.11, 0.34), lips=(0.62, 0.17, 0.13), white=IVORY, dark=BLACK, mark=RED)
PAINT = dict(
    painted=dict(
        skin=GOLD,
        robe=(0.50, 0.055, 0.05),
        hem=(0.78, 0.55, 0.17),
        hair=BLACK,
        jewel=GOLD,
        bowl=(0.09, 0.09, 0.11),
        lotus=(0.30, 0.13, 0.11),
        flower=(0.86, 0.66, 0.24),
    ),
    teaching=dict(
        skin=(0.87, 0.85, 0.79),
        robe=(0.74, 0.34, 0.08),
        hem=(0.12, 0.30, 0.20),
        jewel=GOLD,
        lotus=(0.76, 0.42, 0.44),
        flower=(0.88, 0.62, 0.20),
    ),
    fearless=dict(
        skin=(0.15, 0.37, 0.21),
        robe=(0.55, 0.075, 0.06),
        hem=GOLD,
        jewel=GOLD,
        lotus=(0.80, 0.52, 0.50),
        flower=GOLD,
    ),
)


def strewn(b, p, apart=5.0, wide=0.66):
    """Small flowers with five leaves, strewn by hand over the whole surface: where one is, and how
    far from its middle."""
    if not hasattr(b, "flowers"):
        v = b.onto(b.mesh(0.9)[0], steps=2)
        dice = np.random.default_rng(len(v))
        v = v[dice.permutation(len(v))]
        tree, free, at = cKDTree(v), np.ones(len(v), bool), []
        for i in range(len(v)):
            if free[i]:
                at.append(i)
                free[tree.query_ball_point(v[i], apart * dice.uniform(0.92, 1.12))] = False
        at = v[at]
        out = unit(b.slope(at, 0.4))
        side = unit(np.cross(out, dice.standard_normal((len(at), 3))))
        b.flowers = cKDTree(at), at, side, np.cross(out, side)
    tree, at, side, up = b.flowers
    far, i = tree.query(p, distance_upper_bound=wide * 1.3)
    on = np.isfinite(far)
    r = np.full(len(p), 9.0, np.float32)
    q = p[on] - at[i[on]]
    u, v = (q * side[i[on]]).sum(1), (q * up[i[on]]).sum(1)
    r[on] = np.hypot(u, v) / (wide * (0.78 + 0.32 * np.cos(5 * np.arctan2(v, u))))
    return r < 1, r


def colours(b, name, p):
    """The painter's colour at each point, as the eye sees it, and how much paint is there when the
    figure is cast in metal: all of it on hair, eyes and lips. What else a figure made to be painted
    wears counts half, and the shader leaves it off the metal."""
    zone, names = b.zones_at(p)
    if name in PAINT:
        look = {**FACE, **PAINT[name]}
        full = True
    else:
        look = {
            **FACE,
            "skin": GOLD,
            "robe": GOLD,
            "hem": GOLD,
            "jewel": GOLD,
            "lotus": GOLD,
            "bowl": GOLD,
        }
        full = False
    table = np.float32([look.get(n, look.get("robe", GOLD)) for n in names])
    tint = table[zone].copy()
    painted = np.isin(zone, [i for i, n in enumerate(names) if n in FACE]).astype(np.float32)
    if full:
        painted = 0.5 + 0.5 * painted
        robe = np.array([n in ("robe", "") for n in names])[zone] & (p[:, 1] > 1)
        on, r = strewn(b, p)
        tint[robe & on & (r > 0.16)] = look["flower"]
        petals = np.array([n == "lotus" for n in names])[zone]
        tint[petals] *= (0.86 + 0.14 * np.cos(p[petals, 0] * 0.9))[:, None]
    return tint, painted

"""Builds godot/boudha/Stupa.glb, the parts of the Boudhanath Stupa, each at three levels of detail.

    uv venv --python 3.13 .venv
    uv pip install --python .venv/bin/python bpy numpy scipy scikit-image pillow
    .venv/bin/python paint.py ../../boudha
    .venv/bin/python build.py ../../boudha/Stupa.glb

The sizes in plan are BoudhaPlan's (godot/src/Core/Kathmandu/BoudhaPlan.cs); what they were read
from is in docs/kathmandu-boudhanath.md. Parts are called <name>_<level>: 0 close by, 2 far away.
"""

import json
import os
import re
import sys
import time
from concurrent.futures import ProcessPoolExecutor

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from shape import (
    BRICK,
    DOME,
    LIT,
    PAINT,
    PAVING,
    SOOT,
    STONE,
    WALL,
    WHITE,
    Glb,
    Part,
    gilt_uv,
    openness,
    soft,
    spin,
    wobble,
)

PLAN = open(
    os.path.join(
        os.path.dirname(os.path.abspath(__file__)), "../../src/Core/Kathmandu/BoudhaPlan.cs"
    )
).read()


def size(name):
    return float(re.search(rf"\b{name} = (\d*\.?\d+)f?\b", PLAN)[1])


PLINTHS = [
    tuple(float(v) for v in m)
    for m in re.findall(r"new\(([\d.]+)f, ([\d.]+)f, ([\d.]+)f, ([\d.]+)f\)", PLAN)
]
PLINTHS = PLINTHS or [
    tuple(float(v) for v in m)
    for m in re.findall(r"\(([\d.]+)f?, ([\d.]+)f, ([\d.]+)f, ([\d.]+)f\)", PLAN)
]
WALL_AT, THICK, SIDES = size("Wall"), size("Thick"), int(size("Sides"))
DOME_FOOT, DOME_R, DOME_UP = size("DomeFoot"), size("DomeRadius"), size("DomeHigh")
HARMIKA, SPIRE, PARASOL, FINIAL = size("Harmika"), size("Spire"), size("Parasol"), size("Finial")
GATE = size("Gate")
NICHES = 108

MAROON, RED, OCHRE = (0.30, 0.075, 0.055), (0.62, 0.10, 0.075), (0.86, 0.60, 0.20)
BLUE, GREEN, SAFFRON, IRON = (
    (0.10, 0.27, 0.62),
    (0.08, 0.40, 0.24),
    (0.93, 0.56, 0.10),
    (0.13, 0.12, 0.115),
)
GOLD = (1.0, 1.0, 1.0)
# The painted eyes stay as they are, and so does the shade on them, whatever is hung up over them.
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "eyes_shade.json")) as f:
    EYES_SHADE = json.load(f)


def square(h):
    return [(-h, h), (h, h), (h, -h), (-h, -h)]


def outline(plinth):
    """The twenty corners of a plinth, counterclockwise seen from above."""
    out, half, corner, _ = plinth
    q = [(half, out), (half, corner), (corner, corner), (corner, half), (out, half)]
    path = []
    for _ in range(4):
        path += q
        q = [(z, -x) for x, z in q]
    return path


def inside(plinth, x, z):
    out, half, corner, _ = plinth
    a, b = np.abs(x), np.abs(z)
    return (a < out) & (b < half) | (b < out) & (a < half) | (a < corner) & (b < corner)


def beyond(plinth, x, z):
    """How far a point lies outside a plinth, and how far along the wall next to it."""
    path = np.array(outline(plinth))
    best, along = np.full(np.shape(x), 1e9), np.zeros(np.shape(x))
    s = 0.0
    for a, b in zip(path, np.roll(path, -1, 0), strict=True):
        d = b - a
        n = np.linalg.norm(d)
        t = np.clip(((x - a[0]) * d[0] + (z - a[1]) * d[1]) / n / n, 0, 1)
        far = np.hypot(x - a[0] - t * d[0], z - a[1] - t * d[1])
        near = far < best
        best, along = np.where(near, far, best), np.where(near, s + t * n, along)
        s += n
    return best, along


# The stairs up each plinth's four sides: the plinth, the width between the cheeks, the tread.
STAIRS = [(0, 3.0, 0.31), (1, 2.6, 0.30), (2, 2.2, 0.30)]


def plinths(d):
    m = Part()
    low = 0.0
    for i, q in enumerate(PLINTHS):
        path, top = outline(q), q[3]
        wall = [
            (0.30, low - (0.3 if i == 0 else 0.02)),
            (0.30, low + 0.24),
            (0.20, low + 0.32),
            (0.10, low + 0.36),
            (0.0, top - 0.60),
        ]
        wall += [
            (0.13, top - 0.54),
            (0.13, top - 0.42),
            (0.04, top - 0.36),
            (0.04, top - 0.26),
            (0.22, top - 0.16),
            (0.22, top + 0.07),
        ]
        curb = [(0.22, top + 0.07), (-0.24, top + 0.09), (-0.27, top)]
        if d == 0:
            wall, curb = soft(wall, 0.03), soft(curb, 0.03)
        elif d == 2:
            wall = [(0.12, low), (0.0, top - 0.5), (0.22, top - 0.16), (0.22, top + 0.07)]
        m.course("lime", path, wall, WHITE, (WALL, 0), long=(1.3, 5, 99)[d], rough=(0.022, 0, 0)[d])
        m.course("lime", path, curb, WHITE, (WALL, 0), long=(1.3, 5, 99)[d], rough=(0.022, 0, 0)[d])
        # The floor, cut along the lines of both outlines so that every cell is wholly in or out of
        # it.
        inner = PLINTHS[i + 1] if i < 2 else None
        edges = {0.0}
        for e in (q, inner):
            if e:
                edges |= {s * v for v in e[:3] for s in (1, -1)}
        line, cell = [], (1.5, 4.0, 99)[d]
        for a, b in zip(sorted(edges), sorted(edges)[1:], strict=False):
            line += list(np.linspace(a, b, max(1, int(np.ceil((b - a) / cell))) + 1)[:-1])
        line = np.array([*line, q[0]])
        mid = (line[1:] + line[:-1]) / 2
        gx, gz = np.meshgrid(mid, mid)
        keep = inside(q, gx, gz)
        if inner:
            keep &= ~inside(inner, gx, gz)
        else:
            keep &= np.hypot(gx, gz) < 18.6 if d < 2 else keep
            keep |= inside(q, gx, gz) & (np.hypot(gx, gz) >= 18.0)
        r, c = np.nonzero(keep)
        x0, x1, z0, z1 = line[c], line[c + 1], line[r], line[r + 1]
        p = np.stack(
            [
                np.stack([x, np.full(len(x), top + 0.0), z], 1)
                for x, z in ((x0, z1), (x1, z1), (x1, z0), (x0, z0))
            ],
            1,
        )
        if inner:
            far, along = beyond(inner, p[..., 0], p[..., 2])
        else:
            far, along = (
                np.hypot(p[..., 0], p[..., 2]) - 19.4,
                np.arctan2(p[..., 0], p[..., 2]) * 19.4,
            )
        # Beside an inner corner the run's place along the wall would jump within a cell.
        jump = along.max(1) - along.min(1) > 6
        along[jump] = (p[..., 0] + p[..., 2])[jump]
        order = [[0, 1, 2], [0, 2, 3]]
        uv = np.stack([along, far], 2)
        m.tris(
            "lime",
            p[:, order].reshape(-1, 3, 3),
            uv[:, order].reshape(-1, 3, 2),
            (0.56, 0.36, 0.29),
            (PAVING, 0),
        )
        low = top
    low = 0.0
    for i, wide, tread in STAIRS:
        stair = flight(d, wide, tread, low, PLINTHS[i][3], i)
        for a in range(4):
            m.put(stair, spin(a * np.pi / 2) @ (0, 0, PLINTHS[i][0]), a * np.pi / 2)
        low = PLINTHS[i][3]
    return m


def flight(d, wide, tread, low, top, level):
    m = Part()
    n = int(round((top - low) / 0.175))
    rise, deep = (top - low) / n, n * tread
    h = wide / 2
    step = (0.63, 0.61, 0.575)
    if d < 2:
        for i in range(n):
            y, z = low + i * rise, deep - i * tread
            m.quad(
                "lime", (-h, y, z), (h, y, z), (h, y + rise, z), (-h, y + rise, z), step, (STONE, 0)
            )
            m.quad(
                "lime",
                (-h, y + rise, z),
                (h, y + rise, z),
                (h, y + rise, z - tread - 0.01),
                (-h, y + rise, z - tread - 0.01),
                step,
                (STONE, 0),
            )
    else:
        m.quad("lime", (-h, low, deep), (h, low, deep), (h, top, 0), (-h, top, 0), step, (STONE, 0))
    for s in (1, -1):
        x0, x1 = (h, h + 0.42) if s > 0 else (-h - 0.42, -h)
        side = [
            (deep + 0.25, low - 0.02),
            (deep + 0.25, low + 0.42),
            (deep, low + 0.46),
            (0.28, top + 0.34),
            (-0.05, top + 0.36),
            (-0.05, low),
        ]
        for x, want in ((x0, (-1, 0, 0)), (x1, (1, 0, 0))):
            a = [(x, y, z) for z, y in (side[0], side[4 if d == 2 else 5])]
            m.strip(
                "lime",
                [(x, low, deep + 0.25), (x, low, deep), (x, low, 0.28), (x, low, -0.05)],
                [
                    (x, side[1][1], side[1][0]),
                    (x, side[2][1], side[2][0]),
                    (x, side[3][1], side[3][0]),
                    (x, side[4][1], side[4][0]),
                ],
                want,
                WHITE,
                (WALL, 0),
            )
            del a
        for (z, y), (z2, y2) in zip(side[:4], side[1:5], strict=True):
            m.quad("lime", (x0, y, z), (x1, y, z), (x1, y2, z2), (x0, y2, z2), WHITE, (WALL, 0))
        if d < 2 and level < 2:
            # A pedestal at the foot of each cheek, with a stone lotus on it.
            post = Part()
            c = 0.34
            body = [
                (0.06, -0.02),
                (0.06, 0.14),
                (0, 0.2),
                (0, 0.78),
                (0.09, 0.86),
                (0.09, 0.98),
                (-c, 1.0),
            ]
            post.course(
                "lime", square(c), soft(body, 0.02) if d == 0 else body, WHITE, (WALL, 0), long=9
            )
            post.lathe(
                "lime",
                [
                    (0.20, 0.99),
                    (0.29, 1.06),
                    (0.27, 1.13),
                    (0.17, 1.2),
                    (0.20, 1.3),
                    (0.11, 1.42),
                    (0.03, 1.52),
                    (0.0, 1.53),
                ],
                (14, 7)[d],
                WHITE,
                (WALL, 0),
            )
            m.put(post, (s * (h + 0.21), low, deep + 0.35))
    return m


def swell(y):
    """The dome's radius at a height over its foot: flatter than half a ball."""
    return DOME_R * np.sqrt(np.clip(1 - (y / DOME_UP) ** 2, 0, 1))


def dome(d):
    m = Part()
    base = PLINTHS[2][3]
    round_ = (NICHES, 54, 27)[d]
    low = [
        (19.62, base - 0.02),
        (19.62, base + 0.22),
        (19.45, base + 0.30),
        (19.2, base + 0.32),
        (19.2, base + 0.72),
        (19.36, base + 0.80),
        (19.36, base + 0.95),
        (19.2, base + 1.02),
    ]
    low += [(18.62, base + 1.05), (18.62, base + 1.17), (18.30, base + 1.23)]
    y0, y1 = base + 1.23, DOME_FOOT - 0.12
    high = [
        (18.18, y1),
        (18.46, y1 + 0.05),
        (18.46, y1 + 0.17),
        (18.22, y1 + 0.23),
        (17.45, y1 + 0.27),
        (17.1, y1 + 0.16),
    ]
    if d == 0:
        low, high = soft(low, 0.025), soft(high, 0.025)
    elif d == 2:
        low = [(19.5, base), (19.3, base + 0.98), (18.3, y0)]
        high = [(18.2, y1), (18.4, y1 + 0.12), (17.1, y1 + 0.24)]
    m.lathe("lime", low, round_, WHITE, (WALL, 0))
    m.lathe("lime", high, round_, WHITE, (WALL, 0))
    # A hundred and eight niches, a figure in each.
    if d < 2:
        r = 18.18
        half = r * np.tan(np.pi / NICHES)
        cell = Part()
        shade = (0.86, 0.74, 0.55)
        if d == 0:
            cell.arch(
                "lime",
                (-half, half),
                (y0, y1),
                0,
                0.27,
                y0 + 0.05,
                y0 + 0.56,
                y0 + 0.88,
                0.36,
                3,
                WHITE,
                (WALL, 0),
                shade,
            )
        else:
            t, w, deep = y0 + 0.80, 0.25, 0.34
            cell.quad(
                "lime", (-half, y0, 0), (-w, y0, 0), (-w, y1, 0), (-half, y1, 0), WHITE, (WALL, 0)
            )
            cell.quad(
                "lime", (w, y0, 0), (half, y0, 0), (half, y1, 0), (w, y1, 0), WHITE, (WALL, 0)
            )
            cell.quad("lime", (-w, t, 0), (w, t, 0), (w, y1, 0), (-w, y1, 0), WHITE, (WALL, 0))
            cell.quad(
                "lime",
                (-w, y0, -deep),
                (w, y0, -deep),
                (w, t, -deep),
                (-w, t, -deep),
                (0.44, 0.34, 0.26),
                (WALL, 0),
            )
            cell.quad(
                "lime", (-w, y0, 0), (w, y0, 0), (w, y0, -deep), (-w, y0, -deep), shade, (WALL, 0)
            )
        for i in range(NICHES):
            a = (i + 0.5) * 2 * np.pi / NICHES
            m.put(cell, spin(a) @ (0, 0, r), a)
    else:
        m.lathe("lime", [(18.2, y0), (18.2, y1)], round_, (0.72, 0.67, 0.58), (WALL, 0))
    sides, rows = ((144, 34), (64, 14), (32, 8))[d]
    t = np.linspace(0, 1, rows + 1) ** 0.95
    y = DOME_UP * np.sin(t * np.arccos(3.2 / DOME_R))
    # Up the dome the height runs along the curve, for the stains.
    fine = np.linspace(0, y[-1], 400)
    run = np.r_[0, np.cumsum(np.hypot(np.diff(fine), np.diff(swell(fine))))]
    v = np.interp(y, fine, run / run[-1])
    a = np.linspace(0, 2 * np.pi, sides + 1)
    radius = swell(y)[:, None]
    p = np.stack(
        [radius * np.sin(a), np.repeat(DOME_FOOT + y[:, None], sides + 1, 1), radius * np.cos(a)], 2
    )
    if d < 2:
        out = (p - (0, DOME_FOOT - 3, 0)) / np.linalg.norm(
            p - (0, DOME_FOOT - 3, 0), axis=2, keepdims=True
        )
        lump = wobble(p, 0.045, 3.1)[..., :1] + wobble(p + 40, 0.018, 1.1)[..., :1]
        p = p + out * lump * np.clip((v[:, None, None]) * 8, 0, 1)
    uv = np.stack(
        [np.repeat(a[None] / (2 * np.pi), rows + 1, 0), np.repeat(v[:, None], sides + 1, 1)], 2
    )
    m.grid("lime", p, uv, WHITE, (DOME, 0))
    if d < 2:
        # The painters' steps, up the south side to the harmika.
        n = (34, 17)[d]
        h = np.linspace(0.25, 9.95, n + 1)
        for i in range(n):
            r0, r1 = swell(h[i]), swell(h[i + 1])
            deep = r0 - r1 + 0.3
            m.box(
                "lime",
                (0, DOME_FOOT + h[i] + 0.06 - 0.25, r0 + 0.17 - deep / 2),
                (0.95, 0.5, deep),
                WHITE,
                (WALL, 0),
                "-y-z",
            )
    return m


def harmika(d):
    m = Part()
    h = HARMIKA / 2
    y = 18.65
    long = (1.0, 4.0, 99)[d]
    foot = [(0.42, 18.0), (0.42, 18.40), (0.30, 18.47), (0.12, 18.49)]
    m.course("lime", square(h), soft(foot, 0.02) if d == 0 else foot, WHITE, (WALL, 0), long=long)
    m.course(
        "gilt",
        square(h),
        [(0.12, 18.48), (0.12, 18.52), (0.02, y + 0.02), (-0.02, y + 0.02)],
        GOLD,
        band="petal",
        long=long,
        span=HARMIKA,
    )
    nx, ny = ((8, 6), (2, 3), (1, 1))[d]
    x, t = np.meshgrid(np.linspace(-1, 1, nx + 1), np.linspace(0, 1, ny + 1))
    for i in range(4):
        p = np.stack([x * h, y + t * 4, np.full_like(x, h)], 2) @ spin(i * np.pi / 2).T
        m.grid("face", p, np.stack([x / 2 + 0.5, 1 - t], 2), GOLD)
    top = [
        ("lace", [(0.05, 22.02), (0.05, 22.40)]),
        ("plain", [(0.05, 22.36), (0.16, 22.38), (0.16, 22.47), (0.38, 22.66), (0.40, 22.97)]),
        ("rope", [(0.40, 22.965), (0.525, 22.98), (0.54, 23.01), (0.525, 23.05)]),
        ("plain", [(0.525, 23.05), (-0.15, SPIRE)]),
    ]
    if d == 2:
        top = [top[0], ("plain", [(0.05, 22.40), (0.52, 23.0), (0.52, 23.05), (-0.15, SPIRE)])]
    for band, line in top:
        m.course("gilt", square(h), line, GOLD, band=band, long=long, span=HARMIKA)
    skirt(m, d, h)
    return m


CRIMSON, BRAID = (0.47, 0.045, 0.06), (0.88, 0.70, 0.30)


def skirt(m, d, half):
    """The cloth round the tower's head: three stripes, a braid, and deep red in knife pleats down
    to its hem. It hangs no lower and stands out no further than lets the eyes be seen."""
    bands = [
        (22.98, 22.90, BLUE),
        (22.90, 22.81, SAFFRON),
        (22.81, 22.73, (0.78, 0.25, 0.09)),
        (22.73, 22.70, BRAID),
        (22.70, 22.50, CRIMSON),
        (22.50, 22.30, CRIMSON),
        (22.30, 22.24, OCHRE),
    ]
    if d == 1:
        bands[4:6] = [(22.70, 22.30, CRIMSON)]
    elif d == 2:
        bands = [(22.98, 22.72, SAFFRON), (22.72, 22.24, CRIMSON)]
    highs = [22.24, 22.30, 22.50, 22.70, 22.73, 22.98]
    pleats = (46, 17, 0)[d]
    rng = np.random.default_rng(3)
    for i in range(4):
        # Each pleat starts at the back, comes round to the front at once and runs slowly back.
        at = (np.arange(1, pleats) + rng.uniform(-0.16, 0.16, max(0, pleats - 1))) / max(1, pleats)
        s = np.r_[0, np.stack([at, at + 0.24 / max(1, pleats)], 1).ravel(), 1] * 2 - 1
        fold = np.r_[0, np.tile([-1.0, 1.0], len(at)), 0]
        turn = spin(i * np.pi / 2).T
        # The wind moves it straight out, and where two sides meet both ways at once.
        out = np.stack([np.where(np.abs(s) == 1, s, 0), s * 0, s * 0 + 1], 1) @ turn
        way = np.arctan2(out[:, 0], out[:, 2]) / (2 * np.pi) % 1
        for high, low, c in bands:
            rows, ks = [], []
            for y in (low, high):
                off = np.interp(y, highs, [0.492, 0.487, 0.468, 0.448, 0.452, 0.470])
                deep = np.interp(y, highs, [0.034, 0.032, 0.022, 0.008, 0.004, 0.009])
                loose = np.clip((22.72 - y) / 0.48, 0, 1)
                hang = y + 0.012 * np.sin(s * 9 + i) * loose
                rows.append(np.stack([s * (half + off), hang, half + off + deep * fold], 1))
                ks.append(np.stack([np.full_like(s, loose), way], 1))
            p = np.stack(rows) @ turn
            shade = np.asarray(c) * (0.84 + 0.16 * fold[None, :, None])
            m.grid("cloth", p, np.stack([p[..., 0] + p[..., 2], p[..., 1]], 2), shade, np.stack(ks))


def spire(d):
    """Thirteen steps clad in gilt sheets, a row of square ones to a step."""
    m = Part()
    wide = np.linspace(7.8, 3.0, 13) / 2
    rise = (30.7 - SPIRE) / 13
    long = (1.3, 4.0, 99)[d]
    satin = (0, 1)
    for i, h in enumerate(wide):
        y = SPIRE + i * rise
        back = h - (wide[i + 1] if i < 12 else 1.3)
        path = square(h)
        # Every row begins with another sheet, or their seams would stand in line.
        row = dict(band=("plates", "others")[i % 2], span=3.5, first=i * 5 % 8)
        if d == 2:
            m.course("gilt", path, [(0.02, y), (0.04, y + rise)], GOLD, satin, long=long, **row)
            lid = [(0.04, y + rise), (-back, y + rise)]
            m.course("gilt", path, lid, GOLD, satin, band="plain", long=long)
            continue
        foot = [(0.03, y), (0.03, y + 0.045), (0.0, y + 0.06)]
        m.course("gilt", path, foot, (0.8, 0.76, 0.7), satin, band="plain", long=long)
        front = [(0.0, y + 0.06), (-0.012, y + 0.455)]
        m.course("gilt", path, front, GOLD, satin, long=long, **row)
        lip = [(-0.012, y + 0.455), (0.03, y + 0.48), (0.07, y + 0.545)]
        m.course("gilt", path, lip, GOLD, satin, band="petal", long=long, span=2 * h)
        lid = [
            (0.07, y + 0.545),
            (0.075, y + rise - 0.01),
            (0.02, y + rise + 0.004),
            (-back - 0.03, y + rise + 0.01),
        ]
        m.course("gilt", path, lid, (0.92, 0.90, 0.86), satin, band="plain", long=long)
        if d == 0:
            for a in range(4):
                # A leaf turned up at each corner.
                q = (h + 0.06) * np.array([[1, 1], [1, -1], [-1, -1], [-1, 1]])[a]
                o = q / np.linalg.norm(q)
                line = [
                    (q[0] + o[0] * r - o[0] * 0.03, y + rise + e, q[1] + o[1] * r - o[1] * 0.03)
                    for r, e in (
                        (0, -0.05),
                        (0.08, -0.03),
                        (0.125, 0.03),
                        (0.12, 0.09),
                        (0.085, 0.11),
                    )
                ]
                m.tube("gilt", line, [0.035, 0.03, 0.022, 0.014, 0.004], 5, GOLD)
    return m


def parasol(d):
    m = Part()
    y = 30.70
    n = (56, 24, 10)[d]
    long = (0.8, 9, 99)[d]
    # The pavilion: a lotus seat, four posts round a core, a roof with its rows of petals and beads.
    m.course(
        "gilt",
        square(1.36),
        [(0.0, y), (0.05, y + 0.03), (0.16, y + 0.17)],
        GOLD,
        band="petal",
        long=long,
        span=2.7,
    )
    m.course(
        "gilt",
        square(1.36),
        [(0.16, y + 0.17), (0.16, y + 0.24), (-0.5, y + 0.26)],
        GOLD,
        band="plain",
        long=long,
    )
    m.course(
        "gilt", square(0.88), [(0, y + 0.25), (0, y + 1.26)], GOLD, band="lace", long=long, span=1.8
    )
    if d < 2:
        for a in range(4):
            c = spin(a * np.pi / 2) @ (1.22, 0, 1.22)
            m.lathe(
                "gilt",
                [
                    (0.15, y + 0.25),
                    (0.15, y + 0.33),
                    (0.10, y + 0.37),
                    (0.085, y + 0.55),
                    (0.105, y + 0.75),
                    (0.085, y + 0.95),
                    (0.12, y + 1.10),
                    (0.17, y + 1.16),
                    (0.17, y + 1.25),
                ],
                (10, 6)[d],
                GOLD,
                at=(c[0], 0, c[2]),
                band="plain",
            )
    m.course(
        "gilt",
        square(1.36),
        [(-0.5, y + 1.24), (0.02, y + 1.24), (0.02, y + 1.30)],
        GOLD,
        band="plain",
        long=long,
    )
    m.course(
        "gilt",
        square(1.36),
        [(0.02, y + 1.30), (0.20, y + 1.44)],
        GOLD,
        band="petal",
        long=long,
        span=2.8,
    )
    m.course(
        "gilt",
        square(1.36),
        [(0.20, y + 1.44), (0.24, y + 1.50), (0.24, y + 1.56), (0.20, y + 1.62)],
        GOLD,
        band="bead",
        long=long,
        span=3,
    )
    m.course(
        "gilt", square(1.36), [(0.20, y + 1.62), (-0.7, y + 1.72)], GOLD, band="plain", long=long
    )
    top = PARASOL
    r = 2.4
    # The parasol: a shallow roof of petals, openwork in two tiers hung from its rim, and cloth
    # within.
    m.lathe(
        "gilt",
        [(0.6, top - 0.16), (r - 0.05, top - 0.03), (r + 0.03, top - 0.04)],
        n,
        (0.5, 0.45, 0.4),
        band="plain",
        turns=4,
    )
    m.lathe(
        "gilt",
        [(r + 0.03, top - 0.05), (r + 0.06, top + 0.02), (r + 0.02, top + 0.08)],
        n,
        GOLD,
        band="rope",
        turns=4,
    )
    m.lathe(
        "gilt",
        [(r + 0.02, top + 0.08), (r - 0.25, top + 0.16), (1.55, top + 0.32)],
        n,
        GOLD,
        band="petal",
        turns=2,
    )
    m.lathe(
        "gilt",
        [(1.55, top + 0.32), (1.5, top + 0.40), (1.3, top + 0.42)],
        n,
        GOLD,
        band="bead",
        turns=2,
    )
    m.lathe(
        "gilt_open",
        [(r + 0.015, top - 0.44), (r + 0.03, top - 0.03)],
        n,
        GOLD,
        band="fringe",
        turns=3,
    )
    m.lathe(
        "gilt_open",
        [(r - 0.10, top - 0.84), (r - 0.05, top - 0.40)],
        n,
        GOLD,
        band="fringe",
        turns=3,
    )
    pleats = (70, 24, 5)[d]
    per = (3, 2, 2)[d]
    a = np.linspace(0, 2 * np.pi, pleats * per + 1)
    fold = np.sin(a * pleats) if d == 0 else (np.arange(len(a)) % 2) * 1.6 - 0.8
    for y1, y0, c in (
        (-0.05, -0.30, BLUE),
        (-0.30, -0.46, (0.90, 0.88, 0.82)),
        (-0.46, -0.80, RED),
        (-0.80, -0.98, SAFFRON),
    ):
        rows, ks = [], []
        for yy in (y0, y1):
            loose = np.clip(-yy, 0, 1)
            rr = r - 0.20 - 0.10 * loose + (0.008 + 0.028 * loose) * fold * (d < 2)
            rows.append(np.stack([rr * np.sin(a), np.full_like(a, top + yy), rr * np.cos(a)], 1))
            ks.append(np.stack([np.full_like(a, loose), a / (2 * np.pi)], 1))
        p = np.stack(rows)
        m.grid(
            "cloth",
            p,
            np.stack([np.repeat(a[None] * r, 2, 0), p[..., 1]], 2),
            np.asarray(c) * (0.82 + 0.18 * fold[None, :, None] * (d < 2)),
            np.stack(ks),
        )
    # The lotus bud, the vase and the finial.
    n = (32, 14, 7)[d]
    f = [
        (1.32, 0.40),
        (1.30, 0.46),
        (0.86, 0.56),
        (0.60, 0.66),
        (0.56, 0.76),
        (0.62, 0.84),
        (0.90, 0.98),
        (1.0, 1.16),
        (0.93, 1.36),
        (0.62, 1.54),
        (0.42, 1.62),
    ]
    f += [
        (0.40, 1.70),
        (0.58, 1.76),
        (0.60, 1.84),
        (0.40, 1.92),
        (0.31, 2.02),
        (0.30, 2.16),
        (0.42, 2.30),
        (0.47, 2.52),
        (0.40, 2.78),
        (0.25, 3.00),
        (0.17, 3.12),
    ]
    f += [
        (0.17, 3.18),
        (0.26, 3.23),
        (0.26, 3.31),
        (0.14, 3.38),
        (0.11, 3.60),
        (0.17, 3.80),
        (0.20, 3.98),
        (0.15, 4.22),
        (0.06, 4.52),
        (0.012, FINIAL - PARASOL),
    ]
    if d == 2:
        f = [f[i] for i in (0, 3, 6, 8, 10, 12, 15, 18, 21, 24, 27, 30)] + f[-1:]
    f = [(a, top + b) for a, b in f]
    cut = 11 if d < 2 else 4
    m.lathe("gilt", f[: cut + 1], n, GOLD, band="petal", turns=0.7)
    m.lathe("gilt", f[cut:], n, GOLD, band="plain", turns=0.8)
    if d < 2:
        for i in range(4):
            # Stays from the finial's neck down to the rim.
            a = np.pi / 4 + i * np.pi / 2
            t = np.linspace(0, 1, (12, 5)[d])
            rad, up = 0.36 + (r - 0.02 - 0.36) * t, 1.9 - 1.82 * t**0.8 - 0.35 * np.sin(np.pi * t)
            m.tube(
                "gilt",
                np.stack([rad * np.sin(a), top + up, rad * np.cos(a)], 1),
                0.022 if d == 0 else 0.03,
                (6, 3)[d],
                GOLD,
            )
    return m


def chorten(d):
    """A small stupa 3 m high, whitewashed, its spire in ochre that the rain has thinned."""
    m = Part()
    n = (36, 12, 6)[d]
    ochre = (0.83, 0.58, 0.22)
    steps = [
        (0.12, -0.02),
        (0.12, 0.18),
        (0.0, 0.22),
        (0.0, 0.34),
        (0.09, 0.40),
        (0.09, 0.48),
        (-0.16, 0.50),
        (-0.16, 0.66),
        (-0.30, 0.68),
        (-0.30, 0.84),
        (-0.9, 0.86),
    ]
    if d == 2:
        steps = [(0.05, 0), (0.05, 0.48), (-0.2, 0.5), (-0.25, 0.85), (-0.9, 0.86)]
    m.course("lime", square(0.95), soft(steps, 0.02) if d == 0 else steps, WHITE, (WALL, 0), long=9)
    ball = [
        (0.60, 0.85),
        (0.62, 0.92),
        (0.56, 0.95),
        (0.66, 1.12),
        (0.71, 1.32),
        (0.66, 1.50),
        (0.50, 1.64),
        (0.28, 1.70),
    ]
    m.lathe("lime", ball[:: (1, 1, 2)[d]], n, WHITE, (WALL, 0))
    m.course(
        "lime",
        square(0.21),
        [(0, 1.66), (0, 1.93), (0.07, 1.96), (0.07, 2.02), (-0.1, 2.03)],
        ochre,
        (WALL, 0),
        long=9,
    )
    if d == 0:
        cone = []
        for i in range(13):
            r, y = 0.19 - 0.0105 * i, 2.02 + i * 0.052
            cone += [(r, y), (r + 0.008, y + 0.020), (r - 0.012, y + 0.044)]
    else:
        cone = [(0.19, 2.02), (0.06, 2.70)]
    top = [
        (0.05, 2.70),
        (0.15, 2.73),
        (0.15, 2.77),
        (0.06, 2.82),
        (0.05, 2.87),
        (0.075, 2.93),
        (0.03, 3.02),
        (0.0, 3.12),
    ]
    m.lathe("lime", cone, (16, 8, 5)[d], ochre, (WALL, 0))
    m.lathe(
        "lime",
        top[:: (1, 2, 3)[d]] if d < 2 else [(0.12, 2.7), (0, 3.1)],
        (16, 7, 4)[d],
        ochre,
        (WALL, 0),
    )
    return m


BAYS = int(size("Bays"))
SIDE = 2 * WALL_AT * np.tan(np.pi / SIDES)
BAY = SIDE / BAYS
SILL, LINTEL, NICHE = size("Sill"), size("Lintel"), size("Niche")


def bays(d, places):
    """A side of the wheel wall, its outer face in the plane z = 0. The wheels hang in it as copies
    of their own."""
    m = Part()
    white = WHITE
    for x in places:
        l, r = x - BAY / 2, x + BAY / 2

        def run(profile, c=white, k=(WALL, 1), x0=l, x1=r, mat="lime"):
            p = np.array([[(x0, y, z), (x1, y, z)] for z, y in profile])
            s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p[:, 0], axis=0), axis=1))] + p[0, 0, 1]
            m.grid(
                mat,
                p,
                np.stack([np.stack([p[:, 0, 0], s], 1), np.stack([p[:, 1, 0], s], 1)], 1),
                c,
                k,
            )

        foot = [
            (0.12, -0.05),
            (0.12, 0.22),
            (0.03, 0.30),
            (0.0, 0.34),
            (0.0, 0.74),
            (0.07, 0.78),
            (0.07, 0.85),
            (0.05, SILL),
        ]
        cope = [
            (0.0, 1.76),
            (0.17, 1.80),
            (0.18, 1.89),
            (0.14, 1.92),
            (-0.50, 2.13),
            (-0.625, 2.15),
            (-0.75, 2.13),
            (-1.39, 1.92),
            (-1.43, 1.89),
            (-1.42, 1.80),
            (-1.25, 1.76),
        ]
        if d == 0:
            foot = soft(foot, 0.015)
        elif d == 1:
            cope = [
                (0.0, 1.76),
                (0.18, 1.80),
                (0.16, 1.92),
                (-0.625, 2.15),
                (-1.41, 1.92),
                (-1.43, 1.80),
                (-1.25, 1.76),
            ]
        else:
            foot, cope = (
                [(0.10, 0), (0.05, SILL)],
                [(0.0, 1.76), (0.17, 1.86), (-0.625, 2.15), (-1.42, 1.86), (-1.25, 1.76)],
            )
        run(foot)
        run(
            [(0.05, SILL), (-0.45, SILL + 0.01)],
            (0.66, 0.60, 0.52),
            (STONE, 0),
            x - NICHE,
            x + NICHE,
        )
        run([(0.0, LINTEL), (0.0, 1.76)])
        run(
            [(-1.25, 1.76), (-1.25, 0.30), (-1.31, 0.26), (-1.31, -0.05)]
            if d < 2
            else [(-1.25, 1.76), (-1.25, 0)],
            k=(WALL, 0),
        )
        run(cope)
        dark = (0.19, 0.085, 0.065)
        run([(-0.45, SILL), (-0.45, LINTEL)], dark, (PAINT, 0.8), x - NICHE, x + NICHE)
        if d < 2:
            run([(-0.45, LINTEL), (0.0, LINTEL)], dark, (PAINT, 0.8), x - NICHE, x + NICHE)
        for s in (1, -1):
            a = x + s * NICHE
            if d < 2:
                q = [(a, SILL, 0), (a, SILL, -0.45), (a, LINTEL, -0.45), (a, LINTEL, 0)]
                m.quad("lime", *(q if s < 0 else [q[1], q[0], q[3], q[2]]), dark, (PAINT, 0.8))
        # The pier between this niche and the next, half on each side.
        for x0, x1, on in ((l, x - NICHE, x - BAY), (x + NICHE, r, x + BAY)):
            # With a lamp's niche in it its face comes below.
            if d or not np.isclose(places, on).any():
                # A cut beside the wheels' frame keeps the shade in that corner.
                cuts = (x0, x1 - 0.07, x1) if x0 == l else (x0, x0 + 0.07, x1)
                low, high = ([(q, v, 0) for q in cuts] for v in (SILL, LINTEL))
                m.strip("lime", low, high, (0, 0, 1), white, (WALL, 1))
            m.quad(
                "lime",
                (x0, SILL, 0.05),
                (x1, SILL, 0.05),
                (x1, SILL, 0),
                (x0, SILL, 0),
                white,
                (WALL, 0),
            )
        if d < 2:
            # A wooden frame, and a pleated curtain under the lintel.
            f = 0.055
            for at, sz, skip in (
                ((x, SILL + f / 2, 0.012), (2 * NICHE, f, 0.06), "-z-y+x-x"),
                ((x, LINTEL - f / 2 + 0.02, 0.012), (2 * NICHE + 0.10, f + 0.04, 0.07), "-z"),
                (
                    (x - NICHE + 0.005, (SILL + LINTEL) / 2, 0.01),
                    (0.07, LINTEL - SILL, 0.055),
                    "-z-y+y",
                ),
                (
                    (x + NICHE - 0.005, (SILL + LINTEL) / 2, 0.01),
                    (0.07, LINTEL - SILL, 0.055),
                    "-z-y+y",
                ),
            ):
                m.box("lime", at, sz, MAROON, (PAINT, 0.55), skip)
            pleats = (13, 1)[d]
            t = np.linspace(-1, 1, pleats * (3 if d == 0 else 1) + 1)
            fold = np.sin(t * pleats * np.pi)
            for y0, y1, c in ((1.33, 1.37, RED), (1.37, LINTEL, (0.95, 0.70, 0.14))):
                rows = [
                    np.stack(
                        [
                            x + t * (NICHE - 0.03),
                            np.full_like(t, y),
                            -0.045 + (LINTEL - y) * 0.07 * fold,
                        ],
                        1,
                    )
                    for y in (y0, y1)
                ]
                loose = np.array([(LINTEL - y) * 2.2 for y in (y0, y1)])
                k = np.stack([np.repeat(loose[:, None], len(t), 1), np.zeros((2, len(t)))], 2)
                p = np.stack(rows)
                m.grid(
                    "cloth", p, p[..., :2], np.asarray(c) * (0.84 + 0.16 * fold[None, :, None]), k
                )
        # A little stupa on the ridge over each pier.
        small = [
            (0.13, 2.08),
            (0.13, 2.18),
            (0.085, 2.20),
            (0.115, 2.27),
            (0.105, 2.35),
            (0.04, 2.41),
            (0.05, 2.45),
            (0.022, 2.54),
            (0.0, 2.63),
        ]
        if d == 1:
            small = [small[i] for i in (0, 1, 3, 5, 8)]
        if d < 2:
            m.lathe("lime", small, (9, 5)[d], white, (WALL, 0), at=(l, 0, -0.625))
    if d == 0:
        # A small pointed niche for a lamp, brown with its smoke, in each pier between two others.
        half = BAY / 2 - NICHE
        for x in places:
            at = x - BAY / 2
            if np.isclose(places, x - BAY).any():
                m.arch(
                    "lime",
                    (at - half, at + half),
                    (SILL, LINTEL),
                    0,
                    0.078,
                    1.0,
                    1.13,
                    1.265,
                    0.16,
                    c=white,
                    k=(WALL, 1),
                    dark=(0.42, 0.34, 0.26),
                )
    return m


def side(d):
    return bays(d, [(i - (BAYS - 1) / 2) * BAY for i in range(BAYS)])


def side_gate(d):
    """The north side: three bays, a post, the way in, and the same again."""
    m = bays(d, [s * ((BAYS - 1) / 2 - i) * BAY for s in (1, -1) for i in range(3)])
    inner = SIDE / 2 - 3 * BAY
    for s in (1, -1):
        c, w = s * (GATE + inner) / 2, inner - GATE + 0.02
        post = [
            (0.10, -0.05),
            (0.10, 0.26),
            (0.0, 0.32),
            (0.0, 2.34),
            (0.12, 2.42),
            (0.12, 2.56),
            (0.03, 2.62),
            (0.03, 2.70),
            (0.16, 2.78),
            (0.16, 2.90),
            (-0.60, 3.02),
        ]
        path = [(c - w / 2, 0.14), (c + w / 2, 0.14), (c + w / 2, -1.39), (c - w / 2, -1.39)]
        m.course("lime", path, soft(post, 0.02) if d == 0 else post, WHITE, (WALL, 0), long=9)
        m.put(chorten((1, 2, 2)[d]), (c, 2.96, -0.625), size=0.42)
        if d < 2:
            # A painted board with a gilt edge on the outer face.
            m.box("gilt", (c, 1.42, 0.15), (0.86, 1.12, 0.05), GOLD, (0, 0), "-z", "plain")
            m.box("lime", (c, 1.42, 0.17), (0.74, 1.00, 0.05), MAROON, (PAINT, 0.4), "-z")
    return m


def pier(d):
    """The corner where two sides of the wall meet, its middle on the corner's line."""
    m = Part()
    half = 0.24

    def path(back):
        return [(-half, 0.84), (half, 0.84), (half, back), (-half, back)]

    # Below the lintel it is only as deep as leaves the niches beside it free; above, it covers the
    # wall's whole top.
    foot = [(0.09, -0.05), (0.09, 0.24), (0.0, 0.30), (0.0, 1.66)]
    head = [(0.0, 1.66), (0.0, 2.02), (0.10, 2.09), (0.10, 2.22), (0.0, 2.27), (-half, 2.40)]
    if d == 0:
        foot, head = soft(foot, 0.02), soft(head, 0.02)
    elif d == 2:
        foot, head = [(0.03, 0), (0.03, 1.66)], [(0.03, 1.66), (0.05, 2.2), (-half, 2.40)]
    m.course("lime", path(0.5), foot, WHITE, (WALL, 0), long=9)
    m.course("lime", path(-0.84), head, WHITE, (WALL, 0), long=9)
    m.put(chorten((1, 2, 2)[d]), (0, 2.34, 0), size=0.34)
    return m


def wheel(d):
    """A prayer wheel about its own middle: copper, 44 cm high, the mantra round it."""
    m = Part(50)
    n, r, h = (26, 12, 6)[d], 0.135, 0.21
    a = np.linspace(0, 2 * np.pi, n + 1)
    p = np.stack([np.stack([r * np.sin(a), np.full_like(a, y), r * np.cos(a)], 1) for y in (-h, h)])
    u = np.repeat((a / (2 * np.pi))[None] * 0.5, 2, 0)
    m.grid("gilt", p, gilt_uv("wheel", u, [[0.004] * (n + 1), [0.996] * (n + 1)]), GOLD, (1, 0))
    if d == 0:
        for s in (1, -1):
            rim = [
                (r, h),
                (r + 0.008, h + 0.002),
                (r + 0.008, h + 0.014),
                (r - 0.01, h + 0.018),
                (0.05, h + 0.034),
                (0.02, h + 0.05),
                (0.018, h + 0.07),
            ]
            m.lathe(
                "gilt",
                rim if s > 0 else [(a, -b) for a, b in rim[::-1]],
                n,
                (0.8, 0.72, 0.62),
                band="plain",
                turns=0.3,
            )
    elif d == 1:
        m.lathe("gilt", [(r, h), (0.02, h + 0.04)], n, (0.8, 0.72, 0.62), band="plain", turns=0.3)
        m.lathe("gilt", [(0.02, -h - 0.04), (r, -h)], n, (0.8, 0.72, 0.62), band="plain", turns=0.3)
    if d < 2:
        for s in (1, -1):
            m.lathe(
                "gilt",
                [(0.009, 0.24), (0.009, 0.36)] if s > 0 else [(0.009, -0.36), (0.009, -0.24)],
                (6, 3)[d],
                (0.16, 0.13, 0.12),
                band="plain",
                turns=0.1,
            )
    return m


def lamp(d):
    """A butter lamp: a brass cup on a foot, full, with a wick. 9 cm."""
    m = Part(50)
    cup = [
        (0.030, 0),
        (0.031, 0.006),
        (0.018, 0.012),
        (0.009, 0.022),
        (0.009, 0.034),
        (0.022, 0.044),
        (0.038, 0.060),
        (0.044, 0.080),
        (0.045, 0.088),
        (0.041, 0.088),
    ]
    if d:
        cup = [cup[i] for i in (0, 3, 5, 8)]
    m.lathe("gilt", cup, (16, 7)[d], GOLD, band="plain", turns=0.06)
    m.lathe(
        "lime",
        [(0.042, 0.081), (0.006, 0.083), (0.0, 0.083)],
        (12, 6)[d],
        (0.95, 0.80, 0.42),
        (PAINT, 0.35),
    )
    if d == 0:
        m.lathe("lime", [(0.0025, 0.082), (0.002, 0.097), (0, 0.098)], 4, SOOT, (PAINT, 0.9))
    return m


STAND = (2.3, 0.62)


def stand(d):
    """An iron rack in three tiers for the lamps, with a tray of sand under each."""
    m = Part()
    w, deep = STAND
    for i in range(3):
        y, z = 0.78 + i * 0.13, (1 - i) * deep / 3
        m.box("lime", (0, y, z), (w, 0.03, deep / 3), IRON, (PAINT, 0.6), "")
        m.box(
            "lime", (0, y + 0.03, z + deep / 6 - 0.006), (w, 0.03, 0.012), IRON, (PAINT, 0.6), "-y"
        )
    if d == 0:
        m.box("lime", (0, 0.42, 0), (w - 0.1, 0.02, deep - 0.12), IRON, (PAINT, 0.6), "")
    for x in (-w / 2 + 0.04, w / 2 - 0.04):
        for z in (-deep / 2 + 0.03, deep / 2 - 0.03):
            top = 1.03 if z < 0 else 0.77
            m.box("lime", (x, top / 2, z), (0.04, top, 0.04), IRON, (PAINT, 0.6), "-y+y")
    return m


def burner(d):
    """The whitewashed hearth where juniper is burnt."""
    m = Part()
    n = (28, 14, 8)[d]
    m.course(
        "lime",
        square(0.72),
        [
            (0.06, -0.03),
            (0.06, 0.16),
            (0, 0.22),
            (0, 0.62),
            (0.07, 0.68),
            (0.07, 0.78),
            (-0.2, 0.80),
        ],
        WHITE,
        (WALL, 0),
        long=9,
    )
    m.lathe(
        "lime",
        [
            (0.58, 0.78),
            (0.70, 1.05),
            (0.72, 1.35),
            (0.62, 1.62),
            (0.40, 1.85),
            (0.27, 2.02),
            (0.25, 2.30),
            (0.31, 2.36),
            (0.31, 2.44),
            (
                0.22,
                2.44,
            ),
            (0.20, 2.2),
        ],
        n,
        WHITE,
        (WALL, 0),
    )
    shape = [(-0.21, 0.95), (-0.21, 1.17), (-0.12, 1.31), (0, 1.37)]
    ring = np.array([*shape, *[(-a, b) for a, b in shape[-2::-1]]])
    back = np.c_[ring, np.full(len(ring), 0.735)]
    front = np.c_[ring[:, 0] * 1.28, (ring[:, 1] - 1.12) * 1.18 + 1.12, np.full(len(ring), 0.70)]
    if d < 2:
        m.strip("lime", front, back, (0, 0, 1), (0.72, 0.68, 0.62), (WALL, 0))
        half = len(back) // 2 + 1
        m.strip("lime", back[:half], back[::-1][:half], (0, 0, 1), SOOT, (PAINT, 0.95))
    return m


def near(*q, s=0.045):
    """Joins distance fields with soft seams ``s`` metres wide."""
    out = q[0]
    for b in q[1:]:
        h = np.clip(0.5 + 0.5 * (b - out) / s, 0, 1)
        out = b * (1 - h) + out * h - s * h * (1 - h)
    return out


def egg(p, at, r):
    q = (p - np.asarray(at, float)) / np.asarray(r, float)
    n = np.linalg.norm(q, axis=-1)
    return n * (n - 1) / np.maximum(np.linalg.norm(q / np.asarray(r, float), axis=-1), 1e-6)


def limb(p, a, b, ra, rb):
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * (b - a), axis=-1) - (ra + (rb - ra) * t)


def buddha(d):
    """The seated figure in a niche of the dome: plain, as the stone ones are, 62 cm high."""

    def field(p):
        s = p.copy()
        s[..., 0] = np.abs(s[..., 0])
        body = near(
            egg(p, (0, 0.20, -0.01), (0.092, 0.14, 0.070)),
            egg(p, (0, 0.295, -0.005), (0.118, 0.062, 0.066)),
            egg(p, (0, 0.10, 0), (0.115, 0.06, 0.09)),
            limb(s, (0.09, 0.085, 0.0), (0.205, 0.07, 0.075), 0.052, 0.043),
            limb(s, (0.205, 0.068, 0.075), (0.03, 0.062, 0.125), 0.041, 0.030),
            limb(s, (0.122, 0.305, -0.005), (0.152, 0.195, 0.0), 0.034, 0.028),
            limb(s, (0.152, 0.195, 0.0), (0.045, 0.125, 0.098), 0.026, 0.020),
            egg(p, (0, 0.118, 0.105), (0.062, 0.016, 0.034)),
            limb(p, (0, 0.34, -0.004), (0, 0.40, 0.0), 0.033, 0.030),
            s=0.018,
        )
        # The robe leaves the right shoulder bare: its hem runs across the chest.
        hem = limb(p, (-0.075, 0.345, 0.045), (0.085, 0.185, 0.072), 0.009, 0.009)
        body = near(body, hem, s=0.012)
        head = near(
            egg(p, (0, 0.452, 0.008), (0.050, 0.066, 0.056)),
            egg(p, (0, 0.520, -0.006), (0.027, 0.028, 0.027)),
            egg(p, (0, 0.418, 0.030), (0.026, 0.020, 0.026)),
            s=0.014,
        )
        head = near(
            head,
            limb(p, (0, 0.462, 0.060), (0, 0.437, 0.067), 0.004, 0.008),
            limb(s, (0.012, 0.467, 0.058), (0.034, 0.464, 0.046), 0.005, 0.004),
            limb(p, (-0.010, 0.421, 0.056), (0.010, 0.421, 0.056), 0.005, 0.005),
            s=0.007,
        )
        ear = egg(s, (0.050, 0.440, 0.0), (0.009, 0.030, 0.013))
        seat = np.maximum(
            np.maximum(np.hypot(p[..., 0], p[..., 2] * 1.35 - 0.05) - 0.25, p[..., 1] - 0.035),
            -p[..., 1] - 0.0,
        )
        return np.minimum(near(np.minimum(body, head), ear, s=0.006), seat)

    m = Part(70)
    stone = np.array((0.60, 0.55, 0.47))

    def paint(p):
        return np.repeat(stone[None], len(p), 0) * (
            0.92 + 0.08 * np.sin(p[:, :1] * 60 + p[:, 1:2] * 40)
        )

    m.solid(
        "lime",
        field,
        (-0.28, -0.012, -0.2),
        (0.28, 0.58, 0.26),
        (0.0055, 0.0085)[d],
        (2600, 170)[d],
        paint,
        (STONE, 1),
    )
    return m


def elephant(d):
    """One of the pair that kneels by the north stairs, a saddlecloth on its back. It faces +z."""

    def field(p):
        s = p.copy()
        s[..., 0] = np.abs(s[..., 0])
        body = near(
            egg(p, (0, 0.62, -0.30), (0.40, 0.42, 0.66)),
            egg(p, (0, 0.78, 0.22), (0.33, 0.33, 0.36)),
            egg(p, (0, 0.98, 0.62), (0.25, 0.29, 0.26)),
            egg(s, (0.09, 1.20, 0.60), (0.12, 0.11, 0.13)),
            limb(s, (0.26, 0.45, 0.25), (0.29, 0.13, 0.42), 0.155, 0.13),
            limb(s, (0.29, 0.13, 0.42), (0.28, 0.10, 0.85), 0.125, 0.11),
            limb(s, (0.27, 0.40, -0.65), (0.34, 0.14, -0.30), 0.19, 0.14),
            limb(s, (0.34, 0.13, -0.30), (0.34, 0.09, -0.72), 0.13, 0.10),
        )
        trunk = near(
            limb(p, (0, 0.92, 0.80), (0, 0.62, 0.95), 0.135, 0.10),
            limb(p, (0, 0.62, 0.95), (0, 0.33, 0.98), 0.10, 0.075),
            limb(p, (0, 0.33, 0.98), (0.02, 0.18, 1.08), 0.075, 0.06),
            limb(p, (0.02, 0.18, 1.08), (0.03, 0.25, 1.20), 0.06, 0.045),
        )
        ear = egg(s, (0.31, 0.95, 0.50), (0.05, 0.27, 0.19))
        tusk = near(
            limb(s, (0.12, 0.80, 0.82), (0.17, 0.66, 1.00), 0.035, 0.028),
            limb(s, (0.17, 0.66, 1.00), (0.17, 0.68, 1.14), 0.028, 0.010),
        )
        cloth = np.maximum(
            near(egg(p, (0, 0.62, -0.28), (0.425, 0.445, 0.60))),
            np.maximum(np.abs(p[..., 2] + 0.24) - 0.33, 0.48 - p[..., 1]),
        )
        slab = np.maximum(
            np.maximum(np.abs(p[..., 0]) - 0.55, np.abs(p[..., 2] - 0.05) - 1.10),
            np.abs(p[..., 1] - 0.02) - 0.05,
        )
        return np.minimum(np.minimum(near(body, trunk, ear), np.minimum(tusk, cloth)), slab)

    def paint(p):
        c = np.repeat(np.array([[0.80, 0.79, 0.74]]), len(p), 0)
        c += (np.sin(p[:, :1] * 9) * np.sin(p[:, 2:] * 7)) * 0.03
        on = (
            (np.abs(p[:, 2] + 0.24) < 0.35)
            & (p[:, 1] > 0.46)
            & (np.linalg.norm((p - (0, 0.62, -0.28)) / (0.425, 0.445, 0.60), axis=1) > 0.975)
        )
        c[on] = (0.62, 0.11, 0.08)
        edge = on & ((np.abs(p[:, 2] + 0.24) > 0.27) | (p[:, 1] < 0.54))
        c[edge] = (0.88, 0.62, 0.16)
        c[
            (p[:, 2] > 0.84)
            & (np.abs(np.abs(p[:, 0]) - 0.16) < 0.05)
            & (p[:, 1] > 0.62)
            & (p[:, 1] < 0.76)
        ] = (0.93, 0.90, 0.80)
        return c

    m = Part(65)
    m.solid(
        "lime",
        field,
        (-0.62, -0.05, -1.12),
        (0.62, 1.36, 1.28),
        0.024,
        (4200, 700)[d],
        paint,
        (WALL, 0),
    )
    if d == 0:
        for s in (1, -1):
            m.lathe(
                "lime",
                [(0.0, -0.022), (0.016, -0.015), (0.022, 0), (0.016, 0.015), (0, 0.022)],
                8,
                SOOT,
                (PAINT, 0.3),
                at=(s * 0.215, 1.0, 0.755),
            )
    return m


def window(m, d, x, y, w, h, z, cloth=True):
    """A Tibetan window: a black surround wider at the foot, painted beam ends over it, a pleated
    valance."""
    q = lambda x0, x1, x2, x3, y0, y1, zz, c, k: m.quad(
        "lime", (x0, y0, zz), (x1, y0, zz), (x2, y1, zz), (x3, y1, zz), c, k
    )
    e = 0.24
    q(
        x - w / 2 - e - 0.10,
        x + w / 2 + e + 0.10,
        x + w / 2 + e * 0.6,
        x - w / 2 - e * 0.6,
        y - 0.22,
        y + h + 0.05,
        z + 0.02,
        (0.055, 0.05, 0.05),
        (PAINT, 0.7),
    )
    if d == 2:
        return
    q(
        x - w / 2,
        x + w / 2,
        x + w / 2,
        x - w / 2,
        y,
        y + h,
        z + 0.03,
        (0.95, 0.75, 0.42),
        (LIT, (x * 7.3 + y * 3.1) % 1),
    )
    for i in range(3 if d == 0 else 2):
        m.box(
            "lime",
            (x + (i / (2 if d == 0 else 1) - 0.5) * (w - 0.05), y + h / 2, z + 0.05),
            (0.07, h, 0.07),
            RED,
            (PAINT, 0.5),
            "-z+y-y",
        )
    if d == 0:
        for t in (0, 0.55, 1):
            m.box(
                "lime",
                (x, y + 0.03 + t * (h - 0.06), z + 0.05),
                (w, 0.06, 0.06),
                RED,
                (PAINT, 0.5),
                "-z+x-x",
            )
    # Two rows of beam ends under a small ledge.
    top = y + h + 0.05
    m.box(
        "lime",
        (x, top + 0.07, z + 0.10),
        (w + 0.56, 0.12, 0.20),
        BLUE if d else MAROON,
        (PAINT, 0.5),
        "-z",
    )
    if d == 0:
        n = max(3, int((w + 0.6) / 0.2))
        for row, (c, out) in enumerate(((GREEN, 0.22), (OCHRE, 0.30))):
            for i in range(n):
                m.box(
                    "lime",
                    (x + ((i + 0.5) / n - 0.5) * (w + 0.62), top + 0.17 + row * 0.10, z + out / 2),
                    (0.10, 0.08, out),
                    c if i % 2 else BLUE,
                    (PAINT, 0.5),
                    "-z",
                )
    m.box("lime", (x, top + 0.38, z + 0.20), (w + 0.90, 0.08, 0.42), MAROON, (PAINT, 0.6), "-z")
    if cloth:
        valance(m, d, x - w / 2 - 0.40, x + w / 2 + 0.40, top + 0.36, 0.30, z + 0.40)


def valance(m, d, x0, x1, top, deep, z):
    n = max(1, int((x1 - x0) / 0.16)) if d == 0 else 1
    s = np.linspace(0, 1, n * (3 if d == 0 else 1) + 1)
    fold = np.sin(s * n * 2 * np.pi) if d == 0 else s * 0
    for a, b, c in (
        (0, 0.16, RED),
        (0.16, 0.30, OCHRE),
        (0.30, 0.86, (0.92, 0.91, 0.87)),
        (0.86, 1.0, BLUE),
    ):
        rows = [
            np.stack(
                [x0 + s * (x1 - x0), np.full_like(s, top - deep * t), z + 0.02 + 0.03 * t * fold], 1
            )
            for t in (b, a)
        ]
        k = np.stack([np.repeat(np.array([[b], [a]]), len(s), 1), np.zeros((2, len(s)))], 2)
        p = np.stack(rows)
        m.grid("cloth", p, p[..., :2], np.asarray(c) * (0.86 + 0.14 * fold[None, :, None]), k)


GOMPA = (16.4, 7.8, 11.2)


def gompa(d):
    """A monastery in the ring of houses, its front in the plane z = 0 and its middle on x = 0."""
    m = Part()
    w, deep, high = GOMPA
    h = w / 2
    white = (0.94, 0.92, 0.87)
    hall = 3.7
    base, floor = 0.62, 4.35

    def wall(x0, x1, y0, y1, z=0.0, c=white, k=(WALL, 0)):
        nx, ny = (max(1, int((x1 - x0) / 1.6)), max(1, int((y1 - y0) / 1.6))) if d == 0 else (1, 1)
        x, y = np.meshgrid(np.linspace(x0, x1, nx + 1), np.linspace(y0, y1, ny + 1))
        p = np.stack([x, y, np.full_like(x, z)], 2)
        m.grid("lime", p, p[..., :2], c, k)

    wall(-h, -hall, -1.5, high)
    wall(hall, h, -1.5, high)
    wall(-hall, hall, floor, high)
    for s in (1, -1):
        m.box(
            "lime",
            (s * h - s * 0.01, high / 2 - 0.75, -deep / 2),
            (0.02, high + 1.5, deep),
            white,
            (WALL, 0),
            "-z+z-y" + ("-x" if s > 0 else "+x"),
        )
    m.box("lime", (0, high / 2 - 0.75, -deep), (w, high + 1.5, 0.02), white, (WALL, 0), "+z-y+x-x")
    m.box(
        "lime",
        (0, high - 0.55, -deep / 2),
        (w - 0.02, 0.1, deep - 0.02),
        (0.55, 0.42, 0.36),
        (BRICK, 0),
        "-y+x-x+z-z",
    )
    # The porch, let into the front.
    back = -2.3
    if d < 2:
        wall(-hall, hall, base, floor, back, (0.50, 0.12, 0.085), (PAINT, 0.6))
        for s in (1, -1):
            q = [
                (s * hall, base, 0),
                (s * hall, base, back),
                (s * hall, floor, back),
                (s * hall, floor, 0),
            ]
            m.quad("lime", *(q if s < 0 else [q[1], q[0], q[3], q[2]]), white, (WALL, 0))
        m.quad(
            "lime",
            (-hall, floor, back),
            (hall, floor, back),
            (hall, floor, 0),
            (-hall, floor, 0),
            (0.20, 0.28, 0.42),
            (PAINT, 0.7),
        )
        m.quad(
            "lime",
            (-hall, base, 0),
            (hall, base, 0),
            (hall, base, back),
            (-hall, base, back),
            (0.60, 0.57, 0.53),
            (STONE, 0),
        )
        for i in range(4):
            y, z = base - i * 0.155, i * 0.32
            m.box(
                "lime",
                (0, (y - 0.4) / 2, z / 2 + 0.16 - 0.16),
                (2 * hall if i == 0 else 4.4, y + 0.4, z + 0.0001)
                if i
                else (2 * hall, y + 0.4, 0.02),
                (0.60, 0.57, 0.53),
                (STONE, 0),
                "-z-y",
            )
        # The doors, red with gilt studs and rings.
        m.box(
            "lime",
            (0, base + 1.45, back + 0.06),
            (2.5, 2.9, 0.12),
            (0.13, 0.20, 0.40),
            (PAINT, 0.5),
            "-z-y",
        )
        m.box("lime", (0, base + 1.30, back + 0.10), (2.0, 2.6, 0.12), RED, (PAINT, 0.4), "-z-y")
        if d == 0:
            for s in (1, -1):
                for y in (0.45, 1.3, 2.15):
                    m.box(
                        "gilt",
                        (s * 0.52, base + y, back + 0.165),
                        (0.86, 0.10, 0.02),
                        GOLD,
                        (0, 0),
                        "-z",
                        "rope",
                    )
                m.lathe(
                    "gilt",
                    [(0.10, 0), (0.09, 0.03), (0.04, 0.06), (0, 0.065)],
                    12,
                    GOLD,
                    band="plain",
                    turns=0.1,
                    at=(s * 0.18, base + 1.72, back + 0.15),
                )
        for x in (-2.72, 2.72):
            window(m, d, x, base + 0.95, 0.9, 1.25, back)
        for x in (-hall + 0.35, -1.45, 1.45, hall - 0.35):
            # Red posts with carved, painted brackets.
            m.lathe(
                "lime",
                [
                    (0.24, base),
                    (0.24, base + 0.18),
                    (0.17, base + 0.24),
                    (0.145, base + 2.5),
                    (0.19, base + 2.56),
                    (0.19, base + 2.66),
                ],
                (12, 6)[d],
                RED,
                (PAINT, 0.4),
                at=(x, 0, -0.32),
            )
            m.box("lime", (x, base + 2.76, -0.32), (0.46, 0.20, 0.40), GREEN, (PAINT, 0.5))
            m.box("lime", (x, base + 2.95, -0.32), (1.15, 0.18, 0.36), BLUE, (PAINT, 0.5))
            if d == 0:
                m.lathe(
                    "gilt",
                    [(0.18, base + 2.44), (0.20, base + 2.50), (0.17, base + 2.55)],
                    12,
                    GOLD,
                    band="bead",
                    turns=0.4,
                    at=(x, 0, -0.32),
                )
        m.box("lime", (0, base + 3.14, -0.30), (2 * hall, 0.20, 0.42), OCHRE, (PAINT, 0.5), "+x-x")
        m.box("lime", (0, base + 3.40, -0.24), (2 * hall, 0.32, 0.50), MAROON, (PAINT, 0.5), "+x-x")
        valance(m, d, -hall, hall, base + 3.24, 0.44, 0.03)
    else:
        wall(-hall, hall, -1.5, floor, -0.4, (0.24, 0.07, 0.06), (PAINT, 0.7))
    for x in (-6.0, 6.0):
        window(m, d, x, base + 1.0, 1.25, 1.55, 0)
    # First floor: a long glazed gallery between two windows. Second: a row of five.
    y = floor + 0.62
    m.box("lime", (0, floor + 0.20, 0.30), (2 * hall + 1.0, 0.30, 0.66), MAROON, (PAINT, 0.6), "-z")
    if d < 2:
        for i in range(5):
            window(m, d, (i - 2) * 1.5, y, 1.02, 1.55, 0.0, False)
        valance(m, d, -hall - 0.3, hall + 0.3, y + 2.02, 0.42, 0.46)
    else:
        m.quad(
            "lime",
            (-hall, y, 0.02),
            (hall, y, 0.02),
            (hall, y + 1.7, 0.02),
            (-hall, y + 1.7, 0.02),
            (0.30, 0.13, 0.10),
            (PAINT, 0.6),
        )
    for x in (-6.0, 6.0):
        window(m, d, x, y, 1.25, 1.55, 0)
    for x in (-6.0, -3.0, 0, 3.0, 6.0):
        window(m, d, x, y + 2.85, 1.15, 1.20, 0)
    # The frieze of cut twigs under the roof, dyed maroon, with gilt mirrors; white beads over and
    # under it.
    y = high - 1.35
    for zone, (y0, y1, out, c, kind) in enumerate(
        (
            (y - 0.16, y, 0.16, (0.12, 0.20, 0.40), PAINT),
            (y, y + 1.0, 0.09, (0.33, 0.085, 0.065), BRICK),
            (y + 1.0, y + 1.14, 0.18, (0.80, 0.55, 0.20), PAINT),
            (y + 1.14, high + 0.05, 0.28, white, WALL),
        )
    ):
        del zone
        path = [(-h, 0), (h, 0), (h, -deep), (-h, -deep)]
        m.course("lime", path, [(0, y0), (out, y0), (out, y1), (0, y1)], c, (kind, 0.6), long=99)
    m.course(
        "lime",
        [(-h, 0), (h, 0), (h, -deep), (-h, -deep)],
        [(0.28, high + 0.05), (-0.3, high + 0.07), (-0.3, high - 0.5)],
        white,
        (WALL, 0),
        long=99,
    )
    if d < 2:
        n = (9, 9)[d]
        for i in range(n):
            x = (i - (n - 1) / 2) * w / n
            disc = Part(50)
            disc.lathe(
                "gilt",
                [(0.27, 0), (0.27, 0.03), (0.21, 0.055), (0.17, 0.04), (0.10, 0.07), (0, 0.10)],
                (18, 8)[d],
                GOLD,
                band="petal",
                turns=0.4,
            )
            for p, uv, c, k in disc.soup["gilt"]:
                m.tris(
                    "gilt",
                    np.stack([p[..., 0] + x, p[..., 2] * -1 + y + 0.5, p[..., 1] + 0.09], 2),
                    uv,
                    c,
                    k,
                )
    # The golden roof of the upper chapel, set back, with its finial.
    rw, rd, ry = 3.0, 1.9, high + 1.5
    m.box(
        "lime",
        (0, high + 0.55, -deep / 2 - 0.4),
        (rw * 2 - 1.0, 2.1, rd * 2 - 1.0),
        (0.55, 0.13, 0.09),
        (PAINT, 0.6),
        "-y",
    )
    eaves = np.array([(-rw, ry, rd), (rw, ry, rd), (rw, ry, -rd), (-rw, ry, -rd)]) + (
        0,
        0,
        -deep / 2 - 0.4,
    )
    ridge = np.array([(-1.3, ry + 1.25, 0), (1.3, ry + 1.25, 0)]) + (0, 0, -deep / 2 - 0.4)
    for a, b, c, e in ((0, 1, 1, 0), (1, 2, 1, 1), (2, 3, 0, 1), (3, 0, 0, 0)):
        n = 6 if d == 0 else 1
        t = np.linspace(0, 1, n + 1)[:, None, None]
        s = np.linspace(0, 1, 9 if d == 0 else 2)[None, :, None]
        low, up = eaves[a] * (1 - s) + eaves[b] * s, ridge[e] * (1 - s) + ridge[c] * s
        p = low * (1 - t) + up * t
        p[..., 1] -= (
            np.sin(np.pi * t[..., 0]) * 0.16
            - (np.abs(s[..., 0] * 2 - 1) ** 3) * 0.22 * (1 - t[..., 0]) ** 2
        )
        run = np.linalg.norm(eaves[b] - eaves[a]) * (s[..., 0] - 0.5)
        m.grid(
            "gilt",
            p,
            gilt_uv("sheet", np.repeat(run, n + 1, 0), np.repeat(t[..., 0], s.shape[1], 1)),
            GOLD,
        )
    m.quad("lime", eaves[3], eaves[2], eaves[1], eaves[0], (0.36, 0.09, 0.07), (PAINT, 0.7))
    n = (14, 7, 4)[d]
    vase = [
        (0.16, 0),
        (0.20, 0.08),
        (0.12, 0.16),
        (0.22, 0.34),
        (0.20, 0.50),
        (0.08, 0.62),
        (0.12, 0.70),
        (0.05, 0.84),
        (0.0, 1.10),
    ]
    m.lathe("gilt", vase, n, GOLD, band="plain", turns=0.3, at=(0, ry + 1.2, -deep / 2 - 0.4))
    # The wheel of the teaching between two deer, and a banner of victory at each corner.
    y = high + 0.06
    m.box("lime", (0, y + 0.10, -0.12), (3.0, 0.24, 0.5), white, (WALL, 0), "-y")
    y += 0.22
    if d < 2:
        n = (28, 14)[d]
        a = np.linspace(0, 2 * np.pi, n + 1)
        ring = np.stack([0.48 * np.sin(a), y + 0.66 + 0.48 * np.cos(a), np.full_like(a, -0.12)], 1)
        m.tube("gilt", ring[:-1].tolist() + [ring[0].tolist()], 0.065, (7, 4)[d], GOLD)
        for i in range(8):
            b = i * np.pi / 4
            m.tube(
                "gilt",
                [
                    (0.05 * np.sin(b), y + 0.66 + 0.05 * np.cos(b), -0.12),
                    (0.62 * np.sin(b), y + 0.66 + 0.62 * np.cos(b), -0.12),
                ],
                [0.03, 0.022],
                (6, 3)[d],
                GOLD,
            )
        m.lathe(
            "gilt",
            [(0.30, y - 0.02), (0.30, y + 0.04), (0.12, y + 0.12), (0.10, y + 0.20)],
            n // 2,
            GOLD,
            band="petal",
            turns=0.3,
            at=(0, 0, -0.12),
        )
        deer(m, d, y)
    for s in (1, -1):
        prof = [
            (0.20, 0),
            (0.24, 0.10),
            (0.14, 0.18),
            (0.30, 0.24),
            (0.31, 0.44),
            (0.27, 0.46),
            (0.32, 0.50),
            (0.32, 0.72),
            (0.27, 0.74),
            (0.33, 0.78),
            (0.33, 1.02),
            (0.22, 1.08),
            (0.10, 1.18),
            (0.12, 1.26),
            (0.04, 1.38),
            (0, 1.55),
        ]
        m.lathe(
            "gilt",
            prof[:: (1, 2, 3)[d]] if d < 2 else [(0.3, 0), (0.33, 1.0), (0, 1.55)],
            (16, 8, 5)[d],
            GOLD,
            band="petal",
            turns=0.4,
            at=(s * (h - 0.35), high + 0.04, -0.15),
        )
    return m


def deer(m, d, y):
    def field(p):
        s = p.copy()
        s[..., 2] = np.abs(s[..., 2])
        return near(
            egg(p, (0, 0.24, 0), (0.30, 0.15, 0.13)),
            limb(p, (-0.20, 0.30, 0), (-0.27, 0.56, 0), 0.085, 0.055),
            limb(p, (-0.26, 0.60, 0), (-0.39, 0.60, 0), 0.062, 0.030),
            limb(s, (-0.18, 0.18, 0.07), (-0.34, 0.05, 0.09), 0.05, 0.032),
            limb(s, (0.20, 0.18, 0.08), (0.02, 0.05, 0.12), 0.08, 0.032),
            limb(s, (-0.24, 0.64, 0.04), (-0.19, 0.74, 0.09), 0.026, 0.010),
        )

    q = Part(70)
    q.solid(
        "gilt",
        field,
        (-0.48, -0.02, -0.2),
        (0.36, 0.80, 0.2),
        0.02,
        (900, 200)[d],
        lambda p: np.ones((len(p), 3)),
        uv=(0.3, 0.875),
    )
    for s in (1, -1):
        # They face the wheel.
        for p, uv, c, k in q.soup["gilt"]:
            t = p * (s, 1, 1) + (s * 1.05, y, -0.12)
            m.tris("gilt", t if s > 0 else t[:, [0, 2, 1]], uv, c, k)


def mast(d):
    """A pole for a tall upright flag, 9 m, with a gilt top."""
    m = Part()
    m.course(
        "lime",
        square(0.34),
        [(0.04, -0.05), (0.04, 0.30), (-0.05, 0.42), (-0.24, 0.46)],
        WHITE,
        (WALL, 0),
        long=9,
    )
    m.lathe("lime", [(0.075, 0.4), (0.045, 8.6)], (8, 5)[d], (0.42, 0.30, 0.21), (PAINT, 0.7))
    m.lathe(
        "gilt",
        [
            (0.05, 8.58),
            (0.13, 8.66),
            (0.14, 8.74),
            (0.07, 8.82),
            (0.11, 8.94),
            (0.05, 9.08),
            (0, 9.22),
        ],
        (12, 5)[d],
        GOLD,
        band="plain",
        turns=0.2,
    )
    return m


# Each part: its maker, how many levels it has, how far shade reaches, and whether the ground lies
# under it.
PARTS = dict(
    Plinths=(plinths, 3, 2.6), Dome=(dome, 3, 2.6), Harmika=(harmika, 3, 1.6), Spire=(spire, 3,
    0.8), Parasol=(parasol, 3, 1.6), Side=(side, 3, 1.0), SideGate=(side_gate, 3, 1.0), Pier=(pier,
    3, 0.8), Chorten=(chorten, 3, 0.8), Gompa=(gompa, 3, 2.0), Wheel=(wheel, 3, 0.3), Lamp=(lamp, 2,
    0.05), Stand=(stand, 2, 0.5), Burner=(burner, 3, 0.8), Buddha=(buddha, 2, 0.2),
    Elephant=(elephant, 2, 0.6), Mast=(mast, 2, 0.6),
)  # fmt: skip
MONUMENT = ("Plinths", "Dome", "Harmika", "Spire", "Parasol")


def ground(y, half):
    a, b, c, e = (-half, y, half), (half, y, half), (half, y, -half), (-half, y, -half)
    return np.array([[a, b, c], [a, c, e]], float)


def make(job):
    name, level = job
    make_, _, reach = PARTS[name]
    began = time.time()
    part = make_(level)
    made = part.surfaces()
    tris = np.concatenate([m["p"][m["t"]] for m in made.values()])
    others = []
    if name in MONUMENT:
        for other in MONUMENT:
            if other != name:
                q = PARTS[other][0](1)
                others += [np.concatenate([b[0] for b in bits]) for bits in q.soup.values()]
    if name in (
        "Plinths",
        "Side",
        "SideGate",
        "Pier",
        "Chorten",
        "Gompa",
        "Stand",
        "Burner",
        "Elephant",
        "Mast",
        "Lamp",
    ):
        others.append(ground(0.0, 90))
    if name in ("Side", "SideGate"):
        # The wheels shade the niches they hang in.
        others += [cylinder(x, y) for x, y in hung(name)]
    if name == "Wheel":
        # The niche's back, floor and lintel, and the wheels beside it.
        others += [
            ground(-0.36, 0.5),
            ground(0.34, 0.5)[:, ::-1],
            *(cylinder(x, 0) for x in (-0.31, 0.31)),
        ]
    if name == "Buddha":
        others.append(
            np.array(
                [
                    [(-0.4, 0, -0.2), (0.4, 0, -0.2), (0.4, 0.9, -0.2)],
                    [(-0.4, 0, -0.2), (0.4, 0.9, -0.2), (-0.4, 0.9, -0.2)],
                ],
                float,
            )
        )
    for mat, m in made.items():
        if mat == "face":
            m["o"] = np.array(EYES_SHADE[str(level)]) / 255
            continue
        m["o"] = openness(m["p"], m["n"], m["t"], [tris, *others], reach, 40 if level == 0 else 28)
    if name == "Wheel":
        # It turns, so its shade must not turn with it: the mean round it at each height.
        for m in made.values():
            key = np.round(m["p"][:, 1] * 500).astype(int) * 100 + np.round(
                np.hypot(m["p"][:, 0], m["p"][:, 2]) * 50
            ).astype(int)
            for v in np.unique(key):
                m["o"][key == v] = m["o"][key == v].mean()
    return f"{name}_{level}", made, len(tris), time.time() - began


def hung(name="Side"):
    """Where the wheels hang along a side: their x and the height of their middle."""
    out = []
    places = range(BAYS) if name == "Side" else (0, 1, 2, 6, 7, 8)
    for i in places:
        n = 5 - i % 2
        x = (i - (BAYS - 1) / 2) * BAY
        out += [
            (x + ((j + 0.5) / n - 0.5) * (2 * NICHE - 0.04), (SILL + LINTEL) / 2) for j in range(n)
        ]
    return out


def cylinder(x, y, z=-0.2, r=0.13, h=0.21):
    a = np.linspace(0, 2 * np.pi, 7)[:-1]
    p = np.stack([x + r * np.cos(a), z + r * np.sin(a)], 1)
    q = np.roll(p, -1, 0)
    lo, hi = y - h, y + h
    t = [((a[0], lo, a[1]), (b[0], lo, b[1]), (b[0], hi, b[1])) for a, b in zip(p, q, strict=True)]
    t += [((a[0], lo, a[1]), (b[0], hi, b[1]), (a[0], hi, a[1])) for a, b in zip(p, q, strict=True)]
    return np.array(t, float)


def main(path, only=()):
    jobs = [
        (n, lv)
        for n, (_, levels, _) in PARTS.items()
        for lv in range(levels)
        if not only or n in only
    ]
    glb = Glb()
    with ProcessPoolExecutor(max_workers=min(4, os.cpu_count() or 1)) as pool:
        for name, made, tris, took in pool.map(make, jobs):
            glb.mesh(name, made)
            bits = ", ".join(f"{k} {len(m['t'])}" for k, m in made.items())
            print(f"{name:12} {tris:7} triangles  {bits}  {took:.1f} s")
    glb.save(path)
    print(os.path.getsize(path) // 1024, "KB")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])

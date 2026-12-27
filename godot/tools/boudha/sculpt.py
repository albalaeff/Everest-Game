"""Sculpting with distances: a figure is a row of strokes, each of which adds a shape to what stands
there, cuts one out of it or pushes its surface in or out.

A stroke knows the box outside of which it changes nothing, so millions of points are worked out
in little heaps that each meet only a few strokes. x runs to the viewer's right, y up and z towards
the viewer. The unit is a hundredth of a seated figure's height.
"""

import multiprocessing
import os

import numpy as np
from scipy.interpolate import CubicSpline, PchipInterpolator
from scipy.spatial import cKDTree

FAR = 1e3
_work = None


def _one(i):
    return _work(i)


def spread(work, n):
    """work(0) … work(n - 1), shared out among the machine's processors."""
    global _work
    if n < 8 or _work is not None:
        return [work(i) for i in range(n)]
    _work = work
    try:
        with multiprocessing.get_context("fork").Pool(os.cpu_count()) as pool:
            return pool.map(_one, range(n), max(1, n // (os.cpu_count() * 12)))
    finally:
        _work = None


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v, axis=-1, keepdims=True)


def smooth(a, b, x):
    """Nought at a, one at b, with a soft start and end."""
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blend(a, b, k):
    """The nearer of two shapes, run together over k."""
    if np.ndim(k) == 0 and k <= 0:
        return np.minimum(a, b)
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def dome(*u):
    """One in the middle of the unit circle, nought from its edge on."""
    r = sum(v * v for v in u)
    return np.clip(1 - r, 0, None) ** 2


def bell(t):
    return np.exp(-t * t)


class Line:
    """A curve through a few points, looked up in a table."""

    def __init__(self, x, y, soft=False, n=4096):
        x, y = np.asarray(x, float), np.asarray(y, float)
        f = CubicSpline(x, y) if soft else PchipInterpolator(x, y)
        self.a, self.b, self.n = x[0], x[-1], n
        t = np.linspace(self.a, self.b, n)
        self.v = f(t).astype(np.float32)
        self.s = f(t, 1).astype(np.float32)

    def _at(self, x):
        return np.clip((x - self.a) * ((self.n - 1) / (self.b - self.a)), 0, self.n - 1.001)

    def __call__(self, x):
        q = self._at(x)
        i = q.astype(np.int32)
        return self.v[i] + (q - i) * (self.v[i + 1] - self.v[i])

    def slope(self, x):
        return self.s[np.rint(self._at(x)).astype(np.int32)]


def curve(points, n=40, closed=False):
    """A smooth line of n points through the given ones, evenly spaced along it."""
    p = np.asarray(points, float)
    if closed:
        p = np.vstack([p, p[:1]])
    t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
    f = CubicSpline(t, p, bc_type="periodic" if closed else "natural")
    fine = f(np.linspace(0, t[-1], 40 * n))
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(fine, axis=0), axis=1))]
    return np.stack(
        [np.interp(np.linspace(0, s[-1], n), s, fine[:, i]) for i in range(p.shape[1])], 1
    )


def turned(x=0.0, y=0.0, z=0.0):
    """A turn about x, then y, then z, in degrees, as a matrix whose columns are the turned axes."""
    a, b, c = np.radians([x, y, z])
    rx = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    ry = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    rz = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return rz @ ry @ rx


def frame(forward, up):
    """Axes with y along ``forward`` and z as near ``up`` as that leaves it."""
    y = unit(forward)
    z = np.asarray(up, float)
    z = unit(z - y * (z @ y))
    return np.stack([np.cross(y, z), y, z], 1)


# Shapes: a box, and the distance to the surface, negative within.


def ball(c, r):
    c = np.asarray(c, np.float32)
    return c - r, c + r, lambda p: np.linalg.norm(p - c, axis=1) - r


def egg(c, r, turn=None):
    c, r = np.asarray(c, np.float32), np.asarray(r, np.float32)
    m = None if turn is None else np.asarray(turn, np.float32)
    reach = r if m is None else np.sqrt((m**2) @ (r**2))

    def f(p):
        q = p - c
        if m is not None:
            q = q @ m
        q = q / r
        k0 = np.sqrt((q * q).sum(1))
        q = q / r
        return k0 * (k0 - 1) / np.maximum(np.sqrt((q * q).sum(1)), 1e-6)

    return c - reach, c + reach, f


def pill(a, b, ra, rb):
    """A limb from a to b, as thick as ra there and rb here, with round ends."""
    a, b = np.asarray(a, np.float32), np.asarray(b, np.float32)
    ab = b - a
    l2 = max(float(ab @ ab), 1e-9)

    def f(p):
        q = p - a
        t = np.clip(q @ ab / l2, 0, 1)
        q = q - t[:, None] * ab
        return np.sqrt((q * q).sum(1)) - (ra + (rb - ra) * t)

    r = max(ra, rb)
    return np.minimum(a, b) - r, np.maximum(a, b) + r, f


def pipe(points, radii, flat=None):
    """A tube along a line of points. ``flat`` is a way in which it is thinner, and how much."""
    p = np.asarray(points, np.float32)
    r = np.broadcast_to(np.asarray(radii, np.float32), len(p)).copy()
    a, ab, ra, dr = p[:-1], np.diff(p, axis=0), r[:-1], np.diff(r)
    l2 = np.maximum((ab * ab).sum(1), 1e-9)
    mid, half = a + ab / 2, np.sqrt(l2) / 2
    most, least = np.maximum(ra, r[1:]), np.minimum(ra, r[1:])
    k = 1 if flat is None else 1 / flat[1]
    n = None if flat is None else np.asarray(unit(flat[0]), np.float32)

    def f(q):
        # Only the stretches that can be the nearest to one of these points.
        lo, hi = q.min(0), q.max(0)
        far = np.sqrt((((lo + hi) / 2 - mid) ** 2).sum(1))
        wide = np.sqrt(((hi - lo) ** 2).sum()) / 2 + half
        i = np.flatnonzero(far - wide - most <= ((far + wide) * k - least).min())
        v = q[:, None] - a[i]
        t = np.clip((v * ab[i]).sum(2) / l2[i], 0, 1)
        v = v - t[..., None] * ab[i]
        if n is not None:
            v = v + (v @ n)[..., None] * (n * (k - 1))
        return (np.sqrt((v * v).sum(2)) - (ra[i] + dr[i] * t)).min(1)

    m = float(r.max())
    return p.min(0) - m, p.max(0) + m, f


def rod(points, radii):
    """A round limb through a few points, bent and swelling without a corner."""
    p = np.c_[np.asarray(points, float), np.broadcast_to(np.asarray(radii, float), len(points))]
    t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p[:, :3], axis=0), axis=1))]
    q = PchipInterpolator(t, p)(np.linspace(0, t[-1], 121))
    for _ in range(50):
        q[1:-1] = (q[:-2] + 2 * q[1:-1] + q[2:]) / 4
    t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q[:, :3], axis=0), axis=1))]
    line = CubicSpline(t, q)
    long, n = t[-1], 2048
    s = np.linspace(0, long, n + 1)
    table = np.concatenate([line(s), line(s, 1)[:, :3], line(s, 2)[:, :3]], 1).astype(np.float32)
    knots = np.linspace(0, long, 25)
    rough = np.float32(line(knots)[:, :3])
    a, ab = rough[:-1], np.diff(rough, axis=0)
    l2 = (ab * ab).sum(1)

    def look(u):
        x = u * (n / long)
        i = np.minimum(x.astype(np.int32), n - 1)
        return table[i] + (x - i)[:, None] * (table[i + 1] - table[i])

    m = float(q[:, 3].max())

    def near(p, u):
        """From a place on the rough line to the nearest one on the bow itself."""
        for _ in range(5):
            c = look(u)
            w = p - c[:, :3]
            u = np.clip(
                u + (w * c[:, 4:7]).sum(1) / np.clip(1 - (w * c[:, 7:]).sum(1), 0.35, 4), 0, long
            )
        c = look(u)
        return np.sqrt(((p - c[:, :3]) ** 2).sum(1)) - c[:, 3], u

    def f(p):
        v = p[:, None] - a
        t = np.clip((v * ab).sum(2) / l2, 0, 1)
        far = ((v - t[..., None] * ab) ** 2).sum(2)
        all_ = np.arange(len(p))
        i = far.argmin(1)
        d, u = near(p, np.float32((i + t[all_, i]) * (long / 24)))
        # In the crook of a bent limb its other half is as near: the two run together there.
        least = far[all_, i]
        far[np.abs(np.arange(24) - i[:, None]) < 4] = np.inf
        j = far.argmin(1)
        both = np.flatnonzero(np.sqrt(far[all_, j]) - np.sqrt(least) < m * 0.6)
        if len(both):
            j = j[both]
            e, w = near(p[both], np.float32((j + t[both, j]) * (long / 24)))
            k = 0.22 * m * smooth(0.5 * m, 1.6 * m, np.abs(w - u[both]))
            d[both] = blend(d[both], e, np.maximum(k, 1e-6))
        return d

    return np.float32(q[:, :3].min(0) - m), np.float32(q[:, :3].max(0) + m), f


def slab(c, half, soft, turn=None):
    """A box with round edges."""
    c, h = np.asarray(c, np.float32), np.asarray(half, np.float32) - soft
    m = np.eye(3, dtype=np.float32) if turn is None else np.asarray(turn, np.float32)
    reach = np.abs(m) @ (h + soft)

    def f(p):
        q = np.abs((p - c) @ m) - h
        return np.sqrt((np.maximum(q, 0) ** 2).sum(1)) + np.minimum(q.max(1), 0) - soft

    return c - reach, c + reach, f


def loft(low, high, wide, front, back, power=2.0):
    """A trunk whose level cuts are ovals: half its width, how far it comes to the front and goes to
    the back, all by height. ``power`` over two makes the ovals squarer."""
    one = power if callable(power) else (lambda y: np.float32(power))
    ys = np.linspace(low, high, 200)
    w, f0, b0 = wide(ys), front(ys), back(ys)

    def f(p):
        x, y, z = p[:, 0], np.clip(p[:, 1], low, high), p[:, 2]
        n = one(y)
        a, zf, zb = np.maximum(wide(y), 1e-3), front(y), back(y)
        b, c = np.maximum((zf - zb) / 2, 1e-3), (zf + zb) / 2
        u, v = np.abs(x) / a, np.abs(z - c) / b
        un, vn = np.maximum(u, 1e-5) ** n, np.maximum(v, 1e-5) ** n
        rho = np.maximum((un + vn) ** (1 / n), 1e-4)
        g = rho / (un + vn)
        gx, gz = g * un / np.maximum(np.abs(x), 1e-4), g * vn / np.maximum(np.abs(z - c), 1e-4)
        da, db, dc = (
            wide.slope(y),
            (front.slope(y) - back.slope(y)) / 2,
            (front.slope(y) + back.slope(y)) / 2,
        )
        gy = g * (un * da / a + vn * db / b) + gz * np.sign(z - c) * dc
        # Beside a flat top the slope says little about what is further off.
        level = np.sqrt(gx * gx + gz * gz)
        most = level * (1 + 0.3 / np.maximum(np.abs(rho - 1), 1e-3))
        gy = np.clip(gy, -most, most)
        d = (rho - 1) / np.sqrt(level * level + gy * gy + 1e-6)
        over = np.abs(p[:, 1] - y)
        return np.where(
            over > 0,
            np.sqrt(np.maximum(d, 0) ** 2 + over * over),
            np.maximum(d, np.maximum(low - y, y - high)),
        )

    return np.float32([-w.max(), low, b0.min()]), np.float32([w.max(), high, f0.max()]), f


class Body:
    def __init__(self):
        self.strokes, self.at_, self.zones = [], None, []

    # Everything between ``within`` and its end is given in a part's own measure.
    def within(self, at=(0, 0, 0), turn=None, size=1.0):
        return _Within(
            self,
            np.asarray(at, np.float32),
            np.eye(3, dtype=np.float32) if turn is None else np.asarray(turn, np.float32),
            float(size),
        )

    def stroke(self, lo, hi, f, solid=False):
        lo, hi = np.asarray(lo, np.float32), np.asarray(hi, np.float32)
        for at, turn, size in reversed(self.at_ or []):
            corners = np.array(
                [
                    [(lo, hi)[i][0], (lo, hi)[j][1], (lo, hi)[k][2]]
                    for i in (0, 1)
                    for j in (0, 1)
                    for k in (0, 1)
                ]
            )
            world = corners @ turn.T * size + at
            lo, hi = world.min(0), world.max(0)
            f = _moved(f, at, turn, size)
        self.strokes.append((lo, hi, f, solid))

    def add(self, shape, k=0.0, near=0.0):
        """Joins a shape to the rest, run together over k. ``near`` is how far outside its box it is
        still felt, for the shapes that later ones run into."""
        lo, hi, f = shape
        m = max(k, near, 0.6 / self.size)
        self.stroke(lo - m, hi + m, lambda p, d: blend(d, f(p), k), True)

    def cut(self, shape, k=0.0):
        lo, hi, f = shape
        m = max(k, 0.0)
        self.stroke(lo - m, hi + m, lambda p, d: -blend(-d, f(p), k))

    def push(self, lo, hi, height):
        """Moves the surface out by height(p), which must be nought at the box's walls."""
        self.stroke(lo, hi, lambda p, d: d - height(p))

    @property
    def shape(self):
        """All of it as one shape, to be joined to another body in one go."""
        return (
            np.min([s[0] for s in self.strokes], 0),
            np.max([s[1] for s in self.strokes], 0),
            self,
        )

    @property
    def size(self):
        s = 1.0
        for _, _, k in self.at_ or []:
            s *= k
        return s

    def zone(self, name, test):
        """Says that where test(p) holds the surface is something: skin, hair, a robe. The last one
        counts."""
        for at, turn, size in reversed(self.at_ or []):
            test = _asked(test, at, turn, size)
        self.zones.append((name, test))

    def zones_at(self, p):
        names = [""] + sorted({n for n, _ in self.zones})
        out = np.zeros(len(p), np.int32)
        for name, test in self.zones:
            out[test(p)] = names.index(name)
        return out, names

    def __call__(self, p, pad=0.0, grow=0.0):
        """The distance at each point. ``grow`` feels solid shapes that much further off than they
        need to be for the surface alone."""
        d = np.full(len(p), FAR, np.float32)
        if not len(p):
            return d
        lo, hi = p.min(0), p.max(0)
        for a, b, f, solid in self.strokes:
            m = max(pad, grow if solid else 0)
            a, b = a - m, b + m
            if (hi < a).any() or (lo > b).any():
                continue
            if (lo >= a).all() and (hi <= b).all():
                d = f(p, d)
                continue
            m = ((p >= a) & (p <= b)).all(1)
            if m.any():
                d[m] = f(p[m], d[m])
        return d

    def many(self, p, heap=4096, grow=0.0):
        """Any number of points, sorted into heaps that lie close together."""
        p = np.asarray(p, np.float32)
        if len(p) <= heap:
            return self(p, 0.0, grow)
        q = np.clip((p - p.min(0)) / max(np.ptp(p, axis=0).max(), 1e-6) * 1023, 0, 1023).astype(
            np.int64
        )
        key = np.zeros(len(p), np.int64)
        for bit in range(10):
            for axis in range(3):
                key |= ((q[:, axis] >> bit) & 1) << (3 * bit + axis)
        order = np.argsort(key, kind="stable")
        out = np.empty(len(p), np.float32)
        out[order] = np.concatenate(
            spread(
                lambda i: self(p[order[i * heap : (i + 1) * heap]], 0.0, grow), -(-len(p) // heap)
            )
        )
        return out

    def slope(self, p, e=0.06):
        """Which way is out: the gradient, not made to length one."""
        p = np.asarray(p, np.float32)
        k = np.float32([[1, -1, -1], [-1, -1, 1], [-1, 1, -1], [1, 1, 1]])
        q = (p[None] + k[:, None] * e).reshape(-1, 3)
        d = self.many(q).reshape(4, -1)
        return np.einsum("ij,ik->jk", d, k) / (4 * e)

    def onto(self, p, lift=0.0, steps=6, e=0.06, most=1.5):
        """The points moved along the slope until they lie on the surface, or ``lift`` above it."""
        p = np.array(p, np.float32)
        for _ in range(steps):
            d = self.many(p) - lift
            g = self.slope(p, e)
            s = d / np.maximum((g * g).sum(1), 0.05)
            step = g * s[:, None]
            far = np.linalg.norm(step, axis=1)
            p -= step * np.minimum(1, most / np.maximum(far, 1e-6))[:, None]
        return p

    def mesh(self, step, lo=None, hi=None, block=12):
        """The surface as triangles, on a grid of ``step``."""
        from skimage.measure import marching_cubes

        if lo is None:
            lo = np.min([s[0] for s in self.strokes], 0)
            hi = np.max([s[1] for s in self.strokes], 0)
        lo, hi = np.asarray(lo, float) - step * 2, np.asarray(hi, float) + step * 2
        n = np.ceil((hi - lo) / (step * block)).astype(int)
        half = step * block / 2
        mid = np.stack(
            np.meshgrid(
                *[lo[i] + (np.arange(n[i]) + 0.5) * 2 * half for i in range(3)], indexing="ij"
            ),
            -1,
        ).reshape(-1, 3)
        near = np.concatenate(
            [self(np.float32(mid[i : i + 512]), pad=half * 1.8) for i in range(0, len(mid), 512)]
        )
        volume = np.ones(n * block + 1, np.float32)
        spot = lambda which: np.stack(np.unravel_index(np.flatnonzero(which), n), 1)
        # What lies deep inside is only filled, then the heaps along the surface are worked out.
        for i in spot(near < -half * 3):
            volume[tuple(slice(a * block, (a + 1) * block + 1) for a in i)] = -1
        cell = np.stack(np.meshgrid(*[np.arange(block + 1)] * 3, indexing="ij"), -1).reshape(-1, 3)
        heaps = spot(np.abs(near) < half * 3.2)
        done = spread(lambda i: self(np.float32(lo + (heaps[i] * block + cell) * step)), len(heaps))
        for i, d in zip(heaps, done, strict=True):
            volume[tuple(slice(a * block, (a + 1) * block + 1) for a in i)] = np.clip(
                d, -1, 1
            ).reshape((block + 1,) * 3)
        v, f, _, _ = marching_cubes(volume, 0.0)
        v = v * step + lo
        a, b, c = v[f].transpose(1, 0, 2)
        if np.einsum("ij,ij->", a, np.cross(b, c)) < 0:
            f = f[:, ::-1]
        return v, f.copy()


class Seam:
    """A line laid on a body, such as a robe's hem. Asked about points near it, it says how far off
    they lie, below nought on its right and above it on its left, and how far along it that is."""

    def __init__(self, body, points, closed=False, n=700, lay=True):
        p = np.float32(curve(points, n, closed))
        if lay:
            p = body.onto(p, steps=8, e=0.1, most=2.5)
            for _ in range(10):
                q = (np.roll(p, 1, 0) + 2 * p + np.roll(p, -1, 0)) / 4
                p = q if closed else np.vstack([p[:1], q[1:-1], p[-1:]])
            p = body.onto(p, steps=3, e=0.1)
        way = np.roll(p, -1, 0) - np.roll(p, 1, 0) if closed else np.gradient(p, axis=0)
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        out = body.slope(p, 0.15)
        out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-6)
        self.p, self.way, self.out = p, way, out
        self.side = np.cross(out, way)
        self.along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
        self.long = float(self.along[-1])
        self.tree = cKDTree(p)

    def __call__(self, q):
        last = len(self.p) - 1
        _, i = self.tree.query(q)
        at = i.astype(np.float32)
        gap = self.long / last
        for n in range(3):
            i = np.clip(at.astype(np.int32), 0, last - 1)
            w = np.clip(at - i, 0, 1)[:, None]
            here = lambda v, i=i, w=w: v[i] + (v[i + 1] - v[i]) * w
            v = q - here(self.p)
            way = here(self.way)
            t = (v * way).sum(1)
            if n < 2:
                at = np.clip(at + 0.8 * t / gap, 0, last)
        v = v - way * t[:, None]
        # What stands off the skin does not count as being further away.
        out = here(self.out)
        v = v - out * np.clip((v * out).sum(1), -1.2, 1.2)[:, None]
        far = np.sqrt((v * v).sum(1))
        return np.where((v * here(self.side)).sum(1) < 0, -far, far), at * gap + t

    def box(self, m):
        return self.p.min(0) - m, self.p.max(0) + m


class _Within:
    def __init__(self, body, at, turn, size):
        self.body, self.place = body, (at, turn, size)

    def __enter__(self):
        self.body.at_ = (self.body.at_ or []) + [self.place]
        return self.body

    def __exit__(self, *_):
        self.body.at_ = self.body.at_[:-1]


def _moved(f, at, turn, size):
    return lambda p, d: f((p - at) @ turn / size, d / size) * size


def _asked(test, at, turn, size):
    return lambda p: test((p - at) @ turn / size)

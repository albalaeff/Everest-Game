"""Bodywork as smooth solids: surfaces that meet in fillets, meshed, then cut along drawn lines.

Metres, x to the right, y up from the road, the nose towards -z. A solid is a function of points
(..., 3) that is negative inside. Only the right half (x >= 0) is ever built: ``mirrored`` adds
the left one.
"""

import numba
import numpy as np
from scipy.interpolate import Akima1DInterpolator, CubicSpline, PchipInterpolator
from skimage.measure import marching_cubes

# Curves and blends -------------------------------------------------------------------------------


def _line(kind, points):
    p = np.asarray(points, float)
    f = kind(p[:, 0], p[:, 1])
    lo, hi = p[0, 0], p[-1, 0]
    slope = f.derivative()
    a, b = float(slope(lo)), float(slope(hi))

    def at(x):
        x = np.asarray(x, float)
        c = np.clip(x, lo, hi)
        return f(c) + np.where(x < lo, (x - lo) * a, 0) + np.where(x > hi, (x - hi) * b, 0)

    return at


def flow(*points):
    """A line with even curvature through a few (x, y) points, straight beyond its ends."""
    return _line(lambda x, y: CubicSpline(x, y, bc_type="natural"), points)


def tight(*points):
    """A line that never swings past its (x, y) points."""
    return _line(PchipInterpolator, points)


def taut(*points):
    """Between the two: level runs stay level, corners stay near."""
    return _line(Akima1DInterpolator, points)


def ramp(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * t * (t * (6 * t - 15) + 10)


def swell(x, middle, reach):
    """1 at the middle, 0 beyond the reach, without a corner anywhere."""
    t = np.clip(1 - ((np.asarray(x, float) - middle) / reach) ** 2, 0, 1)
    return t * t * t


def meet(a, b, r):
    """The inside of both, their edge rounded to about the radius r."""
    k = np.maximum(np.asarray(r) * 1.757, 1e-6)
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.maximum(a, b) + h * h * h * k / 6


def join(a, b, r):
    """The inside of either, the valley between them filled to about the radius r."""
    return -meet(-a, -b, r)


def less(a, b, r):
    """a without b."""
    return meet(a, -b, r)


def plane(p, a, b, sag=0.0, bow=None):
    """Distance out of a pane that runs from a up to b, both (z, y). The body lies on its right
    going from a to b. ``sag`` bulges its middle, ``bow(x)`` sweeps its sides along z."""
    az, ay = a
    dz, dy = b[0] - az, b[1] - ay
    long = np.hypot(dz, dy)
    dz, dy = dz / long, dy / long
    z = p[..., 2] - az - (bow(p[..., 0]) if bow else 0)
    y = p[..., 1] - ay
    u = np.clip((z * dz + y * dy) / long, -0.25, 1.25)
    return -z * dy + y * dz - sag * 4 * u * (1 - u)


def box(p, low, high, r):
    """A block with rounded edges, true distance outside."""
    low, high = np.asarray(low, float), np.asarray(high, float)
    q = np.abs(p - (low + high) / 2) - (high - low) / 2 + r
    return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(axis=-1), 0) - r


def drum(p, y, z, r):
    """Distance from a round bar along x."""
    return np.hypot(p[..., 1] - y, p[..., 2] - z) - r


# Drawn outlines ----------------------------------------------------------------------------------


@numba.njit(cache=True, fastmath=True)
def _polygon(px, py, x, y, closed):
    n = len(px)
    out = np.empty(len(x))
    for i in range(len(x)):
        best, inside = 1e18, False
        u, v = x[i], y[i]
        for j in range(n if closed else n - 1):
            k = (j + 1) % n
            ax, ay, bx, by = px[j], py[j], px[k], py[k]
            dx, dy = bx - ax, by - ay
            m = dx * dx + dy * dy
            t = ((u - ax) * dx + (v - ay) * dy) / m if m > 0 else 0.0
            t = min(1.0, max(0.0, t))
            ex, ey = u - ax - t * dx, v - ay - t * dy
            d = ex * ex + ey * ey
            if d < best:
                best = d
            if (ay > v) != (by > v) and u < dx * (v - ay) / (by - ay) + ax:
                inside = not inside
        d = np.sqrt(best)
        out[i] = -d if closed and inside else d
    return out


class Outline:
    """A closed line on a drawing: corners (a, b[, radius]), seen from a side.

    ``view`` names the drawing: side (z, y), front (x, y) or top (x, z)."""

    AXES = {"side": (2, 1), "front": (0, 1), "top": (0, 2)}

    def __init__(self, view, corners, radius=0.0, steps=7):
        self.view, self.axes = view, self.AXES[view]
        c = [(p[0], p[1], p[2] if len(p) > 2 else radius) for p in corners]
        line = []
        for i, (x, y, r) in enumerate(c):
            p = np.array([x, y])
            a, b = np.array(c[i - 1][:2]) - p, np.array(c[(i + 1) % len(c)][:2]) - p
            la, lb = np.linalg.norm(a), np.linalg.norm(b)
            a, b = a / la, b / lb
            half = np.arccos(np.clip(a @ b, -1, 1)) / 2
            if r <= 0 or half > 1.55:
                line.append(p)
                continue
            cut = min(r / np.tan(half), la * 0.49, lb * 0.49)
            r = cut * np.tan(half)
            mid = p + (a + b) / np.linalg.norm(a + b) * r / np.sin(half)
            s, e = p + a * cut - mid, p + b * cut - mid
            turn = np.arctan2(s[0] * e[1] - s[1] * e[0], s @ e)
            for t in np.linspace(0, 1, steps):
                w = turn * t
                line.append(
                    mid + [s[0] * np.cos(w) - s[1] * np.sin(w), s[0] * np.sin(w) + s[1] * np.cos(w)]
                )
        self.line = np.array(line)

    @classmethod
    def ring(cls, view, x, y, r, n=28):
        a = np.arange(n) * 2 * np.pi / n
        return cls(view, np.stack([x + np.cos(a) * r, y + np.sin(a) * r], 1).tolist())

    def __call__(self, p):
        a, b = self.axes
        flat = p.reshape(-1, 3)
        d = _polygon(self.line[:, 0], self.line[:, 1], flat[:, a].copy(), flat[:, b].copy(), True)
        return d.reshape(p.shape[:-1])

    def grown(self, by):
        return lambda p: self(p) - by


class Stroke:
    """An open line on a drawing."""

    def __init__(self, view, points, n=0):
        self.view, self.axes = view, Outline.AXES[view]
        p = np.asarray(points, float)
        if n:
            run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
            t = np.linspace(0, run[-1], n)
            p = np.stack([Akima1DInterpolator(run, p[:, i])(t) for i in range(2)], 1)
        self.line = p

    def __call__(self, p):
        a, b = self.axes
        flat = p.reshape(-1, 3)
        d = _polygon(self.line[:, 0], self.line[:, 1], flat[:, a].copy(), flat[:, b].copy(), False)
        return d.reshape(p.shape[:-1])


# The cut mesh ------------------------------------------------------------------------------------


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def slope(solid, p, step=0.0015):
    """The outward direction of a solid's surface at points."""
    out = np.empty_like(p)
    for k in range(3):
        e = np.zeros(3)
        e[k] = step
        out[..., k] = solid(p + e) - solid(p - e)
    return unit(out)


def ray(solid, start, way, far=6.0, steps=600):
    """Where rays from outside first meet a solid."""
    p = np.array(start, float).reshape(-1, 3)
    d = unit(np.broadcast_to(np.asarray(way, float), p.shape))
    t = np.zeros(len(p))
    live = np.ones(len(p), bool)
    h = far / steps
    last = np.zeros(len(p))
    for _ in range(steps):
        if not live.any():
            break
        i = np.where(live)[0]
        s = solid(p[i] + d[i] * t[i, None])
        hit = s <= 0
        live[i[hit]] = False
        go = i[~hit]
        last[go] = t[go]
        t[go] += h
    lo, hi = last, t
    for _ in range(24):
        mid = (lo + hi) / 2
        inside = solid(p + d * mid[:, None]) <= 0
        hi = np.where(inside, mid, hi)
        lo = np.where(inside, lo, mid)
    out = p + d * hi[:, None]
    out[live] = np.nan
    return out.reshape(np.shape(start))


def quartered(t, mid):
    """Triangles cut at the points ``mid`` on their edges (-1 for none), and which each came from."""
    count = (mid >= 0).sum(1)
    out, back = [t[count == 0]], [np.where(count == 0)[0]]

    def take(which, *corners):
        for c in corners:
            out.append(np.stack(c, 1))
            back.append(np.where(which)[0])

    for k in range(3):
        l, m = (k + 1) % 3, (k + 2) % 3
        one = (count == 1) & (mid[:, k] >= 0)
        q, r = t[one], mid[one]
        take(one, (q[:, k], r[:, k], q[:, m]), (r[:, k], q[:, l], q[:, m]))
        two = (count == 2) & (mid[:, k] < 0)
        q, r = t[two], mid[two]
        # Corner m is cut off; the rest is a quadrilateral.
        take(
            two,
            (r[:, l], q[:, m], r[:, m]),
            (q[:, k], q[:, l], r[:, l]),
            (q[:, k], r[:, l], r[:, m]),
        )
    every = count == 3
    q, r = t[every], mid[every]
    take(
        every,
        (q[:, 0], r[:, 0], r[:, 2]),
        (r[:, 0], q[:, 1], r[:, 1]),
        (r[:, 2], r[:, 1], q[:, 2]),
        (r[:, 0], r[:, 1], r[:, 2]),
    )
    return np.vstack(out), np.concatenate(back)


LIP = "/lip"


class Skin:
    """The right half of a solid's surface as triangles, each with a label."""

    def __init__(self, solid, low, high, step=0.009, label="paint"):
        self.solid, self.step = solid, step
        low, high = np.array(low, float), np.array(high, float)
        low[0] = -2 * step
        axes = [np.arange(a, b + step, step) for a, b in zip(low, high, strict=True)]
        d = np.empty([len(a) for a in axes])
        y, z = np.meshgrid(axes[1], axes[2], indexing="ij")
        for i, x in enumerate(axes[0]):
            d[i] = solid(np.stack([np.full_like(y, x), y, z], -1))
        v, t, *_ = marching_cubes(d, 0.0, spacing=(step,) * 3)
        v = v.astype(float) + low
        # Settle on the surface itself: the grid only knows it to a fraction of a millimetre.
        n = slope(solid, v)
        v -= n * np.clip(solid(v), -step, step)[:, None]
        n = slope(solid, v)
        face = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
        turned = (face * n[t].mean(1)).sum(1) < 0
        t[turned] = t[turned][:, ::-1]
        self.v, self.n, self.t = v, n, t.astype(np.int64)
        self.names = [label]
        self.label = np.zeros(len(t), int)
        self.split(-self.v[:, 0], np.ones(len(t), bool))
        self.keep(self.v[self.t].mean(1)[:, 0] > 0)
        self.v[np.abs(self.v[:, 0]) < 1e-5, 0] = 0
        self.gaps = []

    def id(self, name):
        if name not in self.names:
            self.names.append(name)
        return self.names.index(name)

    def of(self, *names):
        """Triangles of these labels, the lips of their gaps with them."""
        names = [n for name in names for n in (name, name + LIP) if n in self.names]
        return np.isin(self.label, [self.names.index(n) for n in names])

    @property
    def middle(self):
        """Each triangle's middle and the way it faces, as six numbers."""
        return np.hstack([self.v[self.t].mean(1), unit(self.n[self.t].mean(1))])

    def _along(self, field, ok):
        """A field at the corners of the chosen triangles; the rest are left out of it."""
        s = np.ones(len(self.v))
        used = np.unique(self.t[ok])
        s[used] = field(self.v[used])
        return s

    def keep(self, which):
        self.t, self.label = self.t[which], self.label[which]
        used, back = np.unique(self.t, return_inverse=True)
        self.v, self.n, self.t = self.v[used], self.n[used], back.reshape(-1, 3)

    def split(self, s, chosen):
        """Cut the chosen triangles along s = 0, s given at the points. Neighbours are cut to fit."""
        s = np.where(np.abs(s) < 1e-7, 0, s)
        t = self.t
        a = t[chosen][:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2)
        a = np.sort(a, axis=1)
        a = a[s[a[:, 0]] * s[a[:, 1]] < 0]
        if not len(a):
            return s
        n = len(self.v)
        cut = np.unique(a[:, 0] * n + a[:, 1])
        i, j = cut // n, cut % n
        w = (s[i] / (s[i] - s[j]))[:, None]
        fresh = self.v[i] * (1 - w) + self.v[j] * w
        self.n = np.vstack([self.n, unit(self.n[i] * (1 - w) + self.n[j] * w)])
        self.v = np.vstack([self.v, fresh])
        s = np.r_[s, np.zeros(len(fresh))]
        e = np.sort(t[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2), axis=1)
        key = e[:, 0] * n + e[:, 1]
        at = np.searchsorted(cut, key)
        at[at == len(cut)] = 0
        mid = np.where(cut[at] == key, at + n, -1).reshape(-1, 3)
        self.t, back = quartered(t, mid)
        self.label = self.label[back]
        return s

    def mark(self, name, field, where, over=("paint",), at=0.0):
        """Label what lies within a field (below ``at``), cutting along its edge. ``where`` picks
        triangles by their middles. The edge must not leave what it picks."""
        ok = self.of(*over) & where(self.middle)
        if not ok.any():
            raise ValueError(f"nothing there to mark as {name}")
        self.split(self._along(field, ok) - at, ok)
        ok = self.of(*over) & where(self.middle)
        # A sliver's middle can fall a hair on the wrong side: go by its furthest corner.
        s = (self._along(field, ok) - at)[self.t[ok]]
        far = np.take_along_axis(s, np.abs(s).argmax(1)[:, None], 1)[:, 0]
        self.label[np.where(ok)[0][far < 0]] = self.id(name)

    def gap(self, field, where, over=("paint",), wide=0.0045, name="gap", round=0.005):
        """A panel gap along the edge of a field, its lips rounded off in the light."""
        for at in (-wide / 2 - round, wide / 2 + round, -wide / 2, wide / 2):
            ok = self.of(*over) & where(self.middle)
            if ok.any():
                self.split(self._along(field, ok) - at, ok)
        ok = np.where(self.of(*over) & where(self.middle))[0]
        s = np.abs(field(self.v[self.t[ok]].mean(1)))
        self.label[ok[s < wide / 2]] = self.id(name)
        # The lips are kept apart: only their light turns over the edge, not the whole panel's.
        for i in ok[(s >= wide / 2) & (s < wide / 2 + round)]:
            label = self.names[self.label[i]]
            if not label.endswith(LIP):
                self.label[i] = self.id(label + LIP)
        self.gaps.append((field, where, wide / 2, round))

    def turned(self, p, true):
        """The surface's own direction, turned over at the lips of the gaps."""
        n = true.copy()
        for field, where, half, round_ in self.gaps:
            near = np.where(where(np.hstack([p, true])))[0]
            if not len(near):
                continue
            f = field(p[near])
            a = np.abs(f) - half
            lip = (a > -5e-4) & (a < round_)
            near, f, a = near[lip], f[lip], a[lip]
            if not len(near):
                continue
            g = np.empty((len(near), 3))
            for k in range(3):
                e = np.zeros(3)
                e[k] = 5e-4
                g[:, k] = field(p[near] + e) - field(p[near] - e)
            g -= n[near] * (g * n[near]).sum(1, keepdims=True)
            w = np.clip(1 - np.maximum(a, 0) / round_, 0, 1)
            n[near] = unit(n[near] - unit(g) * (np.sign(f) * w * 0.8)[:, None])
        return n

    def rim(self, which):
        """Directed edges round the chosen triangles, but for those on the car's middle."""
        t = self.t[which]
        e = t[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2)
        key = {(a, b) for a, b in e.tolist()}
        out = np.array([k for k in key if (k[1], k[0]) not in key], int).reshape(-1, 2)
        on = np.abs(self.v[out][..., 0]) < 1e-6
        return out[~on.all(1)]


# Thinning ----------------------------------------------------------------------------------------


def thin(p, n, group, t, faces, error=0.02, weight=0.35, lock=None):
    """Fewer triangles over the same skin. Points shared by two groups stay on the line between."""
    import meshoptimizer

    # One vertex per place, direction and group.
    key = np.round(np.c_[p * 2e4, n * 60, group[:, None]]).astype(np.int64)
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    p, n, group, t = p[first], n[first], group[first], back.ravel()[t]
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])]
    if len(t) > faces:
        out = np.zeros(t.size, np.uint32)
        count = meshoptimizer.simplify_with_attributes(
            out,
            t.astype(np.uint32).ravel(),
            np.ascontiguousarray(p, np.float32),
            np.ascontiguousarray(n, np.float32),
            np.full(3, weight, np.float32),
            target_index_count=int(faces) * 3,
            target_error=error,
        )
        t = out[:count].reshape(-1, 3).astype(np.int64)
    used, back = np.unique(t, return_inverse=True)
    return p[used], n[used], group[used], back.reshape(-1, 3)

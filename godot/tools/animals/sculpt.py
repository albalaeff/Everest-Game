"""Shapes a body out of lofts: a line through a limb or a trunk with the skin's distance from it,
all round, told at stations along it. Lofts run into one another as flesh does, and the whole is
read off a fine grid.
"""

import numpy as np
from hide import unit
from numba import njit, prange


def through(at, rows, where):
    """A smooth line through a table's rows that overshoots nowhere."""
    from scipy.interpolate import PchipInterpolator

    return PchipInterpolator(at, rows, axis=0)(where)


class Loft:
    """``line``: points along the middle. ``rounds``: at each, the skin's distance in eight
    directions: front, front and out, out, back and out, back, back and in, in, front and in.
    ``front`` says which way front is.

    Five numbers do for what is the same on both sides, two for what is round (front to back, side
    to side)."""

    def __init__(
        self, line, rounds, front=(0, 0, -1), blend=0.03, steps=None, less=False, out=None
    ):
        line = np.asarray(line, float)
        r = []
        for q in rounds:
            q = list(np.atleast_1d(q))
            if len(q) == 1:
                q = q * 8
            elif len(q) == 2:
                a, b = q
                m = a * b / np.hypot(a, b) * np.sqrt(2)
                q = [a, m, b, m, a, m, b, m]
            elif len(q) == 3:  # front, side, back
                a, b, c = q
                m, k = (x * b / np.hypot(x, b) * np.sqrt(2) for x in (a, c))
                q = [a, m, b, k, c, k, b, m]
            elif len(q) == 5:
                q = q + q[3:0:-1]
            r.append(q)
        far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
        steps = steps or max(8, int(far[-1] / 0.02))
        s = np.linspace(0, far[-1], steps + 1)
        self.line, self.r = through(far, line, s), through(far, np.array(r, float), s)
        way = unit(np.gradient(self.line, axis=0))
        f = np.asarray(front, float)
        f = np.broadcast_to(f, way.shape) if f.ndim == 1 else through(far, f, s)
        self.front = unit(f - way * np.einsum("ij,ij->i", f, way)[:, None])
        self.out = np.cross(self.front, way)
        want = np.array([1.0, 0, 0]) if out is None else np.asarray(out, float)
        if (self.out @ want).sum() < 0:
            self.out = -self.out
        self.blend, self.less = blend, less

    def box(self):
        m = self.r.max() + self.blend + 0.004
        return self.line.min(0) - m, self.line.max(0) + m


class Ball:
    """An egg, turned as its axes say."""

    def __init__(self, at, r, axes=None, blend=0.03, less=False):
        self.at, self.r = np.asarray(at, float), np.broadcast_to(np.asarray(r, float), 3).copy()
        self.axes = np.eye(3) if axes is None else unit(np.asarray(axes, float))
        self.blend, self.less = blend, less

    def box(self):
        m = self.r.max() + self.blend + 0.004
        return self.at - m, self.at + m


@njit(parallel=True, fastmath=True, cache=True)
def _loft(f, lo, h, i0, i1, line, front, out, rr, blend, less):
    steps = len(line) - 1
    for i in prange(i0[0], i1[0]):
        for j in range(i0[1], i1[1]):
            for k in range(i0[2], i1[2]):
                x, y, z = lo[0] + i * h, lo[1] + j * h, lo[2] + k * h
                best, bs, bt = 1e9, 0, 0.0
                for s in range(steps):
                    ax, ay, az = line[s]
                    dx, dy, dz = line[s + 1, 0] - ax, line[s + 1, 1] - ay, line[s + 1, 2] - az
                    t = ((x - ax) * dx + (y - ay) * dy + (z - az) * dz) / (
                        dx * dx + dy * dy + dz * dz
                    )
                    t = min(max(t, 0.0), 1.0)
                    q = (x - ax - t * dx) ** 2 + (y - ay - t * dy) ** 2 + (z - az - t * dz) ** 2
                    if q < best:
                        best, bs, bt = q, s, t
                s, t = bs, bt
                qx = x - line[s, 0] - t * (line[s + 1, 0] - line[s, 0])
                qy = y - line[s, 1] - t * (line[s + 1, 1] - line[s, 1])
                qz = z - line[s, 2] - t * (line[s + 1, 2] - line[s, 2])
                u = (
                    qx * (front[s, 0] + t * (front[s + 1, 0] - front[s, 0]))
                    + qy * (front[s, 1] + t * (front[s + 1, 1] - front[s, 1]))
                    + qz * (front[s, 2] + t * (front[s + 1, 2] - front[s, 2]))
                )
                v = (
                    qx * (out[s, 0] + t * (out[s + 1, 0] - out[s, 0]))
                    + qy * (out[s, 1] + t * (out[s + 1, 1] - out[s, 1]))
                    + qz * (out[s, 2] + t * (out[s + 1, 2] - out[s, 2]))
                )
                a = np.arctan2(v, u) / (2 * np.pi) * 8
                if a < 0:
                    a += 8
                n = int(a) % 8
                w = a - int(a)
                r, dr = 0.0, 0.0
                p0 = rr[s, (n + 7) % 8] * (1 - t) + rr[s + 1, (n + 7) % 8] * t
                p1 = rr[s, n] * (1 - t) + rr[s + 1, n] * t
                p2 = rr[s, (n + 1) % 8] * (1 - t) + rr[s + 1, (n + 1) % 8] * t
                p3 = rr[s, (n + 2) % 8] * (1 - t) + rr[s + 1, (n + 2) % 8] * t
                r = p1 + 0.5 * w * (
                    p2 - p0 + w * (2 * p0 - 5 * p1 + 4 * p2 - p3 + w * (3 * (p1 - p2) + p3 - p0))
                )
                dr = (
                    0.5
                    * (
                        p2
                        - p0
                        + 2 * w * (2 * p0 - 5 * p1 + 4 * p2 - p3)
                        + 3 * w * w * (3 * (p1 - p2) + p3 - p0)
                    )
                    * 8
                    / (2 * np.pi)
                )
                rho = np.sqrt(best)
                # Past the line's end the skin closes like a cap, no further out than it is narrow.
                over = max(best - u * u - v * v, 0.0) / max(best, 1e-12)
                if over > 1e-3:
                    least = 1e9
                    for m in range(8):
                        least = min(least, rr[s, m] * (1 - t) + rr[s + 1, m] * t)
                    r, dr = r + (least - r) * over, dr * (1 - over)
                d = (rho - r) * r / np.sqrt(r * r + dr * dr)
                e = f[i, j, k]
                if less:
                    d = -d
                    g = max(blend - abs(e - d), 0.0) / max(blend, 1e-9)
                    f[i, j, k] = max(e, d) + g * g * blend * 0.25
                else:
                    g = max(blend - abs(e - d), 0.0) / max(blend, 1e-9)
                    f[i, j, k] = min(e, d) - g * g * blend * 0.25


@njit(parallel=True, fastmath=True, cache=True)
def _ball(f, lo, h, i0, i1, at, axes, r, blend, less):
    for i in prange(i0[0], i1[0]):
        for j in range(i0[1], i1[1]):
            for k in range(i0[2], i1[2]):
                x, y, z = lo[0] + i * h - at[0], lo[1] + j * h - at[1], lo[2] + k * h - at[2]
                a, b = 0.0, 0.0
                for m in range(3):
                    q = x * axes[m, 0] + y * axes[m, 1] + z * axes[m, 2]
                    a += (q / r[m]) ** 2
                    b += (q / (r[m] * r[m])) ** 2
                a, b = np.sqrt(a), np.sqrt(b)
                d = a * (a - 1) / b if b > 1e-9 else -r.min()
                e = f[i, j, k]
                if less:
                    d = -d
                    g = max(blend - abs(e - d), 0.0) / max(blend, 1e-9)
                    f[i, j, k] = max(e, d) + g * g * blend * 0.25
                else:
                    g = max(blend - abs(e - d), 0.0) / max(blend, 1e-9)
                    f[i, j, k] = min(e, d) - g * g * blend * 0.25


class Clay:
    """The right half of a body on a grid; the left is its mirror."""

    def __init__(self, low, high, cell):
        self.cell, self.low = cell, np.array([-4 * cell, low[1], low[2]])
        self.shape = np.ceil((np.asarray(high, float) - self.low) / cell).astype(int) + 1
        self.f = np.full(self.shape, 0.2, np.float32)

    def _range(self, part):
        a, b = part.box()
        i0 = np.maximum(np.floor((a - self.low) / self.cell).astype(int), 0)
        return i0, np.minimum(np.ceil((b - self.low) / self.cell).astype(int) + 1, self.shape)

    def add(self, *parts):
        for p in parts:
            i0, i1 = self._range(p)
            if (i1 <= i0).any():
                continue
            if isinstance(p, Ball):
                _ball(self.f, self.low, self.cell, i0, i1, p.at, p.axes, p.r, p.blend, p.less)
            else:
                _loft(
                    self.f,
                    self.low,
                    self.cell,
                    i0,
                    i1,
                    p.line,
                    p.front,
                    p.out,
                    p.r,
                    p.blend,
                    p.less,
                )
        return self

    def join(self, other, blend):
        g = np.maximum(blend - np.abs(self.f - other.f), 0) / blend
        self.f = np.minimum(self.f, other.f) - g * g * blend * 0.25

    def soften(self, by, where):
        """Eases the skin by so many metres where ``where(y, z)`` is 1, not at all where it is 0."""
        from scipy.ndimage import gaussian_filter

        # Mirrored about the middle plane, which is the fifth sheet.
        whole = np.concatenate([self.f[12:4:-1], self.f[4:]], 0)
        soft = gaussian_filter(whole, by / self.cell, truncate=3)[4:]
        y = self.low[1] + np.arange(self.shape[1]) * self.cell
        z = self.low[2] + np.arange(self.shape[2]) * self.cell
        w = where(y[:, None], z[None, :]).astype(np.float32)
        self.f += (soft - self.f) * w

    def floor(self, y):
        """Nothing goes below this height."""
        self.f = np.maximum(
            self.f,
            (y - self.low[1] - np.arange(self.shape[1]) * self.cell)[None, :, None].astype(
                np.float32
            ),
        )

    def mesh(self):
        """Points and corners of the whole skin."""
        from skimage.measure import marching_cubes

        full = np.concatenate([self.f[:4:-1], self.f[4:]], 0)  # x runs from -(n-1-4) to n-1-4
        p, t, _, _ = marching_cubes(full, 0.0)
        p = p * self.cell + np.array([-(self.shape[0] - 5) * self.cell, self.low[1], self.low[2]])
        return p, t.astype(np.int64)


def eased(p, t, times, keep=0.5):
    """Evened out without shrinking (Taubin)."""
    import scipy.sparse as sp

    e = np.unique(np.sort(np.r_[t[:, :2], t[:, 1:], t[:, [2, 0]]], axis=1), axis=0)
    a, b = e.T
    n = len(p)
    g = sp.csr_matrix((np.ones(2 * len(a)), (np.r_[a, b], np.r_[b, a])), (n, n))
    k = np.asarray(g.sum(1)).ravel()[:, None]
    for _ in range(times):
        for by in (keep, -keep * 1.04):
            p = p + by * (g @ p / k - p)
    return p


def biggest(p, t):
    """The one piece that is the animal, without crumbs."""
    import scipy.sparse as sp
    from scipy.sparse.csgraph import connected_components

    n = len(p)
    part = connected_components(
        sp.csr_matrix(
            (np.ones(2 * len(t)), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (n, n)
        ),
        False,
    )[1]
    keep = part == np.bincount(part).argmax()
    new = np.cumsum(keep) - 1
    return p[keep], new[t[keep[t[:, 0]]]]

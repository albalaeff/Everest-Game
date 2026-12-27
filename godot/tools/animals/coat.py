"""Paints an animal's coat into its texture, hair by hair, from what is known of each place on it."""

import numpy as np
from hide import KINDS, noise, smooth, unit
from numba import njit


def rgb(c):
    """A colour as it is written, in linear light."""
    v = np.array([int(c[i : i + 2], 16) / 255 for i in (0, 2, 4)])
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


@njit(cache=True)
def _spread(size, uv, tri, x, out, seen, slack):
    for f in range(len(tri)):
        i, j, k = tri[f]
        ax, ay, bx, by = uv[i, 0] * size, uv[i, 1] * size, uv[j, 0] * size, uv[j, 1] * size
        cx, cy = uv[k, 0] * size, uv[k, 1] * size
        area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
        if abs(area) < 1e-9:
            continue
        x0, x1 = int(np.floor(min(ax, bx, cx) - 1)), int(np.ceil(max(ax, bx, cx) + 1))
        y0, y1 = int(np.floor(min(ay, by, cy) - 1)), int(np.ceil(max(ay, by, cy) + 1))
        for py in range(max(y0, 0), min(y1, size - 1) + 1):
            for px in range(max(x0, 0), min(x1, size - 1) + 1):
                u, v = px + 0.5, py + 0.5
                b = ((u - ax) * (cy - ay) - (cx - ax) * (v - ay)) / area
                c = ((bx - ax) * (v - ay) - (u - ax) * (by - ay)) / area
                a = 1 - b - c
                least = min(a, b, c)
                if least < -slack or least <= seen[py, px]:
                    continue
                seen[py, px] = least
                for q in range(x.shape[1]):
                    out[py, px, q] = a * x[i, q] + b * x[j, q] + c * x[k, q]


@njit(cache=True)
def _streaks(way, seen, white, reach):
    size = len(way)
    out = np.zeros((size, size), np.float32)
    for y in range(size):
        for x in range(size):
            if not seen[y, x]:
                continue
            total, many = white[y, x], 1.0
            for s in (-1.0, 1.0):
                px, py = x + 0.5, y + 0.5
                for k in range(reach):
                    ix, iy = int(px), int(py)
                    px += s * way[iy, ix, 0]
                    py += s * way[iy, ix, 1]
                    ix, iy = int(px), int(py)
                    if ix < 0 or iy < 0 or ix >= size or iy >= size or not seen[iy, ix]:
                        break
                    w = 1 - k / reach
                    total += w * white[iy, ix]
                    many += w
            out[y, x] = total / np.sqrt(many)
    return out


class Canvas:
    """Every texel's place on the animal: ``at`` in the model's axes, ``n``, ``comb`` and more."""

    def __init__(self, size, h, comb, open_, extra, uv=None):
        self.size = size
        uv = h.uv if uv is None else uv
        keep = np.isin(h.kind[h.t[:, 0]], [KINDS[k] for k in ("coat", "nose", "skin", "horn")])
        keep &= np.ptp(uv[h.t], axis=1).max(1) > 1e-6
        t = h.t[keep]
        n = h.n
        rows = np.c_[h.p, n, comb, open_, extra]
        out = np.zeros((size, size, rows.shape[1]), np.float32)
        seen = np.full((size, size), -9.0, np.float32)
        _spread(size, uv, t, rows.astype(float), out, seen, 0.5)
        self.seen = seen > -8
        self.at, self.n, self.comb = out[..., :3], unit(out[..., 3:6]), out[..., 6:9]
        self.open, self.extra = out[..., 9], out[..., 10:]
        # Which way the hair lies in the texture.
        a, b, c = h.p[t[:, 0]], h.p[t[:, 1]], h.p[t[:, 2]]
        e1, e2 = b - a, c - a
        d1, d2 = (uv[t[:, 1]] - uv[t[:, 0]]) * size, (uv[t[:, 2]] - uv[t[:, 0]]) * size
        way = np.zeros((len(h.p), 2))
        for k in range(3):
            g = comb[t[:, k]]
            aa, ab, bb = (e1 * e1).sum(1), (e1 * e2).sum(1), (e2 * e2).sum(1)
            ga, gb = (g * e1).sum(1), (g * e2).sum(1)
            det = np.maximum(aa * bb - ab * ab, 1e-20)
            p, q = (bb * ga - ab * gb) / det, (aa * gb - ab * ga) / det
            np.add.at(way, t[:, k], d1 * p[:, None] + d2 * q[:, None])
        flat = np.zeros((size, size, 2), np.float32)
        _spread(size, uv, t, way.astype(float), flat, np.full((size, size), -9.0, np.float32), 0.5)
        self.way = flat / np.maximum(np.linalg.norm(flat, axis=-1, keepdims=True), 1e-9)

    def streaks(self, reach, seed, grain=1):
        """Hairs: noise drawn out along the lie of the coat, some -1 to 1."""
        g = np.random.default_rng(seed)
        k = -(-self.size // grain)
        white = g.standard_normal((k, k)).astype(np.float32).repeat(grain, 0).repeat(grain, 1)
        s = _streaks(self.way, self.seen, white[: self.size, : self.size], reach)
        return s / max(s[self.seen].std(), 1e-6)

    def noise(self, scale, seed, octaves=3):
        """Clouds in the animal's own space: no seam shows where the texture has one."""
        out = np.zeros((self.size, self.size), np.float32)
        p = self.at[self.seen]
        for k in range(octaves):
            out[self.seen] += (noise(p, scale * 2**k, seed + k) / 2**k).astype(np.float32)
        return out / 1.6

    def picture(self, colour):
        """Linear light in, bytes of a picture out, its islands grown over their edges."""
        c = np.clip(colour, 0, 1)
        c = np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)
        return np.round(grown(c.astype(np.float32), self.seen, 12) * 255).astype(np.uint8)


def grown(c, seen, times):
    seen = seen.copy()
    c = c * seen[..., None] if c.ndim == 3 else c * seen
    for _ in range(times):
        total, many = np.zeros_like(c), np.zeros(seen.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            total += np.roll(c, (dy, dx), (0, 1))
            many += np.roll(seen, (dy, dx), (0, 1))
        new = ~seen & (many > 0)
        c[new] = (total[new].T / many[new]).T
        seen |= new
    mean = c[seen].mean(0)
    c[~seen] = mean
    return c


def mix(a, b, m):
    return a + (b - a) * np.clip(m, 0, 1)[..., None]


__all__ = ["Canvas", "mix", "rgb", "smooth"]

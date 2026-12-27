"""An animal's skin as the game takes it: points, the bones that carry them, the lie of the hair.

A model stands at rest with its feet on y = 0, its nose to -z and its right at +x. Corners that
share a place but not a place in the texture are points of their own here. ``weld`` says which are
one.
"""

import os
import struct
import sys

import numpy as np
import scipy.sparse as sp
from scipy.sparse.linalg import splu

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "fleet"), os.path.join(HERE, "..", "goods")]

from form import fbm, noise, smooth, unit  # noqa: E402
from kit import openness  # noqa: E402

# What a point is made of, in the order beast.gdshader reads it.
KINDS = {n: i for i, n in enumerate("coat eye nose mouth tooth horn skin".split())}


class Hide:
    def __init__(self, p, uv, t):
        self.p, self.uv, self.t = p, uv, t
        self.kind = np.zeros(len(p), int)
        self._weld()

    def _weld(self):
        _, first, self.weld = np.unique(
            np.round(self.p, 6), axis=0, return_index=True, return_inverse=True
        )
        self.weld, self.first = self.weld.ravel(), first
        t = self.weld[self.t]
        self.wt = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])]
        e = np.sort(self.wt[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2), axis=1)
        self.edges = np.unique(e, axis=0)
        m, (a, b) = len(first), self.edges.T
        one = np.ones(len(a))
        self.near = sp.csr_matrix((np.r_[one, one], (np.r_[a, b], np.r_[b, a])), (m, m))
        self.count = np.asarray(self.near.sum(1)).ravel()

    @property
    def n(self):
        """Smooth normals, the same on both sides of a seam."""
        p, t = self.p[self.first], self.wt
        c = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        n = np.zeros_like(p)
        for k in range(3):
            np.add.at(n, t[:, k], c)
        return unit(n)[self.weld]

    def even(self, x, times, keep=0.4):
        """A quantity evened out along the skin."""
        y = x[self.first]
        k = self.count.reshape((-1,) + (1,) * (y.ndim - 1))
        for _ in range(times):
            y = keep * y + (1 - keep) * (self.near @ y) / np.maximum(k, 1)
        return y[self.weld]

    def settle(self, one, zero):
        """1 where ``one`` holds, 0 where ``zero`` does, and as smooth as can be in between."""
        m = len(self.first)
        fixed, value = np.zeros(m, bool), np.zeros(m)
        fixed[self.weld[zero]] = True
        fixed[self.weld[one]] = True
        value[self.weld[one]] = 1
        p, (a, b) = self.p[self.first], self.edges.T
        w = 1 / np.maximum(np.linalg.norm(p[a] - p[b], axis=1), 1e-5)
        g = sp.csr_matrix((np.r_[w, w], (np.r_[a, b], np.r_[b, a])), (m, m))
        lap = sp.diags(np.asarray(g.sum(1)).ravel() + 1e-6) - g
        free = ~fixed
        x = value.copy()
        x[free] = splu(lap[free][:, free].tocsc()).solve(g[free][:, fixed] @ value[fixed])
        return np.clip(x, 0, 1)[self.weld]

    def apart(self, seeds, most):
        """How far along the skin each point is from the seeds, up to ``most`` metres."""
        from scipy.sparse.csgraph import dijkstra

        p, (a, b) = self.p[self.first], self.edges.T
        d = np.linalg.norm(p[a] - p[b], axis=1) + 1e-9
        g = sp.csr_matrix((np.r_[d, d], (np.r_[a, b], np.r_[b, a])), (len(p),) * 2)
        i = np.unique(self.weld[seeds])
        far = dijkstra(g, indices=i, min_only=True, limit=most)
        return np.minimum(far, most)[self.weld]

    def join(self, p, uv, t, kind, w):
        """Another part, stuck on: an eye, a tooth, a claw. ``w`` is a bone's number or weights."""
        k = len(self.p)
        self.p, self.uv = np.vstack([self.p, p]), np.vstack([self.uv, uv])
        self.t, self.kind = (
            np.vstack([self.t, t + k]),
            np.r_[self.kind, np.full(len(p), KINDS[kind])],
        )
        if np.isscalar(w):
            i, w = w, np.zeros((len(p), self.w.shape[1]))
            w[:, i] = 1
        self.w = np.vstack([self.w, w])
        self._weld()


def ball(at, r, way, rows=11, sides=20):
    """An eye: its uv is the place on the iris seen from in front, its middle at .5, .5."""
    a, b = np.meshgrid(np.linspace(0, np.pi, rows), np.linspace(0, 2 * np.pi, sides, False))
    n = np.stack([np.sin(a) * np.cos(b), np.sin(a) * np.sin(b), np.cos(a)], -1)
    n = n.transpose(1, 0, 2).reshape(-1, 3)
    t = []
    for i in range(rows - 1):
        for j in range(sides):
            q = [i * sides + j, i * sides + (j + 1) % sides]
            q += [q[0] + sides, q[1] + sides]
            t += [[q[0], q[1], q[2]], [q[1], q[3], q[2]]]
    t = np.array(t)
    c = np.cross(n[t[:, 1]] - n[t[:, 0]], n[t[:, 2]] - n[t[:, 0]])
    t = t[np.linalg.norm(c, axis=1) > 1e-9]
    out = np.einsum(
        "ij,ij->i", np.cross(n[t[:, 1]] - n[t[:, 0]], n[t[:, 2]] - n[t[:, 0]]), n[t[:, 0]]
    )
    t[out < 0] = t[out < 0][:, ::-1]
    f = unit(np.asarray(way, float))
    x = unit(np.cross([0, 1.0, 0], f))
    y = np.cross(f, x)
    turn = np.stack([x, y, f])
    uv = np.where(n[:, 2:] > 0, 0.5 + 0.5 * n[:, :2], 0.5 + 0.5 * unit(n[:, :2] + 1e-9))
    return at + (n @ turn) * r, uv, t


def cone(base, tip, r, bend, sides=7, rows=5, flat=1.0):
    """A claw or a tooth, bent towards ``bend`` on the way to its point."""
    base, tip, bend = (np.asarray(v, float) for v in (base, tip, bend))
    axis = unit(tip - base)
    x = unit(np.cross(axis, bend) + 1e-9)
    y = np.cross(axis, x)
    p, t = [], []
    for i in range(rows):
        s = i / (rows - 1)
        mid = base + (tip - base) * s + bend * (4 * s * (1 - s)) * 0.25
        w = r * (1 - s) ** 0.75
        for j in range(sides):
            a = 2 * np.pi * j / sides
            p.append(mid + (x * np.cos(a) * flat + y * np.sin(a)) * max(w, r * 0.04))
    for i in range(rows - 1):
        for j in range(sides):
            a, b = i * sides + j, i * sides + (j + 1) % sides
            t += [[a, b, a + sides], [b, b + sides, a + sides]]
    p, t = np.array(p), np.array(t)
    mid = p.mean(0)
    c = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    if np.einsum("ij,ij->i", c, p[t].mean(1) - mid).sum() < 0:
        t = t[:, ::-1]
    return p, np.full((len(p), 2), 0.5), t


def thinner(h, extra, faces, error, without=()):
    """Fewer triangles over the same skin. ``extra`` says where detail matters; what is ``without``
    is too small to be seen from where this level is drawn."""
    import ctypes as c

    from meshoptimizer._loader import lib

    one, whole = np.ctypeslib.ndpointer, c.c_size_t
    ints, floats = one(np.uint32), one(np.float32)
    f = lib.meshopt_simplifyWithAttributes
    f.restype = whole
    f.argtypes = [ints, ints, whole, floats, whole, whole, floats, whole, floats, whole, c.c_void_p]
    f.argtypes += [whole, c.c_float, c.c_uint, c.c_void_p]
    size = float((h.p.max(0) - h.p.min(0)).max())
    p = np.ascontiguousarray(h.p, np.float32)
    attr = np.ascontiguousarray(np.c_[h.n, extra], np.float32)
    weight = np.r_[np.full(3, 0.02), np.full(extra.shape[1], 0.05)].astype(np.float32)
    gone = np.isin(h.kind[h.t], [KINDS[k] for k in without]).all(1)
    t = h.t[~gone].astype(np.uint32).ravel()
    out = np.zeros(t.size, np.uint32)
    count = f(
        out,
        t,
        t.size,
        p,
        len(p),
        12,
        attr,
        attr.strides[0],
        weight,
        len(weight),
        None,
        int(faces) * 3,
        error / size,
        1 << 5 if without else 0,
        None,
    )
    return out[:count].reshape(-1, 3).astype(np.int64)


# Between the two bones on either side of a joint, one that turns half as far.
HALVES = dict(
    Elbow=("UpperArm", "LowerArm"),
    Wrist=("LowerArm", "Hand"),
    Knee=("Thigh", "Shin"),
    Hock=("Shin", "Foot"),
)


def halves(bones, w):
    """The bones with those in the joints, and what each carries. Skin that two bones share in equal
    parts falls into the joint when it folds right up; there the one between them carries it."""
    all_, w = [], w.copy()
    at, index = {b[0]: b[2] for b in bones}, {b[0]: i for i, b in enumerate(bones)}
    more = []
    for bone in bones:
        all_.append((bone, index[bone[0]]))
        if bone[0][:-1] != "Toe":
            continue
        side = bone[0][-1]
        for n, (a, b) in HALVES.items():
            a, b = a + side, b + side
            both = np.minimum(w[:, index[a]], w[:, index[b]])
            w[:, index[a]] -= both
            w[:, index[b]] -= both
            all_.append(((n + side, a, at[b]), len(bones) + len(more)))
            more.append(both * 2)
    w = np.c_[w, np.stack(more, 1)]
    return [b for b, _ in all_], w[:, [i for _, i in all_]]


def write(path, name, bones, h, comb, hair, bare, levels, rays=40, reach=0.12):
    """Every level of the model in one file; core/…/Animals/Hide.cs reads it.

    ``bones`` are (name, parent, place); ``hair`` is in metres, ``bare`` how much skin shows."""
    n = h.n
    bones, w = halves(bones, h.w)
    names = [b[0] for b in bones]
    open_ = openness(h.p[h.first], n[h.first], h.weld[h.t], h.p[h.first], reach, rays)[h.weld]
    best = np.argsort(-w, axis=1, kind="stable")[:, :4]
    each = np.take_along_axis(w, best, 1)
    each[each < 0.012] = 0
    each = np.round(each / each.sum(1, keepdims=True) * 255)
    each[:, 0] += 255 - each.sum(1)  # to the whole exactly
    with open(path, "wb") as f:
        f.write(b"HIDE" + struct.pack("<i", len(bones)))
        for bone, parent, at in bones:
            f.write(struct.pack("<B", len(bone)) + bone.encode())
            f.write(struct.pack("<h3f", names.index(parent) if parent else -1, *at))
        f.write(struct.pack("<i", len(levels)))
        for t in levels:
            used, back = np.unique(t, return_inverse=True)
            t = back.reshape(-1, 3)
            f.write(struct.pack("<2i", len(used), len(t)))
            f.write(h.p[used].astype("<f4").tobytes())
            f.write(n[used].astype("<f4").tobytes())
            f.write(comb[used].astype("<f4").tobytes())
            f.write(h.uv[used].astype("<f4").tobytes())
            for x in (np.clip(hair[used] / 0.1, 0, 1), open_[used], np.clip(bare[used], 0, 1)):
                f.write(np.round(x * 255).astype("u1").tobytes())
            f.write(h.kind[used].astype("u1").tobytes())
            f.write(best[used].astype("u1").tobytes())
            f.write(each[used].astype("u1").tobytes())
            f.write(t.astype("<u2").tobytes())
    print(f"{name}: {[len(t) for t in levels]} triangles, {os.path.getsize(path) / 1e6:.2f} MB")
    return open_


__all__ = ["KINDS", "Hide", "ball", "cone", "fbm", "noise", "smooth", "thinner", "unit", "write"]

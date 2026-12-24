"""Sculpts an animal from soft solids hung on bones, and writes it as skinned binary glTF.

An animal stands at rest facing -z with its feet on y = 0, x to its right. Everything is given once,
on the right: a bone whose name ends in R has its twin on the left. Which bones carry a point
follows from how near their flesh lies to it, so a joint folds instead of breaking.

The coat is painted in the game (animal.gdshader). COLOR_0 says how much of the dark, the points and
the white lie at a place, and how open it is; TEXCOORD_0 and TEXCOORD_1 carry the place itself in
the standing animal, which way the hair grows from there, and what it is made of.
"""

import json
import os
import struct
import sys
from itertools import product

import numpy as np
from skimage.measure import marching_cubes

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "fleet"), os.path.join(HERE, "..", "goods")]

from form import smooth, union, unit  # noqa: E402
from glb import Glb  # noqa: E402
from kit import openness, thin  # noqa: E402

# What a surface is, in the order animal.gdshader reads it.
STUFF = {n: i for i, n in enumerate("coat skin horn nose eye".split())}


def egg(c, r, rx=0.0, ry=0.0, rz=0.0):
    """An ellipsoid turned by degrees about its middle."""
    a, b, g = np.radians([rx, ry, rz])
    x = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    z = np.array([[np.cos(g), -np.sin(g), 0], [np.sin(g), np.cos(g), 0], [0, 0, 1]])
    m, c, r = y @ x @ z, np.array(c, float), np.array(r, float)

    def far(p):
        q = (p - c) @ m
        k = np.linalg.norm(q / r, axis=-1)
        g = np.linalg.norm(q / (r * r), axis=-1)
        return np.where(k < 0.3, (k - 1) * r.min(), k * (k - 1) / np.maximum(g, 1e-9))

    return far


def bar(a, b, ra, rb=None, flat=1.0):
    """A tapering limb, ``flat`` times as wide as it is deep."""
    a, b = np.array(a, float), np.array(b, float)
    rb, d = ra if rb is None else rb, b - a

    def far(p):
        t = np.clip((p - a) @ d / (d @ d), 0, 1)
        q = p - a - t[..., None] * d
        w = q[..., 0] / flat
        r = ra + (rb - ra) * t
        k = np.sqrt(w * w + q[..., 1] ** 2 + q[..., 2] ** 2)
        return (k - r) * min(1.0, flat)

    return far


def rope(points, radii, flat=1.0):
    """Bars end to end through the points."""
    legs = [
        bar(points[i], points[i + 1], radii[i], radii[i + 1], flat) for i in range(len(points) - 1)
    ]
    return lambda p: np.min([f(p) for f in legs], axis=0)


def less(a, b, k=0.0):
    """The first without the second."""
    return lambda p: -union(-a(p), b(p), k)


class Beast:
    def __init__(self, name, step, reach):
        self.name, self.step, self.reach = name, step, reach
        self.bones, self.flesh, self.eyes, self.holes = [], [], [], []

    def bone(self, name, parent, at):
        """A joint, turning what hangs on it about ``at``. Its twin is made with it."""
        if name.endswith("R"):
            up = parent[:-1] + "L" if parent.endswith("R") else parent
            self.bones.append((name, parent, np.array(at, float)))
            self.bones.append((name[:-1] + "L", up, np.array(at, float) * [-1, 1, 1]))
        else:
            self.bones.append((name, parent, np.array(at, float)))

    def add(self, bone, solid, blend, stuff="coat"):
        self.flesh.append((bone, solid, blend, stuff))

    def hole(self, solid, blend):
        self.holes.append((solid, blend))

    def eye(self, bone, at, r):
        self.eyes.append((bone, np.array(at, float), r))

    def far(self, p):
        """How far each point lies from the skin."""
        q = p * [1, 1, 1]
        q[..., 0] = np.abs(q[..., 0])
        d = None
        for _, solid, blend, _ in self.flesh:
            e = solid(q)
            d = e if d is None else union(d, e, blend)
        for solid, blend in self.holes:
            d = -union(-d, solid(q), blend)
        return d

    def mesh(self):
        """The skin at full detail: a coarse grid first finds where the field is worth a look."""
        s, n = self.step, 6
        low = np.array(self.low, float) - 3 * s
        size = np.ceil((np.array(self.high) - low + 3 * s) / (s * n)).astype(int)
        # Right half only, and a cell over the middle to join the two on.
        low[0] = -s
        size[0] = int(np.ceil((self.high[0] + 4 * s) / (s * n)))
        axes = [low[i] + s * n * np.arange(size[i] + 1) for i in range(3)]
        coarse = self.far(np.stack(np.meshgrid(*axes, indexing="ij"), -1).reshape(-1, 3))
        coarse = coarse.reshape([k + 1 for k in size])
        full = np.full([k * n + 1 for k in size], 1.0, np.float32)
        for i in range(n):
            for j in range(n):
                for k in range(n):
                    a, b, c = i / n, j / n, k / n
                    v = 0
                    for x, y, z in product((0, 1), repeat=3):
                        share = (a if x else 1 - a) * (b if y else 1 - b) * (c if z else 1 - c)
                        v = v + share * coarse[x : x + size[0], y : y + size[1], z : z + size[2]]
                    full[i:-1:n, j:-1:n, k:-1:n] = v
        near = np.argwhere(np.abs(full) < s * n * 1.1)
        for part in np.array_split(near, max(1, len(near) // 200000)):
            full[tuple(part.T)] = self.far(low + part * s)
        v, t, *_ = marching_cubes(full, 0.0, spacing=(s,) * 3)
        return v + low, t

    def normal(self, p):
        e, n = self.step * 0.7, np.zeros_like(p)
        for i in range(3):
            d = np.zeros(3)
            d[i] = e
            n[:, i] = self.far(p + d) - self.far(p - d)
        return unit(n)

    def carried(self, p, t, soft):
        """The four bones that carry each point and how much, and what it is made of."""
        names = [b[0] for b in self.bones]
        q = p * [1, 1, 1]
        q[:, 0] = np.abs(q[:, 0])
        d = np.full((len(p), len(names)), 1e3)
        kind, least = np.zeros(len(p), int), np.full(len(p), 1e3)
        for bone, solid, _, stuff in self.flesh:
            e = solid(q)
            closer = e < least
            least, kind = np.where(closer, e, least), np.where(closer, STUFF[stuff], kind)
            i = names.index(bone)
            if bone.endswith("R"):
                # The other side's flesh is as far as the mirror says.
                m = np.where(p[:, 0] >= 0, e, 1e3)
                d[:, i] = np.minimum(d[:, i], m)
                j = names.index(bone[:-1] + "L")
                d[:, j] = np.minimum(d[:, j], np.where(p[:, 0] < 0, e, 1e3))
            else:
                d[:, i] = np.minimum(d[:, i], e)
        w = np.exp(-(d - d.min(1, keepdims=True)) / soft)
        w /= w.sum(1, keepdims=True)
        # Even out along the skin.
        e = np.vstack([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
        count = np.bincount(e.ravel(), minlength=len(p))[:, None]
        for _ in range(14):
            s = np.zeros_like(w)
            np.add.at(s, e[:, 0], w[e[:, 1]])
            np.add.at(s, e[:, 1], w[e[:, 0]])
            w = 0.4 * w + 0.6 * s / np.maximum(count, 1)
        return w, kind

    def save(self, path, faces, error, paint, hair, soft):
        p, t = self.mesh()
        # Down to the triangles that say something, then the left half from the right.
        n = self.normal(p)
        p, n, _, _, t = thin(
            p, n, np.zeros((len(p), 2)), np.zeros(len(p), int), t, error, lean=0.09, faces=faces
        )
        p, n, t = self._closed(p, n, t)
        w, kind = self.carried(p, t, soft)
        for bone, at, r in self.eyes:
            for side in (1, -1):
                a, m, f = ball(at * [side, 1, 1], r)
                i = [b[0] for b in self.bones].index(bone)
                z = np.zeros((len(a), w.shape[1]))
                z[:, i] = 1
                t = np.vstack([t, f + len(p)])
                p, n, w = np.vstack([p, a]), np.vstack([n, m]), np.vstack([w, z])
                kind = np.r_[kind, np.full(len(a), STUFF["eye"])]
        open_ = openness(p, n, t, p, self.reach, 48)
        colour = np.c_[np.clip(paint(p, n, kind), 0, 1), open_]
        way = hair(p, n)
        _write(path, self, p, n, t, w, kind, colour, way)
        size = os.path.getsize(path) / 1e6
        print(f"{self.name}: {len(t)} triangles, {len(p)} points, {size:.2f} MB")

    def _closed(self, p, n, t):
        """Cut along the middle and mirrored, the two halves sharing the points there."""
        s = p[t][:, :, 0]
        keep = s.max(1) > 0
        t = t[keep]
        p = p.copy()
        low = p[:, 0] < self.step * 0.6
        rim = np.zeros(len(p), bool)
        e = np.sort(t[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2), axis=1)
        _, first, count = np.unique(
            e[:, 0] * len(p) + e[:, 1], return_index=True, return_counts=True
        )
        rim[e[first[count == 1]].ravel()] = True
        rim &= low
        p[rim, 0] = 0
        n = n.copy()
        n[rim, 0] = 0
        n = unit(n)
        used = np.unique(t)
        back = np.full(len(p), -1)
        back[used] = np.arange(len(used))
        p, n, rim, t = p[used], n[used], rim[used], back[t]
        other = np.where(rim, np.arange(len(p)), len(p) + np.cumsum(~rim) - 1)
        return (
            np.vstack([p, p[~rim] * [-1, 1, 1]]),
            np.vstack([n, n[~rim] * [-1, 1, 1]]),
            np.vstack([t, other[t][:, ::-1]]),
        )


def ball(at, r, rows=7, sides=12):
    a, b = np.meshgrid(np.linspace(0, np.pi, rows), np.linspace(0, 2 * np.pi, sides, False))
    n = np.stack([np.sin(a) * np.cos(b), np.cos(a), np.sin(a) * np.sin(b)], -1)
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
    out = (np.cross(n[t[:, 1]] - n[t[:, 0]], n[t[:, 2]] - n[t[:, 0]]) * n[t].mean(1)).sum(1) < 0
    t[out] = t[out][:, ::-1]
    return at + n * r, n, t


def _write(path, beast, p, n, t, w, kind, colour, way):
    names = [b[0] for b in beast.bones]
    best = np.argsort(-w, axis=1, kind="stable")[:, :4]
    each = np.take_along_axis(w, best, 1)
    each[each < 0.02] = 0
    each = np.round(each / each.sum(1, keepdims=True) * 255)
    # They have to come to the whole exactly.
    each[:, 0] += 255 - each.sum(1)
    g = Glb()
    uv, k = p[:, [2, 1]], np.c_[p[:, 0], kind + 0.98 * np.clip(way * 0.5 + 0.5, 0, 1)]
    g.mesh("Skin", dict(p=p, n=n, uv=uv, k=k, c=colour, t=t))
    attr = g.meshes[0]["primitives"][0]["attributes"]
    attr["JOINTS_0"] = g._put(best.astype(np.uint8), "VEC4", 5121, 34962)
    attr["WEIGHTS_0"] = g._put(each.astype(np.uint8), "VEC4", 5121, 34962, True)
    rest = np.tile(np.eye(4, dtype=np.float32), (len(names), 1, 1))
    for i, (_, _, at) in enumerate(beast.bones):
        rest[i, 3, :3] = -at
    bind = g._put(rest.reshape(-1, 16), "MAT4", 5126, 34962)
    del g.views[-1]["target"]
    first = len(g.nodes)
    for name, parent, at in beast.bones:
        up = beast.bones[names.index(parent)][2] if parent else np.zeros(3)
        g.nodes.append(dict(name=name, translation=[round(float(x), 5) for x in at - up]))
    for i, (_, parent, _) in enumerate(beast.bones):
        if parent:
            g.nodes[first + names.index(parent)].setdefault("children", []).append(first + i)
    g.nodes[0]["skin"] = 0
    roots = [0] + [first + i for i, b in enumerate(beast.bones) if not b[1]]
    g.save(path)
    _joined(
        path,
        dict(skins=[dict(inverseBindMatrices=bind, joints=[*range(first, first + len(names))])]),
        roots,
    )


def _joined(path, more, roots):
    """Adds the skin to a file that Glb wrote."""
    with open(path, "rb") as f:
        data = f.read()
    size = struct.unpack("<I", data[12:16])[0]
    doc = json.loads(data[20 : 20 + size])
    doc.update(more)
    doc["scenes"][0]["nodes"] = roots
    doc["asset"]["generator"] = "everest animals"
    head = json.dumps(doc, separators=(",", ":")).encode()
    head += b" " * (-len(head) % 4)
    rest = data[20 + size :]
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 20 + len(head) + len(rest)))
        f.write(struct.pack("<II", len(head), 0x4E4F534A) + head + rest)


__all__ = ["STUFF", "Beast", "bar", "egg", "less", "rope", "smooth"]

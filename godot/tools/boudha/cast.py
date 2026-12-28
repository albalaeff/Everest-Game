"""Makes the figures of buddhas.py into models and pictures for the game.

    pip install bpy numpy scipy scikit-image pillow fast_simplification xatlas
    python cast.py ../../boudha/figures            all of them, two minutes each
    python cast.py ../../boudha/figures shakya     one

Each figure becomes <name>.glb with four levels of detail. The two finest wear pictures of their
own: which way the true surface faces at every spot, how hidden, how raised and how painted it is
there, and the colours a painter gave it. The others keep the same in their corners.
"""

import json
import struct
import sys
import time
from pathlib import Path

import fast_simplification
import numpy as np
import xatlas
from buddhas import FIGURES, PAINT, colours
from PIL import Image
from scipy.ndimage import distance_transform_edt
from sculpt import Body

LEVELS = (38000, 9000, 2200, 420)
HIGH = 100.0  # the figures' own measure for one unit in the model


def whole(v, f, least=0.02):
    """Without the crumbs."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    n, label = connected_components(
        coo_matrix(
            (np.ones(len(f) * 2), (np.r_[f[:, 0], f[:, 1]], np.r_[f[:, 1], f[:, 2]])),
            (len(v), len(v)),
        ),
        False,
    )
    count = np.bincount(label[f[:, 0]], minlength=n)
    f = f[count[label[f[:, 0]]] > len(f) * least]
    used, back = np.unique(f, return_inverse=True)
    return v[used], back.reshape(-1, 3)


def coarse(v, f, counts):
    """As few triangles as asked for. Corners that fell together are made one after every step, or
    it stops halfway."""
    for n in counts:
        v, f = fast_simplification.simplify(np.float32(v), np.int32(f), target_count=n, agg=12.0)
        v, i = np.unique(np.round(v, 2), axis=0, return_inverse=True)
        f = i[f]
        f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]
    return np.float32(v), np.int32(f)


def ways(b, p, e):
    n = b.slope(p, e)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)


def wear(b, p, n):
    """How open a spot is, nought to one, and how far it stands out from what is round it: a half
    where it is flat, more on an edge, less in a groove."""
    hidden = np.zeros(len(p), np.float32)
    for h, w in ((0.5, 0.20), (1.3, 0.24), (3.0, 0.24), (6.5, 0.20), (13.0, 0.16)):
        hidden += w * np.clip((h - b.many(p + n * h, grow=h)) / h, 0, 1)
    raised = np.zeros(len(p), np.float32)
    for r, w in ((0.42, 1.5), (1.5, 1.0)):
        for k in np.float32([[1, 1, 1], [1, -1, -1], [-1, 1, -1], [-1, -1, 1]]) / 3**0.5:
            raised += (
                w
                * (
                    np.clip(b.many(p + k * r, grow=r), -r, r)
                    + np.clip(b.many(p - k * r, grow=r), -r, r)
                )
                / (8 * r)
            )
    return np.clip(1 - 1.15 * hidden, 0, 1), np.clip(0.5 + raised, 0, 1)


def flatten(v, f, n, size):
    """A map of the surface: which corner goes where on a square picture."""
    atlas = xatlas.Atlas()
    atlas.add_mesh(np.float32(v), np.uint32(f), np.float32(n))
    chart, pack = xatlas.ChartOptions(), xatlas.PackOptions()
    chart.max_cost, chart.max_iterations, chart.normal_seam_weight = 6.0, 2, 1.0
    pack.resolution, pack.padding, pack.bilinear = size, 5, True
    atlas.generate(chart, pack)
    old, tri, uv = atlas[0]
    print(
        "   ",
        atlas.chart_count,
        "pieces on",
        atlas.width,
        "x",
        atlas.height,
        round(100 * atlas.utilization),
        "%",
    )
    return old, tri, np.float32(uv * [atlas.width, atlas.height] / max(atlas.width, atlas.height))


def spots(uv, f, size):
    """Every dot of the picture that lies on a triangle: where it is, on which one and how far from
    its corners."""
    where, which, share = [], [], []
    t = uv[f] * size - 0.5
    lo = np.clip(np.floor(t.min(1)).astype(int), 0, size - 1)
    hi = np.clip(np.ceil(t.max(1)).astype(int), 0, size - 1)
    for i in range(len(f)):
        a, b, c = t[i]
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(area) < 1e-9:
            continue
        x, y = np.meshgrid(np.arange(lo[i, 0], hi[i, 0] + 1), np.arange(lo[i, 1], hi[i, 1] + 1))
        x, y = x.ravel(), y.ravel()
        v = ((x - a[0]) * (c[1] - a[1]) - (y - a[1]) * (c[0] - a[0])) / area
        w = ((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0])) / area
        m = (v >= -1e-3) & (w >= -1e-3) & (v + w <= 1.001)
        if m.any():
            where.append(y[m] * size + x[m])
            which.append(np.full(m.sum(), i))
            share.append(np.stack([1 - v[m] - w[m], v[m], w[m]], 1))
    where, which, share = np.concatenate(where), np.concatenate(which), np.concatenate(share)
    where, first = np.unique(where, return_index=True)
    return where, which[first], np.float32(share[first])


def picture(path, size, where, value, empty, quality):
    im = np.empty((size * size, 3), np.float32)
    im[:] = empty
    im[where] = value
    got = np.zeros(size * size, bool)
    got[where] = True
    at = distance_transform_edt(
        ~got.reshape(size, size), return_distances=False, return_indices=True
    )
    im = im.reshape(size, size, 3)[at[0], at[1]]
    Image.fromarray(np.uint8(np.clip(im, 0, 1) * 255 + 0.5)).save(
        path, quality=quality, subsampling=0, optimize=True
    )


def skin(path, size=512):
    """What the hand would feel: pores of the casting, file strokes and scratches, all of it
    repeating. Red and green are the slope, blue how deep."""
    from scipy.ndimage import gaussian_filter

    dice = np.random.default_rng(108)
    soft = lambda a, s: gaussian_filter(a, s, mode="wrap")
    even = lambda a: (a - a.mean()) / a.std()
    h = (
        0.10 * even(soft(dice.standard_normal((size, size)), 1.1))
        + 0.16 * even(soft(dice.standard_normal((size, size)), 5))
        + 0.22 * even(soft(dice.standard_normal((size, size)), 16))
    )
    lines = np.zeros((size, size))
    for _ in range(420):
        x, y = dice.uniform(0, size, 2)
        a = dice.choice([0.5, 2.2, 3.4]) + dice.normal(0, 0.30)
        long, bow, deep = dice.uniform(12, 130), dice.normal(0, 0.004), dice.uniform(0.25, 1.0) ** 2
        t = np.arange(0, long, 0.5)
        turn = a + bow * t
        px, py = x + np.cumsum(np.cos(turn)) * 0.5, y + np.cumsum(np.sin(turn)) * 0.5
        np.maximum.at(
            lines,
            (py.astype(int) % size, px.astype(int) % size),
            deep * np.sin(np.pi * t / long) ** 0.4,
        )
    pores = np.zeros((size, size))
    for _ in range(900):
        x, y = dice.integers(0, size, 2)
        pores[y, x] = dice.uniform(0.3, 1) ** 2
    pores = soft(pores, 1.3)
    h = h - 1.5 * soft(lines, 0.7) - 9 * pores
    gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
    k = 0.5 + 0.17 * even(h)
    Image.fromarray(
        np.uint8(np.clip(np.stack([0.5 + gx * 0.55, 0.5 + gy * 0.55, k], 2), 0, 1) * 255 + 0.5)
    ).save(path, quality=90, subsampling=0, optimize=True)


def cast(name, folder, fine=0.17, size=2048):
    t0 = time.time()
    say = lambda *a: print(f"  {time.time() - t0:5.0f} s", *a, flush=True)
    print(name)
    b = Body()
    FIGURES[name](b)
    v, f = whole(*b.mesh(fine))
    say(len(f), "triangles")
    # Nobody sees what it stands on.
    down = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    down = down[:, 1] / np.maximum(np.linalg.norm(down, axis=1), 1e-9)
    closed, f = f, f[~((down < -0.95) & (v[f].min(1)[:, 1] < v[:, 1].min() + fine * 1.5))]
    levels, q, t = [], np.float32(v), np.int32(f)
    for i, n in enumerate(LEVELS):
        if i == 2:
            # From here on with the bottom in it: a closed shape can be made as coarse as one likes.
            q, t = fast_simplification.simplify(
                np.float32(v), np.int32(closed), target_count=LEVELS[1], agg=8.0
            )
        # Each from the one before; the first one step by step, or the last thousands would not go.
        if i == 3:
            q, t = coarse(q, t, (1500, 1100, 800, 600, n))
        else:
            for m in (n * 6, n) if not i else (n,):
                q, t = fast_simplification.simplify(q, t, target_count=m, agg=6.0 + i)
        levels.append(
            (b.onto(q, steps=2, most=0.4) if i < 2 else np.float32(q), t.astype(np.int64))
        )
    say("levels", [len(t) for _, t in levels])
    glb = Model()
    for i, (q, t) in enumerate(levels):
        n = ways(b, q, (0.10, 0.30, 0.7, 1.6)[i])
        if i < 2:
            # The second one's pictures are half as large. Its triangles cut deeper into the shape.
            large, tail, steps, most = ((size, "", 1, 0.3), (size // 2, "_1", 3, 1.2))[i]
            old, t, uv = flatten(q, t, n, large)
            q, n = q[old], n[old]
            say("flattened")
            for picked, part in ((large, "normal"), (large // 2, "rest")):
                where, which, share = spots(uv, t, picked)
                p = np.float32(np.einsum("ij,ijk->ik", share, q[t[which]]))
                p = b.onto(p, steps=steps, most=most)
                m = ways(b, p, 0.05 * (i + 1))
                if part == "normal":
                    ways_there = folder / f"{name}{tail}_normal.jpg"
                    picture(ways_there, picked, where, m * 0.5 + 0.5, 0.5, 90)
                else:
                    open_, raised = wear(b, p, m)
                    tint, painted = colours(b, name, p)
                    picture(
                        folder / f"{name}{tail}_wear.jpg",
                        picked,
                        where,
                        np.stack([open_, raised, painted], 1),
                        0.5,
                        88,
                    )
                    picture(folder / f"{name}{tail}_paint.jpg", picked, where, tint, 0.5, 88)
                say(part, len(where), "dots")
            glb.mesh(f"{name}_{i}", q / HIGH, n, uv, None, t)
        else:
            open_, raised = wear(b, q, n)
            tint, painted = colours(b, name, q)
            glb.mesh(
                f"{name}_{i}", q / HIGH, n, np.stack([open_, raised], 1), np.c_[tint, painted], t
            )
    glb.save(folder / f"{name}.glb")
    say("done")


class Model:
    """Binary glTF: one node a level."""

    def __init__(self):
        self.blob, self.views, self.access, self.meshes = bytearray(), [], [], []

    def _put(self, data, kind, comp, target, norm=False, bounds=False):
        while len(self.blob) % 4:
            self.blob.append(0)
        self.views.append(
            dict(buffer=0, byteOffset=len(self.blob), byteLength=data.nbytes, target=target)
        )
        a = dict(bufferView=len(self.views) - 1, componentType=comp, count=len(data), type=kind)
        if norm:
            a["normalized"] = True
        if bounds:
            a.update(min=data.min(0).tolist(), max=data.max(0).tolist())
        self.blob.extend(data.tobytes())
        self.access.append(a)
        return len(self.access) - 1

    def mesh(self, name, p, n, uv, c, t):
        attr = dict(
            POSITION=self._put(np.float32(p), "VEC3", 5126, 34962, bounds=True),
            NORMAL=self._put(np.float32(n), "VEC3", 5126, 34962),
            TEXCOORD_0=self._put(np.float32(uv), "VEC2", 5126, 34962),
        )
        if c is not None:
            attr["COLOR_0"] = self._put(
                np.uint8(np.clip(c, 0, 1) * 255 + 0.5), "VEC4", 5121, 34962, True
            )
        wide = len(p) > 65535
        i = self._put(
            t.astype(np.uint32 if wide else np.uint16).reshape(-1, 1),
            "SCALAR",
            5125 if wide else 5123,
            34963,
        )
        self.meshes.append(dict(name=name, primitives=[dict(attributes=attr, indices=i)]))

    def save(self, path):
        self.blob.extend(b"\0" * (-len(self.blob) % 4))
        n = len(self.meshes)
        doc = dict(
            asset=dict(version="2.0", generator="everest boudha"),
            scene=0,
            scenes=[dict(nodes=list(range(n)))],
            nodes=[dict(name=m["name"], mesh=i) for i, m in enumerate(self.meshes)],
            meshes=self.meshes,
            accessors=self.access,
            bufferViews=self.views,
            buffers=[dict(byteLength=len(self.blob))],
        )
        head = json.dumps(doc, separators=(",", ":")).encode()
        head += b" " * (-len(head) % 4)
        with open(path, "wb") as out:
            out.write(struct.pack("<III", 0x46546C67, 2, 28 + len(head) + len(self.blob)))
            out.write(struct.pack("<II", len(head), 0x4E4F534A) + head)
            out.write(struct.pack("<II", len(self.blob), 0x004E4942) + self.blob)


if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    skin(out / "skin.jpg")
    for one in sys.argv[2:] or FIGURES:
        cast(one, out)
    assert set(PAINT) <= set(FIGURES)

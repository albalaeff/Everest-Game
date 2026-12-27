"""Shapes the stupa's parts are put together from: a soup of triangles by material, welded and
shaded at the end.

x runs east, y up and z south, in metres. Seen from outside, a face runs right and up.
"""

import json
import struct

import numpy as np
from scipy.ndimage import map_coordinates

# What a point of the "lime" material is made of (UV2's first number). boudha_lime.gdshader has the
# same.
WALL, DOME, PAVING, STONE, BRICK, PAINT, LIT = range(7)
WHITE = (0.93, 0.925, 0.89)
SOOT = (0.075, 0.06, 0.05)

# Bands of the gilt atlas: the top and the foot of each, down from the picture's top. paint.py has
# the same.
BANDS = {
    k: (a / 2048, b / 2048)
    for k, a, b in (
        ("sheet", 0, 512),
        # Its two rows by themselves.
        ("plates", 0, 256),
        ("others", 256, 512),
        ("bead", 512, 640),
        ("petal", 640, 768),
        ("lace", 768, 960),
        ("fringe", 960, 1216),
        ("wheel", 1216, 1728),
        ("plain", 1728, 1856),
        ("rope", 1856, 2048),
    )
}
# How many metres of a wall the whole width of the atlas covers, by band.
SPAN = dict(sheet=4.4, bead=5.6, petal=5.6, lace=5.6, fringe=5.05, wheel=1.0, plain=3.0, rope=4.0)
SPAN |= dict(plates=4.4, others=4.4)

_RNG = np.random.default_rng(7)
_FIELD = _RNG.standard_normal((3, 24, 24, 24))


def wobble(p, amp, size):
    """The same push for the same place, so walls that meet stay joined."""
    q = np.asarray(p, float).reshape(-1, 3).T / size
    return (
        np.stack([map_coordinates(f, q, order=1, mode="grid-wrap") for f in _FIELD], 1) * amp
    ).reshape(np.shape(p))


def hex_(c):
    return tuple(int(c[i : i + 2], 16) / 255 for i in (0, 2, 4)) if isinstance(c, str) else tuple(c)


class Part:
    """Triangles by material. ``crease`` is the angle, in degrees, over which two faces still shade
    as one."""

    def __init__(self, crease=38):
        self.soup, self.crease = {}, crease
        self.turn, self.shift = np.eye(3), np.zeros(3)

    def tris(self, mat, p, uv, c=WHITE, k=(0, 0)):
        """n x 3 corners, as they stand in p (n, 3, 3)."""
        p = np.asarray(p, float).reshape(-1, 3, 3)
        if not len(p):
            return
        full = lambda v, w: np.broadcast_to(np.asarray(v, float), (len(p), 3, w)).copy()
        self.soup.setdefault(mat, []).append(
            (
                p @ self.turn.T + self.shift,
                full(uv, 2),
                full(hex_(c) if isinstance(c, (str, tuple)) else c, 3),
                full(k, 2),
            )
        )

    def grid(self, mat, p, uv, c=WHITE, k=(0, 0), flip=False):
        """A sheet of quads: rows up, columns to the right."""
        p, uv = np.asarray(p, float), np.asarray(uv, float)
        h, w = p.shape[:2]

        def corners(a):
            q = np.stack([a[:-1, :-1], a[:-1, 1:], a[1:, 1:], a[1:, :-1]], 2).reshape(
                -1, 4, a.shape[-1]
            )
            order = [[0, 2, 1], [0, 3, 2]] if flip else [[0, 1, 2], [0, 2, 3]]
            return q[:, order].reshape(-1, 3, a.shape[-1])

        c = np.broadcast_to(
            np.asarray(hex_(c) if isinstance(c, (str, tuple)) else c, float), (h, w, 3)
        )
        k = np.broadcast_to(np.asarray(k, float), (h, w, 2))
        self.tris(mat, corners(p), corners(uv), corners(c), corners(k))

    def quad(self, mat, a, b, c_, d, c=WHITE, k=(0, 0), uv=None):
        a, b, c_, d = (np.asarray(v, float) for v in (a, b, c_, d))
        if uv is None:
            w, h = np.linalg.norm(b - a), np.linalg.norm(d - a)
            uv = [[(0, 0), (w, 0)], [(0, h), (w, h)]]
        self.grid(mat, [[a, b], [d, c_]], uv, c, k)

    def box(self, mat, at, size, c=WHITE, k=(0, 0), skip="", band=None, turn=0.0):
        """A box round ``at``. ``skip`` names faces left out: any of +x -x +y -y +z -z, run
        together."""
        at, s = np.asarray(at, float), np.asarray(size, float) / 2
        cos, sin = np.cos(turn), np.sin(turn)
        for name, n, r in (
            ("+x", (1, 0, 0), (0, 0, -1)),
            ("-x", (-1, 0, 0), (0, 0, 1)),
            ("+y", (0, 1, 0), (1, 0, 0)),
            ("-y", (0, -1, 0), (1, 0, 0)),
            ("+z", (0, 0, 1), (1, 0, 0)),
            ("-z", (0, 0, -1), (-1, 0, 0)),
        ):
            if name in skip:
                continue
            n, r = np.array(n, float), np.array(r, float)
            u = np.cross(n, r)
            hw, hh = abs(r @ s), abs(u @ s)
            q = [
                n * s - r * hw - u * hh,
                n * s + r * hw - u * hh,
                n * s + r * hw + u * hh,
                n * s - r * hw + u * hh,
            ]
            q = [at + (v[0] * cos + v[2] * sin, v[1], -v[0] * sin + v[2] * cos) for v in q]
            uv = None if band is None else gilt_uv(band, [[0, 2 * hw]] * 2, [[0, 0], [1, 1]])
            self.quad(mat, *q, c=c, k=k, uv=uv)

    def strip(self, mat, low, high, want, c=WHITE, k=(0, 0)):
        """Quads between two lines of as many points, turned to look along ``want``. Lies in one
        plane."""
        low, high, want = np.asarray(low, float), np.asarray(high, float), np.asarray(want, float)
        right = np.cross((0, 1, 0), want) if abs(want[1]) < 0.9 else np.array([1.0, 0, 0])
        right = right / np.linalg.norm(right)
        up = np.cross(want, right)
        t = []
        for i in range(len(low) - 1):
            t += [(low[i], low[i + 1], high[i + 1]), (low[i], high[i + 1], high[i])]
        t = np.array(t)
        away = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]) @ want < 0
        t[away] = t[away][:, [0, 2, 1]]
        self.tris(mat, t, np.stack([t @ right, t @ up], 2), c, k)

    def arch(
        self,
        mat,
        x,
        y,
        z,
        half,
        foot,
        spring,
        top,
        deep,
        n=4,
        c=WHITE,
        k=(0, 0),
        dark=None,
        back=True,
        seg=1,
        bend=(0.8, 1.15),
        behind=None,
    ):
        """A wall in the plane z, from x[0] to x[1] and y[0] to y[1], with a pointed opening of half
        the width given: ``bend`` (1, 1) makes it round. ``dark`` is the colour of its sides,
        ``behind`` that of its back, and then the inside is plain whatever the wall's face is. Gives
        the opening's edge."""
        mid = (x[0] + x[1]) / 2
        t = np.linspace(0, 1, n + 1)
        # Two arcs that meet in a point.
        side = np.stack(
            [
                half * np.cos(t * np.pi / 2) ** bend[0],
                spring + (top - spring) * np.sin(t * np.pi / 2) ** bend[1],
            ],
            1,
        )
        left = [(-half, foot), *[(-q[0], q[1]) for q in side]]
        whole = np.array([*left, *[(-q[0], q[1]) for q in left[-2::-1]]])
        ring = np.c_[whole[:, 0] + mid, whole[:, 1], np.full(len(whole), z)]
        outer = ring.copy()
        w = (x[1] - x[0]) / 2
        for i, (a, b) in enumerate(whole):
            if b <= spring + 1e-6:
                outer[i, 0] = mid + np.sign(a) * w
            else:
                f = min(1, abs(np.arctan2(a, max(b - spring, 1e-6))) / (np.pi / 2))
                corner = np.arctan2(w, y[1] - spring) / (np.pi / 2)
                if f > corner:
                    outer[i, :2] = (
                        mid + np.sign(a) * w,
                        spring + (y[1] - spring) * (1 - f) / (1 - corner),
                    )
                else:
                    outer[i, :2] = mid + np.sign(a) * w * f / corner, y[1]
        self.strip(mat, ring, outer, (0, 0, 1), c, k)
        # The two top corners the fan passes over.
        for s in (1, -1):
            row = [q for q in outer if np.sign(q[0] - mid) == s]
            up = [q for q in row if q[1] < y[1] - 1e-6]
            flat = [q for q in row if q[1] >= y[1] - 1e-6]
            if up and flat:
                a = max(up, key=lambda q: q[1])
                b = max(flat, key=lambda q: abs(q[0] - mid))
                self.strip(mat, [a, b], [(mid + s * w, y[1], z)] * 2, (0, 0, 1), c, k)
        if foot > y[0]:
            low, high = (
                [(q, v, z) for q in (x[0], mid - half, mid + half, x[1])] for v in (y[0], foot)
            )
            self.strip(mat, low, high, (0, 0, 1), c, k)
        if behind is not None:
            k = (k[0], 0)
        inner = ring - (0, 0, deep)
        d = c if dark is None else dark
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(ring, axis=0), axis=1))]
        rows = np.linspace(0, 1, seg + 1)[:, None, None]
        self.grid(
            mat,
            ring[None] * (1 - rows) + inner[None] * rows,
            np.stack(
                [np.repeat(run[None], seg + 1, 0), np.repeat(rows[:, 0] * deep, len(run), 1)], 2
            ),
            d,
            k,
            flip=True,
        )
        self.quad(mat, ring[0], ring[-1], inner[-1], inner[0], d, k)
        if back:
            self.strip(
                mat,
                inner[: len(inner) // 2 + 1],
                inner[::-1][: len(inner) // 2 + 1],
                (0, 0, 1),
                d if behind is None else behind,
                k,
            )
        return ring

    def tube(self, mat, points, r, sides=6, c=WHITE, k=(0, 0), band="plain"):
        q = np.asarray(points, float)
        r = np.broadcast_to(np.asarray(r, float), len(q))
        d = np.gradient(q, axis=0)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        # A line that climbs only here and there would twist where it does: lay it by an axis it
        # keeps clear of.
        steep = np.abs(d) > 0.98
        across = (
            1 if steep[:, 1].all() or not steep[:, 1].any() else int(np.argmin(np.abs(d).max(0)))
        )
        side = np.cross(d, np.eye(3)[across])
        side = np.where(np.linalg.norm(side, axis=1, keepdims=True) < 1e-3, (1.0, 0, 0), side)
        side /= np.linalg.norm(side, axis=1, keepdims=True)
        up = np.cross(side, d)
        a = np.linspace(0, 2 * np.pi, sides + 1)
        p = q[:, None] + r[:, None, None] * (
            np.cos(a)[None, :, None] * side[:, None] + np.sin(a)[None, :, None] * up[:, None]
        )
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        u, v = np.repeat(run[:, None], sides + 1, 1), np.repeat((a / (2 * np.pi))[None], len(q), 0)
        uv = (
            gilt_uv(band, u, 0.2 + 0.6 * np.abs(v * 2 - 1))
            if mat.startswith("gilt")
            else np.stack([u, v * r.max() * 6.28], 2)
        )
        self.grid(mat, p, uv, c, k, flip=True)

    def solid(self, mat, field, low, high, cell, tris, paint, k=(0, 0), uv=0.0):
        """A shape given as a distance field, cut into triangles and thinned out to about as many as
        asked for."""
        import bmesh  # noqa: F401
        import bpy
        from skimage.measure import marching_cubes

        low, high = np.asarray(low, float), np.asarray(high, float)
        axes = [np.arange(a, b + cell, cell) for a, b in zip(low, high, strict=True)]
        g = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
        v, f, _, _ = marching_cubes(field(g), 0, spacing=(cell,) * 3)
        v += low
        me = bpy.data.meshes.new("s")
        me.from_pydata(v.tolist(), [], f.tolist())
        ob = bpy.data.objects.new("s", me)
        bpy.context.scene.collection.objects.link(ob)
        mod = ob.modifiers.new("d", "DECIMATE")
        mod.ratio = min(1, tris / len(f))
        got = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        got.calc_loop_triangles()
        p = np.array([q.co[:] for q in got.vertices])[
            np.array([q.vertices[:] for q in got.loop_triangles])
        ]
        bpy.data.objects.remove(ob)
        n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        mid = p.mean(1)
        e = cell * 0.7
        inside = field(
            mid + n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9) * e
        ) < field(mid)
        p[inside] = p[inside][:, [0, 2, 1]]
        c = paint(p.reshape(-1, 3)).reshape(-1, 3, 3)
        self.tris(mat, p, p[..., :2] if not uv else np.full((*p.shape[:2], 2), uv), c, k)

    def lathe(
        self,
        mat,
        profile,
        sides,
        c=WHITE,
        k=(0, 0),
        at=(0, 0, 0),
        band=None,
        turns=1,
        squash=(1, 1),
        start=0.0,
        sweep=1.0,
    ):
        """A profile of (radius, height), from its foot up, turned about the upright. A point can
        carry a colour."""
        prof = np.array([q[:2] for q in profile], float)
        tint = None
        if len(profile[0]) > 2:
            tint = np.array([hex_(q[2]) for q in profile])[:, None]
        a = start + np.linspace(0, 2 * np.pi * sweep, sides + 1)
        run = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(prof, axis=0).T))])
        p = np.stack(
            [
                prof[:, :1] * np.sin(a) * squash[0],
                np.repeat(prof[:, 1:], sides + 1, 1),
                prof[:, :1] * np.cos(a) * squash[1],
            ],
            2,
        ) + np.asarray(at, float)
        wide = prof[:, 0].max()
        if band:
            u = np.repeat((a - start)[None] / (2 * np.pi) * turns, len(prof), 0)
            top, foot = BANDS[band]
            v = foot + (top - foot) * run / run[-1]
            uv = np.stack([u, np.repeat(v[:, None], sides + 1, 1)], 2)
        else:
            uv = np.stack(
                [np.repeat((a * wide)[None], len(prof), 0), np.repeat(run[:, None], sides + 1, 1)],
                2,
            )
        c = WHITE if c is None else c
        self.grid(
            mat, p, uv, np.broadcast_to(tint, (*p.shape[:2], 3)) if tint is not None else c, k
        )

    def course(
        self,
        mat,
        path,
        profile,
        c=WHITE,
        k=(0, 0),
        closed=True,
        long=1.2,
        band=None,
        tall=None,
        rough=0.0,
        span=None,
        first=0,
    ):
        """A moulding round an axis-parallel outline. The path runs with its outside on the right
        hand looking up: counterclockwise seen from above. The profile is (outwards, height) from
        its foot up."""
        path = np.asarray(path, float)
        n = len(path)
        edges = [(path[i], path[(i + 1) % n]) for i in range(n if closed else n - 1)]
        out = [np.array([-(b - a)[1], (b - a)[0]]) / np.linalg.norm(b - a) for a, b in edges]
        prof = np.array([q[:2] for q in profile], float)
        run = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(prof, axis=0).T))])
        s = 0.0
        for i, (a, b) in enumerate(edges):
            before = out[i - 1] if closed or i else out[i]
            after = out[(i + 1) % len(edges)] if closed or i + 1 < len(edges) else out[i]

            def mitre(q, other, me=out[i]):
                both = me + other if abs(me @ other) < 0.99 else me
                return np.stack(
                    [np.array([q[0] + both[0] * o, y, q[1] + both[1] * o]) for o, y in prof]
                )

            lo, hi = mitre(a, before), mitre(b, after)
            length = np.linalg.norm(b - a)
            nu = max(1, int(np.ceil(length / long)))
            t = np.linspace(0, 1, nu + 1)
            p = lo[:, None] * (1 - t[None, :, None]) + hi[:, None] * t[None, :, None]
            if rough:
                p = p + wobble(p, rough, 1.7)
            if band:
                top, foot = BANDS[band]
                u = s + t * length
                if span:
                    # A whole number of motifs on each side, so they meet at the corners.
                    count = max(1, round(length / span * _MOTIFS[band]))
                    u = (t * count + first + 3 * i) / _MOTIFS[band] * SPAN[band]
                uv = np.stack(
                    [
                        np.repeat(u[None] / SPAN[band], len(prof), 0),
                        np.repeat((foot + (top - foot) * run / run[-1])[:, None], nu + 1, 1),
                    ],
                    2,
                )
            else:
                uv = np.stack(
                    [
                        np.repeat((s + t * length)[None], len(prof), 0),
                        np.repeat(run[:, None], nu + 1, 1),
                    ],
                    2,
                )
            tone = c
            if len(profile[0]) > 2:
                tone = np.repeat(np.array([hex_(q[2]) for q in profile])[:, None], nu + 1, 1)
            self.grid(mat, p, uv, tone, k)
            s += length

    def put(self, other, at=(0, 0, 0), turn=0.0, size=1.0, tint=None):
        """A copy of another part, turned about the upright."""
        r = spin(turn) * size
        for mat, bits in other.soup.items():
            for p, uv, c, k in bits:
                self.tris(
                    mat,
                    p @ r.T + np.asarray(at, float),
                    uv,
                    c if tint is None else c * np.asarray(tint),
                    k,
                )

    def count(self):
        return sum(len(p) for bits in self.soup.values() for p, *_ in bits)

    def surfaces(self):
        """By material: welded, with normals smoothed over soft edges."""
        done = {}
        for mat, bits in self.soup.items():
            p, uv, c, k = (np.concatenate([b[i] for b in bits]) for i in range(4))
            face = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
            area = np.linalg.norm(face, axis=1)
            keep = area > 1e-9
            p, uv, c, k, face, area = p[keep], uv[keep], c[keep], k[keep], face[keep], area[keep]
            unit = face / area[:, None]
            flat = p.reshape(-1, 3)
            _, weld = np.unique(np.round(flat / 2e-4).astype(np.int64), axis=0, return_inverse=True)
            normal = _shade(
                weld.ravel(),
                np.repeat(unit, 3, 0),
                np.repeat(face, 3, 0),
                np.cos(np.radians(self.crease)),
            )
            row = np.concatenate(
                [
                    np.round(flat / 2e-4),
                    np.round(normal * 200),
                    np.round(uv.reshape(-1, 2) * 4096),
                    np.round(c.reshape(-1, 3) * 255),
                    np.round(k.reshape(-1, 2) * 100),
                ],
                1,
            )
            _, first, index = np.unique(row, axis=0, return_index=True, return_inverse=True)
            done[mat] = dict(
                p=flat[first],
                n=normal[first],
                uv=uv.reshape(-1, 2)[first],
                c=c.reshape(-1, 3)[first],
                k=k.reshape(-1, 2)[first],
                t=index.reshape(-1, 3),
            )
        return done


_MOTIFS = dict(sheet=8, bead=32, petal=28, lace=40, fringe=24, wheel=1, plain=1, rope=48)
_MOTIFS |= dict(plates=8, others=8)


def _shade(weld, unit, face, close):
    order = np.argsort(weld, kind="stable")
    w = weld[order]
    start = np.flatnonzero(np.r_[True, w[1:] != w[:-1]])
    size = np.diff(np.r_[start, len(w)])
    out = np.empty_like(unit)
    for n in np.unique(size):
        at = start[size == n][:, None] + np.arange(n)
        for part in np.array_split(at, max(1, len(at) * n * n // 2_000_000)):
            i = order[part]
            u, f = unit[i], face[i]
            near = np.einsum("gax,gbx->gab", u, u) > close
            s = np.einsum("gab,gbx->gax", near.astype(float), f)
            out[i] = s / np.maximum(np.linalg.norm(s, axis=2, keepdims=True), 1e-12)
    return out


def spin(a):
    c, s = np.cos(a), np.sin(a)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def gilt_uv(band, u, v):
    """u in metres along, v from 0 at the foot of the band to 1 at its top."""
    top, foot = BANDS[band]
    return np.stack(
        [np.asarray(u, float) / SPAN[band], foot + (top - foot) * np.asarray(v, float)], 2
    )


def soft(profile, r=0.03):
    """Rounds the corners of a profile a little, as brushed lime does."""
    q = [np.array(p[:2], float) for p in profile]
    out = [q[0]]
    for a, b, c in zip(q, q[1:], q[2:], strict=False):
        d, e = a - b, c - b
        m, n = np.linalg.norm(d), np.linalg.norm(e)
        cut = min(r, m * 0.45, n * 0.45)
        out += [b + d / m * cut, b + e / n * cut]
    return [tuple(p) for p in [*out, q[-1]]]


class Glb:
    """Binary glTF: one node a part, one surface a material. COLOR_0 is an sRGB colour with how open
    the point lies in its alpha, TEXCOORD_1 what it is made of and a number of its own."""

    def __init__(self):
        self.blob, self.views, self.access, self.meshes, self.nodes, self.mats = (
            bytearray(),
            [],
            [],
            [],
            [],
            [],
        )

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

    def mesh(self, name, surfaces):
        f, prims = np.float32, []
        for mat, m in surfaces.items():
            if mat not in self.mats:
                self.mats.append(mat)
            c = np.round(np.clip(np.c_[m["c"], m["o"]], 0, 1) * 255).astype(np.uint8)
            attr = dict(
                POSITION=self._put(m["p"].astype(f), "VEC3", 5126, 34962, bounds=True),
                NORMAL=self._put(m["n"].astype(f), "VEC3", 5126, 34962),
                TEXCOORD_0=self._put(m["uv"].astype(f), "VEC2", 5126, 34962),
                TEXCOORD_1=self._put(m["k"].astype(f), "VEC2", 5126, 34962),
                COLOR_0=self._put(c, "VEC4", 5121, 34962, True),
            )
            wide = len(m["p"]) > 65535
            index = m["t"].astype(np.uint32 if wide else np.uint16).reshape(-1, 1)
            i = self._put(index, "SCALAR", 5125 if wide else 5123, 34963)
            prims.append(dict(attributes=attr, indices=i, material=self.mats.index(mat)))
        self.meshes.append(dict(name=name, primitives=prims))
        self.nodes.append(dict(name=name, mesh=len(self.meshes) - 1))

    def take(self, other, name):
        """A part as another file has it, byte for byte."""
        doc, blob = other
        prims = []
        for old in next(m for m in doc["meshes"] if m["name"] == name)["primitives"]:
            mat = doc["materials"][old["material"]]["name"]
            if mat not in self.mats:
                self.mats.append(mat)

            def copy(i):
                a = doc["accessors"][i]
                view = doc["bufferViews"][a["bufferView"]]
                self.blob.extend(b"\0" * (-len(self.blob) % 4))
                self.views.append({**view, "byteOffset": len(self.blob)})
                self.blob.extend(blob[view["byteOffset"] :][: view["byteLength"]])
                self.access.append({**a, "bufferView": len(self.views) - 1})
                return len(self.access) - 1

            attr = {k: copy(i) for k, i in old["attributes"].items()}
            prims.append(
                dict(attributes=attr, indices=copy(old["indices"]), material=self.mats.index(mat))
            )
        self.meshes.append(dict(name=name, primitives=prims))
        self.nodes.append(dict(name=name, mesh=len(self.meshes) - 1))

    def save(self, path):
        doc = dict(
            asset=dict(version="2.0", generator="everest boudha"),
            scene=0,
            scenes=[dict(nodes=list(range(len(self.nodes))))],
            nodes=self.nodes,
            meshes=self.meshes,
            materials=[dict(name=m) for m in self.mats],
            accessors=self.access,
            bufferViews=self.views,
            buffers=[dict(byteLength=len(self.blob) + -len(self.blob) % 4)],
        )
        head = json.dumps(doc, separators=(",", ":")).encode()
        head += b" " * (-len(head) % 4)
        blob = self.blob + b"\0" * (-len(self.blob) % 4)
        with open(path, "wb") as out:
            out.write(struct.pack("<III", 0x46546C67, 2, 28 + len(head) + len(blob)))
            out.write(struct.pack("<II", len(head), 0x4E4F534A) + head)
            out.write(struct.pack("<II", len(blob), 0x004E4942) + blob)


def glb(path):
    """What a file holds: its description and its bytes."""
    with open(path, "rb") as f:
        data = f.read()
    n = struct.unpack("<I", data[12:16])[0]
    return json.loads(data[20 : 20 + n]), data[28 + n :]


def openness(p, n, index, occluders, reach, rays):
    """How much of the sky over each point is left open by what stands within ``reach`` metres."""
    import bpy  # noqa: F401 - brings mathutils along
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    corners = np.concatenate([np.asarray(t, float).reshape(-1, 3) for t in occluders])
    tree = BVHTree.FromPolygons(corners.tolist(), np.arange(len(corners)).reshape(-1, 3).tolist())
    i = np.arange(rays) + 0.5
    r, a = np.sqrt(i / rays), i * 2.39996
    disc = np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / rays)], 1)
    side = np.cross(n, np.where(np.abs(n[:, :1]) < 0.9, [[1.0, 0, 0]], [[0, 1.0, 0]]))
    side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
    up = np.cross(n, side)
    ways = (
        disc[None, :, :1] * side[:, None]
        + disc[None, :, 1:2] * up[:, None]
        + disc[None, :, 2:] * n[:, None]
    )
    # A corner looks out from a little way in on its own faces, not from inside the wall it touches.
    middle, times = np.zeros_like(p), np.zeros(len(p))
    np.add.at(middle, index.ravel(), np.repeat(p[index].mean(1), 3, 0))
    np.add.at(times, index.ravel(), 1)
    inward = middle / np.maximum(times, 1)[:, None] - p
    inward -= n * np.einsum("ij,ij->i", inward, n)[:, None]
    long = np.maximum(np.linalg.norm(inward, axis=1, keepdims=True), 1e-9)
    start = p + inward / long * np.minimum(long * 0.15, 0.02 * reach) + n * (0.002 + reach * 0.001)
    out = np.empty(len(p))
    cast = tree.ray_cast
    for j in range(len(p)):
        o, s = Vector(start[j]), 0.0
        for w in ways[j].tolist():
            hit = cast(o, w, reach)
            if hit[3] is not None:
                s += 1 - (hit[3] / reach) ** 1.5
        out[j] = 1 - s / rays
    return np.clip(out, 0, 1)

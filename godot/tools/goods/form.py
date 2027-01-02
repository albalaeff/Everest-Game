"""Shapes for the shop goods: turned, swept, folded and sculpted surfaces in metres.

x runs right, y up and z towards the shopper. A good stands on y = 0. Every surface keeps its
colour, how open it lies (baked at the end), what it is made of and how its print or pattern runs.
"""

import numpy as np
from scipy.ndimage import gaussian_filter
from skimage.measure import marching_cubes

# What a surface is made of, in the order shop_goods.gdshader reads it.
STUFF = {
    n: i
    for i, n in enumerate(
        "plastic paper film enamel steel brass cloth nylon leather rubber glaze wood food grain"
        " liquid screen knit jute meat chrome foil".split()
    )
}
# The printed families, in the order paint-shop-goods.mjs, then paint-shop-walls.mjs, lay them out.
PRINT = {
    n: i
    for i, n in enumerate(
        "noodles biscuit carton jar bottle medicine cover spine map screen handset cloth sachet"
        " dial gear sack soap price coffee tin"
        " poster board thangka tv tee tile paint shoebox parcel parcel_back".split()
    )
}


def rgb(c):
    if isinstance(c, str):
        return np.array([int(c[i : i + 2], 16) / 255 for i in (0, 2, 4)])
    return np.asarray(c, float)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def _hash(i):
    n = (i[..., 0] * 374761393 + i[..., 1] * 668265263 + i[..., 2] * 2147483647) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFFFF) / 0xFFFFFF


def noise(p, scale=1.0, seed=0):
    """Smooth value noise in -1..1."""
    p = np.asarray(p, float) * scale + seed * 17.13 + 100.0
    i = np.floor(p).astype(np.int64)
    f = p - i
    f = f * f * (3 - 2 * f)
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = np.abs(1 - dx - f[..., 0]) * np.abs(1 - dy - f[..., 1])
                out = out + w * np.abs(1 - dz - f[..., 2]) * _hash(i + np.array([dx, dy, dz]))
    return out * 2 - 1


def fbm(p, scale=1.0, seed=0, octaves=3):
    return sum(noise(p, scale * 2**k, seed + k) / 2**k for k in range(octaves)) / 1.6


def smooth(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def curve(points, n):
    """A Catmull-Rom line through the points, evenly sampled."""
    p = np.asarray(points, float)
    q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for k in range(len(p) - 1):
        a, b, c, d = q[k : k + 4]
        t = np.linspace(0, 1, 24, endpoint=False)[:, None]
        out.append(
            0.5
            * (
                2 * b
                + (c - a) * t
                + (2 * a - 5 * b + 4 * c - d) * t**2
                + (3 * b - a - 3 * c + d) * t**3
            )
        )
    line = np.vstack([*out, p[-1:]])
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    at = np.linspace(0, run[-1], n)
    return np.stack([np.interp(at, run, line[:, i]) for i in range(p.shape[1])], 1)


def soften(profile, times=1):
    """Cut the corners of a profile, keeping its ends."""
    p = np.asarray(profile, float)
    for _ in range(times):
        q = [p[0]]
        for a, b in zip(p[:-1], p[1:], strict=True):
            q += [a * 0.75 + b * 0.25, a * 0.25 + b * 0.75]
        p = np.array([*q, p[-1]])
        keep = np.r_[True, np.linalg.norm(np.diff(p, axis=0), axis=1) > 1e-6]
        p = p[keep]
    return p


def turn(rx=0, ry=0, rz=0):
    """Rotation in degrees, z first, then x, then y."""
    a, b, c = np.radians([rx, ry, rz])
    x = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    y = np.array([[np.cos(b), 0, np.sin(b)], [0, 1, 0], [-np.sin(b), 0, np.cos(b)]])
    z = np.array([[np.cos(c), -np.sin(c), 0], [np.sin(c), np.cos(c), 0], [0, 0, 1]])
    return y @ x @ z


def round_sides(sides):
    """Resample curved silhouettes, keeping matching lathes and end caps in step."""
    return sides + 4 * max(1, round(sides / 10))


class Good:
    """One thing on sale: a list of surfaces, opaque or of glass."""

    # The original library supplies base resolutions. New designs can specify final counts.
    refine = True

    def __init__(self, name, hangs=False, reach=0.12):
        self.name, self.hangs, self.reach = name, hangs, reach
        self.parts = []
        self._at, self._turn = np.zeros(3), np.eye(3)

    def at(self, x=0.0, y=0.0, z=0.0, rx=0, ry=0, rz=0):
        """Where the next surfaces go."""
        self._at, self._turn = np.array([x, y, z], float), turn(rx, ry, rz)
        return self

    def add(self, p, n, uv, tris, colour, stuff, print_=None, dye=False, glass=False, value=0.0):
        """Keep a surface. A colour may be a function of (points, normals, uv)."""
        p, n, uv = np.asarray(p, float), unit(np.asarray(n, float)), np.asarray(uv, float)
        c = colour(p, n, uv) if callable(colour) else rgb(colour)
        c = np.clip(np.broadcast_to(c, (len(p), 3)), 0, 1)
        kind = STUFF[stuff] + (0.5 if dye else 0)
        # A print's family, or a small number of the material's own.
        extra = PRINT[print_] + 1 if print_ else -value
        self.parts.append(
            dict(
                p=p @ self._turn.T + self._at,
                n=n @ self._turn.T,
                uv=uv,
                c=c,
                k=np.tile([kind, extra], (len(p), 1)),
                t=np.asarray(tris, np.int64).reshape(-1, 3),
                glass=glass,
            )
        )
        return self

    # Surfaces -------------------------------------------------------------------------------

    def grid(
        self,
        p,
        colour,
        stuff,
        uv=None,
        wrap=False,
        flip=False,
        both=False,
        crease=None,
        wrap_rows=False,
        **kw,
    ):
        """A surface given as rows of points, lit on the side that columns x rows point to."""
        p = np.asarray(p, float)
        rows, cols = p.shape[:2]
        if uv is None:
            du = np.linalg.norm(np.diff(p, axis=1), axis=2).max(axis=0)
            dv = np.linalg.norm(np.diff(p, axis=0), axis=2).max(axis=1)
            u, v = np.r_[0, np.cumsum(du)], np.r_[0, np.cumsum(dv)]
            uv = np.stack(np.meshgrid(u, v), 2)
        gu = np.gradient(p, axis=1)
        if wrap:
            gu[:, 0] = gu[:, -1] = p[:, 1] - p[:, -2]
        gv = np.gradient(p, axis=0)
        if wrap_rows:
            # A closed section keeps two UV edges but shares the tangent across the seam.
            np.testing.assert_allclose(p[0], p[-1], atol=1e-10)
            gv[0] = gv[-1] = p[1] - p[-2]
        n = np.cross(gu, gv)
        if wrap_rows:
            np.testing.assert_allclose(unit(n[0]), unit(n[-1]), atol=1e-8)
        weak = np.linalg.norm(n, axis=2) < 1e-13
        if weak.any():
            # At a pole borrow the next row's mean direction.
            for r in np.unique(np.where(weak)[0]):
                near = n[min(r + 1, rows - 1)] if r < rows / 2 else n[r - 1]
                n[r][weak[r]] = unit(near).mean(axis=0)
        i = np.arange(rows * cols).reshape(rows, cols)
        a, b, c, d = i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]
        t = np.stack([a, b, c, a, c, d], 2).reshape(-1, 3)
        q = p.reshape(-1, 3)
        area = np.linalg.norm(np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]]), axis=1)
        t = t[area > 1e-12]
        n = unit(n).reshape(-1, 3)
        if flip:
            n, t = -n, t[:, ::-1]
        self.add(q, n, uv.reshape(-1, 2), t, colour, stuff, **kw)
        if both:
            self.add(q, -n, uv.reshape(-1, 2), t[:, ::-1], colour, stuff, **kw)
        return self

    def lathe(self, profile, colour, stuff, seg=28, uv=None, wide=None, bend=34, **kw):
        """A turned form: (radius, height) from the bottom up on the outside, sharp corners kept.
        ``wide`` changes the ring: a function of (angle, height) that scales the radius."""
        if self.refine:
            seg = round_sides(seg)
        p = np.asarray(profile, float)
        d = np.diff(p, axis=0)
        turnings = np.degrees(
            np.abs(np.arctan2(d[1:, 1] * d[:-1, 0] - d[1:, 0] * d[:-1, 1], (d[1:] * d[:-1]).sum(1)))
        )
        cuts = [0, *(np.where(turnings > bend)[0] + 1), len(p) - 1]
        a = np.linspace(0, 2 * np.pi, seg + 1)
        run = np.r_[0, np.cumsum(np.linalg.norm(d, axis=1))]
        for s, e in zip(cuts[:-1], cuts[1:], strict=True):
            q, r = p[s : e + 1], run[s : e + 1]
            if len(q) < 2 or run[e] - run[s] < 1e-7:
                continue
            ring = (
                q[:, None, 0]
                * (wide(a[None], q[:, None, 1]) if wide else 1)
                * np.ones_like(a)[None]
            )
            pts = np.stack(
                [
                    np.sin(a)[None] * ring,
                    np.broadcast_to(q[:, None, 1], ring.shape),
                    np.cos(a)[None] * ring,
                ],
                2,
            )
            if uv == "wrap":
                span = (p[e, 1] - p[s, 1]) or 1
                m = np.stack(
                    np.meshgrid((a / (2 * np.pi) + 0.5) % 1.0001, 1 - (q[:, 1] - p[s, 1]) / span), 2
                )
                # The print's middle faces the shopper, its seam the wall.
                half = np.linspace(0, 1, seg + 1)
                m[..., 0] = half[None]
                pts = np.stack([-np.sin(a)[None] * ring, pts[..., 1], -np.cos(a)[None] * ring], 2)
            else:
                m = np.stack(np.meshgrid(a * p[:, 0].max(), r), 2)
            self.grid(pts, colour, stuff, uv=m, wrap=True, **kw)
        return self

    def folded(
        self, w, h, d, colour, stuff, layers=3, print_=None, repeat=0.2, seed=0, crisp=6, **kw
    ):
        """Cloth folded flat: each layer turned back at the front, none quite in line."""
        rng = np.random.default_rng(seed + 5)
        t = h / layers
        base, spin = self._at.copy(), self._turn.copy()
        for k in range(layers):
            ww, dd = w * rng.uniform(0.965, 1), d * rng.uniform(0.96, 1)
            slack = lambda p, k=k: (
                p
                + np.stack(
                    [
                        0.002 * noise(p, 30, k),
                        (0.0035 * noise(p * [1, 0.2, 1], 17, 3) + 0.0012 * noise(p, 60, 9))
                        * smooth(0, t, p[:, 1] if k == 0 else p[:, 1] + t),
                        0.003 * noise(p, 22, k + 5),
                    ],
                    1,
                )
            )
            prints = None
            if print_:
                a, b, c = ww / repeat, t / repeat, dd / repeat
                prints = dict(
                    front=(print_, (0, 0, a, b)),
                    back=(print_, (0, 0, a, b)),
                    left=(print_, (0, 0, c, b)),
                    right=(print_, (0, 0, c, b)),
                    top=(print_, (0, 0, a, c)),
                )
            at = base + spin @ np.array(
                [rng.uniform(-1, 1) * w * 0.008, k * t, rng.uniform(-1, 1) * d * 0.01]
            )
            self._at = at
            self.box(
                ww,
                t * 1.03,
                dd,
                colour,
                stuff,
                r=t * 0.49,
                seg=2,
                crisp=crisp,
                skew=slack,
                prints=prints,
                **kw,
            )
        self._at = base
        return self

    def disc(self, r, y, colour, stuff, seg=24, down=False, inner=0.0, print_=None, **kw):
        if self.refine:
            seg = round_sides(seg)
        a = np.linspace(0, 2 * np.pi, seg + 1)
        rings = np.array([r, inner])
        p = np.stack(
            [
                np.sin(a)[None] * rings[:, None],
                np.full((2, seg + 1), y),
                np.cos(a)[None] * rings[:, None],
            ],
            2,
        )
        uv = (
            np.stack([p[..., 0] / (2 * r) + 0.5, p[..., 2] / (2 * r) + 0.5], 2)
            if print_
            else p[..., [0, 2]]
        )
        return self.grid(p, colour, stuff, uv=uv, wrap=True, flip=down, print_=print_, **kw)

    def box(self, w, h, d, colour, stuff, r=0.002, seg=1, prints=None, skew=None, crisp=1, **kw):
        """A box resting on y = 0 with rounded edges. ``prints`` maps faces (front, back, left,
        right, top, bottom) to a family, or to (family, (u0, v0, u1, v1)). ``skew`` moves its
        points."""
        # Resolve the actual edge radius, especially on boxes in the player's hand.
        # A folded or crumpled surface also needs samples along the face.
        if self.refine and r > 0 and (prints or skew or min(w, h, d) > 0.012):
            seg += 1
        half = np.array([w, h, d]) / 2
        r = min(r, half.min() * 0.98)
        inner = half - r
        faces = dict(
            front=(0, 1, 2, 1),
            back=(0, 1, 2, -1),
            right=(2, 1, 0, 1),
            left=(2, 1, 0, -1),
            top=(0, 2, 1, 1),
            bottom=(0, 2, 1, -1),
        )
        for name, (iu, iv, iw, s) in faces.items():

            def line(k):
                edge = np.sin(np.linspace(-np.pi / 4, 0, seg + 1)) * r * 1.41421
                mid = np.linspace(-inner[k], inner[k], crisp + 1)[1:-1]
                left = -inner[k] + np.minimum(edge, 0)
                return np.r_[left, mid, -left[::-1]]

            u, v = np.meshgrid(line(iu), line(iv))
            q = np.zeros((*u.shape, 3))
            # Towards the shopper: u to the right seen from outside, v up.
            mirror = {"front": 1, "back": -1, "right": -1, "left": 1, "top": 1, "bottom": 1}[name]
            q[..., iu], q[..., iv], q[..., iw] = (
                u * mirror,
                v * (-1 if name == "top" else 1),
                s * half[iw],
            )
            core = np.clip(q, -inner, inner)
            n = unit(q - core + 1e-15 * np.sign(q))
            q = core + n * r
            uv = np.stack([u / (2 * half[iu]) + 0.5, 0.5 - v / (2 * half[iv])], 2)
            family = (prints or {}).get(name)
            more = dict(kw)
            if family:
                if isinstance(family, tuple):
                    family, (u0, v0, u1, v1) = family
                    uv = uv * [u1 - u0, v1 - v0] + [u0, v0]
                more["print_"] = family
            else:
                uv = np.stack([u, v], 2)
            q[..., 1] += half[1]
            i = np.arange(u.size).reshape(u.shape)
            a, b, c, e = i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]
            t = np.stack([a, b, c, a, c, e], 2).reshape(-1, 3)
            p, m = q.reshape(-1, 3), n.reshape(-1, 3)
            if skew:
                step = 1e-4
                b0 = skew(p)
                side = unit(
                    np.cross(m, np.where(np.abs(m[:, :1]) < 0.9, [[1.0, 0, 0]], [[0, 1.0, 0]]))
                )
                up = np.cross(m, side)
                m = unit(np.cross(skew(p + side * step) - b0, skew(p + up * step) - b0))
                p = b0
            self.add(p, m, uv.reshape(-1, 2), t, colour, stuff, **more)
        return self

    def tube(self, line, r, colour, stuff, sides=10, caps=True, n=None, flat=1.0, **kw):
        """A round bar along a line. ``r`` may vary along it. ``flat`` squashes its section."""
        if self.refine:
            sides += max(2, 2 * round(sides / 6))
        p = curve(line, n) if n else np.asarray(line, float)
        r = np.broadcast_to(
            np.interp(np.linspace(0, 1, len(p)), np.linspace(0, 1, np.size(r)), np.atleast_1d(r)),
            len(p),
        )
        t = unit(np.gradient(p, axis=0))
        up = np.array([0, 0, 1.0]) if abs(t[0][2]) < 0.9 else np.array([0, 1.0, 0])
        x = unit(np.cross(up, t[0]))
        frames = []
        for d in t:
            x = unit(x - d * (x @ d))
            frames.append((x, np.cross(d, x)))
        a = np.linspace(0, 2 * np.pi, sides + 1)
        x, y = np.array([f[0] for f in frames]), np.array([f[1] for f in frames])
        ring = np.cos(a)[None, :, None] * x[:, None] + np.sin(a)[None, :, None] * y[:, None] * flat
        pts = p[:, None] + ring * r[:, None, None]
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
        uv = np.stack(np.meshgrid(a * r.max(), run), 2)
        self.grid(pts, colour, stuff, uv=uv, wrap=True, **kw)
        if caps:
            for e, s in ((0, -1), (-1, 1)):
                if r[e] < 1e-5:
                    continue
                fan = np.stack(
                    [pts[e], np.broadcast_to(p[e] + t[e] * s * r[e] * 0.25, pts[e].shape)]
                )
                self.grid(fan, colour, stuff, wrap=True, flip=s < 0, **kw)
        return self

    def form(self, fn, sides, rings, colour, stuff, **kw):
        """A closed form from fn(angle, t): t runs from the foot (0) to the crown (1)."""
        if self.refine:
            sides += 2 * max(1, round(sides / 10))
            rings += max(1, round(rings / 6))
        a, t = np.meshgrid(np.linspace(0, 2 * np.pi, sides + 1), np.linspace(0, 1, rings + 1))
        p = np.stack(np.broadcast_arrays(*fn(a, t)), 2)
        return self.grid(p, colour, stuff, wrap=True, **kw)

    def ball(self, rx, ry, rz, colour, stuff, sides=16, rings=10, lumps=0.0, scale=6, seed=0, **kw):
        def at(a, t):
            b = np.pi * t
            w = np.stack([np.sin(b) * np.sin(a), -np.cos(b), np.sin(b) * np.cos(a)], 2)
            k = 1 + (lumps * noise(w, scale, seed) if lumps else 0)
            return w[..., 0] * rx * k, ry + w[..., 1] * ry * k, w[..., 2] * rz * k

        return self.form(at, sides, rings, colour, stuff, **kw)

    def sheet(self, fn, nu, nv, colour, stuff, metres=(1, 1), uv=None, **kw):
        """A surface from fn(u, v), both 0..1."""
        if self.refine:
            nu += 2 * round(nu / 9)
            nv += 2 * round(nv / 9)
        u, v = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1))
        p = np.stack(np.broadcast_arrays(*fn(u, v)), 2)
        m = np.stack([u * metres[0], (1 - v) * metres[1]], 2) if uv is None else uv(u, v)
        return self.grid(p, colour, stuff, uv=m, **kw)

    def sculpt(self, sdf, low, high, step, colour, stuff, faces=4000, blur=0.0, project=None, **kw):
        """The skin of a solid given by its distance function, thinned to about ``faces``."""
        import bpy

        low, high = np.array(low, float), np.array(high, float)
        axes = [np.arange(a, b + step, step) for a, b in zip(low, high, strict=True)]
        g = np.stack(np.meshgrid(*axes, indexing="ij"), 3)
        d = sdf(g)
        if blur:
            d = gaussian_filter(d, blur / step)
        v, f, *_ = marching_cubes(d, 0.0, spacing=(step,) * 3)
        v += low
        mesh = bpy.data.meshes.new("s")
        mesh.from_pydata(v.tolist(), [], f.tolist())
        if self.refine:
            faces = round(faces * 1.4)
        if len(f) > faces:
            o = bpy.data.objects.new("s", mesh)
            bpy.context.scene.collection.objects.link(o)
            m = o.modifiers.new("d", "DECIMATE")
            m.ratio = faces / len(f)
            done = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        else:
            done = mesh
        done.calc_loop_triangles()
        p = np.empty(len(done.vertices) * 3)
        done.vertices.foreach_get("co", p)
        p = p.reshape(-1, 3)
        t = np.empty(len(done.loop_triangles) * 3, np.int32)
        done.loop_triangles.foreach_get("vertices", t)
        t = t.reshape(-1, 3)
        # Shade with the fine solid's own slope, whatever the thinned skin does.
        from scipy.ndimage import map_coordinates

        grad = np.stack(np.gradient(d, step), 3)
        where = ((p - low) / step).T
        n = np.stack(
            [map_coordinates(grad[..., k], where, order=1, mode="nearest") for k in range(3)], 1
        )
        n = unit(n)
        face = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        turned = (face * n[t].mean(axis=1)).sum(1) < 0
        t[turned] = t[turned][:, ::-1]
        if project:
            uv = project(p, n)
        else:
            k = np.abs(n).argmax(1)
            uv = np.where(
                (k == 0)[:, None],
                p[:, [2, 1]],
                np.where((k == 1)[:, None], p[:, [0, 2]], p[:, [0, 1]]),
            )
        return self.add(p, n, uv, t, colour, stuff, **kw)

    def plate(self, outline, thick, colour, stuff, bevel=0.0, **kw):
        """A flat piece cut to an outline in x and y (anticlockwise), ``thick`` along z."""
        import bpy  # noqa: F401 - brings mathutils along
        from mathutils import Vector
        from mathutils.geometry import tessellate_polygon

        o = np.asarray(outline, float)
        if ((o[:, 0] * np.roll(o[:, 1], -1)) - (np.roll(o[:, 0], -1) * o[:, 1])).sum() < 0:
            o = o[::-1]
        a, b = unit(o - np.roll(o, 1, 0)), unit(np.roll(o, -1, 0) - o)
        out = unit(np.stack([a[:, 1] + b[:, 1], -a[:, 0] - b[:, 0]], 1))
        inner = o - out * bevel
        t = np.array(tessellate_polygon([[Vector((x, y, 0)) for x, y in inner]]))
        q = inner[t]
        a, b = q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]
        back = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0] < 0
        t[back] = t[back][:, ::-1]
        flat = np.c_[inner, np.full(len(o), thick / 2)]
        self.add(flat, np.tile([0, 0, 1.0], (len(o), 1)), inner, t, colour, stuff, **kw)
        self.add(
            flat * [1, 1, -1],
            np.tile([0, 0, -1.0], (len(o), 1)),
            inner,
            t[:, ::-1],
            colour,
            stuff,
            **kw,
        )
        rims = [
            (inner, thick / 2),
            (o, thick / 2 - bevel),
            (o, bevel - thick / 2),
            (inner, -thick / 2),
        ]
        for (p, z), (q, w) in zip(rims[:-1], rims[1:], strict=True):
            if abs(z - w) < 1e-9 and bevel == 0:
                continue
            for i in range(len(o)):
                j = (i + 1) % len(o)
                c = np.array([[*q[i], w], [*q[j], w], [*p[j], z], [*p[i], z]])
                n = np.cross(c[1] - c[0], c[3] - c[0])
                if np.linalg.norm(n) > 1e-14:
                    self.add(
                        c, np.tile(n, (4, 1)), c[:, :2], [[0, 1, 2], [0, 2, 3]], colour, stuff, **kw
                    )
        return self

    def decal(
        self,
        sdf,
        middle,
        w,
        h,
        print_,
        stuff="paper",
        away=0.0008,
        back=False,
        n=10,
        colour="ffffff",
        **kw,
    ):
        """A printed patch laid on a sculpted solid's front, following its skin."""
        s = -1 if back else 1

        def at(u, v):
            x, y = middle[0] + (u - 0.5) * w * s, middle[1] + (v - 0.5) * h
            p = np.stack([x, y, np.full_like(x, middle[2])], 2)
            return x, y, skin(sdf, p, [0, 0, -s])[..., 2] + away * s

        return self.sheet(
            at, n, n, colour, stuff, uv=lambda u, v: np.stack([u, 1 - v], 2), print_=print_, **kw
        )

    def copy(self, other, x=0.0, y=0.0, z=0.0, rx=0, ry=0, rz=0, s=1.0):
        """Set another good down inside this one."""
        m = turn(rx, ry, rz)
        for q in other.parts:
            self.parts.append({**q, "p": q["p"] @ m.T * s + [x, y, z], "n": q["n"] @ m.T})
        return self


def skin(sdf, start, way, steps=60):
    """Where a ray from outside meets a solid."""
    p, d = np.array(start, float), np.array(way, float)
    for _ in range(steps):
        p = p + d * np.maximum(sdf(p), 0)[..., None] * 0.8
    return p


# Distance functions for sculpting -----------------------------------------------------------


def ellipsoid(p, c, r):
    q = (p - np.array(c)) / np.array(r)
    k = np.linalg.norm(q, axis=-1)
    return (k - 1) * np.min(r) * np.clip(k, 0.6, 2)


def block(p, c, half, r=0.0):
    q = np.abs(p - np.array(c)) - np.array(half) + r
    return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(axis=-1), 0) - r


def limb(p, a, b, ra, rb=None):
    a, b = np.array(a, float), np.array(b, float)
    rb = ra if rb is None else rb
    t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * (b - a), axis=-1) - (ra + (rb - ra) * t)


def drum(p, a, b, r, edge=0.0):
    a, b = np.array(a, float), np.array(b, float)
    l = np.linalg.norm(b - a)
    w = (b - a) / l
    h = (p - a) @ w
    q = (
        np.stack(
            [np.linalg.norm(p - a - h[..., None] * w, axis=-1) - r, np.abs(h - l / 2) - l / 2], -1
        )
        + edge
    )
    return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - edge


def union(a, b, k=0.0):
    if k <= 0:
        return np.minimum(a, b)
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def cut(a, b, k=0.0):
    return -union(-a, b, k)

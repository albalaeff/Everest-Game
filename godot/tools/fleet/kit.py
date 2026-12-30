"""Everything that turns a smooth solid into a car: panels, glass, lamps, trim, seats and wheels.

A Build collects surfaces. ``body`` takes them from a cut Skin, the shapes of tools/goods/form.py
add the rest. ``finish`` bakes how open each point lies and writes the levels of detail.
"""

import os
import sys
from contextlib import contextmanager, nullcontext

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "goods")]

from form import Good, block, curve, cut, drum, ellipsoid, limb, noise, rgb, union  # noqa: E402, F401
from glb import Glb  # noqa: E402
from solid import LIP, Skin, quartered, slope, unit  # noqa: E402, F401

# What a surface is made of, in the order car_body.gdshader reads it.
STUFF = {
    n: i
    for i, n in enumerate(
        "paint plastic rubber chrome steel cloth dark bowl head tail stop amber clear print gloss"
        " lacquer alloy tyre plate leather grille canvas dial".split()
    )
}
FLIP = np.array([-1.0, 1, 1])


class Build(Good):
    """A vehicle: x right, y up from the road, the nose towards -z."""

    def __init__(self, name, reach=0.45):
        super().__init__(name, reach=reach)
        self.places, self.wheels, self._both, self._far = {}, {}, False, True
        self.mesh = None  # Name of a mesh of its own, for a part that opens.
        self.sided = ()  # Those of them that open on the right only: on the left they stay shut.
        self.bare = False  # Seen only when that part is open: the light is baked with it away.

    @contextmanager
    def both(self):
        """What is added in here stands on the left side too."""
        self._both, before = True, self._both
        yield self
        self._both = before

    @contextmanager
    def near(self):
        """What is added in here is only worth drawing close by."""
        self._far, before = False, self._far
        yield self
        self._far = before

    def add(
        self,
        p,
        n,
        uv,
        tris,
        colour,
        stuff,
        value=0.0,
        glass=False,
        clear=0.0025,
        far_only=False,
        **_,
    ):
        p, n, uv = np.asarray(p, float), unit(np.asarray(n, float)), np.asarray(uv, float)
        c = colour(p, n, uv) if callable(colour) else rgb(colour)
        c = np.clip(np.broadcast_to(c, (len(p), 3)), 0, 1)
        kind = (1.0 if stuff == "lens" else 0.0) if glass else STUFF[stuff]
        value = value(p, n, uv) if callable(value) else np.full(len(p), float(value))
        self.parts.append(
            dict(
                p=p @ self._turn.T + self._at,
                n=n @ self._turn.T,
                uv=uv,
                c=c,
                k=np.stack([np.full(len(p), kind), value], 1),
                t=np.asarray(tris, np.int64).reshape(-1, 3),
                glass=glass,
                both=self._both,
                far=self._far,
                far_only=far_only,
                mesh=self.mesh,
                bare=self.bare,
                clear=np.full(len(p), clear),
            )
        )
        return self

    # Bodywork ------------------------------------------------------------------------------------

    def body(self, skin, looks, error=0.0010, longest=0.14, edge=None):
        """The panels of a cut skin. ``looks`` says of each label what it is: colour, stuff,
        ``sink`` (how deep it lies, less than nothing stands proud), ``wall`` (colour of the edge),
        ``way`` (a fixed direction to sink in), ``glass`` (how dark), ``reveal`` (the depth of the
        frame behind the glass), ``cover`` (the clear front of a lamp: its frame has a back, so
        nobody looks through it into the empty body), ``bare`` (its frame shows only once what fills
        it swings away). ``edge`` folds the panels' own outer edge inwards: (which triangles, how
        deep, colour, stuff)."""
        true = skin.n
        groups = []

        def put(p, n, t, uv, look, key):
            used, back = np.unique(t, return_inverse=True)
            groups.append((p[used], n[used], uv[used], back.reshape(-1, 3), look, key))

        for name in skin.names:
            which = skin.label == skin.names.index(name)
            look = looks.get(name.removesuffix(LIP))
            if look is None or not which.any():
                continue
            t = skin.t[which]
            sink = look.get("sink", 0.0)
            if "way" in look:
                way = np.broadcast_to(np.asarray(look["way"], float), true.shape)
            else:
                way = _straight_in(skin, t) if look.get("cover") else -true
            p = skin.v + way * sink
            uv = look["uv"](skin.v) if "uv" in look else skin.v[:, [2, 1]]
            if not look.get("open"):
                put(p, true, t, uv, look, name)
            depths = [(0.0, sink, look.get("wall", "0c0c0d"), look.get("wall_stuff", "dark"))]
            if "reveal" in look:
                kind = look.get("frame_stuff", "plastic")
                depths.append((sink, look["reveal"], look.get("frame", "2b2c2e"), kind))
            if look.get("cover"):
                back = dict(colour=look["frame"], stuff="gloss", value=330, near=True)
                put(skin.v + way * look["reveal"], true, t, np.zeros((len(p), 2)), back, name + "|")
            rim = skin.rim(which)
            for a, b, colour, stuff in depths:
                if abs(a - b) < 1e-6 or not len(rim):
                    continue
                q, nn, f = _wall(skin, rim, way, a, b)
                wall = dict(colour=colour, stuff=stuff, bare=look.get("bare", False))
                put(q, nn, f, np.zeros((len(q), 2)), wall, name + "|")
        if edge:
            which, deep, colour, stuff = edge
            q, nn, f = _wall(skin, skin.rim(which), -true, 0.0, deep, outside=True)
            fold = dict(colour=colour, stuff=stuff, bare=self.mesh in self.sided)
            put(q, nn, f, np.zeros((len(q), 2)), fold, "edge|")
        # Nobody looks closely under a car.
        rough = [g for g in groups if g[5] in ("under", "well")]
        fine = [g for g in groups if g[5] not in ("under", "well")]
        with self.both():
            for some, off, lean, most in ((fine, error, 0.06, longest), (rough, 0.006, 0.5, None)):
                if not some:
                    continue
                for p, n, uv, t, look, name in self._thinned(some, off, most, lean):
                    if name.endswith(LIP):
                        n = skin.turned(p, n)
                    glass = "glass" in look
                    with self.near() if look.get("near") else nullcontext():
                        self.add(
                            p,
                            n,
                            uv,
                            t,
                            look.get("colour", "ffffff"),
                            "lens" if look.get("cover") else look.get("stuff", "paint"),
                            value=look["glass"] if glass else look.get("value", 0.0),
                            glass=glass,
                            clear=0.014 if look.get("sink", 0) <= 0 else 0.0025,
                        )
                    self.parts[-1]["bare"] = look.get("bare", False) and name.endswith("|")
                    if "mesh" in look:
                        self.parts[-1]["mesh"] = look["mesh"]
                    if "turned" in look and not name.endswith("|"):
                        # Lettering runs the other way on the left side.
                        self.parts[-1]["turned"] = look["turned"](p)
        self.skin = skin
        return self

    def _thinned(self, groups, error, longest=None, lean=0.06):
        p = np.vstack([g[0] for g in groups])
        n = np.vstack([g[1] for g in groups])
        uv = np.vstack([g[2] for g in groups])
        base = np.cumsum([0] + [len(g[0]) for g in groups])
        t = np.vstack([g[3] + b for g, b in zip(groups, base, strict=False)])
        who = np.repeat(np.arange(len(groups)), [len(g[0]) for g in groups])
        p, n, uv, who, t = thin(p, n, uv, who, t, error, lean)
        if longest:
            panel = np.array(["glass" not in g[4] and not g[5].endswith("|") for g in groups])
            p, n, uv, who, t = finer(p, n, uv, who, t, longest, panel)
        for i, g in enumerate(groups):
            mine = t[who[t[:, 0]] == i]
            if len(mine):
                used, back = np.unique(mine, return_inverse=True)
                yield p[used], n[used], uv[used], back.reshape(-1, 3), g[4], g[5]

    def liner(self, skin, where, depth, looks, error=0.003, skip=()):
        """The inside of the panels: door cards below, headlining above. ``looks`` is a list of
        (highest y, colour, stuff)."""
        true = skin.n
        names = [n for n in skin.names if n.removesuffix(LIP) not in skip]
        which = skin.of(*names) & where(skin.middle)
        t = skin.t[which][:, ::-1]
        p, n = skin.v - true * depth, -true
        high = skin.middle[which][:, 1]
        groups, floor = [], -9.0
        for top, colour, stuff in looks:
            mine = t[(high >= floor) & (high < top)]
            floor = top
            if len(mine):
                used, back = np.unique(mine, return_inverse=True)
                look = dict(colour=colour, stuff=stuff)
                q = p[used]
                groups.append((q, n[used], q[:, [2, 1]], back.reshape(-1, 3), look, colour))
        with self.both(), self.near():
            for q, m, uv, f, look, _ in self._thinned(groups, error):
                self.add(q, m, uv, f, look["colour"], look["stuff"])
        return self

    def shape(self, solid, low, high, step, colour, stuff, error=0.002, half=False, uv=None, **kw):
        """A small solid of its own, as fine as ``error`` asks."""
        if half:
            s = Skin(solid, low, high, step)
            p, t = s.v, s.t
        else:
            low, high = np.array(low, float) - step, np.array(high, float) + step
            s = Skin(
                lambda q: solid(q + low * [1, 0, 0]), low * [0, 1, 1], high - low * [1, 0, 0], step
            )
            p, t = s.v + low * [1, 0, 0], s.t
        n = slope(solid, p)
        p, n, _, _, t = thin(p, n, np.zeros((len(p), 2)), np.zeros(len(p), int), t, error)
        k = np.abs(n).argmax(1)[:, None]
        flat = np.where(k == 0, p[:, [2, 1]], np.where(k == 1, p[:, [0, 2]], p[:, [0, 1]]))
        flat = uv(p) if uv else flat
        if half:
            with self.both():
                return self.add(p, n, flat, t, colour, stuff, **kw)
        return self.add(p, n, flat, t, colour, stuff, **kw)

    def place(self, name, x, y, z):
        self.places[name] = (x, y, z)

    # Writing out -------------------------------------------------------------------------------

    def whole(self, glass, far=False, mesh=...):
        """All opaque or all glass surfaces as one mesh, the left side with them. ``mesh`` picks
        one part that opens, or None for what stays."""
        # A coarse interior can replace the liner that disappears at distance.
        got = [
            q
            for q in self.parts
            if q["glass"] == glass and (q["far"] if far else not q["far_only"])
        ]
        out = []
        for q in got:
            if mesh is ... or q["mesh"] == mesh:
                out.append(q)
            left = None if q["mesh"] in self.sided else q["mesh"]
            if q["both"] and (mesh is ... or left == mesh):
                uv = q["uv"]
                if q.get("turned") is not None:
                    uv = q["turned"]
                out.append(
                    {**q, "p": q["p"] * FLIP, "n": q["n"] * FLIP, "t": q["t"][:, ::-1], "uv": uv}
                )
        if not out:
            return None
        base = np.cumsum([0] + [len(q["p"]) for q in out])
        m = {k: np.vstack([q[k] for q in out]) for k in ("p", "n", "uv", "k", "c")}
        m["t"] = np.vstack([q["t"] + b for q, b in zip(out, base, strict=False)])
        return m

    def shade(self, rays=40, others=()):
        """Bake how open every point lies into the colours' alpha."""
        solid = self.whole(False)
        p, t = solid["p"], solid["t"]
        for q, f in others:
            t = np.vstack([t, f + len(p)])
            p = np.vstack([p, q])
        mine = self.parts
        start = np.cumsum([0] + [len(q["p"]) for q in mine])
        all_p = np.vstack([q["p"] for q in mine])
        all_n = np.vstack([q["n"] for q in mine])
        clear = np.concatenate([q["clear"] for q in mine])
        key = np.round(np.hstack([all_p * 1e4, all_n * 30])).astype(np.int64)
        _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
        open_ = openness(all_p[first], all_n[first], t, p, self.reach, rays, clear[first])
        open_ = open_[back.ravel()]
        bare = np.concatenate([np.full(len(q["p"]), q["bare"]) for q in mine])
        of = np.concatenate([np.full(len(q["p"]), str(q["mesh"])) for q in mine])
        for name in self.sided:
            own, rest = self.whole(False, mesh=name), self.whole(False, mesh=None)
            for some, m in ((bare & (of == name), own), (bare & (of != name), rest)):
                if some.any():
                    around = m["t"], m["p"]
                    light = openness(
                        all_p[some], all_n[some], *around, self.reach, rays, clear[some]
                    )
                    open_[some] = light
        for q, a, b in zip(mine, start, start[1:], strict=False):
            light = open_[a:b]
            if q["clear"][0] > 0.01:
                # Panels: spread the light a little, or long triangles show as streaks.
                e = q["t"][:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2)
                for _ in range(3):
                    total, many = light.copy(), np.ones(b - a)
                    np.add.at(total, e[:, 0], light[e[:, 1]])
                    np.add.at(many, e[:, 0], 1)
                    light = total / many
            q["c"] = np.hstack([q["c"][:, :3], light[:, None]])
        return self

    def save(self, path, middle=6500, far=900, rays=40):
        hubs = [v for k, v in self.places.items() if k.startswith("Hub")]
        others = []
        if self.wheels:
            r = next(iter(self.wheels.values())).radius
            others = [drum_mesh(h, r * 0.96, 0.15) for h in hubs]
        self.shade(rays, others)
        out = Glb()
        body, glass = self.whole(False, mesh=None), self.whole(True, mesh=None)
        out.mesh("Body", body)
        if glass:
            out.mesh("Glass", glass)
        for name in dict.fromkeys(q["mesh"] for q in self.parts if q["mesh"]):
            for kind in (False, True):
                own = self.whole(kind, mesh=name)
                if own:
                    out.mesh(name + ("Glass" if kind else ""), own)
        transit = self.name in ("Local", "Tempo")
        rear_lenses = self.name == "Tempo"
        level = lower(
            self.whole(False, True),
            self.whole(True, True),
            middle,
            lamps=transit,
            rear_lenses=rear_lenses,
        )
        out.mesh("Distance", level)
        size = [len(body["t"]), len(glass["t"]) if glass else 0, len(level["t"])]
        if self.wheels:
            last = with_wheels(level, self.wheels, hubs)
        else:
            last = level
        # Keep the seams between paint and windows on these traffic silhouettes.
        panels = transit or self.name in ("Rank", "Kite", "Crest", "Ridge")
        proxy = lower(last, None, far, proxy=True, panels=panels, rear_lenses=rear_lenses)
        out.mesh("Proxy", proxy)
        size.append(len(proxy["t"]))
        for name, wheel in self.wheels.items():
            wheel.shade(24)
            m = wheel.whole(False)
            out.mesh(name, m)
            low = lower(m, None, 420)
            out.mesh(name + "Far", low)
            size += [len(m["t"]), len(low["t"])]
        for name, at in self.places.items():
            out.place(name, at)
        out.save(path)
        if os.environ.get("PARTS"):
            sizes = {}
            for q in self.parts:
                key = (
                    next(k for k, v in STUFF.items() if v == q["k"][0, 0]),
                    q["both"],
                    q["glass"],
                )
                sizes[key] = sizes.get(key, 0) + len(q["t"]) * (2 if q["both"] else 1)
            print(sorted(sizes.items(), key=lambda i: -i[1])[:14])
        print(
            f"{self.name}: body {size[0]} glass {size[1]} middle {size[2]} proxy {size[3]}"
            f" wheels {size[4:]} {os.path.getsize(path) / 1e6:.2f} MB"
        )
        return self


def _straight_in(skin, t):
    """One way into the car for each lamp among the triangles ``t``. A lamp that goes round the
    corner would fold over itself if every point of it went in at right angles, and its part
    along the wing is the shallower one."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    e = t[:, [0, 1, 1, 2]].reshape(-1, 2)
    many = len(skin.v)
    of = connected_components(
        coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (many, many)), directed=False
    )[1]
    a, b, c = (skin.v[t[:, i]] for i in range(3))
    lean = np.zeros((many, 3))
    np.add.at(lean, of[t[:, 0]], np.cross(b - a, c - a))
    way = -unit(lean + 1e-12)[of]
    way = way * np.sign(-(way * skin.n).sum(1))[t[0, 0]]
    return way * np.interp(-skin.n[:, 2:], (0.25, 0.80), (0.35, 1.0))


def _wall(skin, rim, way, a, b, outside=False):
    """A strip along the edges ``rim``, from depth a to depth b, seen from inside the edge or
    from outside it."""
    true = skin.n
    e = skin.v[rim[:, 1]] - skin.v[rim[:, 0]]
    inward = np.zeros_like(true)
    m = unit(np.cross(true[rim].mean(1), e)) * (1 if (b > a) != outside else -1)
    np.add.at(inward, rim[:, 0], m)
    np.add.at(inward, rim[:, 1], m)
    inward = unit(inward)
    k = len(skin.v)
    q = np.vstack([skin.v + way * a, skin.v + way * b])
    i, j = rim[:, 0], rim[:, 1]
    f = np.vstack([np.stack([i, j, j + k], 1), np.stack([i, j + k, i + k], 1)])
    face = np.cross(q[f[:, 1]] - q[f[:, 0]], q[f[:, 2]] - q[f[:, 0]])
    nn = np.vstack([inward, inward])
    turned = (face * nn[f].mean(1)).sum(1) < 0
    f[turned] = f[turned][:, ::-1]
    return q, nn, f


def _simplifier():
    """The binding leaves out how this call takes its numbers."""
    import ctypes as c

    import meshoptimizer
    from meshoptimizer._loader import lib

    u, f, z = c.POINTER(c.c_uint), c.POINTER(c.c_float), c.c_size_t
    lib.meshopt_simplifyWithAttributes.argtypes = [
        *(u, u, z, f, z, z, f, z, f, z, c.POINTER(c.c_ubyte), z, c.c_float, c.c_uint, f)
    ]
    lib.meshopt_simplifyWithAttributes.restype = z
    return meshoptimizer


def thin(p, n, uv, who, t, error, lean=0.06, faces=0, options=None):
    """Fewer triangles over the same skin, no point more than ``error`` metres off it and no
    normal much more than ``lean`` radians. Points shared by two groups stay on their line."""
    meshoptimizer = _simplifier()

    key = np.round(np.c_[p * 2e4, n * 50, uv * 2e3, who[:, None]]).astype(np.int64)
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    p, n, uv, who, t = p[first], n[first], uv[first], who[first], back.ravel()[t]
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])]
    size = max(float((p.max(0) - p.min(0)).max()), 1e-6)
    out = np.zeros(t.size, np.uint32)
    count = meshoptimizer.simplify_with_attributes(
        out,
        t.astype(np.uint32).ravel(),
        np.ascontiguousarray(p, np.float32),
        np.ascontiguousarray(n, np.float32),
        np.full(3, error / size / lean, np.float32),
        target_index_count=int(faces) * 3,
        target_error=float(error / size),
        **({"options": options} if options is not None else {}),
    )
    t = out[:count].reshape(-1, 3).astype(np.int64)
    used, back = np.unique(t, return_inverse=True)
    return p[used], n[used], uv[used], who[used], back.reshape(-1, 3)


def finer(p, n, uv, who, t, longest, panel):
    """Halve the long edges, so that the light baked at the corners has corners to lie in. Whether
    an edge is cut hangs on its ends alone: neighbours stay joined."""
    for _ in range(5):
        e = np.sort(t[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2), axis=1)
        far = np.linalg.norm(p[e[:, 0]] - p[e[:, 1]], axis=1) > longest
        far &= panel[who[e[:, 0]]]
        if not far.any():
            break
        k = len(p)
        key = e[:, 0] * k + e[:, 1]
        torn = np.unique(key[far])
        i, j = torn // k, torn % k
        p, uv = np.vstack([p, (p[i] + p[j]) / 2]), np.vstack([uv, (uv[i] + uv[j]) / 2])
        n, who = np.vstack([n, unit(n[i] + n[j])]), np.r_[who, who[i]]
        at = np.minimum(np.searchsorted(torn, key), len(torn) - 1)
        t, _ = quartered(t, np.where(torn[at] == key, at + k, -1).reshape(-1, 3))
    return p, n, uv, who, t


def lower(m, glass, faces, *, proxy=False, panels=False, lamps=False, rear_lenses=False):
    """A mesh for further off: glass turned to dark paintwork, small parts gone."""
    meshoptimizer = _simplifier()

    if glass:
        k = np.zeros_like(glass["k"])
        k[:, 0] = STUFF["gloss"]
        c = np.full_like(glass["c"], 0.07)
        c[:, 3] = 1
        base = len(m["p"])
        g = {**glass, "k": k, "c": c}
        m = {q: np.vstack([m[q], g[q] + (base if q == "t" else 0)]) for q in m}
    # Lettering is cheap and would not survive: it goes along as it is.
    print_ = np.isin(m["k"][m["t"][:, 0], 0], (STUFF["print"], STUFF["plate"]))
    keep = print_.copy() if not proxy else np.zeros_like(print_)
    if rear_lenses:
        # Four flat lenses on Tempo's rear panel. Reserve their eight triangles
        # before simplification so neither diagonal can take the body colour.
        first = m["t"][:, 0]
        rear = (m["p"][first, 2] > 0) & np.isin(m["k"][first, 0], (STUFF["tail"], STUFF["amber"]))
        keep |= rear
        faces -= int(rear.sum())
    fixed, t = m["t"][keep], m["t"][~(keep | print_)]
    old = t
    p = m["p"]
    # Panels of different stuff share their edges here, so that the edges can be thinned too.
    _, first, back = np.unique(
        np.round(p * 2000).astype(np.int64), axis=0, return_index=True, return_inverse=True
    )
    t = back.ravel()[t]
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])]
    n = np.zeros((len(first), 3))
    np.add.at(n, back.ravel(), m["n"])
    n, q = unit(n), p[first]
    size = float((p.max(0) - p.min(0)).max())
    out = np.zeros(t.size, np.uint32)
    fp, ft = np.ascontiguousarray(q, np.float32), t.astype(np.uint32).ravel()
    if proxy and not panels:
        count = meshoptimizer.simplify_sloppy(
            out, ft, fp, target_index_count=faces * 3, target_error=1.0
        )
    else:
        count = meshoptimizer.simplify_with_attributes(
            out,
            ft,
            fp,
            np.ascontiguousarray(
                np.c_[n, m["k"][first][:, :1] / 10, m["c"][first][:, :3]], np.float32
            ),
            np.array([0.02] * 3 + [0.05] * 4, np.float32),
            target_index_count=faces * 3,
            target_error=(0.35 if proxy else 0.06) / size,
            options=1 << 3,
        )
    t = out[:count].reshape(-1, 3).astype(np.int64)
    # Each triangle takes its stuff and colour from what lay under its middle.
    from scipy.spatial import cKDTree

    corner = p[old]
    area = np.linalg.norm(
        np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0]), axis=1
    )
    rng = np.random.default_rng(5)
    many = 200_000
    who = rng.choice(len(old), many, p=area / area.sum())
    w = rng.dirichlet((1, 1, 1), many)
    spot = (corner[who] * w[:, :, None]).sum(1)
    way = unit(np.cross(corner[who, 1] - corner[who, 0], corner[who, 2] - corner[who, 0]))
    tree = cKDTree(np.hstack([spot, way * 0.15]))
    middle = q[t].mean(1)
    face = unit(np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]]))
    near = tree.query(np.hstack([middle, face * 0.15]), k=7)[1]
    kind = m["k"][old[who[near], 0]]
    # The most common of the nearest few.
    vote = (kind[:, :, None, 0] == kind[:, None, :, 0]).sum(2).argmax(1)
    src = old[who[near[np.arange(len(t)), vote]], 0]
    corners = t.ravel()
    src = np.repeat(src, 3)
    c = m["c"][src].copy()
    c[:, 3] = m["c"][first][corners][:, 3]
    v = dict(p=q[corners], n=n[corners], uv=np.zeros((len(corners), 2)), k=m["k"][src], c=c)
    if lamps and glass:
        # Apply the lamp finish after simplification. Weighting bright lenses like panels
        # can change the extrema that FleetKind reads as axle-relative vehicle length.
        covers = np.r_[np.zeros(base, dtype=bool), glass["k"][:, 0] == 1]
        lens = covers[src]
        v["k"][lens, 0] = STUFF["bowl"]
        v["c"][lens, :3] = rgb("aeb3b5")
    # Join the corners that came out alike.
    key = np.c_[corners, np.round(v["k"] * 100), np.round(v["c"][:, :3] * 255)].astype(np.int64)
    _, one, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    out = {**{k: x[one] for k, x in v.items()}, "t": back.reshape(-1, 3)}
    if len(fixed):
        used, back = np.unique(fixed, return_inverse=True)
        own = {**{k: m[k][used] for k in v}, "t": back.reshape(-1, 3) + len(out["p"])}
        out = {k: np.vstack([out[k], own[k]]) for k in out}
    return out


def with_wheels(level, wheels, hubs):
    parts = [level]
    r = next(iter(wheels.values())).radius
    for h in hubs:
        p, t = drum_mesh(h, r, 0.09)
        n = unit(p - np.array(h))
        c = np.full((len(p), 4), 0.05)
        c[:, 3] = 0.8
        k = np.tile([STUFF["tyre"], 0.0], (len(p), 1))
        parts.append(dict(p=p, n=n, uv=np.zeros((len(p), 2)), k=k, c=c, t=t))
    base = np.cumsum([0] + [len(q["p"]) for q in parts])
    m = {k: np.vstack([q[k] for q in parts]) for k in ("p", "n", "uv", "k", "c")}
    m["t"] = np.vstack([q["t"] + b for q, b in zip(parts, base, strict=False)])
    return m


def drum_mesh(at, r, half, sides=16):
    a = np.arange(sides) * 2 * np.pi / sides
    ring = np.stack([np.zeros(sides), np.cos(a) * r, np.sin(a) * r], 1)
    p = np.vstack([ring + [half, 0, 0], ring - [half, 0, 0], [[half, 0, 0], [-half, 0, 0]]]) + at
    i = np.arange(sides)
    j = (i + 1) % sides
    k = sides
    t = np.vstack(
        [
            np.stack([i, i + k, j], 1),
            np.stack([j, i + k, j + k], 1),
            np.stack([np.full(k, 2 * k), i, j], 1),
            np.stack([np.full(k, 2 * k + 1), j + k, i + k], 1),
        ]
    )
    return p, t


def openness(p, n, tris, all_p, reach, rays=40, clear=0.0025):
    """How much of the light round each point the car itself, and the road under it, let by."""
    import bpy  # noqa: F401 - brings mathutils along
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    v, f = all_p.tolist(), tris.tolist()
    k, w, low = len(v), 6.0, min(0.0, float(all_p[:, 1].min()))
    v += [[-w, low, -w], [w, low, -w], [w, low, w], [-w, low, w]]
    f += [[k, k + 1, k + 2], [k, k + 2, k + 3]]
    tree = BVHTree.FromPolygons(v, f)
    i = np.arange(rays) + 0.5
    r, a = np.sqrt(i / rays), i * 2.39996
    disc = np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / rays)], 1)
    side = unit(np.cross(n, np.where(np.abs(n[:, :1]) < 0.9, [[1.0, 0, 0]], [[0, 1.0, 0]])))
    up = np.cross(n, side)
    ways = (
        disc[None, :, :1] * side[:, None]
        + disc[None, :, 1:2] * up[:, None]
        + disc[None, :, 2:] * n[:, None]
    )
    start = p + n * np.reshape(clear, (-1, 1))
    out = np.empty(len(p))
    cast = tree.ray_cast
    for j in range(len(p)):
        o, s = Vector(start[j]), 0.0
        for d in ways[j].tolist():
            hit = cast(o, d, reach)
            if hit[3] is not None:
                s += 1 - (hit[3] / reach) ** 1.5
        out[j] = 1 - s / rays
    return np.clip(out, 0, 1)

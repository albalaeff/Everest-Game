"""Kathmandu's traffic policeman, for godot/police/officer.glb.

A figure of the city's cast in the uniform that photographs of the valley's traffic police show: a
sky-blue shirt with navy epaulettes and tie, a white belt with a gilt buckle, navy trousers, a
white-topped cap, a whistle on a black cord, white cotton gloves. The arms get bones of their own
for the shoulder, the elbow and the turn of the forearm, so that a sleeve bends and twists like
cloth and never folds in like a drinking straw.

In the environment of tools/fleet/build.py:
.venv/bin/python officer.py ../..
"""

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "fleet")]
import hand  # noqa: E402
import paint  # noqa: E402
from glb import Glb  # noqa: E402

SIDES = ((1, "L"), (-1, "R"))


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


class Figure:
    """One of the city's cast in the pose it was modelled in, in metres: z up, facing -y, its left
    at +x.
    """

    def __init__(self, path):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=path)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        self.skin = next(
            o for o in bpy.data.objects if o.type == "MESH" and len(o.data.vertices) > 1000
        )
        self.bones = {}
        for b in arm.data.bones:
            m = arm.matrix_world @ b.matrix_local
            self.bones[b.name] = (
                np.array(m.translation),
                np.array(m.to_3x3().normalized()),
                b.parent and b.parent.name,
            )
        self.names = [g.name for g in self.skin.vertex_groups]
        self.world = self.skin.matrix_world.copy()

    def part(self, ending, keep=None, level=0, crease=None):
        """The triangles of a material as arrays, subdivided if asked."""
        obj = self.skin.copy()
        obj.data = self.skin.data.copy()
        bpy.context.collection.objects.link(obj)
        obj.modifiers.clear()
        obj.parent = None
        obj.matrix_world = Matrix.Identity(4)
        obj.data.transform(self.world)
        slot = [i for i, m in enumerate(obj.data.materials) if m.name.endswith(ending)][0]
        import bmesh

        bm = bmesh.new()
        bm.from_mesh(obj.data)
        deform = bm.verts.layers.deform.active
        drop = [f for f in bm.faces if f.material_index != slot]
        if keep:
            weights = lambda v: {self.names[g]: w for g, w in v[deform].items()}  # noqa: E731
            drop += [
                f
                for f in bm.faces
                if f.material_index == slot and not all(keep(v.co, weights(v)) for v in f.verts)
            ]
        bmesh.ops.delete(bm, geom=list(set(drop)), context="FACES")
        # The exporter cut it along the texture's seams.
        uv = bm.loops.layers.uv.active
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
        if level:
            bmesh.ops.join_triangles(
                bm,
                faces=bm.faces,
                angle_face_threshold=0.7,
                angle_shape_threshold=0.9,
                cmp_uvs=True,
            )
            mark = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new(
                "crease_edge"
            )
            for e in bm.edges:
                if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(crease or 60):
                    e[mark] = 0.75
        assert uv
        bm.to_mesh(obj.data)
        bm.free()
        if level:
            mod = obj.modifiers.new("s", "SUBSURF")
            mod.levels = mod.render_levels = level
            mod.boundary_smooth = "ALL"
        dg = bpy.context.evaluated_depsgraph_get()
        mesh = bpy.data.meshes.new_from_object(
            obj.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg
        )
        made = Part.of(mesh, self.names)
        bpy.data.objects.remove(obj)
        return made


class Part:
    """Triangles with a place, a normal, a spot on the picture, a colour and weights by bone."""

    def __init__(self, p, n, uv, tri, w, names, c=None):
        self.p, self.n, self.uv, self.t, self.w, self.names = p, n, uv, tri, w, list(names)
        self.c = c if c is not None else np.ones((len(p), 4))

    @staticmethod
    def of(mesh, names, uv=True):
        mesh.calc_loop_triangles()
        loops = len(mesh.loops)
        v = np.empty(loops, int)
        mesh.loops.foreach_get("vertex_index", v)
        co = np.empty(len(mesh.vertices) * 3)
        mesh.vertices.foreach_get("co", co)
        no = np.empty(len(mesh.vertices) * 3)
        mesh.vertices.foreach_get("normal", no)
        spot = np.zeros(loops * 2)
        if uv and mesh.uv_layers.active:
            mesh.uv_layers.active.data.foreach_get("uv", spot)
        spot = spot.reshape(-1, 2)
        tri = np.empty(len(mesh.loop_triangles) * 3, int)
        mesh.loop_triangles.foreach_get("loops", tri)
        weight = np.zeros((len(mesh.vertices), len(names)))
        for vert in mesh.vertices:
            for g in vert.groups:
                weight[vert.index, g.group] = g.weight
        key = np.concatenate([v[:, None], np.round(spot * 16384).astype(int)], 1)
        _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
        v, spot = v[first], spot[first]
        tri = back.reshape(-1)[tri].reshape(-1, 3)
        weight = weight[v]
        weight /= np.maximum(weight.sum(1, keepdims=True), 1e-9)
        return Part(co.reshape(-1, 3)[v], unit(no.reshape(-1, 3)[v]), spot, tri, weight, names)

    def weight(self, *names):
        return sum(
            (self.w[:, self.names.index(n)] for n in names if n in self.names),
            np.zeros(len(self.p)),
        )

    def __len__(self):
        return len(self.p)

    def only(self, faces):
        used = np.unique(self.t[faces])
        new = np.full(len(self.p), -1)
        new[used] = np.arange(len(used))
        return Part(
            self.p[used],
            self.n[used],
            self.uv[used],
            new[self.t[faces]],
            self.w[used],
            self.names,
            self.c[used],
        )

    def moved(self, at, basis, size=1.0):
        """Turned by the rows of a basis, scaled and put somewhere."""
        basis = np.asarray(basis, float)
        p, n = self.p * size @ basis + at, self.n @ basis
        t = self.t if np.linalg.det(basis) > 0 else self.t[:, ::-1]
        return Part(p, n, self.uv, t, self.w, self.names, self.c)

    def tree(self):
        return BVHTree.FromPolygons([tuple(p) for p in self.p], [tuple(t) for t in self.t])


def join(parts):
    names = []
    for part in parts:
        names += [n for n in part.names if n not in names]
    w = np.zeros((sum(map(len, parts)), len(names)))
    at, tri = 0, []
    for part in parts:
        for j, n in enumerate(part.names):
            w[at : at + len(part), names.index(n)] = part.w[:, j]
        tri.append(part.t + at)
        at += len(part)
    pile = lambda k: np.concatenate([getattr(part, k) for part in parts])  # noqa: E731
    return Part(pile("p"), pile("n"), pile("uv"), np.concatenate(tri), w, names, pile("c"))


# --------------------------------------------------------------------------------------------------
# ------------- Small things: lofted sheets and tubes in a plain colour. The alpha of a colour says
# what it is made of.

CLOTH, VINYL, GILT, PATENT, PLASTIC, FILM = (k / 5 for k in range(6))
SHIRT = (0.165, 0.360, 0.580)
NAVY = (0.017, 0.025, 0.056)
WHITE = (0.86, 0.86, 0.84)
GOLD = (0.86, 0.62, 0.20)
BLACK = (0.018, 0.018, 0.021)
RED = (0.62, 0.06, 0.07)


def normals(p, t):
    """Smooth ones, with points in one place taken together."""
    face = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    _, same = np.unique(np.round(p * 20000).astype(int), axis=0, return_inverse=True)
    same = same.reshape(-1)
    n = np.zeros((same.max() + 1, 3))
    for k in range(3):
        np.add.at(n, same[t[:, k]], face)
    return unit(n[same])


def sheet(grid, colour, stuff, weigh, closed=False, uv=None, flat=False):
    """A grid of points (rows, columns, 3) as a skin whose front faces rows cross columns."""
    g = np.asarray(grid, float)
    if closed:
        g = np.concatenate([g, g[:, :1]], 1)
    rows, cols = g.shape[:2]
    p = g.reshape(-1, 3)
    a = (np.arange(rows - 1)[:, None] * cols + np.arange(cols - 1)).reshape(-1)
    t = np.concatenate(
        [np.stack([a, a + cols, a + 1], 1), np.stack([a + 1, a + cols, a + cols + 1], 1)]
    )
    area = np.linalg.norm(np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]), axis=1)
    t = t[area > 1e-10]
    if closed:
        # Whichever way round its outline was given, it faces outward.
        face = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
        if np.sum(face * (p[t].mean(1) - p.mean(0))) < 0:
            t = t[:, ::-1]
    if uv is None:
        along = np.concatenate(
            [np.zeros((rows, 1)), np.cumsum(np.linalg.norm(np.diff(g, axis=1), axis=2), 1)], 1
        )
        up = np.concatenate(
            [np.zeros((1, cols)), np.cumsum(np.linalg.norm(np.diff(g, axis=0), axis=2), 0)], 0
        )
        uv = np.stack([along, up], 2).reshape(-1, 2)
    if flat:
        p, uv, t = p[t].reshape(-1, 3), uv[t].reshape(-1, 2), np.arange(t.size).reshape(-1, 3)
        n = unit(np.repeat(np.cross(p[1::3] - p[::3], p[2::3] - p[::3]), 3, 0))
    else:
        n = normals(p, t)
    w, names = weigh(p)
    c = np.concatenate(
        [np.broadcast_to(np.asarray(colour, float), (len(p), 3)), np.full((len(p), 1), stuff)], 1
    )
    return Part(p, n, uv, t, w, names, c)


def on(bone):
    return lambda p: (np.ones((len(p), 1)), [bone])


def tube(points, radius, colour, stuff, weigh, sides=8, caps=True):
    """A cord or a rod through some points."""
    q = np.asarray(points, float)
    r = np.broadcast_to(radius, (len(q),)).astype(float)
    d = unit(np.gradient(q, axis=0))
    side = unit(np.cross(d[0], (0.31, 0.22, 0.93)))
    rings = []
    for k in range(len(q)):
        side = unit(side - d[k] * (side @ d[k]))
        up = np.cross(d[k], side)
        a = np.arange(sides) * 2 * np.pi / sides
        rings.append(q[k] + r[k] * (np.cos(a)[:, None] * side + np.sin(a)[:, None] * up))
    if caps:
        rings = [np.repeat(q[:1], sides, 0), *rings, np.repeat(q[-1:], sides, 0)]
    return sheet(np.array(rings)[:, ::-1], colour, stuff, weigh, closed=True)


def curve(points, n):
    """Points along a smooth curve through a few."""
    p = np.asarray(points, float)
    p = np.concatenate([2 * p[:1] - p[1:2], p, 2 * p[-1:] - p[-2:-1]])
    out = []
    for s in np.linspace(0, len(p) - 3 - 1e-6, n):
        i, t = int(s), s % 1
        a, b, c, d = p[i : i + 4]
        out.append(
            0.5
            * (
                2 * b
                + (c - a) * t
                + (2 * a - 5 * b + 4 * c - d) * t * t
                + (3 * b - a - 3 * c + d) * t**3
            )
        )
    return np.array(out)


def slab(outline, thick, colour, stuff, weigh, lift, bevel=0.0012):
    """A flat piece with rounded edges: its outline in two numbers, put into the world by
    ``lift(xy, height)``.
    """
    o = np.asarray(outline, float)
    mid = o.mean(0)
    inner = mid + (o - mid) * (1 - bevel / np.linalg.norm(o - mid, axis=1).mean())
    rings = [lift(o, 0), lift(o, thick - bevel), lift(inner, thick)]
    for k in (0.66, 0.33, 0):
        rings.append(lift(mid + (inner - mid) * k, thick))
    return sheet(np.array(rings), colour, stuff, weigh, closed=True)


# --------------------------------------------------------------------------------------------------
# ------------- The body: shirt, trousers and shoes, with sleeves that can turn.

EXTRA = ("Shoulder", "UpperArm0", "UpperArm1", "Elbow", "ForeTwist", "Cuff")


def clothes(fig):
    hands = [n for n in fig.names if "Hand" in n or "Finger" in n]
    body = fig.part("_body", keep=lambda p, w: sum(w.get(h, 0) for h in hands) < 0.98, level=1)
    u, v = body.uv.T
    # The bare hands have a corner of the picture to themselves.
    skin = (v < 0.176) & ((u < 0.262) | (u > 0.738))
    body = body.only(~skin[body.t].any(1))
    return sleeves(fig, body)


def sleeves(fig, body):
    """Share out what the arm's three bones carry among nine, so that nothing folds or wrings."""
    names = body.names + [f"Bip01 {s} {e}" for _, s in SIDES for e in EXTRA]
    w = np.concatenate([body.w, np.zeros((len(body), len(EXTRA) * 2))], 1)
    ix = names.index
    lining = []
    for _, s in SIDES:
        a, b, c = (fig.bones[f"Bip01 {s} {n}"][0] for n in ("UpperArm", "Forearm", "Hand"))
        upper, fore, wrist = (ix(f"Bip01 {s} {n}") for n in ("UpperArm", "Forearm", "Hand"))
        arm = w[:, upper] + w[:, fore] + w[:, wrist]
        for j in [ix(n) for n in body.names if f" {s} Finger" in n]:
            arm += w[:, j]
            w[:, j] = 0
        trunk = 1 - arm
        ab, bc = np.linalg.norm(b - a), np.linalg.norm(c - b)
        t = (body.p - a) @ (b - a) / ab**2
        f = (body.p - b) @ (c - b) / bc**2
        low = w[:, fore] + w[:, wrist]
        bend = np.where(arm > 1e-4, low / np.maximum(arm, 1e-4), 0)
        # A wider bend than the figure came with: cloth is not skin.
        bend = np.where(arm > 1e-4, 0.5 * bend + 0.5 * smooth(-0.17, 0.17, f * bc / 0.6), 0)
        half = 1 - abs(2 * arm - 1)
        full, rest = np.maximum(0, 2 * arm - 1), np.maximum(0, 1 - 2 * arm)
        scale = np.where(trunk > 1e-6, rest / np.maximum(trunk, 1e-6), 0)
        own = [upper, fore, wrist]
        others = [j for j in range(w.shape[1]) if j not in own]
        touched = arm > 1e-4
        w[np.ix_(touched, others)] *= scale[touched][:, None]
        elbow = 1 - abs(2 * bend - 1)
        up, down = np.maximum(0, 1 - 2 * bend), np.maximum(0, 2 * bend - 1)

        def share(amount, at, stations, touched=touched):
            for k, (where, bone) in enumerate(stations):
                before = stations[k - 1][0] if k else None
                after = stations[k + 1][0] if k + 1 < len(stations) else None
                x = np.ones(len(at))
                if before is not None:
                    x = np.where(at < where, smooth(before, where, at), x)
                if after is not None:
                    x = np.where(at > where, 1 - smooth(where, after, at), x)
                w[:, bone] += np.where(touched, amount * x, 0)

        w[touched, upper] = w[touched, fore] = w[touched, wrist] = 0
        w[:, ix(f"Bip01 {s} Shoulder")] += np.where(touched, half, 0)
        w[:, ix(f"Bip01 {s} Elbow")] += np.where(touched, full * elbow, 0)
        share(
            full * up,
            t,
            [(0.12, ix(f"Bip01 {s} UpperArm0")), (0.42, ix(f"Bip01 {s} UpperArm1")), (0.72, upper)],
        )
        share(
            full * down,
            f,
            [(0.12, fore), (0.5, ix(f"Bip01 {s} ForeTwist")), (0.9, ix(f"Bip01 {s} Cuff"))],
        )
        # The inside of the cuff, as far as anyone can look up it.
        end = np.where(touched, f, 0)
        near = (end[body.t] > 0.86).all(1)
        inside = body.only(near)
        inside.w = w[np.unique(body.t[near])]
        inside.names = names
        inside.p = inside.p - inside.n * 0.0022
        inside.n = -inside.n
        inside.t = inside.t[:, ::-1]
        lining.append(inside)
    body.w, body.names = w / w.sum(1, keepdims=True), names
    return join([body, *lining])


def spread(w, t, times):
    """Weights evened out between neighbours."""
    for _ in range(times):
        total, k = np.zeros_like(w), np.zeros(len(w))
        for a, b in ((0, 1), (1, 2), (2, 0), (1, 0), (2, 1), (0, 2)):
            np.add.at(total, t[:, a], w[t[:, b]])
            np.add.at(k, t[:, a], 1)
        w = 0.5 * w + 0.5 * total / np.maximum(k, 1)[:, None]
    return w


def gloves(fig, path):
    """The two gloves at the ends of the arms, with fifteen joints each, and where those are."""
    outer, bare, joints, names = hand.glove(path)
    made = Part.of(outer.data, names, uv=False)
    made.w, made.names = Cloth(Part.of(bare.data, names, uv=False)).weigh(made.p)
    made.w = spread(made.w, made.t, 3)
    # Spread out over its palm and its back, in metres: the knit follows that.
    made.uv = made.p[:, [0, 2]] * np.array([1, 1])
    stitched = [made]
    tree = made.tree()
    # Three raised seams on the back, and a hem round the wrist.
    for x0, x1 in ((0.010, 0.013), (-0.011, -0.012), (-0.031, -0.036)):
        line = []
        for k in np.linspace(0, 1, 14):
            z = 0.026 + 0.056 * k
            hit = tree.ray_cast(Vector((x0 + (x1 - x0) * k, 0.2, z)), Vector((0, -1, 0)))
            line.append(np.array(hit[0]) + np.array([0, 0.0002, 0]))
        stitched.append(
            tube(
                line,
                0.0011 * np.sin(np.linspace(0.12, np.pi - 0.12, 14)) ** 0.4,
                WHITE,
                CLOTH,
                on("hand"),
                6,
            )
        )
    rings = []
    for z, out in ((-0.030, 0.0002), (-0.0295, 0.0016), (-0.022, 0.0018), (-0.0205, 0.0004)):
        ring = []
        for a in np.linspace(0, 2 * np.pi, 40, endpoint=False):
            d = np.array([math.cos(a), math.sin(a), 0])
            mid = np.array([-0.002, 0.002, z])
            hit = tree.ray_cast(Vector(mid + d * 0.1), Vector(-d))
            ring.append((np.array(hit[0]) if hit[0] else mid + d * 0.026) + d * out)
        rings.append(ring)
    stitched.append(sheet(np.array(rings)[::-1], WHITE, CLOTH, on("hand"), closed=True))
    # It goes on up the sleeve, so that there is a wrist to see when the hand bends back.
    inner = np.array(rings[-1])
    middle = inner.mean(0)
    reach = [
        middle + (inner - middle) * k + (0, 0, z)
        for z, k in ((0, 1.0), (-0.004, 0.90), (-0.014, 0.84), (-0.050, 0.84))
    ]
    stitched.append(sheet(np.array(reach)[::-1], WHITE, CLOTH, on("hand"), closed=True))
    one = join(stitched)
    one.c[:, :3], one.c[:, 3] = WHITE, CLOTH
    # The hem stays with the cuff.
    held = 1 - smooth(-0.026, 0.014, one.p[:, 2])
    one.w = np.concatenate([one.w * (1 - held)[:, None], held[:, None]], 1)
    one.names = [*one.names, "cuff"]
    order = {"thumb": "0", "index": "1", "middle": "2", "ring": "3", "pinky": "4"}
    parts, places = [], {}
    for _, s in SIDES:
        at, basis, _ = fig.bones[f"Bip01 {s} Hand"]
        along, palm, across = basis.T
        thumb = -across if s == "L" else across
        # The scan is a right hand with its fingers along z, its palm to -y and its thumb at +x.
        rows = np.stack([thumb, -palm, along])
        piece = one.moved(at, rows, 1.03)
        new = {}
        for j, name in enumerate(one.names):
            finger, k = name[:-1], name[-1]
            if finger in order:
                bone = f"Bip01 {s} Finger{order[finger]}" + (
                    "" if k == "1" else str(min(int(k), 3) - 1)
                )
            else:
                bone = f"Bip01 {s} " + ("Cuff" if name == "cuff" else "Hand")
            new.setdefault(bone, np.zeros(len(piece)))
            new[bone] += one.w[:, j]
        piece.w, piece.names = np.stack(list(new.values()), 1), list(new)
        parts.append(piece)
        put = lambda q: np.asarray(q) * 1.03 @ rows + at  # noqa: B023
        for finger, number in order.items():
            for k in (1, 2, 3):
                here, there = put(joints[f"{finger}{k}"]), put(joints[f"{finger}{k + 1}"])
                x = unit(there - here)
                shut = (
                    np.array(
                        hand._hinge(
                            finger,
                            Vector(
                                joints[f"{finger}{k + 1}"] - joints[f"{finger}{k}"]
                            ).normalized(),
                        )
                    )
                    @ rows
                )
                # Mirroring turns the other way round.
                shut = shut if s == "R" else -shut
                z = unit(shut - x * (shut @ x))
                places[f"Bip01 {s} Finger{number}" + ("" if k == 1 else str(k - 1))] = (
                    here,
                    np.stack([x, np.cross(z, x), z], 1),
                )
    return join(parts), places


# --------------------------------------------------------------------------------------------------
# ------------- What he wears over it.


class Cloth:
    """The clothed body as something to lay things on: where its skin is, and which bones carry it
    there.
    """

    def __init__(self, body):
        self.body, self.tree = body, body.tree()

    def weigh(self, p):
        w = np.zeros((len(p), len(self.body.names)))
        for i, q in enumerate(p):
            at, _, face, _ = self.tree.find_nearest(Vector(q))
            tri = self.body.t[face]
            far = np.linalg.norm(self.body.p[tri] - np.array(at), axis=1)
            near = 1 / (far + 1e-4)
            w[i] = (near / near.sum()) @ self.body.w[tri]
        return w, self.body.names

    def ray(self, start, way):
        hit = self.tree.ray_cast(Vector(start), Vector(way))
        return (np.array(hit[0]), np.array(hit[1])) if hit[0] else None

    def front(self, x, z):
        """The skin of the chest at a place, seen from in front."""
        p, n = self.ray((x, -0.6, z), (0, 1, 0))
        return p, n if n[1] < 0 else -n


def tie(cloth):
    """A navy tie: the knot under the collar, and the blade hanging straight over the chest."""
    top, tip = 1.452, 1.045
    rows, cols = 26, 11
    zs = np.linspace(top, tip, rows)
    # It hangs from the highest points of the chest and the belly, it doesn't follow every fold.
    depth = np.array([min(cloth.front(x, z)[0][1] for x in (-0.018, 0, 0.018)) for z in zs])
    hull = depth.copy()
    for i in range(rows):
        for j in range(i + 2, rows):
            k = np.arange(i, j + 1)
            hull[k] = np.minimum(hull[k], depth[i] + (depth[j] - depth[i]) * (k - i) / (j - i))
    depth = np.convolve(np.pad(hull, 2, mode="edge"), np.ones(5) / 5, "valid") - 0.005
    out = []
    for i, z in enumerate(zs):
        k = i / (rows - 1)
        half = 0.0165 + 0.0225 * smooth(0, 0.86, k) ** 1.1
        point = max(0, (k - 0.9) / 0.1)
        across = np.linspace(-1, 1, cols)
        half_ = half * (1 - point) + 1e-4
        x = across * half_
        # Rounded at the edges, with a dent under the knot.
        y = (
            depth[i]
            + 0.0042 * abs(across) ** 3
            + 0.004 * math.exp(-((k / 0.09) ** 2)) * np.exp(-((across / 0.35) ** 2))
            - 0.002
        )
        out.append(np.stack([x, y, np.full(cols, z)], 1))
    blade = sheet(np.array(out), NAVY, CLOTH, cloth.weigh)
    # Its edges are turned back to the shirt.
    edge = []
    g = np.array(out)
    for col, s in ((0, -1), (-1, 1)):
        rim = g[:, col]
        back = rim + np.array([-s * 0.002, 0.007, 0])
        pair = np.stack([rim, back], 1) if s > 0 else np.stack([back, rim], 1)
        edge.append(sheet(pair, NAVY, CLOTH, cloth.weigh))
    # The knot: a wedge with a rounded front.
    front = cloth.front(0, 1.462)[0]
    rings = []
    for z, half, thick, out_ in (
        (1.486, 0.0145, 0.010, 0.002),
        (1.483, 0.0185, 0.014, 0.003),
        (1.468, 0.0175, 0.015, 0.005),
        (1.450, 0.0140, 0.013, 0.006),
        (1.444, 0.0115, 0.009, 0.005),
    ):
        a = np.linspace(0, 2 * np.pi, 18, endpoint=False)
        shape = np.stack(
            [
                np.sign(np.cos(a)) * abs(np.cos(a)) ** 0.75 * half,
                -np.sign(np.sin(a)) * abs(np.sin(a)) ** 0.8 * thick,
                np.zeros(18),
            ],
            1,
        )
        rings.append(shape + np.array([0, front[1] - out_, z]))
    rings = [
        np.repeat(rings[0].mean(0)[None], 18, 0),
        *rings,
        np.repeat(rings[-1].mean(0)[None], 18, 0),
    ]
    knot = sheet(np.array(rings), NAVY, CLOTH, cloth.weigh, closed=True)
    # A narrow gilt clip half way down.
    z = 1.262
    d = np.interp(z, zs[::-1], depth[::-1])
    clip = slab(
        [(-0.021, -0.003), (0.021, -0.003), (0.021, 0.003), (-0.021, 0.003)],
        0.0025,
        GOLD,
        GILT,
        cloth.weigh,
        lambda o, h: np.stack([o[:, 0], np.full(len(o), d - 0.0035 - h), z + o[:, 1]], 1),
        0.0008,
    )
    return [blade, *edge, knot, clip]


def rounded(w, h, r, n=5):
    out = []
    for cx, cy, a in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for t in np.linspace(a, a + 90, n):
            t = math.radians(t)
            out.append((cx * (w / 2 - r) + r * math.cos(t), cy * (h / 2 - r) + r * math.sin(t)))
    return np.array(out)


def pockets(cloth):
    """Two breast pockets with pointed, buttoned flaps, the name plate over one and the ribbon over
    the other.
    """
    made = []

    def lay(cx, cz, off, turn=0.0):
        def lift(o, h):
            c, s = math.cos(turn), math.sin(turn)
            rows = []
            for x, z in np.atleast_2d(o):
                p, n = cloth.front(cx + x * c - z * s, cz + x * s + z * c)
                rows.append(p + n * (off + h))
            return np.array(rows)

        return lift

    def patch(cx, cz, w, h, thick, colour, stuff, off, turn=0, r=0.006, cells=(8, 8), droop=0.0):
        """Cloth sewn on: a grid laid over the chest, with its edges turned in."""
        lift = lay(cx, cz, off, turn)
        rows = []
        for j in range(cells[1] + 1):
            k = j / cells[1]
            row = []
            for i in range(cells[0] + 1):
                a = i / cells[0]
                drop = droop * (1 - abs(2 * a - 1)) * k
                row.append(((a - 0.5) * w, (0.5 - k) * h - drop))
            rows.append(row)
        rows = np.array(rows)
        up = np.full(rows.shape[:2], thick)
        up[0] = up[-1] = 0
        up[:, 0] = up[:, -1] = 0
        g = np.array([[lift(q, 0)[0] for q in row] for row in rows])
        n = np.array([[lift(q, 1)[0] - lift(q, 0)[0] for q in row] for row in rows])
        g = g + n * up[..., None]
        # A step at the edge instead of a slope.
        g = np.concatenate(
            [
                g[:1] - n[:1] * 0.002,
                g[:1] + n[:1] * thick,
                g[1:-1],
                g[-1:] + n[-1:] * thick,
                g[-1:] - n[-1:] * 0.002,
            ]
        )
        g = np.concatenate([g[:, :1], g, g[:, -1:]], 1)
        for c in (1, -2):
            g[1:-1, c] += unit(n[:, 0 if c == 1 else -1]) * thick
        return sheet(g, colour, stuff, cloth.weigh)

    for s in (1, -1):
        cx = s * 0.0835
        made.append(patch(cx, 1.262, 0.098, 0.104, 0.0014, SHIRT, CLOTH, 0.0010))
        made.append(patch(cx, 1.262, 0.026, 0.100, 0.0010, SHIRT, CLOTH, 0.0024, cells=(2, 8)))
        made.append(
            patch(cx, 1.306, 0.102, 0.036, 0.0018, SHIRT, CLOTH, 0.0030, cells=(10, 5), droop=0.014)
        )
        ring = rounded(0.0095, 0.0095, 0.0047, 4)
        made.append(
            slab(
                ring, 0.0022, (0.52, 0.66, 0.80), VINYL, cloth.weigh, lay(cx, 1.284, 0.0046), 0.0009
            )
        )
    plate = rounded(0.066, 0.0145, 0.002, 3)
    made.append(slab(plate, 0.0026, GOLD, GILT, cloth.weigh, lay(-0.0835, 1.342, 0.0012), 0.0008))
    made.append(
        slab(
            plate * np.array([0.955, 0.80]),
            0.0031,
            (0.02, 0.02, 0.03),
            PLASTIC,
            cloth.weigh,
            lay(-0.0835, 1.342, 0.0012),
            0.0004,
        )
    )
    # The name on it, no more than strokes: it is three millimetres high.
    pen = np.random.default_rng(7)
    x = -0.026
    while x < 0.025:
        wide = pen.uniform(0.0016, 0.0032)
        if pen.random() > 0.2:
            bar = np.array([(0, 0.0021), (wide, 0.0021), (wide, 0.0015), (0, 0.0015)]) + (x, 0)
            stem = np.array(
                [
                    (wide * 0.62, 0.0015),
                    (wide * 0.92, 0.0015),
                    (wide * 0.92, -0.0021),
                    (wide * 0.62, -0.0021),
                ]
            ) + (x, 0)
            for o in (bar, stem):
                made.append(
                    slab(o, 0.0034, GOLD, GILT, cloth.weigh, lay(-0.0835, 1.342, 0.0012), 0.0001)
                )
        x += wide + 0.0004
    for i, tint in enumerate((RED, (0.9, 0.9, 0.86), (0.05, 0.12, 0.45), GOLD)):
        made.append(
            slab(
                np.array(
                    [(-0.0065, -0.0045), (0.0065, -0.0045), (0.0065, 0.0045), (-0.0065, 0.0045)]
                ),
                0.002,
                tint,
                CLOTH,
                cloth.weigh,
                lay(0.0635 + i * 0.0132, 1.342, 0.0012),
                0.0006,
            )
        )
    return made


def shoulders(cloth):
    """Navy slides with two gold stars and a red line on each shoulder, and the shield of the
    traffic police on the sleeves.
    """
    made = []

    def star(r, n=5):
        a = np.pi / 2 + np.arange(2 * n) * np.pi / n
        rr = np.where(np.arange(2 * n) % 2, r * 0.42, r)
        return np.stack([np.cos(a) * rr, np.sin(a) * rr], 1)

    for side, _ in SIDES:
        inner, outer = np.array([side * 0.088, 0.012]), np.array([side * 0.186, 0.018])
        way = unit(outer - inner)
        over = np.array([-way[1], way[0]])
        # The strap lies on the seam of the shoulder; its middle is a little higher than the cloth.
        line = []
        for k in np.linspace(0, 1, 9):
            p, n = cloth.ray((*(inner + (outer - inner) * k), 1.9), (0, 0, -1))
            line.append((p, n if n[2] > 0 else -n))

        def lift(o, h, line=line, over=over):
            rows = []
            for x, y in np.atleast_2d(o):
                k = np.clip(x, 0, 1) * (len(line) - 1)
                i = min(int(k), len(line) - 2)
                p = line[i][0] * (1 - k + i) + line[i + 1][0] * (k - i)
                n = unit(line[i][1] * (1 - k + i) + line[i + 1][1] * (k - i))
                q = p + np.array([*over, 0]) * y + n * (0.0035 + h)
                hit = cloth.ray(q + n * 0.03, -n)
                if hit is not None:
                    # Stiff, but it gives: its edges follow the cloth most of the way down.
                    low = (hit[0] - q) @ n + 0.0012 + h
                    q = q + n * (low if low > 0 else 0.78 * low)
                rows.append(q)
            return np.array(rows)

        n = 10
        k = np.linspace(0, 1, n)
        up = np.stack([k, np.full(n, 0.0235) - 0.003 * (1 - k)], 1)
        nose = np.array([(-0.03, 0.013), (-0.055, 0), (-0.03, -0.013)])
        down = np.stack([k[::-1], -(np.full(n, 0.0235) - 0.003 * (1 - k[::-1]))], 1)
        ring = np.concatenate([nose[::-1], down[::-1], up[::-1]])
        rows = [lift(ring, 0), lift(ring, 0.0028)]
        mid = ring * np.array([1, 0])
        for m in (0.93, 0.5, 0.0):
            rows.append(lift(mid + (ring - mid) * np.array([1, m]), 0.0034))
        made.append(sheet(np.array(rows), NAVY, CLOTH, cloth.weigh, closed=True))
        long = np.linalg.norm(outer - inner)
        for at in (0.34, 0.66):
            o = star(0.0088)
            o = np.stack([at + o[:, 0] / long, o[:, 1]], 1)
            made.append(slab(o, 0.0052, GOLD, GILT, cloth.weigh, lift, 0.0014))
        o = np.array([(0.90, -0.0215), (0.96, -0.0215), (0.96, 0.0215), (0.90, 0.0215)])
        made.append(slab(o, 0.0054, RED, CLOTH, cloth.weigh, lift, 0.0004))
        o = np.stack(
            [
                rounded(0.0085, 0.0085, 0.004, 4)[:, 0] / long + 0.02,
                rounded(0.0085, 0.0085, 0.004, 4)[:, 1],
            ],
            1,
        )
        made.append(slab(o, 0.0055, GOLD, GILT, cloth.weigh, lift, 0.001))
    return made


def cuffs(fig, body, cloth):
    """The buttoned ends of the sleeves. The figure's own were cut off with its bare hands, and are
    taken back.
    """
    made, keep = [], np.ones(len(body.t), bool)
    for _, s in SIDES:
        a, b = (fig.bones[f"Bip01 {s} {n}"][0] for n in ("Forearm", "Hand"))
        way = unit(b - a)
        first = unit(np.cross(way, (0.0, 1.0, 0.0)))
        second = np.cross(way, first)
        angle = np.arange(44) * 2 * np.pi / 44
        out = np.cos(angle)[:, None] * first + np.sin(angle)[:, None] * second
        off = np.linalg.norm((body.p - b) - way * ((body.p - b) @ way)[:, None], axis=1)
        along = (body.p - b) @ way
        end = (along > -0.046) & (off < 0.075) & (along < 0.08)
        keep &= ~end[body.t].any(1)

        def round_(back, more=0.0, b=b, way=way, out=out):
            """How far out the sleeve is, this far behind the wrist, without its small folds."""
            middle = b - way * back
            far = []
            for d in out:
                hit = cloth.ray(middle + d * 0.09, -d)
                far.append(np.linalg.norm(hit[0] - middle) if hit else np.nan)
            far = np.where(np.isnan(far), np.nanmean(far), far)
            wave = np.fft.rfft(far)
            wave[4:] = 0
            return np.fft.irfft(wave, len(far)) + more

        top, low = round_(0.080), round_(0.056)
        rings = []
        for back, k, more in (
            (0.0815, 1, -0.0015),
            (0.0805, 1, 0.0016),
            (0.079, 1, 0.0026),
            (0.066, 0.5, 0.0024),
            (0.052, 0, 0.0022),
            (0.038, -0.4, 0.0020),
            (0.0325, -0.55, 0.0024),
            (0.0312, -0.55, 0.0016),
            (0.0308, -0.55, 0.0002),
            (0.0322, -0.55, -0.0008),
            (0.048, -0.4, -0.0012),
        ):
            rings.append(
                b - way * back + out * np.maximum(low + (top - low) * k + more, 0.0315)[:, None]
            )
        made.append(sheet(np.array(rings), SHIRT, CLOTH, cloth.weigh, closed=True))
        # A seam at each edge, the opening with its button on the little finger's side.
        for back, k in ((0.0755, 0.85), (0.0360, -0.47)):
            line = b - way * back + out * (low + (top - low) * k + 0.0026)[:, None]
            made.append(
                tube(
                    np.concatenate([line, line[:1]]),
                    0.0004,
                    tuple(0.72 * c for c in SHIRT),
                    CLOTH,
                    cloth.weigh,
                    4,
                    False,
                )
            )
        palm = fig.bones[f"Bip01 {s} Hand"][1][:, 1]
        back_ = unit(-palm - way * (-palm @ way))
        nth = int(
            np.argmax(
                out @ unit(np.cross(way, back_) * (1 if s == "L" else -1) * 0.75 + back_ * -0.2)
            )
        )
        d, over = out[nth], np.cross(way, out[nth])
        spot = b - way * 0.052 + d * (low[nth] + 0.0021)
        o = np.linspace(0, 2 * np.pi, 14, endpoint=False)
        made.append(
            slab(
                np.stack([np.cos(o), np.sin(o)], 1) * 0.0052,
                0.0022,
                (0.72, 0.74, 0.74),
                PLASTIC,
                cloth.weigh,
                lambda q, h, spot=spot, over=over, d=d, way=way: (
                    spot + over * np.atleast_2d(q)[:, :1] + way * np.atleast_2d(q)[:, 1:2] + d * h
                ),
                0.0008,
            )
        )
    return body.only(keep), made


def shields(fig, cloth):
    made = []
    for side, s in SIDES:
        a, b = (fig.bones[f"Bip01 {s} {n}"][0] for n in ("UpperArm", "Forearm"))
        down = unit(b - a)
        out = unit(
            np.array([side * 0.75, -0.12, 0.62])
            - down * (np.array([side * 0.75, -0.12, 0.62]) @ down)
        )
        across = np.cross(down, out)
        at = a + down * 0.088

        def lift(o, h, at=at, down=down, out=out, across=across):
            rows = []
            for x, y in np.atleast_2d(o):
                q = at + across * x - down * y
                p, n = cloth.ray(q + out * 0.15, -out)
                rows.append(p + (n if n @ out > 0 else -n) * (0.0012 + h))
            return np.array(rows)

        x = np.linspace(-1, 1, 11)
        crest = np.stack([x * 0.027, 0.030 + 0.004 * np.cos(x * np.pi)], 1)[::-1]
        z = np.linspace(0, 1, 9)[1:]
        left = np.stack([-0.027 * np.cos(z * np.pi / 2) ** 0.75, 0.026 - 0.062 * z], 1)
        right = np.stack([0.027 * np.cos(z[::-1] * np.pi / 2) ** 0.75, 0.026 - 0.062 * z[::-1]], 1)
        shape = np.concatenate([crest, left, right[1:]])
        for size, thick, tint, stuff in (
            (1, 0.0018, (0.75, 0.80, 0.86), CLOTH),
            (0.90, 0.0022, (0.05, 0.16, 0.42), CLOTH),
        ):
            made.append(slab(shape * size, thick, tint, stuff, cloth.weigh, lift, 0.0006))
        band = np.array([(-0.0205, 0.0165), (0.0205, 0.0165), (0.0205, 0.0245), (-0.0205, 0.0245)])
        made.append(slab(band, 0.0026, (0.88, 0.88, 0.84), CLOTH, cloth.weigh, lift, 0.0003))
        made.append(
            slab(
                rounded(0.026, 0.026, 0.0129, 6) + (0, -0.002),
                0.0026,
                (0.85, 0.85, 0.82),
                CLOTH,
                cloth.weigh,
                lift,
                0.0003,
            )
        )
        made.append(
            slab(
                rounded(0.021, 0.021, 0.0104, 6) + (0, -0.002),
                0.0029,
                RED,
                CLOTH,
                cloth.weigh,
                lift,
                0.0003,
            )
        )
        made.append(
            slab(
                np.array([(-0.0075, -0.0075), (0.0075, -0.0075), (0, 0.006)]),
                0.0032,
                (0.88, 0.88, 0.84),
                CLOTH,
                cloth.weigh,
                lift,
                0.0003,
            )
        )
    return made


def belt(cloth):
    """White, with a square gilt buckle, and a radio on the right hip."""
    low, high, n = 0.984, 1.028, 72
    made = []

    def ring(z, off):
        out = []
        for a in np.linspace(0, 2 * np.pi, n, endpoint=False):
            d = np.array([math.sin(a), -math.cos(a), 0])
            far = max(
                (
                    (cloth.ray(np.array([0, -0.02, z + dz]) + d * 0.4, -d) or (np.zeros(3), 0))[0]
                    - np.array([0, -0.02, 0])
                )
                @ d
                for dz in (-0.012, 0, 0.012)
            )
            out.append(far)
        far = np.array(out)
        far = np.maximum(
            far, np.convolve(np.concatenate([far[-3:], far, far[:3]]), np.ones(7) / 7, "valid")
        )
        a = np.linspace(0, 2 * np.pi, n, endpoint=False)
        return np.stack(
            [np.sin(a) * (far + off), -0.02 - np.cos(a) * (far + off), np.full(n, z)], 1
        )

    bones = lambda p: (np.tile([0.65, 0.35], (len(p), 1)), ["Bip01 Pelvis", "Bip01 Spine"])  # noqa: E731
    body = (ring(low, 0) + ring(high, 0)) / 2
    grow = lambda off, z: np.stack(
        [*((body[:, :2] - (0, -0.02)) * (1 + off / 0.15) + (0, -0.02)).T, np.full(n, z)], 1
    )  # noqa: E731
    rows = [
        grow(0.001, low),
        grow(0.0055, low + 0.0012),
        grow(0.006, low + 0.012),
        grow(0.006, high - 0.012),
        grow(0.0055, high - 0.0012),
        grow(0.001, high),
    ]
    made.append(sheet(np.array(rows)[::-1], WHITE, VINYL, bones, closed=True))
    at = grow(0.006, (low + high) / 2)
    front = at[np.argmin(at[:, 1])]

    def lift(o, h):
        o = np.atleast_2d(o)
        return np.stack(
            [
                o[:, 0],
                np.full(len(o), front[1] - h) + 0.9 * o[:, 0] ** 2 / 0.15,
                front[2] + o[:, 1],
            ],
            1,
        )

    made.append(slab(rounded(0.066, 0.050, 0.004, 4), 0.006, GOLD, GILT, bones, lift, 0.0022))
    made.append(
        slab(
            rounded(0.054, 0.038, 0.003, 4),
            0.0045,
            tuple(0.8 * k for k in GOLD),
            GILT,
            bones,
            lambda o, h: lift(o, h + 0.0026),
            0.0012,
        )
    )
    for piece in crest(0.0155):
        made.append(
            slab(piece, 0.0022, GOLD, GILT, bones, lambda o, h: lift(o, h + 0.0066), 0.0007)
        )
    for s in (-1, 1):
        o = rounded(0.006, 0.047, 0.002, 3) + (s * 0.043, 0)
        made.append(slab(o, 0.0030, GOLD, GILT, bones, lambda o, h: lift(o, h + 0.0002), 0.001))
    # The radio: its case, a clip over the belt, the aerial, the knob and the speaker's slots.
    a = math.radians(-100)
    side = at[int(round((a % (2 * np.pi)) / (2 * np.pi) * n)) % n]
    out = np.array([math.sin(a), -math.cos(a), 0])
    along = np.array([-out[1], out[0], 0])

    def hip(o, h):
        o = np.atleast_2d(o)
        return (
            side
            + along * o[:, :1]
            + np.array([0, 0, 1]) * o[:, 1:2]
            + out * (0.002 + np.reshape(h, (-1, 1)))
        )

    made.append(
        slab(rounded(0.056, 0.106, 0.008, 4) + (0, 0.012), 0.034, BLACK, PLASTIC, bones, hip, 0.004)
    )
    made.append(
        slab(
            rounded(0.043, 0.030, 0.003, 3) + (0, 0.033),
            0.0352,
            (0.05, 0.05, 0.055),
            PATENT,
            bones,
            hip,
            0.0006,
        )
    )
    for k in range(5):
        made.append(
            slab(
                rounded(0.034, 0.0025, 0.0012, 2) + (0, -0.026 + k * 0.0065),
                0.0352,
                (0.004, 0.004, 0.004),
                PLASTIC,
                bones,
                hip,
                0.0003,
            )
        )
    root = hip(np.array([(0.016, 0.064)]), 0.017)[0]
    made.append(
        tube(
            [root, root + (0, 0, 0.02), root + (0, 0, 0.115)],
            [0.0058, 0.005, 0.0036],
            BLACK,
            PLASTIC,
            bones,
            10,
        )
    )
    root = hip(np.array([(-0.013, 0.064)]), 0.017)[0]
    made.append(tube([root, root + (0, 0, 0.013)], [0.007, 0.0064], BLACK, PLASTIC, bones, 12))
    return made


def crest(r):
    """Outlines of a badge: a wreath of leaves round crossed blades under a star. In units of its
    half height.
    """
    out = []
    for s in (-1, 1):
        for k in range(8):
            a = math.radians(-82 + k * 19.5)
            at = np.array([s * math.cos(a) * 0.78, math.sin(a) * 0.86])
            way = np.array([-s * math.sin(a), math.cos(a)])
            way = unit(way * 0.9 + np.array([s * math.cos(a), math.sin(a)]) * 0.42)
            over = np.array([-way[1], way[0]])
            t = np.linspace(0, 1, 5)
            half = np.sin(t * np.pi) ** 0.8 * 0.115
            leaf = np.concatenate(
                [
                    at + way * ((t - 0.5) * 0.46)[:, None] + over * half[:, None],
                    (at + way * ((t - 0.5) * 0.46)[:, None] - over * half[:, None])[::-1][1:-1],
                ]
            )
            out.append(leaf)
        blade = np.array(
            [(-0.42, -0.50), (-0.34, -0.55), (0.16, 0.02), (0.44, 0.40), (0.30, 0.38), (0.02, 0.12)]
        ) * (s, 1)
        out.append(blade)
    a = np.pi / 2 + np.arange(10) * np.pi / 5
    rr = np.where(np.arange(10) % 2, 0.12, 0.29)
    out.append(np.stack([np.cos(a) * rr, 0.78 + np.sin(a) * rr], 1))
    return [o * r for o in out]


def cap(head):
    """The peaked cap of the traffic police, made to the measure of the head under it.

    A navy band, a white top that stands up in front, a black peak, a strap with gilt buttons and
    the badge."""
    up_, fwd = 1.742, 4.0
    c, s = math.cos(math.radians(fwd)), math.sin(math.radians(fwd))
    forward, up = np.array([0, -c, s]), np.array([0, s, c])
    side = np.array([1.0, 0, 0])
    skull = head.p[head.p[:, 2] > 1.70]
    middle = np.array([0, (skull[:, 1].min() + skull[:, 1].max()) / 2, up_])
    # The middle of the band's lower edge.
    front = skull[np.argmin(abs(skull[:, 2] - up_) + (skull[:, 1] - skull[:, 1].min()) * 2)]
    base = middle + up * ((np.array([0, front[1], up_]) - middle) @ up)
    q = head.p - base
    x, y, z = q @ side, q @ forward, q @ up
    n = 96
    angle = np.arange(n) * 2 * np.pi / n
    # Ears stand off below the band and are not measured.
    near = (z > 0.001) & (z < 0.045)
    a, r = np.arctan2(x[near], y[near]) % (2 * np.pi), np.hypot(x[near], y[near])
    far = np.array(
        [max(r[np.abs((a - t + np.pi) % (2 * np.pi) - np.pi) < 0.16], default=0) for t in angle]
    )
    wave = np.fft.rfft(far)
    wave[5:] = 0
    far = np.fft.irfft(wave, n)
    # Even on both sides.
    far = (far + np.roll(far[::-1], 1)) / 2 + 0.0045
    at = on("Bip01 Head")
    d = np.sin(angle)[:, None] * side + np.cos(angle)[:, None] * forward
    ahead = np.cos(angle)

    def ring(out, high):
        out, high = np.broadcast_to(out, n), np.broadcast_to(high, n)
        return base + d * (far + out)[:, None] + up * high[:, None]

    made = []
    tall = 0.041
    made.append(
        sheet(
            np.array([ring(-0.003, 0.001), ring(0, 0), ring(0.0012, 0.002), ring(0.0016, tall)]),
            NAVY,
            CLOTH,
            at,
            closed=True,
        )
    )
    for high in (0.0035, tall - 0.004):
        made.append(
            sheet(
                np.array(
                    [
                        ring(0.0016, high - 0.0014),
                        ring(0.0030, high - 0.0008),
                        ring(0.0030, high + 0.0008),
                        ring(0.0016, high + 0.0014),
                    ]
                ),
                (0.05, 0.075, 0.16),
                CLOTH,
                at,
                closed=True,
            )
        )
    # The white top: out over the band, up to a wired rim that stands higher in front, and nearly
    # flat inside it.
    rise = 0.017 + 0.027 * smooth(-0.7, 1, ahead)
    wide = 0.024 + 0.013 * np.sin(angle) ** 2 + 0.004 * smooth(0.2, -1, ahead)
    sag = 0.0011 * np.sin(angle * 9 + 0.7) + 0.0008 * np.sin(angle * 14)
    rings = [ring(0.0014, tall - 0.001)]
    for k in np.linspace(0.12, 1, 7):
        rings.append(
            ring(
                0.0016 + wide * (1 - (1 - k) ** 1.25) + sag * math.sin(k * np.pi),
                tall + rise * k**1.15,
            )
        )
    rim = tall + rise
    rings += [
        ring(wide + 0.0034, rim + 0.0012),
        ring(wide + 0.0030, rim + 0.0032),
        ring(wide + 0.0004, rim + 0.0040),
    ]
    top = base + up * (tall + 0.031)
    edge = rings[-1]
    for k in (0.90, 0.75, 0.55, 0.35, 0.15, 0.0):
        rings.append(
            top + (edge - top) * k + up * (0.0035 * (1 - k * k) - 0.0018 * math.sin(k * np.pi))
        )
    made.append(sheet(np.array(rings), WHITE, VINYL, at, closed=True))
    # The peak, from temple to temple.
    m, arc = 41, math.radians(67)
    b = np.linspace(-arc, arc, m)
    r0 = np.interp(b % (2 * np.pi), np.append(angle, 2 * np.pi), np.append(far, far[0]))
    e = np.sin(b)[:, None] * side + np.cos(b)[:, None] * forward
    reach = 0.054 * np.cos(b / arc * np.pi / 2) ** 0.62
    rows, under = [], []
    for k in np.linspace(0, 1, 7):
        drop = 0.60 * reach * k + 7.5 * (reach * k) ** 2 * 0.28 + 0.006 * (b / arc) ** 2 * 0
        g = base + e * (r0 + 0.0008 + reach * k)[:, None] + up * (0.0045 - drop)[:, None]
        rows.append(g)
        under.append(g - up * 0.0022)
    lip = (rows[-1] + under[-1]) / 2 + e * 0.0012
    made.append(sheet(np.array([*rows, lip]), BLACK, PATENT, at))
    made.append(sheet(np.array([lip, *under[::-1]]), (0.012, 0.03, 0.02), CLOTH, at))
    # The strap over the front of the band, and its buttons.
    b = np.linspace(-math.radians(70), math.radians(70), 41)
    r0 = np.interp(b % (2 * np.pi), np.append(angle, 2 * np.pi), np.append(far, far[0]))
    e = np.sin(b)[:, None] * side + np.cos(b)[:, None] * forward
    strap = lambda out, high: (
        base + e * (r0 + out)[:, None] + up * (high + 0.004 * (b / b[-1]) ** 2)[:, None]
    )  # noqa: E731
    made.append(
        sheet(
            np.array(
                [
                    strap(0.0014, 0.006),
                    strap(0.0044, 0.0065),
                    strap(0.0048, 0.0115),
                    strap(0.0044, 0.0165),
                    strap(0.0014, 0.017),
                ]
            )[:, ::-1],
            BLACK,
            PATENT,
            at,
        )
    )
    for t in (-1, 1):
        way = e[0 if t < 0 else -1]
        spot = strap(0.0040, 0.0115)[0 if t < 0 else -1]
        over = np.cross(up, way)
        made.append(
            slab(
                rounded(0.0135, 0.0135, 0.0067, 6),
                0.0042,
                GOLD,
                GILT,
                at,
                lambda o, h, way=way, spot=spot, over=over: (
                    spot + over * np.atleast_2d(o)[:, :1] + up * np.atleast_2d(o)[:, 1:2] + way * h
                ),
                0.002,
            )
        )
    # The badge, on the front between band and top.
    lean = unit(up * 0.93 + forward * 0.30)
    face = np.cross(side, lean)
    face = face if face @ forward > 0 else -face
    spot = base + forward * (far[0] + 0.0052) + up * 0.040

    def lift(o, h):
        o = np.atleast_2d(o)
        return spot + side * o[:, :1] + lean * o[:, 1:2] + face * (h - 1.5 * o[:, :1] ** 2)

    a = np.linspace(0, 2 * np.pi, 28, endpoint=False)
    made.append(
        slab(
            np.stack([np.cos(a) * 0.0185, np.sin(a) * 0.0225], 1),
            0.002,
            (0.05, 0.12, 0.34),
            CLOTH,
            at,
            lift,
            0.0008,
        )
    )
    for piece in crest(0.0215):
        made.append(slab(piece, 0.0034, GOLD, GILT, at, lambda o, h: lift(o, h + 0.001), 0.0012))
    return join(made), (base, forward, up, far)


def whistle(fig, cloth, mouth):
    """Between his lips, on a black cord that hangs to the left shoulder."""
    head = on("Bip01 Head")
    way = np.array([0, -0.97, -0.24])
    up = np.array([0, -0.24, 0.97])
    side = np.array([1.0, 0, 0])
    made = []

    # The mouthpiece, flat, and the round chamber behind it.
    def lift(o, h):
        o = np.atleast_2d(o)
        return mouth + way * o[:, :1] + up * o[:, 1:2] + side * h

    a = np.linspace(-0.35, 2 * np.pi - 1.15, 22)
    shape = np.concatenate(
        [
            [(-0.010, 0.0035), (-0.010, -0.0030)],
            np.stack([0.027 - 0.0115 * np.cos(a), -0.006 - 0.0115 * np.sin(a)], 1)[::1],
            [(0.021, 0.0055)],
        ]
    )
    hull = shape[np.argsort(np.arctan2(shape[:, 1] + 0.004, shape[:, 0] - 0.016))]
    for s in (-1, 1):
        made.append(
            slab(hull, 0.0072, BLACK, PLASTIC, head, lambda o, h, s=s: lift(o, s * h), 0.0016)
        )
    made.append(
        slab(
            rounded(0.006, 0.0045, 0.001, 2) + (0.0135, 0.0045),
            0.0050,
            (0.004, 0.004, 0.004),
            PLASTIC,
            head,
            lambda o, h: lift(o, h),
            0.0005,
        )
    )
    ring = mouth + way * 0.0395 - up * 0.008
    a = np.linspace(0, 2 * np.pi, 15)
    made.append(
        tube(
            ring + np.cos(a)[:, None] * way * 0.0045 + np.sin(a)[:, None] * up * 0.0045,
            0.0007,
            (0.6, 0.6, 0.6),
            GILT,
            head,
            6,
            False,
        )
    )
    # The cord. Its upper end goes with the head, the rest lies on the shirt.
    start = ring + way * 0.004 - up * 0.002
    path = [start, start + (0.004, -0.004, -0.045)]
    for x, z, off in (
        (0.022, 1.420, 0.016),
        (0.052, 1.372, 0.007),
        (0.092, 1.384, 0.005),
        (0.121, 1.430, 0.004),
    ):
        p, n = cloth.front(x, z)
        path.append(p + n * off)
    # Under the shoulder strap.
    for y in (-0.030, 0.004):
        path.append(cloth.ray((0.142, y, 1.9), (0, 0, -1))[0] + (0, 0, 0.0024 if y < 0 else 0.0010))
    line = curve(path, 60)

    def weigh(p):
        w, names = cloth.weigh(p)
        # Nearest place along the cord.
        k = np.array([np.argmin(np.linalg.norm(line - q, axis=1)) for q in p]) / (len(line) - 1)
        free = 1 - smooth(0.0, 0.42, k)
        w = np.concatenate([w * (1 - free)[:, None], np.zeros((len(p), 0))], 1)
        w[:, names.index("Bip01 Head")] += free
        return w, names

    made.append(tube(line, 0.0021, BLACK, CLOTH, weigh, 7))
    return made


def cut(part, f):
    """The same surface with its triangles cut where a value given at each of its points is nothing.
    Returns that, and which triangles lie where the value is more."""
    f = np.where(abs(f) < 1e-7, 1e-7, f)
    up = f[part.t] > 0
    count = up.sum(1)
    whole = (count == 0) | (count == 3)
    t, more = part.t[~whole], up[~whole]
    odd = more.sum(1) == 1
    alone = np.where(odd, more.argmax(1), (~more).argmax(1))
    a, b, c = (t[np.arange(len(t)), (alone + k) % 3] for k in range(3))
    edges = np.sort(np.concatenate([np.stack([a, b], 1), np.stack([a, c], 1)]), 1)
    edges, back = np.unique(edges, axis=0, return_inverse=True)
    back = back.reshape(-1) + len(part)
    ab, ac = back[: len(t)], back[len(t) :]
    i, j = edges.T
    k = (f[i] / (f[i] - f[j]))[:, None]
    mixed = lambda x: np.concatenate([x, x[i] + (x[j] - x[i]) * k])  # noqa: E731
    faces = np.concatenate(
        [part.t[whole], np.stack([a, ab, ac], 1), np.stack([ab, b, c], 1), np.stack([ab, c, ac], 1)]
    )
    side = np.concatenate([count[whole] == 3, odd, ~odd, ~odd])
    return Part(
        mixed(part.p),
        unit(mixed(part.n)),
        mixed(part.uv),
        faces,
        mixed(part.w),
        part.names,
        mixed(part.c),
    ), side


def welded(part):
    """The same surface without the seams of its picture."""
    _, first, same = np.unique(
        np.round(part.p * 20000).astype(int), axis=0, return_index=True, return_inverse=True
    )
    t = same.reshape(-1)[part.t]
    t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    return Part(
        part.p[first], part.n[first], part.uv[first], t, part.w[first], part.names, part.c[first]
    )


def eased(t, x, times, fixed=None):
    """Values at the points of a surface, each drawn towards its neighbours'."""
    pairs = np.concatenate(
        [t[:, (a, b)] for a, b in ((0, 1), (1, 2), (2, 0), (1, 0), (2, 1), (0, 2))]
    )
    many = np.maximum(np.bincount(pairs[:, 0], minlength=len(x)), 1)
    for _ in range(times):
        total = np.stack(
            [np.bincount(pairs[:, 0], x[pairs[:, 1], k], len(x)) for k in range(x.shape[1])], 1
        )
        y = 0.5 * x + 0.5 * total / many[:, None]
        x = y if fixed is None else np.where(fixed[:, None], x, y)
    return x


def rim(t):
    """The edges that only one triangle has, as that triangle goes round."""
    edges = np.concatenate([t[:, (0, 1)], t[:, (1, 2)], t[:, (2, 0)]])
    _, same, many = np.unique(np.sort(edges, 1), axis=0, return_inverse=True, return_counts=True)
    return edges[many[same.reshape(-1)] == 1]


def kdtree(points):
    tree = KDTree(len(points))
    for i, p in enumerate(points):
        tree.insert(p, i)
    tree.balance()
    return tree


LIME, SILVER, HEM = (0.60, 0.88, 0.04), (0.62, 0.64, 0.66), (0.30, 0.50, 0.03)


def letters(text, high, middle, on_):
    """Printed on the back: letters laid on a surface, seen from behind."""
    font = bpy.data.curves.new(text, "FONT")
    font.body, font.align_x, font.resolution_u = text, "CENTER", 3
    font.offset, font.space_character = 0.022, 1.08
    thing = bpy.data.objects.new(text, font)
    bpy.context.scene.collection.objects.link(thing)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(
        thing.evaluated_get(bpy.context.evaluated_depsgraph_get())
    )
    mesh.calc_loop_triangles()
    p = np.array([v.co[:] for v in mesh.vertices])
    p = p / 0.70 * high * (0.73, 1, 1)
    flat = Part(
        p,
        np.tile((0.0, 0.0, 1.0), (len(p), 1)),
        p[:, :2].copy(),
        np.array([tri.vertices[:] for tri in mesh.loop_triangles]),
        np.zeros((len(p), 1)),
        ["-"],
    )
    flat = welded(flat)
    for x in np.arange(-0.2, 0.2, 0.008):
        flat, _ = cut(flat, flat.p[:, 0] - x)
    tree, place, normal = on_.tree(), [], []
    for x, z, _ in flat.p:
        at, n, _, _ = tree.ray_cast((-x, 0.5, middle + z - high / 2), (0, -1, 0))
        place.append(np.array(at) + np.array(n) * 0.0011)
        normal.append(np.array(n))
    p, n = np.array(place), np.array(normal)
    t = flat.t
    face = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    t = np.where((face[:, 1] > 0)[:, None], t, t[:, ::-1])
    return Part(p, n, flat.uv, t, None, on_.names, np.tile((*NAVY, CLOTH), (len(p), 1)))


def vest(body, cloth, under):
    """What he pulls over in the dark: a yellow net waistcoat with silver bands."""
    trunk = 1 - body.weight(
        *[
            n
            for n in body.names
            if any(k in n for k in ("Arm", "Hand", "Elbow", "Fore", "Cuff", "Thigh", "Calf"))
        ]
    )
    z = body.p[:, 2]
    made = welded(
        body.only(
            ((trunk > 0.05) & (z > 0.985) & (z < 1.56) & (abs(body.p[:, 0]) < 0.30))[body.t].all(1)
        )
    )
    # Fine enough to hang evenly.
    for axis, first, last in ((0, -0.24, 0.24), (2, 1.00, 1.52)):
        for at in np.arange(first, last, 0.014):
            made, _ = cut(made, made.p[:, axis] - at)
    made = welded(made)
    border = np.isin(np.arange(len(made)), rim(made.t))
    p = eased(made.t, made.p, 26, border)
    n = normals(p, made.t)
    # A looser fit, over whatever is on the shirt.
    out = 0.008 + np.maximum(0, np.einsum("ij,ij->i", made.p - p, n))
    things = join(under).tree()
    for k in range(len(p)):
        hit = things.ray_cast(Vector(p[k] + n[k] * 0.05), Vector(-n[k]), 0.07)
        if hit[0] is not None:
            out[k] = max(out[k], 0.05 - hit[3] + 0.0055)
    high = out[:, None]
    for _ in range(4):
        high = np.maximum(eased(made.t, high, 3), out[:, None])
    p = p + n * eased(made.t, high, 2)
    # It hangs from the chest and the shoulder blades.
    made.p, made.n = p, normals(p, made.t)
    x, y, z = abs(p[:, 0]), p[:, 1], p[:, 2]
    arm = (
        np.interp(
            z,
            (1.235, 1.262, 1.285, 1.31, 1.34, 1.37, 1.41, 1.45),
            (0.30, 0.225, 0.192, 0.172, 0.161, 0.158, 0.163, 0.170),
        )
        - x
    )
    front, back = 1.375 + x * 1.42, 1.472 + x * x * 4.2
    neck = front + (back - front) * smooth(-0.03, 0.045, y) - z
    made, side = cut(made, np.minimum(arm, neck))
    made = made.only(side)
    made, side = cut(made, made.p[:, 2] - 1.036)
    made = made.only(side)
    # Only the largest piece: the collar has loose ones.
    group = np.arange(len(made))
    for _ in range(400):
        low = group[made.t].min(1)
        new = group.copy()
        for k in range(3):
            np.minimum.at(new, made.t[:, k], low)
        if (new == group).all():
            break
        group = new
    made = made.only(group[made.t[:, 0]] == np.bincount(group[made.t[:, 0]]).argmax())
    made.n = normals(made.p, made.t)
    # Bound at its edges, which turn in to the shirt.
    edge = rim(made.t)
    made.uv = np.stack([np.arctan2(made.p[:, 0], -made.p[:, 1]) * 0.15, made.p[:, 2]], 1)
    e = np.unique(edge)
    new = np.full(len(made), -1)
    new[e] = np.arange(len(e))
    a, b = new[edge].T
    k = len(e)
    n = made.n[e]
    bind = Part(
        np.concatenate([made.p[e], made.p[e] - made.n[e] * 0.009]),
        np.concatenate([n, n]),
        np.concatenate([made.uv[e]] * 2),
        np.concatenate([np.stack([b, a, a + k], 1), np.stack([b, a + k, b + k], 1)]),
        np.concatenate([made.w[e]] * 2),
        made.names,
        np.tile((*HEM, FILM), (2 * k, 1)),
    )
    tree = kdtree(made.p[e])
    far = np.array([tree.find(q)[2] for q in made.p])
    pieces = [bind]
    made.c = np.tile((*LIME, FILM), (len(made), 1))

    def painted(part, f, colour):
        part, side = cut(part, f(part))
        piece = part.only(side)
        piece.c[:, :3] = colour
        pieces.append(piece)
        return part.only(~side)

    made = painted(made, lambda q, f=0.007 - far: f, HEM)
    for level in (1.105, 1.215):
        made = painted(made, lambda q, level=level: 0.025 - abs(q.p[:, 2] - level), SILVER)
    made = painted(
        made, lambda q: np.minimum(0.0235 - abs(abs(q.p[:, 0]) - 0.1235), q.p[:, 2] - 1.24), SILVER
    )
    pieces.append(made)
    whole = join(pieces)
    for text, middle in (("TRAFFIC", 1.386), ("POLICE", 1.306)):
        print_ = letters(text, 0.047, middle, whole)
        near = kdtree(whole.p)
        print_.w = np.array([whole.w[near.find(q)[1]] for q in print_.p])
        pieces.append(print_)
    return join(pieces)


# --------------------------------------------------------------------------------------------------
# ------------- The file.


class Rigged(Glb):
    """A skeleton and the skins on it, in the engine's axes: y up, facing +z."""

    TURN = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float)

    def __init__(self, bones):
        """Bones as name -> (head, axes as columns, parent)."""
        super().__init__()
        self.names, self.global_ = [], []

        def visit(name):
            head, axes, parent = bones[name]
            self.names.append(name)
            m = np.eye(4)
            m[:3, :3], m[:3, 3] = self.TURN @ axes, self.TURN @ head
            self.global_.append(m)
            index = self.names.index(name)
            up = self.global_[self.names.index(parent)] if parent else np.eye(4)
            local = np.linalg.inv(up) @ m
            q = Matrix(local[:3, :3].tolist()).to_quaternion()
            kids = sorted(n for n in bones if bones[n][2] == name)
            node = dict(
                name=name,
                translation=[round(float(v), 7) for v in local[:3, 3]],
                rotation=[float(q.x), float(q.y), float(q.z), float(q.w)],
            )
            self.nodes.append(node)
            made = [visit(k) for k in kids]
            if made:
                node["children"] = made
            return index

        self.roots = [visit(n) for n in sorted(bones) if bones[n][2] is None]
        back = (
            np.array([np.linalg.inv(m).T for m in self.global_]).astype(np.float32).reshape(-1, 16)
        )
        self.binds = self._put(back, "MAT4", 5126, None)
        del self.views[-1]["target"]
        self.skinned, self.materials = [], []

    def skin(self, name, pieces):
        """One mesh from {material: part}."""
        prims = []
        for material, m in pieces.items():
            if not len(m.t):
                continue
            assert (m.w.sum(1) > 0).all(), f"{name} {material}: points without a bone"
            if material not in self.materials:
                self.materials.append(material)
            to = np.array([self.names.index(n) for n in m.names])
            order = np.argsort(-m.w, axis=1, kind="stable")[:, :4]
            w = np.take_along_axis(m.w, order, 1)
            w /= w.sum(1, keepdims=True)
            whole = np.round(w * 65535).astype(int)
            whole[:, 0] += 65535 - whole.sum(1)
            joints = np.where(whole > 0, to[order], 0)
            attr = dict(
                POSITION=self._put(
                    (m.p @ self.TURN.T).astype(np.float32), "VEC3", 5126, 34962, bounds=True
                ),
                NORMAL=self._put(unit(m.n @ self.TURN.T).astype(np.float32), "VEC3", 5126, 34962),
                TEXCOORD_0=self._put(
                    (m.uv * (1, -1) + (0, 1)).astype(np.float32), "VEC2", 5126, 34962
                ),
                COLOR_0=self._put(
                    np.round(np.clip(m.c, 0, 1) * 65535).astype(np.uint16),
                    "VEC4",
                    5123,
                    34962,
                    True,
                ),
                JOINTS_0=self._put(joints.astype(np.uint8), "VEC4", 5121, 34962),
                WEIGHTS_0=self._put(whole.astype(np.uint16), "VEC4", 5123, 34962, True),
            )
            index = self._put(m.t.astype(np.uint16).reshape(-1, 1), "SCALAR", 5123, 34963)
            prims.append(
                dict(attributes=attr, indices=index, material=self.materials.index(material))
            )
        self.meshes.append(dict(name=name, primitives=prims))
        self.nodes.append(dict(name=name, mesh=len(self.meshes) - 1, skin=0))
        self.skinned.append(len(self.nodes) - 1)

    def save(self, path):
        self.extra = dict(
            skins=[
                dict(
                    joints=list(range(len(self.names))),
                    inverseBindMatrices=self.binds,
                    skeleton=self.roots[0],
                )
            ],
            materials=[dict(name=n) for n in self.materials],
            scenes=[dict(nodes=self.roots + self.skinned)],
        )
        super().save(path)


def skeleton(fig, joints):
    """The cast's own bones, three to a finger, and the ones a sleeve needs."""
    bones = {n: v for n, v in fig.bones.items() if "Finger" not in n}
    for _, s in SIDES:
        tip = lambda n, s=s: f"Bip01 {s} {n}"  # noqa: E731
        for k in range(5):
            for end, before in (("", "Hand"), ("1", f"Finger{k}"), ("2", f"Finger{k}1")):
                name = tip(f"Finger{k}{end}")
                bones[name] = (*joints[name], tip(before))
        upper, fore = fig.bones[tip("UpperArm")], fig.bones[tip("Forearm")]
        for n in ("Shoulder", "UpperArm0", "UpperArm1"):
            bones[tip(n)] = (upper[0], upper[1], tip("Clavicle"))
        bones[tip("Elbow")] = (fore[0], fore[1], tip("UpperArm"))
        for n in ("ForeTwist", "Cuff"):
            bones[tip(n)] = (fore[0], fore[1], tip("Forearm"))
    return bones


FACES = ("Male_Adult_10", "Business_Male_02", "Male_Adult_07")


def build(root, folder):
    cast = os.path.join(root, "climbers", "city")
    fig = Figure(os.path.join(cast, "Business_Male_06.gltf"))
    body = clothes(fig)
    cloth = Cloth(body)
    kit = [*tie(cloth), *pockets(cloth), *shoulders(cloth), *shields(fig, cloth), *belt(cloth)]
    body, ends = cuffs(fig, body, cloth)
    kit += ends
    knit, joints = gloves(fig, os.path.join(root, "climbers", "hands", "hand.glb"))
    out = Rigged(skeleton(fig, joints))
    out.skin("Body", dict(uniform=body, kit=join(kit), gloves=knit))
    for i, name in enumerate(FACES):
        face = Figure(os.path.join(cast, name + ".gltf"))
        head = face.part("_head")
        hat, (base, forward, up, far) = cap(head)
        pieces = dict(kit=hat)
        # Under the cap nothing shows, and hair would come through it.
        for ending in ("_head", "_opacity"):
            if not any(m.name.endswith(ending) for m in face.skin.data.materials):
                continue
            part = head if ending == "_head" else face.part(ending)
            covered = (part.p - base) @ up > (0.012 if ending == "_head" else 0.002)
            q = (part.p - base) @ forward
            pieces[ending[1:] + str(i)] = part.only(
                ~covered[part.t].all(1) if ending == "_head" else ~covered[part.t].any(1)
            )
            assert q is not None
        lips = (face.bones["Bip01 MUpperLip"][0] + face.bones["Bip01 MBottomLip"][0]) / 2
        cord = whistle(fig, cloth, lips)
        if i == 0:
            out.skin("Vest", dict(kit=vest(body, cloth, kit + cord)))
        pieces["kit"] = join([hat, *cord])
        out.skin(f"Head{i}", pieces)
    out.save(os.path.join(folder, "officer.glb"))
    paint.uniform(body, cast, folder, SHIRT, NAVY)


if __name__ == "__main__":
    where = os.path.join(sys.argv[1], "police")
    os.makedirs(where, exist_ok=True)
    build(sys.argv[1], where)

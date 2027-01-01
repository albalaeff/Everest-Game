"""Builds godot/goods/ShopGoods.glb, the goods on the shelves of Kathmandu's shops.

    uv venv --python 3.13 .venv
    uv pip install --python .venv/bin/python bpy numpy scipy scikit-image
    .venv/bin/python bake.py ../../goods/ShopGoods.glb [name ...]

With names, only those goods are built again and the rest come from the last run (GOODS_CACHE).
"""

import importlib
import json
import os
import pickle
import struct
import sys
import traceback
from concurrent.futures import ProcessPoolExecutor

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
SHELVES = (
    "mountain grocery craft_food textiles paper_phones barber_butcher wear household works square"
).split()


def shelves():
    out = {}
    for name in SHELVES:
        if os.path.exists(os.path.join(HERE, name + ".py")):
            out.update(importlib.import_module(name).GOODS)
    return out


def openness(p, n, tris, all_p, hangs, reach, rays=44):
    """How much of the sky over each point the good itself, and the shelf under it, leave open."""
    import bpy  # noqa: F401 - brings mathutils along
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    v = all_p.tolist()
    f = tris.tolist()
    if not hangs:
        low, w = all_p[:, 1].min(), 3.0
        k = len(v)
        v += [[-w, low, -w], [w, low, -w], [w, low, w], [-w, low, w]]
        f += [[k, k + 1, k + 2], [k, k + 2, k + 3]]
    tree = BVHTree.FromPolygons(v, f)
    i = np.arange(rays) + 0.5
    r, a = np.sqrt(i / rays), i * 2.39996
    disc = np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / rays)], 1)
    side = np.cross(n, np.where(np.abs(n[:, :1]) < 0.9, [[1.0, 0, 0]], [[0, 1.0, 0]]))
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    up = np.cross(n, side)
    ways = (
        disc[None, :, :1] * side[:, None]
        + disc[None, :, 1:2] * up[:, None]
        + disc[None, :, 2:] * n[:, None]
    )
    start = p + n * 0.0006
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


def build(name):
    try:
        good = shelves()[name]()
    except Exception as e:
        raise RuntimeError(f"{name}: {traceback.format_exc()}") from e
    return model(good)


def model(good):
    """Bake one finished object for a stock library."""
    name = good.name
    if good.parts:
        base = np.cumsum([0] + [len(q["p"]) for q in good.parts])
        all_p = np.vstack([q["p"] for q in good.parts])
        solid = [
            q["t"] + b
            for q, b in zip(good.parts, base, strict=False)
            if not q["glass"] and not q.get("thin")
        ]
        tris = np.vstack(solid) if solid else np.zeros((0, 3), int)
    surfaces = []
    for glass in (False, True):
        chosen = [q for q in good.parts if q["glass"] == glass]
        if not chosen:
            continue
        p, n, uv, c, k = (np.vstack([q[a] for q in chosen]) for a in ("p", "n", "uv", "c", "k"))
        off = np.cumsum([0] + [len(q["p"]) for q in chosen])
        t = np.vstack([q["t"] + b for q, b in zip(chosen, off, strict=False)])
        # Points shared by neighbours of one surface need one answer.
        key = np.round(np.hstack([p * 2e4, n * 50])).astype(np.int64)
        _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
        open_ = (
            np.ones(len(p))
            if glass
            else openness(p[first], n[first], tris, all_p, good.hangs, good.reach)[back.ravel()]
        )
        surfaces.append((glass, p, n, uv, np.hstack([c, open_[:, None]]), k, t))
    # glTF is anticlockwise seen from outside, as the shapes here are.
    return name, surfaces


def far(surfaces):
    """What a plain block needs to pass for the good from across the street: its mean colour,
    how much of it is dyed, and its largest print."""
    from form import PRINT

    p, c, k, t = [], [], [], []
    base = 0
    for _glass, q, _n, _uv, colour, kind, tris in surfaces:
        p.append(q), c.append(colour), k.append(kind), t.append(tris + base)
        base += len(q)
    p, c, k, t = map(np.vstack, (p, c, k, t))
    area = np.linalg.norm(np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]), axis=1)
    first = t[:, 0]
    prints = np.round(k[first, 1]).astype(int)
    sizes = {int(f): float(area[prints == f].sum()) for f in set(prints[prints > 0])}
    # A packaged item has two distinct covers. At distance retain the front
    # even if the crimp, flaps and sides reduce its share of the total area.
    front = PRINT["parcel"] + 1
    best = front if front in sizes else max(sizes, key=sizes.get, default=0)
    open_ = c[first, 3:]
    mean = ((c[first, :3] * (0.45 + 0.55 * open_)) * area[:, None]).sum(0) / area.sum()
    return dict(
        colour=[round(float(x), 3) for x in mean],
        dyed=round(float(area[(k[first, 0] + 0.1) % 1 > 0.3].sum() / area.sum()), 3),
        family=best if best == front or sizes.get(best, 0) > 0.25 * area.sum() else 0,
    )


def write(path, goods):
    blob, views, access, meshes, nodes = bytearray(), [], [], [], []

    def put(data, kind, comp, target, norm=False, bounds=False):
        while len(blob) % 4:
            blob.append(0)
        views.append(dict(buffer=0, byteOffset=len(blob), byteLength=data.nbytes, target=target))
        a = dict(bufferView=len(views) - 1, componentType=comp, count=len(data), type=kind)
        if norm:
            a["normalized"] = True
        if bounds:
            a.update(min=data.min(0).tolist(), max=data.max(0).tolist())
        blob.extend(data.tobytes())
        access.append(a)
        return len(access) - 1

    total = 0
    for name, surfaces in sorted(goods.items()):
        prims = []
        for glass, p, n, uv, c, k, t in surfaces:
            total += len(t)
            f = np.float32
            attr = dict(
                POSITION=put(p.astype(f), "VEC3", 5126, 34962, bounds=True),
                NORMAL=put(n.astype(f), "VEC3", 5126, 34962),
                TEXCOORD_0=put(uv.astype(f), "VEC2", 5126, 34962),
                TEXCOORD_1=put(k.astype(f), "VEC2", 5126, 34962),
                COLOR_0=put(np.round(c * 255).astype(np.uint8), "VEC4", 5121, 34962, norm=True),
            )
            wide = len(p) > 65535
            idx = put(
                t.astype(np.uint32 if wide else np.uint16).reshape(-1, 1),
                "SCALAR",
                5125 if wide else 5123,
                34963,
            )
            prims.append(dict(attributes=attr, indices=idx, material=int(glass)))
        meshes.append(dict(name=name, primitives=prims))
        nodes.append(dict(name=name, mesh=len(meshes) - 1, extras=far(surfaces)))
    doc = dict(
        asset=dict(version="2.0", generator="everest shop goods"),
        scene=0,
        scenes=[dict(nodes=list(range(len(nodes))))],
        nodes=nodes,
        meshes=meshes,
        materials=[dict(name="Goods"), dict(name="Glass")],
        accessors=access,
        bufferViews=views,
        buffers=[dict(byteLength=len(blob))],
    )
    head = json.dumps(doc, separators=(",", ":")).encode()
    head += b" " * (-len(head) % 4)
    blob += b"\0" * (-len(blob) % 4)
    with open(path, "wb") as out:
        out.write(struct.pack("<III", 0x46546C67, 2, 28 + len(head) + len(blob)))
        out.write(struct.pack("<II", len(head), 0x4E4F534A) + head)
        out.write(struct.pack("<II", len(blob), 0x004E4942) + blob)
    print(f"{len(goods)} goods, {total} triangles, {os.path.getsize(path) / 1e6:.1f} MB")


def main():
    path, names = sys.argv[1], sys.argv[2:]
    every = shelves()
    cache = os.environ.get("GOODS_CACHE", "/tmp/shop-goods")
    os.makedirs(cache, exist_ok=True)
    wanted = names or list(every)
    with ProcessPoolExecutor(os.cpu_count()) as pool:
        for name, surfaces in pool.map(build, wanted):
            with open(os.path.join(cache, name), "wb") as f:
                pickle.dump(surfaces, f)
            print(f"  {name}: {sum(len(q[6]) for q in surfaces)}")
    goods = {}
    for name in every:
        with open(os.path.join(cache, name), "rb") as f:
            goods[name] = pickle.load(f)
    write(path, goods)


if __name__ == "__main__":
    main()

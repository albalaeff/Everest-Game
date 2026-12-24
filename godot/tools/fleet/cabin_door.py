"""Takes the lining of the driver's door out of Cabin.glb's one Interior, so that it swings with
the door (src/Kathmandu/DriverDoor.cs). Run once on the cabin as drawn in Blender; a cabin that has
its DoorTrim already is left as it is.

.venv/bin/python cabin_door.py ../../vehicles/Cabin.glb
"""

import json
import struct
import sys

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

TYPES = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}
WIDTH = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)
# From the cabin's origin 0.67 m over the road: the lining lies beyond the first, under the second,
# and the long panel that both doors share is cut between the two.
INNER, BELT, FRONT, REAR = 0.75, 0.40, 0.322, 0.340
# The skin comes in as far as 0.966 between the wheels: the lining stops short of it.
OUTER = 0.945


def read(path):
    with open(path, "rb") as f:
        data = f.read()
    size = struct.unpack("<I", data[12:16])[0]
    doc, blob = json.loads(data[20 : 20 + size]), data[28 + size :]

    def get(i):
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        kind, wide = TYPES[a["componentType"]], WIDTH[a["type"]]
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(blob, kind, a["count"] * wide, start).reshape(-1, wide)

    out = {}
    for node in doc["nodes"]:
        (one,) = doc["meshes"][node["mesh"]]["primitives"]
        out[node["name"]] = {k: get(i) for k, i in one["attributes"].items()} | {
            "t": get(one["indices"]).reshape(-1, 3).astype(np.int64)
        }
    return out


def write(path, meshes):
    blob, views, access, drawn, nodes = bytearray(), [], [], [], []

    def put(a, target):
        while len(blob) % 4:
            blob.append(0)
        views.append(dict(buffer=0, byteOffset=len(blob), byteLength=int(a.nbytes), target=target))
        kind = next(k for k, v in TYPES.items() if v == a.dtype.type)
        wide = next(k for k, v in WIDTH.items() if v == a.shape[1])
        entry = dict(bufferView=len(views) - 1, componentType=kind, count=len(a), type=wide)
        if wide == "VEC4":
            entry["normalized"] = True
        if wide == "VEC3":
            entry.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        blob.extend(a.tobytes())
        access.append(entry)
        return len(access) - 1

    for name, m in meshes.items():
        attributes = {k: put(v, 34962) for k, v in m.items() if k != "t"}
        kind = np.uint32 if len(m["POSITION"]) > 65535 else np.uint16
        indices = put(m["t"].astype(kind).reshape(-1, 1), 34963)
        nodes.append(dict(name=name, mesh=len(drawn)))
        drawn.append(dict(name=name, primitives=[dict(attributes=attributes, indices=indices)]))
    doc = dict(
        asset=dict(version="2.0", generator="everest cabin"),
        scene=0,
        scenes=[dict(nodes=list(range(len(nodes))))],
        nodes=nodes,
        meshes=drawn,
        accessors=access,
        bufferViews=views,
        buffers=[dict(byteLength=len(blob) + -len(blob) % 4)],
    )
    head = json.dumps(doc, separators=(",", ":")).encode()
    head += b" " * (-len(head) % 4)
    blob += b"\0" * (-len(blob) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(head) + len(blob)))
        f.write(struct.pack("<II", len(head), 0x4E4F534A) + head)
        f.write(struct.pack("<II", len(blob), 0x004E4942) + blob)


def picked(m, which):
    used, back = np.unique(m["t"][which], return_inverse=True)
    return {k: v[used] for k, v in m.items() if k != "t"} | {"t": back.reshape(-1, 3)}


def joined(parts):
    base = np.cumsum([0] + [len(p["POSITION"]) for p in parts])
    out = {k: np.vstack([p[k] for p in parts]) for k in parts[0] if k != "t"}
    return out | {
        "t": np.vstack([p["t"] + b for p, b in zip(parts, base, strict=False)]).astype(np.int64)
    }


def squeezed(m, z, front):
    """The end of a long panel moved to z, its rounded edge with it."""
    p = m["POSITION"].copy()
    end = p[:, 2].max() if front else p[:, 2].min()
    near = np.abs(p[:, 2] - end) < 0.1
    p[near, 2] += z - end
    return m | {"POSITION": p}


def main(path):
    cabin = read(path)
    if "DoorTrim" in cabin:
        return
    whole = cabin["Interior"]
    whole["POSITION"] = np.clip(whole["POSITION"], [-OUTER, -9, -9], [OUTER, 9, 9]).astype(
        np.float32
    )
    p, t = whole["POSITION"], whole["t"]
    # Pieces hang together by their places: every flat face has corners of its own.
    _, spot = np.unique(np.round(p * 5000).astype(int), axis=0, return_inverse=True)
    spot = spot.ravel()
    edges = spot[t][:, [0, 1, 1, 2]].reshape(-1, 2)
    many = spot.max() + 1
    links = coo_matrix((np.ones(len(edges)), (edges[:, 0], edges[:, 1])), (many, many))
    piece = connected_components(links, directed=False)[1][spot]
    door, stays = [], []
    for i in np.unique(piece):
        q = p[piece == i]
        mine = piece[t[:, 0]] == i
        low, high = q.min(0), q.max(0)
        if low[0] < INNER or high[1] > BELT or high[2] < -0.5:
            stays.append(picked(whole, mine))
        elif high[2] <= FRONT:
            door.append(picked(whole, mine))
        else:
            both = picked(whole, mine)
            door.append(squeezed(both, FRONT, True))
            stays.append(squeezed(both, REAR, False))
    write(path, {"Hub": cabin["Hub"], "Interior": joined(stays), "DoorTrim": joined(door)})
    print(f"{len(door)} pieces go with the door")


if __name__ == "__main__":
    main(sys.argv[1])

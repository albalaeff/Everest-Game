"""Check the baked solids and glass. Usage: python check_jars.py ShopGoods.glb"""

import json
import struct
import sys
from collections import Counter
from pathlib import Path


def check(path):
    data = Path(path).read_bytes()
    size = struct.unpack_from("<I", data, 12)[0]
    doc = json.loads(data[20 : 20 + size])
    blob = memoryview(data)[28 + size :]

    def array(index):
        acc = doc["accessors"][index]
        view = doc["bufferViews"][acc["bufferView"]]
        start = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
        fmt = {5126: "fff", 5123: "H", 5125: "I"}[acc["componentType"]]
        return struct.iter_unpack("<" + fmt, blob[start : start + view["byteLength"]])

    meshes = {m["name"]: m["primitives"] for m in doc["meshes"]}
    # The glazing, price cards and flat wall prints are fittings. Judge the
    # merchandise at its finest level, before Godot generates distant levels.
    counts = {
        name: sum(doc["accessors"][p["indices"]]["count"] // 3 for p in surfaces)
        for name, surfaces in meshes.items()
        if name not in {"pane", "poster", "tile_panel", "price_card"}
    }
    print("Products:", len(counts), "minimum triangles:", min(counts.values()))
    if len(counts) < 250 or min(counts.values()) < 1000:
        raise ValueError(f"Missing or simplified stock: {sorted(counts, key=counts.get)[:5]}")

    # The exporter intentionally separates the normals at sharp edges. Join
    # positions to one micrometre and require exactly one opposite half-edge.
    for name in ("jar_big", "jar_label"):
        materials = {doc["materials"][p["material"]]["name"] for p in meshes[name]}
        if materials != ({"Glass", "Goods"} if name == "jar_big" else {"Goods"}):
            raise ValueError(f"Missing jar material on {name}: {materials}")
        for surface in meshes[name]:
            points = [
                tuple(round(x * 1e6) for x in p) for p in array(surface["attributes"]["POSITION"])
            ]
            indices = [i for (i,) in array(surface["indices"])]
            edges = Counter()
            for j in range(0, len(indices), 3):
                a, b, c = (points[i] for i in indices[j : j + 3])
                edges.update(((a, b), (b, c), (c, a)))
            leaks = [(a, b) for (a, b), count in edges.items() if count != 1 or edges[b, a] != 1]
            label = doc["materials"][surface["material"]]["name"]
            print(name, label, len(indices) // 3, "triangles,", len(leaks), "open edges")
            if leaks:
                raise ValueError(f"{name} {label}: open seam in micrometres {leaks[0]}")


if __name__ == "__main__":
    check(sys.argv[1])

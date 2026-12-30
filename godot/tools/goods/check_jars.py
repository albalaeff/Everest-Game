"""Check the baked solids and glass. Usage: python check_jars.py ShopGoods.glb"""

import json
import struct
import sys
from collections import Counter
from pathlib import Path


def read(path):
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
    print("Library:", len(meshes), "models")
    for name in ("jar_big", "jar_label"):
        for surface in meshes[name]:
            points = [
                tuple(round(x * 1e6) for x in p) for p in array(surface["attributes"]["POSITION"])
            ]
            indices = [i for (i,) in array(surface["indices"])]
            edges = Counter()
            for j in range(0, len(indices), 3):
                a, b, c = (points[i] for i in indices[j : j + 3])
                edges.update(((a, b), (b, c), (c, a)))
            leaks = [(a, b) for (a, b), count in edges.items() if count != edges[b, a]]
            label = doc["materials"][surface["material"]]["name"]
            print(name, label, len(indices) // 3, "triangles,", len(leaks), "open edges")
            if leaks:
                raise ValueError(f"{name} {label}: open seam in micrometres {leaks[0]}")


if __name__ == "__main__":
    read(sys.argv[1])

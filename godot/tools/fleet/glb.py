"""Writes the fleet's meshes as binary glTF, in the layout vehicle_body.gdshader reads.

COLOR_0 is an sRGB colour with how open the point lies in its alpha, TEXCOORD_0 the place in the
printed atlas (or metres along a part), TEXCOORD_1 what the point is made of and a number of its
own. A node without a mesh marks a place: a hub, a seat, a lamp.
"""

import json
import struct

import numpy as np


class Glb:
    def __init__(self):
        self.blob, self.views, self.access, self.meshes, self.nodes = bytearray(), [], [], [], []
        self.extra = {}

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

    def mesh(self, name, m, at=(0, 0, 0)):
        """A drawn part: a dict of p, n, uv, k, c (with openness) and t, centred on ``at``."""
        f = np.float32
        at = np.asarray(at, float)
        attr = dict(
            POSITION=self._put((m["p"] - at).astype(f), "VEC3", 5126, 34962, bounds=True),
            NORMAL=self._put(m["n"].astype(f), "VEC3", 5126, 34962),
            TEXCOORD_0=self._put(m["uv"].astype(f), "VEC2", 5126, 34962),
            TEXCOORD_1=self._put(m["k"].astype(f), "VEC2", 5126, 34962),
            COLOR_0=self._put(
                np.round(np.clip(m["c"], 0, 1) * 255).astype(np.uint8), "VEC4", 5121, 34962, True
            ),
        )
        wide = len(m["p"]) > 65535
        index = m["t"].astype(np.uint32 if wide else np.uint16).reshape(-1, 1)
        i = self._put(index, "SCALAR", 5125 if wide else 5123, 34963)
        self.meshes.append(dict(name=name, primitives=[dict(attributes=attr, indices=i)]))
        node = dict(name=name, mesh=len(self.meshes) - 1)
        if np.any(at):
            node["translation"] = at.tolist()
        self.nodes.append(node)

    def place(self, name, at):
        self.nodes.append(dict(name=name, translation=[float(v) for v in at]))

    def save(self, path):
        doc = dict(
            asset=dict(version="2.0", generator="everest fleet"),
            scene=0,
            scenes=[dict(nodes=list(range(len(self.nodes))))],
            nodes=self.nodes,
            meshes=self.meshes,
            accessors=self.access,
            bufferViews=self.views,
            buffers=[dict(byteLength=len(self.blob) + -len(self.blob) % 4)],
        )
        doc.update(self.extra)
        head = json.dumps(doc, separators=(",", ":")).encode()
        head += b" " * (-len(head) % 4)
        blob = self.blob + b"\0" * (-len(self.blob) % 4)
        with open(path, "wb") as out:
            out.write(struct.pack("<III", 0x46546C67, 2, 28 + len(head) + len(blob)))
            out.write(struct.pack("<II", len(head), 0x4E4F534A) + head)
            out.write(struct.pack("<II", len(blob), 0x004E4942) + blob)

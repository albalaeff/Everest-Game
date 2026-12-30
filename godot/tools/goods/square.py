"""What the shops round the Boudhanath Stupa sell: small figures, bells, beads and prayer flags."""

import json
import os
import struct

import numpy as np
from craft_food import BRASS, wall
from form import Good, curve, rgb

FIGURES = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../boudha/figures")
KINDS = {5123: np.uint16, 5125: np.uint32, 5126: np.float32}


def cast(name, statue, high, value=0.0):
    """One of the statue makers' figures (tools/boudha/buddhas.py) as it comes small, in brass."""

    def good():
        with open(os.path.join(FIGURES, statue + ".glb"), "rb") as file:
            data = file.read()
        size = struct.unpack("<I", data[12:16])[0]
        doc, blob = json.loads(data[20 : 20 + size]), data[28 + size :]

        def read(i):
            a = doc["accessors"][i]
            view = doc["bufferViews"][a["bufferView"]]
            wide = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
            start = view.get("byteOffset", 0) + a.get("byteOffset", 0)
            out = np.frombuffer(blob, KINDS[a["componentType"]], a["count"] * wide, start)
            return out.reshape(-1, wide)

        node = next(n for n in doc["nodes"] if n["name"] == statue + "_0")
        mesh = doc["meshes"][node["mesh"]]["primitives"][0]
        p, n, uv = (read(mesh["attributes"][a]) for a in ("POSITION", "NORMAL", "TEXCOORD_0"))
        p = p.astype(float)
        p[:, 1] -= p[:, 1].min()
        g = Good(name, reach=0.02)
        scale = high / p[:, 1].max()
        g.add(p * scale, n, uv, read(mesh["indices"]), "ffffff", "brass", dye=True, value=value)
        return g

    good.__name__ = name
    return good


def bell():
    """A priest's bell, and the thunderbolt that goes with it lying before it."""
    g = Good("bell", reach=0.03)
    g.at(0, 0, -0.018)
    g.lathe(
        wall(
            [
                (0.047, 0),
                (0.0485, 0.004),
                (0.046, 0.012),
                (0.0435, 0.024),
                (0.0445, 0.028),
                (0.0425, 0.032),
                (0.037, 0.05),
                (0.034, 0.064),
                (0.035, 0.068),
                (0.031, 0.076),
                (0.02, 0.086),
                (0.009, 0.089),
            ],
            0.0025,
        ),
        BRASS,
        "brass",
        seg=36,
        bend=60,
    )
    g.at(0, 0.086, -0.018).lathe(
        [
            (0.0001, 0),
            (0.013, 0.001),
            (0.014, 0.005),
            (0.008, 0.009),
            (0.0095, 0.018),
            (0.011, 0.028),
            (0.0085, 0.036),
            (0.013, 0.04),
            (0.0125, 0.044),
            (0.006, 0.048),
            (0.0001, 0.05),
        ],
        BRASS,
        "brass",
        seg=20,
        bend=60,
    )

    def prongs(way):
        """Five that spring from a lotus and meet again."""
        for a in np.arange(4) * np.pi / 2 + np.pi / 4:
            line = curve(
                [(0.0, 0), (0.007, 0.004), (0.0105, 0.013), (0.0075, 0.023), (0.0008, 0.0285)], 10
            )
            r = np.interp(np.linspace(0, 1, 10), [0, 0.3, 0.75, 1], [0.0032, 0.0028, 0.0024, 0.001])
            at = [(x * np.cos(a), way * y, x * np.sin(a)) for x, y in line[:, :2]]
            g.tube(at, r, BRASS, "brass", sides=6)
        g.tube(
            [(0, 0, 0), (0, way * 0.015, 0), (0, way * 0.031, 0)],
            [0.0035, 0.0026, 0.0008],
            BRASS,
            "brass",
            sides=6,
        )

    g.at(0, 0.134, -0.018)
    prongs(1)
    # The thunderbolt lies on its side.
    for way in (1, -1):
        g.at(0, 0.0125, 0.052, rz=-83 * way, ry=8)
        g.tube(
            [(0, 0, 0), (0, 0.008, 0), (0, 0.0085, 0), (0, 0.017, 0), (0, 0.0215, 0)],
            [0.0105, 0.0085, 0.0055, 0.0115, 0.0055],
            BRASS,
            "brass",
            sides=14,
        )
        g.at(0.0215 * way, 0.0125, 0.052, rz=-83 * way, ry=8)
        prongs(1)
    return g.at()


def mala():
    """A string of a hundred and eight beads on a nail, for counting prayers: a larger one and a
    tassel at the foot."""
    g = Good("mala", hangs=True, reach=0.015)
    line = curve(
        [
            (0, -0.004, 0.004),
            (-0.016, -0.09, 0.005),
            (-0.030, -0.24, 0.006),
            (-0.026, -0.35, 0.007),
            (0, -0.398, 0.008),
            (0.026, -0.35, 0.007),
            (0.030, -0.24, 0.006),
            (0.016, -0.09, 0.005),
            (0, -0.004, 0.004),
        ],
        400,
    )
    way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    at = np.stack(
        [np.interp((np.arange(108) + 0.5) / 108 * way[-1], way, line[:, k]) for k in range(3)], 1
    )
    r = way[-1] / 108 / 2
    for i, p in enumerate(at):
        marker = i % 27 == 13
        big = r * (1.25 if marker else 1.0)
        g.at(*(p - [0, big, 0])).ball(
            big,
            big * 0.97,
            big,
            "b5382a" if marker else "ffffff",
            "glaze" if marker else "wood",
            6,
            4,
            dye=not marker,
        )
    g.at(0, -0.4225, 0.008).ball(0.0085, 0.0105, 0.0085, "ffffff", "wood", 10, 7, dye=True)
    g.at(0, -0.421, 0.008).lathe(
        [(0.0045, 0), (0.0062, -0.006), (0.0068, -0.03), (0.0085, -0.062), (0.0001, -0.063)][::-1],
        "a3231a",
        "cloth",
        seg=12,
    )
    return g.at()


def flags_hang():
    """Strings of prayer flags hung up for sale, leaf over leaf in the order of the elements."""
    g = Good("flags_hang", hangs=True, reach=0.06)
    ink = rgb("23243a")
    colours = ["2459a8", "efebe0", "b9261f", "2c8b4a", "e2b120"]
    for k in range(10):
        c = rgb(colours[k % 5])
        lean = 0.035 * np.sin(k * 2.4)

        def leaf(u, v, k=k, lean=lean):
            # Each hangs from the string at its top and stands a little off the one under it.
            x = (u - 0.5) * (0.20 - 0.008 * np.sin(v * 3 + k)) + lean * v * 0.6
            y = -0.095 * k - 0.19 * v + 0.006 * np.sin(u * 7 + k)
            z = (
                0.008
                + 0.004 * (k % 2)
                + 0.028 * np.sin(np.pi * 0.62 * v)
                + 0.006 * np.sin(u * 9 + k * 1.7) * v
            )
            return x, y, z

        def printed(p, _n, uv, c=c):
            # The block leaves a frame, a horse in the middle and lines of prayer round it.
            u, v = uv[:, 0], 1 - uv[:, 1]
            inside = (np.abs(u - 0.5) < 0.38) & (np.abs(v - 0.54) < 0.36)
            horse = ((u - 0.5) / 0.15) ** 2 + ((v - 0.54) / 0.13) ** 2 < 1
            ground = np.where(horse[:, None], 0.62, np.where(inside[:, None], 0.36, 0.0))
            return np.tile(c, (len(p), 1)) * (1 - ground) + ink * ground

        g.sheet(leaf, 13, 9, printed, "cloth", both=True)
    g.at().tube(
        [(0.0, 0.0, 0.004), (0.004, -0.45, 0.004), (0.0, -1.0, 0.006)],
        0.0022,
        "efebe0",
        "cloth",
        sides=5,
    )
    return g


def khata():
    """White silk scarves over a bar, their fringes knotted: one is laid on every shrine."""
    g = Good("khata", hangs=True, reach=0.06)
    for k, (x, long, wide) in enumerate(((-0.055, 0.93, 0.15), (0.06, 0.80, 0.14))):

        def fall(u, v, k=k, x=x, long=long, wide=wide):
            # Gathered where it goes over the bar, and wider at its foot.
            across = (u - 0.5) * wide * (0.72 + 0.28 * v) + x + 0.008 * np.sin(v * 5 + k * 2)
            pleat = 0.0085 * np.sin(u * 2 * np.pi * 3.5 + k) * (1 - 0.35 * v)
            return across, 0.004 - long * v, 0.017 + 0.012 * k + pleat + 0.006 * np.sin(v * 4 + k)

        def silk(p, _n, uv):
            # Figured with a pale pattern in the weave, and a band above the fringe.
            v = 1 - uv[:, 1]
            band = (v > 0.86) & (v < 0.90) | (v > 0.93) & (v < 0.945)
            return np.where(band[:, None], rgb("e2cf9c"), rgb("f7f2e4"))

        g.sheet(fall, 26, 16, silk, "cloth", both=True, value=900)
        for u in np.linspace(0.02, 0.98, 15):
            x0, y0, z0 = fall(np.array(u), np.array(1.0))
            line = [(x0, y0, z0), (x0 + 0.003, y0 - 0.03, z0), (x0 - 0.002, y0 - 0.055, z0)]
            g.tube(line, [0.0016, 0.002, 0.0009], "f3ecd9", "cloth", sides=4, caps=False)
    return g


GOODS = {
    f.__name__: f
    for f in (
        cast("buddha", "shakya", 0.158),
        cast("buddha_halo", "amitabha", 0.176),
        cast("buddha_giving", "painted", 0.160),
        cast("buddha_teaching", "teaching", 0.164),
        bell, mala, flags_hang, khata,
    )
}  # fmt: skip

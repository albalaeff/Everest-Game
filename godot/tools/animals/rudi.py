"""Rudi, after the Blenheim Cavalier. Run build.py ../../animals rudi after dog.

Start from the same articulated skin as Kathmandu's dogs. The open mouth, eyes
and lid rims have to stay registered at every resolution, even mid-blink.
"""

import os
import struct

import numpy as np
from dog import dog
from hide import KINDS, smooth, unit, write
from scipy.spatial import cKDTree


def topology(folder, h):
    """Reuse the dog's simplification. Match across UV seams by position AND island."""
    tree = cKDTree(np.c_[h.p, h.uv])
    with open(os.path.join(folder, "dog.hide"), "rb") as f:
        magic, joints = struct.unpack("<4si", f.read(8))
        if magic != b"HIDE":
            raise ValueError("Missing street dog")
        for _ in range(joints):
            f.read(f.read(1)[0] + 14)
        count = struct.unpack("<i", f.read(4))[0]
        for _ in range(count):
            n, faces = struct.unpack("<ii", f.read(8))
            points = np.fromfile(f, "<f4", n * 3).reshape(n, 3)
            f.seek(n * 24, 1)
            uv = np.fromfile(f, "<f4", n * 2).reshape(n, 2)
            f.seek(n * 12, 1)
            corners = np.fromfile(f, "<u2", faces * 3).reshape(-1, 3)
            gap, idx = tree.query(np.c_[points, uv])
            if gap.max() > 1e-5:
                raise ValueError("Rebuild dog.hide with the same dog.py before making Rudi")
            yield idx[corners]


def face(p, jaw=0):
    """Shape the skull, eye sockets, stop and lips in a single continuous skin."""
    x, y, z = p.T
    out, f = abs(x), -z
    dome = smooth(0.699, 0.742, y) * smooth(0.407, 0.361, f)
    crown = smooth(0.712, 0.747, y) * smooth(0.392, 0.35, f)
    # Bring the brow forward. Round it over the temples and across the
    # forehead, keeping the slight hollow where the blaze meets the stop.
    centre = smooth(0.059, 0, out)
    high = y + 0.019 * dome + 0.018 * crown * centre
    high -= 0.018 * smooth(0.669, 0.620, y)
    # Carry the bridge forward from the stop, leaving the eye sockets in place.
    ahead = f + 0.003 * smooth(0.23, 0.34, f) - 0.025 * smooth(0.368, 0.464, f)
    ahead += (0.009 + 0.006 * centre) * dome * smooth(0.265, 0.350, f)
    wide = x * (1.85 + 0.074 * dome - 0.25 * smooth(0.363, 0.420, f))
    # Carry the skin surrounding the lids with the globes, easing the orbit
    # into the cheek. A shallower socket opening keeps the lower lids in view.
    a, b, c = out - 0.0255, y - 0.704, f - 0.3585
    near = smooth(0.042, 0.012, np.sqrt(a * a + b * b + c * c))
    angle = 0.272
    projected = 0.0445 + 1.65 * (np.cos(angle) * a - np.sin(angle) * c)
    wide += near * smooth(0, 0.013, out) * (np.sign(x) * projected - wide)
    high += near * (0.698 + 1.72 * b - 0.042 * a - high)
    ahead += near * (0.362 + 1.61 * (np.cos(angle) * c + np.sin(angle) * a) - ahead)
    # Fill the cheek below the eye and round the bridge into the nose.
    cheek = smooth(0.356, 0.397, f) * smooth(0.453, 0.421, f)
    wide += x * 0.16 * cheek * np.exp(-(((y - 0.657) / 0.030) ** 2))
    high += 0.004 * cheek * smooth(0.662, 0.685, y) * centre
    # Give each whisker pad a convex profile below the nose. Roll the
    # surface under at the lip instead of tapering back towards the jaw.
    front = smooth(0.375, 0.428, f)
    jowl = front * smooth(0.676, 0.643, y) * (1 - jaw)
    pad = np.exp(-(((out - 0.013) / 0.015) ** 2))
    roll = np.exp(-(((y - 0.644) / 0.011) ** 2))
    ahead += jowl * (0.004 + 0.004 * pad + roll * (0.005 + 0.006 * pad))
    high -= jowl * (0.009 + 0.003 * smooth(0.002, 0.017, out))
    wide += x * jowl * (0.055 + 0.11 * roll)
    # Keep the lower rim nearly level along the incisors. Round the chin
    # underneath it and set the sides back inside the loose upper lips.
    chin = jaw * front * smooth(0.656, 0.635, y)
    high -= chin * (0.006 + 0.001 * smooth(0.006, 0.021, out))
    ahead += chin * (0.004 + 0.006 * smooth(0.024, 0.001, out))
    wide += x * chin * 0.045
    high -= 0.005 * smooth(0.644, 0.620, y) * smooth(0.361, 0.405, f)
    # The nose has a broad, oval base. Keep the wings low so the lower
    # edge curves continuously from the septum up around each nostril.
    leather = smooth(0.426, 0.454, f) * smooth(0.636, 0.657, y)
    lower = smooth(0.669, 0.659, y)
    wide += x * leather * (0.14 + 0.42 * lower)
    top = 0.662 + 1.50 * (y - 0.668)
    top += lower * (0.006 * smooth(0.001, 0.011, out) - 0.0018)
    top -= 0.001 * smooth(0.007, 0.015, out) * smooth(0.677, 0.667, y)
    high += (top - high) * leather
    # Turn the underside back into the philtrum. Project the nose itself
    # clear of the white hairs below, even with the head tipped upward.
    tip = smooth(0.453, 0.465, f) * smooth(0.652, 0.668, y)
    ahead += leather * (0.004 + 0.013 * smooth(0.647, 0.665, y) + 0.004 * tip)
    # Match the shaded nares in beast.gdshader, including their sloping
    # walls and the central groove running down to the upper lip.
    offset = high - 0.661
    r = np.hypot((abs(wide) - 0.0124 + 0.21 * offset) / 0.0061, offset / 0.0064)
    ahead -= leather * (
        0.0045 * smooth(1.22, 0.25, r)
        + 0.0016 * smooth(0.003, 0, abs(wide)) * smooth(0.670, 0.651, high)
    )
    return np.c_[wide, high, -ahead]


def hanging_ear(h, names, side, sign):
    """A pendant leather with a broad, softly scalloped end and a folded root."""
    rows, sides = 32, 40
    t, a = np.meshgrid(
        np.linspace(0, 1, rows + 1), np.linspace(0, 2 * np.pi, sides + 1), indexing="ij"
    )
    t, a = t.ravel(), a.ravel()
    profile = np.maximum(0.001, np.sin(t * np.pi)) ** 0.42
    wave = np.sin(a * 6 + t * 5 + np.sin(t * 10)) * 0.005 + np.cos(a * 11 - t * 4) * 0.0031
    width = (0.037 + 0.006 * t) * profile
    length = (0.061 + 0.017 * t) * profile
    x = 0.049 + 0.065 * (1 - (1 - t) ** 2.4) + (width + wave * profile) * np.sin(a)
    y = 0.780 - 0.220 * t + 0.014 * np.sin(t * np.pi * 2) + 0.009 * profile * np.cos(a)
    z = -0.312 + 0.024 * t + (length + wave * profile) * np.cos(a) + 0.006 * np.sin(t * 9)
    # UV seam along the trailing edge. The front is one continuous island.
    uv = np.c_[0.009 + (0.5 if sign < 0 else 0) + 0.482 * a / (2 * np.pi), 0.785 + 0.209 * t]
    q = np.zeros((len(x), len(names)))
    middle, end = smooth(0.09, 0.47, t), smooth(0.46, 0.89, t)
    for i, amount in enumerate([1 - middle, middle - end, end]):
        q[:, names.index(f"Ear{i + 1}{side}")] = amount

    def level(step):
        j = np.arange(0, rows, step)[:, None] * (sides + 1) + np.arange(0, sides, step)[None, :]
        j, down = j.ravel(), step * (sides + 1)
        tri = np.vstack([np.c_[j, j + down, j + step], np.c_[j + step, j + down, j + down + step]])
        return tri if sign > 0 else tri[:, ::-1]

    start = len(h.p)
    h.join(np.c_[sign * x, y, z], uv, level(1), "coat", q)
    source = np.c_[sign * (0.08 + 0.03 * t), 0.718 + 0.084 * t, -0.295 + 0.02 * np.cos(a)]
    return source, [start + level(step) for step in (1, 2, 4, 8)]


def save(folder):
    h, bones, comb, grow, bare = dog()
    levels = list(topology(folder, h))
    names = [b[0] for b in bones]
    w = lambda *keys: sum(h.w[:, names.index(n + s)] for s in "RL" for n in keys)
    original = h.p.copy()
    x, y, z = original.T
    skull = smooth(0.203, 0.305, -z) * smooth(0.495, 0.615, y)
    ear = w("Ear1", "Ear2", "Ear3")
    lower_jaw = ("Jaw", "Tongue1", "Tongue2")
    jaw = sum(h.w[:, names.index(key)] for key in lower_jaw)
    delta = (face(original, jaw) - original) * skull[:, None]
    # Relax the displacement between the brow and cheek. Smooth across UV
    # seams, never across the free eyelid margins, nostrils or lip opening.
    orbit = np.linalg.norm(np.c_[abs(x) - 0.0255, y - 0.704, z + 0.3585], axis=1)
    soften = smooth(0.014, 0.022, orbit) * smooth(0.057, 0.043, orbit)
    h.p += delta + (h.even(delta, 5) - delta) * soften[:, None]
    # Fold the original standing pinnae down into the temples under the leathers.
    fold = smooth(0.19, 0.72, ear)[:, None]
    h.p += fold * (np.c_[x * 0.83, 0.71 + (y - 0.72) * 0.16, z] - h.p)
    for i, (name, parent, at) in enumerate(bones):
        if name.startswith("Ear"):
            at = np.array(
                [(0.082, 0.755, -0.308), (0.103, 0.690, -0.297), (0.114, 0.614, -0.29)][
                    int(name[3]) - 1
                ]
            )
            if name.endswith("L"):
                at[0] *= -1
            h.w[:, names.index("Head")] += h.w[:, i]
            h.w[:, i] = 0
        elif name.startswith(("Eye", "Lid", "Jaw", "Tongue", "Lip")):
            at = face(at[None, :], float(name in lower_jaw))[0]
        bones[i] = name, parent, at

    # Round off the tucked flank and fill out the feathered lower legs.
    tail = sum(h.w[:, names.index("Tail" + str(i))] for i in range(1, 8))
    girth = smooth(0.22, 0.39, y) * smooth(0.61, 0.47, y) * (1 - tail)
    ruff = (
        smooth(0.392, 0.54, y)
        * smooth(0.705, 0.599, y)
        * smooth(0.04, 0.125, -z)
        * smooth(0.33, 0.207, -z)
    )
    h.p[:, 0] *= 1 + 0.26 * girth + 0.37 * ruff
    h.p[:, 1] -= (0.026 + 0.068 * smooth(-0.09, 0.18, z)) * smooth(0.54, 0.34, y) * girth
    h.p[:, 2] -= ruff * 0.014 * smooth(0.12, 0.215, -z)
    # Long, dense hair follows the contour of the thigh and forearm.
    pads = w("Finger", "Toe")
    curves = w("UpperArm", "Thigh") * smooth(0.52, 0.30, y)
    h.p += h.n * ((0.014 * pads + 0.018 * curves + 0.016 * tail) * smooth(0.003, 0.035, y))[:, None]
    lower = w("Shin", "Foot", "LowerArm", "Hand")
    h.p += h.n * (0.017 * lower * smooth(0.02, 0.085, y))[:, None]
    h._weld()
    normal = h.n
    bib = smooth(0.06, 0.24, -z) * smooth(0.28, 0.37, y) * smooth(0.656, 0.56, y)
    trouser = np.maximum(lower, w("Thigh", "UpperArm")) * smooth(-0.2, 0.8, normal[:, 2])
    drape = np.maximum(0.022 * girth, np.maximum(0.045 * bib, 0.033 * trouser))
    mane = np.maximum(drape, 0.075 * tail)
    paws = pads
    hair = 0.018 + 0.013 * girth + 0.012 * lower + mane
    hair = hair * (1 - skull) + skull * (0.006 + 0.010 * smooth(0.4, 0.31, -z))
    # Close, radiating hairs across the muzzle. Keep the centre under
    # the nose soft all the way to the lip, with longer ends on the sides.
    muzzle = smooth(0.388, 0.420, -z) * smooth(0.672, 0.649, y) * smooth(0.627, 0.640, y)
    muzzle *= h.kind == 0
    hair += (0.004 + 0.006 * smooth(0, 0.021, abs(x))) * muzzle + paws * 0.026
    hair += 0.008 * smooth(0.639, 0.619, y) * smooth(0.375, 0.420, -z)
    # Turn the tips back under the pads as they meet the chin.
    curl = smooth(0.650, 0.633, y)
    comb += np.c_[1.4 * np.tanh(90 * x) * muzzle, -3.0 * muzzle, (1.6 * curl - 0.45) * muzzle]
    grow = hair * smooth(0.004, 0.042, y) * (1 - bare) ** 2 * (h.kind == 0)
    comb += np.c_[x * 0.6, -1.5 * mane / 0.075 + 0.32 * tail, 0.25 * girth + 0.39 * tail]
    # Leave the corners of the eyes and nose on their own procedural UVs.
    h.uv[h.kind != KINDS["eye"], 1] *= 0.77
    for side, sign in (("R", 1), ("L", -1)):
        source, ears = hanging_ear(h, names, side, sign)
        original = np.vstack([original, source])
        t = (source[:, 1] - 0.718) / 0.084
        bare = np.r_[bare, np.zeros(len(source))]
        grow = np.r_[grow, 0.030 + 0.027 * smooth(0.05, 0.7, t) - 0.019 * smooth(0.74, 1, t)]
        rake = 0.29 * np.sin(t * 21 + source[:, 2] * 98)
        comb = np.vstack([comb, np.c_[sign * rake, -np.ones(len(t)), rake + 0.11]])
        levels = [np.vstack([a, b]) for a, b in zip(levels, ears, strict=True)]
    n = h.n
    comb = unit(comb - n * (n * comb).sum(1)[:, None] + 1e-10)
    light = write(
        os.path.join(folder, "rudi.hide"), "Rudi", bones, h, comb, grow, bare, levels, rays=48
    )
    return h, bones, comb, grow, bare, light, original

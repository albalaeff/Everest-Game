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


def face(p):
    """Broader temples, domed forehead, short stop and full, hanging flews."""
    x, y, z = p.T
    out, f = abs(x), -z
    dome = smooth(0.701, 0.742, y) * smooth(0.405, 0.364, f)
    # Preserve volume at the nose and round the corners of the upper lip.
    ahead = f + 0.003 * smooth(0.23, 0.34, f) - 0.041 * smooth(0.362, 0.47, f)
    ahead += 0.006 * dome * smooth(0.286, 0.36, f)
    wide = x * (1.85 - 0.08 * smooth(0.38, 0.42, f) + 0.12 * dome)
    # The brow rises in a continuous arc between the low ear roots.
    crown = smooth(0.713, 0.747, y) * smooth(0.392, 0.35, f)
    high = y + 0.023 * dome + 0.012 * crown * smooth(0.054, 0.0, out)
    high += 0.006 * smooth(0.38, 0.453, f) * smooth(0.64, 0.665, y)
    high -= 0.018 * smooth(0.669, 0.620, y)
    # The nose leather is broad, with a clear vertical groove between the flews.
    leather = smooth(0.432, 0.454, f) * smooth(0.638, 0.657, y)
    # Round the lower corners into the central cleft, with broad alae.
    lower = smooth(0.666, 0.657, y)
    wide += (0.08 + 0.54 * smooth(0.671, 0.664, y) - 1.13 * lower) * x * leather
    high += ((y - 0.669) * 0.81 + 0.0045 * lower * smooth(0.001, 0.009, out)) * leather
    ahead += 0.010 * leather
    # Paired nares curl out into a narrow side slit. Recess their centres
    # and the philtrum in the mesh so the profile also catches the light.
    r = np.hypot((abs(wide) - 0.0125) / 0.0062, (high - 0.671) / 0.0068)
    ahead -= leather * (
        0.005 * smooth(1.13, 0.22, r)
        + 0.002 * smooth(0.003, 0, abs(wide)) * smooth(0.683, 0.663, high)
    )
    # Give each whisker pad its own low, rounded edge beside the chin.
    jowl = smooth(0.377, 0.431, f) * smooth(0.669, 0.647, y) * smooth(0.628, 0.645, y)
    lobe = np.exp(-(((out - 0.015) / 0.015) ** 2))
    ahead += 0.008 * jowl * lobe
    high -= 0.007 * jowl * lobe
    high -= 0.009 * smooth(0.380, 0.426, f) * smooth(0.659, 0.632, y) * smooth(0.006, 0.020, out)
    wide += 0.076 * x * jowl
    # Taper the nose bridge into the stop and let the white cheeks fall
    # alongside the lips. Keep the lower jaw broad when the mouth opens.
    wide *= 1 - 0.064 * smooth(0.377, 0.418, f) * smooth(0.455, 0.424, f)
    high -= 0.004 * smooth(0.642, 0.620, y) * smooth(0.361, 0.405, f) * smooth(0.022, 0.0, out)
    # The globes and their sockets move together. Increase the round opening
    # and narrow the temporal angle from the street dog's sideward gaze.
    eye = np.array([0.0255, 0.704, 0.3585])
    a, b, c = out - eye[0], y - eye[1], f - eye[2]
    near = smooth(0.036, 0.012, np.sqrt(a * a + b * b + c * c))
    angle = 0.236
    projected = 0.048 + 1.76 * (np.cos(angle) * a - np.sin(angle) * c)
    wide += near * (np.sign(x) * projected - wide)
    high += near * (0.705 + 1.77 * b - 0.15 * a - high)
    ahead += near * (0.364 + 1.59 * (np.cos(angle) * c + np.sin(angle) * a) - ahead)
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
    x = 0.052 + 0.066 * (1 - (1 - t) ** 2.1) + (width + wave * profile) * np.sin(a)
    y = 0.764 - 0.204 * t + 0.012 * np.sin(t * np.pi * 2) + 0.009 * profile * np.cos(a)
    z = -0.301 + 0.015 * t + (length + wave * profile) * np.cos(a) + 0.006 * np.sin(t * 9)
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
    h.p += (face(original) - original) * skull[:, None]
    # Fold the original standing pinnae down into the temples under the leathers.
    fold = smooth(0.19, 0.72, ear)[:, None]
    h.p += fold * (np.c_[x * 0.83, 0.71 + (y - 0.72) * 0.16, z] - h.p)
    for i, (name, parent, at) in enumerate(bones):
        if name.startswith("Ear"):
            at = np.array(
                [(0.084, 0.752, -0.298), (0.105, 0.690, -0.289), (0.117, 0.614, -0.29)][
                    int(name[3]) - 1
                ]
            )
            if name.endswith("L"):
                at[0] *= -1
            h.w[:, names.index("Head")] += h.w[:, i]
            h.w[:, i] = 0
        elif name.startswith(("Eye", "Lid", "Jaw", "Tongue", "Lip")):
            at = face(at[None, :])[0]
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
    # A short moustache over the mobile lip. The fringe falls with
    # the upper jaw rather than stretching the mouth on each bark.
    muzzle = smooth(0.388, 0.420, -z) * smooth(0.672, 0.649, y) * smooth(0.627, 0.640, y)
    muzzle *= smooth(0.002, 0.017, abs(x)) * (h.kind == 0)
    hair += 0.019 * muzzle + paws * 0.026
    comb += np.c_[x * muzzle * 12, -3 * muzzle, -0.3 * muzzle]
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

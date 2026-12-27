"""The street dog. Its shape is the Pharaoh hound of DeepMind's dm_control (Apache 2.0), modelled on
a real skeleton and near enough to the lean, prick-eared dogs of Kathmandu. Here its mouth is shut.
It is given eyes, teeth and claws, lids, ears and a tail that move, and a coat to be combed.

The skin comes out of the package itself: uv pip install --no-deps dm_control==1.0.54
"""

import os
import struct
import sysconfig

import numpy as np
from hide import KINDS, Hide, ball, cone, smooth, thinner, unit, write

SOURCE = os.path.join(sysconfig.get_paths()["purelib"], "dm_control", "suite", "dog_assets")


def ours(v):
    """From x ahead, y left, z up to the game's x right, y up, z behind."""
    v = np.asarray(v, float)
    return np.stack([-v[..., 1], v[..., 2], -v[..., 0]], -1)


def source():
    """The skin as it is shipped: points, texture places, corners, each bone's share of a point."""
    with open(os.path.join(SOURCE, "dog_skin.skn"), "rb") as f:
        d = f.read()
    nv, nt, nf, nb = struct.unpack("<4i", d[:16])
    o = 16
    p = np.frombuffer(d, "<f4", nv * 3, o).reshape(-1, 3)
    o += nv * 12
    uv = np.frombuffer(d, "<f4", nt * 2, o).reshape(-1, 2).astype(float)
    o += nt * 8
    t = np.frombuffer(d, "<i4", nf * 3, o).reshape(-1, 3).astype(np.int64)
    o += nf * 12
    share = {}
    for _ in range(nb):
        name = d[o : o + 40].split(b"\0")[0].decode()
        o += 40 + 28
        n = struct.unpack("<i", d[o : o + 4])[0]
        i = np.frombuffer(d, "<i4", n, o + 4)
        w = np.zeros(nv)
        w[i] = np.frombuffer(d, "<f4", n, o + 4 + 4 * n)
        share[name] = w
        o += 4 + 8 * n
    return p.astype(float), uv, t, share


# Where the bones turn, in the source's own axes; right side from the left's.
SPINE = dict(
    Hips=(None, (-0.262, 0, 0.500)),
    Loin1=("Hips", (-0.214, 0, 0.510)),
    Loin2=("Loin1", (-0.142, 0, 0.509)),
    Back=("Loin2", (-0.072, 0, 0.508)),
    Chest=("Back", (0.020, 0, 0.510)),
    Belly=("Loin2", (-0.110, 0, 0.420)),
    Udder=("Belly", (-0.200, 0, 0.400)),
    Throat=("Chest", (0.200, 0, 0.545)),
    Neck1=("Chest", (0.160, 0, 0.500)),
    Neck2=("Neck1", (0.203, 0, 0.523)),
    Neck3=("Neck2", (0.226, 0, 0.580)),
    Neck4=("Neck3", (0.243, 0, 0.640)),
    Head=("Neck4", (0.2786, 0, 0.6945)),
    Jaw=("Head", (0.306, 0, 0.686)),
    Tongue1=("Jaw", (0.352, 0, 0.646)),
    Tongue2=("Tongue1", (0.392, 0, 0.617)),
)
SIDES = dict(
    Eye=("Head", (0.3585, 0.0255, 0.704)),
    LidUp=("Head", (0.3585, 0.0255, 0.704)),
    LidLow=("Head", (0.3585, 0.0255, 0.704)),
    Lip=("Head", (0.420, 0.016, 0.668)),
    Ear1=("Head", (0.300, 0.050, 0.716)),
    Ear2=("Ear1", (0.296, 0.068, 0.746)),
    Ear3=("Ear2", (0.293, 0.080, 0.772)),
    Horn=("Head", (0.290, 0.030, 0.740)),
    Scapula=("Chest", (0.120, 0.034, 0.545)),
    UpperArm=("Scapula", (0.195, 0.053, 0.425)),
    LowerArm=("UpperArm", (0.145, 0.068, 0.280)),
    Hand=("LowerArm", (0.148, 0.053, 0.090)),
    Finger=("Hand", (0.168, 0.053, 0.030)),
    Thigh=("Hips", (-0.326, 0.047, 0.464)),
    Shin=("Thigh", (-0.349, 0.078, 0.297)),
    Foot=("Shin", (-0.528, 0.073, 0.158)),
    Toe=("Foot", (-0.5435, 0.081, 0.038)),
)
TAIL = [(-0.293, 0, 0.520), (-0.335, 0, 0.518), (-0.372, 0, 0.499), (-0.426, 0, 0.457)]
TAIL += [(-0.498, 0, 0.393), (-0.569, 0, 0.343), (-0.650, 0, 0.327)]


def skeleton():
    bones = [(n, up, ours(at)) for n, (up, at) in SPINE.items()]
    for i, at in enumerate(TAIL):
        bones.append((f"Tail{i + 1}", f"Tail{i}" if i else "Hips", ours(at)))
    for s, side in ((1, "R"), (-1, "L")):
        for n, (up, at) in SIDES.items():
            up = up + side if up in SIDES else up
            bones.append((n + side, up, ours(at) * [-s, 1, 1]))
    return bones


def islands(t, count):
    import scipy.sparse as sp
    from scipy.sparse.csgraph import connected_components

    a, b = np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]]
    return connected_components(sp.csr_matrix((np.ones(len(a)), (a, b)), (count, count)), False)[1]


def turned(v, at, axis, angle):
    """Points turned about a line, each by an angle of its own."""
    axis, q = unit(np.asarray(axis, float)), v - at
    c, s = np.cos(angle)[:, None], np.sin(angle)[:, None]
    along = (q @ axis)[:, None] * axis
    return at + along + (q - along) * c + np.cross(axis, q) * s


def dog():
    p, uv, t, share = source()
    at = p.copy()  # places are easier told in the source's own axes
    part = islands(t, len(p))
    size = np.bincount(part)[part]
    h = Hide(ours(p), uv, t)
    bones = skeleton()
    index = {b[0]: i for i, b in enumerate(bones)}
    w = np.zeros((len(p), len(bones)))
    x, y, z = at.T
    out = np.abs(y)

    # The trunk, handed on from bone to bone along the back.
    trunk = share["torso"] + sum(share[f"L_{i}"] for i in range(1, 8))
    turns = [-0.214, -0.142, -0.072, 0.020]
    steps = [np.ones(len(p))] + [smooth(a - 0.045, a + 0.045, x) for a in turns]
    names = ["Hips", "Loin1", "Loin2", "Back", "Chest"]
    for i, n in enumerate(names):
        w[:, index[n]] += trunk * steps[i] * (1 - (steps[i + 1] if i < 4 else 0))
    w[:, index["Hips"]] += share["pelvis"]
    # The belly hangs from it and breathes.
    soft = (
        trunk * smooth(0.455, 0.385, z) * smooth(0.060, -0.03, x) * smooth(-0.27, -0.20, x) * 0.75
    )
    for n in names:
        w[:, index[n]] *= 1 - soft / np.maximum(trunk + share["pelvis"], 1e-6) * (n != "Hips")
    w[:, index["Belly"]] += soft * (1 - 0)
    for n, of in dict(Neck1="76", Neck2="54", Neck3="32", Neck4="1").items():
        w[:, index[n]] += sum(share[f"C_{c}"] for c in of)
    w[:, index["Head"]] += share["skull"] + share["jaw"]
    # The loose skin under the throat swings after it.
    loose = smooth(0.12, 0.2, x) * smooth(
        0.02, -0.02, z - np.interp(x, [0.18, 0.26, 0.32], [0.50, 0.58, 0.64])
    )
    loose *= smooth(0.045, 0.015, out) * smooth(0.36, 0.42, z) * smooth(0.33, 0.27, x) * 0.35
    w *= 1 - loose[:, None]
    w[:, index["Throat"]] += loose
    for i in range(7):
        w[:, index[f"Tail{i + 1}"]] += sum(share[f"Ca_{3 * i + k}"] for k in (1, 2, 3))
    limbs = dict(Scapula="scapula", UpperArm="upper_arm", LowerArm="lower_arm", Hand="hand")
    limbs.update(Finger="finger", Thigh="upper_leg", Shin="lower_leg", Foot="foot", Toe="toe")
    for n, s in limbs.items():
        for side in "RL":
            w[:, index[n + side]] += share[f"{s}_{side}"]
    w /= w.sum(1, keepdims=True)
    w = h.even(w, 4)

    def give(bone, of, how):
        """Part of what one bone carries goes to another."""
        w[:, index[bone]] += w[:, index[of]] * how
        w[:, index[of]] *= 1 - how

    # Between the forelegs the skin lies on the breastbone and stays with it when the legs go back.
    keel = smooth(0.056, 0.024, out) * smooth(0.285, 0.315, z) * smooth(0.49, 0.42, z)
    for n in ("UpperArm", "LowerArm", "Scapula"):
        for side in "RL":
            give("Chest", n + side, keel)
    pit = h.even(smooth(0.0, 0.08, x) * smooth(0.27, 0.30, z) * smooth(0.50, 0.42, z), 3)[:, None]
    w[:] = w * (1 - pit) + h.even(w, 9) * pit

    head = w[:, index["Head"]] + w[:, index["Neck4"]] > 0.5
    mouth = size < 20
    # The parting of the lips runs from the back of the mouth through its corner.
    parting = np.interp(x, [0.33, 0.388, 0.47], [0.652, 0.6345, 0.630])
    low = mouth & (z < parting - 0.004) | head & ~mouth & (x > 0.375) & (z < 0.624)
    low |= head & (x > 0.335) & (z < 0.606)
    high = mouth & (z > parting + 0.004) | head & ~mouth & (z > 0.672) | (x < 0.292)
    high |= head & ~mouth & (x > 0.392) & (z > 0.637)
    jaw = h.settle(low, high & ~low)
    give("Jaw", "Head", jaw)
    # The tongue lies free of the floor of the mouth.
    tongue = mouth & (out < 0.0165) & (z < parting) & (x > 0.345)
    tongue &= z > np.interp(x, [0.345, 0.37, 0.40, 0.43], [0.62, 0.6215, 0.6085, 0.6072])
    lick = h.even(tongue.astype(float), 3) * smooth(0.345, 0.375, x) * mouth
    give("Tongue1", "Jaw", lick)
    give("Tongue2", "Tongue1", smooth(0.375, 0.405, x))

    # Ears: which islands of the texture they are.
    ears = {}
    for i in np.unique(part):
        k = part == i
        if k.sum() > 90 and z[k].max() > 0.745 and out[k].min() > 0.03:
            ears[i] = k
    ear = np.any(list(ears.values()), axis=0)
    high_, base = ear & (z > 0.737), ~ear & (h.apart(ear, 0.03) > 0.016)
    lift = h.settle(high_, base)
    tall = z - 0.716 + 0.25 * (out - 0.05)
    for side, s in (("R", y < 0), ("L", y > 0)):
        give("Ear1" + side, "Head", lift * s)
        give("Ear2" + side, "Ear1" + side, smooth(0.018, 0.052, tall))
        give("Ear3" + side, "Ear2" + side, smooth(0.046, 0.076, tall))

    # Lids: what lies round the opening of each eye follows them.
    for side, s in (("R", -1), ("L", 1)):
        eye = np.array([0.3585, 0.0255 * s, 0.704])
        orb = [
            i for i in np.unique(part) if (part == i).sum() == 375 and (y[part == i] * s).min() > 0
        ]
        inside = part == orb[0]
        shared = np.isin(h.weld, h.weld[inside]) & np.isin(h.weld, h.weld[~inside])
        far = h.apart(shared, 0.02)
        near = smooth(0.0125, 0.0, far) * np.where(inside, smooth(0.006, 0, far), 1)
        tilt = (z - eye[2]) - 0.18 * (x - eye[0]) - 0.0005
        up = smooth(-0.0016, 0.0022, tilt)
        give("LidUp" + side, "Head", near * up)
        give("LidLow" + side, "Head", near / np.maximum(1 - near * up, 1e-3) * (1 - up))
        # And the lip that draws up over the teeth.
        lip = (
            smooth(0.026, 0.004, np.hypot(x - 0.415, (z - 0.642) * 1.2))
            * (y * s > 0)
            * (z > parting)
        )
        give("Lip" + side, "Head", lip * smooth(0.0, 0.010, out) * 0.9)
    h.w = w

    # Its mouth shut: everything on the jaw comes up with it.
    pivot = np.array(SPINE["Jaw"][1])
    closed = sum(w[:, index[n]] for n in ("Jaw", "Tongue1", "Tongue2"))
    q = turned(at, pivot, [0, -1, 0], np.radians(17.6) * closed)
    shut = np.radians(17.6)
    # The tongue settles between the teeth instead of over them.
    on = w[:, index["Tongue1"]] + w[:, index["Tongue2"]]
    q[:, 0] -= on * smooth(0.36, 0.44, at[:, 0]) * 0.012
    q[:, 2] -= on * 0.0035
    q[:, 1] *= 1 - 0.12 * on
    # The lips' edges meet.
    rim = np.isin(h.weld, h.weld[mouth]) & np.isin(h.weld, h.weld[~mouth])
    hang = h.even(rim * (closed < 0.4) * smooth(0.392, 0.41, x), 5, 0.55)
    q[:, 2] -= np.clip(hang * 2.2, 0, 1) * 0.0035
    at = q
    h.p = ours(at)
    h._weld()
    for i, (n, up, b) in enumerate(bones):
        if n.startswith("Tongue"):
            b = turned(np.array([SPINE[n][1]]), pivot, [0, -1, 0], np.full(1, shut))[0]
            bones[i] = (n, up, ours(b - [0, 0, 0.003]))

    kind = np.zeros(len(at), int)
    kind[mouth] = KINDS["mouth"]
    nose = [i for i in np.unique(part) if (part == i).sum() == 275][0]
    kind[part == nose] = KINDS["nose"]
    h.kind = kind
    h.uv[mouth] = [0.004, 0.996]

    grow = coat_lengths(at, x, z, w, index, h, ears, out)
    comb = combing(h, w, index, at)
    bare = np.zeros(len(at))
    # Inside of the ears, the pads, the belly's thin hair, the rims of the lids.
    inner = np.zeros(len(at), bool)
    for k in ears.values():
        if 280 < k.sum() < 520 and x[k].max() < 0.3075 and k.sum() == 515:
            inner |= k
    facing = h.n[:, 2] < -0.25
    bare = np.maximum(bare, inner * facing * 0.75)
    paws = z < 0.012
    pads = paws & (h.n[:, 1] < -0.55)
    bare = np.maximum(bare, h.even(pads.astype(float), 2))
    kind[pads] = KINDS["skin"]
    for i in np.unique(part):
        if (part == i).sum() == 375:
            kind[part == i] = KINDS["skin"]
            bare[part == i] = 1
            shared = np.isin(h.weld, h.weld[part == i])
            bare = np.maximum(bare, smooth(0.0045, 0.0015, h.apart(shared, 0.02)))
    lipline = smooth(0.0042, 0.0012, h.apart(rim, 0.02)) * ~mouth
    bare = np.maximum(bare, lipline)
    bare = np.maximum(bare, smooth(0.0035, 0.001, h.apart(kind == KINDS["nose"], 0.02)))
    grow = grow * (1 - bare) ** 2
    grow[kind != 0] = 0
    # In the mouth it says how much of a point is tongue.
    bare[mouth] = lick[mouth]

    base = len(h.p)
    # What is stuck on comes last: eyes, teeth, claws.
    for side, s in (("R", -1), ("L", 1)):
        way = ours([np.cos(0.40), np.sin(0.40) * s, 0.06])
        h.join(*ball(ours([0.3583, 0.0252 * s, 0.7040]), 0.0119, way), "eye", index["Eye" + side])
    for a, b, r, bone in teeth():
        if bone == "Jaw":
            a, b = (turned(np.array([v]), pivot, [0, -1, 0], np.full(1, shut))[0] for v in (a, b))
        c = cone(ours(a), ours(b), r, ours([-0.10 * np.linalg.norm(b - a), 0, 0]), 6, 4, 0.75)
        h.join(*c, "tooth", index[bone])
    for a, b, r, bone in claws():
        h.join(
            *cone(ours(a), ours(b), r, ours([0.0, 0, 0.5 * np.linalg.norm(b - a)]), 6, 5, 0.7),
            "horn",
            index[bone],
        )
    more = len(h.p) - base
    grow, bare = np.r_[grow, np.zeros(more)], np.r_[bare, np.ones(more)]
    comb = np.vstack([comb, np.tile([0, 0, 1.0], (more, 1))])
    return h, bones, comb, grow, bare


def teeth():
    """Roots and tips of those that show, from the skull's own."""
    a = []
    skull = np.array([0.34104 + 0.0083, 0, 0.69452 - 0.058237])
    lower = [((0.0604, 0.0128, -0.0303), 0.0113, (0.20, 0.18, 1), 0.0030)]
    lower += [((0.0696, 0.0020, -0.0334), 0.0050, (0.5, 0, 1), 0.0017)]
    lower += [((0.0688, 0.0056, -0.0330), 0.0050, (0.5, 0.1, 1), 0.0017)]
    lower += [((0.0668, 0.0093, -0.0316), 0.0055, (0.4, 0.2, 1), 0.0019)]
    lower += [
        ((x, 0.0165, z), 0.0052, (0, 0, 1), 0.0024) for x, z in ((0.040, -0.0235), (0.027, -0.0185))
    ]
    lower += [((0.010, 0.0190, -0.0110), 0.0075, (0, 0, 1), 0.0040)]
    for at, tall, way, r in lower:
        for s in (1, -1):
            m, way_ = skull + np.array(at) * [1, s, 1], unit(np.array(way, float) * [1, s, 1])
            a.append((m - way_ * tall * 0.5, m + way_ * tall * 0.55, r, "Jaw"))
    upper = [((0.4235, 0.0165, 0.6500), 0.0165, (0.10, 0.12, -1), 0.0032)]
    upper += [((0.4395, 0.0022, 0.6500), 0.0085, (0.25, 0, -1), 0.0018)]
    upper += [((0.4385, 0.0064, 0.6500), 0.0088, (0.25, 0.05, -1), 0.0019)]
    upper += [((0.4350, 0.0108, 0.6500), 0.0098, (0.2, 0.1, -1), 0.0022)]
    upper += [((x, 0.0185, 0.6520), 0.0080, (0, 0, -1), 0.0028) for x in (0.408, 0.394)]
    upper += [((0.376, 0.0225, 0.6520), 0.0095, (0, 0.1, -1), 0.0045)]
    for at, tall, way, r in upper:
        for s in (1, -1):
            m, way_ = np.array(at) * [1, s, 1], unit(np.array(way, float) * [1, s, 1])
            a.append((m, m + way_ * tall, r, "Head"))
    return a


def claws():
    front = [((0.2155, 0.051), (0.2320, 0.051)), ((0.2075, 0.037), (0.2230, 0.036))]
    front += [((0.2115, 0.067), (0.2270, 0.068)), ((0.2005, 0.0785), (0.2150, 0.080))]
    hind = [((-0.5025, 0.058), (-0.4870, 0.0575)), ((-0.4930, 0.0725), (-0.4770, 0.0728))]
    hind += [((-0.4975, 0.0895), (-0.4820, 0.0900)), ((-0.5095, 0.1025), (-0.4950, 0.1040))]
    out = []
    for s, side in ((1, "L"), (-1, "R")):
        for some, bone in ((front, "Finger"), (hind, "Toe")):
            for (x0, y0), (x1, y1) in some:
                out.append(
                    (
                        np.array([x0, y0 * s, 0.0125]),
                        np.array([x1, y1 * s, 0.0032]),
                        0.0036,
                        bone + side,
                    )
                )
        out.append(
            (
                np.array([0.1600, 0.0345 * s, 0.0535]),
                np.array([0.1705, 0.0335 * s, 0.0455]),
                0.0030,
                "Hand" + side,
            )
        )
    return out


# How long the hair is on each bone, in metres.
LONG = dict(
    Hips=0.015,
    Loin1=0.015,
    Loin2=0.014,
    Back=0.015,
    Chest=0.017,
    Belly=0.010,
    Throat=0.022,
    Neck1=0.023,
)
LONG.update(Neck2=0.023, Neck3=0.021, Neck4=0.018, Head=0.0085, Jaw=0.006, Lip=0.003, Ear1=0.007)
LONG.update(Ear2=0.0045, Ear3=0.004, Scapula=0.015, UpperArm=0.012, LowerArm=0.007, Hand=0.005)
LONG.update(
    Finger=0.0045, Thigh=0.015, Shin=0.0085, Foot=0.005, Toe=0.0045, LidUp=0.003, LidLow=0.003
)


def coat_lengths(at, x, z, w, index, h, ears, out):
    long_ = np.full(w.shape[1], 0.0)
    for n, i in index.items():
        stem = n[:-1] if n[-1] in "RL" and n[:-1] in LONG else n
        long_[i] = 0.027 if n.startswith("Tail") else LONG.get(stem, 0.0)
    grow = w @ long_
    n = h.n
    # Short on the face and shorter to the nose, long behind the thighs and under the tail.
    grow *= np.where(
        w[:, index["Head"]] + w[:, index["Jaw"]] > 0.3, 1 - 0.75 * smooth(0.345, 0.42, x), 1
    )
    thigh = w[:, index["ThighR"]] + w[:, index["ThighL"]]
    grow += 0.012 * thigh * smooth(0.2, 0.8, n[:, 2])
    tail = sum(w[:, index[f"Tail{i}"]] for i in range(1, 8))
    grow += 0.012 * tail * smooth(0.2, -0.8, n[:, 1])
    ear = np.any(list(ears.values()), axis=0)
    grow = np.where(ear & (n[:, 2] < -0.25), grow * 0.8, grow)
    return h.even(grow, 6)


# Which way the hair lies on each bone, in the game's axes: right side's x, mirrored on the left.
LIES = dict(Hips=(0.1, -0.25, 1), Loin1=(0, -0.2, 1), Loin2=(0, -0.2, 1), Back=(0, -0.25, 1))
LIES.update(
    Chest=(0, -0.35, 1),
    Belly=(0, -0.1, 1),
    Throat=(0.1, -1, 0.7),
    Neck1=(0.1, -1, 0.75),
    Neck2=(0.1, -1, 0.7),
)
LIES.update(Neck3=(0.1, -1, 0.7), Neck4=(0.1, -0.8, 0.9), Head=(0.15, 0.05, 1), Jaw=(0.3, -0.2, 1))
LIES.update(Lip=(0.3, -0.35, 1), LidUp=(0.3, 0.3, 1), LidLow=(0.3, -0.3, 1), Ear1=(0.35, 1, 0.1))
LIES.update(
    Ear2=(0.35, 1, 0.1), Ear3=(0.35, 1, 0.1), Scapula=(0, -0.7, 0.8), UpperArm=(0, -1, 0.75)
)
LIES.update(LowerArm=(0, -1, 0.35), Hand=(0, -1, 0.0), Finger=(0, -0.5, -1), Thigh=(0, -1, 0.75))
LIES.update(Shin=(0, -1, 0.9), Foot=(0, -1, 0.05), Toe=(0, -0.5, -1))
TAILS = [
    (0, -0.1, 1),
    (0, -0.45, 1),
    (0, -0.8, 1),
    (0, -1, 1),
    (0, -0.7, 1),
    (0, -0.2, 1),
    (0, 0, 1),
]


def combing(h, w, index, at):
    side = np.sign(h.p[:, 0])
    way = np.zeros((len(h.p), 3))
    for n, i in index.items():
        stem = n[:-1] if n[-1] in "RL" and n[:-1] in LIES else n
        d = TAILS[int(n[4]) - 1] if n.startswith("Tail") else LIES.get(stem)
        if d is None:
            continue
        d = unit(np.array(d, float))
        way += w[:, i, None] * np.where(np.arange(3) == 0, d * side[:, None], d)
    n = h.n
    # From the chest's front it runs down, and along the breastbone back.
    front = smooth(0.17, 0.22, at[:, 0]) * smooth(0.3, 0.8, -n[:, 2]) * (at[:, 2] < 0.56)
    way = way * (1 - front[:, None]) + front[:, None] * np.array([0, -1, 0.1])
    for _ in range(3):
        way = way - n * np.einsum("ij,ij->i", way, n)[:, None]
        way = h.even(unit(way), 6)
    way = way - n * np.einsum("ij,ij->i", way, n)[:, None]
    return unit(way)


def save(folder):
    h, bones, comb, grow, bare = dog()
    # The face keeps more of its triangles than the trunk.
    names = [b[0] for b in bones]
    face = h.w[
        :, [names.index(n) for n in ("Head", "Jaw", "LidUpR", "LidLowR", "LidUpL", "LidLowL")]
    ]
    extra = np.c_[(h.kind[:, None] == np.arange(len(KINDS))).astype(float), face]
    levels = [h.t, thinner(h, extra, 11000, 0.004)]
    levels.append(thinner(h, extra, 3600, 0.012, ("tooth", "mouth")))
    levels.append(thinner(h, extra, 1000, 0.05, ("tooth", "mouth", "eye", "horn")))
    open_ = write(os.path.join(folder, "dog.hide"), "Dog", bones, h, comb, grow, bare, levels)
    return h, bones, comb, grow, bare, open_

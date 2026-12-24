"""Sculpts Swayambhu's rhesus macaque and binds it to its bones: `python macaque.py ../../swayambhu/macaque.bin`.

The body is a sum of rounded shapes, one or more to a bone, melted into each other (a signed distance field). It is
meshed finely, coloured, shaded and weighted, and then thinned to four levels, the face and the hands last. Lengths come
from adult male Macaca mulatta: trunk 48 cm, humerus 13, radius 13.5, femur 15, tibia 14.5, tail 22 (sources in
docs/swayambhu-research.md). Metres, y up, the animal looks along -z; left is -x. Needs numpy, numba, scikit-image,
scipy, trimesh, embreex and meshoptimizer.
"""
import ctypes
import struct
import sys
from pathlib import Path

import meshoptimizer as mo
import meshoptimizer.simplifier
import numba as nb
import numpy as np
import trimesh
from scipy import sparse
from skimage.measure import marching_cubes

CELL = .0016
rng = np.random.default_rng(1400)

# ---------------------------------------------------------------- the bones: name, parent, where they turn
BONES = []


def bone(name, parent, at):
    BONES.append((name, parent, np.array(at, float)))


def mirrored(side, p):
    return np.array([p[0] * side, p[1], p[2]], float)


HIP, KNEE, ANKLE, BALL, TOE = (.045, .318, .150), (.066, .186, .098), (.055, .048, .163), (.060, .016, .078), (.061, .010, .052)
COLLAR, SHOULDER, ELBOW, WRIST, KNUCKLE, TIP = (.030, .372, -.120), (.060, .292, -.132), (.073, .170, -.104), (.066, .040, -.140), (.066, .016, -.190), (.066, .009, -.214)
THUMB, HALLUX = (.052, .030, -.156), (.045, .026, .118)
TAIL = [(0, .352, .192), (0, .342, .232), (0, .318, .264), (0, .286, .285), (0, .252, .298), (0, .218, .306), (0, .186, .311)]
HEAD = np.array([0, -.010, .013])  # the head was drawn a little too far out: everything on it is moved by this


def on_head(p):
    """From the head's own drawing to its place on the body; the muzzle in front of the eyes is shortened."""
    p = np.array(p, float)
    p[..., 2] = np.where(p[..., 2] < -.306, -.306 + (p[..., 2] + .306) * .80, p[..., 2])
    return p + HEAD


def off_head(p):
    p = np.array(p, float) - HEAD
    p[..., 2] = np.where(p[..., 2] < -.306, -.306 + (p[..., 2] + .306) / .80, p[..., 2])
    return p


EYE = tuple(on_head((.0158, .4660, -.3035)))
EYE_R = .0089
JAW = tuple(on_head((0, .4365, -.2720)))

bone("pelvis", None, (0, .345, .140))
bone("spine1", "pelvis", (0, .358, .070))
bone("spine2", "spine1", (0, .364, -.010))
bone("chest", "spine2", (0, .362, -.085))
bone("neck", "chest", (0, .378, -.165))
bone("head", "neck", on_head((0, .436, -.232)))
bone("jaw", "head", JAW)
bone("upper lids", "head", (0, EYE[1], EYE[2]))
bone("lower lids", "head", (0, EYE[1], EYE[2]))
bone("brow", "head", on_head((0, .478, -.285)))
for s, n in ((-1, "L"), (1, "R")):
    bone("eye" + n, "head", mirrored(s, EYE))
for s, n in ((-1, "L"), (1, "R")):
    bone("collar" + n, "chest", mirrored(s, COLLAR))
    bone("arm" + n, "collar" + n, mirrored(s, SHOULDER))
    bone("fore" + n, "arm" + n, mirrored(s, ELBOW))
    bone("hand" + n, "fore" + n, mirrored(s, WRIST))
    bone("fingers" + n, "hand" + n, mirrored(s, KNUCKLE))
    bone("tips" + n, "fingers" + n, mirrored(s, TIP))
    bone("thumb" + n, "hand" + n, mirrored(s, THUMB))
for s, n in ((-1, "L"), (1, "R")):
    bone("thigh" + n, "pelvis", mirrored(s, HIP))
    bone("shin" + n, "thigh" + n, mirrored(s, KNEE))
    bone("foot" + n, "shin" + n, mirrored(s, ANKLE))
    bone("toes" + n, "foot" + n, mirrored(s, BALL))
    bone("hallux" + n, "foot" + n, mirrored(s, HALLUX))
for i in range(6):
    bone(f"tail{i + 1}", "pelvis" if i == 0 else f"tail{i}", TAIL[i])
INDEX = {b[0]: i for i, b in enumerate(BONES)}

# ---------------------------------------------------------------- the shapes
SHAPES = []  # kind, melt, a, b, ra, rb, turn(9), sign
OWNER = []   # which bone a shape follows; "trunk" follows the spine by its length


FACE = ("head", "jaw", "mouth")


def cone(owner, a, b, ra, rb, melt=.012, sign=1):
    if owner in FACE:
        a, b = on_head(a), on_head(b)
    SHAPES.append((0, melt, *a, *b, ra, rb, *np.eye(3).ravel(), sign))
    OWNER.append(owner)


def egg(owner, at, radii, pitch=0., yaw=0., roll=0., melt=.012, sign=1):
    cp, sp, cy, sy, cr, sr = np.cos(pitch), np.sin(pitch), np.cos(yaw), np.sin(yaw), np.cos(roll), np.sin(roll)
    if owner in FACE:
        radii = (radii[0], radii[1], radii[2] * (.84 if at[2] < -.306 else 1))
        at = on_head(at)
    turn = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]) @ np.array([[cr, -sr, 0], [sr, cr, 0], [0, 0, 1]])
    SHAPES.append((1, melt, *at, *radii, 0, 0, *turn.T.ravel(), sign))
    OWNER.append(owner)


def both(make):
    for s, n in ((-1, "L"), (1, "R")):
        make(s, n)


def P(s, x, y, z):
    return (s * x, y, z)


def sculpt():
    # The trunk: a narrow keeled chest, a drawn-in waist, a level back with a slight rise over the shoulder blades.
    egg("trunk", (0, .322, -.060), (.058, .072, .110), pitch=.05, melt=.02)
    egg("trunk", (0, .330, -.130), (.050, .058, .058), melt=.03)
    egg("trunk", (0, .318, .035), (.049, .052, .090), melt=.035)
    cone("trunk", (0, .345, -.02), (0, .338, .115), .044, .046, melt=.03)
    egg("trunk", (0, .336, .135), (.050, .048, .062), melt=.03)
    egg("trunk", (0, .285, .055), (.040, .034, .062), melt=.03)
    # Neck and nape.
    cone("trunk", (0, .356, -.135), (0, .410, -.208), .050, .043, melt=.03)
    cone("trunk", (0, .378, -.115), (0, .436, -.212), .034, .034, melt=.03)

    # The skull: a low round braincase, a heavy brow, a long square muzzle.
    egg("head", (0, .4700, -.2580), (.0375, .0345, .0440), melt=.022)
    egg("head", (0, .4600, -.2800), (.0320, .0300, .0300), melt=.014)
    both(lambda s, n: cone("head", P(s, .0045, .4790, -.3040), P(s, .0255, .4755, -.2960), .0068, .0058, melt=.007))
    cone("head", (0, .4660, -.3020), (0, .4540, -.3420), .0095, .0075, melt=.010)
    both(lambda s, n: cone("head", P(s, .0085, .4500, -.3000), P(s, .0085, .4440, -.3420), .0170, .0118, melt=.010))
    egg("head", (0, .4395, -.3440), (.0165, .0085, .0125), melt=.007)
    both(lambda s, n: egg("head", P(s, .0265, .4530, -.2920), (.0115, .0140, .0190), yaw=-s * .35, melt=.012))
    both(lambda s, n: egg("head", P(s, .0290, .4440, -.2680), (.0150, .0210, .0240), melt=.014))
    # Nose: a flat bridge, two slit nostrils close together, pointing down and out.
    egg("head", (0, .4525, -.3515), (.0072, .0048, .0055), melt=.006)
    both(lambda s, n: egg("head", P(s, .0042, .4508, -.3566), (.0017, .0034, .0040), roll=-s * .55, melt=.0015, sign=-1))
    # Sockets for the eyes.
    both(lambda s, n: egg("head", P(s, .0158, .4660, -.3080), (.0104, .0074, .0085), yaw=-s * .12, melt=.0035, sign=-1))
    # Ears, naked and a little pointed.
    def ear(s, n):
        egg("head", P(s, .0402, .4690, -.2480), (.0040, .0158, .0142), yaw=s * .50, roll=-s * .16, melt=.004)
        egg("head", P(s, .0400, .4600, -.2560), (.0050, .0070, .0070), melt=.005)
        egg("head", P(s, .0442, .4700, -.2512), (.0030, .0108, .0090), yaw=s * .50, roll=-s * .16, melt=.002, sign=-1)
    both(ear)
    # The lower jaw, and the slit of the mouth right back to the molars.
    both(lambda s, n: cone("jaw", P(s, .0190, .4330, -.2760), P(s, .0060, .4235, -.3390), .0118, .0092, melt=.010))
    egg("jaw", (0, .4245, -.3150), (.0120, .0085, .0260), melt=.010)
    egg("jaw", (0, .4205, -.3400), (.0110, .0075, .0085), melt=.006)
    egg("mouth", (0, .4315, -.3340), (.0300, .0013, .0330), pitch=.07, melt=.0012, sign=-1)
    egg("mouth", (0, .4330, -.3220), (.0125, .0042, .0240), pitch=.07, melt=.002, sign=-1)

    def arm(s, n):
        cone("collar" + n, P(s, .020, .398, -.070), P(s, .046, .352, -.126), .020, .027, melt=.026)
        cone("arm" + n, P(s, .054, .325, -.128), P(s, .064, .262, -.124), .031, .0245, melt=.024)
        cone("arm" + n, P(s, .062, .290, -.134), P(s, .073, .178, -.106), .0235, .0150, melt=.016)
        egg("arm" + n, P(s, .066, .245, -.100), (.0165, .046, .0185), pitch=.14, melt=.014)
        egg("fore" + n, P(s, .073, .166, -.100), (.0120, .0160, .0145), melt=.005)
        cone("fore" + n, P(s, .073, .160, -.107), P(s, .067, .046, -.138), .0160, .0088, melt=.005)
        egg("fore" + n, P(s, .073, .130, -.114), (.0160, .036, .0180), pitch=.22, melt=.012)
        # The hand lies flat, its fingers short and side by side, the thumb small and set far back.
        cone("hand" + n, P(s, .0665, .040, -.142), P(s, .0660, .021, -.180), .0086, .0078, melt=.0025)
        egg("hand" + n, P(s, .0660, .0215, -.1760), (.0160, .0070, .0205), pitch=-.32, melt=.0045)
        for i, (x, long_) in enumerate(((-.0125, .82), (-.0043, 1.), (.0040, 1.04), (.0118, .84))):
            fan = x * .35
            a = np.array([.066 + x, .0165, -.1900])
            b = a + np.array([fan * .5, -.0050, -.0235 * long_])
            c = b + np.array([fan * .4, -.0042, -.0190 * long_])
            cone("fingers" + n, P(s, *a), P(s, *b), .0047, .0040, melt=.0022)
            cone("tips" + n, P(s, *b), P(s, *c), .0040, .0033, melt=.0016)
        cone("thumb" + n, P(s, .0555, .0270, -.1590), P(s, .0480, .0165, -.1700), .0050, .0042, melt=.0030)
        cone("thumb" + n, P(s, .0480, .0165, -.1700), P(s, .0450, .0098, -.1805), .0042, .0032, melt=.0016)
    both(arm)

    def leg(s, n):
        egg("thigh" + n, P(s, .036, .325, .158), (.032, .044, .048), melt=.024)
        cone("thigh" + n, P(s, .044, .305, .145), P(s, .066, .200, .100), .041, .0225, melt=.022)
        egg("thigh" + n, P(s, .052, .262, .150), (.026, .050, .032), pitch=.35, melt=.018)
        egg("shin" + n, P(s, .066, .188, .094), (.0165, .0180, .0165), melt=.010)
        cone("shin" + n, P(s, .066, .180, .104), P(s, .056, .058, .160), .0190, .0100, melt=.006)
        egg("shin" + n, P(s, .064, .140, .134), (.0165, .038, .0190), pitch=-.45, melt=.012)
        cone("foot" + n, P(s, .055, .046, .166), P(s, .055, .016, .176), .0102, .0094, melt=.004)
        cone("foot" + n, P(s, .055, .034, .150), P(s, .060, .017, .084), .0112, .0084, melt=.005)
        egg("foot" + n, P(s, .0595, .0160, .0940), (.0160, .0074, .0240), melt=.0045)
        for i, (x, long_) in enumerate(((-.0120, .86), (-.0040, 1.), (.0042, 1.), (.0118, .80))):
            a = np.array([.0605 + x, .0150, .0790])
            b = a + np.array([x * .10, -.0030, -.0240 * long_])
            c = b + np.array([x * .08, -.0035, -.0170 * long_])
            cone("toes" + n, P(s, *a), P(s, *b), .0048, .0042, melt=.0022)
            cone("toes" + n, P(s, *b), P(s, *c), .0042, .0034, melt=.0016)
        # The great toe stands off like a thumb: a foot grips as well as a hand.
        cone("hallux" + n, P(s, .0470, .0240, .1200), P(s, .0375, .0135, .0980), .0072, .0056, melt=.005)
        cone("hallux" + n, P(s, .0375, .0135, .0980), P(s, .0355, .0095, .0830), .0056, .0040, melt=.0016)
        # The bare pads a macaque sits on.
        egg("pelvis", P(s, .0165, .3080, .1960), (.0125, .0170, .0075), pitch=-.25, melt=.006)
    both(leg)

    for i in range(6):
        r = .0112 - .0011 * i
        cone(f"tail{i + 1}", TAIL[i], TAIL[i + 1], r, r - .0011, melt=.012 if i == 0 else .004)


sculpt()
S = np.array([s[:20] for s in SHAPES], np.float64)
S_KIND, S_MELT, S_A, S_B, S_R, S_T, S_SIGN = S[:, 0].astype(np.int64), S[:, 1], S[:, 2:5], S[:, 5:8], S[:, 8:10], S[:, 10:19].reshape(-1, 3, 3), S[:, 19]


@nb.njit(cache=True, fastmath=True)
def shape(kind, a, b, r, t, x, y, z):
    if kind == 0:  # a cone with round ends
        bx, by, bz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
        px, py, pz = x - a[0], y - a[1], z - a[2]
        l2 = bx * bx + by * by + bz * bz
        rr = r[0] - r[1]
        a2 = l2 - rr * rr
        il2 = 1. / l2
        yy = px * bx + py * by + pz * bz
        zz = yy - l2
        qx, qy, qz = px * l2 - bx * yy, py * l2 - by * yy, pz * l2 - bz * yy
        x2 = qx * qx + qy * qy + qz * qz
        y2, z2 = yy * yy * l2, zz * zz * l2
        k = np.sign(rr) * rr * rr * x2
        if np.sign(zz) * a2 * z2 > k:
            return np.sqrt(x2 + z2) * il2 - r[1]
        if np.sign(yy) * a2 * y2 < k:
            return np.sqrt(x2 + y2) * il2 - r[0]
        return (np.sqrt(x2 * a2 * il2) + yy * rr) * il2 - r[0]
    px, py, pz = x - a[0], y - a[1], z - a[2]
    ux = t[0, 0] * px + t[0, 1] * py + t[0, 2] * pz
    uy = t[1, 0] * px + t[1, 1] * py + t[1, 2] * pz
    uz = t[2, 0] * px + t[2, 1] * py + t[2, 2] * pz
    k0 = np.sqrt((ux / b[0]) ** 2 + (uy / b[1]) ** 2 + (uz / b[2]) ** 2)
    k1 = np.sqrt((ux / b[0] ** 2) ** 2 + (uy / b[1] ** 2) ** 2 + (uz / b[2] ** 2) ** 2)
    if k1 < 1e-9:
        return -min(b[0], b[1], b[2])
    return k0 * (k0 - 1.) / k1


@nb.njit(cache=True, fastmath=True)
def field(kind, melt, a, b, r, t, sign, use, n, x, y, z):
    d = 1.
    for u in range(n):
        i = use[u]
        e = shape(kind[i], a[i], b[i], r[i], t[i], x, y, z)
        k = melt[i]
        if sign[i] > 0:
            h = max(k - abs(d - e), 0.) / k
            d = min(d, e) - h * h * k * .25
        else:
            h = max(k - abs(d + e), 0.) / k
            d = max(d, -e) + h * h * k * .25
    return d


@nb.njit(cache=True, parallel=True, fastmath=True)
def fill(kind, melt, a, b, r, t, sign, lo, cell, shape_, low, high):
    out = np.full(shape_, .03, np.float32)
    B = 16
    nx, ny, nz = (shape_[0] + B - 1) // B, (shape_[1] + B - 1) // B, (shape_[2] + B - 1) // B
    for block in nb.prange(nx * ny * nz):
        bi, bj, bk = block // (ny * nz), block // nz % ny, block % nz
        x0, y0, z0 = lo[0] + bi * B * cell, lo[1] + bj * B * cell, lo[2] + bk * B * cell
        use = np.empty(len(kind), np.int64)
        n = 0
        near = False
        for i in range(len(kind)):
            m = melt[i] + .004
            if high[i, 0] + m < x0 or low[i, 0] - m > x0 + B * cell or high[i, 1] + m < y0 or low[i, 1] - m > y0 + B * cell or high[i, 2] + m < z0 or low[i, 2] - m > z0 + B * cell:
                continue
            use[n] = i
            n += 1
        if n == 0:
            continue
        for i in range(bi * B, min(shape_[0], bi * B + B)):
            for j in range(bj * B, min(shape_[1], bj * B + B)):
                for k in range(bk * B, min(shape_[2], bk * B + B)):
                    out[i, j, k] = field(kind, melt, a, b, r, t, sign, use, n, lo[0] + i * cell, lo[1] + j * cell, lo[2] + k * cell)
    return out


@nb.njit(cache=True, parallel=True, fastmath=True)
def at_points(kind, melt, a, b, r, t, sign, p):
    n = len(p)
    d, g = np.empty(n), np.empty((n, 3))
    use = np.arange(len(kind))
    e = .0004
    for i in nb.prange(n):
        x, y, z = p[i]
        d[i] = field(kind, melt, a, b, r, t, sign, use, len(kind), x, y, z)
        g[i, 0] = field(kind, melt, a, b, r, t, sign, use, len(kind), x + e, y, z) - field(kind, melt, a, b, r, t, sign, use, len(kind), x - e, y, z)
        g[i, 1] = field(kind, melt, a, b, r, t, sign, use, len(kind), x, y + e, z) - field(kind, melt, a, b, r, t, sign, use, len(kind), x, y - e, z)
        g[i, 2] = field(kind, melt, a, b, r, t, sign, use, len(kind), x, y, z + e) - field(kind, melt, a, b, r, t, sign, use, len(kind), x, y, z - e)
        g[i] /= np.sqrt((g[i] ** 2).sum()) + 1e-12
    return d, g


@nb.njit(cache=True, parallel=True, fastmath=True)
def each_shape(kind, a, b, r, t, p):
    out = np.empty((len(p), len(kind)), np.float32)
    for i in nb.prange(len(p)):
        for j in range(len(kind)):
            out[i, j] = shape(kind[j], a[j], b[j], r[j], t[j], p[i, 0], p[i, 1], p[i, 2])
    return out


ARGS = (S_KIND, S_MELT, S_A, S_B, S_R, S_T, S_SIGN)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def body():
    low = np.where(S_KIND[:, None] == 0, np.minimum(S_A, S_B) - S_R.max(1)[:, None], S_A - S_B.max(1)[:, None])
    high = np.where(S_KIND[:, None] == 0, np.maximum(S_A, S_B) + S_R.max(1)[:, None], S_A + S_B.max(1)[:, None])
    solid = S_SIGN > 0
    lo, hi = low[solid].min(0) - .008, high[solid].max(0) + .008
    dims = tuple(int(v) for v in np.ceil((hi - lo) / CELL))
    grid = fill(*ARGS, lo, CELL, dims, low, high)
    v, f, _, _ = marching_cubes(grid, 0.)
    v = v * CELL + lo
    # The largest piece only.
    m = trimesh.Trimesh(v, f, process=False)
    parts = trimesh.graph.connected_components(m.face_adjacency, nodes=np.arange(len(f)), min_len=100)
    keep = max(parts, key=len)
    f = f[keep]
    used, f = np.unique(f, return_inverse=True)
    v, f = v[used], f.reshape(-1, 3)
    for _ in range(3):
        d, n = at_points(*ARGS, v)
        v = v - n * np.clip(d, -.001, .001)[:, None]
    _, n = at_points(*ARGS, v)
    # Faces look outward.
    fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if (fn * n[f[:, 0]]).sum() < 0:
        f = f[:, ::-1]
    return v, n, f


def ring(f, count):
    """The average over a vertex's neighbours."""
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    e = np.concatenate([e, e[:, ::-1]])
    m = sparse.csr_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (count, count))
    m.data[:] = 1
    return sparse.diags(1 / np.maximum(1, np.asarray(m.sum(1)).ravel())) @ m


def bind(v, f):
    """How much each vertex follows each bone."""
    d = each_shape(S_KIND, S_A, S_B, S_R, S_T, v)
    names = sorted({o for o in OWNER if o != "mouth"})
    reach = np.stack([d[:, [i for i, o in enumerate(OWNER) if o == n and S_SIGN[i] > 0]].min(1) for n in names], 1)
    near = reach.min(1, keepdims=True)
    soft = np.where(v[:, 1] < .045, .0022, .0080)[:, None]
    w = np.exp(-np.maximum(0, reach - near) / soft)
    out = np.zeros((len(v), len(BONES)))
    for j, n in enumerate(names):
        if n != "trunk":
            out[:, INDEX[n]] += w[:, j]
    # Along the trunk the spine's joints share by length; up the neck, by the way along it.
    t = w[:, names.index("trunk")]
    z = v[:, 2]
    knots = [("pelvis", .118), ("spine1", .040), ("spine2", -.040), ("chest", -.112)]
    along = np.dot(v - np.array([0, .372, -.150]), np.array([0, .69, -.72])) / .095
    up = smooth(-.10, .55, along)
    for i, (n, at) in enumerate(knots):
        before = knots[i - 1][1] if i else at + 1
        after = knots[i + 1][1] if i + 1 < 4 else at - 1
        h = np.where(z > at, 1 - smooth(at, before, z), smooth(after, at, z))
        out[:, INDEX[n]] += t * h * (1 - up)
    top = smooth(.62, 1.10, along)
    out[:, INDEX["neck"]] += t * up * (1 - top)
    out[:, INDEX["head"]] += t * up * top
    out /= out.sum(1, keepdims=True)
    # Nothing on the head follows the trunk, and the jaw's edge stays sharp at the mouth.
    m = ring(f, len(v))
    face = off_head(v)
    lips = (face[:, 2] < -.268) & (face[:, 1] > .405)
    rounds = np.where(v[:, 1] < .045, 3, 14)
    for i in range(14):
        new = m @ out
        go = (rounds > i) & ~lips
        out[go] = .4 * out[go] + .6 * new[go]
    # Above and below the slit, all or nothing; behind it, easing.
    cut = .4298 + (face[:, 2] + .31) * -.07
    # Behind the corner of the mouth the cheek stretches over a wide band.
    band = .0011 + .0125 * smooth(-.311, -.286, face[:, 2])
    under = smooth(band, -band, face[:, 1] - cut)
    back = smooth(-.258, -.288, face[:, 2])
    share = (under * back)[lips]
    h, j = INDEX["head"], INDEX["jaw"]
    out[lips] = 0
    out[np.ix_(np.where(lips)[0], [h, j])] = np.stack([1 - share, share], 1)
    # The scalp slides over the brow when a macaque raises it.
    brow = np.exp(-((face[:, 1] - .4835) / .007) ** 2 - ((face[:, 2] + .300) / .014) ** 2) * (face[:, 2] < -.27)
    out *= (1 - .85 * brow)[:, None]
    out[:, INDEX["brow"]] += .85 * brow
    return out / out.sum(1, keepdims=True)


def srgb(code):
    return np.array([int(code[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def coat(v, n, w):
    """Colour, length of fur (of 30 mm) and how it is combed, for each vertex."""
    x, y, z = np.abs(v[:, 0]), v[:, 1], v[:, 2]
    hy, hz = off_head(v)[:, 1:].T
    on = lambda *names: sum(w[:, INDEX[k]] for k in names)
    lr = lambda k: on(k + "L", k + "R")
    head = on("head", "jaw", "brow")
    back = smooth(-.3, .7, n[:, 1])
    hind = smooth(-.02, .12, z)
    color = np.tile(srgb("7f6c50"), (len(v), 1))

    def lay(code, k):
        nonlocal color
        color = color + (srgb(code) - color) * np.clip(k, 0, 1)[:, None]

    # Brown and olive over the shoulders, golden towards the rump and the thighs, pale beneath.
    lay("8d7350", smooth(-.10, .02, z) * (1 - head))
    lay("9f7545", hind * smooth(-.55, .35, n[:, 1]) * (1 - .4 * lr("shin")))
    lay("946b41", lr("thigh") * .75)
    lay("8c7657", lr("shin") * .8)
    lay("857a68", (lr("arm") + lr("fore")) * .8)
    lay("76695a", lr("hand") + lr("foot"))
    belly = smooth(.05, -.75, n[:, 1]) * (1 - head) * smooth(.12, .2, y)
    inner = smooth(-.1, -.75, n[:, 0] * np.sign(v[:, 0])) * (lr("arm") + lr("fore") + lr("thigh") + lr("shin"))
    lay("cbbda6", belly * .9)
    lay("c6b69c", inner * .8)
    lay("85704f", head * smooth(.462, .492, hy))
    lay("bfae8d", head * smooth(.440, .425, hy) * .8)
    tail = sum(w[:, INDEX[f"tail{i + 1}"]] for i in range(6))
    lay("6f5b42", tail * .7)

    length = np.full(len(v), .60)
    length += .32 * lr("collar") + .22 * smooth(-.02, -.12, z) * back * (1 - head)
    length -= .22 * smooth(.0, -.9, n[:, 1]) * (1 - head)
    length = length * (1 - .30 * lr("fore")) * (1 - .22 * lr("shin"))
    length = np.where(head > .5, .34 + .34 * smooth(-.285, -.245, hz), length)
    length = length * (1 - .35 * tail)
    paws = lr("hand") + lr("foot") + lr("fingers") + lr("tips") + lr("thumb") + lr("toes") + lr("hallux")

    # Bare skin: the face up to the brow, the ears, palms and soles, and the seat.
    ex, ey = x - EYE[0], y - EYE[1]
    face = smooth(-.274, -.290, hz) * smooth(.0400, .0290, np.hypot(x, (hy - .4540) * np.where(hy > .454, 1.02, .92)))
    face = np.maximum(face, smooth(-.3200, -.3300, hz))
    face *= smooth(.4880, .4800, hy)
    ears = smooth(.0360, .0395, x) * smooth(.452, .458, hy) * (np.abs(hz + .250) < .022)
    palms = np.clip(lr("fingers") + lr("tips") + lr("thumb") + lr("toes") + lr("hallux"), 0, 1)
    palms = np.maximum(palms, (lr("hand") + lr("foot")) * smooth(.1, -.5, n[:, 1]))
    seat = np.exp(-(((x - .0165) / .0145) ** 4 + ((y - .306) / .021) ** 4)) * smooth(.180, .192, z) * smooth(-.1, .4, n[:, 2]) * (1 - np.clip(tail * 3, 0, 1))
    skin = np.clip(np.maximum.reduce([face, ears, palms, seat]), 0, 1)
    lay("7c665a", skin * palms)
    lay("b98877", np.maximum(face, ears * .85))
    lay("a06558", face * np.exp(-((np.hypot(ex / 1.25, ey) - .0125) / .0042) ** 2) * .6)
    lay("a9685b", face * np.exp(-((x / .012) ** 2 + ((hy - .455) / .008) ** 2)) * smooth(-.33, -.35, hz) * .5)
    lay("a07a6c", face * smooth(-.318, -.335, hz) * smooth(.447, .437, hy) * .6)
    lay("a4524b", seat)
    # Nostrils, the line of the mouth and all that lies inside it are dark.
    d = each_shape(S_KIND, S_A, S_B, S_R, S_T, v)
    mouth = d[:, [i for i, o in enumerate(OWNER) if o == "mouth"]].min(1)
    lay("5b2320", smooth(.0016, .0002, mouth) * smooth(-.27, -.29, hz))
    hole = d[:, [i for i, o in enumerate(OWNER) if S_SIGN[i] < 0 and o == "head"][:2]].min(1)
    lay("2c1613", smooth(.0010, .0001, hole))
    length = length * (1 - np.clip(skin * 1.4 - .1, 0, 1)) * (1 - .72 * np.clip(paws, 0, 1))
    length = np.where(length < .03, 0, np.clip(length, 0, 1))

    # Hair runs back along the body, down the limbs and out along the tail.
    comb = np.zeros((len(v), 3))
    comb += np.array([0, -.15, 1.]) * on("pelvis", "spine1", "spine2", "chest", "neck")[:, None]
    comb += np.array([0, .25, 1.]) * head[:, None]
    comb += np.stack([np.sign(v[:, 0]) * .35, -.4 * np.ones(len(v)), .75 * np.ones(len(v))], 1) * lr("collar")[:, None]
    comb += np.array([0, -1., .22]) * (lr("arm") + lr("thigh") + lr("shin"))[:, None]
    comb += np.array([0, -.8, .55]) * lr("fore")[:, None]
    comb += np.array([0, -.3, -1.]) * (lr("hand") + lr("foot") + lr("fingers") + lr("toes"))[:, None]
    for i in range(6):
        d = np.subtract(TAIL[i + 1], TAIL[i])
        comb += d / np.linalg.norm(d) * w[:, INDEX[f"tail{i + 1}"]][:, None]
    comb -= n * (comb * n).sum(1, keepdims=True)
    comb /= np.linalg.norm(comb, axis=1, keepdims=True) + 1e-9
    kind = np.where(mouth < .0006, 3, 0)
    return color, length, comb, skin, kind


def shade(v, n, faces):
    """How much sky each vertex sees past the animal's own body."""
    m = trimesh.Trimesh(v, faces, process=False)
    from trimesh.ray.ray_pyembree import RayMeshIntersector
    ray = RayMeshIntersector(m)
    k = 48
    i = np.arange(k) + .5
    r, a = np.sqrt(i / k), i * 2.39996
    disc = np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / k)], 1)
    t = np.cross(n, np.where(np.abs(n[:, :1]) > .8, np.array([[0, 1., 0]]), np.array([[1., 0, 0]])))
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    b = np.cross(n, t)
    seen = np.zeros(len(v))
    for q in disc:
        way = t * q[0] + b * q[1] + n * q[2]
        hit = ray.intersects_first(v + n * .0008, way) >= 0
        seen += ~hit
    return seen / k


# ---------------------------------------------------------------- small separate pieces: eyes, lids, teeth, nails
def ball(at, r, rows, cols, part, hinge=False):
    """A grid over part of a sphere: part gives the range of angles down from +y and round from -z; or, hinged like a lid,
    round the x axis from +y to -z, and along that axis."""
    (t0, t1), (a0, a1) = part
    t, a = np.meshgrid(np.linspace(t0, t1, rows), np.linspace(a0, a1, cols), indexing="ij")
    n = np.stack([np.sin(a), np.cos(a) * np.cos(t), -np.cos(a) * np.sin(t)] if hinge else [np.sin(t) * np.sin(a), np.cos(t), -np.sin(t) * np.cos(a)], -1).reshape(-1, 3)
    i = np.arange(rows * cols).reshape(rows, cols)
    q = np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 4)
    f = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
    v = np.asarray(at) + n * r
    fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    return v, n, np.where(((fn * n[f[:, 0]]).sum(1) < 0)[:, None], f[:, ::-1], f)


def pieces(level):
    """Vertices with their one bone, colour, kind (1 eye, 2 tooth or nail, 4 lid) and place on the eye."""
    out = []
    fine = [14, 9, 5, 0][level]
    if not fine:
        return out
    for s, n in ((-1, "L"), (1, "R")):
        at = mirrored(s, EYE)
        v, nn, f = ball(at, EYE_R, fine, fine + 2, ((.35, np.pi - .35), (-1.35, 1.35)))
        on = (v - at) / EYE_R
        out.append((v, nn, f, "eye" + n, srgb("b8742c"), 1, on[:, [0, 1]]))
        # Lids are caps a little larger than the eye. At rest they lie open; the shader's bones close them.
        for name, part, tone in (("upper lids", (-.75, 1.10), "a87666"), ("lower lids", (2.00, 3.40), "ab7a6b")):
            v, nn, f = ball(at, EYE_R + (.0011 if name[0] == "u" else .0008), max(5, fine // 2 + 2), fine + 2, (part, (-1.5, 1.5)), hinge=True)
            out.append((v, nn, f, name, srgb(tone), 4, None))
    if level > 1:
        return out
    for owner, y, up in (("head", .4378, -1), ("jaw", .4262, 1)):
        for s in (-1, 1):
            for i in range(6):
                # Four small cutters, a dagger of a canine, and the first cheek teeth.
                x, z, r, long_ = [(.0018, -.3490, .0017, .0050), (.0052, -.3478, .0016, .0046), (.0088, -.3440, .0021, .0115 if up < 0 else .0085), (.0112, -.3380, .0021, .0046), (.0126, -.3325, .0022, .0044), (.0138, -.3265, .0023, .0042)][i]
                z += .0035 if owner == "jaw" else 0
                a = on_head((s * x, y, z))
                ring_ = 6
                ang = np.linspace(0, 2 * np.pi, ring_, endpoint=False)
                circle = np.stack([np.cos(ang), 0 * ang, np.sin(ang)], 1)
                v = np.concatenate([a + circle * r, a + circle * r * .8 + [0, up * long_ * .55, 0], [a + [0, up * long_, .0006]]])
                nn = np.concatenate([circle, circle, [[0, up, 0]]])
                f = []
                for k in range(ring_):
                    m = (k + 1) % ring_
                    f += [[k, m, ring_ + m], [k, ring_ + m, ring_ + k], [ring_ + k, ring_ + m, 2 * ring_]]
                f = np.array(f)
                fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
                f = np.where(((fn * nn[f[:, 0]]).sum(1) < 0)[:, None], f[:, ::-1], f)
                out.append((v, nn, f, owner, srgb("e3d8bd"), 2, None))
    # A tongue.
    v, nn, f = ball((0, 0, 0), 1, 7, 9, ((.05, np.pi - .05), (-np.pi, np.pi)))
    k = np.array([.0085, .0028, .0200])
    out.append((v * k + on_head((0, .4272, -.3200)), nn / k / np.linalg.norm(nn / k, axis=1, keepdims=True), f, "jaw", srgb("a8605c"), 2, None))
    # Dark nails on fingers and toes.
    for s, n in ((-1, "L"), (1, "R")):
        for x, long_ in ((-.0125, .82), (-.0043, 1.), (.0040, 1.04), (.0118, .84)):
            at = np.array([s * (.066 + x * (1 + .35 * .9)), .0107, -.1900 - .0400 * long_])
            v, nn, f = ball((0, 0, 0), 1, 4, 5, ((.1, 1.5), (-np.pi, np.pi)))
            k = np.array([.0026, .0016, .0044])
            out.append((v * k + at, nn, f, "tips" + n, srgb("3c302b"), 2, None))
        for x, long_ in ((-.0120, .86), (-.0040, 1.), (.0042, 1.), (.0118, .80)):
            at = np.array([s * (.0605 + x * 1.18), .0117, .0790 - .0385 * long_])
            v, nn, f = ball((0, 0, 0), 1, 4, 5, ((.1, 1.5), (-np.pi, np.pi)))
            k = np.array([.0026, .0016, .0040])
            out.append((v * k + at, nn, f, "toes" + n, srgb("3c302b"), 2, None))
    return out


def thin(index, v, extra, count):
    """meshoptimizer's simplification by shape and colour. Its Python wrapper leaves out the argument types."""
    call = mo.simplifier.lib.meshopt_simplifyWithAttributes
    u, r, z = ctypes.POINTER(ctypes.c_uint), ctypes.POINTER(ctypes.c_float), ctypes.c_size_t
    call.argtypes, call.restype = [u, u, z, r, z, z, r, z, r, z, ctypes.c_void_p, z, ctypes.c_float, ctypes.c_uint, r], z
    out = np.empty_like(index)
    v, extra = np.ascontiguousarray(v, np.float32), np.ascontiguousarray(extra, np.float32)
    share = np.array([.012, .012, .012, .02, .02], np.float32)
    p = lambda a, t: a.ctypes.data_as(t)
    return out, call(p(out, u), p(index, u), len(index), p(v, r), len(v), 12, p(extra, r), extra.shape[1] * 4, p(share, r), len(share), None, count * 3, 1., 0, None)


def top4(w):
    order = np.argsort(-w, 1)[:, :4]
    k = np.take_along_axis(w, order, 1)
    k = np.where(k < .02, 0, k)
    k /= k.sum(1, keepdims=True)
    q = np.floor(k * 255 + .5).astype(int)
    q[:, 0] += 255 - q.sum(1)  # The shader counts on a sum of exactly one.
    return order.astype(np.uint8), q.astype(np.uint8)


def main(target):
    v, n, f = body()
    print("skin", len(v), len(f))
    w = bind(v, f)
    color, length, comb, skin, kind = coat(v, n, w)
    # Thinning looks at a swollen face and swollen hands, so that they keep their shape longest.
    big = v.copy()
    head = w[:, [INDEX[k] for k in ("head", "jaw", "brow")]].sum(1)
    front = head * smooth(-.262, -.29, off_head(v)[:, 2])
    c = on_head((0, .455, -.31))
    big += (v - c) * (1.9 * front)[:, None]
    for names, c, g in ((("handL", "fingersL", "tipsL", "thumbL"), mirrored(-1, KNUCKLE), .9), (("handR", "fingersR", "tipsR", "thumbR"), mirrored(1, KNUCKLE), .9), (("footL", "toesL", "halluxL"), mirrored(-1, BALL), .6), (("footR", "toesR", "halluxR"), mirrored(1, BALL), .6)):
        k = w[:, [INDEX[q] for q in names]].sum(1)
        big += (v - np.asarray(c)) * (g * k)[:, None]
    levels = []
    flat = f.astype(np.uint32).ravel()
    extra = np.concatenate([color, length[:, None], skin[:, None]], 1).astype(np.float32)
    for count in (13000, 4200, 1300, 420):
        index, got = thin(flat, big, extra, count)
        g = index[:got].reshape(-1, 3).astype(int)
        levels.append(g)
        print("level", count, len(g))
    seen = shade(v, n, levels[0])
    ids, weights = top4(w)
    out = bytearray(b"MACQ")
    out += struct.pack("<I", len(BONES))
    for name, parent, at in BONES:
        raw = name.encode()
        out += struct.pack("<B", len(raw)) + raw + struct.pack("<h3f", INDEX[parent] if parent else -1, *at)
    out += struct.pack("<I", len(levels))
    for level, g in enumerate(levels):
        used, g = np.unique(g, return_inverse=True)
        g = g.reshape(-1, 3)
        P_, N_, C_ = [v[used]], [n[used]], [np.concatenate([color[used], length[used, None]], 1)]
        T_, U_ = [comb[used]], [np.stack([seen[used], skin[used]], 1)]
        I_, W_, K_ = [ids[used]], [weights[used]], [kind[used]]
        F_, count = [g], len(used)
        for pv, pn, pf, owner, tone, k, on in pieces(level):
            m = len(pv)
            P_.append(pv); N_.append(pn); C_.append(np.concatenate([np.tile(tone, (m, 1)), np.zeros((m, 1))], 1))
            T_.append(np.tile([0., 0, 1], (m, 1))); U_.append(np.stack([np.full(m, .8), np.ones(m)], 1) if on is None else on * .5 + .5)
            i4 = np.zeros((m, 4), np.uint8); i4[:, 0] = INDEX[owner]
            w4 = np.zeros((m, 4), np.uint8); w4[:, 0] = 255
            I_.append(i4); W_.append(w4); K_.append(np.full(m, k)); F_.append(pf + count)
            count += m
        P_, N_, C_, T_, U_, I_, W_, K_, F_ = (np.concatenate(q) for q in (P_, N_, C_, T_, U_, I_, W_, K_, F_))
        # Godot draws faces whose corners run clockwise.
        F_ = F_[:, ::-1]
        out += struct.pack("<II", len(P_), len(F_))
        out += P_.astype("<f4").tobytes() + N_.astype("<f4").tobytes() + T_.astype("<f4").tobytes()
        out += np.clip(C_ * 255 + .5, 0, 255).astype(np.uint8).tobytes() + np.clip(U_ * 255 + .5, 0, 255).astype(np.uint8).tobytes()
        out += I_.astype(np.uint8).tobytes() + W_.astype(np.uint8).tobytes() + K_.astype(np.uint8).tobytes()
        out += F_.astype("<u2").tobytes()
        print("made", len(P_), len(F_))
    Path(target).write_bytes(out)
    print(target, len(out))


if __name__ == "__main__":
    main(sys.argv[1])

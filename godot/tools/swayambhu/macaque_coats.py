"""The macaque's skins: six coats side by side, and the one relief they share.

A male in his prime, two females, an old male, a yearling and an infant. Every hair is a streak
along the lie of the coat; the creases of face, hands and feet are drawn where they run on a living
animal, into the colour and into the relief.
"""

import os
from concurrent.futures import ThreadPoolExecutor

import macaque
import numpy as np
from coat import Canvas, mix, rgb, smooth
from macaque import EYE, FINGERS, TOES, finger, toe
from numba import njit, prange
from PIL import Image

# Mantle, crown, rump and thighs, belly and insides, arms, hands and feet; the face, how red it is
# round the eyes and how weathered; how pale the tips of the hair are.
COATS = dict(
    prime=dict(
        mantle="7f6f55",
        crown="7b6840",
        rump="a06b3a",
        belly="b3a38c",
        arms="786c5b",
        paws="4b4038",
        face="c49785",
        red="a8655a",
        flush=0.45,
        worn=0.35,
        tips=0.35,
    ),
    olive=dict(
        mantle="85785f",
        crown="7c6d4b",
        rump="987047",
        belly="bcb09c",
        arms="857b6b",
        paws="574b42",
        face="cda593",
        red="bd7567",
        flush=0.35,
        worn=0.25,
        tips=0.30,
    ),
    brown=dict(
        mantle="6d5c47",
        crown="66553b",
        rump="895b36",
        belly="a2917a",
        arms="6b5d4c",
        paws="40362f",
        face="b58d7b",
        red="a2645a",
        flush=0.25,
        worn=0.30,
        tips=0.25,
    ),
    old=dict(
        mantle="8b7e6c",
        crown="85775f",
        rump="8f6e4a",
        belly="b9ad9b",
        arms="847a6d",
        paws="463c36",
        face="94604f",
        red="7c4a3e",
        flush=0.40,
        worn=0.80,
        tips=0.65,
    ),
    yearling=dict(
        mantle="857355",
        crown="7c6a48",
        rump="9d774c",
        belly="c0b196",
        arms="83745a",
        paws="6a5a4c",
        face="d2ae9c",
        red="cf8878",
        flush=0.20,
        worn=0.10,
        tips=0.35,
    ),
    infant=dict(
        mantle="5a4531",
        crown="2d221a",
        rump="6b4d31",
        belly="a08c78",
        arms="54432f",
        paws="8d6d60",
        face="d0a898",
        red="cd8c7e",
        flush=0.15,
        worn=0.30,
        tips=0.10,
    ),
)
ACROSS = 3
RELIEF = 0.0012  # metres from the deepest to the highest of the relief


@njit(parallel=True, cache=True)
def _cells(p, out):
    for i in prange(len(p)):
        x, y, z = p[i]
        a, b, c = np.floor(x), np.floor(y), np.floor(z)
        one, two = 9.0, 9.0
        for u in range(-1, 2):
            for v in range(-1, 2):
                for w in range(-1, 2):
                    q, r, s = a + u, b + v, c + w
                    h = np.sin(q * 127.1 + r * 311.7 + s * 74.7) * 43758.5453
                    k = np.sin(q * 269.5 + r * 183.3 + s * 246.1) * 43758.5453
                    m = np.sin(q * 113.5 + r * 271.9 + s * 124.6) * 43758.5453
                    d = (q + h - np.floor(h) - x) ** 2 + (r + k - np.floor(k) - y) ** 2
                    d += (s + m - np.floor(m) - z) ** 2
                    if d < one:
                        one, two = d, one
                    elif d < two:
                        two = d
        out[i] = np.sqrt(two) - np.sqrt(one)


def grain(c, where, size):
    """The fine net of creases that all bare skin has: 0 in a crease, 1 between them."""
    out = np.ones(where.shape, np.float32)
    got = np.empty(where.sum(), np.float32)
    _cells(c.at[where].astype(np.float64) / size, got)
    out[where] = smooth(0.0, 0.28, got)
    return out


def lines(at, wide):
    """Creases one after another: 1 in the middle of each, sharp, 0 between."""
    s = np.abs((at / wide) % 1 - 0.5) * 2
    return smooth(0.45, 1.0, s) ** 1.5


class Places:
    """Where every texel is on the animal, and how much of each part it belongs to."""

    def __init__(self, c):
        # The hair is matted in locks: every edge of colour is ragged with them.
        self.c = c
        own = np.moveaxis(c.extra, -1, 0)
        self.grow, self.bare, face, self.ear, self.palm, _, self.paws, self.tail = own[:8]
        self.head, _, self.lid = own[8:11]
        self.fine, self.thick, self.lick = c.streaks(9, 1), c.streaks(16, 2, 2), c.streaks(30, 3, 4)
        self.wild, self.broad, self.broken = c.noise(38, 5), c.noise(9, 9), c.noise(150, 13, 2)
        self.x, self.y, self.z = np.abs(c.at[..., 0]), c.at[..., 1], c.at[..., 2]
        self.up, self.ahead = self.y - macaque.LEVEL, macaque.FRONT - self.z
        ragged = 0.0009 * self.fine + 0.0012 * self.wild
        edge = np.interp(self.up + ragged, *macaque.MASK)
        self.face = face * smooth(edge + 0.0030, edge - 0.0008, self.x + ragged)
        r = np.stack([self.x, self.y, self.z], -1)
        far = np.linalg.norm((r - [0.0185, 0.302, 0.203]) / [1.0, 1.35, 1.0], axis=-1)
        self.seat = smooth(0.0152, 0.0132, far + 0.4 * ragged)
        self.teat = smooth(0.2585, 0.2545, self.y) * (
            np.hypot(self.x - 0.0245, self.z + 0.115) < 0.0075
        )
        self.r = r

    def creases(self):
        """How deep the skin is folded, 0 to 1, and the grain between."""
        x, up, ahead = self.x, self.up, self.ahead
        warp = 0.35 * self.wild + 0.5 * self.broad
        ex, ey = x - EYE[0], up
        far, turn = np.hypot(ex / 1.18, ey), np.arctan2(ey, ex)
        deep = np.zeros(x.shape, np.float32)

        def fold(at, wide, how):
            nonlocal deep
            # None is as deep all along, and some give out.
            part = 0.25 + 0.75 * smooth(-0.9, 0.7, self.broken + 0.4 * self.wild)
            deep = np.maximum(deep, lines(at + warp * wide * 1.3, wide) * np.clip(how * part, 0, 1))

        face = self.face * (ahead > -0.034)
        # Bags under the eyes, lids, the outer corners, the root of the nose.
        below = smooth(0.35, -0.10, turn) * smooth(-3.3, -2.7, turn)
        fold(
            far,
            0.0033,
            face * below * smooth(0.0105, 0.0125, far) * smooth(0.0250, 0.0140, far) * 0.85,
        )
        above = smooth(0.2, 0.7, turn) * smooth(2.9, 2.3, turn)
        fold(
            far,
            0.0017,
            face * above * smooth(0.0100, 0.0110, far) * smooth(0.0160, 0.0130, far) * 0.8,
        )
        fold(
            turn * 0.0125,
            0.0030,
            face
            * (np.abs(turn) < 0.85)
            * smooth(0.0105, 0.0130, far)
            * smooth(0.026, 0.017, far)
            * 0.8,
        )
        fold(
            up + 0.35 * x,
            0.0034,
            face * smooth(0.0100, 0.0060, x) * smooth(-0.012, -0.002, up) * 0.7,
        )
        # Down the cheeks, slanting from the nose to the jaw, and the furrow round the wings.
        cheek = smooth(0.0105, 0.0150, x) * smooth(-0.013, -0.020, up)
        fold(
            0.80 * up + 0.62 * x - 0.35 * ahead,
            0.0036,
            face * cheek * smooth(-0.047, -0.038, up) * 0.75,
        )
        fold(x - 0.35 * up, 0.0027, face * cheek * 0.35)
        wing = np.exp(-(((np.hypot(x - 0.0050, (up + 0.0345) * 1.05) - 0.0072) / 0.0010) ** 2))
        deep = np.maximum(deep, face * wing * smooth(0.004, 0.008, x) * 0.7)
        # Pleats run into the lips.
        arc = np.arctan2(x / 0.0170, (ahead + 0.010) / 0.0350)
        lip = np.exp(-(((up + 0.0520) / 0.0050) ** 2)) * (ahead > -0.012)
        fold(arc * 0.0235, 0.0021, face * lip * 0.7)
        deep = np.maximum(
            deep, face * np.exp(-((x / 0.0006) ** 2)) * smooth(-0.041, -0.044, up) * 0.6
        )

        # Hands and feet: over each joint, and the lines of the palm and the sole.
        for rows, make in ((FINGERS, finger), (TOES, toe)):
            for off, long_ in rows:
                a, b, d, e = make(off, long_)
                near, along = macaque.to_line(self.r.reshape(-1, 3), [a, b, d, e])
                near, along = near.reshape(x.shape), along.reshape(x.shape)
                on_ = (near < 0.0085) * (
                    np.abs(self.x - np.interp(self.z, [e[2], a[2]], [e[0], a[0]])) < 0.0062
                )
                at1, at2 = np.linalg.norm(b - a), np.linalg.norm(b - a) + np.linalg.norm(d - b)
                joint = np.exp(-(((along - at1) / 0.0036) ** 2)) + np.exp(
                    -(((along - at2) / 0.0026) ** 2)
                )
                joint = joint + np.exp(-((along / 0.0034) ** 2)) * 0.7
                fold(along, 0.0014, on_ * joint * 0.9)
        palm = self.palm * smooth(0.2, -0.3, self.c.n[..., 1])
        hand = palm * (self.z < 0)
        for start, bend, slope in (
            (-0.1705, 0.35, 0.10),
            (-0.1630, 0.55, -0.25),
            (-0.1770, 0.20, 0.3),
        ):
            path = start + slope * (self.x - 0.066) + bend * 10 * (self.x - 0.062) ** 2
            deep = np.maximum(deep, hand * np.exp(-(((self.z - path) / 0.0007) ** 2)) * 0.8)
        fold(self.z + 0.3 * self.x, 0.0062, palm * (self.z > 0) * 0.5)
        fold(np.hypot(self.x - 0.044, self.y - 0.46), 0.0040, self.ear * 0.35)
        return deep


def paint(folder, bones, h, comb, grow, bare, open_, size=2048):
    c = Canvas(size, h, comb, open_, np.c_[grow, bare, h.own])
    s = Places(c)
    skin = c.seen & (
        (s.face > 0.02) | (s.ear > 0.02) | (s.palm > 0.02) | (s.paws > 0.2) | (s.seat > 0.02)
    )
    net, deep = grain(c, skin, 0.00115), s.creases()
    pore = c.noise(900, 31, 2)
    bump = 0.62 + 0.10 * net + 0.05 * pore - 0.55 * deep
    hairy = 0.5 + 0.10 * s.fine + 0.12 * s.thick + 0.07 * s.lick
    naked = np.clip(np.maximum.reduce([s.face, s.ear, s.palm, s.seat, s.teat]), 0, 1)
    height = np.clip(hairy + (bump - hairy) * naked, 0, 1)
    sheet = np.round(np.where(c.seen, height, 0.5) * 255).astype(np.uint8)
    Image.fromarray(sheet).save(os.path.join(folder, "macaque_relief.png"))
    with ThreadPoolExecutor(3) as pool:
        sheets = list(pool.map(lambda k: coat(c, s, net, deep, k), COATS.values()))
    rows = [np.hstack(sheets[i : i + ACROSS]) for i in range(0, len(sheets), ACROSS)]
    to = os.path.join(folder, "macaque_coats.jpg")
    Image.fromarray(np.vstack(rows)).save(to, quality=88, subsampling=0)


def coat(c, s, net, deep, k):
    tone = {n: rgb(k[n]) for n in k if isinstance(k[n], str)}
    x, y, z, n = s.x, s.y, s.z, c.n
    ragged = 0.10 * s.thick + 0.14 * s.lick + 0.25 * s.wild + 0.25 * s.broad
    # Grey-olive over the shoulders, gold over the loins and the thighs, pale beneath and inside.
    out = np.broadcast_to(tone["mantle"], c.at.shape).copy()
    gold = smooth(-0.03, 0.10, z + 0.05 * ragged + 0.06 * (y - 0.36)) * (
        1 - 0.35 * smooth(0.18, 0.08, y)
    )
    out = mix(out, tone["rump"], gold * 0.92)
    fore = smooth(0.300, 0.255, y + 0.03 * ragged) * smooth(-0.045, -0.075, z)
    out = mix(out, tone["arms"], fore)
    shank = smooth(0.175, 0.120, y + 0.03 * ragged) * smooth(0.03, 0.06, z)
    out = mix(out, tone["mantle"], 0.65 * shank)
    trunk = (1 - s.head) * smooth(0.215, 0.250, y)
    under = smooth(0.10, 0.75, -n[..., 1] + 0.30 * ragged) * trunk * smooth(0.36, 0.30, y)
    throat = smooth(-0.05, 0.55, -n[..., 2] + 0.20 * ragged) * smooth(-0.13, -0.17, z) * trunk
    inside = smooth(0.15, 0.80, -np.sign(c.at[..., 0]) * n[..., 0] + 0.25 * ragged) * (x > 0.022)
    inside = inside * (1 - s.head) * smooth(0.05, 0.09, y) * smooth(0.33, 0.28, y)
    out = mix(out, tone["belly"], np.maximum.reduce([under, throat * 0.8, inside * 0.8]))
    out = mix(out, tone["paws"], smooth(0.35, 0.95, s.paws + 0.25 * ragged) * 0.85)
    out = mix(
        out, tone["mantle"] * 0.72, smooth(0.05, 0.5, s.tail) * smooth(-0.3, 0.6, n[..., 2]) * 0.7
    )
    # An olive cap, a dark line of brows, pale cheeks and beard, a dark streak before the ear.
    cap = s.head * smooth(0.002, 0.020, s.up + 0.02 * ragged)
    out = mix(out, tone["crown"], cap)
    side = s.head * smooth(0.012, -0.012, s.up + 0.015 * ragged)
    out = mix(out, tone["belly"] * 0.88 + tone["crown"] * 0.10, side * 0.72)
    out = mix(out, tone["belly"] * 1.08, s.head * smooth(-0.050, -0.062, s.up) * 0.85)
    brow = np.exp(-(((s.up - 0.0165) / 0.0040) ** 2)) * smooth(-0.022, -0.004, s.ahead) * s.head
    out = mix(out, rgb("1d1712"), brow * (0.55 + 0.25 * s.fine))
    hollow = np.exp(-(((x - 0.0335) / 0.0060) ** 2 + ((s.up + 0.020) / 0.0120) ** 2)) * s.head
    out = mix(out, tone["crown"] * 0.35, hollow * smooth(-0.040, -0.020, s.ahead) * 0.7)
    # Every hair is ringed light and dark; long ones end pale.
    tick = smooth(0.7, 2.0, s.fine) * smooth(0.0, 0.5, n[..., 1] + 0.7)
    out = mix(out, out * 0.38, tick * 0.55 * (1 - 0.7 * np.maximum(under, inside)))
    out = mix(out, out * 1.35 + 0.02, smooth(0.8, 2.2, -s.fine + 0.6 * s.thick) * k["tips"])
    shade = 1 + 0.10 * s.fine + 0.11 * s.thick + 0.09 * s.lick + 0.10 * s.broad
    out = out * np.clip(shade, 0.45, 1.7)[..., None]

    # Skin. Blood shows round the eyes and over the cheeks; the muzzle is browner, with short hairs.
    flesh = (
        np.broadcast_to(tone["face"], out.shape) * (1 + 0.10 * s.wild + 0.10 * s.broad)[..., None]
    )
    far = np.hypot((x - EYE[0]) / 1.25, s.up)
    flush = smooth(0.030, 0.012, far) * 0.9 + 0.55 * smooth(-0.040, -0.010, s.up) + 0.25 * s.broad
    flesh = mix(flesh, tone["red"], np.clip(flush, 0, 1) * k["flush"])
    muzzle = smooth(-0.022, -0.040, s.up) * s.head
    grey = mix(tone["face"], rgb("7a5d4f"), np.array(0.45 + 0.4 * k["worn"]))
    flesh = mix(flesh, grey * (1 + 0.12 * s.wild)[..., None], muzzle * (0.35 + 0.3 * k["worn"]))
    spots = smooth(0.42, 0.62, c.noise(210, 71, 2)) * smooth(-0.1, 0.4, c.noise(28, 73, 2))
    flesh = mix(flesh, rgb("4d3127"), spots * (0.20 + 0.55 * k["worn"]))
    flesh = mix(flesh, rgb("2f1d18"), smooth(0.0112, 0.0092, far) * s.lid * 0.85)
    nose = np.hypot(x / 0.8, s.up + 0.0365)
    flesh = mix(flesh, tone["face"] * 0.62, smooth(0.0085, 0.0040, nose) * 0.55)
    parting = np.interp(
        s.ahead,
        [-0.0085, -0.003, 0.006, 0.020, 0.034],
        [-0.0512, -0.0512, -0.0516, -0.0522, -0.0525],
    )
    lip = np.exp(-(((s.up - parting) / 0.0016) ** 2)) * (s.ahead > -0.012)
    flesh = mix(flesh, rgb("4a2a24"), lip * 0.75)
    ears = mix(tone["face"] * 0.92, tone["red"], np.array(0.25 * k["flush"]))
    flesh = mix(flesh, ears * (1 + 0.12 * s.wild)[..., None], s.ear)
    pads = mix(tone["paws"], tone["face"] * 0.55, np.array(0.30))
    flesh = mix(flesh, pads * (1 + 0.15 * s.wild)[..., None], smooth(0.2, 0.7, s.paws))
    flesh = mix(flesh, mix(tone["face"], tone["red"], np.array(0.55)) * 0.75, s.seat)
    flesh = mix(flesh, mix(tone["face"], tone["red"], np.array(0.35)), s.teat)
    flesh = (
        flesh
        * (1 - 0.42 * deep * (0.6 + 0.6 * k["worn"]))[..., None]
        * (0.86 + 0.16 * net)[..., None]
    )
    # Sparse short hairs on it: white about the lips, dark on the brow and the cheeks.
    few = smooth(1.25, 1.9, s.fine)
    flesh = mix(flesh, rgb("c9bda9"), few * smooth(-0.036, -0.048, s.up) * s.head * 0.6)
    flesh = mix(flesh, rgb("3a2b20"), few * smooth(-0.030, -0.004, s.up) * s.head * 0.35)
    flesh = mix(flesh, out, s.ear * smooth(1.0, 1.8, s.fine) * 0.5)
    naked = np.maximum.reduce([s.face, 0.9 * s.ear, s.palm, s.seat, s.teat])
    out = mix(out, flesh, naked)
    out = out * (0.55 + 0.45 * np.clip(c.open, 0, 1))[..., None]
    sheet = c.picture(out)
    sheet[-24:, -24:] = 12
    return sheet

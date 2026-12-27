"""Sculpts Swayambhu's rhesus macaque and binds it to its bones.

`python macaque.py ../../swayambhu` writes the body (macaque.hide), the coats and the relief of
its skin (macaque_coats.jpg, macaque_relief.png), in the environment of tools/fleet/build.py. The
same script gives the same bytes. It takes some three minutes.

The shapes and the painting are those of tools/animals. Lengths come from adult male Macaca
mulatta: trunk 48 cm, humerus 13, radius 13.5, femur 15, tibia 14.5, tail 22, crown to chin 12
(docs/swayambhu-research.md); the forms were drawn after photographs of free-ranging animals.
Metres, y up, the animal looks along -z; its right is +x.
"""

import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "animals"))

from cow import ironed  # noqa: E402
from hide import KINDS, Hide, ball, cone, smooth, thinner, unit  # noqa: E402
from sculpt import Ball, Clay, Loft, biggest, eased  # noqa: E402

UP, AHEAD = (0, 1, 0), (0, 0, -1)
# The eyes are the middle of the head's own axes: how far out, how far up and how far ahead.
LEVEL, FRONT = 0.4680, -0.2900


def on(out, up, ahead):
    return np.array([out, LEVEL + up, FRONT - ahead], float)


EYE, EYE_R = on(0.0157, 0, 0), 0.0090
HINGE = on(0, -0.034, -0.044)  # where the jaw turns
GAPE = np.radians(11.0)  # it is sculpted with its mouth open so far

HIP, KNEE, ANKLE = (0.045, 0.318, 0.150), (0.066, 0.186, 0.098), (0.055, 0.048, 0.163)
BALL, TOE = (0.060, 0.016, 0.078), (0.061, 0.010, 0.052)
COLLAR, SHOULDER = (0.030, 0.372, -0.120), (0.060, 0.292, -0.132)
ELBOW, WRIST = (0.073, 0.170, -0.104), (0.066, 0.040, -0.140)
KNUCKLE, TIP = (0.066, 0.016, -0.190), (0.066, 0.009, -0.214)
THUMB, HALLUX = (0.052, 0.030, -0.156), (0.045, 0.026, 0.118)
TAIL = [
    (0, 0.352, 0.192),
    (0, 0.342, 0.232),
    (0, 0.318, 0.264),
    (0, 0.286, 0.285),
    (0, 0.252, 0.298),
    (0, 0.218, 0.306),
    (0, 0.186, 0.311),
]


def trunk(c):
    """A deep, narrow, keeled chest, a drawn-in waist, a level back."""
    z = [-0.195, -0.160, -0.115, -0.060, 0.000, 0.050, 0.100, 0.145, 0.180, 0.204]
    y = [0.352, 0.345, 0.338, 0.332, 0.330, 0.331, 0.330, 0.325, 0.322, 0.322]
    top = [0.386, 0.402, 0.407, 0.404, 0.398, 0.394, 0.393, 0.388, 0.373, 0.350]
    side = [0.040, 0.054, 0.061, 0.067, 0.069, 0.066, 0.058, 0.052, 0.042, 0.022]
    low = [0.295, 0.265, 0.247, 0.240, 0.244, 0.256, 0.272, 0.284, 0.293, 0.303]
    rounds = []
    for m, t, s, q in zip(y, top, side, low, strict=True):
        a, b = t - m, m - q
        ridge, keel = (r * s / np.hypot(r, s) * np.sqrt(2) for r in (a, b))
        rounds.append((a, 0.96 * ridge, s, 0.96 * keel, b))
    c.add(Loft(np.c_[np.zeros(len(z)), y, z], rounds, UP, 0.03))
    # Hollows before the thigh and behind the shoulder.
    c.add(Ball((0.090, 0.300, 0.072), (0.020, 0.036, 0.026), blend=0.030, less=True))
    c.add(Ball((0.090, 0.330, -0.045), (0.020, 0.050, 0.014), blend=0.028, less=True))
    # Neck and nape: thick, set low, running up to the back of the skull.
    c.add(
        Loft(
            [(0, 0.350, -0.105), (0, 0.388, -0.160), (0, 0.424, -0.198), (0, 0.458, -0.222)],
            [
                (0.064, 0.056, 0.070),
                (0.055, 0.050, 0.064),
                (0.047, 0.044, 0.048),
                (0.03, 0.037, 0.03),
            ],
            (0, 0.75, 0.66),
            0.035,
        )
    )
    # The muscle that carries the head, from the withers to the crest of the skull.
    c.add(
        Loft(
            [
                (0, 0.388, -0.060),
                (0.004, 0.414, -0.115),
                (0.006, 0.440, -0.165),
                (0.006, 0.462, -0.205),
            ],
            [(0.018, 0.026), (0.022, 0.034), (0.022, 0.033), (0.016, 0.026)],
            (0, 0.9, 0.44),
            0.030,
        )
    )
    # The great muscles of the breast, and two small teats.
    c.add(Ball((0.026, 0.285, -0.148), (0.028, 0.034, 0.022), blend=0.030))
    c.add(
        Loft(
            [(0.023, 0.262, -0.112), (0.0245, 0.2505, -0.115), (0.0250, 0.2435, -0.116)],
            [0.0042, 0.0030, 0.0026],
            blend=0.006,
        )
    )


def arm(c):
    # The blade slides under the skin; the shoulder's cap; biceps before the bone, triceps behind.
    c.add(
        Loft(
            [(0.024, 0.396, -0.058), (0.044, 0.362, -0.098), (0.057, 0.318, -0.128)],
            [(0.024, 0.017, 0.030), (0.034, 0.023, 0.038), (0.032, 0.026, 0.034)],
            blend=0.030,
        )
    )
    c.add(Ball((0.0655, 0.312, -0.136), (0.025, 0.036, 0.031), blend=0.026))
    c.add(
        Loft(
            [
                (0.060, 0.322, -0.130),
                (0.067, 0.275, -0.127),
                (0.072, 0.225, -0.115),
                (0.073, 0.178, -0.104),
            ],
            [
                (0.032, 0.026, 0.036),
                (0.027, 0.0235, 0.035),
                (0.0225, 0.0200, 0.0290),
                (0.0165, 0.0175, 0.0190),
            ],
            blend=0.022,
        )
    )
    c.add(Ball((0.073, 0.171, -0.0865), (0.0095, 0.0130, 0.0085), blend=0.014))
    c.add(
        Loft(
            [
                (0.073, 0.178, -0.104),
                (0.0748, 0.146, -0.108),
                (0.0735, 0.110, -0.118),
                (0.0692, 0.070, -0.130),
                (0.0665, 0.043, -0.139),
            ],
            [
                (0.0175, 0.0185, 0.0165),
                (0.0185, 0.0205, 0.0180),
                (0.0150, 0.0170, 0.0150),
                (0.0105, 0.0128, 0.0110),
                (0.0092, 0.0122, 0.0095),
            ],
            blend=0.010,
        )
    )
    # The knob of the ulna at the outer side of the wrist.
    c.add(Ball((0.0770, 0.0480, -0.1345), 0.0052, blend=0.008))
    # The back of the hand rises to the wrist: a macaque walks on its fingers and their roots.
    c.add(
        Loft(
            [
                (0.0665, 0.044, -0.139),
                (0.0662, 0.034, -0.158),
                (0.0660, 0.0235, -0.179),
                (0.0660, 0.0185, -0.191),
            ],
            [
                (0.0088, 0.0118, 0.0095),
                (0.0072, 0.0135, 0.0085),
                (0.0060, 0.0162, 0.0085),
                (0.0048, 0.0166, 0.0080),
            ],
            UP,
            0.006,
        )
    )
    c.add(Ball((0.0555, 0.0235, -0.1600), (0.0062, 0.0062, 0.0125), blend=0.006))
    c.add(Ball((0.0770, 0.0235, -0.1640), (0.0055, 0.0062, 0.0140), blend=0.006))
    for i, (x, long_) in enumerate(FINGERS):
        a, b, d, e = finger(x, long_)
        c.add(Ball(a + [0, -0.0046, 0.001], (0.0048, 0.0050, 0.0072), blend=0.007))
        # A tendon runs back over the hand from each knuckle.
        c.add(
            Loft(
                [
                    a + [0, 0.0030, 0.002],
                    [0.066 + 0.55 * x, 0.0345, -0.166],
                    [0.066 + 0.35 * x, 0.0420, -0.150],
                ],
                [0.0024, 0.0019, 0.0012],
                blend=0.004,
            )
        )
        c.add(digit(a, b, d, e, 1.0 - 0.10 * (i == 3)))
    c.add(
        Loft(
            [
                (0.0560, 0.0290, -0.1545),
                (0.0475, 0.0200, -0.1665),
                (0.0425, 0.0125, -0.1775),
                (0.0405, 0.0090, -0.1855),
            ],
            [(0.0050, 0.0052), (0.0042, 0.0045), (0.0038, 0.0043), (0.0026, 0.0034)],
            UP,
            0.004,
            steps=18,
        )
    )


FINGERS = ((-0.0130, 0.84), (-0.0045, 1.0), (0.0043, 1.02), (0.0126, 0.84))
TOES = ((-0.0124, 0.84), (-0.0042, 1.0), (0.0042, 1.0), (0.0122, 0.86))


def finger(x, long_):
    """Its knuckle, two joints and tip, on the right hand."""
    a = np.array([0.066 + x, 0.0180, -0.1895])
    b = a + np.array([x * 0.30, -0.0012, -0.0195 * long_])
    d = b + np.array([x * 0.14, -0.0060, -0.0128 * long_])
    return a, b, d, d + np.array([x * 0.06, -0.0020, -0.0085 * long_])


def toe(x, long_):
    a = np.array([0.0605 + x, 0.0160, 0.0775])
    b = a + np.array([x * 0.16, 0.0002, -0.0165 * long_])
    d = b + np.array([x * 0.08, -0.0045, -0.0115 * long_])
    return a, b, d, d + np.array([x * 0.04, -0.0018, -0.0080 * long_])


def digit(a, b, d, e, thick):
    """A finger or a toe: thicker at its joints, a pad under its tip."""
    line = [a, a * 0.5 + b * 0.5, b, b * 0.5 + d * 0.5, d, d * 0.45 + e * 0.55, e]
    r = [(0.0046, 0.0047, 0.0052), (0.0037, 0.0040, 0.0046), (0.0042, 0.0044, 0.0040)]
    r += [
        (0.0034, 0.0038, 0.0042),
        (0.0036, 0.0040, 0.0036),
        (0.0030, 0.0038, 0.0042),
        (0.0018, 0.0030, 0.0030),
    ]
    return Loft(line, [tuple(v * thick for v in q) for q in r], UP, 0.0022, steps=26)


def leg(c):
    c.add(Ball((0.034, 0.326, 0.162), (0.032, 0.046, 0.046), blend=0.030))
    c.add(
        Loft(
            [
                (0.044, 0.318, 0.148),
                (0.055, 0.264, 0.134),
                (0.0635, 0.216, 0.113),
                (0.066, 0.184, 0.099),
            ],
            [
                (0.050, 0.029, 0.052),
                (0.045, 0.0285, 0.052),
                (0.031, 0.0245, 0.038),
                (0.0185, 0.0195, 0.0230),
            ],
            blend=0.026,
        )
    )
    c.add(
        Loft(
            [(0.040, 0.296, 0.196), (0.054, 0.242, 0.176), (0.0625, 0.196, 0.142)],
            [(0.030, 0.020, 0.014), (0.028, 0.019, 0.012), (0.018, 0.013, 0.008)],
            blend=0.026,
        )
    )
    # The kneecap, the calf, the shin's edge, the long tendon and the heel.
    c.add(Ball((0.0665, 0.1900, 0.0835), (0.0110, 0.0125, 0.0080), blend=0.014))
    c.add(
        Loft(
            [
                (0.066, 0.190, 0.098),
                (0.0665, 0.156, 0.112),
                (0.0635, 0.116, 0.131),
                (0.0585, 0.076, 0.150),
                (0.0555, 0.047, 0.163),
            ],
            [
                (0.0165, 0.0190, 0.0210),
                (0.0160, 0.0175, 0.0265),
                (0.0130, 0.0145, 0.0215),
                (0.0105, 0.0115, 0.0130),
                (0.0105, 0.0118, 0.0110),
            ],
            blend=0.012,
        )
    )
    c.add(
        Loft(
            [(0.0585, 0.090, 0.1640), (0.0555, 0.052, 0.1755), (0.0550, 0.022, 0.1770)],
            [(0.0085, 0.0062), (0.0085, 0.0070), (0.0120, 0.0110)],
            blend=0.012,
        )
    )
    for x in (0.0445, 0.0660):
        c.add(Ball((x, 0.0480, 0.1620), 0.0048, blend=0.008))
    c.add(
        Loft(
            [
                (0.0550, 0.0390, 0.1600),
                (0.0560, 0.0290, 0.1370),
                (0.0585, 0.0215, 0.1100),
                (0.0600, 0.0185, 0.0860),
                (0.0604, 0.0170, 0.0750),
            ],
            [
                (0.0110, 0.0125, 0.0320),
                (0.0098, 0.0125, 0.0220),
                (0.0080, 0.0145, 0.0150),
                (0.0062, 0.0160, 0.0120),
                (0.0048, 0.0162, 0.0100),
            ],
            UP,
            0.008,
        )
    )
    for i, (x, long_) in enumerate(TOES):
        a, b, d, e = toe(x, long_)
        c.add(Ball(a + [0, -0.0040, 0.003], (0.0046, 0.0050, 0.0076), blend=0.006))
        c.add(
            Loft(
                [
                    a + [0, 0.0030, 0.002],
                    [0.0600 + 0.7 * x, 0.0285, 0.106],
                    [0.058 + 0.4 * x, 0.0370, 0.130],
                ],
                [0.0023, 0.0019, 0.0012],
                blend=0.004,
            )
        )
        c.add(digit(a, b, d, e, 0.98 - 0.06 * (i == 3)))
    # The great toe stands off like a thumb: a foot grips as well as a hand.
    c.add(
        Loft(
            [
                (0.0490, 0.0235, 0.1240),
                (0.0400, 0.0170, 0.1060),
                (0.0355, 0.0140, 0.0930),
                (0.0338, 0.0115, 0.0810),
            ],
            [(0.0082, 0.0085), (0.0062, 0.0066), (0.0054, 0.0060), (0.0036, 0.0046)],
            UP,
            0.007,
            steps=18,
        )
    )
    # The bare pads a macaque sits on.
    tilt = [[1, 0, 0.25], [0, 0.93, 0.36], [-0.25, -0.36, 0.93]]
    c.add(Ball((0.0185, 0.3040, 0.1950), (0.0125, 0.0180, 0.0105), tilt, blend=0.006))


def tail(c):
    c.add(
        Loft(
            [(0, 0.348, 0.160), *TAIL],
            [
                (0.018, 0.020),
                (0.0145, 0.0150),
                (0.0112, 0.0112),
                0.0096,
                0.0084,
                0.0072,
                0.0058,
                0.0040,
            ],
            UP,
            0.022,
            steps=40,
        )
    )


def skull(c):
    # From the brow over the low crown to the back of the head, as rounds about a line inside it.
    ahead = [0.004, -0.006, -0.020, -0.040, -0.060, -0.078, -0.090]
    mid = [0.004, 0.004, 0.004, 0.004, 0.002, 0.000, -0.002]
    top = [0.0130, 0.0200, 0.0280, 0.0345, 0.0355, 0.0290, 0.0160]
    side = [0.0255, 0.0290, 0.0320, 0.0350, 0.0360, 0.0310, 0.0180]
    low = [0.0160, 0.0240, 0.0340, 0.0400, 0.0420, 0.0360, 0.0200]
    c.add(
        Loft(
            [on(0, m, a) for a, m in zip(ahead, mid, strict=True)],
            list(zip(top, side, low, strict=True)),
            UP,
            0.020,
        )
    )
    # The brow is a bar right across, over the sockets and round their outer ends.
    c.add(
        Loft(
            [
                on(-0.004, 0.0128, 0.0050),
                on(0.010, 0.0142, 0.0062),
                on(0.021, 0.0128, 0.0030),
                on(0.0285, 0.0060, -0.0050),
                on(0.0295, -0.0040, -0.0100),
            ],
            [0.0052, 0.0056, 0.0056, 0.0052, 0.0050],
            blend=0.009,
        )
    )
    # The cheekbone and its arch back to the ear; the chewing muscle under it and on the temple.
    c.add(
        Loft(
            [
                on(0.0195, -0.0150, 0.0030),
                on(0.0275, -0.0140, -0.0060),
                on(0.0350, -0.0120, -0.0230),
                on(0.0375, -0.0090, -0.0440),
            ],
            [0.0070, 0.0076, 0.0068, 0.0058],
            blend=0.012,
        )
    )
    c.add(Ball(on(0.0290, 0.0020, -0.030), (0.0070, 0.0170, 0.0220), blend=0.018))
    c.add(Ball(on(0.0280, -0.0310, -0.0290), (0.0120, 0.0190, 0.0170), blend=0.016))
    # The muzzle: long, square and flat on top, sloping down from between the eyes.
    c.add(
        Loft(
            [
                on(0, -0.0270, -0.0140),
                on(0, -0.0290, 0.0000),
                on(0, -0.0330, 0.0110),
                on(0, -0.0385, 0.0190),
                on(0, -0.0430, 0.0250),
            ],
            [
                (0.0260, 0.0250, 0.0230, 0.0220, 0.0180),
                (0.0270, 0.0205, 0.0180, 0.0215, 0.0215),
                (0.0190, 0.0170, 0.0172, 0.0195, 0.0180),
                (0.0125, 0.0135, 0.0158, 0.0160, 0.0135),
                (0.0065, 0.0085, 0.0108, 0.0110, 0.0095),
            ],
            UP,
            0.012,
        )
    )
    # The nose: a narrow bridge, a flat tip, low wings.
    c.add(
        Loft(
            [
                on(0, 0.0060, 0.0050),
                on(0, -0.0060, 0.0085),
                on(0, -0.0190, 0.0150),
                on(0, -0.0300, 0.0225),
                on(0, -0.0350, 0.0245),
            ],
            [
                (0.0040, 0.0060),
                (0.0036, 0.0056),
                (0.0036, 0.0060),
                (0.0040, 0.0066),
                (0.0040, 0.0060),
            ],
            blend=0.008,
        )
    )
    c.add(Ball(on(0.0052, -0.0345, 0.0222), (0.0032, 0.0043, 0.0050), blend=0.0035))
    # The upper lip is full, and overhangs a little.
    c.add(
        Loft(
            [
                on(-0.003, -0.0478, 0.0258),
                on(0.0066, -0.0478, 0.0238),
                on(0.0120, -0.0477, 0.0175),
                on(0.0152, -0.0471, 0.0080),
                on(0.0164, -0.0466, -0.0020),
            ],
            [0.0046, 0.0046, 0.0044, 0.0040, 0.0036],
            blend=0.008,
        )
    )


# Where the lips meet, from in front of them back to the corners.
PARTING = [
    on(0, -0.0525, 0.0340),
    on(0, -0.0522, 0.0200),
    on(0, -0.0516, 0.0060),
    on(0, -0.0512, -0.0030),
    on(0, -0.0512, -0.0085),
]


def opened(p):
    """Turned down about the jaw's hinge as far as the mouth is sculpted open."""
    return hinged(p, -GAPE)


def hinged(p, a):
    p = np.asarray(p, float)
    c, s, q = np.cos(a), np.sin(a), p - HINGE
    return HINGE + np.stack(
        [q[..., 0], q[..., 1] * c - q[..., 2] * s, q[..., 1] * s + q[..., 2] * c], -1
    )


def jaw(c):
    c.add(
        Loft(
            opened(
                [
                    on(0.0270, -0.0300, -0.0360),
                    on(0.0230, -0.0510, -0.0280),
                    on(0.0145, -0.0590, -0.0080),
                    on(0.0075, -0.0625, 0.0080),
                    on(-0.002, -0.0635, 0.0145),
                ]
            ),
            [
                (0.0120, 0.0080),
                (0.0110, 0.0080),
                (0.0096, 0.0068),
                (0.0086, 0.0066),
                (0.0080, 0.0066),
            ],
            blend=0.012,
        )
    )
    c.add(
        Loft(
            opened([on(0, -0.0570, -0.0250), on(0, -0.0600, -0.0060), on(0, -0.0615, 0.0100)]),
            [(0.0080, 0.0180), (0.0085, 0.0130), (0.0090, 0.0085)],
            UP,
            0.014,
        )
    )
    # The cheek that joins the two behind the corner of the mouth.
    c.add(
        Loft(
            [
                on(0.0190, -0.0400, -0.0150),
                on(0.0188, -0.0500, -0.0165),
                opened(on(0.0178, -0.0560, -0.0160)),
            ],
            [(0.0062, 0.0100), (0.0056, 0.0100), (0.0060, 0.0100)],
            (1, 0, 0),
            0.007,
        )
    )
    # Lower lip, and the chin that falls back under it.
    c.add(
        Loft(
            opened(
                [
                    on(-0.003, -0.0572, 0.0222),
                    on(0.0062, -0.0570, 0.0203),
                    on(0.0115, -0.0562, 0.0145),
                    on(0.0147, -0.0550, 0.0055),
                    on(0.0160, -0.0540, -0.0040),
                ]
            ),
            [0.0040, 0.0040, 0.0038, 0.0035, 0.0032],
            blend=0.007,
        )
    )


def features(c):
    # Sockets, the lids over the ball, the opening between them, and the ball's own room.
    c.add(Ball(on(0.0162, -0.0005, 0.0130), (0.0105, 0.0095, 0.0075), blend=0.007, less=True))
    c.add(Ball(EYE, EYE_R + 0.0017, blend=0.0045))
    slit = [unit(np.array([1, 0.10, -0.0])), [0, 0, 0], [0, 0, -1]]
    slit[1] = np.cross(slit[2], slit[0]) * -1
    c.add(Ball(EYE + [0, 0.0002, -0.0090], (0.0083, 0.0053, 0.0100), slit, blend=0.0012, less=True))
    c.add(
        Loft(
            [
                EYE + [-0.0070, -0.0010, -0.0092],
                EYE + [-0.0090, -0.0020, -0.0086],
                EYE + [-0.0106, -0.0030, -0.0086],
            ],
            [0.0019, 0.0011, 0.0006],
            blend=0.0012,
            less=True,
            steps=8,
        )
    )
    c.add(Ball(EYE, EYE_R + 0.0002, blend=0.0008, less=True))
    # Nostrils: two commas close together, opening forward and down and curling outward.
    c.add(
        Loft(
            [
                on(0.0021, -0.0392, 0.0270),
                on(0.0024, -0.0368, 0.0275),
                on(0.0035, -0.0345, 0.0268),
                on(0.0052, -0.0338, 0.0250),
            ],
            [(0.0036, 0.0006), (0.0042, 0.0010), (0.0034, 0.0010), (0.0016, 0.0005)],
            blend=0.0014,
            less=True,
            steps=14,
        )
    )
    # Inside the mouth: the palate's vault, and the floor where the tongue lies.
    c.add(
        Loft(
            [on(0, -0.0470, -0.0200), on(0, -0.0470, 0.0000), on(0, -0.0480, 0.0190)],
            [(0.0055, 0.0125), (0.0060, 0.0130), (0.0045, 0.0085)],
            UP,
            0.003,
            less=True,
        )
    )
    c.add(
        Loft(
            opened([on(0, -0.0500, -0.0200), on(0, -0.0520, 0.0000), on(0, -0.0535, 0.0165)]),
            [(0.0080, 0.0125, 0.0045), (0.0080, 0.0128, 0.0045), (0.0060, 0.0085, 0.0035)],
            UP,
            0.003,
            less=True,
        )
    )
    # The parting of the lips, right back to the cheek.
    mid = [hinged(q, -0.5 * GAPE) for q in PARTING]
    wide = [(0.0052, 0.030), (0.0046, 0.027), (0.0038, 0.0215), (0.0028, 0.0180), (0.0014, 0.0140)]
    c.add(Loft(mid, wide, UP, 0.002, less=True))


def ear(c):
    """Naked, thin, a little pointed at the back of its top, hollow, with a rolled rim."""
    root = on(0.0365, 0.0020, -0.0660)
    look = unit(np.array([0.80, 0.02, -0.60]))  # what the hollow faces
    up = unit(np.array([0.16, 0.98, 0.12]))
    back = np.cross(look, up)
    back = back if back[2] > 0 else -back
    up = unit(np.cross(back, look)) * np.sign(np.cross(back, look)[1])
    leaf = lambda b, u, o: root + back * b + up * u + look * o  # noqa: E731
    line = [
        leaf(b, u, 0.004)
        for b, u in (
            (0.004, -0.021),
            (0.007, -0.012),
            (0.012, 0.001),
            (0.014, 0.012),
            (0.014, 0.021),
            (0.0155, 0.0265),
        )
    ]
    wide = [0.0065, 0.0125, 0.0165, 0.0155, 0.0105, 0.0035]
    c.add(Loft(line, [(0.0030, w) for w in wide], look, 0.006, out=back, steps=24))
    c.add(
        Loft(
            [leaf(0.004, -0.010, -0.006), leaf(0.004, 0.006, -0.006)],
            [(0.010, 0.008), (0.010, 0.008)],
            look,
            0.012,
            out=back,
        )
    )
    # The rim curls forward all the way round; the hollow and the ear's hole inside it.
    rim = [
        leaf(-0.0015, 0.0060, 0.0045),
        leaf(0.0005, 0.0175, 0.0062),
        leaf(0.0070, 0.0245, 0.0072),
        leaf(0.0150, 0.0275, 0.0072),
        leaf(0.0245, 0.0200, 0.0072),
        leaf(0.0285, 0.0060, 0.0070),
        leaf(0.0245, -0.0080, 0.0062),
        leaf(0.0150, -0.0190, 0.0055),
        leaf(0.0055, -0.0240, 0.0050),
    ]
    c.add(
        Loft(
            rim,
            [0.0021, 0.0022, 0.0023, 0.0022, 0.0022, 0.0021, 0.0021, 0.0024, 0.0030],
            look,
            0.0030,
            steps=40,
            out=back,
        )
    )
    c.add(
        Loft(
            [
                leaf(0.0110, 0.0160, 0.0085),
                leaf(0.0140, 0.0050, 0.0090),
                leaf(0.0130, -0.0080, 0.0085),
            ],
            [(0.0035, 0.0075), (0.0040, 0.0100), (0.0035, 0.0075)],
            look,
            0.004,
            less=True,
            out=back,
        )
    )
    c.add(
        Loft(
            [
                leaf(0.0165, 0.0135, 0.0045),
                leaf(0.0185, 0.0030, 0.0050),
                leaf(0.0165, -0.0090, 0.0050),
            ],
            [0.0021, 0.0024, 0.0022],
            look,
            0.004,
            out=back,
        )
    )
    c.add(
        Ball(
            leaf(0.0070, -0.0050, 0.0040),
            (0.0042, 0.0055, 0.0060),
            [back, up, look],
            blend=0.004,
            less=True,
        )
    )
    c.add(
        Ball(leaf(0.0000, -0.0060, 0.0055), (0.0028, 0.0048, 0.0036), [back, up, look], blend=0.004)
    )


def sculpt(cell=0.0008):
    low, high = (0, 0.0, -0.345), (0.108, 0.525, 0.325)
    c = Clay(low, high, cell)
    for part in (trunk, arm, leg, tail):
        part(c)
    away = lambda y, z: smooth(0.075, 0.105, y)  # noqa: E731
    c.soften(
        0.0045,
        lambda y, z: (
            away(y, z) * smooth(0.20, 0.26, y) * smooth(-0.30, -0.20, z - 0.6 * (y - 0.43))
        ),
    )
    c.soften(0.0018, away)
    skull(c)
    c.soften(0.0012, lambda y, z: smooth(0.40, 0.42, y) * smooth(-0.19, -0.21, z))
    ear(c)
    j = Clay(low, high, cell)
    jaw(j)
    j.soften(0.0012, lambda y, z: np.ones(np.broadcast(y, z).shape))
    c.join(j, 0.006)
    features(c)
    p, t = biggest(*c.mesh())
    return eased(p, t, 2), t


# ---------------------------------------------------------------- the bones
LIPS = dict(UpperLip=on(0, -0.0450, 0.0100), LowerLip=opened(on(0, -0.0570, 0.0080)))
CORNER, EAR = on(0.0185, -0.0490, -0.0030), on(0.0395, 0.0020, -0.0640)


def skeleton():
    """Name, parent and place of every bone, in the order Monkeys/Macaque.cs has them. What moves
    the jaw's parts is where it is with the mouth shut."""
    out = []

    def bone(name, parent, at, side=1):
        out.append((name, parent, np.array(at, float) * [side, 1, 1]))

    bone("Pelvis", None, (0, 0.345, 0.140))
    bone("Spine1", "Pelvis", (0, 0.358, 0.070))
    bone("Spine2", "Spine1", (0, 0.364, -0.010))
    bone("Chest", "Spine2", (0, 0.362, -0.085))
    bone("Belly", "Spine2", (0, 0.330, 0.030))
    bone("Neck", "Chest", (0, 0.378, -0.165))
    bone("Head", "Neck", (0, 0.426, -0.219))
    bone("Jaw", "Head", HINGE)
    bone("UpperLip", "Head", LIPS["UpperLip"])
    bone("LowerLip", "Jaw", hinged(LIPS["LowerLip"], GAPE))
    bone("UpperLids", "Head", (0, EYE[1], EYE[2]))
    bone("LowerLids", "Head", (0, EYE[1], EYE[2]))
    bone("Brow", "Head", on(0, 0.0140, -0.0050))
    for n, at in (("Eye", EYE), ("Corner", CORNER), ("Ear", EAR)):
        for s, side in ((-1, "L"), (1, "R")):
            bone(n + side, "Head", at, s)
    for s, side in ((-1, "L"), (1, "R")):
        bone("Collar" + side, "Chest", COLLAR, s)
        bone("Arm" + side, "Collar" + side, SHOULDER, s)
        bone("Fore" + side, "Arm" + side, ELBOW, s)
        bone("Hand" + side, "Fore" + side, WRIST, s)
        bone("Fingers" + side, "Hand" + side, KNUCKLE, s)
        bone("Tips" + side, "Fingers" + side, TIP, s)
        bone("Thumb" + side, "Hand" + side, THUMB, s)
    for s, side in ((-1, "L"), (1, "R")):
        bone("Thigh" + side, "Pelvis", HIP, s)
        bone("Shin" + side, "Thigh" + side, KNEE, s)
        bone("Foot" + side, "Shin" + side, ANKLE, s)
        bone("Toes" + side, "Foot" + side, BALL, s)
        bone("Hallux" + side, "Foot" + side, HALLUX, s)
    for i in range(6):
        bone(f"Tail{i + 1}", f"Tail{i}" if i else "Pelvis", TAIL[i])
    return out


def to_line(p, line):
    """How far each point is from a line, and how far along it that is, in metres."""
    line = np.asarray(line, float)
    far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    best, at = np.full(len(p), 1e9), np.zeros(len(p))
    for i in range(len(line) - 1):
        d = line[i + 1] - line[i]
        t = np.clip((p - line[i]) @ d / (d @ d), 0, 1)
        q = np.linalg.norm(p - line[i] - t[:, None] * d, axis=1)
        new = q < best
        best[new], at[new] = q[new], (far[i] + t * (far[i + 1] - far[i]))[new]
    return best, at


def about(p, middle):
    """How far from an axis across the body, and at what height round it: 0 is straight ahead."""
    u, f = p[:, 1] - middle[1], middle[2] - p[:, 2]
    return np.hypot(u, f), np.arctan2(u, f)


# ---------------------------------------------------------------- fewer triangles, and flat
def nearer(p):
    """The model for the thinning and the texture: face, hands and feet larger than they are."""
    x, y, z = p.T
    side = np.sign(x)
    q = p.copy()
    face = smooth(-0.225, -0.285, z) * smooth(0.385, 0.405, y)
    head = smooth(-0.190, -0.215, z) * smooth(0.40, 0.42, y)
    q += (p - on(0, -0.020, 0.0)) * (0.5 * head + 1.5 * face)[:, None]
    for at in (EYE, on(0.004, -0.045, 0.018)):
        d = np.linalg.norm(np.c_[np.abs(x), y, z] - at, axis=1)
        q += (p - at * np.c_[np.where(x < 0, -1, 1), np.ones(len(p)), np.ones(len(p))]) * (
            1.6 * smooth(0.024, 0.011, d)
        )[:, None]
    for middle, on_ in ((KNUCKLE, z < -0.02), (BALL, z > -0.02)):
        low = smooth(0.070, 0.035, y) * on_
        q += (
            p - np.c_[middle[0] * side, np.full(len(p), middle[1]), np.full(len(p), middle[2])]
        ) * (1.3 * low)[:, None]
    return q


def fewer(p, t, faces):
    """The sculpture's million triangles down to what the game draws from close by."""
    h = Hide(p, np.zeros((len(p), 2)), t)
    n, h.p = h.n, nearer(p)
    keep = thinner(h, n * 10, faces, 0.02)
    used, back = np.unique(keep, return_inverse=True)
    return ironed(p[used], back.reshape(-1, 3), p, n), back.reshape(-1, 3)


def unfolded(p, t, size):
    """Cuts the skin open and lays it flat."""
    import xatlas

    a = xatlas.Atlas()
    a.add_mesh(nearer(p).astype(np.float32), t.astype(np.uint32))
    charts, pack = xatlas.ChartOptions(), xatlas.PackOptions()
    charts.max_cost, charts.normal_seam_weight, charts.max_iterations = 6.0, 1.0, 3
    pack.resolution, pack.padding, pack.bilinear, pack.create_image = size, 6, True, False
    a.generate(charts, pack)
    back, t, uv = a[0]
    return p[back], uv.astype(float) * 0.985, t.astype(np.int64)


# ---------------------------------------------------------------- what follows which bone
FINGER_LINE = [(0.0560, 0.0290, -0.1545), (0.0475, 0.0200, -0.1665), (0.0405, 0.0090, -0.1855)]
HALLUX_LINE = [(0.0490, 0.0235, 0.1240), (0.0400, 0.0170, 0.1060), (0.0338, 0.0115, 0.0810)]


class Binding:
    """Shares of every point among the bones, given out from the trunk to its ends."""

    def __init__(self, h, index):
        self.h, self.index = h, index
        self.right = h.p[:, 0] >= 0
        self.p = np.abs(h.p) * [1, 0, 0] + h.p * [0, 1, 1]  # all as if on the right
        self.w = np.zeros((len(h.p), len(index)))

    def of(self, bone):
        """A bone's share; of both sides if there are two."""
        if bone in self.index:
            return self.w[:, self.index[bone]]
        return self.w[:, self.index[bone + "R"]] + self.w[:, self.index[bone + "L"]]

    def _sides(self, bone):
        if bone in self.index:
            return [(self.index[bone], np.ones(len(self.w)))]
        return [(self.index[bone + "R"], self.right), (self.index[bone + "L"], ~self.right)]

    def take(self, bone, how):
        """So much of a point goes to this bone, whatever held it before."""
        self.w *= 1 - how[:, None]
        for i, on_ in self._sides(bone):
            self.w[:, i] += how * on_

    def give(self, bone, from_, how):
        """So much of one bone's share goes to another."""
        for i, on_ in self._sides(bone):
            for j, too in self._sides(from_):
                part = self.w[:, j] * how * on_ * too
                self.w[:, i] += part
                self.w[:, j] -= part

    def body(self):
        x, y, z = self.p.T
        h = self.h
        self.w[:, self.index["Pelvis"]] = 1
        for n, up, at in (
            ("Spine1", "Pelvis", 0.079),
            ("Spine2", "Spine1", 0.0),
            ("Chest", "Spine2", -0.076),
        ):
            self.give(n, up, smooth(at + 0.045, at - 0.045, z))
        along = ((y - 0.372) * 0.69 - (z + 0.150) * 0.72) / 0.095
        self.give("Neck", "Chest", smooth(-0.15, 0.55, along) * smooth(-0.115, -0.150, z))
        self.give("Head", "Neck", smooth(0.55, 1.00, along))
        soft = smooth(0.315, 0.262, y) * smooth(-0.080, -0.010, z) * smooth(0.135, 0.085, z)
        self.take("Belly", 0.75 * soft * smooth(0.066, 0.050, x))

        # The arm: all of what is surely arm, none of what is surely chest, evenly between.
        d, _ = to_line(
            self.p, [(0.024, 0.396, -0.058), (0.044, 0.362, -0.098), (0.057, 0.318, -0.128)]
        )
        self.take("Collar", 0.85 * smooth(0.062, 0.024, d) * smooth(0.006, 0.036, x) * (z > -0.19))
        upper = (y < 0.255) & (z < -0.055) & (x > 0.046) | (y < 0.275) & (x > 0.078) & (z < -0.08)
        chest = (x < 0.030) | (z > -0.045) & (y > 0.245) | (y > 0.352) | (z < -0.178) & (y > 0.25)
        self.take("Arm", h.settle(upper, chest & ~upper))
        self.give("Fore", "Arm", smooth(0.196, 0.150, y - 0.25 * (z + 0.104)))
        s = (WRIST[1] - y) * 0.6 + (WRIST[2] - z) * 0.8
        self.give("Hand", "Fore", smooth(-0.014, 0.010, s) * (y < 0.09))
        d, on_ = to_line(self.p, FINGER_LINE)
        thumb = (x < 0.0535) & (y < 0.036) & (z < -0.150) & (d < 0.012)
        self.give("Thumb", "Hand", h.even(thumb * smooth(0.000, 0.012, on_), 2))
        digits = ~((x < 0.0508) & (z > -0.1895)) & (y < 0.05)
        self.give("Fingers", "Hand", smooth(-0.1845, -0.1955, z) * digits)
        self.give("Tips", "Fingers", smooth(-0.2085, -0.2170, z))

        leg = (y < 0.245) & (z > 0.02) & (x > 0.02) | (y < 0.275) & (x > 0.074) & (z > 0.06)
        hips = (z < 0.045) & (y > 0.24) | (x < 0.012) & (y > 0.27) | (y > 0.362)
        pads = np.linalg.norm((self.p - [0.0185, 0.304, 0.195]) / [1, 1.3, 1], axis=1) < 0.020
        self.take("Thigh", h.settle(leg, (hips | pads | (z > 0.205)) & ~leg))
        down = ((self.p - KNEE) @ np.subtract(ANKLE, KNEE)) / 0.153
        self.give("Shin", "Thigh", smooth(-0.026, 0.022, down) * (y < 0.25))
        self.give("Foot", "Shin", smooth(0.066, 0.034, y - 0.10 * (z - 0.163)))
        d, on_ = to_line(self.p, HALLUX_LINE)
        great = (x < 0.0480) & (z < 0.1255) & (z > 0.07) & (y < 0.036) & (d < 0.013)
        self.give("Hallux", "Foot", h.even(great * smooth(0.002, 0.016, on_), 2))
        small = ~((x < 0.0445) & (z > 0.0765)) & (y < 0.04)
        self.give("Toes", "Foot", smooth(0.0840, 0.0720, z) * small)

        far, on_ = to_line(self.p, [(0, 0.348, 0.160), *TAIL])
        joints = to_line(np.array(TAIL), [(0, 0.348, 0.160), *TAIL])[1]
        tail = np.maximum(smooth(0.026, 0.017, far), z > 0.225) * smooth(0.018, 0.050, on_)
        self.take("Tail1", tail * (y > 0.17) * (z > 0.17))
        for i in range(1, 6):
            self.give(f"Tail{i + 1}", f"Tail{i}", smooth(joints[i] - 0.014, joints[i] + 0.014, on_))
        self.w = h.even(self.w, 5)
        self.w /= self.w.sum(1, keepdims=True)

    def face(self):
        """The jaw, the lips, the lids, the brow and the ears."""
        h, p = self.h, self.p
        x, up, ahead = p[:, 0], p[:, 1] - LEVEL, FRONT - p[:, 2]
        n = h.n
        head = (self.of("Head") + self.of("Neck") > 0.5) & (p[:, 2] < -0.16)
        far, round_ = about(p, HINGE)
        line = np.array(PARTING)[::-1]
        d, a = about(line, HINGE)
        parting = np.interp(far, d, a) - 0.5 * GAPE
        off = (round_ - parting) * far  # how far above the parting of the lips, in metres
        fore = head & (ahead > -0.0095) & (x < 0.026)
        # In the mouth: what faces the other lip, inside the line where they touch.
        ring = np.hypot(x / 0.0170, (ahead + 0.010) / 0.0335)
        facing = np.where(off > 0, -1, 1) * n[:, 1]
        h.inside = head & (ahead > -0.030) & (ahead < 0.026) & (np.abs(off) < 0.016) & (ring < 1)
        h.inside &= (facing > 0.25) | (ring < 0.72) & (np.abs(off) < 0.012)
        h.inside &= ~((np.abs(off) > 0.0105) & (facing < 0.1))
        low = fore & (off < 0) | head & (off < -0.012) & (ahead > -0.034) & (x < 0.030)
        low &= ~((off < 0) & (ahead < -0.022) & (up > -0.050))
        low |= h.inside & (off < 0)
        high = fore & (off >= 0) | head & (up > -0.026) | (ahead < -0.056) | ~head
        high |= h.inside & (off >= 0)
        jaw = h.settle(low & ~high, high)
        self.give("Head", "Neck", jaw)
        self.give("Jaw", "Head", jaw)

        # Lips: each draws off its teeth by itself, and the corners pull back.
        rim = np.abs(off) - 0.0
        lip = smooth(0.0125, 0.0035, rim) * smooth(-0.006, 0.004, ahead) * fore * ~h.inside
        lip = h.even(
            np.maximum(lip, h.inside * smooth(0.85, 1.0, ring) * smooth(0.008, 0.004, rim)), 2
        )
        self.give("UpperLip", "Head", lip * (off > 0) * 0.95)
        self.give("LowerLip", "Jaw", lip * (off < 0) * 0.95)
        away = np.linalg.norm(p - hinged(CORNER, -0.5 * GAPE), axis=1)
        pull = smooth(0.0200, 0.0040, away) * head * smooth(0.004, 0.014, x) * 0.85
        for of in ("Head", "Jaw", "UpperLip", "LowerLip"):
            self.give("Corner", of, pull)

        # The lids slide over the ball: all of what lies on it, less and less up to the brow.
        eye = p - EYE
        d, a = about(p, EYE)
        side = smooth(0.0135, 0.0095, np.abs(eye[:, 0])) * (eye[:, 2] < 0.004) * head
        near = side * smooth(0.0175, 0.0130, np.linalg.norm(eye, axis=1))
        upper = near * smooth(1.30, 0.98, a) * smooth(-0.02, 0.02, a - 0.10 * eye[:, 0] / EYE_R)
        lower = near * smooth(-1.50, -0.75, a) * smooth(0.02, -0.02, a - 0.10 * eye[:, 0] / EYE_R)
        self.give("UpperLids", "Head", upper)
        self.give("LowerLids", "Head", lower)
        h.lid = smooth(0.0140, 0.0112, np.linalg.norm(eye, axis=1)) * (eye[:, 2] < 0.002) * head
        brow = np.exp(-(((up - 0.0165) / 0.0080) ** 2)) * smooth(-0.030, -0.006, ahead) * head
        self.give("Brow", "Head", 0.9 * brow * (up > 0.004))
        leaf = (x > 0.0415) & (ahead < -0.050) & head & (up > -0.030) & (up < 0.040)
        h.ear = h.settle(leaf & (x > 0.0460), (x < 0.0385) | (ahead > -0.048) | ~head)
        self.give("Ear", "Head", h.ear)
        h.up, h.ahead, h.off, h.ring, h.head = up, ahead, off, ring, head


def pressed(h, p):
    """The lips brought together all along their parting, whatever the jaw left between them."""
    x, up, ahead = np.abs(p[:, 0]), p[:, 1] - LEVEL, FRONT - p[:, 2]
    turn = np.arctan2(x / 0.0170, (ahead + 0.0100) / 0.0350)  # 0 in front, a quarter at the corner
    line = np.array(PARTING)[::-1]
    want = np.interp(ahead, FRONT - line[:, 2], line[:, 1] - LEVEL)
    lips = h.head & (h.ring > 0.80) & (h.ring < 1.35) & (np.abs(h.off) < 0.009) & (turn < 1.75)
    at = np.linspace(0, 1.7, 15)
    for sign in (1, -1):
        mine = lips & (h.off * sign > 0)
        edge = np.array(
            [
                sign * min((sign * (up - want))[mine & (np.abs(turn - a) < 0.09)], default=0.0)
                for a in at
            ]
        )
        move = 0.0006 * sign + np.interp(
            turn, at, np.convolve(np.pad(edge, 1, "edge"), [0.25, 0.5, 0.25], "valid")
        )
        near = smooth(0.012, 0.002, sign * (up - want) - sign * move)
        near *= (
            h.head * (h.off * sign > 0) * smooth(-0.022, -0.014, ahead) * smooth(0.4, 0.8, h.ring)
        )
        p = p - np.array([0, 1.0, 0]) * (move * near)[:, None]
        up = p[:, 1] - LEVEL
    return p


def shut(p, how):
    """Turned up about the jaw's hinge, as far as ``how`` says of all the way, and pressed close."""
    a = (GAPE + 0.045) * np.asarray(how, float)
    c, s, q = np.cos(a), np.sin(a), p - HINGE
    return HINGE + np.stack([q[:, 0], q[:, 1] * c - q[:, 2] * s, q[:, 1] * s + q[:, 2] * c], -1)


# ---------------------------------------------------------------- hair, bare skin, eyes, teeth
# How long the hair is on each bone, in metres, and which way it lies on the right side.
HAIR = {
    "Pelvis": (0.024, (0.15, -0.45, 1)),
    "Spine1": (0.026, (0.15, -0.35, 1)),
    "Spine2": (0.028, (0.15, -0.35, 1)),
    "Chest": (0.028, (0.2, -0.35, 1)),
    "Belly": (0.023, (-0.1, -0.2, 1)),
    "Neck": (0.026, (0.35, -0.55, 0.9)),
    "Head": (0.016, (0.25, 0.10, 1)),
    "Jaw": (0.012, (0.35, -0.75, 0.7)),
    "UpperLip": (0.003, (0.5, -0.8, 0.2)),
    "LowerLip": (0.005, (0.3, -0.9, 0.2)),
    "UpperLids": (0.0, (0.6, 0.5, 0.2)),
    "LowerLids": (0.0, (0.6, -0.5, 0.2)),
    "Brow": (0.009, (0.25, 0.75, 0.6)),
    "Corner": (0.006, (0.8, -0.4, 0.6)),
    "Ear": (0.008, (0.3, 0.6, 0.7)),
    "Collar": (0.030, (0.35, -0.8, 0.6)),
    "Arm": (0.028, (0.2, -1, 0.35)),
    "Fore": (0.021, (0.1, -1, 0.45)),
    "Hand": (0.010, (0.1, -0.5, -0.8)),
    "Fingers": (0.004, (0, -0.3, -1)),
    "Tips": (0.0, (0, -0.3, -1)),
    "Thumb": (0.004, (-0.5, -0.3, -0.8)),
    "Thigh": (0.027, (0.25, -0.9, 0.45)),
    "Shin": (0.019, (0.1, -0.9, 0.5)),
    "Foot": (0.010, (0.1, -0.35, -0.9)),
    "Toes": (0.004, (0, -0.2, -1)),
    "Hallux": (0.004, (-0.5, -0.2, -0.8)),
}
# How far out the naked face goes at each height over the eyes.
MASK = (
    [-0.0720, -0.0640, -0.0560, -0.0480, -0.0360, -0.0220, -0.0080, 0.0040, 0.0100, 0.0130],
    [0.0000, 0.0060, 0.0180, 0.0215, 0.0250, 0.0285, 0.0305, 0.0290, 0.0250, 0.0190],
)
DARK = (0.9945, 0.9945)  # a corner of every coat that stays black


def finish(h, b):
    """The mouth shut, hair, bare skin, and what is stuck on: eyes, teeth, tongue, nails."""
    index = b.index
    corner = 0.5 * b.of("Corner")
    h.p = pressed(h, shut(h.p, b.of("Jaw") + b.of("LowerLip") + corner))
    h._weld()
    p, n = h.p, h.n
    flip = np.where(p[:, 0:1] < 0, [-1, 1, 1], [1, 1, 1])
    r = p * flip
    x, up, ahead = r[:, 0], r[:, 1] - LEVEL, FRONT - r[:, 2]
    grow, comb = np.zeros(len(p)), np.zeros((len(p), 3))
    for name, (long_, way) in HAIR.items():
        grow += b.of(name) * long_
        comb += b.of(name)[:, None] * unit(np.array(way, float)) * flip
    far, on_ = to_line(p, [(0, 0.348, 0.160), *TAIL])
    tail = sum(b.of(f"Tail{i}") for i in range(1, 7))
    along = np.clip(on_ / 0.265, 0, 1)
    line = np.vstack([(0, 0.348, 0.160), TAIL])
    steps = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    way = unit(np.diff(line, axis=0))[np.clip(np.searchsorted(steps, on_) - 1, 0, len(line) - 2)]
    comb += tail[:, None] * way
    grow += tail * (0.014 + 0.018 * smooth(0.60, 0.95, along))

    head = h.head.astype(float)
    trunk = sum(b.of(k) for k in ("Pelvis", "Spine1", "Spine2", "Chest", "Belly", "Neck"))
    under = smooth(0.1, -0.7, n[:, 1])
    inner = smooth(-0.1, -0.8, n[:, 0] * flip[:, 0])
    limbs = sum(b.of(k) for k in ("Arm", "Fore", "Thigh", "Shin"))
    grow *= 1 - 0.55 * under * trunk
    grow *= 1 - 0.50 * inner * limbs
    # A crest of long hair down the back of the thigh and under the forearm.
    behind = smooth(0.2, 0.8, n[:, 2])
    grow += 0.007 * behind * (b.of("Thigh") + b.of("Fore")) * (1 - inner)
    # On the head: short in front, long on the cheeks, where it is swept back and down.
    cheek = (
        head * smooth(0.020, 0.032, x) * smooth(-0.004, -0.020, up) * smooth(-0.010, -0.030, ahead)
    )
    crown = head * smooth(0.010, 0.020, up) * smooth(0.040, 0.030, x)
    chin = head * smooth(-0.054, -0.060, up)
    front = smooth(-0.045, 0.0, ahead)
    grow = np.where(head > 0.5, grow * (1 - 0.45 * crown * front), grow)
    grow += cheek * 0.013 + chin * smooth(0.012, -0.004, ahead) * 0.008
    swept = unit(np.array([0.45, -0.40, 1.0])) * flip
    comb = comb * (1 - cheek[:, None]) + cheek[:, None] * swept
    over = unit(np.array([0.10, 0.55, 1.0])) * flip
    comb = comb * (1 - crown[:, None]) + crown[:, None] * over
    fall = unit(np.array([0.10, -1.0, 0.45])) * flip
    comb = comb * (1 - chin[:, None]) + chin[:, None] * fall
    for _ in range(3):
        comb = comb - n * np.einsum("ij,ij->i", comb, n)[:, None]
        comb = h.even(unit(comb), 4)
    comb = unit(comb - n * np.einsum("ij,ij->i", comb, n)[:, None])

    # The naked face, ears, palms and soles, seat pads and teats.
    edge = np.interp(up, *MASK)
    face = head * smooth(edge + 0.0030, edge - 0.0030, x) * smooth(-0.034, -0.026, ahead)
    face *= smooth(0.0150, 0.0110, up)
    face = np.maximum(face, head * smooth(0.004, 0.010, ahead) * smooth(0.011, 0.006, up))
    beard = smooth(-0.0585, -0.0640, up) * head
    face = np.clip(face * (1 - beard), 0, 1)
    face = np.maximum(face, h.lid)
    paws = np.clip(
        sum(b.of(k) for k in ("Hand", "Fingers", "Tips", "Thumb", "Foot", "Toes", "Hallux")), 0, 1
    )
    digits = np.clip(sum(b.of(k) for k in ("Fingers", "Tips", "Thumb", "Toes", "Hallux")), 0, 1)
    palm = paws * smooth(-0.05, -0.55, n[:, 1]) * smooth(0.046, 0.036, r[:, 1])
    tips = b.of("Tips") + b.of("Toes") * smooth(0.066, 0.056, r[:, 2])
    seat = smooth(
        0.0150, 0.0120, np.linalg.norm((r - [0.0185, 0.302, 0.203]) / [1.0, 1.35, 1.0], axis=1)
    )
    teat = smooth(0.2575, 0.2530, r[:, 1]) * (np.hypot(x - 0.0245, r[:, 2] + 0.1150) < 0.008)
    ear = h.ear * smooth(0.10, 0.60, h.ear)
    hollow = ear * smooth(-0.1, 0.5, n @ [0, 0, -1] + 0.6 * n[:, 0] * flip[:, 0])
    bare = np.maximum.reduce(
        [face, 0.55 * ear + 0.45 * hollow, palm, seat, teat, 0.45 * digits, tips]
    )
    kind = h.kind
    kind[h.inside] = KINDS["mouth"]
    grow *= (1 - np.clip(np.maximum.reduce([face, hollow, palm, seat, teat, tips]), 0, 1)) ** 2
    grow = h.even(grow, 2)
    grow[(kind != 0) | (bare > 0.97)] = 0
    h.own = np.c_[
        face, ear, np.maximum(palm, 0.8 * digits), seat, paws, tail * along, head, teat, h.lid
    ]
    # In the mouth it says how much of a point is tongue.
    bare[kind == KINDS["mouth"]] = 0

    base = len(h.p)
    for k, side in ((1, "R"), (-1, "L")):
        turn = np.array([k, 1, 1])
        h.join(*ball(EYE * turn, EYE_R, (0, 0, -1), 15, 26), "eye", index["Eye" + side])
        for a, e, r_, bone in teeth():
            c = cone(a * turn, e * turn, r_, [0, 0, 0.0012], 7, 5, 0.85)
            h.join(c[0], np.tile(DARK, (len(c[0]), 1)), c[2], "tooth", index[bone])
        for at, way, up_, size, bone in nails():
            q, t = nail(at * turn, way * turn, up_ * turn, size)
            h.join(q, np.tile(DARK, (len(q), 1)), t, "horn", index[bone + side])
    q, t = tongue()
    h.join(q, np.tile(DARK, (len(q), 1)), t, "mouth", index["Jaw"])
    more = len(h.p) - base
    h.own = np.vstack([h.own, np.zeros((more, h.own.shape[1]))])
    grow, bare = np.r_[grow, np.zeros(more)], np.r_[bare, np.ones(more)]
    comb = np.vstack([comb, np.tile([0, 0, 1.0], (more, 1))])
    return comb, grow, bare


def teeth():
    """Root, tip, thickness and bone of the right side's: cutters, a dagger, five to chew with."""
    rows = [(0.0020, 0.0200, 0.0070, 0.0021), (0.0058, 0.0182, 0.0064, 0.0019)]
    rows += [(0.0086, 0.0140, 0.0125, 0.0023), (0.0098, 0.0085, 0.0056, 0.0024)]
    rows += [(0.0103, 0.0035, 0.0056, 0.0026), (0.0106, -0.0025, 0.0054, 0.0029)]
    rows += [(0.0107, -0.0090, 0.0052, 0.0030)]
    out = []
    for i, (x, ahead, long_, thick) in enumerate(rows):
        a = on(x, -0.0452, ahead)
        out.append((a, a + [0, -long_, 0.0008], thick, "Head"))
        long_ = 0.0090 if i == 2 else long_ * 0.95
        a = on(x * 0.94, -0.0585, ahead - (-0.0030 if i == 2 else 0.0022))
        out.append((a, a + [0, long_, 0.0004], thick * 0.92, "Jaw"))
    return out


def nails():
    """Where each nail lies: its middle, which way it points, its upward side, its size."""
    out = []
    for rows, make, bone in ((FINGERS, finger, "Tips"), (TOES, toe, "Toes")):
        for x, long_ in rows:
            _, _, d, e = make(x, long_)
            way = unit(e - d)
            up_ = unit(np.array([0, 1.0, 0]) - way * way[1])
            out.append(
                (d * 0.42 + e * 0.58 + up_ * 0.0033, way, up_, (0.0029, 0.0019, 0.0050), bone)
            )
    for line, bone in ((FINGER_LINE, "Thumb"), (HALLUX_LINE, "Hallux")):
        a, e = np.array(line[1]), np.array(line[2])
        way = unit(e - a)
        up_ = unit(np.array([0, 1.0, 0]) - way * way[1])
        out.append((a * 0.22 + e * 0.78 + up_ * 0.0034, way, up_, (0.0029, 0.0019, 0.0046), bone))
    return out


def nail(at, way, up_, size, rows=7, sides=9):
    """A plate curved both ways, its free end a little over the finger's."""
    across = np.cross(way, up_)
    p, t = [], []
    for i in range(rows):
        s = -1 + 2 * i / (rows - 1)
        wide = (
            np.sqrt(max(0.0, 1 - max(0.0, abs(s) - 0.45) ** 2 / 0.31)) if abs(s) < 0.999 else 0.25
        )
        for j in range(sides):
            a = np.pi * (j / (sides - 1) - 0.5)
            drop = size[1] * (np.cos(a) * (1 - 0.25 * s * s) - 0.35 * max(0.0, s))
            p.append(
                at
                + way * s * size[2]
                + across * np.sin(a) * size[0] * wide
                + up_ * (drop - size[1])
            )
    for i in range(rows - 1):
        for j in range(sides - 1):
            a = i * sides + j
            t += [[a, a + 1, a + sides], [a + 1, a + sides + 1, a + sides]]
    p, t = np.array(p), np.array(t)
    c = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    return p, t if (c @ up_).sum() > 0 else t[:, ::-1]


def tongue(rows=9, sides=12):
    s = np.linspace(0, 1, rows)
    p, t = [], []
    for v in s:
        wide = 0.0078 * (1 - max(0.0, v - 0.6) ** 2 / 0.17)
        for k in range(sides):
            g = 2 * np.pi * k / sides
            groove = 0.25 * np.exp(-((np.cos(g) / 0.3) ** 2)) * (np.sin(g) > 0)
            p.append(
                on(
                    wide * np.cos(g),
                    -0.0565
                    + 0.0014 * np.sin(np.pi * v)
                    + 0.0028 * (1 - 0.5 * v * v) * np.sin(g) * (1 - groove),
                    -0.022 + 0.038 * v,
                )
            )
    for i in range(rows - 1):
        for k in range(sides):
            a, b = i * sides + k, i * sides + (k + 1) % sides
            t += [[a, b, a + sides], [b, b + sides, a + sides]]
    p, t = np.array(p), np.array(t)
    c = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    return p, t if np.einsum("ij,ij->i", c, p[t].mean(1) - p.mean(0)).sum() > 0 else t[:, ::-1]


# ---------------------------------------------------------------- locks
def locks(h, comb, grow, open_, count=2600, seed=7):
    """Tufts that stand off the coat: strips along the lie of the hair, their roots among the
    layers of fur. ``uv`` is their root's place in the coat; ``hair`` is how far along, ``bare``
    how far across; the shader draws the hairs of each."""
    g = np.random.default_rng(seed)
    p, n, t = h.p, h.n, h.t
    long_ = grow[t].mean(1)
    area = np.linalg.norm(np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]), axis=1)
    chance = area * smooth(0.010, 0.026, long_) * (h.kind[t] == 0).all(1)
    pick = np.sort(g.choice(len(t), count, False, chance / chance.sum()))
    u, v = g.random(count), g.random(count)
    u, v = np.where(u + v > 1, 1 - u, u), np.where(u + v > 1, 1 - v, v)
    k = np.stack([1 - u - v, u, v], 1)
    of = lambda q: np.einsum("ij,ij...->i...", k, q[t[pick]])  # noqa: E731
    at, out, lie, tall = of(p), unit(of(n)), of(comb), of(grow)
    lie = unit(lie - out * np.einsum("ij,ij->i", lie, out)[:, None])
    turn = g.normal(0, 0.22, count)[:, None]
    lie = unit(lie + np.cross(out, lie) * turn)
    across = np.cross(out, lie)
    long_ = tall * g.uniform(0.95, 1.40, count)
    wide = np.clip(long_ * g.uniform(0.16, 0.30, count), 0.004, 0.013)
    lift = g.uniform(0.14, 0.34, count)
    rows, w, uv, light = 4, of(h.w), of(h.uv), of(open_)
    parts = dict(p=[], n=[], hair=[], bare=[])
    for i in range(rows):
        s = i / (rows - 1)
        mid = at + lie * (long_ * (0.50 * s + 0.55 * s * s) - 0.10 * tall)[:, None]
        mid = mid + out * (long_ * lift * np.sin(s * 1.9) * 0.95)[:, None]
        half = wide * (1 - 0.72 * s**1.5) * 0.5
        for e in (-1, 1):
            parts["p"].append(mid + across * (half * e)[:, None])
            parts["n"].append(unit(out + across * 0.45 * e + lie * 0.25 * s))
            parts["hair"].append(np.full(count, 0.1 * s))
            parts["bare"].append(np.full(count, 0.5 + 0.5 * e))
    many = 2 * rows
    sheet = {k: np.stack(v, 1).reshape((-1,) + v[0].shape[1:]) for k, v in parts.items()}
    for k, v in dict(comb=lie, uv=uv, w=w, open=light).items():
        sheet[k] = np.repeat(v, many, 0)
    sheet["kind"] = np.zeros(count * many, int)
    f = [[a + c for c in q] for a in range(0, many - 2, 2) for q in ((0, 1, 2), (1, 3, 2))]
    f = np.array(f)[None] + (np.arange(count) * many)[:, None, None]
    return sheet | dict(t=f.reshape(-1, 3))


# ---------------------------------------------------------------- the file
def openness(p, n, t, rays=48, reach=0.11, clear=0.0009):
    """How much of the light round each point the animal itself lets by."""
    from embreex import rtcore_scene
    from embreex.mesh_construction import TriangleMesh

    scene = rtcore_scene.EmbreeScene()
    TriangleMesh(scene, p[t].astype(np.float32))
    i = np.arange(rays) + 0.5
    q, a = np.sqrt(i / rays), i * 2.39996
    side = unit(np.cross(n, np.where(np.abs(n[:, :1]) < 0.9, [[1.0, 0, 0]], [[0, 1.0, 0]])))
    up = np.cross(n, side)
    start, shut_ = (p + n * clear).astype(np.float32), np.zeros(len(p))
    for x, y, z in zip(q * np.cos(a), q * np.sin(a), np.sqrt(1 - i / rays), strict=True):
        way = (side * x + up * y + n * z).astype(np.float32)
        far = scene.run(start, way, output=True)
        hit = far["primID"] >= 0
        shut_[hit] += np.clip(1 - (far["tfar"][hit] / reach) ** 1.5, 0, 1)
    return 1 - shut_ / rays


def write(path, bones, sheets):
    """The bones and every sheet in one file: four levels of the skin, then the locks of hair. The
    layout is that of tools/animals/hide.py."""
    names = [b[0] for b in bones]
    with open(path, "wb") as f:
        f.write(b"HIDE" + struct.pack("<i", len(bones)))
        for bone, parent, at in bones:
            f.write(struct.pack("<B", len(bone)) + bone.encode())
            f.write(struct.pack("<h3f", names.index(parent) if parent else -1, *at))
        f.write(struct.pack("<i", len(sheets)))
        for s in sheets:
            used, back = np.unique(s["t"], return_inverse=True)
            t = back.reshape(-1, 3)
            w = s["w"][used]
            best = np.argsort(-w, axis=1, kind="stable")[:, :4]
            each = np.take_along_axis(w, best, 1)
            each[each < 0.012] = 0
            each = np.round(each / each.sum(1, keepdims=True) * 255)
            each[:, 0] += 255 - each.sum(1)  # to the whole exactly
            f.write(struct.pack("<2i", len(used), len(t)))
            for k in ("p", "n", "comb", "uv"):
                f.write(s[k][used].astype("<f4").tobytes())
            for x in (s["hair"] / 0.1, s["open"], s["bare"]):
                f.write(np.round(np.clip(x[used], 0, 1) * 255).astype("u1").tobytes())
            for x in (s["kind"][used], best, each):
                f.write(x.astype("u1").tobytes())
            f.write(t.astype("<u2").tobytes())
    sizes = [len(s["t"]) for s in sheets]
    print(f"Macaque: {sizes} triangles, {os.path.getsize(path) / 1e6:.2f} MB")


def bound(p, uv, t):
    """The skin with its bones, hair and pieces."""
    bones = skeleton()
    b = Binding(Hide(p, uv, t), {n[0]: i for i, n in enumerate(bones)})
    b.body()
    b.face()
    b.h.w = b.w
    comb, grow, bare = finish(b.h, b)
    return bones, b.h, comb, grow, bare


def save(folder, bones, h, comb, grow, bare):
    skin = np.isin(h.kind, [KINDS["coat"], KINDS["mouth"]])
    n = h.n
    whole = h.t[skin[h.t].all(1)]
    open_ = openness(h.p[h.first], n[h.first], h.weld[whole])[h.weld]
    names = [q[0] for q in bones]
    looks = [names.index(k) for k in ("Head", "Jaw", "UpperLids", "LowerLids", "Brow")]
    extra = np.c_[(h.kind[:, None] == np.arange(len(KINDS))).astype(float), h.w[:, looks], bare]
    levels = [h.t, thinner(h, extra, 11000, 0.008)]
    levels.append(thinner(h, extra, 3600, 0.024, ("tooth", "mouth", "horn")))
    levels.append(thinner(h, extra, 1000, 0.10, ("tooth", "mouth", "eye", "horn")))
    sheet = dict(
        p=h.p, n=n, comb=comb, uv=h.uv, hair=grow, open=open_, bare=bare, kind=h.kind, w=h.w
    )
    sheets = [sheet | dict(t=t) for t in levels] + [locks(h, comb, grow, open_)]
    write(os.path.join(folder, "macaque.hide"), bones, sheets)
    return open_


if __name__ == "__main__":
    from macaque_coats import paint

    made = bound(*unfolded(*fewer(*sculpt(), 34000), 2048))
    paint(sys.argv[1], *made, save(sys.argv[1], *made))

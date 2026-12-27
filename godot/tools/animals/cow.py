"""The cow of the hills: a small, bony zebu cross with a low hump, a dewlap and short horns.

Sculpted after photographs.
"""

import os

import numpy as np
from hide import KINDS, Hide, ball, cone, noise, smooth, thinner, unit, write
from sculpt import Ball, Clay, Loft, biggest, eased

# The head's own axes: from the poll down the face, and out of the face.
POLL = np.array([0, 1.235, -0.875])
DOWN, OUT = unit(np.array([0, -0.79, -0.61])), unit(np.array([0, 0.61, -0.79]))


def face(s, out, x=0.0):
    """A place on the head: so far down from the poll, out from its middle, to the right."""
    return POLL + DOWN * s + OUT * out + np.array([x, 0, 0])


EYE = face(0.150, 0.020, 0.0850)
EYE_WAY = unit(np.array([0.90, 0.12, -0.42]))
HORN = face(0.022, 0.006, 0.066)
# The eye's opening runs along this, and its lids part along that.
SLIT = unit(DOWN * 0.95 + OUT * 0.26 + np.array([-0.05, 0, 0]))
SLIT = unit(SLIT - EYE_WAY * (SLIT @ EYE_WAY))
LID_UP = -np.cross(SLIT, EYE_WAY) * np.sign(np.cross(SLIT, EYE_WAY)[1]) * -1
HINGE = face(0.105, -0.100)  # where the jaw turns
GAPE = np.radians(5.0)  # it is sculpted with its mouth open so far


def trunk(c):
    up = (0, 1, 0)
    z = [-0.60, -0.50, -0.38, -0.22, -0.05, 0.12, 0.28, 0.41, 0.54, 0.66, 0.745]
    y = [0.82, 0.85, 0.86, 0.85, 0.84, 0.835, 0.855, 0.90, 0.945, 0.985, 1.01]
    top = [1.00, 1.11, 1.165, 1.148, 1.128, 1.120, 1.128, 1.140, 1.142, 1.128, 1.080]
    side = [0.105, 0.150, 0.178, 0.206, 0.246, 0.268, 0.254, 0.208, 0.178, 0.138, 0.085]
    low = [0.62, 0.565, 0.530, 0.512, 0.488, 0.474, 0.505, 0.600, 0.695, 0.800, 0.90]
    u45 = [0.140, 0.180, 0.188, 0.200, 0.215, 0.222, 0.224, 0.236, 0.200, 0.158, 0.085]
    d45 = [0.140, 0.185, 0.215, 0.250, 0.296, 0.318, 0.298, 0.232, 0.195, 0.150, 0.090]
    rounds = [
        (t - m, a, s, b, m - q)
        for t, m, a, s, b, q in zip(top, y, u45, side, d45, low, strict=True)
    ]
    c.add(Loft(np.c_[np.zeros(len(z)), y, z], rounds, up, 0.05))
    # The hump, the hooks and pins of the pelvis, the tail's root.
    c.add(
        Loft(
            [(0, 1.150, -0.240), (0, 1.172, -0.330), (0, 1.182, -0.410), (0, 1.140, -0.500)],
            [(0.015, 0.03), (0.034, 0.045), (0.044, 0.052), (0.02, 0.05)],
            up,
            0.09,
        )
    )
    c.add(Ball((0.158, 1.074, 0.400), (0.044, 0.036, 0.066), blend=0.10))
    c.add(Ball((0.090, 1.035, 0.735), (0.032, 0.040, 0.038), blend=0.08))
    c.add(
        Loft(
            [(0, 1.105, 0.60), (0, 1.108, 0.70), (0, 1.085, 0.775)],
            [(0.03, 0.045), (0.034, 0.036), (0.030, 0.028)],
            up,
            0.07,
        )
    )
    # Hollows: the flank before the hook, and between hook and pin.
    c.add(Ball((0.316, 0.985, 0.280), (0.070, 0.085, 0.090), blend=0.075, less=True))
    c.add(Ball((0.190, 1.085, 0.590), (0.070, 0.050, 0.090), blend=0.09, less=True))
    # Behind the shoulder.
    c.add(Ball((0.262, 0.860, -0.210), (0.060, 0.150, 0.045), blend=0.08, less=True))
    # The udder and its teats.
    c.add(Ball((0.040, 0.600, 0.455), (0.095, 0.080, 0.125), blend=0.07))
    for x, z in ((0.058, 0.395), (0.052, 0.495)):
        c.add(
            Loft(
                [(x, 0.54, z), (x + 0.006, 0.500, z), (x + 0.007, 0.478, z)],
                [0.016, 0.0115, 0.0085],
                blend=0.012,
            )
        )
    # The navel's fold.
    c.add(
        Loft(
            [(0, 0.50, 0.00), (0, 0.478, 0.10), (0, 0.495, 0.20)],
            [(0.02, 0.012), (0.024, 0.013), (0.015, 0.012)],
            up,
            0.05,
        )
    )


def shoulder(c):
    # The blade under the skin, its muscles before and behind the spine of it, and the arm.
    c.add(
        Loft(
            [(0.085, 1.130, -0.330), (0.150, 0.960, -0.420), (0.175, 0.800, -0.525)],
            [(0.070, 0.050, 0.095), (0.080, 0.062, 0.110), (0.062, 0.056, 0.085)],
            blend=0.06,
        )
    )
    c.add(
        Loft(
            [(0.172, 0.800, -0.525), (0.178, 0.740, -0.470), (0.166, 0.690, -0.405)],
            [(0.060, 0.050, 0.075), (0.068, 0.050, 0.080), (0.062, 0.050, 0.062)],
            blend=0.05,
        )
    )
    # The triceps, down to the elbow.
    c.add(
        Loft(
            [(0.160, 0.930, -0.290), (0.176, 0.820, -0.330), (0.166, 0.715, -0.350)],
            [(0.060, 0.045, 0.060), (0.082, 0.056, 0.066), (0.055, 0.044, 0.040)],
            blend=0.05,
        )
    )
    # The brisket.
    c.add(Ball((0, 0.690, -0.530), (0.100, 0.110, 0.080), blend=0.11))


def foreleg(c):
    line = [
        (0.160, 0.720, -0.405),
        (0.152, 0.630, -0.412),
        (0.142, 0.530, -0.420),
        (0.134, 0.440, -0.428),
        (0.130, 0.385, -0.432),
    ]
    line += [
        (0.128, 0.340, -0.428),
        (0.126, 0.280, -0.424),
        (0.125, 0.210, -0.424),
        (0.125, 0.155, -0.430),
        (0.126, 0.115, -0.440),
        (0.127, 0.070, -0.454),
    ]
    # front, front-out, out, back-out, back, back-in, in, front-in
    r = [
        (0.072, 0.070, 0.056, 0.072, 0.082, 0.068, 0.050, 0.062),
        (0.064, 0.064, 0.054, 0.060, 0.060, 0.056, 0.046, 0.056),
    ]
    r += [
        (0.049, 0.049, 0.044, 0.045, 0.042, 0.040, 0.036, 0.042),
        (0.040, 0.041, 0.038, 0.037, 0.034, 0.034, 0.033, 0.036),
    ]
    r += [
        (0.042, 0.045, 0.042, 0.038, 0.036, 0.036, 0.038, 0.041),
        (0.034, 0.036, 0.034, 0.033, 0.034, 0.031, 0.031, 0.033),
    ]
    r += [
        (0.0245, 0.026, 0.0250, 0.026, 0.033, 0.025, 0.0240, 0.025),
        (0.0245, 0.026, 0.0255, 0.026, 0.033, 0.025, 0.0245, 0.025),
    ]
    r += [
        (0.032, 0.035, 0.036, 0.034, 0.037, 0.034, 0.035, 0.034),
        (0.028, 0.033, 0.035, 0.032, 0.031, 0.032, 0.034, 0.032),
    ]
    r += [(0.030, 0.034, 0.036, 0.034, 0.032, 0.034, 0.036, 0.034)]
    c.add(Loft(line, r, blend=0.035))
    hoof(c, 0.127, -0.456)
    # The muscle that lifts the foot, over the front of the forearm.
    c.add(
        Loft(
            [(0.158, 0.680, -0.450), (0.150, 0.570, -0.448), (0.138, 0.450, -0.446)],
            [0.026, 0.024, 0.010],
            blend=0.03,
        )
    )


def hoof(c, x, z):
    """Two claws side by side, and the two small ones behind the fetlock."""
    for s in (1, -1):
        # From the heel to the toe: how high, how far out and in it goes from a line.
        back = [0.046, 0.030, 0.000, -0.034, -0.060, -0.072]
        high = [0.044, 0.058, 0.072, 0.063, 0.039, 0.020]
        out = [0.013, 0.020, 0.0245, 0.0235, 0.0170, 0.0080]
        in_ = [0.010, 0.0155, 0.0170, 0.0165, 0.0140, 0.0070]
        line = [(x + s * (0.0215 - 0.004 * max(0, -b) / 0.06), 0.012, z + b) for b in back]
        r = [
            (h - 0.012, 0.8 * h, o, o, 0.02, i, i, 0.8 * h)
            for h, o, i in zip(high, out, in_, strict=True)
        ]
        r = [
            (a, min(b, 1.18 * c_), c_, d, e, f, g, min(h, 1.18 * g))
            for a, b, c_, d, e, f, g, h in r
        ]
        c.add(Loft(line, r, (0, 1, 0), 0.006, steps=16, out=(s, 0, 0)))
        c.add(
            Loft(
                [
                    (x + s * 0.017, 0.142, z + 0.044),
                    (x + s * 0.021, 0.122, z + 0.060),
                    (x + s * 0.022, 0.108, z + 0.062),
                ],
                [0.012, 0.0125, 0.009],
                blend=0.016,
            )
        )


def hindleg(c):
    # The thigh: a broad slab from the hip to the stifle, and the hamstrings behind it.
    c.add(
        Loft(
            [
                (0.110, 1.030, 0.500),
                (0.148, 0.900, 0.465),
                (0.166, 0.780, 0.425),
                (0.166, 0.695, 0.405),
            ],
            [
                (0.090, 0.075, 0.120),
                (0.125, 0.082, 0.170),
                (0.112, 0.074, 0.180),
                (0.066, 0.056, 0.130),
            ],
            blend=0.06,
        )
    )
    c.add(
        Loft(
            [
                (0.092, 1.030, 0.700),
                (0.118, 0.900, 0.690),
                (0.134, 0.780, 0.650),
                (0.136, 0.680, 0.620),
            ],
            [
                (0.080, 0.052, 0.048),
                (0.110, 0.062, 0.062),
                (0.110, 0.058, 0.060),
                (0.085, 0.044, 0.045),
            ],
            blend=0.06,
        )
    )
    # The fold of skin from the flank to the stifle.
    c.add(
        Loft(
            [(0.205, 0.860, 0.300), (0.186, 0.740, 0.330), (0.170, 0.680, 0.370)],
            [(0.05, 0.022), (0.045, 0.018), (0.03, 0.02)],
            blend=0.05,
        )
    )
    line = [
        (0.164, 0.715, 0.440),
        (0.156, 0.640, 0.500),
        (0.146, 0.570, 0.570),
        (0.137, 0.510, 0.632),
        (0.132, 0.462, 0.668),
    ]
    line += [
        (0.130, 0.410, 0.676),
        (0.128, 0.330, 0.668),
        (0.127, 0.240, 0.658),
        (0.127, 0.165, 0.650),
        (0.128, 0.120, 0.640),
        (0.129, 0.070, 0.626),
    ]
    r = [
        (0.080, 0.074, 0.054, 0.085, 0.120, 0.080, 0.050, 0.068),
        (0.060, 0.060, 0.050, 0.062, 0.086, 0.060, 0.042, 0.052),
    ]
    r += [
        (0.047, 0.047, 0.040, 0.040, 0.042, 0.038, 0.035, 0.041),
        (0.043, 0.043, 0.036, 0.034, 0.034, 0.033, 0.033, 0.039),
    ]
    r += [
        (0.043, 0.044, 0.038, 0.037, 0.040, 0.036, 0.036, 0.041),
        (0.035, 0.037, 0.034, 0.034, 0.040, 0.032, 0.032, 0.035),
    ]
    r += [
        (0.0265, 0.028, 0.0260, 0.028, 0.035, 0.027, 0.0250, 0.027),
        (0.0260, 0.0275, 0.0260, 0.027, 0.034, 0.026, 0.0250, 0.0265),
    ]
    r += [
        (0.032, 0.035, 0.036, 0.034, 0.038, 0.034, 0.035, 0.034),
        (0.029, 0.033, 0.035, 0.032, 0.032, 0.032, 0.034, 0.032),
    ]
    r += [(0.030, 0.034, 0.036, 0.034, 0.032, 0.034, 0.036, 0.034)]
    c.add(Loft(line, r, blend=0.035))
    hoof(c, 0.129, 0.630)
    # The tendon to the point of the hock, and the skin drawn over the hollow before it.
    c.add(
        Loft(
            [
                (0.136, 0.700, 0.610),
                (0.134, 0.620, 0.650),
                (0.132, 0.550, 0.685),
                (0.130, 0.490, 0.700),
            ],
            [
                (0.070, 0.026, 0.060),
                (0.070, 0.015, 0.055),
                (0.050, 0.016, 0.045),
                (0.03, 0.02, 0.03),
            ],
            blend=0.035,
        )
    )
    c.add(
        Loft(
            [
                (0.136, 0.680, 0.655),
                (0.133, 0.600, 0.712),
                (0.131, 0.545, 0.742),
                (0.130, 0.500, 0.742),
                (0.129, 0.430, 0.712),
            ],
            [(0.030, 0.022), (0.015, 0.0125), (0.0190, 0.0165), (0.0210, 0.0185), (0.012, 0.012)],
            blend=0.028,
        )
    )


def neck(c):
    front = (0, 1, -0.75)
    line = [
        (0, 0.900, -0.440),
        (0, 0.965, -0.560),
        (0, 1.040, -0.680),
        (0, 1.110, -0.785),
        (0, 1.150, -0.850),
    ]
    r = [
        (0.235, 0.190, 0.160, 0.220, 0.280),
        (0.180, 0.140, 0.118, 0.170, 0.225),
        (0.132, 0.106, 0.092, 0.132, 0.170),
    ]
    r += [(0.106, 0.092, 0.082, 0.108, 0.130), (0.085, 0.078, 0.075, 0.092, 0.105)]
    c.add(Loft(line, r, front, 0.06))
    # The cords along its side and the groove of the vein.
    c.add(
        Loft(
            [(0.062, 1.130, -0.800), (0.092, 1.010, -0.680), (0.120, 0.880, -0.580)],
            [0.030, 0.034, 0.030],
            blend=0.05,
        )
    )
    # The dewlap: a sheet of skin from the throat to between the forelegs.
    line = [
        (0, 1.000, -0.845),
        (0, 0.900, -0.780),
        (0, 0.800, -0.715),
        (0, 0.705, -0.655),
        (0, 0.620, -0.580),
        (0, 0.565, -0.490),
        (0, 0.545, -0.390),
    ]
    c.add(
        Loft(
            line,
            [
                (0.010, 0.012),
                (0.028, 0.013),
                (0.040, 0.015),
                (0.048, 0.018),
                (0.050, 0.022),
                (0.036, 0.022),
                (0.015, 0.020),
            ],
            (0, -0.7, -0.7),
            0.07,
        )
    )


def skull(c):
    s = [-0.010, 0.050, 0.110, 0.165, 0.225, 0.285, 0.330, 0.365, 0.405, 0.435, 0.455, 0.466]
    top = [0.026, 0.044, 0.052, 0.051, 0.047, 0.044, 0.042, 0.042, 0.043, 0.044, 0.042, 0.034]
    u45 = [0.046, 0.074, 0.084, 0.079, 0.066, 0.059, 0.057, 0.059, 0.063, 0.066, 0.063, 0.050]
    side = [0.062, 0.088, 0.095, 0.092, 0.077, 0.066, 0.063, 0.066, 0.071, 0.073, 0.069, 0.055]
    d45 = [0.062, 0.099, 0.118, 0.120, 0.104, 0.080, 0.058, 0.054, 0.054, 0.053, 0.049, 0.040]
    low = [0.080, 0.130, 0.168, 0.176, 0.158, 0.124, 0.066, 0.043, 0.038, 0.037, 0.034, 0.028]
    c.add(
        Loft([face(a, 0) for a in s], list(zip(top, u45, side, d45, low, strict=True)), OUT, 0.04)
    )
    # The upper lips hang over the lower ones.
    c.add(
        Loft(
            [
                face(0.325, -0.050, 0.054),
                face(0.365, -0.046, 0.058),
                face(0.405, -0.042, 0.062),
                face(0.440, -0.036, 0.058),
            ],
            [(0.010, 0.006), (0.015, 0.007), (0.016, 0.0075), (0.013, 0.007)],
            OUT,
            0.018,
        )
    )
    # The poll between the horns, the brow over each eye, the cheek and its muscle, the nose.
    c.add(Ball(face(0.008, 0.020), (0.066, 0.034, 0.032), blend=0.05))
    c.add(Ball(face(0.030, 0.010, 0.070), (0.028, 0.026, 0.028), blend=0.04))
    c.add(
        Ball(
            EYE + np.array([-0.008, 0, 0]) + OUT * 0.015 - DOWN * 0.012,
            (0.024, 0.017, 0.034),
            blend=0.03,
        )
    )
    c.add(
        Ball(
            face(0.135, -0.070, 0.058),
            (0.030, 0.062, 0.052),
            np.array([[1, 0, 0], DOWN, OUT]),
            blend=0.05,
        )
    )
    c.add(
        Loft(
            [face(0.185, 0.000, 0.068), face(0.245, -0.006, 0.054), face(0.300, -0.010, 0.046)],
            [0.015, 0.012, 0.008],
            OUT,
            0.035,
        )
    )


def features(c):
    # The socket, the ball's lids round it, and the opening between them.
    c.add(Ball(EYE - EYE_WAY * 0.002, 0.0265, blend=0.018))
    c.add(
        Ball(
            EYE + EYE_WAY * 0.022 - LID_UP * 0.001,
            (0.0215, 0.0125, 0.022),
            np.array([SLIT, LID_UP, EYE_WAY]),
            blend=0.003,
            less=True,
        )
    )
    c.add(Ball(EYE, 0.0215, blend=0.002, less=True))
    # The nostrils: wide, slanted, curling round into a slit behind, with a rim.
    c.add(Ball(face(0.452, 0.012, 0.043), (0.022, 0.026, 0.026), blend=0.02))
    n = np.array(
        [
            unit(np.array([0.70, 0, 0]) + DOWN * -0.45 + OUT * 0.55),
            [0, 0, 0],
            unit(DOWN * 0.80 + OUT * 0.10 + np.array([0.42, 0, 0])),
        ]
    )
    n[0] = unit(n[0] - n[2] * (n[0] @ n[2]))
    n[1] = np.cross(n[2], n[0])
    c.add(Ball(face(0.479, 0.009, 0.041), (0.0170, 0.0115, 0.0240), n, blend=0.007, less=True))
    slit = [face(0.476, 0.004, 0.055), face(0.462, 0.001, 0.0680), face(0.449, 0.004, 0.0740)]
    c.add(
        Loft(
            slit,
            [(0.0075, 0.0070), (0.0055, 0.0045), (0.0030, 0.0030)],
            OUT,
            0.006,
            less=True,
            steps=10,
        )
    )
    # Between them a shallow furrow down to the lip.
    c.add(
        Loft(
            [face(0.501, 0.010), face(0.501, -0.006), face(0.497, -0.022)],
            [0.003, 0.003, 0.003],
            DOWN,
            0.010,
            less=True,
        )
    )
    # The palate's hollow, and the floor of the mouth where the tongue lies.
    c.add(
        Loft(
            [face(0.330, -0.052), face(0.380, -0.040), face(0.430, -0.036)],
            [(0.012, 0.030), (0.008, 0.030), (0.004, 0.022)],
            OUT,
            0.006,
            less=True,
        )
    )
    floor = opened(np.array([face(0.330, -0.072), face(0.380, -0.056), face(0.432, -0.050)]))
    c.add(Loft(floor, [(0.020, 0.030), (0.016, 0.034), (0.010, 0.030)], OUT, 0.006, less=True))


def ear(c):
    # A leaf that stands out sideways, cupped forward and hanging a little.
    root, tip = face(0.045, -0.012, 0.078), face(0.075, -0.050, 0.290)
    way = tip - root
    s = np.array([0, 0.12, 0.30, 0.52, 0.72, 0.88, 1.0])
    line = root + way * s[:, None] + np.array([0, 1, 0]) * (0.022 * np.sin(np.pi * s))[:, None]
    wide = np.array([0.020, 0.030, 0.047, 0.055, 0.047, 0.028, 0.006])
    look = unit(np.array([0.10, -0.05, -1.0]))
    c.add(
        Loft(
            line,
            [(0.013, w) if i < 1 else (0.0095, w * 0.94) for i, w in enumerate(wide)],
            look,
            0.030,
        )
    )
    hollow = line + look * np.array([0.02, 0.0135, 0.0165, 0.0165, 0.0145, 0.0115, 0.0080])[:, None]
    c.add(
        Loft(
            hollow[1:],
            [
                (0.0090, 0.020),
                (0.0150, 0.038),
                (0.0150, 0.046),
                (0.0130, 0.039),
                (0.0085, 0.022),
                (0.0020, 0.004),
            ],
            look,
            0.006,
            less=True,
        )
    )


def opened(p):
    """Turned about the jaw's hinge as far as the mouth is sculpted open."""
    c, s = np.cos(GAPE), np.sin(GAPE)
    q = np.asarray(p, float) - HINGE
    return HINGE + np.stack(
        [q[..., 0], q[..., 1] * c - q[..., 2] * -s, q[..., 1] * -s + q[..., 2] * c], -1
    )


def jaw(c):
    s = [0.235, 0.300, 0.360, 0.405, 0.435, 0.452]
    out = [-0.092, -0.086, -0.076, -0.068, -0.061, -0.055]
    r = [
        (0.030, 0.042, 0.062),
        (0.030, 0.049, 0.052),
        (0.028, 0.054, 0.036),
        (0.026, 0.059, 0.031),
        (0.024, 0.056, 0.029),
        (0.020, 0.044, 0.024),
    ]
    c.add(Loft(opened(np.array([face(a, b) for a, b in zip(s, out, strict=True)])), r, OUT, 0.03))


def tail(c):
    line = [
        (0, 1.125, 0.735),
        (0, 1.095, 0.800),
        (0, 1.000, 0.835),
        (0, 0.850, 0.840),
        (0, 0.680, 0.830),
        (0, 0.520, 0.822),
        (0, 0.400, 0.816),
        (0, 0.290, 0.812),
    ]
    c.add(Loft(line, [0.034, 0.029, 0.022, 0.0165, 0.0140, 0.0150, 0.022, 0.012], blend=0.03))


def horns(cell=0.003):
    """Short horns, out and a little back, then up and forward; meshed apart from the head."""
    c = Clay((0, 1.0, -1.0), (0.42, 1.60, -0.7), cell)
    line = HORN + np.array(
        [
            (-0.030, -0.006, 0),
            (0.020, 0.008, 0.004),
            (0.075, 0.030, 0.002),
            (0.120, 0.076, -0.014),
            (0.140, 0.130, -0.036),
            (0.136, 0.180, -0.060),
        ]
    )
    c.add(
        Loft(
            line,
            [
                (0.0310, 0.0285),
                (0.0300, 0.0275),
                (0.0265, 0.0240),
                (0.0205, 0.0190),
                (0.0135, 0.0125),
                (0.0040, 0.0040),
            ],
            (0, 0, -1),
            0.001,
            steps=30,
            out=(0, 1, 0),
        )
    )
    p, t = c.mesh()
    return eased(p, t, 4), t


def carve(p, n):
    """What is too fine to build up: ribs, wrinkles of the neck, folds of the dewlap."""
    x, y, z = p.T
    q, big = noise(p, 9.0, 3) * 0.6, noise(p, 4.0, 8)
    trunk = (
        smooth(-0.26, -0.10, z)
        * smooth(0.36, 0.22, z)
        * smooth(1.10, 0.96, y)
        * smooth(0.60, 0.80, y)
    )
    rib = 0.5 + 0.5 * np.cos((z - 0.34 * (0.95 - y) - 0.02 + 0.010 * q) * 2 * np.pi / 0.062)
    d = (
        0.0030
        * trunk
        * (rib**1.6 - 0.42)
        * np.clip(0.65 + 0.35 * smooth(-0.1, 0.2, z) + 0.5 * big, 0.2, 1.2)
    )
    along = (y - 0.90) * 0.65 - (z + 0.44) * 0.76
    neck = (
        smooth(0.06, 0.14, along)
        * smooth(0.44, 0.34, along)
        * smooth(0.02, 0.05, np.abs(x))
        * smooth(1.15, 1.0, y + 0.45 * (z + 0.6))
    )
    d += (
        0.0024
        * neck
        * np.sin(along * 2 * np.pi / 0.050 + 4.5 * q + 2.0 * (y - z))
        * np.clip(0.7 + big, 0, 1.3)
    )
    lap = (
        smooth(0.085, 0.03, np.abs(x)) * smooth(-0.44, -0.52, z) * smooth(1.0, 0.9, y) * (z > -0.85)
    )
    d += (
        0.0045
        * lap
        * np.sin((y * 0.62 - z * 0.78) * 2 * np.pi / 0.085 + 6 * q + 20 * np.abs(x))
        * np.clip(0.6 + 1.2 * big, 0, 1.3)
    )
    return p + n * d[:, None]


def sculpt(cell=0.003):
    low, high = (0, -0.02, -1.24), (0.42, 1.36, 0.92)
    c = Clay(low, high, cell)
    for part in (trunk, shoulder, foreleg, hindleg, neck, skull, ear, tail):
        part(c)
    body = lambda y, z: smooth(-0.84, -0.78, z) * smooth(0.17, 0.24, y)  # noqa: B023
    c.soften(0.009, lambda y, z: body(y, z) * smooth(0.50, 0.66, y))
    c.soften(0.005, body)
    # The lower jaw apart, or the lips would grow together.
    j = Clay(low, high, cell)
    jaw(j)
    for part in (c, j):
        part.soften(
            0.0055, lambda y, z: smooth(-0.80, -0.86, z) * smooth(-1.02, -1.08, z - 0.9 * (y - 0.9))
        )
    c.join(j, 0.004)
    features(c)
    c.floor(0.0)
    p, t = biggest(*c.mesh())
    p = eased(p, t, 3)
    h = Hide(p, np.zeros((len(p), 2)), t)
    return carve(p, h.n), t


# Where the bones turn, in the game's axes; the right side's, mirrored for the left.
EAR0, EAR1 = face(0.045, -0.012, 0.078), face(0.075, -0.050, 0.290)
SPINE = dict(
    Hips=(None, (0, 1.020, 0.520)),
    Loin1=("Hips", (0, 1.040, 0.360)),
    Loin2=("Loin1", (0, 1.045, 0.200)),
    Back=("Loin2", (0, 1.045, 0.040)),
    Chest=("Back", (0, 1.030, -0.140)),
    Belly=("Loin2", (0, 0.800, 0.100)),
    Udder=("Loin1", (0, 0.660, 0.450)),
    Throat=("Chest", (0, 0.930, -0.600)),
    Neck1=("Chest", (0, 0.920, -0.460)),
    Neck2=("Neck1", (0, 0.985, -0.575)),
    Neck3=("Neck2", (0, 1.045, -0.675)),
    Neck4=("Neck3", (0, 1.105, -0.765)),
    Head=("Neck4", (0, 1.180, -0.845)),
    Jaw=("Head", HINGE),
    Tongue1=("Jaw", face(0.285, -0.066)),
    Tongue2=("Tongue1", face(0.365, -0.055)),
)
SIDES = dict(
    Eye=("Head", EYE),
    LidUp=("Head", EYE),
    LidLow=("Head", EYE),
    Lip=("Head", face(0.420, -0.010, 0.055)),
    Ear1=("Head", EAR0),
    Ear2=("Ear1", EAR0 + (EAR1 - EAR0) * 0.36),
    Ear3=("Ear2", EAR0 + (EAR1 - EAR0) * 0.68),
    Horn=("Head", HORN),
    Scapula=("Chest", (0.105, 1.050, -0.360)),
    UpperArm=("Scapula", (0.172, 0.790, -0.520)),
    LowerArm=("UpperArm", (0.160, 0.695, -0.375)),
    Hand=("LowerArm", (0.131, 0.385, -0.430)),
    Finger=("Hand", (0.125, 0.150, -0.430)),
    Thigh=("Hips", (0.110, 0.930, 0.500)),
    Shin=("Thigh", (0.166, 0.715, 0.400)),
    Foot=("Shin", (0.131, 0.480, 0.690)),
    Toe=("Foot", (0.127, 0.160, 0.650)),
)
TAIL = [
    (0, 1.108, 0.760),
    (0, 1.030, 0.826),
    (0, 0.910, 0.839),
    (0, 0.775, 0.836),
    (0, 0.640, 0.828),
    (0, 0.510, 0.822),
    (0, 0.390, 0.816),
]
TAIL_LINE = [
    (0, 1.125, 0.735),
    (0, 1.095, 0.800),
    (0, 1.000, 0.835),
    (0, 0.850, 0.840),
    (0, 0.680, 0.830),
    (0, 0.520, 0.822),
    (0, 0.400, 0.816),
    (0, 0.290, 0.812),
]
DEWLAP = [
    (0, 1.000, -0.845),
    (0, 0.900, -0.780),
    (0, 0.800, -0.715),
    (0, 0.705, -0.655),
    (0, 0.620, -0.580),
    (0, 0.565, -0.490),
    (0, 0.545, -0.390),
]


def skeleton():
    bones = [(n, up, np.asarray(at, float)) for n, (up, at) in SPINE.items()]
    for i, at in enumerate(TAIL):
        bones.append((f"Tail{i + 1}", f"Tail{i}" if i else "Hips", np.array(at, float)))
    for s, side in ((1, "R"), (-1, "L")):
        for n, (up, at) in SIDES.items():
            bones.append(
                (n + side, up + side if up in SIDES else up, np.asarray(at, float) * [s, 1, 1])
            )
    return bones


def to_line(p, line):
    """How far each point is from a line, and how far along it that is, from 0 to 1."""
    line = np.asarray(line, float)
    far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    best, at = np.full(len(p), 1e9), np.zeros(len(p))
    for i in range(len(line) - 1):
        d = line[i + 1] - line[i]
        t = np.clip((p - line[i]) @ d / (d @ d), 0, 1)
        q = np.linalg.norm(p - line[i] - t[:, None] * d, axis=1)
        new = q < best
        best[new], at[new] = q[new], (far[i] + t * (far[i + 1] - far[i]))[new] / far[-1]
    return best, at


def nearer(p):
    """The model for the thinning and the texture: head and hooves larger than they are."""
    head = smooth(-0.76, -0.90, p[:, 2])[:, None]
    foot = smooth(0.20, 0.10, p[:, 1])[:, None]
    q = p + (p - [0, 1.03, -0.80]) * head * 1.0
    return (
        q
        + (
            p
            - np.c_[0.127 * np.sign(p[:, 0]), np.zeros(len(p)), np.where(p[:, 2] < 0, -0.46, 0.62)]
        )
        * foot
        * 0.5
    )


def fewer(p, t, faces):
    """The sculpture's million triangles down to what the game draws from close by."""
    h = Hide(p, np.zeros((len(p), 2)), t)
    n, h.p = h.n, nearer(p)
    keep = thinner(h, n * 10, faces, 0.02)
    used, back = np.unique(keep, return_inverse=True)
    return ironed(p[used], back.reshape(-1, 3), p, n), back.reshape(-1, 3)


def ironed(q, t, p, n):
    """Where thinning has folded a triangle over, its corners are spread again on the skin."""
    from scipy.spatial import cKDTree

    tree = cKDTree(p)
    for _ in range(30):
        h = Hide(q, np.zeros((len(q), 2)), t)
        flat = unit(np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]]))
        true = n[tree.query(q)[1]]
        bad = (np.einsum("ij,ikj->ik", flat, true[t]).min(1) < 0.35).astype(float)
        if not bad.any():
            break
        much = np.zeros(len(q))
        np.maximum.at(much, t.ravel(), np.repeat(bad, 3))
        much = np.clip(h.even(much, 2) * 1.5, 0, 0.6)[:, None]
        middle = (h.near @ q[h.first]) / h.count[:, None]
        q = q + (middle[h.weld] - q) * much
        at = tree.query(q)[1]
        q = q - n[at] * np.einsum("ij,ij->i", q - p[at], n[at])[:, None] * np.sign(much)
    return q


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


DARK = (0.9945, 0.9945)  # a corner of every sheet that stays black


def cow(size=2048, cell=0.003, close=33000):
    p, t = fewer(*sculpt(cell), close)
    hp, ht = horns(cell)
    for s in (1, -1):
        q, k = half(hp, ht, s)
        t, p = np.r_[t, k + len(p)], np.r_[p, q]
    p, uv, t = unfolded(p, t, size)
    h = Hide(p, uv, t)
    bones = skeleton()
    index = {b[0]: i for i, b in enumerate(bones)}
    weigh(h, index)
    return finish(h, bones, index)


def half(p, t, side):
    """One horn, thinned."""
    keep = (p[t][..., 0] * side > 0).all(1)
    used, back = np.unique(t[keep], return_inverse=True)
    q, k = p[used], back.reshape(-1, 3)
    h = Hide(q, np.zeros((len(q), 2)), k)
    used, back = np.unique(thinner(h, h.n, 260, 0.05), return_inverse=True)
    return q[used], back.reshape(-1, 3)


def weigh(h, index):
    p = h.p
    x, y, z = p.T
    ax = np.abs(x)
    r = np.c_[ax, y, z]  # everything as if on the right
    w = np.zeros((len(p), len(index)))
    of = lambda n: index[n]  # noqa: B023
    R, L = x >= 0, x < 0

    def give(bone, from_, how):
        w[:, of(bone)] += w[:, of(from_)] * how
        w[:, of(from_)] *= 1 - how

    def take(bone, how):
        """So much of a point goes to this bone; on both sides if there are two."""
        nonlocal w
        w *= 1 - how[:, None]
        if bone in index:
            w[:, of(bone)] += how
        else:
            w[:, of(bone + "R")] += how * R
            w[:, of(bone + "L")] += how * L

    # The trunk, handed on from bone to bone along the back.
    w[:, of("Hips")] = 1
    for n, up, at, wide in (
        ("Loin1", "Hips", 0.36, 0.08),
        ("Loin2", "Loin1", 0.20, 0.08),
        ("Back", "Loin2", 0.04, 0.08),
        ("Chest", "Back", -0.14, 0.08),
    ):
        give(n, up, smooth(at + wide, at - wide, z))
    # The neck, along itself; the head from behind the jaw.
    along = (y - 0.90) * 0.52 - (z + 0.44) * 0.854
    ahead = smooth(-0.34, -0.50, z)
    give("Neck1", "Chest", smooth(-0.060, 0.140, along) * ahead)
    for a, b, at in (
        ("Neck2", "Neck1", 0.135),
        ("Neck3", "Neck2", 0.255),
        ("Neck4", "Neck3", 0.365),
    ):
        give(a, b, smooth(at - 0.085, at + 0.085, along))
    give("Head", "Neck4", smooth(-0.785, -0.850, z + 0.10 * smooth(1.10, 1.22, y) * 0.3))
    # The belly hangs from the back and breathes; the udder swings with it.
    soft = smooth(0.82, 0.62, y) * smooth(-0.27, -0.10, z) * smooth(0.52, 0.34, z) * 0.8
    take("Belly", soft * smooth(0.21, 0.16, ax - 0.35 * smooth(0.25, 0.1, z)))
    bag = (
        smooth(0.68, 0.58, y)
        * smooth(0.30, 0.36, z)
        * smooth(0.62, 0.56, z)
        * smooth(0.13, 0.10, ax)
    )
    take("Udder", bag)
    # The dewlap swings after the neck.
    far, _ = to_line(p, DEWLAP)
    take(
        "Throat",
        smooth(0.105, 0.030, far) * smooth(0.080, 0.035, ax) * smooth(-0.40, -0.50, z) * 0.62,
    )

    # The forelegs.
    q = r * [0, 1, 1]
    d, _ = to_line(q, [(0, 1.110, -0.340), (0, 0.960, -0.420), (0, 0.790, -0.520)])
    take(
        "Scapula", smooth(0.19, 0.07, d) * smooth(0.055, 0.12, ax) * smooth(-0.70, -0.60, z) * 0.85
    )
    d, _ = to_line(q, [(0, 0.790, -0.520), (0, 0.695, -0.375)])
    d2, _ = to_line(q, [(0, 0.900, -0.300), (0, 0.720, -0.350)])
    take(
        "UpperArm",
        np.maximum(smooth(0.145, 0.05, d), smooth(0.10, 0.03, d2) * 0.75)
        * smooth(0.075, 0.125, ax)
        * smooth(0.90, 0.78, y),
    )
    fore = (
        smooth(-0.56, -0.52, z)
        * smooth(-0.27, -0.31, z)
        * np.maximum(smooth(0.080, 0.112, ax), smooth(0.53, 0.50, y))
        * (y < 0.8)
    )
    take("LowerArm", fore * smooth(0.735, 0.625, y + 0.35 * (z + 0.375)))
    take("Hand", fore * smooth(0.425, 0.350, y))
    take("Finger", fore * smooth(0.190, 0.120, y))

    # The hind legs.
    rear = smooth(0.22, 0.38, z + 0.25 * (y - 0.75)) * (z < 0.790)
    leg = np.maximum(smooth(0.045, 0.095, ax), smooth(0.60, 0.55, y) * (z > 0.52))
    take("Thigh", rear * leg * smooth(1.06, 0.86, y + 0.12 * smooth(0.55, 0.72, z)) * 0.97)
    t = (y - 0.715) * -0.63 + (z - 0.40) * 0.777
    take(
        "Shin",
        rear * leg * smooth(-0.03, 0.12, t) * smooth(0.80, 0.66, y + 0.05 * smooth(0.5, 0.4, z)),
    )
    take("Foot", rear * leg * smooth(0.040, -0.030, y - (0.500 + 1.0 * (z - 0.690))) * (y < 0.60))
    take("Toe", rear * leg * smooth(0.200, 0.130, y) * (y < 0.4))

    # The tail.
    far, on = to_line(p, TAIL_LINE)
    joints = to_line(np.array(TAIL), TAIL_LINE)[1]
    tail = (
        smooth(0.060, 0.045, far)
        * smooth(0.0, 0.055, on)
        * np.maximum(z > 0.772, (y > 1.03) * smooth(0.055, 0.03, ax))
    )
    each = np.zeros((len(p), 7))
    each[:, 0] = 1
    for i in range(1, 7):
        s = smooth(joints[i] - 0.035, joints[i] + 0.035, on)
        each[:, i] = each[:, i - 1] * s
        each[:, i - 1] *= 1 - s
    w *= 1 - tail[:, None]
    for i in range(7):
        w[:, of(f"Tail{i + 1}")] += tail * each[:, i]
    w = h.even(w, 6)
    head = w[:, of("Head")] + w[:, of("Neck4")] > 0.5

    # On the head: how far down it, and how far out of it.
    s, o = (r - POLL) @ DOWN, (r - POLL) @ OUT
    from scipy.sparse.csgraph import connected_components

    piece = connected_components(h.near, False)[1][h.weld]
    horn = piece != np.bincount(piece).argmax()
    h.kind = np.zeros(len(p), int)
    h.kind[horn] = KINDS["horn"]

    def among(bone, how, from_="Head"):
        for k, one in (("R", R), ("L", L)):
            up_ = from_ + k if from_ + k in index else from_
            give(bone + k, up_, how * one)

    # The jaw: everything under the parting of the lips, and the cheek between.
    middle = np.interp(s, [0.30, 0.34, 0.40, 0.47], [-0.066, -0.062, -0.054, -0.051])
    low = (
        head
        & ~horn
        & ((s > 0.350) & (o < middle) | (s > 0.235) & (o < -0.112) | (s > 0.19) & (o < -0.150))
    )
    high = (
        head & ~horn & ((s > 0.350) & (o >= middle) | (s < 0.350) & (o > -0.052))
        | (s < 0.115)
        | ~head
        | horn
    )
    jaw = h.settle(low & ~high, high)
    w[:, of("Head")] += w[:, of("Neck4")] * jaw
    w[:, of("Neck4")] *= 1 - jaw
    give("Jaw", "Head", jaw)
    # Inside the lips.
    n = h.n
    facing = n @ OUT
    inside = head & (s > 0.325) & (s < 0.468) & (ax < 0.050)
    mouth = inside & (
        low & (facing > 0.45) & (ax < 0.047)
        | ~low & (np.abs(o - middle) < 0.030) & (facing < -0.55)
    )
    h.kind[mouth] = KINDS["mouth"]

    # Ears.
    axis = EAR1 - EAR0
    e = (r - EAR0) @ axis / (axis @ axis)
    d, _ = to_line(r, [EAR0, EAR1])
    ear = (
        head
        & ~horn
        & (e > -0.05)
        & (d < 0.085)
        & (ax > 0.085)
        & (s < 0.17 + 0.25 * smooth(0.0, 0.3, e))
    )
    grip = h.settle(ear & (e > 0.16) & (d < 0.075), ~(ear & (e > 0.0)))
    among("Ear1", grip)
    among("Ear2", smooth(0.24, 0.46, e) * ear, "Ear1")
    among("Ear3", smooth(0.56, 0.80, e) * ear, "Ear2")
    h.ear = ear * smooth(0.05, 0.16, e)
    w[horn] = 0
    w[horn & R, of("HornR")] = 1
    w[horn & L, of("HornL")] = 1

    # Lids and the lip that curls.
    away = np.linalg.norm(r - EYE, axis=1)
    v = (r - EYE) @ LID_UP
    ahead = (r - EYE) @ EYE_WAY > 0.002
    near = smooth(0.040, 0.0265, away) * ahead * head
    upper = smooth(-0.0025, 0.0025, v)
    among("LidUp", near * upper)
    among("LidLow", near / np.maximum(1 - near * upper, 1e-3) * (1 - upper))
    h.lid = smooth(0.0275, 0.0245, away) * ahead
    lip = smooth(0.075, 0.02, np.linalg.norm(r - face(0.435, -0.015, 0.045), axis=1)) * ~low * head
    among("Lip", lip * smooth(0.0, 0.03, ax) * 0.8)
    h.s, h.o = s, o
    h.w = w / w.sum(1, keepdims=True)


def shut(p, how):
    """Turned up about the jaw's hinge, as far as ``how`` says of all the way."""
    a = (GAPE + 0.030) * np.asarray(how, float)  # and pressed together
    c, s, q = np.cos(a), np.sin(a), p - HINGE
    return HINGE + np.stack([q[:, 0], q[:, 1] * c - q[:, 2] * s, q[:, 1] * s + q[:, 2] * c], -1)


def tongue():
    """In the floor of the mouth, thick and pointed. Its uv is of no use: the shader colours it."""
    s = np.array([0.290, 0.330, 0.365, 0.395, 0.420, 0.436, 0.443])
    out = np.array([-0.082, -0.071, -0.0635, -0.0595, -0.0575, -0.0570, -0.0570])
    wide = np.array([0.026, 0.0275, 0.0265, 0.0240, 0.0190, 0.0110, 0.0030])
    thick = np.array([0.012, 0.0125, 0.0110, 0.0095, 0.0080, 0.0055, 0.0020])
    p, t, sides = [], [], 14
    for a, b, w, h in zip(s, out, wide, thick, strict=True):
        for k in range(sides):
            g = 2 * np.pi * k / sides
            groove = 0.18 * np.exp(-((np.cos(g) / 0.25) ** 2)) * (np.sin(g) > 0)
            p.append(face(a, b + h * np.sin(g) * (1 - groove), w * np.cos(g)))
    for i in range(len(s) - 1):
        for k in range(sides):
            a, b = i * sides + k, i * sides + (k + 1) % sides
            t += [[a, b, a + sides], [b, b + sides, a + sides]]
    p, t = np.array(p), np.array(t)
    c = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    if np.einsum("ij,ij->i", c, p[t].mean(1) - p.mean(0)).sum() < 0:
        t = t[:, ::-1]
    return p, np.tile(DARK, (len(p), 1)), t, np.repeat(s, sides)


# How long the hair is on each bone, in metres.
LONG = dict(
    Hips=0.012,
    Loin1=0.012,
    Loin2=0.012,
    Back=0.012,
    Chest=0.013,
    Belly=0.014,
    Throat=0.013,
    Neck1=0.014,
)
LONG.update(
    Neck2=0.014,
    Neck3=0.014,
    Neck4=0.013,
    Head=0.009,
    Jaw=0.009,
    Lip=0.004,
    Ear1=0.010,
    Ear2=0.010,
    Ear3=0.010,
)
LONG.update(
    LidUp=0.004,
    LidLow=0.004,
    Scapula=0.012,
    UpperArm=0.011,
    LowerArm=0.009,
    Hand=0.007,
    Finger=0.008,
)
LONG.update(
    Udder=0.008, Thigh=0.012, Shin=0.010, Foot=0.007, Toe=0.008, Horn=0, Tongue1=0, Tongue2=0
)

# Which way the hair lies on each bone: the right side's, mirrored on the left.
LIES = dict(
    Hips=(0.1, -0.5, 1),
    Loin1=(0.1, -0.6, 1),
    Loin2=(0.1, -0.6, 1),
    Back=(0.1, -0.7, 1),
    Chest=(0.1, -0.7, 1),
)
LIES.update(
    Belly=(0.1, -0.3, 1),
    Throat=(0.1, -1, 0.5),
    Neck1=(0.1, -1, 0.8),
    Neck2=(0.1, -1, 0.8),
    Neck3=(0.1, -1, 0.8),
)
LIES.update(
    Neck4=(0.1, -1, 0.7),
    Head=(0.12, -1, -0.5),
    Jaw=(0.2, -0.5, 1),
    Lip=(0.4, -1, -0.2),
    LidUp=(0.6, 0.5, 0.4),
)
LIES.update(
    LidLow=(0.3, -1, 0.1),
    Ear1=(1, 0.02, 0.1),
    Ear2=(1, -0.1, 0.1),
    Ear3=(1, -0.3, 0.1),
    Scapula=(0, -0.9, 0.6),
)
LIES.update(
    UpperArm=(0, -1, 0.6),
    LowerArm=(0, -1, 0.3),
    Hand=(0, -1, 0.05),
    Finger=(0, -1, -0.2),
    Thigh=(0, -1, 0.7),
)
LIES.update(
    Udder=(0.1, -0.3, 1), Shin=(0, -1, 0.8), Foot=(0, -1, 0.05), Toe=(0, -1, -0.2), Horn=(1, 0.5, 0)
)


def finish(h, bones, index):
    """The mouth shut, hair, bare skin, and what is stuck on: eyes, tongue, teeth, lashes."""
    p, w, s, o = h.p, h.w, h.s, h.o
    ax = np.abs(p[:, 0])
    of = lambda n: w[:, index[n]] if n in index else w[:, index[n + "R"]] + w[:, index[n + "L"]]  # noqa: B023
    head = of("Head") + of("Jaw") + of("LidUp") + of("LidLow") + of("Lip")
    n = h.n
    grow, comb = np.zeros(len(p)), np.zeros((len(p), 3))
    flip = np.where(p[:, 0:1] < 0, [-1, 1, 1], [1, 1, 1])
    for b in {k[:-1] if k[-1] in "RL" else k for k in index}:
        way = (0, -1, 0.05) if b.startswith("Tail") else LIES.get(b)
        if way is None:
            continue
        grow += of(b) * (0.012 if b.startswith("Tail") else LONG[b])
        comb += of(b)[:, None] * unit(np.array(way, float)) * flip
    # A forelock, fringes in the ears, longer hair under the dewlap, the tail's brush.
    lock = np.exp(-((s / 0.050) ** 2 + (ax / 0.062) ** 2)) * head * (o > -0.03)
    grow += 0.022 * lock
    e = (np.c_[ax, p[:, 1:]] - EAR0) @ (EAR1 - EAR0) / ((EAR1 - EAR0) @ (EAR1 - EAR0))
    front = h.ear * smooth(0.0, -0.5, n[:, 2])
    grow += front * (0.020 * smooth(0.0, 0.25, e) * smooth(1.0, 0.6, e)) + 0.006 * h.ear * smooth(
        0.5, 0.0, np.abs(n[:, 2])
    )
    _, on = to_line(p, TAIL_LINE)
    tail = sum(of(f"Tail{i}") for i in range(1, 8))
    grow += tail * 0.055 * smooth(0.66, 0.80, on)
    # Above the whorl on its brow the hair runs up, below it down to the nose.
    rise = smooth(0.12, 0.07, s) * head * (o > -0.06) * (1 - h.ear)
    comb = comb * (1 - rise[:, None]) + rise[:, None] * (
        -DOWN + OUT * 0.3 + np.array([1.0, 0, 0]) * np.sign(p[:, 0:1]) * 0.4
    )
    fall = lock[:, None]
    comb = comb * (1 - fall) + fall * (DOWN + OUT * 0.4 + np.array([1.0, 0, 0]) * p[:, 0:1] * 6)
    for _ in range(3):
        comb = comb - n * np.einsum("ij,ij->i", comb, n)[:, None]
        comb = h.even(unit(comb), 4)
    comb = unit(comb - n * np.einsum("ij,ij->i", comb, n)[:, None])

    # The wet muzzle, the lips, lids, udder, hooves.
    snout = s - 0.35 * np.maximum(o - 0.012, 0) - 0.20 * np.maximum(ax - 0.030, 0)
    pad = head * smooth(0.440, 0.458, snout) * (of("Jaw") < 0.3)
    dug = np.maximum(
        smooth(0.52, 0.505, p[:, 1]) * (p[:, 2] > 0.36) * (p[:, 2] < 0.53) * (ax < 0.10), 0
    )
    bag = (
        smooth(0.62, 0.54, p[:, 1])
        * smooth(0.30, 0.38, p[:, 2])
        * smooth(0.62, 0.54, p[:, 2])
        * (ax < 0.13)
    )
    foot = np.where(p[:, 2] < 0, -0.456, 0.630)
    # The horn begins where the leg ends: lower at the heel; and the two small claws.
    crown = 0.060 + 0.012 * smooth(0.03, -0.05, p[:, 2] - foot)
    hoof = (p[:, 1] < crown) & (ax > 0.05) & (np.abs(p[:, 2] - foot) < 0.11)
    small = (
        (np.abs(p[:, 1] - 0.118) < 0.018)
        & (p[:, 2] - foot > 0.050)
        & (ax > 0.05)
        & (p[:, 2] - foot < 0.09)
    )
    kind = h.kind
    skin = kind == 0
    bare = np.maximum.reduce([pad, h.lid * head, dug, 0.72 * bag])
    lips = np.isin(h.weld, h.weld[kind == KINDS["mouth"]])
    lipline = smooth(0.014, 0.003, h.apart(lips, 0.03)) * (s > 0.33) * (kind != KINDS["mouth"])
    bare = np.maximum(bare, lipline)
    bare = np.maximum(bare, front * smooth(0.9, 0.3, e) * 0.55)
    kind[skin & (pad > 0.5)] = KINDS["nose"]
    kind[skin & (hoof | small)] = KINDS["horn"]
    grow *= (1 - np.clip(bare, 0, 1)) ** 2 * np.where(bare > 0.4, 0.3, 1)
    grow = np.where(front > 0.3, np.maximum(grow, front * 0.016 * smooth(1.0, 0.6, e)), grow)
    grow = h.even(grow, 3)
    grow[kind != 0] = 0
    # In the mouth it says how much of a point is tongue.
    bare[kind == KINDS["mouth"]] = 0
    bare[kind == KINDS["horn"]] = 1
    h.own = np.c_[
        lock, pad, np.maximum(bag, dug), h.ear, tail * on, head, front, lipline, h.lid * head
    ]

    # Everything on the jaw comes up with it.
    h.p = shut(p, w[:, index["Jaw"]])
    h._weld()
    base = len(h.p)
    for side, k in (("R", 1), ("L", -1)):
        turn = np.array([k, 1, 1])
        h.join(*ball(EYE * turn, 0.0203, EYE_WAY * turn, 13, 24), "eye", index["Eye" + side])
        for a, b, bend, r_ in lashes():
            c = cone(a * turn, b * turn, r_, bend * turn, 3, 4)
            h.join(c[0], np.tile(DARK, (len(c[0]), 1)), c[2], "horn", index["LidUp" + side])
        for a, b, r_ in teeth():
            c = cone(a * turn, b * turn, r_, -DOWN * 0.002, 6, 4, 0.6)
            h.join(c[0], np.tile(DARK, (len(c[0]), 1)), c[2], "tooth", index["Jaw"])
    q, uv, t, at = tongue()
    share = np.zeros((len(q), len(index)))
    tip = smooth(0.335, 0.385, at)
    root = smooth(0.285, 0.32, at)
    share[:, index["Jaw"]] = 1 - root
    share[:, index["Tongue1"]] = root * (1 - tip)
    share[:, index["Tongue2"]] = root * tip
    many = len(h.p)
    h.join(q, uv, t, "mouth", share)
    more = len(h.p) - base
    h.own = np.vstack([h.own, np.zeros((more, h.own.shape[1]))])
    grow, bare = np.r_[grow, np.zeros(more)], np.r_[bare, np.ones(more)]
    assert many + len(q) == len(h.p)
    comb = np.vstack([comb, np.tile([0, 0, 1.0], (more, 1))])
    return h, bones, comb, grow, bare


def lashes():
    """Long and dark, along the upper lid."""
    out = []
    for i in range(11):
        a = -0.95 + 1.9 * i / 10
        way = unit(EYE_WAY * np.cos(0.50) + LID_UP * np.sin(0.50))
        root = (
            EYE
            + unit(way * np.cos(a * 0.75) + SLIT * np.sin(a * 0.75) * 0.95 - LID_UP * 0.10 * a * a)
            * 0.0235
        )
        tip = root + unit(EYE_WAY * 0.9 + SLIT * a * 0.8 - LID_UP * 0.30) * (0.017 - 0.005 * abs(a))
        out.append((root, tip, -LID_UP * 0.016, 0.00055))
    return out


def teeth():
    """The four pairs in the lower jaw; there are none above."""
    out = []
    for i in range(4):
        x = 0.0045 + 0.0082 * i
        at = face(0.4500 - 0.0022 * i * i, -0.0660, x)
        out.append((at, at + OUT * 0.0135 + DOWN * 0.0040, 0.0048))
    return out


def save(folder):
    h, bones, comb, grow, bare = cow()
    names = [b[0] for b in bones]
    face_ = h.w[
        :, [names.index(n) for n in ("Head", "Jaw", "LidUpR", "LidLowR", "LidUpL", "LidLowL")]
    ]
    extra = np.c_[(h.kind[:, None] == np.arange(len(KINDS))).astype(float), face_]
    levels = [h.t, thinner(h, extra, 11000, 0.008)]
    levels.append(thinner(h, extra, 3600, 0.024, ("tooth", "mouth")))
    levels.append(thinner(h, extra, 1000, 0.10, ("tooth", "mouth", "eye")))
    open_ = write(os.path.join(folder, "cow.hide"), "Cow", bones, h, comb, grow, bare, levels)
    return h, bones, comb, grow, bare, open_

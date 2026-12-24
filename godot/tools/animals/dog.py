"""A street dog of Kathmandu: lean, half a metre at the shoulder, ears half up, tail in a sickle."""

import numpy as np
from beast import STUFF, Beast, bar, egg, less, rope, smooth
from form import fbm

# The line where the lips meet, on the right.
LIPS = [
    (0.0350, 0.5560, -0.4180),
    (0.0310, 0.5490, -0.4480),
    (0.0245, 0.5455, -0.4850),
    (0.0160, 0.5450, -0.5120),
    (0.0100, 0.5460, -0.5250),
]


def dog():
    b = Beast("Dog", 0.0035, 0.09)
    b.low, b.high = (-0.2, 0, -0.62), (0.2, 0.74, 0.5)
    b.bone("Chest", None, (0, 0.42, -0.10))
    b.bone("Rump", "Chest", (0, 0.44, 0.10))
    b.bone("Belly", "Chest", (0, 0.36, 0.02))
    b.bone("Neck", "Chest", (0, 0.455, -0.225))
    b.bone("Head", "Neck", (0, 0.575, -0.335))
    b.bone("Jaw", "Head", (0, 0.555, -0.365))
    b.bone("EarR", "Head", (0.045, 0.632, -0.352))
    b.bone("Tail1", "Rump", (0, 0.462, 0.275))
    b.bone("Tail2", "Tail1", (0, 0.515, 0.365))
    b.bone("Tail3", "Tail2", (0, 0.600, 0.395))
    b.bone("ForeUpperR", "Chest", (0.070, 0.375, -0.225))
    b.bone("ForeLowerR", "ForeUpperR", (0.076, 0.282, -0.140))
    b.bone("ForeShankR", "ForeLowerR", (0.066, 0.118, -0.152))
    b.bone("ForeFootR", "ForeShankR", (0.066, 0.036, -0.166))
    b.bone("HindUpperR", "Rump", (0.055, 0.430, 0.205))
    b.bone("HindLowerR", "HindUpperR", (0.076, 0.315, 0.135))
    b.bone("HindShankR", "HindLowerR", (0.068, 0.158, 0.262))
    b.bone("HindFootR", "HindShankR", (0.068, 0.034, 0.236))

    # The barrel: deep at the elbows, tucked up before the thighs.
    b.add("Chest", egg((0, 0.392, -0.130), (0.088, 0.120, 0.170), rx=6), 0.03)
    b.add("Chest", egg((0, 0.352, -0.175), (0.066, 0.088, 0.090)), 0.05)
    b.add("Chest", egg((0, 0.455, -0.150), (0.052, 0.058, 0.130)), 0.04)
    b.add("Belly", egg((0, 0.400, 0.045), (0.076, 0.085, 0.165), rx=-9), 0.05)
    b.add("Rump", egg((0, 0.440, 0.125), (0.062, 0.062, 0.150), rx=-2), 0.05)
    b.add("Rump", egg((0, 0.425, 0.225), (0.070, 0.074, 0.080)), 0.04)
    # Neck, thicker below, with loose skin at the throat.
    b.add(
        "Neck",
        rope(
            [(0, 0.435, -0.200), (0, 0.505, -0.285), (0, 0.572, -0.340)],
            (0.078, 0.060, 0.050),
            0.86,
        ),
        0.05,
    )
    b.add("Neck", bar((0, 0.385, -0.235), (0, 0.520, -0.345), 0.050, 0.036, 0.9), 0.04)
    # Skull, brow, cheeks and the muzzle with its lips.
    b.add("Head", egg((0, 0.598, -0.378), (0.050, 0.046, 0.062), rx=-8), 0.02)
    b.add("Head", egg((0.026, 0.582, -0.392), (0.028, 0.034, 0.042)), 0.018)
    b.add("Head", egg((0.022, 0.610, -0.418), (0.017, 0.012, 0.022), rx=-20), 0.012)
    b.add("Head", bar((0, 0.578, -0.425), (0, 0.562, -0.520), 0.032, 0.021, 0.92), 0.022)
    b.add("Head", bar((0.011, 0.560, -0.440), (0.009, 0.549, -0.515), 0.020, 0.0145), 0.012)
    b.add("Jaw", bar((0, 0.550, -0.390), (0, 0.533, -0.500), 0.024, 0.0125, 1.05), 0.012)
    b.add("Head", egg((0, 0.5665, -0.5385), (0.0135, 0.0105, 0.0105)), 0.004, "nose")
    # Where the lips meet, the nostrils and the sockets.
    b.hole(rope(LIPS, (0.0030, 0.0034, 0.0034, 0.0032, 0.0030)), 0.003)
    b.hole(egg((0.0068, 0.566, -0.5500), (0.0030, 0.0034, 0.0050)), 0.002)
    b.hole(egg((0.0350, 0.5965, -0.4265), (0.0100, 0.0088, 0.0110)), 0.007)
    b.eye("Head", (0.0300, 0.5960, -0.4205), 0.0108)
    # Ears stand to the half and tip over.
    lean = dict(rx=6, ry=-38, rz=-20)
    ear = egg((0.0590, 0.6520, -0.3560), (0.0240, 0.0460, 0.0110), **lean)
    b.add(
        "EarR",
        less(ear, egg((0.0650, 0.6560, -0.3690), (0.0170, 0.0360, 0.0120), **lean), 0.004),
        0.010,
    )
    b.add(
        "EarR",
        egg((0.0760, 0.6860, -0.3740), (0.0165, 0.0190, 0.0085), rx=62, ry=-38, rz=-14),
        0.014,
    )

    # Shoulder and foreleg.
    b.add("ForeUpperR", egg((0.058, 0.400, -0.195), (0.034, 0.082, 0.052), rx=-24), 0.03)
    b.add("ForeUpperR", bar((0.068, 0.365, -0.215), (0.073, 0.290, -0.145), 0.036, 0.028), 0.03)
    b.add("ForeUpperR", egg((0.070, 0.330, -0.140), (0.024, 0.048, 0.034), rx=20), 0.025)
    b.add("ForeLowerR", bar((0.075, 0.285, -0.140), (0.068, 0.195, -0.148), 0.0245, 0.0165), 0.018)
    b.add("ForeLowerR", bar((0.068, 0.195, -0.148), (0.066, 0.120, -0.152), 0.0165, 0.0135), 0.010)
    b.add("ForeShankR", egg((0.066, 0.116, -0.153), (0.0150, 0.0180, 0.0155)), 0.008)
    b.add("ForeShankR", bar((0.066, 0.112, -0.152), (0.066, 0.040, -0.164), 0.0132, 0.0145), 0.008)
    # Thigh, gaskin, hock with its point behind, and the long hind foot.
    b.add("HindUpperR", egg((0.052, 0.395, 0.195), (0.036, 0.100, 0.070), rx=28), 0.03)
    b.add("HindUpperR", bar((0.058, 0.400, 0.200), (0.072, 0.322, 0.142), 0.048, 0.032), 0.03)
    b.add("HindLowerR", bar((0.074, 0.320, 0.140), (0.070, 0.235, 0.205), 0.031, 0.021), 0.022)
    b.add("HindLowerR", bar((0.070, 0.240, 0.200), (0.068, 0.165, 0.258), 0.022, 0.0125), 0.012)
    b.add("HindLowerR", bar((0.069, 0.260, 0.215), (0.068, 0.172, 0.274), 0.013, 0.0062), 0.010)
    b.add("HindShankR", egg((0.068, 0.160, 0.264), (0.0135, 0.0200, 0.0170), rx=20), 0.008)
    b.add("HindShankR", bar((0.068, 0.155, 0.262), (0.068, 0.040, 0.238), 0.0130, 0.0132), 0.008)
    # Paws: four toes with a claw each.
    for foot, x, z in (("ForeFootR", 0.066, -0.172), ("HindFootR", 0.068, 0.228)):
        b.add(foot, egg((x, 0.022, z), (0.0205, 0.0215, 0.0260), rx=10), 0.010)
        for dx, dz in (
            (-0.0145, -0.0165),
            (-0.0050, -0.0260),
            (0.0050, -0.0260),
            (0.0145, -0.0165),
        ):
            b.add(foot, egg((x + dx, 0.0145, z + dz), (0.0070, 0.0125, 0.0165), rx=16), 0.0035)
            b.add(
                foot,
                bar(
                    (x + dx, 0.0125, z + dz - 0.0130),
                    (x + dx, 0.0060, z + dz - 0.0205),
                    0.0028,
                    0.0016,
                ),
                0.002,
                "horn",
            )

    # Tail, bushier in the middle than at the root.
    b.add(
        "Tail1",
        rope([(0, 0.455, 0.262), (0, 0.488, 0.325), (0, 0.520, 0.368)], (0.030, 0.0225, 0.0235)),
        0.02,
    )
    b.add(
        "Tail2",
        rope([(0, 0.518, 0.366), (0, 0.560, 0.392), (0, 0.602, 0.395)], (0.0235, 0.0245, 0.0235)),
        0.012,
    )
    b.add(
        "Tail3",
        rope(
            [(0, 0.600, 0.395), (0, 0.645, 0.378), (0, 0.676, 0.340), (0, 0.684, 0.310)],
            (0.0235, 0.0205, 0.0140, 0.0050),
        ),
        0.012,
    )
    return b


def paint(p, n, kind):
    """Dark along the back, tan or dark points at muzzle, ears and feet, white below."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    wild = fbm(p, 14, 3) * 0.5 + fbm(p, 40, 5) * 0.25
    trunk = smooth(-0.30, -0.18, z) * smooth(0.33, 0.24, z)
    back = smooth(0.395, 0.475, y + wild * 0.03) * np.maximum(trunk, smooth(0.40, 0.47, y))
    muzzle = smooth(-0.445, -0.500, z)
    ears = smooth(0.628, 0.665, y) * smooth(-0.392, -0.378, z - (y > 0.66))
    tail = smooth(0.30, 0.40, z) * 0.55
    points = np.maximum(np.maximum(muzzle, ears), tail)
    # The rims of the eyes and the corners of the mouth.
    eye = np.linalg.norm(np.c_[x, y, z] - [0.0325, 0.5960, -0.4255], axis=1)
    points = np.maximum(points, smooth(0.0175, 0.0125, eye))
    lips = rope(LIPS, [0] * 5)(np.c_[x, y, z])
    points = np.maximum(points, smooth(0.0065, 0.0030, lips))
    feet = smooth(0.13, 0.07, y + wild * 0.03)
    chest = smooth(0.40, 0.33, y + wild * 0.03) * smooth(-0.13, -0.24, z) * smooth(0.075, 0.03, x)
    belly = smooth(0.0, -0.75, n[:, 1]) * smooth(0.22, 0.30, y) * smooth(0.46, 0.40, y) * trunk
    blaze = smooth(0.016, 0.006, x) * smooth(-0.39, -0.43, z) * smooth(0.565, 0.58, y)
    white = np.maximum.reduce([feet, chest, belly, blaze * 0.6])
    return np.c_[back, points, white]


def hair(p, n):
    """How long the hair is: short on face and legs, longer at the neck, the rump and the tail."""
    y, z = p[:, 1], p[:, 2]
    long_ = smooth(0.20, 0.40, y) * smooth(-0.40, -0.28, z)
    return long_ * (0.6 + 0.4 * smooth(0.26, 0.34, z)) * 2 - 1


SAVE = dict(faces=5500, error=0.0012, paint=paint, hair=hair, soft=0.011)
__all__ = ["SAVE", "STUFF", "dog"]

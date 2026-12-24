"""A small hill cow as they lie in Kathmandu's streets: a low hump, a dewlap, short horns."""

import numpy as np
from beast import Beast, bar, egg, less, rope, smooth
from form import fbm

LIPS = [
    (0.085, 0.905, -1.130),
    (0.082, 0.872, -1.180),
    (0.066, 0.846, -1.225),
    (0.040, 0.832, -1.255),
    (0.015, 0.830, -1.268),
]
HORN = [
    (0.066, 1.258, -0.955),
    (0.108, 1.290, -0.965),
    (0.140, 1.345, -0.990),
    (0.146, 1.400, -1.012),
    (0.134, 1.438, -1.022),
]


def cow():
    b = Beast("Cow", 0.0082, 0.22)
    b.low, b.high = (-0.42, 0, -1.36), (0.42, 1.48, 0.95)
    b.bone("Chest", None, (0, 0.92, -0.28))
    b.bone("Rump", "Chest", (0, 0.98, 0.28))
    b.bone("Belly", "Chest", (0, 0.80, 0.05))
    b.bone("Neck", "Chest", (0, 1.00, -0.56))
    b.bone("Head", "Neck", (0, 1.17, -0.90))
    b.bone("Jaw", "Head", (0, 1.08, -0.97))
    b.bone("EarR", "Head", (0.095, 1.190, -0.920))
    b.bone("Tail1", "Rump", (0, 1.13, 0.80))
    b.bone("Tail2", "Tail1", (0, 0.90, 0.865))
    b.bone("Tail3", "Tail2", (0, 0.66, 0.865))
    b.bone("ForeUpperR", "Chest", (0.155, 0.830, -0.530))
    b.bone("ForeLowerR", "ForeUpperR", (0.165, 0.655, -0.345))
    b.bone("ForeShankR", "ForeLowerR", (0.140, 0.345, -0.375))
    b.bone("ForeFootR", "ForeShankR", (0.140, 0.125, -0.385))
    b.bone("HindUpperR", "Rump", (0.130, 0.960, 0.590))
    b.bone("HindLowerR", "HindUpperR", (0.190, 0.690, 0.400))
    b.bone("HindShankR", "HindLowerR", (0.150, 0.455, 0.700))
    b.bone("HindFootR", "HindShankR", (0.150, 0.130, 0.640))

    # The barrel, wide and hanging, with the spine and the hips showing through.
    b.add("Chest", egg((0, 0.855, -0.300), (0.215, 0.300, 0.360)), 0.06)
    b.add("Chest", egg((0, 0.720, -0.480), (0.140, 0.190, 0.200)), 0.10)
    b.add("Chest", egg((0, 1.120, -0.330), (0.085, 0.090, 0.260), rx=3), 0.10)
    b.add("Chest", egg((0, 1.205, -0.400), (0.070, 0.085, 0.140), rx=-10), 0.07)
    b.add("Belly", egg((0, 0.800, 0.080), (0.275, 0.300, 0.420), rx=2), 0.12)
    b.add("Rump", bar((0, 1.130, -0.120), (0, 1.140, 0.640), 0.050, 0.055), 0.10)
    b.add("Rump", egg((0, 0.980, 0.460), (0.215, 0.190, 0.310), rx=-4), 0.10)
    b.add("Rump", bar((0.185, 1.080, 0.330), (0.205, 1.060, 0.360), 0.040), 0.08)
    b.add("Rump", bar((0.080, 1.090, 0.680), (0.095, 1.030, 0.770), 0.055, 0.045), 0.07)
    # The hollow in front of the hip.
    b.hole(egg((0.300, 1.030, 0.225), (0.075, 0.075, 0.080)), 0.09)
    # Udder, small between the thighs.
    b.add("Belly", egg((0, 0.560, 0.450), (0.085, 0.085, 0.110)), 0.05, "skin")
    b.add(
        "Belly", rope([(0.045, 0.500, 0.415), (0.047, 0.455, 0.412)], (0.016, 0.011)), 0.015, "skin"
    )
    b.add(
        "Belly", rope([(0.045, 0.505, 0.490), (0.047, 0.460, 0.492)], (0.016, 0.011)), 0.015, "skin"
    )
    # Neck and the fold of skin that hangs from it.
    b.add(
        "Neck",
        rope(
            [(0, 1.000, -0.480), (0, 1.080, -0.700), (0, 1.170, -0.890)],
            (0.185, 0.125, 0.092),
            0.66,
        ),
        0.10,
    )
    b.add(
        "Neck",
        rope(
            [(0, 0.830, -0.560), (0, 0.960, -0.740), (0, 1.080, -0.900)],
            (0.135, 0.095, 0.062),
            0.60,
        ),
        0.07,
    )
    b.add(
        "Neck",
        rope(
            [(0, 0.560, -0.560), (0, 0.660, -0.700), (0, 0.800, -0.800), (0, 0.950, -0.900)],
            (0.050, 0.050, 0.042, 0.030),
            0.45,
        ),
        0.06,
    )

    # The head: a long wedge, broad at the brow, broad again at the lips.
    b.add("Head", egg((0, 1.205, -0.955), (0.090, 0.070, 0.085)), 0.04)
    b.add("Head", egg((0.040, 1.130, -0.985), (0.062, 0.092, 0.085), rx=20), 0.03)
    b.add("Head", bar((0, 1.170, -1.000), (0, 0.930, -1.195), 0.068, 0.050, 1.05), 0.04)
    b.add("Head", bar((0.030, 1.060, -1.010), (0.030, 0.920, -1.150), 0.052, 0.040), 0.03)
    b.add("Head", egg((0.060, 1.158, -1.022), (0.028, 0.026, 0.040), rx=30), 0.025)
    b.add("Head", egg((0, 0.890, -1.220), (0.070, 0.046, 0.050), rx=38), 0.025, "nose")
    b.add("Head", egg((0.044, 0.906, -1.232), (0.026, 0.028, 0.028)), 0.012, "nose")
    b.add(
        "Jaw",
        rope(
            [(0.032, 1.050, -0.960), (0.026, 0.950, -1.060), (0.016, 0.850, -1.190)],
            (0.058, 0.040, 0.030),
        ),
        0.022,
    )
    b.add("Jaw", egg((0, 0.838, -1.212), (0.050, 0.026, 0.040), rx=38), 0.018, "nose")
    b.hole(rope(LIPS, (0.006, 0.008, 0.008, 0.007, 0.006)), 0.006)
    b.hole(egg((0.040, 0.912, -1.266), (0.011, 0.015, 0.018), rx=20, rz=-30), 0.006)
    b.hole(egg((0.094, 1.132, -1.040), (0.020, 0.018, 0.024)), 0.014)
    b.eye("Head", (0.0790, 1.1310, -1.0290), 0.0215)
    # Ears out to the side and a little down, like leaves.
    lean = dict(ry=16, rz=-14)
    ear = egg((0.185, 1.158, -0.915), (0.100, 0.050, 0.017), **lean)
    b.add(
        "EarR", less(ear, egg((0.190, 1.158, -0.937), (0.082, 0.036, 0.017), **lean), 0.008), 0.020
    )
    b.add("Head", rope(HORN, (0.030, 0.026, 0.021, 0.014, 0.005)), 0.010, "horn")

    # Shoulder and foreleg.
    b.add("ForeUpperR", egg((0.130, 0.900, -0.420), (0.075, 0.240, 0.140), rx=-22), 0.08)
    b.add("ForeUpperR", bar((0.150, 0.800, -0.500), (0.160, 0.670, -0.360), 0.100, 0.072), 0.07)
    b.add("ForeUpperR", egg((0.150, 0.745, -0.330), (0.060, 0.120, 0.085), rx=25), 0.06)
    b.add("ForeLowerR", bar((0.162, 0.660, -0.350), (0.146, 0.480, -0.365), 0.066, 0.043), 0.04)
    b.add("ForeLowerR", bar((0.146, 0.490, -0.364), (0.140, 0.360, -0.374), 0.043, 0.037), 0.025)
    b.add("ForeShankR", egg((0.140, 0.345, -0.378), (0.041, 0.052, 0.043)), 0.02)
    b.add("ForeShankR", bar((0.140, 0.330, -0.376), (0.140, 0.140, -0.383), 0.0300, 0.0285), 0.02)
    b.add("ForeShankR", egg((0.140, 0.125, -0.383), (0.037, 0.034, 0.038)), 0.014)
    # Thigh, gaskin and hock.
    b.add("HindUpperR", egg((0.125, 0.870, 0.560), (0.085, 0.265, 0.180), rx=22), 0.08)
    b.add("HindUpperR", bar((0.140, 0.900, 0.560), (0.180, 0.710, 0.420), 0.120, 0.078), 0.07)
    b.add("HindLowerR", bar((0.182, 0.700, 0.415), (0.162, 0.560, 0.590), 0.080, 0.052), 0.05)
    b.add("HindLowerR", bar((0.162, 0.570, 0.575), (0.150, 0.470, 0.690), 0.052, 0.034), 0.03)
    b.add("HindLowerR", bar((0.158, 0.640, 0.650), (0.150, 0.490, 0.742), 0.030, 0.015), 0.03)
    b.add("HindShankR", egg((0.150, 0.455, 0.705), (0.036, 0.058, 0.046), rx=16), 0.02)
    b.add("HindShankR", bar((0.150, 0.440, 0.698), (0.150, 0.145, 0.643), 0.0330, 0.0290), 0.02)
    b.add("HindShankR", egg((0.150, 0.130, 0.640), (0.037, 0.034, 0.039)), 0.014)
    # Pasterns and cloven hooves.
    for foot, x, z in (("ForeFootR", 0.140, -0.385), ("HindFootR", 0.150, 0.640)):
        b.add(foot, bar((x, 0.120, z), (x, 0.070, z - 0.030), 0.031, 0.034), 0.014)
        for s in (-1, 1):
            hoof = bar(
                (x + s * 0.0205, 0.058, z - 0.032),
                (x + s * 0.0225, 0.016, z - 0.062),
                0.0225,
                0.0275,
            )
            sole = egg((x, -0.050, z - 0.040), (0.3, 0.050, 0.3))
            b.add(foot, less(hoof, sole, 0.004), 0.004, "horn")

    # Tail, thin down to the brush at its end.
    b.add(
        "Tail1",
        rope([(0, 1.130, 0.760), (0, 1.080, 0.835), (0, 0.900, 0.862)], (0.052, 0.034, 0.022)),
        0.04,
    )
    b.add("Tail2", bar((0, 0.900, 0.862), (0, 0.660, 0.865), 0.022, 0.016), 0.012)
    b.add(
        "Tail3",
        rope(
            [(0, 0.660, 0.865), (0, 0.560, 0.866), (0, 0.420, 0.866), (0, 0.330, 0.866)],
            (0.017, 0.034, 0.036, 0.008),
        ),
        0.012,
    )
    return b


def paint(p, n, kind):
    """Darker over the shoulders and along the spine, dark at the lips, the shins and the brush."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    wild = fbm(p, 5, 3) * 0.5 + fbm(p, 14, 5) * 0.25
    trunk = smooth(-0.95, -0.70, z)
    back = (
        np.maximum(
            smooth(1.02, 1.20, y + wild * 0.08),
            smooth(0.35, 0.10, np.abs(z + 0.5)) * smooth(0.60, 0.85, y) * 0.7,
        )
        * trunk
    )
    brush = smooth(0.62, 0.55, y) * (z > 0.80)
    shins = smooth(0.48, 0.30, y + wild * 0.06) * (z < 0.80) * 0.75
    muzzle = smooth(-1.150, -1.205, z)
    eye = np.linalg.norm(np.c_[x, y, z] - [0.0850, 1.1310, -1.0350], axis=1)
    points = np.maximum.reduce([brush, shins, muzzle, smooth(0.038, 0.026, eye)])
    lips = rope(LIPS, [0] * 5)(np.c_[x, y, z])
    points = np.maximum(points, smooth(0.014, 0.007, lips))
    belly = smooth(-0.15, -0.8, n[:, 1]) * smooth(0.40, 0.48, y) * smooth(0.80, 0.70, y)
    star = smooth(0.034, 0.016, np.hypot(x, (y - 1.17) * 0.6)) * smooth(-0.98, -1.02, z)
    ring = smooth(0.055, 0.02, np.abs(z + 1.135)) * smooth(1.02, 0.96, y) * (z < -1.05) * 0.8
    white = np.maximum.reduce([belly, star, ring])
    return np.c_[back, points, white]


def hair(p, n):
    """Short and smooth all over, but for the brush of the tail."""
    return np.where((p[:, 2] > 0.80) & (p[:, 1] < 0.62), 1.0, -0.5)


SAVE = dict(faces=5500, error=0.003, paint=paint, hair=hair, soft=0.026)

"""Shop cartons and stand-up pouches. Label UVs match the two faces in labels.py."""

import numpy as np
from form import Good


class Parcel(Good):
    fine = False
    refine = False


def carton():
    g = Parcel("folded_carton")
    # One-piece wrap. The two ends have separate return flaps and a narrow glued lap.
    g.box(
        0.128,
        0.166,
        0.078,
        "ffffff",
        "paper",
        r=0.0023,
        seg=6,
        dye=True,
        prints={"front": "parcel", "back": "parcel_back"},
    )
    g.at(-0.064, 0.002, -0.030).box(0.001, 0.162, 0.012, "f7ead1", "paper", r=0.0004, seg=2)
    for side in (-1, 1):
        for y in (0.004, 0.158):
            g.at(0.064 * side, y, 0).box(0.0011, 0.004, 0.076, "e4b262", "foil", r=0.00035, seg=2)
    g.at(0, 0.1655, 0.003).box(0.125, 0.0014, 0.070, "faf2d8", "paper", r=0.0005, seg=4)
    g.at(0, 0.1666, -0.023).box(0.026, 0.0008, 0.031, "bc6c32", "foil", r=0.0003, seg=3)
    # Embossed seal on the tuck tab.
    for i in range(8):
        a = i * np.pi / 4
        g.at(0.006 * np.sin(a), 0.1674, -0.023 + 0.006 * np.cos(a), ry=i * 45).ball(
            0.0017, 0.00032, 0.0041, "f9d987", "foil", 16, 8
        )
    return g


def pouch():
    g = Parcel("gusset_pouch")
    # A superellipse opens into a flat base and gradually pinches shut into
    # two heat-sealed lips. Split at the two side seams for independent artwork.
    for side, face in ((1, "parcel"), (-1, "parcel_back")):
        a, t = np.meshgrid(np.linspace(-np.pi / 2, np.pi / 2, 81), np.linspace(0, 1, 57))
        s, c = np.sin(a), np.cos(a)
        c[:, (0, -1)] = 0
        # Sample the broad face as well as the rounded shoulders.
        x = 0.072 * s * (1 - 0.055 * np.sin(t * np.pi) ** 2)
        y = 0.192 * t
        fold = np.minimum(1, (1 - t) * 5.4)
        depth = 0.032 + 0.010 * np.sin(np.pi * t) - 0.007 * t
        crease = (0.0016 * np.sin(13 * s + 9 * t) + 0.0008 * np.cos(24 * s - 8 * t)) * np.sin(
            np.pi * t
        )
        z = np.sqrt(c) * (0.001 + (depth + crease) * fold)
        # A pressed zip line and raised ribs across the foil.
        z += np.sqrt(c) * np.exp(-(((t - 0.89) * 90) ** 2)) * 0.0016
        z += np.sqrt(c) * (t > 0.946) * 0.00055 * (1 + np.cos(s * 24 * np.pi))
        uv = np.stack((0.5 + s * 0.5, 1 - t), 2)
        g.grid(np.stack((x * side, y, z * side), 2), "fff8d8", "film", uv=uv, print_=face)
        # Close the top and bottom with an inset fold running along the centre.
        for row in (0, -1):
            rim = np.stack((x[row] * side, y[row], z[row] * side), 1)
            mid = rim.copy()
            mid[:, 2] = 0
            mid[:, 1] += 0.008 * c[row] if row == 0 else 0
            g.grid(np.stack((rim, mid)), "eec782", "foil", flip=row == 0)
    return g

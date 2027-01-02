"""Kathmandu Valley shop stock. Run python valley.py ../../goods/ValleyGoods.glb here."""

import sys

import numpy as np
from bake import model, write
from form import Good, fbm, rgb, soften
from parcels import carton, pouch

BRONZE = "e4b768"
CLAY = "b46141"
IVORY = "f5e6c2"
JADE = "245c56"
INK = "34251f"


class ValleyGood(Good):
    """These profiles already specify their final close-up resolution."""

    refine = False

    def __init__(self, name, fine):
        super().__init__(name + ("_fine" if fine else ""))
        self.fine = fine


def turn(g, points, colour, stuff, **kw):
    """Rounded wheel-thrown profiles, drawn in millimetres, including the return inside the lip."""
    g.lathe(soften(np.array(points) / 1000), colour, stuff, seg=128 if g.fine else 64, **kw)


def bead(g, radius, height, thick, colour, stuff="brass", waves=0):
    """Rolled edges and the raised slip bands the potter trails while turning the vessel."""
    # A periodic section, including the last ring of a scalloped band. A swept
    # tube can accumulate twist and leave a hairline crack where its ends meet.
    a, b = np.meshgrid(
        np.linspace(0, 2 * np.pi, 129 if g.fine else 65),
        np.linspace(0, 2 * np.pi, 19 if g.fine else 11),
    )
    r = radius + thick * np.cos(b)
    y = height + 2.4 * np.sin(a * waves) + thick * np.sin(b)
    g.grid(
        np.stack((r * np.sin(a), y, r * np.cos(a)), axis=2) / 1000,
        colour,
        stuff,
        wrap=True,
        wrap_rows=True,
    )


def ghaito(fine):
    g = ValleyGood("ghaito", fine)
    turn(
        g,
        [
            (0, 2),
            (36, 2),
            (41, 0),
            (48, 0),
            (49, 6),
            (81, 33),
            (103, 76),
            (105, 113),
            (96, 149),
            (75, 175),
            (44, 189),
            (39, 208),
            (43, 224),
            (53, 228),
            (53, 237),
            (36, 237),
            (31, 205),
            (36, 184),
            (88, 144),
            (98, 101),
            (89, 61),
            (46, 14),
            (0, 11),
        ],
        "ffffff",
        "food",
        dye=True,
        value=0.04,
    )
    bead(g, 104, 102, 2, INK, "food")
    bead(g, 103, 112, 2.1, IVORY, "food", 16)
    bead(g, 102, 121, 2, INK, "food")
    bead(g, 40.5, 208, 2.2, INK, "food")
    return g


def thimi(fine):
    g = ValleyGood("thimi", fine)
    turn(
        g,
        [
            (0, 6),
            (38, 6),
            (40, 0),
            (46, 0),
            (48, 8),
            (69, 16),
            (85, 32),
            (92, 52),
            (94, 72),
            (93, 77),
            (88, 77),
            (85, 53),
            (77, 34),
            (60, 21),
            (38, 15),
            (0, 14),
        ],
        "ffffff",
        "glaze",
        dye=True,
        wide=lambda a, y: 1 + 0.012 * np.cos(a * 20) * np.sin(y * 40),
    )
    bead(g, 93, 73, 2.1, IVORY, "glaze")
    bead(g, 92.6, 62, 2, IVORY, "glaze", 10)
    return g


def diyo(fine):
    g = ValleyGood("diyo", fine)

    def tip(a, y):
        return 1 + 0.42 * np.maximum(0, np.cos(a)) ** 14 * (y / 0.035) ** 1.4

    turn(
        g,
        [
            (0, 0),
            (23, 0),
            (26, 5),
            (45, 14),
            (55, 29),
            (56, 35),
            (49, 35),
            (42, 19),
            (22, 9),
            (0, 9),
        ],
        CLAY,
        "food",
        wide=tip,
    )
    # Small stamped dots around the inside of the broad rim.
    for a in np.linspace(0.45, 2 * np.pi - 0.45, 19):
        r = 0.0525 * tip(a, 0.0348)
        g.at(r * np.sin(a), 0.0348, r * np.cos(a)).ball(
            0.002, 0.0014, 0.002, "da9068", "food", 28 if fine else 14, 14 if fine else 7
        )
    return g


def cup(fine):
    g = ValleyGood("chiya_cup", fine)
    turn(
        g,
        [
            (0, 3),
            (22, 3),
            (24, 0),
            (28, 0),
            (30, 6),
            (38, 18),
            (42, 70),
            (44, 80),
            (39, 81),
            (34, 20),
            (27, 12),
            (0, 10),
        ],
        "ffffff",
        "glaze",
        dye=True,
    )
    g.tube(
        [
            (0.039, 0.066, 0),
            (0.069, 0.068, 0),
            (0.071, 0.043, 0),
            (0.053, 0.025, 0),
            (0.036, 0.023, 0),
        ],
        [0.007, 0.005, 0.005, 0.007],
        "ffffff",
        "glaze",
        n=30,
        sides=32 if fine else 16,
        dye=True,
    )
    bead(g, 42.6, 78, 1.6, INK, "glaze")
    bead(g, 41.5, 64, 1, IVORY, "glaze", 8)
    return g


def karuwa(fine):
    # Burnished metal. A punched cell pattern breaks the highlight into flat polygons.
    g = ValleyGood("karuwa", fine)
    turn(
        g,
        [
            (0, 2),
            (35, 2),
            (46, 0),
            (51, 0),
            (51, 6),
            (39, 12),
            (45, 23),
            (73, 44),
            (81, 78),
            (73, 110),
            (46, 124),
            (26, 138),
            (22, 178),
            (30, 196),
            (56, 213),
            (56, 218),
            (50, 218),
            (24, 201),
            (17, 177),
            (20, 135),
            (66, 102),
            (71, 63),
            (42, 30),
            (0, 28),
        ],
        BRONZE,
        "brass",
    )
    for r, y in [(50, 6), (79, 71), (79, 82), (26, 144), (25, 151), (31, 194), (55, 216)]:
        bead(g, r, y, 2.4, "f2ce86")
    # Tapered spout with a returned bore and an ornamental collar.
    g.at(0.069, 0.092, 0, rz=-27)
    turn(
        g,
        [
            (21, -6),
            (22, 4),
            (14, 11),
            (11, 29),
            (8, 86),
            (10, 91),
            (10, 95),
            (5, 95),
            (4, 84),
            (6, 18),
            (0, 15),
        ],
        BRONZE,
        "brass",
    )
    bead(g, 12, 26, 2.5, "f4d69e")
    return g


def lota(fine):
    g = ValleyGood("copper_lota", fine)
    turn(
        g,
        [
            (0, 0),
            (35, 0),
            (59, 16),
            (71, 46),
            (64, 81),
            (44, 94),
            (41, 105),
            (50, 124),
            (58, 125),
            (58, 129),
            (47, 129),
            (35, 104),
            (39, 91),
            (60, 74),
            (65, 46),
            (55, 19),
            (32, 6),
            (0, 6),
        ],
        "d6855c",
        "brass",
    )
    for r, y in [(43, 99), (43, 108), (57, 127)]:
        bead(g, r, y, 1.8, BRONZE)
    return g


def karahi(fine):
    g = ValleyGood("karahi", fine)
    turn(
        g,
        [
            (0, 0),
            (42, 0),
            (72, 15),
            (98, 40),
            (113, 75),
            (107, 75),
            (94, 45),
            (71, 22),
            (40, 5),
            (0, 5),
        ],
        "62625e",
        "steel",
    )
    bead(g, 110, 74, 3.6, "b8aba0", "steel")
    for side in (-1, 1):
        g.at()
        x = 0.103 * side
        g.tube(
            [
                (x * 0.94, 0.053, -0.033),
                (x * 1.19, 0.095, -0.035),
                (x * 1.25, 0.116, 0),
                (x * 1.19, 0.095, 0.035),
                (x * 0.94, 0.053, 0.033),
            ],
            0.005,
            BRONZE,
            "brass",
            n=32,
            sides=28 if fine else 14,
        )
        for z in (-0.033, 0.033):
            g.at(x * 0.94, 0.046, z).ball(0.007, 0.007, 0.007, BRONZE, "brass")
    return g


def caddy(fine):
    g = ValleyGood("ilam_caddy", fine)
    turn(
        g,
        [
            (0, 3),
            (49, 3),
            (50, 0),
            (54, 0),
            (54, 6),
            (52, 8),
            (52, 131),
            (49, 135),
            (49, 151),
            (0, 151),
        ],
        "ffffff",
        "enamel",
        dye=True,
    )
    turn(
        g,
        [(0, 138), (53, 138), (54, 142), (54, 158), (51, 162), (45, 162), (44, 159), (0, 159)],
        BRONZE,
        "brass",
    )
    for h in (10, 123, 129, 145):
        bead(g, 53 if h == 145 else 52, h, 1.2, BRONZE)
    # Two water-slide transfers on the cylinder. A folded join on the side and
    # a stamped rosette on the recessed lid are visible from the inspection tray.
    for angle, face in ((0, "parcel"), (180, "parcel_back")):
        g.at(ry=angle).sheet(
            lambda u, v: (
                0.0524 * np.sin(1.59 * (u - 0.5)),
                0.014 + 0.104 * v,
                0.0524 * np.cos(1.59 * (u - 0.5)),
            ),
            64 if fine else 32,
            4,
            IVORY,
            "paper",
            print_=face,
        )
    g.at(0.052, 0.010, 0).box(0.0018, 0.119, 0.004, BRONZE, "brass", r=0.0007, seg=2)
    if fine:
        g.at()
        bead(g, 36, 159, 0.8, INK, "enamel")
        for i in range(12):
            a = i * np.pi / 6
            g.at(0.020 * np.sin(a), 0.159, 0.020 * np.cos(a), ry=i * 30).ball(
                0.0045, 0.0009, 0.013, "844124", "enamel", 22, 10
            )
    return g


def leaves(fine):
    g = ValleyGood("ilam_leaf", fine)
    turn(g, [(0, 0), (42, 0), (62, 20), (68, 44), (62, 44), (55, 23), (0, 10)], JADE, "glaze")
    bead(g, 66, 43, 2, IVORY, "glaze")
    turn(
        g,
        [(0, 19), (56, 30), (60, 40), (42, 48), (24, 52), (0, 54)],
        "ffffff",
        "grain",
        dye=True,
        value=0.0013,
    )
    rng = np.random.default_rng(888)
    for i in range(102):
        a = i * 2.39996
        r = 0.054 * np.sqrt(i / 102)
        g.at(r * np.sin(a), 0.053 - 0.012 * (r / 0.054) ** 2, r * np.cos(a), ry=rng.uniform(0, 360))
        # Mix tightly rolled tips with broader folded leaves, tapered to a stem.
        length = rng.uniform(0.72, 1.18)
        curl = rng.uniform(-0.002, 0.002)
        broad = i % 3 != 1
        g.tube(
            [
                (-0.007 * length, 0, 0),
                (-0.002, 0.002, curl),
                (0.003, 0.001, 0.7 * curl),
                (0.008 * length, 0.0018, 0),
            ],
            [0.0002, 0.0011, 0.0009, 0.00012] if broad else [0.0003, 0.0016, 0.0013, 0.0002],
            "ffffff" if i % 4 else "b9a37e",
            "food",
            dye=True,
            sides=18 if fine else 10,
            n=8 if fine else None,
            flat=rng.uniform(1.45, 2.2) if broad else 0.65,
        )
    return g


def teapot(fine):
    g = ValleyGood("ilam_pot", fine)
    turn(
        g,
        [
            (0, 5),
            (41, 5),
            (43, 0),
            (49, 0),
            (51, 7),
            (78, 24),
            (83, 62),
            (70, 98),
            (46, 114),
            (46, 124),
            (0, 124),
        ],
        "ffffff",
        "glaze",
        dye=True,
    )
    turn(
        g,
        [
            (0, 124),
            (49, 124),
            (51, 129),
            (34, 140),
            (8, 142),
            (9, 146),
            (15, 150),
            (12, 158),
            (0, 158),
        ],
        "ffffff",
        "glaze",
        dye=True,
    )
    bead(g, 48, 126, 2, BRONZE)
    g.tube(
        [(-0.058, 0.101, 0), (-0.119, 0.113, 0), (-0.125, 0.069, 0), (-0.069, 0.033, 0)],
        [0.012, 0.008, 0.008, 0.011],
        "ffffff",
        "glaze",
        dye=True,
        n=38,
        sides=32 if fine else 18,
    )
    g.tube(
        [(0.061, 0.031, 0), (0.099, 0.060, 0), (0.120, 0.115, 0), (0.145, 0.136, 0)],
        [0.026, 0.020, 0.011, 0.014],
        "ffffff",
        "glaze",
        dye=True,
        n=32,
        sides=36 if fine else 20,
        caps=False,
    )
    g.at(0.145, 0.136, 0, rz=-51)
    bead(g, 14, 0, 2, IVORY, "glaze")
    g.at(0.140, 0.132, 0, rz=-51).ball(0.013, 0.002, 0.013, INK, "glaze")
    return g


def lokta_lamp(fine):
    g = ValleyGood("lokta_lamp", fine)
    # Accordion-pleated paper with a narrow vertical lap. Open ends, bound to cane hoops.
    profile = [(0.076 if j % 2 else 0.081, 0.017 + j * 0.007) for j in range(35)]
    g.lathe(
        profile,
        "ffffff",
        "paper",
        seg=144 if fine else 72,
        dye=True,
        both=True,
        wide=lambda a, y: 1 + 0.025 * np.sin(a * 8) * np.sin(12 * y),
    )
    for y in (0, 252):
        turn(
            g,
            [
                (0 if not y else 72, y),
                (85, y),
                (86, y + 9),
                (84, y + 20),
                (72, y + 20),
                (72, y + 8),
                (0, y + 8) if not y else (72, y),
            ],
            "75422e",
            "wood",
        )
    for a in np.arange(8) * np.pi / 4:
        x, z = 0.082 * np.sin(a), 0.082 * np.cos(a)
        g.tube([(x, 0.013, z), (x, 0.258, z)], 0.0021, "714027", "wood", sides=28 if fine else 14)
    return g


def journal(fine):
    g = ValleyGood("lokta_journal", fine)
    for j in range(6):
        g.at(0.001 + j * 0.00015, 0.004 + j * 0.004, 0).box(
            0.145, 0.004, 0.207, "eddec6" if j % 2 else "dfcfae", "paper", r=0.0007, seg=2
        )
    for y in (0, 0.028):
        g.at(0, y, 0).box(0.155, 0.004, 0.218, "ffffff", "paper", r=0.0015, seg=3, dye=True)
    g.at(-0.072, 0, 0).box(0.013, 0.032, 0.216, "752f21", "cloth", r=0.003, seg=3)
    for z in np.linspace(-0.085, 0.085, 6):
        g.at(0, 0, z)
        g.tube(
            [
                (-0.059, 0.029, 0),
                (-0.061, 0.0327, 0),
                (-0.077, 0.0327, 0),
                (-0.079, 0.028, 0),
                (-0.079, 0.001, 0),
                (-0.077, 0.0009, 0),
                (-0.061, 0.0009, 0),
            ],
            0.0009,
            IVORY,
            "jute",
            sides=24 if fine else 12,
        )
    # A small block-print flower on the front cover.
    for a in np.arange(12) * np.pi / 6:
        g.at(0.01 + 0.022 * np.sin(a), 0.0319, 0.022 * np.cos(a), ry=np.degrees(a)).ball(
            0.004, 0.00035, 0.014, IVORY, "paper", 32 if fine else 12, 14 if fine else 6
        )
    g.at(0.01, 0.0319, 0).ball(0.008, 0.0004, 0.008, "e3ac4e", "paper", 20, 8)
    return g


def gift_box(fine):
    g = ValleyGood("lokta_box", fine)
    g.box(0.202, 0.097, 0.155, "ffffff", "paper", seg=4, dye=True)
    g.at(0, 0.095, 0).box(0.209, 0.026, 0.162, "ffffff", "paper", seg=4, dye=True)
    g.at(0, 0.097, 0).box(0.210, 0.004, 0.163, IVORY, "paper", r=0.001, seg=2)
    for s in (-1, 1):
        g.at(s * 0.037, 0, 0).box(0.009, 0.123, 0.165, "dec391", "jute", seg=3)
    for i in range(9):
        a = i * np.pi / 4.5
        g.at(0.018 * np.sin(a), 0.121, 0.018 * np.cos(a), ry=np.degrees(a)).ball(
            0.005, 0.0004, 0.011, IVORY, "paper", 32 if fine else 14, 14 if fine else 6
        )
    return g


def lokta(fine):
    g = ValleyGood("lokta_roll", fine)
    # A loose spiral, so the coloured outside returns into a hollow roll.
    a, t = np.meshgrid(np.linspace(0, np.pi * 5.5, 321 if fine else 161), np.linspace(0, 1, 12))
    r = 0.026 + 0.009 * a / (np.pi * 5.5)
    sheet = np.stack([r * np.sin(a), t * (0.322 + 0.0015 * np.cos(a * 3)), r * np.cos(a)], 2)
    g.grid(sheet, "ffffff", "paper", both=True, dye=True)
    turn(g, [(34, 119), (36, 119), (36, 180), (34, 180)], IVORY, "paper")
    for y in (146, 149, 152):
        bead(g, 36, y, 1.3, "8c6340", "jute")
    return g


def plate(g):
    turn(
        g,
        [
            (0, 3),
            (76, 3),
            (78, 0),
            (82, 0),
            (84, 6),
            (112, 15),
            (119, 21),
            (117, 25),
            (109, 20),
            (84, 10),
            (0, 10),
        ],
        IVORY,
        "glaze",
    )
    bead(g, 114, 22, 1.6, JADE, "glaze")


def yomari(fine):
    g = ValleyGood("yomari", fine)
    plate(g)

    def dumpling(a, t):
        # Pinch a rice-flour shell to a pleated, curved tail above the round filled base.
        w = np.sin(np.pi * t) ** 0.56 * (0.041 - 0.023 * t)
        w *= 1 + 0.082 * np.cos(9 * a) * t
        return w * np.sin(a) + 0.027 * t**4, 0.108 * t, w * np.cos(a)

    for i in range(5):
        a = 2 * np.pi * i / 5
        g.at(0.060 * np.sin(a), 0.010, 0.060 * np.cos(a), ry=np.degrees(a)).form(
            dumpling, 88 if fine else 36, 52 if fine else 22, "f6eed7", "food", value=0.45
        )
    return g


def sel_roti(fine):
    g = ValleyGood("sel_roti", fine)
    plate(g)

    def toasted(p, n, uv):
        return rgb("d8903c") + fbm(p, 92)[:, None] * np.array([0.12, 0.19, 0.05])

    for j in range(3):
        a, b = np.meshgrid(
            np.linspace(0, 2 * np.pi, 193 if fine else 97),
            np.linspace(0, 2 * np.pi, 41 if fine else 19),
        )
        rr = 0.013 + 0.0013 * np.sin(13 * a + j) + 0.001 * np.cos(b * 5 + a * 7)
        # Bubbles caught in the fried crust, periodic at both joins.
        if fine:
            rr += 0.00043 * np.sin(53 * a + 9 * b) + 0.00027 * np.cos(31 * a - 12 * b)
        r = 0.078 + 0.004 * np.sin(5 * a + j) + rr * np.cos(b)
        y = 0.024 + j * 0.026 + rr * np.sin(b)
        g.at(0.002 * j, 0, 0).grid(
            np.stack([r * np.sin(a), y, r * np.cos(a)], 2),
            toasted,
            "food",
            wrap=True,
            wrap_rows=True,
            value=0.21,
        )
    return g


def dhau(fine):
    g = ValleyGood("juju_dhau", fine)
    turn(
        g,
        [
            (0, 0),
            (48, 0),
            (66, 18),
            (78, 62),
            (82, 65),
            (81, 73),
            (74, 75),
            (69, 63),
            (62, 27),
            (0, 14),
        ],
        CLAY,
        "food",
    )
    bead(g, 76, 54, 1.8, "8d452a", "food")
    if fine:
        bead(g, 76.8, 58, 0.9, IVORY, "food", 12)
    turn(
        g,
        [(0, 22), (59, 28), (71, 65), (68, 68), (61, 66), (46, 67), (0, 66)],
        "f3e3b1",
        "food",
        value=0.72,
        wide=lambda a, y: 1 + 0.008 * np.cos(a * 7),
    )
    if fine:
        # Air pockets in the skin of the curd. Keep the outer ring clear of the rim.
        rng = np.random.default_rng(655)
        for i in range(42):
            a = 2.39996 * i
            r = 0.046 * np.sqrt(i / 42)
            w = rng.uniform(0.0006, 0.0024)
            g.at(r * np.sin(a), 0.066 + r / 46, r * np.cos(a)).ball(
                w, w * 0.48, w, "f7eac5", "food", 16, 8, value=0.82
            )
            # The translucent skin receives light but should not shade a whole
            # wedge of curd when a tiny bubble covers one baked vertex.
            g.parts[-1]["thin"] = True
    return g


def main():
    library = {}
    objects = (
        ghaito,
        thimi,
        diyo,
        cup,
        karuwa,
        lota,
        karahi,
        caddy,
        leaves,
        teapot,
        lokta_lamp,
        journal,
        gift_box,
        lokta,
        yomari,
        sel_roti,
        dhau,
    )
    goods = [make(fine) for make in objects for fine in (False, True)]
    goods.extend((carton(), pouch()))
    for g in goods:
        name, surfaces = model(g)
        points = np.vstack([s[1] for s in surfaces])
        count = sum(len(s[-1]) for s in surfaces)
        print(name, count, np.round(points.min(0), 4), np.round(points.max(0), 4), flush=True)
        assert np.isfinite(points).all() and abs(points[:, 1].min()) < 0.001
        if name == "karahi":
            assert abs(points[:, 0].min() + points[:, 0].max()) < 0.0001
        if g.fine:
            regular = library[name.removesuffix("_fine")]
            assert count > sum(len(s[-1]) for s in regular)
            original = np.vstack([s[1] for s in regular])
            np.testing.assert_allclose(points.min(0), original.min(0), atol=0.002)
            np.testing.assert_allclose(points.max(0), original.max(0), atol=0.002)
        assert (10000 if g.fine else 2500) <= count <= (80000 if g.fine else 22000)
        library[name] = surfaces
    write(sys.argv[1], library)


if __name__ == "__main__":
    main()

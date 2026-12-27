"""The two painted riders of the north staircase, looking out along the trunks.

Dimensions here are centimetres above the top of the saddle, +z forward.
Keep the lower seat and weight-bearing parts common to both figures.
"""

import numpy as np
from shape import PAINT, Part

RED = "c6291c"
WINE = "801c21"
GOLD = "eaa73d"
LIGHT = "ffdb78"
JADE = "146454"
ONYX = "211c20"
WHITE = "fff4db"
ENAMEL = (PAINT, 0.46)


def warrior(d):
    return Rider(d, True).model()


def bearer(d):
    return Rider(d, False).model()


class Rider:
    def __init__(self, level, armed):
        self.near = level == 0
        self.armed = armed
        self.skin = "f1ba8a" if armed else "ffcf9b"
        self.p = Part(58)

    def model(self):
        self._seat()
        self._coat()
        self._head()
        if self.armed:
            self._sword()
            self._shield()
        else:
            self._vessel()
        out = Part(58)
        out.put(self.p, at=(0, 1.18, -0.274), size=0.01)
        return out

    def turn(self, profile, colour, at=(0, 0, 0), depth=1, n=24):
        self.p.lathe("lime", profile, n if self.near else 9, colour, ENAMEL, at, squash=(1, depth))

    def oval(self, at, radii, colour, n=10):
        x, y, z = radii
        a = np.linspace(-np.pi / 2, np.pi / 2, n // 2 + 1 if self.near else 4)
        self.p.lathe(
            "lime",
            np.stack([x * np.cos(a), y * np.sin(a)], 1),
            n if self.near else 6,
            colour,
            ENAMEL,
            at,
            squash=(1, z / x),
        )

    def cord(self, line, radii, colour, n=6):
        self.p.tube("lime", line, radii, n if self.near else 5, colour, ENAMEL)

    def _seat(self):
        # The foot sinks around the ridge of the saddlecloth. Its centre swallows
        # the raised lotus boss, with a wide, lip-edged pad above for both knees.
        if self.near:
            self.turn(
                [(0, -15), (21, -15), (24, -11), (29, -9), (33, -8), (34, -5), (30, -4)],
                WINE,
                depth=0.73,
                n=40,
            )
            self.turn([(31, -8.8), (34.5, -8), (34.6, -6.6), (33, -6.2)], GOLD, depth=0.73, n=40)
            self.turn(
                [(30, -6), (35, -5), (36, -3), (35, -1), (31, 0), (0, 0)], RED, depth=0.74, n=40
            )
            for y, radius in [(-4.5, 35.5), (-1, 35)]:
                self.turn(
                    [(radius - 1, y - 0.6), (radius + 0.5, y), (radius - 1, y + 0.6)],
                    LIGHT,
                    depth=0.74,
                    n=40,
                )
        else:
            self.turn([(0, -15), (21, -15), (35, -7), (35, -1), (0, 0)], WINE, depth=0.74)

        # One ankle is drawn over the other. Tuck the white shoes into opposite
        # knees, keeping the lower calf pressed flat against the cushion.
        for s in [-1, 1]:
            leggings = GOLD if self.armed else WINE
            self.oval((s * 16, 9, 2), (18.8, 10.5, 13.8), RED, 18)
            h = 11 - 4 * s
            self.cord(
                [
                    (s * 26, 9, 5),
                    (s * 28, 10, 11),
                    (s * 22, 10, 15),
                    (s * 12, h, 17),
                    (-s * 3, h, 18),
                    (-s * 12, h, 16),
                ],
                [7, 7, 7.7, 6.8, 5.8, 4.5],
                leggings,
                14,
            )
            self.oval((-s * 16, h + 1, 16.5), (9, 4.3, 5), WHITE if self.armed else RED, 14)
            if self.near:
                self.cord(
                    [(-s * 7, h, 17), (-s * 9, h, 17), (-s * 10, h, 16.9)],
                    [5.5, 5.8, 4.7],
                    WINE if self.armed else GOLD,
                    14,
                )
                self.cord(
                    [(-s * 13, h, 21), (-s * 19, h, 20.7), (-s * 23, h + 1, 18)],
                    [0.7, 0.7, 0.25],
                    GOLD,
                )
                for j in range(3):
                    self.cord(
                        [
                            (s * (13 + j * 3), h + 4, 14),
                            (s * (15 + j * 3), h + 5.5, 18),
                            (s * (17 + j * 3), h + 3, 21),
                            (s * (19 + j * 3), h, 19),
                        ],
                        [1, 0.85, 0.7, 0.25],
                        "f4bb58" if self.armed else RED,
                    )

    def _coat(self):
        # Gather the skirt in below the sash, then fan it out over the thighs.
        profile = [
            (0, 4),
            (24, 6),
            (27, 12),
            (24, 18),
            (18, 26),
            (15, 31),
            (16.5, 39),
            (19.5, 48),
            (19, 53),
            (16, 56),
            (7, 59),
            (0, 58),
        ]
        self.turn(profile, RED, (0, 0, -2), depth=0.72)
        self.turn(
            [(16.2, 27), (17.3, 28), (16.5, 33), (15.4, 34)],
            WINE if self.armed else JADE,
            (0, 0, -2),
            depth=0.75,
        )
        self.turn([(7, 54), (6.5, 59), (6, 65)], self.skin, (0, 0, -1))
        if not self.near:
            return
        for s in [-1, 1]:
            for j in range(3):
                x = 5 * j + 3
                self.cord(
                    [
                        (s * x, 11, 17 - 0.35 * j * j),
                        (s * x, 17, 16 - 0.5 * j * j),
                        (s * x * 0.86, 22, 13 - 0.6 * j * j),
                        (s * x * 0.55, 28, 9 - 0.65 * j * j),
                    ],
                    [1, 1.6, 1.1, 0.25],
                    "d43a26",
                    8,
                )
            # A standing gilt border follows the shoulder and folds over the chest.
            self.cord(
                [
                    (s * 7, 57, 4),
                    (s * 7, 55, 8),
                    (s * 5, 52, 11),
                    (s * 2, 48, 12),
                    (-s * 5, 41, 9),
                    (-s * 10, 32, 6),
                ],
                [0.85, 1.2, 1.35, 1.2, 1, 0.8],
                GOLD,
                8,
            )
        for y, r in [(27.7, 17.3), (33, 16.7)]:
            self.turn(
                [(r - 0.7, y - 0.75), (r + 0.3, y), (r - 0.6, y + 0.7)], LIGHT, (0, 0, -2), 0.75
            )
        self.oval((0, 30.5, 10.6), (4.1, 2.9, 1.6), GOLD, 14)
        self.oval((0, 30.5, 11.7), (2.3, 1.9, 0.8), JADE)
        if not self.armed:
            # Two strands of glass and gilt beads; the central pendant rests on the bodice.
            for drop, tint in [(18, JADE), (12, GOLD)]:
                t = np.linspace(-1, 1, 21)
                # Follow the same elliptical cross-sections as the coat. The first
                # and last beads sink into the shoulder seams.
                x, y = 11 * t, 57 - drop * (1 - t * t)
                radius, height = np.array(profile[:-1]).T
                r = np.interp(y, height, radius)
                z = 0.72 * np.sqrt(r * r - x * x) - 2 + 0.56 * (1 - t * t)
                necklace = np.stack([x, y, z], 1)
                self.cord(necklace, 0.77, tint)
                for pt in necklace:
                    self.oval(pt, (1.05, 1.05, 1.05), tint, 8)
            self.oval((0, 38, 10.45), (2.6, 3.7, 1), GOLD, 12)
            self.oval((0, 38, 11.25), (1.45, 2, 0.6), RED)

    def _sleeve(self, shoulder, elbow, wrist):
        a, b, c = np.array([shoulder, elbow, wrist], float)
        self.oval(a, (8.5, 8, 8.6), RED, 14)
        self.oval(b, (7, 7, 7), RED, 12)
        self.cord([a, 0.6 * a + 0.4 * b, b], [8.4, 8.2, 6.7], RED, 14)
        along = lambda t: b + (c - b) * t
        self.cord([b, along(0.25), along(0.66), along(0.95), c], [6.8, 7.2, 6.4, 6.2, 3.2], RED, 14)
        self.cord([along(0.77), along(0.85), along(0.95), c], [6.4, 6.85, 6.75, 4.4], GOLD, 14)
        if self.near:
            self.cord([along(0.832), along(0.858)], [6.94, 6.94], WINE, 14)
            for j in range(3):
                t = 0.18 + j * 0.14
                self.cord(
                    [along(t - 0.07), along(t), along(t + 0.1)],
                    [6.7 - j * 0.2, 7.65 - j * 0.22, 6.8 - j * 0.2],
                    "d83821",
                    14,
                )

    def _head(self):
        # The cheeks round out below the eyes. Form the bridge, nostrils, chin
        # and brow together, then lay the painted eyes and lips on that surface.
        y0 = [60, 61, 62, 64, 67, 70, 74, 77, 81, 84, 86]
        w = [0, 4, 5.5, 7.2, 8.8, 9.6, 9.8, 9.7, 8.7, 6.5, 0]
        front = [8, 10, 11, 11.35, 11.65, 11.9, 11.65, 11.85, 11, 8, 2]

        def relief(x, y):
            def bump(a, b, r, h):
                return np.exp(-(((abs(x) - a) / r) ** 2 + ((y - b) / h) ** 2))

            return (
                1.9 * bump(0, 71, 1.25, 4.4)
                + 1.9 * bump(0, 68.7, 1.4, 1.55)
                + 0.97 * bump(1.46, 68.35, 0.9, 0.89)
                + 0.72 * bump(5, 69, 3, 2)
                - 0.59 * bump(4.1, 72.5, 2.9, 1.2)
                + 0.48 * bump(4, 75, 3, 1.2)
                + 0.53 * bump(0, 65.3, 3.6, 1.7)
            )

        a = np.linspace(-np.pi, np.pi, 65 if self.near else 13)[None, :]
        y = np.linspace(60, 86, 43 if self.near else 10)[:, None]
        x = np.sin(a) * np.interp(y, y0, w)
        z = np.cos(a) * np.interp(y, y0, front)
        z += np.maximum(np.cos(a), 0) ** 2 * relief(x, y)
        # Move the underside of the jaw towards the chin, tapering into the neck.
        z += np.clip((65 - y) / 5, 0, 1) * 8 * (1 - np.cos(a))
        pts = np.stack([x, np.broadcast_to(y, x.shape), z], -1)
        self.p.grid("lime", pts, pts[..., :2] * 0.01, self.skin, ENAMEL)
        self.oval((0, 74, -3), (10.7, 12.7, 9.8), ONYX, 22)
        for s in [-1, 1]:
            self.oval((s * 9.7, 70, 1), (1.9, 4.5, 2.2), self.skin, 12)
            self.cord(
                [
                    (s * 8, 77, -4),
                    (s * 9, 71, -6),
                    (s * 9, 64, -7),
                    (s * 10, 57, -6),
                    (s * 12, 52, -5),
                ],
                [3.5, 3.6, 3.7, 3.2, 0],
                ONYX,
                10,
            )
            if self.near:
                self.oval((s * 10.3, 66.4, 2.4), (1.5, 1.75, 1.25), GOLD)
                self.oval((s * 10.3, 66.4, 3.5), (0.73, 0.85, 0.38), JADE)
                if not self.armed:
                    self.oval((s * 10.3, 63.5, 2.2), (1.1, 2, 1.2), LIGHT)
                self._eye(s, relief)
            else:
                self.oval((s * 4, 72.6, 10.9), (2.25, 0.75, 0.5), ONYX)
        if self.near:
            for s in [-1, 1]:
                self.oval((s * 1.32, 68.1, 13.32), (0.46, 0.23, 0.34), "80432b", 8)
                self.cord(
                    [
                        (0, 65.35, 12),
                        (s * 0.8, 65.55, 12.1),
                        (s * 1.8, 65.35, 11.9),
                        (s * 3.4, 65.65, 10.8),
                    ],
                    [0.4, 0.51, 0.4, 0.04],
                    "b03530",
                    8,
                )
                if self.armed:
                    self.cord(
                        [
                            (0, 66.85, 12.05),
                            (s * 1.6, 67, 12.18),
                            (s * 3, 66.75, 11.5),
                            (s * 4.9, 65.95, 9.95),
                            (s * 6, 66.35, 8.7),
                            (s * 6, 67.5, 8.85),
                        ],
                        [0.4, 0.8, 0.78, 0.53, 0.4, 0.04],
                        ONYX,
                        8,
                    )
            self.oval((0, 64.78, 11.64), (2.3, 0.59, 0.72), "d95449", 14)
            self.oval((0, 77, 12.03), (0.7, 1.14, 0.28), RED)
        if self.armed:
            self.turn(
                [
                    (0, 79),
                    (12, 79),
                    (13, 81),
                    (12, 84),
                    (10, 85),
                    (8.5, 94),
                    (7, 97),
                    (3, 99),
                    (0, 99),
                ],
                WINE,
                (0, 0, -0.6),
                1.1,
            )
            self.turn([(12, 79), (13.5, 79.6), (13.6, 80.7), (12.7, 81)], GOLD, (0, 0, -0.6), 1.1)
            self.turn([(3, 98), (3.1, 100), (2.5, 103), (0, 106)], WHITE)
            # An ivory plume goes through the gold fitting at the side of the cap.
            self.cord(
                [
                    (-10, 83, 4),
                    (-12, 87, 4),
                    (-14, 92, 2),
                    (-15, 96, -2),
                    (-15, 98, -6),
                    (-14, 98, -10),
                ],
                [0.8, 1.6, 2.4, 2.2, 1.3, 0],
                WHITE,
                10,
            )
            self.oval((-10.7, 84.3, 4), (2.2, 2.8, 2.2), GOLD)
            if self.near:
                self.oval((-11.2, 84.6, 5.7), (1.1, 1.5, 0.9), JADE)
                for y, r in [(83, 12.5), (85, 10.4), (95, 8.5), (98, 6)]:
                    self.turn(
                        [(r - 0.85, y - 0.78), (r, y), (r - 0.67, y + 0.84)],
                        GOLD,
                        (0, 0, -0.6),
                        1.1,
                    )
                for a in np.linspace(0, 2 * np.pi, 18, endpoint=False):
                    self.oval(
                        (9.2 * np.sin(a), 90, 10.1 * np.cos(a) - 0.6), (0.84, 1.9, 0.84), GOLD, 8
                    )
        else:
            self.oval((0, 81, -1.2), (10.6, 7.3, 12.4), ONYX, 22)
            self.oval((0, 89, -3.2), (6.35, 6.4, 7.1), ONYX, 18)
            self.turn([(10.6, 79.5), (11, 80.5), (10.6, 82)], GOLD, (0, 0, -1), 1.2)
            if self.near:
                self.turn([(5.4, 86), (6.7, 87), (6, 88)], GOLD, (0, 0, -3), 1.09)
                self.oval((0, 80.6, 12.2), (1.9, 2.5, 0.9), GOLD)
                self.oval((0, 80.6, 13.1), (0.96, 1.3, 0.46), RED)

    def _eye(self, s, relief):
        def on_face(x, y):
            cosine = np.sqrt(1 - (x / 9.72) ** 2)
            return cosine * 11.79 + cosine**2 * relief(x, y)

        t = np.linspace(-1, 1, 15)
        x = s * (4.14 + 2.69 * t)
        mid = 72.5 + 0.43 * t
        low = mid - 0.76 * (1 - t * t)
        high = mid + 1.04 * (1 - t * t)
        y = np.linspace(low, high, 5)
        z = on_face(x, y) + 0.26 + 0.21 * (1 - t * t)
        pts = np.stack([np.broadcast_to(x, y.shape), y, z], -1)
        self.p.grid("lime", pts, pts[..., :2] * 0.01, WHITE, ENAMEL, flip=s < 0)
        for i, r in [(0, 0.14), (-1, 0.245)]:
            self.cord(pts[i], r * (1 - 0.65 * t * t), ONYX)
        for radius, tone, lift in [(0.94, ONYX, 0.54), (0.56, "190f12", 0.63), (0.22, WHITE, 0.73)]:
            u = np.linspace(0, np.pi * 2, 17)
            q = np.array([0, radius])[:, None]
            x = 4.05 * s + q * np.cos(u) - 0.22 * (tone == WHITE)
            y = 72.55 + q * np.sin(u) + 0.29 * (tone == WHITE)
            pts = np.stack([x, y, on_face(x, y) + lift], -1)
            self.p.grid("lime", pts, pts[..., :2] * 0.01, tone, ENAMEL, flip=True)
        x = s * (4.18 + 3.3 * t)
        y = 75.04 + 1.38 * (1 - t * t) + 0.4 * t
        self.cord(
            np.stack([x, y, on_face(x, y) + 0.21], 1), 0.43 * (1 - 0.48 * t * t - 0.48 * t), ONYX
        )

    def _sword(self):
        self._sleeve((-17, 49, -2), (-32, 38, 6), (-35, 60, 17))
        self.oval((-35, 64, 18), (4.3, 5.6, 4.6), self.skin, 14)
        self.turn(
            [(0, 53), (2.6, 54), (2.6, 56), (1.46, 57), (1.46, 69), (2.8, 70), (3.2, 72), (0, 73)],
            GOLD,
            (-35, 0, 19),
            n=14,
        )
        self.oval((-35, 70.8, 19), (8.2, 1.3, 3.5), GOLD, 14)
        if self.near:
            for i in range(4):
                h = 61.2 + i * 2
                self.cord(
                    [(-38, h, 18), (-38.5, h, 21), (-37, h, 22.6), (-34.4, h, 23), (-33, h, 21.8)],
                    [1.1, 1.15, 1.03, 1, 0.65],
                    self.skin,
                    8,
                )
            self.cord(
                [(-31.8, 65, 18), (-31.6, 67.5, 20), (-33, 67.7, 22), (-34.6, 66, 23)],
                [1.9, 1.6, 1.45, 0.8],
                self.skin,
                8,
            )

        # A convex cutting edge and a raised longitudinal ridge on both faces.
        y = np.linspace(71, 132, 19 if self.near else 7)[:, None]
        t = (y - 71) / 61
        centre = -35 - 6 * t - 10 * t**4
        width = (2.3 + 1.5 * t * t) * np.minimum(1, (1 - t) * 4.5)
        x = centre + width * np.array([0, 1, 0, -1, 0])
        z = 19 + 4 * t + width * np.array([0.34, 0, -0.34, 0, 0.34])
        blade = np.stack([x, np.broadcast_to(y, x.shape), z], -1)
        for i, colour in enumerate(["d8e5ec", "93a5bc", "66768c", "9cabb8"]):
            pts = blade[:, i : i + 2]
            self.p.grid("lime", pts, pts[..., :2] * 0.01, colour, (PAINT, 0.27))

    def _shield(self):
        self._sleeve((17, 49, -2), (26, 30, 5), (26, 43, 16))
        self.oval((26, 46, 18), (4.7, 5.8, 4.7), self.skin, 12)
        # The handle, concave inner face, rounded lip and four brass bosses.
        self.cord([(26, 39, 26), (26, 41, 19), (26, 51, 19), (26, 53, 26)], 1.4, GOLD)
        self.p.turn = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]])
        self.p.shift = np.array([26, 46, 20])
        self.turn(
            [
                (0, 5.8),
                (7, 5),
                (13, 3.6),
                (17.6, 0),
                (18.2, 0.5),
                (17, 2.7),
                (12, 5.8),
                (7, 7.5),
                (0, 8.2),
            ],
            ONYX,
            n=36,
        )
        self.turn([(17.2, -0.3), (18.7, 0), (18.55, 1.9), (17, 2.8)], GOLD, n=36)
        if self.near:
            self.turn([(14, 4), (14, 4.9), (13, 5.55), (12.8, 5)], LIGHT, n=36)
            for s in [-1, 1]:
                for r in [-1, 1]:
                    self.oval((s * 5.5, 7, r * 5.5), (2.5, 2.4, 2.5), GOLD, 12)
            for a in np.linspace(0, 2 * np.pi, 24, endpoint=False):
                self.oval((15.7 * np.cos(a), 3.5, 15.7 * np.sin(a)), (0.7, 0.85, 0.7), GOLD, 8)
        self.p.turn = np.eye(3)
        self.p.shift = np.zeros(3)

    def _vessel(self):
        # Hands curl under the belly of the vase, thumbs steady its shoulders.
        at = (0, 0, 24)
        self.turn(
            [
                (0, 32),
                (7, 32),
                (7.6, 33.5),
                (5.6, 35),
                (9, 37),
                (11, 40),
                (11.2, 44),
                (10, 47),
                (6, 50),
                (4, 51),
                (4, 54),
                (6, 55),
                (6, 56.5),
                (0, 56.5),
            ],
            GOLD,
            at,
            n=32,
        )
        self.turn([(3, 56), (2, 59), (3, 61), (1.4, 63), (0, 66)], LIGHT, at, n=16)
        if self.near:
            for y, r, c in [(34, 7.6, WINE), (42, 11.36, RED), (46, 10.9, LIGHT), (53, 4.4, RED)]:
                self.turn(
                    [
                        (r - 0.4, y - 0.66),
                        (r + 0.2, y - 0.4),
                        (r + 0.2, y + 0.4),
                        (r - 0.4, y + 0.66),
                    ],
                    c,
                    at,
                )
            for a in np.linspace(0, np.pi * 2, 18, endpoint=False):
                self.oval((11 * np.sin(a), 44, 24 + 11 * np.cos(a)), (0.62, 1.2, 0.62), LIGHT, 8)
        for s in [-1, 1]:
            self._sleeve((s * 16, 49, -2), (s * 23, 30, 7), (s * 14, 36, 21))
            self.oval((s * 11, 38, 24), (4.8, 5.4, 5.3), self.skin, 12)
            if self.near:
                for i in range(4):
                    h = 35.4 + i * 1.9
                    self.cord(
                        [
                            (s * 12, h, 26),
                            (s * (10 + i * 0.33), h, 29),
                            (s * (7 + i * 0.45), h, 30 + i),
                            (s * (4 + i * 0.35), h + 0.55, 31 + i),
                            (s * (3 + i * 0.35), h + 0.85, 30 + i),
                        ],
                        [1.25, 1.18, 1.06, 0.96, 0.55],
                        self.skin,
                        8,
                    )
                self.cord(
                    [(s * 13, 39, 24), (s * 12.5, 43, 24), (s * 11.5, 45, 25), (s * 10, 46, 26)],
                    [1.8, 1.54, 1.35, 0.6],
                    self.skin,
                    8,
                )

"""The painted, kneeling guardians on Boudha's first terrace. Metres, facing +z.

The plaster is continuous through the folded legs and cheeks. Fit the painted relief
to that surface before cutting either level of detail, so the two share a silhouette.
"""

import numpy as np
from scipy.interpolate import CubicSpline
from shape import PAINT, STONE, Part, hex_

PLASTER = "e9e4d8"
IVORY = "fff1d3"
INK = "251919"
RUST = "84291c"
RED = "bc3022"
GOLD = "e8ab46"
LIGHT = "ffdb82"
TEAL = "158681"
BLUE = "204660"
ENAMEL = (PAINT, 0.52)
CHALK = (PAINT, 0.83)


class Elephant:
    def __init__(self, level):
        self.close = level == 0
        self.m = Part(66)

    def model(self):
        self._plinth()
        self._body()
        self._trunk()
        self._cloth()
        self._headdress()
        for side in (-1, 1):
            self._ear(side)
            self._tusk(side)
            if self.close:
                self._eye(side)
                self._toes(side)
                self._anklet(side)
        if self.close:
            self._tail()
        return self.m

    def _plinth(self):
        # A rebated red course under the chamfered stone cap. The tread sits on the tiles.
        profile = [
            (0, 0, "a6674c"),
            (0, 0.024, "bc7953"),
            (-0.011, 0.034, "9e472d"),
            (-0.011, 0.055, RUST),
            (0, 0.063, "dab698"),
            (0, 0.083, "e6c8a7"),
            (-0.012, 0.094, "efdbc3"),
        ]
        x, back, front = 0.547, -1.086, 1.176
        path = [(-x, back), (-x, front), (x, front), (x, back)]
        self.m.course("lime", path, profile if self.close else profile[::3], k=(STONE, 0.3))
        x -= 0.012
        back += 0.012
        front -= 0.012
        # Sample the cap under the knees and trunk as well as at the four corners so
        # the shared occlusion bake picks up contact shadows in diffuse light.
        n = 24 if self.close else 2
        u, v = np.meshgrid(np.linspace(-x, x, n + 1), np.linspace(front, back, 2 * n + 1))
        top = np.stack([u, 0.094 + 0 * u, v], -1)
        self.m.grid("lime", top, np.stack([u, v], -1), "e0c9b0", (STONE, 0.3))

    @staticmethod
    def _field(p):
        from build import egg, limb, near

        s = p.copy()
        s[..., 0] = abs(s[..., 0])
        flank = near(
            egg(p, (0, 0.627, -0.25), (0.433, 0.436, 0.718)),
            egg(p, (0, 0.74, 0.183), (0.355, 0.372, 0.382)),
            egg(s, (0.23, 0.587, 0.195), (0.196, 0.29, 0.215)),
            s=0.104,
        )
        # Weight on the knees, broad soles out ahead, rear feet tucked under the haunches.
        leg = near(
            limb(s, (0.247, 0.565, 0.22), (0.281, 0.217, 0.37), 0.164, 0.149),
            limb(s, (0.281, 0.22, 0.37), (0.299, 0.211, 0.756), 0.139, 0.111),
            egg(s, (0.30, 0.215, 0.823), (0.147, 0.14, 0.145)),
            s=0.055,
        )
        hip = near(
            egg(s, (0.225, 0.467, -0.58), (0.235, 0.322, 0.29)),
            limb(s, (0.273, 0.435, -0.54), (0.33, 0.239, -0.241), 0.176, 0.144),
            limb(s, (0.329, 0.203, -0.292), (0.298, 0.192, -0.738), 0.126, 0.106),
            egg(s, (0.29, 0.19, -0.796), (0.142, 0.118, 0.143)),
            s=0.037,
        )
        head = near(
            egg(p, (0, 1.004, 0.525), (0.297, 0.30, 0.305)),
            egg(s, (0.116, 1.188, 0.512), (0.16, 0.158, 0.192)),
            egg(s, (0.149, 0.92, 0.59), (0.139, 0.167, 0.19)),
            egg(p, (0, 0.814, 0.56), (0.199, 0.148, 0.234)),
            egg(s, (0.151, 0.828, 0.73), (0.087, 0.108, 0.127)),
            egg(p, (0, 0.966, 0.738), (0.144, 0.205, 0.153)),
            s=0.054,
        )
        # Low brow and a shallow recess for the painted lids, swept back towards the ears.
        brow = limb(s, (0.162, 1.059, 0.746), (0.24, 1.065, 0.667), 0.043, 0.04)
        face = near(head, brow, s=0.045)
        socket = egg(s, (0.212, 0.994, 0.763), (0.074, 0.054, 0.048))
        face = -near(-face, socket, s=0.034)
        skin = near(near(flank, leg, hip, s=0.08), face, s=0.085)
        return np.maximum(skin, 0.088 - p[..., 1])

    def _body(self):
        # Evaluate the fine grid in slices to keep the many distance fields out of memory.
        def field(p):
            if p.ndim < 4:
                return self._field(p)
            return np.concatenate([self._field(row) for row in np.array_split(p, 16)])

        def paint(p):
            shade = np.clip((p[:, 1:2] - 0.1) * 2, 0, 1)
            return np.array(hex_(PLASTER)) * (0.91 + 0.09 * shade)

        import bpy  # noqa: F401 - initialise bmesh before extracting the plaster

        self.m.solid(
            "lime",
            field,
            (-0.53, 0.04, -1.03),
            (0.53, 1.39, 1.03),
            0.010 if self.close else 0.021,
            9300 if self.close else 1150,
            paint,
            CHALK,
        )

    def _surface(self, start, direction, reach=0.65):
        """From inside the plaster, find the seat for an inset or a band."""
        low = np.zeros(start.shape[:-1] + (1,))
        high = low + reach
        for _ in range(14):
            mid = (low + high) / 2
            inside = self._field(start + direction * mid)[..., None] <= 0
            low, high = np.where(inside, mid, low), np.where(inside, high, mid)
        return start + direction * high

    def _sheet(self, p, outward, colour, finish=ENAMEL):
        # Both triangles count, even when the first edge collapses at the centre of a disc.
        across = np.diff(p[:-1] + p[1:], axis=1)
        rise = np.diff(p[:, :-1] + p[:, 1:], axis=0)
        reverse = np.sum(np.cross(across, rise) * outward) < 0
        uv = np.stack((p[..., 0] - 0.72 * p[..., 2], p[..., 1] + 0.24 * p[..., 2]), -1)
        self.m.grid("lime", p, uv, colour, finish, flip=reverse)

    def _line(self, p, radius, colour, sides=6):
        self.m.tube("lime", p, radius, sides, colour, ENAMEL)

    def _bead(self, centre, r, c):
        self.m.lathe(
            "lime",
            [(0, -r), (0.88 * r, -0.53 * r), (r, 0), (0.88 * r, 0.53 * r), (0, r)],
            8,
            c,
            ENAMEL,
            centre,
        )

    def _rosette(self, centre, normal, r, petals=8, backing=None):
        """A gilt rim and pointed petals around a cabochon, laid in the local tangent plane."""
        along = np.cross((0, 1, 0), normal)
        along /= np.linalg.norm(along)
        up = np.cross(normal, along)
        a = np.linspace(0, 2 * np.pi, petals * 6 + 1)[:, None]
        spoke = np.cos(a) * along + np.sin(a) * up
        ring = lambda size, depth: centre + r * (size * spoke + depth * normal)
        if backing is not None:
            self._sheet(np.array([ring(1, -0.42), ring(0.82, -backing)]), spoke[:-1], RUST)
        point = np.cos(a * petals)
        rim = ring(0.965, 0.075)
        petal = ring(0.65 + 0.175 * point, 0.14)
        bud = ring(0.29, 0.225)
        for inner, outer, colour in [
            (rim, ring(1, -0.42), RUST),
            (ring(0.865, 0.09), rim, GOLD),
            (petal, ring(0.865, 0.09), BLUE),
            (bud, petal, LIGHT),
            (ring(0.22, 0.26), bud, RUST),
            (ring(0, 0.34), ring(0.22, 0.26), TEAL),
        ]:
            self._sheet(np.array([inner, outer]), normal, colour)
        self._line(ring(0.3, 0.232), 0.028 * r, GOLD, 5)

    @staticmethod
    def _sweep(line, steps, sides):
        """Rings normal to a curved centre line, including the frame of the open end."""
        curve = CubicSpline(np.linspace(0, 1, len(line)), line)
        t = np.linspace(0, 1, steps + 1)
        c = curve(t)
        d = curve(t, 1)[:, :3]
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        v = np.cross(d, (1, 0, 0))
        v /= np.linalg.norm(v, axis=1, keepdims=True)
        u = np.cross(v, d)
        a = np.linspace(0, 2 * np.pi, sides + 1)[None, :, None]
        spoke = np.cos(a) * u[:, None] + np.sin(a) * v[:, None]
        return c[:, :3], c[:, 3:], spoke, (u[-1], v[-1], d[-1])

    def _trunk(self):
        line = [
            (0, 1.076, 0.735, 0.118),
            (0, 0.945, 0.814, 0.133),
            (0, 0.803, 0.875, 0.115),
            (0, 0.67, 0.932, 0.099),
            (-0.007, 0.534, 0.97, 0.086),
            (-0.021, 0.395, 0.987, 0.074),
            (-0.034, 0.258, 1.006, 0.067),
            (-0.027, 0.167, 1.065, 0.059),
            (0.056, 0.151, 1.106, 0.052),
            (0.127, 0.208, 1.115, 0.048),
            (0.147, 0.288, 1.108, 0.051),
        ]
        c, r, spoke, (u, v, d) = self._sweep(
            line, 110 if self.close else 16, 22 if self.close else 8
        )
        tone = np.broadcast_to(hex_(PLASTER), (len(c), 1, 3)).copy()
        if self.close:
            # The ridges soften at each end. Vary their spacing down the taper.
            t = np.linspace(0, 1, len(c))[:, None]
            crease = (0.5 + 0.5 * np.cos(2 * np.pi * (19 * t + 4 * t * t))) ** 3
            crease *= np.clip((t - 0.15) * 12, 0, 1) * np.clip((0.93 - t) * 20, 0, 1)
            r -= 0.0038 * crease
            tone *= (1 - 0.092 * crease)[:, None]
        rings = c[:, None] + r[:, None] * spoke
        end = c[-1]
        self._sheet(rings, spoke[:-1, :-1], tone, CHALK)
        if not self.close:
            self._sheet(np.array([rings[-1], end + spoke[-1] * 0]), d, RUST)
            return
        # Raised, pink-edged tip with two recessed nostrils.
        lip = end + spoke[-1] * 0.047 + d * 0.009
        self._sheet(np.array([rings[-1], lip]), d, PLASTER)
        self._sheet(np.array([lip, end + 0.013 * d + 0 * lip]), d, "ce8169")
        for sign in (-1, 1):
            a = np.linspace(0, 2 * np.pi, 15)[:, None]
            oval = np.cos(a) * u * 0.010 + np.sin(a) * v * 0.019
            p = end + 0.019 * sign * u
            self._sheet(np.array([p + 1.25 * oval + 0.010 * d, p + oval + 0.016 * d]), d, "e8a48c")
            self._sheet(np.array([p + oval + 0.016 * d, p + oval * 0 + 0.014 * d]), d, "522a29")

    def _tusk(self, s):
        line = [
            (0.134 * s, 0.845, 0.739, 0.053),
            (0.151 * s, 0.781, 0.848, 0.047),
            (0.185 * s, 0.741, 0.971, 0.036),
            (0.228 * s, 0.745, 1.085, 0.023),
            (0.272 * s, 0.796, 1.161, 0),
        ]
        c, r, spoke, _ = self._sweep(line, 16 if self.close else 5, 14 if self.close else 7)
        self._sheet(c[:, None] + r[:, None] * spoke, spoke[:-1, :-1], IVORY)
        if self.close:
            for start, stop, col in [(3, 4, GOLD), (4, 6, RED), (6, 7, GOLD)]:
                idx = np.array([start, start, stop, stop])
                w = r[idx] + np.array([-0.001, 0.006, 0.006, -0.001])[:, None]
                band = c[idx, None] + w[:, None] * spoke[idx]
                self._sheet(band, spoke[start, :-1], col)

    def _tail(self):
        path = [
            [0, 0.817, -0.825, 0.032],
            [0.013, 0.71, -0.96, 0.026],
            [0.037, 0.537, -0.973, 0.022],
            [0.05, 0.339, -0.903, 0.021],
            [0.103, 0.18, -0.886, 0.02],
            [0.195, 0.136, -0.959, 0.041],
            [0.33, 0.114, -0.967, 0],
        ]
        c, r, spoke, _ = self._sweep(path, 22, 9)
        tint = np.array([hex_(PLASTER if j < 17 else "a97554") for j in range(len(c))])
        self._sheet(c[:, None] + r[:, None] * spoke, spoke[:-1, :-1], tint[:, None], CHALK)

    def _ear(self, s):
        # A folded fan. The attachment disappears into the temple, the scalloped free
        # edge rolls towards the viewer and back into a thicker lip.
        outline = np.array(
            [
                (0.202, 1.128, 0.534),
                (0.319, 1.224, 0.467),
                (0.415, 1.19, 0.36),
                (0.464, 1.103, 0.286),
                (0.472, 1.022, 0.253),
                (0.458, 0.965, 0.249),
                (0.45, 0.9, 0.247),
                (0.414, 0.857, 0.268),
                (0.39, 0.79, 0.32),
                (0.342, 0.742, 0.417),
                (0.301, 0.785, 0.493),
                (0.275, 0.88, 0.514),
                (0.238, 0.98, 0.565),
                (0.202, 1.128, 0.534),
            ]
        )
        n = 52 if self.close else 15
        t = np.linspace(0, 1, n + 1)
        rim = CubicSpline(np.linspace(0, 1, len(outline)), outline, bc_type="periodic")(t)
        centre = np.array([0.301, 0.974, 0.441])
        normal = np.array([0.8, 0, 0.6])

        def ring(r, offset):
            p = centre + (rim - centre) * r + normal * offset
            pleat = np.sin(t * 15 * np.pi) * np.sin(t * np.pi) ** 2
            p += normal * (0.009 * pleat * r * (1 - r**6))[:, None]
            return p * (s, 1, 1)

        front = [
            (0, -0.015, "bc7160"),
            (0.38, -0.007, "e2a391"),
            (0.72, 0.014, "ebbfab"),
            (0.86, 0.031, PLASTER),
            (0.92, 0.04, PLASTER),
            (0.955, 0.042, RUST),
            (0.99, 0.036, RED),
            (1, 0.022, RED),
        ]
        back = [
            (1, 0.022, RED),
            (1, 0, PLASTER),
            (0.89, -0.014, PLASTER),
            (0.5, -0.044, PLASTER),
            (0, -0.054, PLASTER),
        ]
        if not self.close:
            front = [front[i] for i in (0, 3, 7)]
            back = [back[i] for i in (0, 2, 4)]
        for rows, sign in [(front, 1), (back, -1)]:
            p = np.array([ring(r, h) for r, h, _ in rows])
            colour = np.array([hex_(col) for _, _, col in rows])
            self._sheet(p, normal * (s, 1, 1) * sign, colour[:, None], CHALK)
        if self.close:
            self._line(ring(0.918, 0.041), 0.0045, GOLD, 5)
            for j in [7, 12, 17, 22, 27, 32]:
                self._line(
                    [
                        ring(0.21, -0.009)[j],
                        ring(0.42, -0.003)[j],
                        ring(0.6, 0.011)[j],
                        ring(0.77, 0.021)[j],
                    ],
                    [0, 0.006, 0.006, 0],
                    "edc4ad",
                    5,
                )

    def _eye(self, s):
        # Paint the eye on a low lens fitted into the socket, with a heavy swept
        # upper lid. The pupil is inset in the almond instead of a ball on the cheek.
        normal = np.array([0.64 * s, 0, 0.768])
        right = np.array([0.768 * s, 0, -0.64])
        up = np.array([0.0, 1.0, 0.0])
        origin = np.array([0.21 * s, 0.997, 0.749]) - 0.13 * normal

        def relief(x, y, depth):
            base = origin + x[..., None] * right + (y + 0.135 * x)[..., None] * up
            return self._surface(base, normal, 0.24) + normal * depth

        a = np.linspace(0, 2 * np.pi, 33)

        def lid(r, h):
            x = 0.051 * np.cos(a)
            y = 0.023 * np.sin(a) * (0.7 + 0.3 * np.sin(a) ** 2)
            return relief(x * r, y * r, h)

        rim = [
            lid(r, h)
            for r, h in [
                (1.42, -0.002),
                (1.23, 0.009),
                (1.10, 0.012),
                (0.97, 0.013),
                (0.85, 0.014),
                (0.58, 0.018),
                (0, 0.020),
            ]
        ]
        for i, col in enumerate([PLASTER, "c08e72", INK, INK, IVORY, IVORY]):
            self._sheet(np.array(rim[i : i + 2]), normal, col)

        def iris(r, h):
            return relief(0.005 + r * np.cos(a), -0.001 + r * np.sin(a), h)

        for r, h, inner, colour in [
            (0.019, 0.017, 0.014, INK),
            (0.014, 0.021, 0.01, "7c3b1d"),
            (0.01, 0.025, 0, "1c1213"),
        ]:
            self._sheet(np.array([iris(r, h), iris(inner, h + 0.004)]), normal, colour)
        self._line(rim[3][:17], 0.0038, INK)
        self._bead(iris(0.008, 0.028)[11], 0.0032, IVORY)
        t = np.linspace(0, 1, 16)
        self._line(
            relief(0.12 * t - 0.055, 0.035 + 0.011 * np.sin(t * np.pi), 0.004),
            0.006 * np.sin(t * np.pi),
            "654031",
        )
        for j in range(2):
            self._line(
                relief(0.081 * t - 0.026, -0.024 - 0.012 * j - 0.008 * np.sin(t * np.pi), 0.002),
                0.003 * np.sin(t * np.pi),
                "c2987c",
                5,
            )

    def _anklet(self, s):
        # Wrap a painted cuff around the taper behind the forefoot, down to the plinth.
        a = np.linspace(-2.55, 2.55, 33)
        way = np.stack([np.sin(a), np.cos(a), 0 * a], -1)

        def arc(z, h):
            start = np.array([0.295 * s, 0.214, z])
            return self._surface(start, way, 0.21) + h * way

        rows = [
            arc(z, h)
            for z, h in [
                (0.604, -0.005),
                (0.608, 0.009),
                (0.618, 0.012),
                (0.653, 0.012),
                (0.663, 0.009),
                (0.667, -0.005),
            ]
        ]
        for i, col in enumerate([RUST, GOLD, RED, GOLD, RUST]):
            self._sheet(np.array(rows[i : i + 2]), way[:-1], col)
        for p in arc(0.636, 0.015)[4:-3:3]:
            self._bead(p, 0.009, LIGHT)

    def _toes(self, s):
        for front in (True, False):
            facing = 1 if front else -1
            centre = np.array([(0.30 if front else 0.29) * s, 0.164, 0.82 if front else -0.80])
            for angle in np.linspace(-0.92, 0.92, 4):
                n = np.array([np.sin(angle), 0, facing * np.cos(angle)])
                self._nail(centre, n)

    def _nail(self, centre, n):
        tang = np.array([n[2], 0, -n[0]])
        t = np.linspace(0, 2 * np.pi, 15)

        def nail(r, h):
            u = r * 0.033 * np.cos(t) * (1 - 0.16 * np.sin(t))
            v = r * 0.042 * np.sin(t)
            p = centre + u[:, None] * tang + v[:, None] * (0, 1, 0)
            return self._surface(p, n, 0.23) + h * n

        rings = [nail(1.13, -0.001), nail(1, 0.005), nail(0.85, 0.008), nail(0, 0.014)]
        for i, c in enumerate(["a46b56", RUST, "ca5137"]):
            self._sheet(np.array(rings[i : i + 2]), n, c)

    def _headdress(self):
        # The band runs all the way round the twin domes, dipping over the brow.
        theta = np.linspace(-np.pi, np.pi, 65 if self.close else 19)[:, None]
        radial = np.hstack([np.sin(theta), 0 * theta, np.cos(theta)])
        centre = np.array([0, 1.13, 0.52])

        def band(h, offset):
            start = centre + (h + 0.07 * (1 - np.cos(theta) ** 4)) * (0, 1, 0)
            return self._surface(start, radial) + offset * radial

        rows = [
            (-0.018, -0.008),
            (-0.018, 0.009),
            (-0.007, 0.014),
            (0.028, 0.014),
            (0.039, 0.009),
            (0.039, -0.008),
        ]
        for i, col in enumerate([RUST, GOLD, RED, GOLD, RUST]):
            if not self.close and i != 2:
                continue
            p = np.array([band(*row) for row in rows[i : i + 2]])
            # Side faces run into the head. Their normals are vertical at the edge.
            facing = radial[:-1] if i not in (0, 4) else (0, i - 2, 0)
            self._sheet(p, facing, col)
        if not self.close:
            return
        crest = band(0.01, 0.019)
        for i in range(0, len(theta) - 1, 2):
            self._bead(crest[i], 0.014, TEAL if i % 4 else LIGHT)
        edge = band(-0.017, 0.013)
        for a, b in [(22, 27), (27, 32), (32, 37), (37, 42)]:
            strand = []
            for j in range(a, b + 1):
                x = (j - a) / (b - a)
                strand.append(edge[j] + (0, -0.01 - 0.023 * np.sin(np.pi * x), 0.007))
                if j < b:
                    self._bead(strand[-1], 0.012, GOLD)
            self._line(strand, 0.005, RUST)
        # Rake the crest over the bridge of the trunk. The tapered back meets the brow.
        anchor = np.array([0, 1.119, 0.888])
        self._rosette(anchor, np.array([0, 0.564, 0.826]), 0.079, backing=1.45)
        self._bead(anchor + (0, -0.073, 0.050), 0.013, GOLD)
        self._bead(anchor + (0, -0.093, 0.057), 0.014, RED)

    def _cloth(self):
        # A thick curved saddlecloth. Its hem dips in the middle on both flanks.
        # Parameter u runs from tail to neck and v from the ridge to either hem.
        def drape(u, v, lift=0.025):
            u, v = np.broadcast_arrays(u, v)
            a = v * (1.87 + 0.145 * (1 - u * u))
            start = np.stack([0 * u, 0.634 + 0 * u, -0.274 + 0.345 * u], -1)
            way = np.stack([np.sin(a), np.cos(a), 0 * u], -1)
            seat = self._surface(start, way)
            # Fill the gap below the widest part. A heavy folded hem drops vertically.
            width = self._surface(start, np.stack([np.sign(v), 0 * u, 0 * u], -1))
            width_x = np.maximum(abs(width[..., 0]), abs(seat[..., 0]))
            seat[..., 0] = np.where(abs(a) > np.pi / 2, np.sign(v) * width_x, seat[..., 0])
            return seat + np.asarray(lift)[..., None] * way

        margins = [-1, -0.955, -0.91, -0.808, -0.766]
        u = np.r_[margins, np.linspace(-0.69, 0.69, 15), -np.array(margins[::-1])]
        v = np.r_[
            -1, -0.976, -0.952, -0.903, np.linspace(-0.884, 0.884, 47), 0.903, 0.952, 0.976, 1
        ]
        if not self.close:
            u = np.linspace(-1, 1, 9)
            v = np.linspace(-1, 1, 17)
        grid = drape(u[None], v[:, None])
        # Colour each adjoining panel separately. No interpolated bleed across the hems.
        if not self.close:
            self._sheet(grid, (0, 1, 0), RED)
        else:
            for i, col in enumerate([RUST, LIGHT, TEAL, GOLD, RED]):
                end = len(v) - 1 - i
                right = len(u) - 1 - i
                if i == 4:
                    self._sheet(grid[i : end + 1, i : right + 1], (0, 1, 0), col)
                    break
                for j, sign in [(i, -1), (end - 1, 1)]:
                    self._sheet(grid[j : j + 2, i : right + 1], (sign, 0, 0), col)
                for j in (i, right - 1):
                    self._sheet(grid[i + 1 : end, j : j + 2], (0, 1, 0), col)
        for sign in (-1, 1):
            edge = drape(u, sign)
            self._sheet(np.array([drape(u, sign, -0.04), edge]), (0, -1, 0), RUST)
            self._sheet(np.array([drape(sign, v, -0.035), drape(sign, v)]), (0, 0, sign), RUST)
            if not self.close:
                continue
            self._line(edge, 0.011, GOLD)
            self._line(drape(sign, v), 0.009, GOLD)
            for u0 in np.linspace(-0.92, 0.92, 11):
                self._bead(drape(u0, sign * 0.928, 0.03), 0.011, LIGHT)
            for v0 in np.linspace(-0.866, 0.866, 23):
                self._bead(drape(sign * 0.855, v0, 0.03), 0.011, LIGHT)
            for j, u0 in enumerate(np.linspace(-0.87, 0.87, 9)):
                root = drape(u0, sign, 0.028)
                self._bead(root + (0, -0.017, 0), 0.014, GOLD)
                col = RED if j % 2 else TEAL
                self.m.lathe(
                    "lime",
                    [(0, -0.081), (0.024, -0.078), (0.011, -0.036), (0.015, -0.03), (0, -0.02)],
                    8,
                    col,
                    ENAMEL,
                    root,
                )
            # A lotus on each side panel, with petals picked out in old gold.
            centre = drape(0, sign * 0.718, 0.033)
            self._rosette(centre, np.array([sign, 0.06, 0]), 0.132)
            for a in np.linspace(0, 2 * np.pi, 16, endpoint=False):
                self._bead(
                    drape(0.478 * np.cos(a), sign * (0.702 + 0.135 * np.sin(a)), 0.033),
                    0.012,
                    LIGHT if abs(np.cos(a)) > 0.7 else GOLD,
                )

        if self.close:
            self._rosette(drape(0, 0, 0.041), np.array([0, 1, 0.09]), 0.158)

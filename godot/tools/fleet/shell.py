"""The body of a car as a dozen drawn curves, and the cuts nearly every car has."""

import numpy as np
from solid import Outline, Skin, drum, flow, join, less, meet, plane, swell, tight


def facing(axis, sign, least=0.35):
    """Picks triangles by the way they face: axis 0 across, 1 up, 2 along."""
    return lambda m: m[:, 3 + axis] * sign > least


ahead, behind = facing(2, -1), facing(2, 1, 0.30)
aside, above = facing(0, 1, 0.30), facing(1, 1, 0.45)


def band(y0, y1):
    return lambda p: np.abs(p[..., 1] - (y0 + y1) / 2) - (y1 - y0) / 2


class Shell:
    """The curves of a body, each through (where, how much) points in metres.

    plan: half width along z; profile: how far the flank falls in, by height; deck: the height of
    bonnet and waist along z; nose and tail: z of the ends by height; floor: the sill's height;
    waist, tumble: half width of the cabin along z and its lean by height; roof: its crown."""

    axle = 1.39
    radius = 0.33
    well = 0.38
    wide = 1.8
    span = (-2.2, 2.2)
    crown = 0.04  # The roof's fall towards its edges.
    belly = 0.02  # The bonnet's.
    round_ = dict(
        shoulder=0.034,
        nose=0.04,
        tail=0.045,
        floor=0.04,
        roof=0.055,
        back=0.045,
        pillar=0.038,
        belt=0.016,
    )
    bow = (0.062, 0.045)  # The nose in plan: by the square and the sixth power.
    stern = (0.045, 0.05)
    flare = (0.011, 0.045)
    screen = ((-0.835, 0.925), (-0.27, 1.352), 0.016, 0.085)
    back = ((1.505, 0.86), (1.095, 1.36), 0.014, 0.05)
    deep = 0.24  # Of a wheel well, in from the flank.
    start = 0.80  # The cabin's lowest point.

    def __init__(self, **curves):
        self.round_ = {**self.round_, **curves.pop("round_", {})}
        for k, v in curves.items():
            setattr(self, k, v)
        self.half = self.wide / 2

    def lower(self, p, r=None):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        k = self.round_
        w = x / self.half
        d = x - (self.plan(z) - self.profile(y))
        d = meet(d, y - self.deck(z) + self.belly * w**2, r or k["shoulder"])
        d = meet(d, self.nose(y) + self.bow[0] * w**2 + self.bow[1] * w**6 - z, k["nose"])
        d = meet(d, z - self.tail(y) + self.stern[0] * w**2 + self.stern[1] * w**6, k["tail"])
        return meet(d, self.floor(z) - y, k["floor"])

    def windscreen(self, p):
        a, b, sag, bow = self.screen
        return plane(p, a, b, sag, lambda x: bow * (x / (self.half * 0.84)) ** 2)

    def backlight(self, p):
        a, b, sag, bow = self.back
        q = np.stack([p[..., 0], p[..., 1], -p[..., 2]], -1)
        return plane(
            q, (-a[0], a[1]), (-b[0], b[1]), sag, lambda x: bow * (x / (self.half * 0.84)) ** 2
        )

    def upper(self, p):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        k = self.round_
        top = y - self.roof(z) + self.crown * (x / (self.half * 0.77)) ** 2
        d = meet(self.windscreen(p), top, k["roof"])
        d = meet(d, self.backlight(p), k["back"])
        d = meet(d, x - self.waist(z) + self.tumble(y), k["pillar"])
        return np.maximum(d, self.start - y)

    def extra(self, p, d):
        """Whatever else a car's body has: a scoop, cladding, a spoiler."""
        return d

    def solid(self, p):
        x, y, z = p[..., 0], p[..., 1], p[..., 2]
        d = join(self.lower(p), self.upper(p), self.round_["belt"])
        d = self.extra(p, d)
        for c in (-self.axle, self.axle):
            r = np.hypot(y - self.radius, z - c)
            d = d - self.flare[0] * swell(r, self.well + 0.008, self.flare[1]) * (
                x > self.half * 0.55
            )
            d = less(d, self.arch(p, c), 0.006)
        return d

    def arch(self, p, c):
        return np.maximum(drum(p, self.radius, c, self.well), self.half - self.deep - p[..., 0])

    def bumper(self, z0, z1, y0, y1, rear=False, proud=0.034, wrap=0.028, step=0.007, r=0.018):
        """A bumper of its own that wraps round to the wheel arch."""

        def at(p):
            x, y, z = p[..., 0], p[..., 1], p[..., 2]
            q = np.stack([x, np.full_like(x, (y0 + y1) / 2), z], -1)
            low = self.lower(q, 0.03)
            end = abs(self.span[0]) - 0.45
            d = low - (proud + wrap * np.clip((np.abs(z) - end) / 0.3, 0, 1))
            d = meet(d, np.abs(y - (y0 + y1) / 2) - (y1 - y0) / 2, r)
            d = d + step * swell(y, y0 + (y1 - y0) * 0.55, 0.022)
            d = meet(d, (z0 - z) if rear else (z - z1), 0.012)
            return np.maximum(d, -(low + 0.02))

        return at

    def skin(self, step=0.0095, top=None, under=0.262):
        """The meshed body with its wheel wells and underside marked."""
        a, b = self.span
        s = Skin(
            self.solid,
            (0, 0.12, a - 0.08),
            (
                self.half + 0.05,
                top or float(np.max(self.roof(np.linspace(a, b, 40)))) + 0.05,
                b + 0.08,
            ),
            step,
        )
        for c in (-self.axle, self.axle):
            near = lambda m, c=c: np.hypot(m[:, 1] - self.radius, m[:, 2] - c) < self.well + 0.03
            s.mark("well", lambda p, c=c: drum(p, self.radius, c, self.well + 0.0035), near)
        s.mark("under", lambda p: p[..., 1] - under, lambda m: m[:, 4] < -0.72)
        return s

    def windows(self, s, sides, front, rear, seal=0.013, above_=None, dark=()):
        """Side panes as outlines, screen and backlight as outlines seen from in front. ``dark`` are
        outlines of the black the panes lie in: pillars painted to match the glass."""
        up = above_ or self.start
        for o in dark:
            s.mark("gloss", Outline("side", o[0], o[1]), lambda m: (m[:, 3] > 0.3) & (m[:, 1] > up))
        for o in sides:
            o = Outline("side", o[0], o[1]) if isinstance(o, tuple) else o
            here = lambda m: (m[:, 3] > 0.3) & (m[:, 1] > up)
            s.mark("seal", o, here, over=("paint", "gloss"), at=seal)
            s.mark("glass", o, here, over=("seal",))
        for name, o, way in (("screen", front, -1), ("rear", rear, 1)):
            if o is None:
                continue
            o = Outline("front", o[0], o[1])
            here = lambda m, way=way: (
                (m[:, 5] * way > 0.12) & (m[:, 2] * way > 0.1) & (m[:, 1] > up)
            )
            s.mark("seal", o, here, at=0.015)
            s.mark(name, o, here, over=("seal",))

    def hubs(self, b, track):
        for n, x, z in (("FL", -1, -1), ("FR", 1, -1), ("RL", -1, 1), ("RR", 1, 1)):
            b.place("Hub" + n, x * track, self.radius, z * self.axle)

    def lift(self, z, x=0.0):
        """The roof's height at a place."""
        return float(self.roof(z)) - self.crown * (x / (self.half * 0.77)) ** 2


def cladding(s, car, sill, reach=0.05, colour="trim", ends=True):
    """Black plastic round the arches and along the sill."""
    for c in (-car.axle, car.axle):
        s.mark(
            colour,
            lambda p, c=c: drum(p, car.radius, c, car.well + reach),
            lambda m, c=c: (
                (m[:, 3] > 0.3)
                & (np.hypot(m[:, 1] - car.radius, m[:, 2] - c) < car.well + reach + 0.03)
            ),
        )
    if ends:
        s.mark(
            colour, lambda p: p[..., 1] - sill, lambda m: (m[:, 1] < sill + 0.05) & (m[:, 4] > -0.9)
        )
    else:
        s.mark(
            colour,
            lambda p: p[..., 1] - sill,
            lambda m: (m[:, 1] < sill + 0.05) & (np.abs(m[:, 2]) < car.axle) & (m[:, 4] > -0.9),
        )


def mirrored(points):
    """A closed outline seen from in front, from its right half (top to bottom)."""
    return [*points, *[(-p[0], *p[1:]) for p in reversed(points)]]


# What the labels of a cut body are made of, unless a car says otherwise.
def housing(deep=0.11, frame="4a4d50"):
    """A lamp's clear front over a closed housing ``deep`` metres deep, enough to lie behind its
    reflectors."""
    return dict(colour="ffffff", glass=0.05, cover=True, sink=0.002, reveal=deep, frame=frame)


def looks(tint=0.42, trim="17181a", **more):
    out = dict(
        paint=dict(colour="ffffff", stuff="paint"),
        gap=dict(colour="0a0a0b", stuff="dark"),
        seal=dict(colour="141516", stuff="rubber", sink=-0.0015),
        glass=dict(colour="8fa6a0", glass=tint, sink=0.004, reveal=0.038, wall="121313"),
        screen=dict(colour="8fa6a0", glass=0.24, sink=0.002, reveal=0.03, wall="121313"),
        rear=dict(colour="8fa6a0", glass=tint + 0.04, sink=0.002, reveal=0.03, wall="121313"),
        bezel=dict(colour=trim, stuff="plastic", sink=-0.002, wall=trim, wall_stuff="plastic"),
        lamp=housing(),
        grille=dict(colour="0c0c0d", stuff="dark", sink=0.035),
        trim=dict(colour=trim, stuff="plastic"),
        gloss=dict(colour="0b0c0d", stuff="gloss"),
        chrome=dict(
            colour="c9cdd0", stuff="chrome", sink=-0.002, wall="c9cdd0", wall_stuff="chrome"
        ),
        tail=dict(colour="a3121a", stuff="tail", sink=0.001),
        amber=dict(colour="d06a14", stuff="amber", sink=0.001),
        clear=dict(colour="d9dad6", stuff="clear", sink=0.001),
        well=dict(colour="121212", stuff="dark"),
        under=dict(colour="1c1a18", stuff="dark"),
    )
    out.update(more)
    return out


CUTS = ("lamp", "grille", "bezel", "tail", "amber", "clear", "glass", "screen", "rear")
__all__ = [
    "CUTS",
    "Outline",
    "Shell",
    "above",
    "ahead",
    "aside",
    "band",
    "behind",
    "cladding",
    "facing",
    "flow",
    "housing",
    "looks",
    "mirrored",
    "tight",
]

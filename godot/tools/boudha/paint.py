"""Paints the stupa's surfaces into godot/boudha: gilt copper, lime plaster, the dome's stains, the
flags' print.

A relief picture holds a surface's slope in red and green and how open it lies in blue. The letters
come from mantra.png, set once from Nithya Ranjana (Ranjana, SIL Open Font License) and Noto Serif
Tibetan (the same licence): one row of the six syllables of "om mani padme hum" in Ranjana, one of
the whole line in Tibetan.
"""

import os

import eyes
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, gaussian_filter, zoom

HERE = os.path.dirname(os.path.abspath(__file__))
LETTERS = np.asarray(Image.open(os.path.join(HERE, "mantra.png")), np.float32) / 255
TIBETAN = LETTERS[400:, 530:1390]

# Bands of the gilt atlas, from the top, in pixels of 2048. shape.py has the same.
GILT = dict(
    sheet=(0, 512),
    bead=(512, 640),
    petal=(640, 768),
    lace=(768, 960),
    fringe=(960, 1216),
    wheel=(1216, 1728),
    plain=(1728, 1856),
    rope=(1856, 2048),
)


def cloud(h, w, size, seed, stretch=(1, 1)):
    """Smooth noise that tiles, from 0 to 1, with patches about ``size`` pixels wide."""
    rng = np.random.default_rng(seed)
    fy, fx = (
        np.fft.fftfreq(h)[:, None] * size * stretch[0],
        np.fft.rfftfreq(w)[None] * size * stretch[1],
    )
    f = np.fft.rfft2(rng.standard_normal((h, w))) * np.exp(-(fx * fx + fy * fy) * 6)
    n = np.fft.irfft2(f, (h, w))
    n = (n - n.mean()) / (n.std() + 1e-9)
    return np.clip(0.5 + n / 5, 0, 1).astype(np.float32)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def relief(height, deep=1.0, wrap=True, reach=9):
    """Slopes and hollows of a height field given in pixels."""
    if wrap:
        dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2
        dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / 2
    else:
        dy, dx = np.gradient(height)
    nx, ny = -dx * deep, dy * deep
    n = np.sqrt(nx * nx + ny * ny + 1)
    open_ = 1 - np.clip(
        (gaussian_filter(height, reach, mode="wrap") - height) / reach * 2.2, 0, 0.85
    )
    return np.stack([0.5 + 0.5 * nx / n, 0.5 - 0.5 * ny / n * -1, open_], 2).astype(np.float32)


def raised(mask, wide):
    """A shape beaten up out of the sheet: round shoulders ``wide`` pixels across."""
    d = distance_transform_edt(mask > 0.5)
    t = np.clip(d / wide, 0, 1)
    return gaussian_filter(np.sqrt(1 - (1 - t) ** 2) * wide, 0.8).astype(np.float32)


def cells(h, w, n):
    """Each of n motifs across: x from -1 to 1, y from 0 at the foot to 1."""
    x = (np.arange(w) + 0.5) / w * n
    return np.broadcast_to((x % 1) * 2 - 1, (h, w)), np.broadcast_to(
        1 - (np.arange(h)[:, None] + 0.5) / h, (h, w)
    )


def ball(x, y, cx, cy, rx, ry):
    d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
    return np.sqrt(np.clip(1 - d, 0, 1))


def petals(h, w, n):
    x, y = cells(h, w, n)
    out = np.zeros((h, w), np.float32)
    for shift, tall, up in ((1.0, 0.98, 0), (0.0, 0.9, 5)):
        u = (x + shift + 1) % 2 - 1
        t = np.clip(y / tall, 0, 1)
        half = 0.93 * np.clip(1 - t**3.2, 0, 1) ** 0.6
        inside = (np.abs(u) < half) & (y < tall)
        body = np.sqrt(np.clip(1 - (u / (half + 1e-3)) ** 2, 0, 1)) * 7 + up
        edge = 2.4 * np.exp(-(((np.abs(u) / (half + 1e-3) - 0.88) / 0.07) ** 2))
        curl = 3 * ball(u, y, 0, 0.62 * tall, 0.36, 0.2)
        out = np.where(inside, np.maximum(out, body + edge + curl), out)
    return gaussian_filter(out, 0.8, mode="wrap")


def sheets(h, w, cols, rows, seed, slip=0.0, askew=0.012):
    """Gilt copper sheets nailed side by side, none quite in line with the next. Gives the height,
    and the colour each came out of the fire with."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    height = (cloud(h, w, 90, seed) - 0.5) * 26 + (cloud(h, w, 34, seed + 1) - 0.5) * 7
    tone = np.zeros((h, w, 3), np.float32)
    ch, cw = h / rows, w / cols
    row = np.floor(y / ch).astype(int) % rows
    u = x / cw + slip * (row % 2)
    col = np.floor(u).astype(int) % cols
    fx, fy = (u % 1) * cw, (y / ch % 1) * ch
    shade = rng.normal(0, 1, (rows, cols, 2))
    tone[..., 0] = shade[row, col, 0]
    tone[..., 1] = shade[row, col, 1]
    tilt = rng.normal(0, askew, (rows, cols, 2))
    height += tilt[row, col, 0] * (fx - cw / 2) + tilt[row, col, 1] * (fy - ch / 2)
    seam = np.minimum(np.minimum(fx, cw - fx), np.minimum(fy, ch - fy))
    height -= 3.2 * np.exp(-((seam / 1.6) ** 2))
    # Nails along the edges, a hand apart, each in its own small dimple.
    pitch = cw / 5
    for along, off in ((fx, np.minimum(fy, ch - fy)), (fy, np.minimum(fx, cw - fx))):
        a = (along + pitch / 2) % pitch - pitch / 2
        d = np.hypot(a, off - 9)
        height += 2.6 * np.clip(1 - (d / 3.6) ** 2, 0, 1) - 1.4 * np.exp(-(((d - 7) / 4) ** 2))
        tone[..., 2] = np.maximum(tone[..., 2], np.exp(-((d / 4.2) ** 2)) * 0.45)
    tone[..., 2] = np.maximum(tone[..., 2], np.exp(-((seam / 3.5) ** 2)) * 0.8)
    return height, tone


def drips(h, w, count, seed):
    """Brown water that ran down from the edge above, each run as long as it lasted."""
    rng = np.random.default_rng(seed)
    out, x, y = np.zeros((h, w), np.float32), np.arange(w), np.arange(h)[:, None] / h
    for _ in range(count):
        at, wide, long = rng.uniform(0, w), rng.uniform(1.6, 7), rng.uniform(0.12, 0.95)
        off = (x - at - 5 * np.sin(y * 5 + at) + w / 2) % w - w / 2
        run = np.exp(-((off / (wide * (1.1 - 0.5 * y / long))) ** 2)) * np.clip(1 - y / long, 0, 1)
        out = np.maximum(out, run * rng.uniform(0.35, 1))
    return out


def gild(tone, dirt, h, w, seed):
    """Fire gilding: warm yellow, redder where it wore thin, brown in the seams."""
    warm = cloud(h, w, 150, seed + 7) - 0.5
    fine = cloud(h, w, 14, seed + 9) - 0.5
    c = np.empty((h, w, 3), np.float32)
    c[:] = (0.905, 0.665, 0.225)
    c *= 1 + 0.045 * tone[..., :1] + 0.16 * warm[..., None] + 0.10 * fine[..., None]
    c[..., 1] *= 1 + 0.03 * tone[..., 1] - 0.10 * warm
    c[..., 2] *= 1 + 0.10 * tone[..., 1] - 0.5 * warm
    worn = step(0.60, 0.80, cloud(h, w, 60, seed + 11) * 0.6 + cloud(h, w, 9, seed + 12) * 0.4)[
        ..., None
    ]
    c = c * (1 - 0.30 * worn) + np.array([0.70, 0.42, 0.16]) * 0.30 * worn
    dirt = np.clip(dirt, 0, 1)[..., None]
    return np.clip(c * (1 - dirt) + np.array([0.24, 0.145, 0.06]) * dirt, 0, 1)


def stroke(h, w, lines, wide):
    """Lines drawn on a sheet, each a list of points in pixels. They run on over the sides."""
    big = Image.new("L", (w * 2, h * 2), 0)
    d = ImageDraw.Draw(big)
    for p in lines:
        for shift in (-w, 0, w):
            q = [((x + shift) * 2, y * 2) for x, y in p]
            d.line(q, fill=255, width=int(wide * 2), joint="curve")
            for x, y in (q[0], q[-1]):
                d.ellipse([x - wide, y - wide, x + wide, y + wide], fill=255)
    return np.asarray(big.resize((w, h), Image.LANCZOS), np.float32) / 255


def curl(x, y, r, start, turns, hand):
    a = np.linspace(0, 1, 40)
    s = r * (1 - 0.86 * a)
    t = start + hand * turns * 2 * np.pi * a
    return list(zip(x + s * np.cos(t), y + s * np.sin(t), strict=True))


def vine(h, w):
    """A climbing scroll with leaves, for the harmika's corners."""
    lines, leaves = [], []
    n, amp = max(2, round(h / w * 0.9)), w * 0.17
    y = np.linspace(-10, h + 10, 300)
    stem = w / 2 + amp * np.sin(y / h * n * np.pi * 2)
    lines.append(list(zip(stem, y, strict=True)))
    for i in range(2 * n):
        cy = (i + 0.5) * h / (2 * n)
        side = 1 if i % 2 else -1
        lines.append(curl(w / 2 + side * w * 0.11, cy, w * 0.25, -np.pi / 2, 1.25, -side))
        for k in range(5):
            a = -np.pi / 2 + side * (0.4 + k * 0.55)
            leaves.append(
                (
                    w / 2 + side * w * 0.13 + np.cos(a) * w * 0.33 * side * side,
                    cy + np.sin(a) * w * 0.33,
                    w * 0.075,
                )
            )
    m = np.zeros((h, w), np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    for x0, y0, r in leaves:
        m = np.maximum(m, (np.hypot(xx - x0, yy - y0) < r).astype(np.float32))
    return np.maximum(raised(stroke(h, w, lines, w * 0.052), w * 0.028), raised(m, w * 0.05) * 0.7)


def mantra(h, w, tibetan):
    """The skin of a prayer wheel: the mantra beaten out between two rows of petals."""
    out = np.zeros((h, w), np.float32)
    rim = int(h * 0.12)
    out[:rim] = petals(rim, w, 26) * 0.55
    out[-rim:] = petals(rim, w, 26)[::-1] * 0.55
    y = np.arange(h)[:, None]
    for at in (rim + 5, rim + 14, h - rim - 5, h - rim - 14):
        out += 3.4 * np.exp(-(((y - at) / 2.6) ** 2))
    top, low = rim + 24, h - rim - 24
    if tibetan:
        line = zoom(TIBETAN, w / 2 * 0.92 / TIBETAN.shape[1], order=1)
        field = np.zeros((h, w), np.float32)
        for j in range(2):
            y0 = int(top + (low - top) * (0.25 + 0.5 * j) - line.shape[0] / 2)
            for i in range(2):
                x0 = int((i + 0.04) * w / 2)
                part = field[y0 : y0 + line.shape[0], x0 : x0 + line.shape[1]]
                np.maximum(part, line[: part.shape[0], : part.shape[1]], out=part)
    else:
        field = np.zeros((h, w), np.float32)
        wide = w / 6
        for i in range(6):
            # Never squeezed: a letter keeps the shape it has in the script.
            sign = zoom(LETTERS[:400, i * 320 + 25 : i * 320 + 295], wide / 270, order=1)
            x0, y0 = int(i * wide), (top + low - sign.shape[0]) // 2
            part = field[y0 : y0 + sign.shape[0], x0 : x0 + sign.shape[1]]
            np.maximum(part, sign[:, : part.shape[1]], out=part)
    # The ground between the letters is worked over with a punch.
    x = np.arange(w)[None]
    dots = 0.9 * (np.sin(x * 2 * np.pi / 8) * np.sin(y * 2 * np.pi / 8) > 0.55)
    zone = ((y > top - 6) & (y < low + 6)).astype(np.float32)
    far = distance_transform_edt(field < 0.5)
    return out + raised(field, 5) * 1.5 + dots * zone * step(3, 8, far), field


def gilt():
    n = 2048
    height, dirt = np.zeros((n, n), np.float32), np.zeros((n, n), np.float32)
    tone = np.zeros((n, n, 3), np.float32)
    hole = np.ones((n, n), np.float32)

    def band(name):
        return slice(*GILT[name])

    h, t = sheets(512, n, 8, 2, 11, 0.37, 0.035)
    height[band("sheet")], tone[band("sheet")] = h, t
    dirt[band("sheet")] = t[..., 2] * 0.7
    for row in range(2):
        dirt[row * 256 : row * 256 + 256] += drips(256, n, 46, 5 + row) * 0.62

    x, y = cells(128, n, 32)
    lotus = 16 * np.maximum(
        ball(x, y, 0, 0.42, 0.72, 0.44), 0.8 * ball((x + 2) % 2 - 1, y, 0, 0.3, 0.34, 0.3)
    )
    lotus += (
        5 * ball(x, y, 0, 0.55, 0.3, 0.2)
        + 3 * np.exp(-(((y - 0.9) / 0.05) ** 2))
        + 3 * np.exp(-(((y - 0.05) / 0.05) ** 2))
    )
    height[band("bead")] = gaussian_filter(lotus, 0.9, mode="wrap")
    height[band("petal")] = petals(128, n, 28)

    x, y = cells(192, n, 40)
    lace = 9 * np.maximum.reduce(
        [
            ball(x, y, 0, c, r, r * 0.42)
            for c, r in ((0.80, 0.42), (0.60, 0.5), (0.41, 0.42), (0.26, 0.34))
        ]
    )
    lace = np.maximum(lace, 10 * ball(x, y, 0, 0.10, 0.44, 0.13))
    swag = 0.93 - 0.30 * (1 - np.abs(((x + 2) % 2) - 1) ** 2)
    lace = np.maximum(lace, 5 * np.exp(-(((y - swag) / 0.05) ** 2))) + 4 * np.exp(
        -(((y - 0.96) / 0.03) ** 2)
    )
    height[band("lace")] = gaussian_filter(lace, 0.8, mode="wrap")

    # The parasol's openwork: a rail, a row of rings through each other, and pointed drops.
    x, y = cells(256, n, 24)
    d = np.minimum(np.hypot(x * 0.42, y - 0.64), np.hypot(((x + 2) % 2 - 1) * 0.42, y - 0.64))
    ring = np.maximum(np.exp(-(((d - 0.17) / 0.035) ** 2)), np.exp(-(((d - 0.05) / 0.045) ** 2)))
    drop = np.clip(
        1 - (np.abs(x) / np.clip((y - 0.02) / 0.42, 0.001, 1) ** 0.6 * 1.05) ** 2, 0, 1
    ) * (y < 0.46)
    vein = np.exp(-((x / 0.12) ** 2)) * (y < 0.46)
    rails = (
        np.exp(-(((y - 0.93) / 0.055) ** 2))
        + np.exp(-(((y - 0.46) / 0.04) ** 2))
        + np.exp(-(((y - 0.83) / 0.03) ** 2))
    )
    solid = np.maximum.reduce([ring, np.sqrt(drop), rails])
    height[band("fringe")] = 9 * np.clip(solid + 0.3 * vein, 0, 1.4)
    hole[band("fringe")] = step(0.30, 0.42, solid)

    wheel, sign = mantra(512, 1024, False)
    other, more = mantra(512, 1024, True)
    height[band("wheel")] = np.hstack([wheel, other])
    # Hands keep the letters bright and leave the ground between them brown.
    dirt[band("wheel")] = 0.50 * (1 - step(0.3, 0.9, gaussian_filter(np.hstack([sign, more]), 1.6)))

    a, b = GILT["plain"]
    height[a:b] = (cloud(b - a, n, 50, 41) - 0.5) * 6
    x, y = cells(192, n, 48)
    height[band("rope")] = (
        9
        * np.sqrt(np.clip(1 - ((y - 0.5) / 0.46) ** 2, 0, 1))
        * (0.75 + 0.25 * np.sin((x * 0.5 + y) * 2 * np.pi))
    )

    face = relief(height)
    dirt += (1 - face[..., 2]) * 1.1
    colour = gild(tone, dirt, n, n, 3)
    face[..., 2] = np.where(hole < 0.5, 0, 0.12 + 0.88 * face[..., 2])
    return colour, face


def harmika():
    """One side of the harmika, 8 m by 4 m: the sheets, the scrolls up both edges, and the painted
    eyes over them."""
    h, w = 1024, 2048
    height, tone = sheets(h, w, 15, 7, 23, 0.5)
    edge = int(0.62 * w / 8)
    grow = vine(h, edge) * 1.0
    for x0, g in ((8, grow), (w - 8 - edge, grow[:, ::-1])):
        height[:, x0 : x0 + edge] = height[:, x0 : x0 + edge] * 0.3 + g * 1.5
        tone[:, x0 : x0 + edge, 2] *= 0.2
        for x in (x0 - 4, x0 + edge + 4):
            height += 4 * np.exp(-(((np.arange(w)[None] - x) / 3) ** 2))
    face = relief(height, wrap=False)
    dirt = tone[..., 2] * 0.6 + (1 - face[..., 2]) * 0.9
    soot = np.linspace(1, 0, h)[:, None] ** 5
    dirt += soot * 0.35 * cloud(h, w, 40, 77, (5, 1))
    ground = gild(tone, dirt, h, w, 29)
    ground = (
        np.asarray(
            Image.fromarray((np.clip(ground, 0, 1) * 255).astype(np.uint8)).resize(
                (eyes.WIDE, eyes.HIGH), Image.BICUBIC
            ),
            np.float32,
        )
        / 255
    )
    picture, paint = eyes.paint(ground)
    # Oil paint on metal: a little uneven, thinner over the nail heads.
    fine = (
        zoom(cloud(1024, 2048, 60, 81), 2, order=1) * 0.10
        + zoom(cloud(1024, 2048, 7, 83), 2, order=1) * 0.05
    )
    picture = picture * (1 + (fine[..., None] - 0.075) * paint[..., None])
    small = (
        np.asarray(
            Image.fromarray((paint * 255).astype(np.uint8)).resize((w, h), Image.BOX), np.float32
        )
        / 255
    )
    # Under the paint the sheets are smoother, and it is no metal: the relief's blue goes below a
    # half there.
    thick = gaussian_filter(small, 1.0)
    face[..., :2] = 0.5 + (face[..., :2] - 0.5) * (1 - 0.45 * thick[..., None])
    face[..., 2] = np.where(small > 0.5, 0.05 + 0.40 * face[..., 2], 0.55 + 0.45 * face[..., 2])
    return picture, face


def cracks(n, count, seed):
    """Hair cracks as they run through old lime: down and aslant, in short straight goes, some with
    a branch, each thinning out to nothing."""
    rng = np.random.default_rng(seed)
    out = np.zeros((n, n), np.float32)

    def run(x, y, main, long, deep):
        way = main
        for i in range(long):
            if rng.random() < 0.09:
                way = main + rng.normal(0, 0.62)
            x, y = x + np.cos(way) * 0.7, y + np.sin(way) * 0.7
            fade = deep * np.sin(np.pi * (i + 1) / (long + 1)) ** 0.5
            for a, b, w in ((0, 0, 1.0), (1, 0, x % 1), (0, 1, y % 1)):
                at = (int(y) + b) % n, (int(x) + a) % n
                out[at] = max(out[at], fade * w)
            if long > 300 and rng.random() < 0.0022:
                run(x, y, main + rng.choice((-1, 1)) * rng.uniform(0.5, 1.1), long // 3, deep * 0.7)

    for _ in range(count):
        way, long = rng.normal(np.pi / 2, 0.4), int(rng.uniform(260, 900))
        run(*rng.uniform(0, n, 2), way, long, rng.uniform(0.5, 1))
    return gaussian_filter(out, 0.5, mode="wrap") * 1.6


def wall_cracks():
    """How the plaster of a house front cracks, 4 m of it. First how far a point lies to one side or
    the other of the nearest crack, 2 cm each way: that stays a sharp line between two pixels. Then
    how wide the crack gapes there, and nothing where there is none."""
    n, metres = 1024, 4.0
    rng = np.random.default_rng(71)
    pixel = metres / n
    side, near, gape = (np.full((n, n), v, np.float32) for v in (0.02, 1.0, 0.0))
    lines = []

    def draw(a, b, wa, wb):
        """One straight go, from a to b, so wide at its ends."""
        (x0, y0), (x1, y1) = a, b
        r = 0.022
        us = np.arange(int((min(x0, x1) - r) / pixel), int((max(x0, x1) + r) / pixel) + 2)
        vs = np.arange(int((min(y0, y1) - r) / pixel), int((max(y0, y1) + r) / pixel) + 2)
        px, py = np.meshgrid(us * pixel - x0, vs * pixel - y0)
        ax, ay = x1 - x0, y1 - y0
        long = np.hypot(ax, ay)
        t = np.clip((px * ax + py * ay) / long**2, 0, 1)
        d = np.hypot(px - t * ax, py - t * ay)
        at = np.ix_(vs % n, us % n)
        nearer = d < near[at]
        near[at] = np.where(nearer, d, near[at])
        side[at] = np.where(nearer, np.copysign(d, px * ay - py * ax), side[at])
        gape[at] = np.where(nearer, wa + (wb - wa) * t, gape[at])
        lines.append((a, b))

    def meets(a, b):
        """Whether the way from a to b runs into a crack that is there already."""
        (x0, y0), (x1, y1) = a, b
        for (u0, v0), (u1, v1) in lines[:-2]:
            across = (x1 - x0) * (v1 - v0) - (y1 - y0) * (u1 - u0)
            if abs(across) < 1e-9:
                continue
            t = ((u0 - x0) * (v1 - v0) - (v0 - y0) * (u1 - u0)) / across
            k = ((u0 - x0) * (y1 - y0) - (v0 - y0) * (x1 - x0)) / across
            if 0.02 < t <= 1 and 0 <= k <= 1:
                return x0 + t * (x1 - x0), y0 + t * (y1 - y0)
        return None

    def run(at, way, long, wide, forks):
        gone, heading, left = 0.0, way, 0.0
        while gone < long:
            # Mostly it keeps its way; now and then it turns sharply round a stone or a brick.
            if left <= 0:
                heading = way + rng.normal(0, 0.95 if rng.random() < 0.2 else 0.38)
                left = rng.gamma(2.2, 0.018) + 0.008
            go = min(rng.uniform(0.008, 0.016), long - gone + 0.002)
            crumbled = heading + rng.normal(0, 0.24)
            to = at[0] + np.cos(crumbled) * go, at[1] + np.sin(crumbled) * go
            stop = meets(at, to)
            # It opens soon and thins out to nothing.
            before, after = (
                wide * min(1, 0.2 + 9 * g / long) * (1 - (g / long) ** 2)
                for g in (gone, min(gone + go, long))
            )
            draw(at, stop or to, before, after)
            if stop:
                return
            at, gone, left = to, gone + go, left - go
            if forks and rng.random() < 0.016:
                turn = rng.choice((-1, 1)) * rng.uniform(0.7, 1.4)
                run(at, way + turn, long * rng.uniform(0.12, 0.4), after * 0.7, forks - 1)

    # From a corner of a window or a door, down or aslant.
    for x, y, way, long in (
        (0.5, 0.4, 1.9, 1.7),
        (2.2, 0.1, 1.3, 1.2),
        (3.3, 1.5, 2.2, 1.5),
        (1.7, 2.3, 0.7, 1.6),
        (3.6, 3.4, 1.7, 0.9),
        (0.9, 2.9, 2.6, 0.8),
    ):
        run((x, y), way, long, rng.uniform(0.75, 1), 2)
    # Where the coat was laid on too rich it has crazed into plates a hand wide.
    for x, y in ((2.9, 0.55), (1.15, 1.75), (2.5, 3.2)):
        for _ in range(11):
            r, turn, way = 0.34 * np.sqrt(rng.random()), *rng.uniform(0, 2 * np.pi, 2)
            start = x + r * np.cos(turn), y + r * np.sin(turn)
            run(start, way, rng.uniform(0.12, 0.42), rng.uniform(0.25, 0.5), 1)
    fades = step(0.0085, 0.0055, near)
    return np.stack([0.5 + side / 0.04, gape * fades], 2)


def lime():
    """Whitewash, layer upon layer, thrown and brushed on over brick: 3 m of it, in slopes and
    tone."""
    n = 2048
    height = (cloud(n, n, 330, 1) - 0.5) * 46 + (cloud(n, n, 110, 2) - 0.5) * 17
    height += (
        (cloud(n, n, 34, 3, (2.2, 1)) - 0.5) * 6
        + (cloud(n, n, 9, 4, (3.5, 1)) - 0.5) * 2.2
        + (cloud(n, n, 3, 5) - 0.5) * 1.1
    )
    # Skins of old wash that have let go, a millimetre lower.
    flake = step(0.62, 0.64, cloud(n, n, 120, 6) * 0.6 + cloud(n, n, 22, 7) * 0.4)
    height -= gaussian_filter(flake, 2.2, mode="wrap") * 1.5
    # Drips that dried on the way down.
    drip = step(0.66, 0.80, cloud(n, n, 13, 8, (16, 1)) * 0.75 + cloud(n, n, 150, 9) * 0.25)
    height += gaussian_filter(drip, 1.5, mode="wrap") * 2.6
    crack = cracks(n, 9, 10)
    height -= crack * 1.1
    face = relief(height, 0.9)
    tone = (
        0.62
        + 0.26 * (cloud(n, n, 260, 13) - 0.5)
        + 0.22 * (cloud(n, n, 44, 14, (3, 1)) - 0.5)
        + 0.10 * (cloud(n, n, 5, 15) - 0.5)
    )
    tone += 0.16 * drip - 0.15 * flake * cloud(n, n, 30, 16) - 0.30 * crack
    face[..., 2] = np.clip(tone, 0, 1) * (0.55 + 0.45 * face[..., 2])
    return face


def dome():
    """What a year leaves on the dome, unrolled: round it across, from its foot up to the harmika.
    Red is saffron water, thrown in wide arcs that make the petals of a lotus, twelve round the foot
    and a fainter row above and between them; green is what the rain draws down; blue is fresh lime.
    """
    h, w = 1024, 2048
    v = 1 - (np.arange(h)[:, None] + 0.5) / h
    u = (np.arange(w)[None] + 0.5) / w
    wob = (cloud(h, w, 150, 31) - 0.5) * 0.9 + (cloud(h, w, 34, 32) - 0.5) * 0.35
    saffron = np.zeros((h, w), np.float32)
    # How high an arc's crown is, how far it is shifted, how wide and how strong its stroke is.
    for n, tall, shift, wide, power in ((12, 0.50, 0.0, 0.55, 1.0), (12, 0.85, 0.5, 0.60, 0.42)):
        q = u * n + shift + 0.05 * wob
        x = (q % 1) * 2 - 1
        each = np.floor(q) % n
        crown = tall + 0.022 * np.sin(each * 2.4 + 1) + 0.03 * wob
        above = v > crown * np.clip(1 - np.abs(x) ** 3.6, 0, 1) ** 0.40
        # Metres from the line, on a dome 108 round its foot and 23.5 over its back.
        ring = np.concatenate([above[:, -200:], above, above[:, :200]], 1)
        size = (23.5 / h, 108 / w)
        d = distance_transform_edt(ring, size) - distance_transform_edt(~ring, size)
        d = d[:, 200:-200]
        # Buckets are emptied from above: it lies thick on the line and runs thin below it.
        stroke = np.exp(-((d / np.where(d > 0, wide * 0.9, wide * 1.4)) ** 2))
        ends = step(0.0, 0.10, v) * 0.35 + 0.65
        saffron = np.maximum(saffron, stroke * power * ends * (0.80 + 0.20 * np.sin(each * 4.1)))
    splash = step(0.22, 0.74, cloud(h, w, 60, 33) * 0.55 + cloud(h, w, 9, 34) * 0.45 + 0.08)
    saffron *= 0.45 + 0.55 * splash
    # It ran down before it dried.
    down = saffron.copy()
    for k in (4, 9, 18, 34, 58, 90):
        down = np.maximum(
            down,
            np.roll(saffron, k, 0)
            * np.exp(-k / 48)
            * step(0.52, 0.72, cloud(h, w, 8, 35, (34, 1))),
        )
    # A breath of it over the whole upper half.
    down = np.maximum(down, 0.16 * step(0.42, 0.62, v + 0.12 * wob) * cloud(h, w, 90, 40))
    grime = step(
        0.50,
        0.92,
        cloud(h, w, 14, 36, (30, 1)) * 0.55 + cloud(h, w, 200, 37) * 0.45 + 0.10 * (1 - v),
    )
    grime = np.maximum(grime * 0.5, step(0.075, 0.0, v + 0.02 * wob) * 0.55)
    # Under the harmika the rain drips from the cornice.
    grime = np.maximum(grime, step(0.90, 1.0, v) * 0.45 * cloud(h, w, 20, 41, (6, 1)))
    fresh = step(0.50, 0.74, cloud(h, w, 60, 38, (1.6, 1)) * 0.6 + cloud(h, w, 240, 39) * 0.4)
    return np.stack([np.clip(down, 0, 1), np.clip(grime, 0, 1), fresh], 2)


def prints():
    """Four wood-block prints for the flags: the mantra, line under line, in a double frame. Text
    only: no picture of the wind horse or of a deity is attempted."""
    h, w = 512, 1024
    page = Image.new("L", (w * 2, h * 2), 0)
    d = ImageDraw.Draw(page)
    line = Image.fromarray((TIBETAN * 255).astype(np.uint8))
    for i in range(4):
        x0 = i * w // 2
        d.rectangle([x0 + 30, 40, x0 + 482, 984], outline=255, width=9)
        d.rectangle([x0 + 48, 58, x0 + 464, 966], outline=255, width=4)
        across = (1, 2, 1, 2)[i]
        wide = (396 - 12 * (across - 1)) // across
        part = line.resize((wide, wide * TIBETAN.shape[0] // TIBETAN.shape[1]), Image.LANCZOS)
        rows = round(880 / (part.height * (0.98, 0.95, 1.13, 1.08)[i]))
        for j in range(rows):
            for k in range(across):
                page.paste(255, (x0 + 58 + k * (wide + 12), int(72 + j * 880 / rows)), part)
    ink = np.asarray(page.resize((w, h), Image.LANCZOS), np.float32) / 255
    # The block printed darker here than there.
    return ink * (
        0.55 + 0.45 * step(0.25, 0.6, cloud(h, w, 40, 51) * 0.6 + cloud(h, w, 6, 52) * 0.4)
    )


def save(picture, path, quality=93):
    a = (np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8)
    how = {} if path.endswith(".png") else dict(quality=quality, subsampling=0)
    Image.fromarray(a).save(path, **how)
    print(os.path.basename(path), a.shape, os.path.getsize(path) // 1024, "KB")


def main(out):
    colour, face = gilt()
    save(colour, os.path.join(out, "gilt.jpg"))
    save(face, os.path.join(out, "gilt_relief.jpg"))
    picture, face = harmika()
    save(picture, os.path.join(out, "eyes.jpg"), 94)
    save(face, os.path.join(out, "eyes_relief.jpg"))
    save(lime(), os.path.join(out, "lime_relief.jpg"), 92)
    save(dome(), os.path.join(out, "dome_stains.jpg"), 90)
    save(prints(), os.path.join(out, "flag_print.jpg"), 90)
    save(wall_cracks(), os.path.join(out, "wall_cracks.png"))


if __name__ == "__main__":
    import sys

    os.makedirs(sys.argv[1], exist_ok=True)
    main(sys.argv[1])

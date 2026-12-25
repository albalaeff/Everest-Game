"""Paints Swayambhu's surfaces: paving, hewn stone, masonry, forest floor, bark, leaves and the
four faces.

python paint.py ../../swayambhu [names] # needs numpy, scipy and pillow

Every surface is a colour picture and a relief: its slope in red and green, its height in blue. All
of them tile, and all come from numbers, so nothing here has an owner but this project. The same
script gives the same pictures.
"""

import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree

OUT = Path(sys.argv[1])


def noise(n, power, seed, low=1, high=None):
    """Tiling noise whose waves fall off by a power, between -1 and 1 or so."""
    rng = np.random.default_rng(seed)
    f = np.fft.fftfreq(n) * n
    r = np.hypot(*np.meshgrid(f, f))
    a = np.where((r >= low) & (r <= (high or n)), np.maximum(r, 1) ** -power, 0)
    v = np.fft.ifft2(a * np.exp(2j * np.pi * rng.random((n, n)))).real
    return v / (v.std() * 2.2)


def soft(v, r):
    return gaussian_filter(v, r, mode="wrap")


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    t = np.asarray(t)[..., None]
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def warp(v, dx, dy):
    n = len(v)
    y, x = np.mgrid[:n, :n].astype(float)
    return map_coordinates(v, [y + dy, x + dx], order=1, mode="grid-wrap")


def save(name, colour, height, metres, deep, quality=88):
    """The height is 0 to 1 and stands for ``deep`` metres; the picture is ``metres`` wide."""
    n = len(height)
    step = metres / n
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * deep / (2 * step)
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * deep / (2 * step)
    relief = np.stack([0.5 - gx * 0.5, 0.5 + gy * 0.5, height], -1)
    picture(name, colour, quality)
    picture(name + "_relief", relief, 92)


def picture(name, v, quality=88):
    im = Image.fromarray((np.clip(v, 0, 1) * 255 + 0.5).astype(np.uint8))
    im.save(OUT / f"{name}.jpg", quality=quality, subsampling=0)
    print(name, im.size)


def cells(n, points, metric=(1, 1)):
    """The nearest and the next of a tiling set of points: distances and the nearest one's
    number.
    """
    p = np.asarray(points) * metric
    every = np.concatenate([p + np.array([i, j]) * metric for i in (-1, 0, 1) for j in (-1, 0, 1)])
    y, x = np.mgrid[:n, :n] / n
    q = np.stack([x.ravel() * metric[0], y.ravel() * metric[1]], 1)
    d, i = cKDTree(every).query(q, k=2, workers=-1)
    return d[:, 0].reshape(n, n), d[:, 1].reshape(n, n), (i[:, 0] % len(p)).reshape(n, n)


def slabs(n, rows, seed, across=(3, 5), joint=0.0016, wobble=0.0016):
    """Rows of cut stones. Gives how far each place is from its stone's edge (in widths), and the
    stone's number.
    """
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[:n, :n] / n
    x = x + noise(n, 1.6, seed + 1, 2, 60) * wobble
    y = y + noise(n, 1.6, seed + 2, 2, 60) * wobble
    cuts = np.cumsum(rng.uniform(0.75, 1.3, rows))
    cuts = np.concatenate([[0], cuts / cuts[-1]])
    y = y % 1
    row = np.clip(np.searchsorted(cuts, y.ravel(), "right").reshape(n, n) - 1, 0, rows - 1)
    edge = np.minimum(y - cuts[row], cuts[row + 1] - y)
    number = np.zeros((n, n), int)
    count = 0
    for r in range(rows):
        k = rng.integers(across[0], across[1] + 1)
        w = np.cumsum(rng.uniform(0.6, 1.4, k))
        w = np.concatenate([[0], w / w[-1]])
        here = row == r
        u = (x[here] + rng.random()) % 1
        i = np.clip(np.searchsorted(w, u, "right") - 1, 0, k - 1)
        edge[here] = np.minimum(edge[here], np.minimum(u - w[i], w[i + 1] - u))
        number[here] = count + i
        count += k
    return edge - joint, number, count


def grey(n, seed, low, high, warmth=0.05):
    v = noise(n, 1.1, seed)
    t = smooth(-1.1, 1.1, v)
    c = mix(low, high, t)
    return c * (1 + warmth * noise(n, 1.4, seed + 5, 1, 30)[..., None] * np.array([1, 0.35, -0.7]))


def paving():
    """Four metres of the platform's stone flags, polished by bare feet, with dirt and moss in
    the joints.
    """
    n = 2048
    edge, number, count = slabs(n, 7, 11)
    rng = np.random.default_rng(12)
    level, tone, warm = (
        rng.uniform(-1, 1, count)[number],
        rng.uniform(-1, 1, count)[number],
        rng.uniform(-1, 1, count)[number],
    )
    tilt = rng.uniform(-1, 1, (count, 2))[number]
    y, x = np.mgrid[:n, :n] / n
    stone = smooth(0, 0.004, edge)
    dish = noise(n, 1.9, 13, 1, 24)
    rough = noise(n, 0.75, 14, 30)
    pits = smooth(1.05, 1.7, noise(n, 0.5, 15, 60, 420))
    h = (
        0.62
        + 0.07 * level
        + 0.05 * np.sin(x * 25 * tilt[..., 0] + y * 21 * tilt[..., 1])
        + 0.07 * dish
        + 0.03 * rough
        - 0.10 * pits
    )
    h = h - 0.12 * (1 - smooth(0, 0.02, edge)) ** 2
    dirt = 0.18 + 0.05 * noise(n, 1.0, 16, 20)
    height = mix(dirt[..., None], h[..., None], stone)[..., 0]
    c = grey(n, 17, (0.27, 0.26, 0.245), (0.47, 0.455, 0.43))
    c = (
        c
        * (1 + 0.16 * tone + 0.05 * rough - 0.25 * pits)[..., None]
        * (1 + 0.05 * warm[..., None] * np.array([1, 0.2, -1]))
    )
    stains = smooth(0.35, 1.3, noise(n, 1.7, 18, 2, 80))
    c = c * (1 - 0.28 * stains[..., None])
    wax = smooth(0.9, 1.5, noise(n, 1.2, 19, 6, 60))
    c = mix(c, (0.40, 0.17, 0.10), 0.22 * wax)
    joint = mix((0.13, 0.115, 0.09), (0.17, 0.20, 0.09), smooth(0.0, 0.8, noise(n, 1.4, 20, 3, 60)))
    c = mix(joint * (1 + 0.2 * rough[..., None]), c, stone)
    save("paving", c, height, 4.0, 0.022)


def hewn():
    """A metre and a half of dressed stone: chisel marks nearly worn away, no joints."""
    n = 1024
    y, x = np.mgrid[:n, :n] / n
    marks = np.zeros((n, n))
    rng = np.random.default_rng(31)
    for k in range(5):
        turn = [(9, 34), (13, 31), (-8, 36), (17, 27), (4, 38)][k]
        lines = np.sin(2 * np.pi * (turn[0] * x + turn[1] * y) + 3.0 * noise(n, 1.8, 40 + k, 1, 20))
        marks += (
            np.maximum(lines, 0) ** 3
            * smooth(0.2, 0.9, noise(n, 1.6, 50 + k, 2, 12))
            * rng.uniform(0.6, 1)
        )
    rough, broad = noise(n, 0.8, 33, 16), noise(n, 1.9, 34, 1, 16)
    pits = smooth(1.1, 1.9, noise(n, 0.55, 35, 40, 260))
    h = 0.62 + 0.10 * broad - 0.085 * marks + 0.05 * rough - 0.16 * pits
    c = grey(n, 36, (0.36, 0.35, 0.33), (0.60, 0.585, 0.55), 0.06)
    lichen = smooth(0.75, 1.15, noise(n, 1.2, 37, 4, 90) + 0.25 * rough)
    c = c * (1 + 0.06 * rough - 0.12 * marks - 0.3 * pits)[..., None]
    c = mix(c, (0.56, 0.57, 0.50), 0.4 * lichen)
    save("hewn", c, h, 1.5, 0.012)


def masonry():
    """Two and a half metres of a retaining wall: rough stones in mud, bulging and mossy."""
    n = 1024
    rng = np.random.default_rng(61)
    rows, points = 9, []
    for r in range(rows):
        k = rng.integers(5, 8)
        for i in range(k):
            points.append(
                (
                    (i + rng.uniform(-0.28, 0.28) + 0.5 * (r % 2)) / k % 1,
                    (r + 0.5 + rng.uniform(-0.2, 0.2)) / rows,
                )
            )
    push = 0.012
    d1, d2, number = cells(n, points, (0.72, 1))
    d1 = warp(d1, noise(n, 1.6, 62, 2, 40) * n * push, noise(n, 1.6, 63, 2, 40) * n * push)
    d2 = warp(d2, noise(n, 1.6, 62, 2, 40) * n * push, noise(n, 1.6, 63, 2, 40) * n * push)
    y, x = np.mgrid[:n, :n]
    number = number[
        (y + noise(n, 1.6, 63, 2, 40) * n * push).round().astype(int) % n,
        (x + noise(n, 1.6, 62, 2, 40) * n * push).round().astype(int) % n,
    ]
    edge = d2 - d1
    tone, warm, out = (rng.uniform(-1, 1, len(points))[number] for _ in range(3))
    stone = smooth(0.008, 0.026, edge)
    rough = noise(n, 0.9, 64, 10)
    h = (
        0.30
        + (0.34 + 0.12 * out) * smooth(0.005, 0.07, edge)
        + 0.055 * rough
        + 0.05 * noise(n, 1.6, 65, 3, 40)
    )
    mud = 0.22 + 0.05 * rough
    height = np.maximum(h * stone, mud)
    c = grey(n, 66, (0.31, 0.29, 0.26), (0.54, 0.51, 0.46), 0.08)
    c = (
        c
        * (1 + 0.24 * tone + 0.06 * rough)[..., None]
        * (1 + 0.09 * warm[..., None] * np.array([1, 0.15, -1]))
    )
    c = mix(np.array((0.25, 0.20, 0.145)) * (1 + 0.12 * rough[..., None]), c, stone)
    moss = smooth(0.35, 1.0, noise(n, 1.4, 67, 2, 60)) * smooth(0.10, 0.02, edge)
    c = mix(c, (0.15, 0.185, 0.07), 0.75 * moss)
    save("masonry", c, height, 2.5, 0.07)


def leaf(angle, long, wide, n, point=1.6, notch=0.0):
    """One leaf's shape on a small square: how far inside it is, and how far along and across."""
    y, x = np.mgrid[:n, :n] / n - 0.5
    u = (x * np.cos(angle) + y * np.sin(angle)) / long + 0.5
    v = (-x * np.sin(angle) + y * np.cos(angle)) / wide
    w = np.clip(np.sin(np.pi * np.clip(u, 0, 1) ** 0.8), 0, 1) ** (1 / point)
    w = np.where((u > 0) & (u < 1), w * 0.5, 0)
    return w - np.abs(v) - notch * np.abs(np.sin(u * 40)) * 0.03, u, v


def litter():
    """Two metres of the wood's floor: earth, dry leaves lying over each other, twigs and a
    little grass.
    """
    n = 1024
    rng = np.random.default_rng(81)
    rough = noise(n, 1.0, 82, 4)
    c = grey(n, 83, (0.14, 0.105, 0.07), (0.27, 0.205, 0.14), 0.05) * (1 + 0.14 * rough[..., None])
    h = 0.30 + 0.07 * noise(n, 1.7, 84, 1, 40) + 0.05 * rough
    dry = np.array(
        [
            (0.37, 0.25, 0.135),
            (0.30, 0.185, 0.095),
            (0.45, 0.33, 0.19),
            (0.25, 0.155, 0.09),
            (0.38, 0.30, 0.13),
            (0.23, 0.24, 0.09),
        ]
    )
    for i in range(1500):
        m = int(rng.uniform(28, 62))
        inside, u, v = leaf(rng.uniform(0, 7), rng.uniform(0.75, 0.98), rng.uniform(0.32, 0.5), m)
        on = smooth(0, 0.05, inside)
        oy, ox = rng.integers(0, n, 2)
        iy, ix = (np.arange(m) + oy) % n, (np.arange(m) + ox) % n
        at = np.ix_(iy, ix)
        curl = 0.10 * (v * 2) ** 2 + 0.04 * np.sin(u * 5 + i)
        rib = (
            np.exp(-((v / 0.025) ** 2))
            + 0.4 * np.maximum(np.sin((u - np.abs(v) * 0.8) * 42), 0) ** 6
        )
        col = (
            dry[rng.integers(len(dry))]
            * rng.uniform(0.62, 1.12)
            * (1 - 0.18 * rib[..., None] + 0.12 * v[..., None])
        )
        lift = 0.22 + 0.42 * i / 1500
        edge = smooth(-0.14, 0.02, inside) * (1 - on)
        c[at] *= 1 - 0.4 * edge[..., None]
        c[at] = c[at] * (1 - on[..., None]) + col * on[..., None]
        h[at] = h[at] * (1 - on) + (lift + curl * 0.6) * on
    for _ in range(70):
        a, long = rng.uniform(0, 7), rng.uniform(40, 170)
        t = np.linspace(0, 1, int(long * 2))
        bend = rng.uniform(-14, 14)
        px = rng.uniform(0, n) + np.cos(a) * long * t - np.sin(a) * bend * t * (1 - t) * 4
        py = rng.uniform(0, n) + np.sin(a) * long * t + np.cos(a) * bend * t * (1 - t) * 4
        for w in range(-2, 3):
            iy, ix = (
                (py + np.cos(a) * w * 0.8).astype(int) % n,
                (px - np.sin(a) * w * 0.8).astype(int) % n,
            )
            c[iy, ix] = np.array((0.20, 0.145, 0.10)) * (1.15 - 0.13 * w)
            h[iy, ix] = 0.80 - 0.05 * w * w
    save("litter", c, np.clip(soft(h, 0.7), 0, 1), 2.0, 0.03)


def bark():
    """A metre of grey, furrowed bark. Its grain runs up the picture."""
    n = 1024
    push = noise(n, 1.7, 101, 1, 24)
    y, x = np.mgrid[:n, :n] / n
    ridge = np.zeros((n, n))
    for k, (a, w) in enumerate(((13, 1.0), (21, 0.7), (34, 0.45))):
        ridge += w * (
            1
            - np.abs(
                np.sin(np.pi * (a * x + (1.4 - 0.3 * k) * noise(n, 1.8, 102 + k, 1, 9 + 6 * k)))
            )
            ** 0.7
        )
    cracks = smooth(0.7, 1.4, noise(n, 1.0, 106, 6, 70) + 0.4 * np.sin(2 * np.pi * (9 * y + push)))
    fine = noise(n, 0.9, 107, 20)
    h = np.clip(0.75 - 0.42 * ridge + 0.05 * fine - 0.16 * cracks + 0.06 * push, 0, 1)
    c = mix((0.13, 0.105, 0.085), (0.42, 0.375, 0.315), smooth(0.2, 0.85, h)) * (
        1 + 0.1 * fine[..., None]
    )
    c = mix(
        c,
        (0.44, 0.46, 0.38),
        0.45 * smooth(0.6, 1.1, noise(n, 1.3, 108, 3, 60)) * smooth(0.5, 0.8, h),
    )
    save("bark", c, h, 1.0, 0.03)


def leaves():
    """Four sprigs, one a quarter of the picture: broad sal leaves, fig, narrow schima and a
    fern.
    """
    n, m = 2048, 1024
    colour, alpha, slope = np.zeros((n, n, 3)), np.zeros((n, n)), np.full((n, n, 2), 0.5)
    rng = np.random.default_rng(121)
    kinds = [
        dict(count=26, long=(0.30, 0.42), wide=0.50, tint=(0.115, 0.205, 0.045), point=1.5),
        dict(count=34, long=(0.24, 0.33), wide=0.62, tint=(0.085, 0.165, 0.045), point=1.9),
        dict(count=44, long=(0.26, 0.38), wide=0.30, tint=(0.14, 0.225, 0.06), point=1.3),
        dict(count=60, long=(0.15, 0.24), wide=0.30, tint=(0.13, 0.25, 0.05), point=1.2),
    ]
    for k, kind in enumerate(kinds):
        col, a, nor = np.zeros((m, m, 3)), np.zeros((m, m)), np.zeros((m, m, 2))
        yy, xx = np.mgrid[:m, :m] / m
        # A stem with side shoots; leaves sit along them and lie over each other.
        shoots = [((0.5, 0.99), (0.5 + rng.uniform(-0.05, 0.05), 0.22))]
        for i in range(5 if k < 3 else 0):
            side, t = (-1) ** i, 0.72 - i * 0.12
            shoots.append(
                ((0.5, t), (0.5 + side * rng.uniform(0.24, 0.33), t - rng.uniform(0.14, 0.26)))
            )
        for (x0, y0), (x1, y1) in shoots:
            t = np.clip(
                ((xx - x0) * (x1 - x0) + (yy - y0) * (y1 - y0)) / ((x1 - x0) ** 2 + (y1 - y0) ** 2),
                0,
                1,
            )
            d = np.hypot(xx - x0 - t * (x1 - x0), yy - y0 - t * (y1 - y0))
            on = smooth(0.0062, 0.0042, d + 0.002 * t)
            col = col * (1 - on[..., None]) + np.array((0.16, 0.12, 0.075)) * on[..., None]
            a = np.maximum(a, on)
        spots = []
        for i in range(kind["count"]):
            (x0, y0), (x1, y1) = shoots[i % len(shoots)]
            t = rng.uniform(0.15, 1.0) if k < 3 else 0.02 + 0.95 * (i // 2) / (kind["count"] / 2)
            way = np.arctan2(y1 - y0, x1 - x0)
            side = 1 if (i // max(1, len(shoots) if k < 3 else 1)) % 2 else -1
            spots.append(
                (
                    x0 + (x1 - x0) * t,
                    y0 + (y1 - y0) * t,
                    way + side * rng.uniform(0.45, 1.25) * (1 if t < 0.95 else 0.25),
                    t,
                )
            )
        for i, (px, py, way, t) in enumerate(spots):
            size = rng.uniform(*kind["long"]) * (
                1.05 - 0.35 * t if k < 3 else 1.6 * (1.04 - t) ** 0.7
            )
            s = int(size * m * 1.1) + 4
            inside, u, v = leaf(way, size * m / s, size * kind["wide"] * m / s, s, kind["point"])
            cx, cy = px + np.cos(way) * size / 2, py + np.sin(way) * size / 2
            ox, oy = int(cx * m - s / 2), int(cy * m - s / 2)
            x0c, y0c, x1c, y1c = max(0, ox), max(0, oy), min(m, ox + s), min(m, oy + s)
            if x1c <= x0c or y1c <= y0c:
                continue
            cut = np.s_[y0c - oy : y1c - oy, x0c - ox : x1c - ox]
            at = np.s_[y0c:y1c, x0c:x1c]
            inside, u, v = inside[cut], u[cut], v[cut]
            on = smooth(0, 0.02, inside)[..., None]
            rib = (
                np.exp(-((v / 0.018) ** 2))
                + 0.55 * np.maximum(np.cos((u * 1.0 - np.abs(v) * 0.55) * 62), 0) ** 10
            )
            tone = rng.uniform(0.72, 1.28) * (0.80 + 0.28 * i / len(spots))
            leafy = (
                np.array(kind["tint"])
                * tone
                * (1 + 0.35 * rng.uniform(-1, 1) * np.array([1, 0.15, 0]))
            )
            shade = 1 + 0.55 * rib + 0.18 * np.sign(v) * (0.5 - np.abs(v))
            body = leafy * shade[..., None]
            if rng.random() < 0.08:
                body = np.array((0.42, 0.33, 0.07)) * shade[..., None] * tone
            brown = smooth(0.03, 0.0, inside) * (rng.random() < 0.35)
            body = mix(body, (0.20, 0.13, 0.05), 0.7 * brown)
            col[at] = (
                col[at] * (1 - 0.35 * smooth(-0.06, 0, inside)[..., None] * (1 - on)) * (1 - on)
                + body * on
            )
            a[at] = np.maximum(a[at], on[..., 0])
            fold = np.stack([-np.sin(way) * np.sign(v), np.cos(way) * np.sign(v)], -1) * 0.35
            nor[at] = nor[at] * (1 - on) + fold * on
        # Colour runs on under the cut edge, so that no dark rim shows when the picture is made
        # small.
        spread, weight = col * a[..., None], a.copy()
        for r in (2, 6, 18, 60):
            fill = (
                gaussian_filter(spread, (r, r, 0))
                / np.maximum(gaussian_filter(weight, r), 1e-4)[..., None]
            )
            empty = (a < 0.02) & (gaussian_filter(weight, r) > 0.003)
            col[empty] = fill[empty]
            weight = np.where(empty, 1, weight)
            spread = col * weight[..., None]
        at = np.s_[(k // 2) * m : (k // 2 + 1) * m, (k % 2) * m : (k % 2 + 1) * m]
        colour[at], alpha[at], slope[at] = col, a, 0.5 + 0.5 * nor
    # Straight from light to the eye's scale: the tints above are linear.
    rgba = np.concatenate([np.clip(colour, 0, 1) ** (1 / 2.2), alpha[..., None]], -1)
    Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8)).save(OUT / "leaves.png")
    print("leaves", rgba.shape)


def brick():
    """The relief of the city's brick picture, from how light it is: mortar lies back."""
    im = (
        np.asarray(
            Image.open(Path(__file__).parent / "../../textures/kt_brick.jpg").convert("RGB")
        ).astype(float)
        / 255
    )
    red = im[..., 0] - im[..., 2]
    face = smooth(0.12, 0.34, soft(red, 1.2))
    height = np.clip(0.25 + 0.55 * soft(face, 1.0) + 0.10 * noise(len(im), 0.9, 141, 12), 0, 1)
    n = len(im)
    gx, gy = (
        (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 4,
        (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 4,
    )
    assert n == 1024
    picture("brick_relief", np.stack([0.5 - gx * 0.5, 0.5 + gy * 0.5, height], -1), 92)


def tiles():
    """A metre and a fifth of a roof of small clay tiles, laid like scales in ten rows."""
    n = 1024
    rng = np.random.default_rng(161)
    rows, cols = 10, 12
    y, x = np.mgrid[:n, :n] / n
    height, number = np.zeros((n, n)), np.zeros((n, n), int)
    for r in range(rows - 1, -2, -1):
        # A row hangs over the one below it: its lower edge is thick, and its ends are cut to a
        # blunt point.
        top, long = r / rows, 1.75 / rows
        u = (x * cols + 0.5 * (r % 2)) % cols
        col = np.floor(u).astype(int)
        jog = rng.uniform(-0.05, 0.05, cols)[col] / rows
        v = ((y - top - jog) % 1) / long
        side = np.abs(u - col - 0.5) * 2
        on = (v < 1 - 0.13 * side**3) & (side < 0.95)
        h = 0.35 + 0.5 * v - 0.12 * side**2 + rng.uniform(-0.05, 0.05, cols)[col]
        # Rows come from the top down, so each covers what is under it.
        height = np.where(on & (h > height), h, height)
        number = np.where(on & (h >= height), (r % rows) * cols + col, number)
    tone, warm = rng.uniform(-1, 1, rows * cols)[number], rng.uniform(-1, 1, rows * cols)[number]
    rough = noise(n, 1.0, 162, 8)
    c = (
        np.array((0.42, 0.205, 0.13))
        * (1 + 0.24 * tone + 0.09 * rough)[..., None]
        * (1 + 0.10 * warm[..., None] * np.array([1, -0.1, -0.6]))
    )
    c = mix(c, (0.10, 0.085, 0.07), 0.55 * smooth(0.4, 1.2, noise(n, 1.4, 163, 2, 50)))
    c = mix(c, (0.17, 0.19, 0.08), 0.5 * smooth(0.9, 1.4, noise(n, 1.3, 164, 3, 60)))
    c = mix((0.05, 0.035, 0.03), c, smooth(0.0, 0.35, height))
    save("tiles", c, np.clip(soft(height, 0.6), 0, 1), 1.2, 0.03)


def cloudy():
    """Four sheets of soft tiling noise, for all the slow changes of colour."""
    n = 256
    v = [
        0.5 + 0.36 * noise(n, p, 171 + i, 1, h)
        for i, (p, h) in enumerate(((1.7, 60), (1.3, 100), (1.5, 30), (1.0, 120)))
    ]
    Image.fromarray((np.clip(np.stack(v, -1), 0, 1) * 255).astype(np.uint8)).save(
        OUT / "cloudy.png"
    )
    print("cloudy")


def curve(points, n=40):
    """A smooth line through points (Catmull-Rom)."""
    p = np.asarray(points, float)
    p = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]])
    out = []
    for a, b, c, d in zip(p[:-3], p[1:-2], p[2:-1], p[3:], strict=True):
        t = np.linspace(0, 1, n, endpoint=False)[:, None]
        out.append(
            0.5
            * (
                2 * b
                + (c - a) * t
                + (2 * a - 5 * b + 4 * c - d) * t**2
                + (3 * b - a - 3 * c + d) * t**3
            )
        )
    return np.concatenate([*out, p[-2:-1]])


def face():
    """One of the four faces of the cube: a pair of eyes looking down over the valley, the mark
    between the brows and the curl below them, painted on gilded copper. After photographs of the
    eastern face; nothing is changed or added.
    """
    from PIL import ImageDraw

    w, h, k = 2048, 1536, 2
    navy, red, white, sky = (22, 30, 66), (168, 30, 26), (240, 234, 220), (38, 82, 160)
    im = Image.new("RGBA", (w * k, h * k), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)

    def at(p, side):
        # One is a third of the face's width; the middle of the eyes is nought.
        p = np.asarray(p, float)
        return [
            tuple(v)
            for v in np.stack([w / 2 + side * p[:, 0] * w * 0.31, h * 0.50 - p[:, 1] * w * 0.31], 1)
            * k
        ]

    def fill(points, colour, side=1):
        draw.polygon(at(points, side), fill=(*colour, 255))

    def stroke(points, widths, colour, side=1):
        p = curve(points)
        wide = np.interp(np.linspace(0, 1, len(p)), np.linspace(0, 1, len(widths)), widths)
        d = np.gradient(p, axis=0)
        normal = np.stack([-d[:, 1], d[:, 0]], 1) / np.linalg.norm(d, axis=1)[:, None]
        fill(
            np.concatenate([p + normal * wide[:, None], (p - normal * wide[:, None])[::-1]]),
            colour,
            side,
        )

    for side in (-1, 1):
        # The eye: long, its inner corner drawn down to a point, the upper lid heavy and nearly
        # straight.
        upper = curve(
            [
                (0.22, -0.16),
                (0.36, -0.015),
                (0.60, 0.085),
                (0.92, 0.10),
                (1.20, 0.055),
                (1.44, 0.075),
            ]
        )
        lower = curve(
            [
                (0.22, -0.16),
                (0.42, -0.16),
                (0.66, -0.175),
                (0.92, -0.135),
                (1.18, -0.03),
                (1.44, 0.075),
            ]
        )
        shape = np.concatenate([upper, lower[::-1]])
        fill(shape, white, side)

        # The iris hangs from the lid: only its lower part shows, and it looks down.
        def ring(r, x=0.8, y=0.02):
            return [(x + r * np.cos(a), y + r * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 90)]

        lid = Image.new("L", im.size, 0)
        ImageDraw.Draw(lid).polygon(at(shape, side), fill=255)
        iris = Image.new("RGBA", im.size, (0, 0, 0, 0))
        pen = ImageDraw.Draw(iris)
        pen.polygon(at(ring(0.185), side), fill=(*navy, 255))
        pen.polygon(at(ring(0.165), side), fill=(*sky, 255))
        pen.polygon(at(ring(0.105), side), fill=(8, 10, 22, 255))
        im.paste(
            iris, (0, 0), Image.fromarray(np.minimum(np.asarray(lid), np.asarray(iris)[..., 3]))
        )
        draw = ImageDraw.Draw(im)
        stroke(
            [
                (0.20, -0.17),
                (0.42, -0.165),
                (0.66, -0.182),
                (0.92, -0.142),
                (1.18, -0.036),
                (1.46, 0.078),
            ],
            (0.012, 0.022, 0.02, 0.008),
            red,
            side,
        )
        stroke(
            [
                (0.18, -0.19),
                (0.34, -0.02),
                (0.60, 0.095),
                (0.92, 0.112),
                (1.20, 0.066),
                (1.50, 0.090),
            ],
            (0.010, 0.032, 0.040, 0.030, 0.010),
            navy,
            side,
        )
        stroke(
            [(0.30, 0.06), (0.58, 0.185), (0.92, 0.205), (1.22, 0.155), (1.42, 0.165)],
            (0.005, 0.017, 0.017, 0.005),
            red,
            side,
        )
        # The brow: a full bow, thick over the eye, ending in a small upturn.
        stroke(
            [
                (0.16, 0.215),
                (0.40, 0.36),
                (0.78, 0.43),
                (1.14, 0.355),
                (1.44, 0.235),
                (1.56, 0.262),
            ],
            (0.012, 0.045, 0.058, 0.046, 0.022, 0.006),
            navy,
            side,
        )
        stroke(
            [(0.24, 0.200), (0.42, 0.302), (0.78, 0.357), (1.12, 0.292), (1.38, 0.192)],
            (0.004, 0.012, 0.014, 0.010, 0.003),
            red,
            side,
        )
    # The mark between the brows, and the curl that is the figure one in Nepal's script: unity.
    for r, c in ((0.085, navy), (0.068, red), (0.044, white), (0.022, red)):
        fill(
            [(r * np.cos(a), 0.30 + r * 1.12 * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 80)], c
        )
    t = np.linspace(0, 1, 26)
    turn = np.pi * 0.35 + t * np.pi * 2.6
    size = 0.035 + 0.105 * t
    spiral = [(-s * np.cos(a), -0.24 + s * np.sin(a)) for s, a in zip(size, turn, strict=True)]
    tail = [(0.150, -0.33), (0.085, -0.45), (-0.015, -0.56), (-0.060, -0.67), (-0.035, -0.75)]
    line = [*spiral, *tail]
    stroke(line, (0.030, 0.040, 0.044, 0.044, 0.030, 0.012), navy)
    stroke(line, (0.018, 0.027, 0.031, 0.031, 0.018, 0.004), red)
    art = np.asarray(im.resize((w, h), Image.LANCZOS)).astype(float) / 255
    # Copper sheets, nailed and seamed, their gold worn; the paint has cracked a little on them.
    n = 2048
    wear, fine = noise(n, 1.5, 181, 1, 60)[:h, :w], noise(n, 0.9, 182, 20)[:h, :w]
    y, x = np.mgrid[:h, :w].astype(float)
    sx, sy = w / 5, h / 3
    seam = np.minimum(np.minimum(x % sx, sx - x % sx), np.minimum(y % sy, sy - y % sy))
    number = (x // sx + 7 * (y // sy)).astype(int)
    tone = np.random.default_rng(183).uniform(-1, 1, 40)[number]
    gold = np.array((0.93, 0.66, 0.24)) * (1 + 0.07 * tone + 0.10 * wear + 0.03 * fine)[..., None]
    gold = mix(gold, (0.46, 0.27, 0.10), 0.5 * smooth(0.7, 1.5, noise(n, 1.6, 184, 2, 90)[:h, :w]))
    gold = gold * (0.55 + 0.45 * smooth(0, 5, seam))[..., None]
    chip = smooth(1.5, 1.75, fine + 0.6 * wear)
    a = art[..., 3] * (1 - 0.8 * chip)
    c = mix(
        gold, art[..., :3] / np.maximum(art[..., 3:], 1e-3) * (0.93 + 0.06 * wear)[..., None], a
    )
    height = (
        0.45
        + 0.03 * wear
        + 0.02 * fine
        + 0.10 * smooth(0, 6, seam)
        + 0.06 * gaussian_filter(a, 1.5)
    )
    gx, gy = (
        (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 5,
        (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 5,
    )
    picture("face", c, 92)
    # Blue is where there is paint: it does not shine as the gold does.
    picture("face_relief", np.stack([0.5 - gx * 0.5, 0.5 + gy * 0.5, a], -1), 92)


ALL = dict(
    paving=paving,
    hewn=hewn,
    masonry=masonry,
    litter=litter,
    bark=bark,
    leaves=leaves,
    brick=brick,
    tiles=tiles,
    cloudy=cloudy,
    face=face,
)

if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    for name in sys.argv[2:] or ALL:
        ALL[name]()

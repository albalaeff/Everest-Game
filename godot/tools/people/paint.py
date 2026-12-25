"""The pictures of the policeman's clothes: the city cast's white shirt and dark trousers dyed,
with a woven face, a pressed crease and the dust of the streets. What is painted where goes by
the place on the body, not on the sheet.
"""

import os

import numpy as np
from PIL import Image

SIZE = 2048


def read(path, size=SIZE):
    return (
        np.asarray(Image.open(path).convert("RGB").resize((size, size), Image.LANCZOS), np.float32)
        / 255
    )


def write(path, picture, quality=91):
    Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8)).save(
        path, quality=quality, subsampling=0
    )


def blur(grey, r):
    fy, fx = np.fft.fftfreq(grey.shape[0])[:, None], np.fft.rfftfreq(grey.shape[1])
    return np.fft.irfft2(
        np.fft.rfft2(grey) * np.exp(-2 * (np.pi * r) ** 2 * (fx**2 + fy**2)), grey.shape
    ).astype(np.float32)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def places(part, size=SIZE):
    """For every point of the sheet, the place on the body it is printed on, and the direction the
    skin faces there.
    """
    at, way, seen = (
        np.zeros((size, size, 3), np.float32),
        np.zeros((size, size, 3), np.float32),
        np.zeros((size, size), bool),
    )
    uv = part.uv * (1, -1) + (0, 1)
    for tri in part.t:
        q = uv[tri] * size - 0.5
        lo, hi = (
            np.maximum(np.floor(q.min(0)).astype(int) - 1, 0),
            np.minimum(np.ceil(q.max(0)).astype(int) + 2, size),
        )
        if (hi <= lo).any():
            continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        a, b = q[1] - q[0], q[2] - q[0]
        area = a[0] * b[1] - a[1] * b[0]
        if abs(area) < 1e-9:
            continue
        u = ((x - q[0, 0]) * b[1] - (y - q[0, 1]) * b[0]) / area
        v = (a[0] * (y - q[0, 1]) - a[1] * (x - q[0, 0])) / area
        slack = 1.2 / max(1.0, np.sqrt(abs(area)))
        inside = (u > -slack) & (v > -slack) & (u + v < 1 + slack)
        yy, xx = y[inside], x[inside]
        w = np.stack([1 - u - v, u, v], -1)[inside].astype(np.float32)
        at[yy, xx] = w @ part.p[tri]
        way[yy, xx] = w @ part.n[tri]
        seen[yy, xx] = True
    return at, way, seen


def uniform(part, cast, folder, shirt, navy):
    """Colour, relief and roughness of shirt, trousers and shoes."""
    colour = read(os.path.join(cast, "m025_body_color.jpg"))
    relief = read(os.path.join(cast, "m025_body_normal.jpg")) * 2 - 1
    at, way, seen = places(part)
    light = colour @ np.array([0.30, 0.59, 0.11], np.float32)
    z, size = at[..., 2], SIZE
    v, u = np.mgrid[0:size, 0:size].astype(np.float32) / size
    shoes = seen & (z < 0.105) & (v > 0.70)
    legs = seen & ~shoes & (z < 1.03) & (v < 0.45) & ((u < 0.31) | (u > 0.69))
    top = seen & ~shoes & ~legs
    grain = np.random.default_rng(11)
    fine = blur(grain.normal(size=(size, size)).astype(np.float32), 0.8)
    fine /= fine.std()
    broad = blur(grain.normal(size=(size, size)).astype(np.float32), 24)
    broad /= broad.std()
    out = np.zeros_like(colour)
    to_srgb = lambda c: np.where(
        np.asarray(c) < 0.0031308,
        np.asarray(c) * 12.92,
        1.055 * np.maximum(np.asarray(c), 1e-6) ** (1 / 2.4) - 0.055,
    )  # noqa: E731
    blue, dark = to_srgb(shirt).astype(np.float32), to_srgb(navy).astype(np.float32)
    # The folds of the white shirt, a little deeper: a darker cloth shows more of them.
    fold = np.clip(light / 0.885, 0.30, 1.08)
    fold = np.clip(fold, 0, 1.08) ** 1.35
    out[top] = (blue * (fold * (1 + 0.012 * fine + 0.012 * broad))[..., None])[top]
    lean = np.maximum(blur(light, 40), 0.02)
    shade = np.clip(light / lean, 0.45, 1.6) ** 0.6
    out[legs] = (dark * (shade * (1 + 0.03 * fine + 0.03 * broad))[..., None])[legs]
    leather = np.array([0.055, 0.052, 0.052], np.float32)
    out[shoes] = (leather * (0.8 + 0.4 * shade)[..., None])[shoes]
    # The pressed crease, from hip to hem in front and behind.
    side = np.sign(at[..., 0])
    down = np.clip((0.895 - z) / 0.80, 0, 1)
    middle = np.stack(
        [side * (0.0884 + 0.0286 * down), -0.018 * np.sin(np.pi * down) + 0.014 * down - 0.004], -1
    )
    toe = np.stack([side * 0.27, np.full_like(z, -0.963)], -1)
    over = (at[..., 0] - middle[..., 0]) * toe[..., 1] - (at[..., 1] - middle[..., 1]) * toe[..., 0]
    press = legs & (z < 0.86)
    keen = smooth(0.86, 0.72, z)
    line = np.exp(-((over / 0.0022) ** 2)) * keen
    out += (press * line * 0.055)[..., None] * np.array([0.8, 0.9, 1.0], np.float32)
    out *= (1 - press * 0.16 * np.exp(-(((np.abs(over) - 0.007) / 0.004) ** 2)) * keen)[..., None]
    # Kathmandu's dust, on the shoes and up the hems.
    dust = np.clip((0.55 + 0.35 * broad + 0.18 * fine), 0, 1) * np.where(
        shoes, 0.20 * smooth(0.075, 0.0, z) + 0.05, 0.22 * smooth(0.26, 0.04, z) * legs
    )
    out = out * (1 - dust[..., None]) + np.array([0.46, 0.41, 0.35], np.float32) * dust[..., None]
    # Past the edges of each piece, its colour goes on for the smaller sizes of the picture.
    out = grow(out, seen)
    write(os.path.join(folder, "uniform.jpg"), out)
    # Relief: the figure's own folds, a crease, a twill in the trousers. The shirt's weave is in the
    # shader.
    slope = -2 * over / 0.0026 * np.exp(-((over / 0.0026) ** 2)) * keen * press
    gx, gy = np.gradient(over)[1], np.gradient(over)[0]
    size_ = np.maximum(np.hypot(gx, gy), 1e-6)
    n = relief.copy()
    n[..., 0] += 0.42 * slope * np.where(size_ < 0.01, gx / size_, 0)
    n[..., 1] -= 0.42 * slope * np.where(size_ < 0.01, gy / size_, 0)
    n[..., :2] *= np.where(top, 1.15, 1.0)[..., None]
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
    n = grow(n * 0.5 + 0.5, seen)
    write(os.path.join(folder, "uniform_relief.jpg"), n, 93)
    rough = np.where(shoes, 0.30 + 0.5 * dust, np.where(legs, 0.80, 0.84))
    small = np.asarray(
        Image.fromarray(
            (np.clip(grow(rough[..., None].repeat(3, 2), seen), 0, 1) * 255).astype(np.uint8)
        ).resize((512, 512), Image.BOX)
    )
    Image.fromarray(small).convert("L").save(
        os.path.join(folder, "uniform_rough.png"), optimize=True
    )


def grow(picture, seen, steps=5):
    """Fill what no triangle covers from the nearest piece."""
    got, mask = picture * seen[..., None], seen.astype(np.float32)
    out, have = got.copy(), seen.copy()
    for k in range(steps):
        r = 1.5 * 2**k
        m = blur(mask, r)
        fill = (
            np.stack([blur(got[..., c], r) for c in range(3)], -1) / np.maximum(m, 1e-4)[..., None]
        )
        new = ~have & (m > 0.02)
        out[new] = fill[new]
        have |= new
    mean = got[seen].mean(0)
    out[~have] = mean
    return out

"""Paints the Kathmandu traffic police's uniform over the city cast's guard: a sky-blue shirt, navy
trousers, white gloves, a face from the valley.

    python paint-traffic-police.py ../climbers/city
"""

import sys

import numpy as np
from PIL import Image, ImageFilter


def read(path):
    return np.asarray(Image.open(path).convert("RGB"), np.float32) / 255


def write(path, picture):
    Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path, quality=92)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def soft(mask, r):
    grey = Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))
    return np.asarray(grey, np.float32)[..., None] / 255


def main(folder):
    body = read(f"{folder}/m171_body_color.jpg")
    high, wide = body.shape[:2]
    v, u = np.mgrid[0:high, 0:wide] / np.array([high, wide]).reshape(2, 1, 1)
    light = body @ np.array([0.30, 0.59, 0.11], np.float32)
    warm = body[..., 0] / np.maximum(body[..., 2], 0.02)
    skin = soft(step(1.18, 1.34, warm) * step(0.25, 0.35, light), 1.5)
    # Back and front lie in the middle of the sheet, the sleeves below at both sides.
    torso = (abs(u - 0.505) < 0.178) & (v < 0.695)
    sleeves = (abs(u - 0.5) > 0.176) & (v > 0.43) & (v < 0.80)
    shirt = np.where(torso | sleeves, step(0.085, 0.15, light), 0) * (1 - skin[..., 0])
    shirt = soft(shirt, 1.0)
    shade = light[..., None]
    cloth = np.array([0.50, 0.70, 0.92], np.float32) * (0.36 + 1.42 * shade)
    trousers = np.array([0.62, 0.80, 1.45], np.float32) * shade * 1.05 + 0.012
    glove = np.array([0.92, 0.92, 0.90], np.float32) * (0.58 + 0.62 * shade)
    out = trousers * (1 - shirt) + cloth * shirt
    out = out * (1 - skin) + glove * skin
    # A plain name plate, and a navy patch with a gold ring on each sleeve.
    plate = (abs(u - 0.558) < 0.022) & (abs(v - 0.460) < 0.010)
    out[plate] = [0.10, 0.12, 0.22]
    for x in (0.154, 0.858):
        r = np.hypot(u - x, v - 0.521)[..., None]
        out = np.where(r < 0.029, np.array([0.80, 0.62, 0.20]), out)
        out = np.where(r < 0.024, np.array([0.08, 0.11, 0.25]), out)
        out = np.where(r < 0.010, np.array([0.72, 0.12, 0.14]), out)
    write(f"{folder}/traffic_police_body.jpg", out)
    head = read(f"{folder}/m171_head_color.jpg")
    # Below the face the sheet holds the mouth, the eye and the cap: they stay.
    face = (v < 0.57 + 0.12 * (1 - abs(u - 0.5) * 2))[..., None]
    grey = head @ np.array([0.30, 0.59, 0.11], np.float32)
    # Black hair to the cap's rim and round the ears.
    x, ears = abs(u - 0.5), np.hypot((abs(u - 0.5) - 0.245) / 0.042, (v - 0.350) / 0.055)
    brow = 1 - step(0.8, 1.25, np.hypot(x / 0.195, (v - 0.30) / 0.215))
    lock = (1 - brow) * (1 - step(0.385, 0.425, v - 0.10 * x)) * step(0.85, 1.2, ears)
    lock = soft(np.maximum(lock, 0.42 * (abs(x - 0.075) < 0.040) * (abs(v - 0.249) < 0.006)), 2.5)
    tan = np.array([0.93, 0.66, 0.50], np.float32) * (0.06 + 0.95 * grey[..., None])
    hair = np.array([0.95, 0.88, 0.80], np.float32) * (0.015 + 0.17 * grey[..., None])
    write(f"{folder}/traffic_police_head.jpg", np.where(face, tan * (1 - lock) + hair * lock, head))


if __name__ == "__main__":
    main(sys.argv[1])

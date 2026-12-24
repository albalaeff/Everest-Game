"""Paints vehicles/Street.png: the house fronts that car paint and glass reflect.

    python street.py ../../vehicles/Street.png

64 m of street, 16 m high, clear where the sky shows. It is only ever seen in a curved mirror.
"""

import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

PX = 16  # to the metre
WALLS = ["a4613f", "b9ab94", "8f4a33", "c7b99c", "7d8f94", "a9764e", "d0c6b4", "94553b", "b58f6a"]
GOODS = ["b23a2a", "d99a2b", "2f6f8f", "e2dccb", "4d7a45", "8a3f6b", "d9c14a", "38424f", "c8683a"]


def main(path):
    rng = np.random.default_rng(11)
    w, h = 64 * PX, 16 * PX
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    def rgb(c, k=1.0):
        return tuple(int(min(255, int(c[i : i + 2], 16) * k)) for i in (0, 2, 4)) + (255,)

    def rect(x0, y0, x1, y1, c):
        d.rectangle([x0 * PX, h - y1 * PX, x1 * PX - 1, h - y0 * PX], fill=c)

    x = 0.0
    while x < 64:
        wide = min(rng.choice([4.5, 5.5, 6.5, 8.0]), 64 - x)
        if wide < 3 or (rng.random() < 0.14 and wide < 64 - x):
            # A gap where a lane comes in.
            rect(x, 0, x + min(wide, 3), rng.uniform(1, 3), rgb("5a544b"))
            x += min(wide, 3)
            continue
        wall = WALLS[rng.integers(len(WALLS))]
        floors = rng.integers(3, 6)
        top = 3.1 + (floors - 1) * 2.7
        k = rng.uniform(0.75, 1.1)
        rect(x, 0, x + wide, top, rgb(wall, k))
        # Shop fronts: shutters and goods in the shade, a lit sign over them.
        rect(x + 0.2, 0, x + wide - 0.2, 2.7, rgb("2c2824"))
        n = int(wide / 0.55)
        for i in range(n):
            g = GOODS[rng.integers(len(GOODS))]
            y = rng.uniform(0.3, 1.4)
            rect(
                x + 0.3 + i * 0.55, y, x + 0.75 + i * 0.55, y + rng.uniform(0.4, 1.0), rgb(g, 0.65)
            )
        rect(x + 0.1, 2.75, x + wide - 0.1, 3.4, rgb(GOODS[rng.integers(len(GOODS))]))
        for f in range(1, floors):
            y = 3.6 + (f - 1) * 2.7
            m = max(2, int(wide / 1.7))
            for i in range(m):
                a = x + (i + 0.5) * wide / m
                rect(a - 0.5, y + 0.2, a + 0.5, y + 1.75, rgb("ded6c6", 0.9))
                rect(a - 0.4, y + 0.3, a + 0.4, y + 1.65, rgb("28323a", rng.uniform(0.7, 1.6)))
            if rng.random() < 0.5:
                rect(x, y - 0.25, x + wide, y - 0.05, rgb("8d8578"))
        rect(x - 0.1, top - 0.2, x + wide + 0.1, top + 0.1, rgb("cfc7b8", 0.8))
        if rng.random() < 0.5:
            a = x + rng.uniform(0.5, wide - 1.8)
            rect(a, top, a + 1.2, top + 1.3, rgb("23282c"))
        x += wide
    # People along the shops.
    for _ in range(46):
        a = rng.uniform(0, 63)
        rect(a, 0.7, a + 0.42, 1.45, rgb(GOODS[rng.integers(len(GOODS))], 0.8))
        rect(a + 0.05, 0, a + 0.37, 0.7, rgb("33343a"))
        rect(a + 0.11, 1.45, a + 0.31, 1.7, rgb("7a543c"))
    soft = np.array(im.filter(ImageFilter.GaussianBlur(1.0)).convert("RGBA"), float)
    # Clear pixels keep a wall's colour so that nothing dark bleeds in as it blurs.
    solid = np.array(im, float)
    mean = solid[solid[..., 3] > 0][:, :3].mean(0)
    a = soft[..., 3:] / 255
    soft[..., :3] = soft[..., :3] * a + mean * (1 - a)
    Image.fromarray(soft.astype(np.uint8), "RGBA").resize((1024, 256), Image.LANCZOS).save(path)


if __name__ == "__main__":
    main(sys.argv[1])

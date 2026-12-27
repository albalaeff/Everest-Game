"""The coats of Kathmandu's cows: hill brown, black, the plains' pale grey, fawn, and two pied."""

import os
from concurrent.futures import ThreadPoolExecutor

import numpy as np
from coat import Canvas, mix, rgb, smooth
from cow import DOWN, HORN, OUT, POLL, to_line
from PIL import Image

# coat, its points (head, neck, legs), pale parts, the tail's brush, the muzzle's skin; the white.
COATS = dict(
    brown=dict(
        coat="5e3a24", points="2e1c13", pale="a5835f", brush="1a1210", nose="1b1614", shade=0.75
    ),
    black=dict(
        coat="1c1816",
        points="100e0d",
        pale="3c322b",
        brush="0f0d0c",
        nose="131110",
        shade=0.5,
        star=1,
    ),
    grey=dict(
        coat="b9b1a3", points="7f776c", pale="d5cec0", brush="2a2522", nose="171412", shade=0.6
    ),
    fawn=dict(
        coat="96683f",
        points="4b3020",
        pale="d0b48c",
        brush="231913",
        nose="1a1513",
        shade=0.85,
        ring=1,
    ),
    red=dict(
        coat="6f3a20",
        points="4c2616",
        pale="a87c58",
        brush="cfc3b0",
        nose="8d5d52",
        shade=0.4,
        white=0.42,
        blaze=1,
    ),
    pied=dict(
        coat="1e1a18",
        points="141110",
        pale="362e29",
        brush="cdc4b4",
        nose="4a3532",
        shade=0.3,
        white=0.52,
        blaze=0.8,
    ),
)
ACROSS = 3
HORNS = [
    (0, 0, 0),
    (0.075, 0.030, 0.002),
    (0.120, 0.076, -0.014),
    (0.140, 0.130, -0.036),
    (0.136, 0.180, -0.060),
]


def paint(folder, h, bones, comb, grow, bare, open_, size=2048):
    horn = (h.kind == 5).astype(float)
    c = Canvas(size, h, comb, open_, np.c_[grow, bare, horn, h.own])
    long_, bare, horn, lock, pad, bag, ear, tail, head, front, lips, lids = np.moveaxis(
        c.extra, -1, 0
    )
    x, y, z = np.abs(c.at[..., 0]), c.at[..., 1], c.at[..., 2]
    r = np.stack([x, y, z], -1)
    s, o = (r - POLL) @ DOWN, (r - POLL) @ OUT
    fine, thick, lick = c.streaks(12, 1), c.streaks(20, 2, 2), c.streaks(30, 3, 4)
    wild, broad, cloud = c.noise(14, 5), c.noise(4.5, 9), c.noise(1.9, 21, 2)
    ragged = 0.35 * thick + 0.5 * lick
    down = -c.n[..., 1]
    legs = smooth(0.62, 0.42, y)
    neck = smooth(-0.42, -0.62, z) * (1 - head)
    # How far along a horn, and rings round it.
    flat = r.reshape(-1, 3)
    on = np.zeros(len(flat))
    some = (horn.ravel() > 0.5) & (flat[:, 1] > 1)
    if some.any():
        on[some] = to_line(flat[some], HORN + np.array(HORNS))[1]
    on = on.reshape(x.shape)

    def sheet_of(i, k):
        g = lambda n: k.get(n, 0.0)  # noqa: B023
        seed = 61 + 9 * i
        coat, points, pale, brush = (rgb(k[n]) for n in ("coat", "points", "pale", "brush"))
        c1 = np.broadcast_to(coat, c.at.shape).copy()
        c1 = mix(c1, coat * 0.74, smooth(-0.3, 0.9, broad + 0.2 * ragged) * 0.45)
        c1 = mix(c1, coat * 1.22, smooth(0.0, 0.9, cloud) * 0.35)
        # Darker on head, neck, hump, knees and the flanks' folds; paler under and inside.
        dark = np.maximum.reduce(
            [
                head * 0.75,
                neck * 0.55,
                smooth(1.10, 1.17, y) * smooth(-0.15, -0.35, z) * 0.6,
                legs * 0.55,
                smooth(1.09, 1.14, y) * 0.35,
            ]
        )
        c1 = mix(c1, points, dark * g("shade") * (0.85 + 0.12 * ragged + 0.2 * wild))
        under = (
            smooth(0.35, 0.95, down + 0.08 * ragged)
            * smooth(0.38, 0.46, y)
            * (1 - head)
            * smooth(0.86, 0.66, y)
        )
        inside = (
            smooth(0.3, 0.85, -np.sign(c.at[..., 0]) * c.n[..., 0])
            * smooth(0.86, 0.72, y)
            * (1 - head)
            * (x > 0.05)
        )
        behind = (
            smooth(0.5, 0.9, c.n[..., 2])
            * smooth(0.52, 0.62, z)
            * smooth(0.5, 0.6, y)
            * smooth(1.06, 0.94, y)
            * (tail < 0.02)
        )
        c1 = mix(
            c1,
            pale,
            np.maximum.reduce([under, inside * 0.65, behind * 0.5]) * (0.7 + 0.08 * ragged),
        )
        # A pale ring round the muzzle and the eyes, as hill cattle have.
        ring = head * smooth(0.385, 0.405, s + 0.004 * ragged) * (1 - pad)
        eyes = (
            np.exp(-(((s - 0.150) / 0.040) ** 2 + ((o - 0.020) / 0.034) ** 2)) * (x > 0.05) * head
        )
        c1 = mix(
            c1,
            pale * 1.1,
            np.clip(
                ring * (0.75 if g("ring") else 0.45) + eyes * (0.35 if g("ring") else 0.18), 0, 1
            ),
        )
        c1 = mix(c1, points, ear * smooth(0.15, 0.27, x) * 0.5)
        c1 = mix(c1, pale * 1.05, front * 0.75)
        c1 = mix(c1, mix(points, coat, np.array(0.5)), lock * 0.6)
        milk = rgb("d3c9b8")
        w = np.zeros_like(x)
        if g("white"):
            blot = (
                c.noise(2.1, seed, 3)
                + 0.05 * wild
                + 0.014 * ragged
                + 0.30 * (1 - smooth(0.45, 0.75, y))
                - 0.75 * head
                - 0.10 * neck
            )
            w = smooth(-0.022, 0.022, blot - (0.5 - g("white")) * 1.1)
            w = np.maximum(w, smooth(-0.012, 0.012, 0.30 + 0.06 * broad + 0.006 * ragged - y))
        if g("blaze"):
            strip = (
                0.022
                + 0.030 * smooth(0.12, 0.02, s)
                + 0.026 * smooth(0.28, 0.42, s)
                + 0.012 * broad
                + 0.003 * ragged
            ) * g("blaze")
            w = np.maximum(
                w, smooth(0.004, -0.004, x - strip) * head * smooth(0.0, 0.03, s) * (o > -0.03)
            )
        if g("star"):
            star = np.hypot(x / 0.022, (s - 0.13) / 0.035) + 0.25 * broad + 0.10 * ragged
            w = np.maximum(w, smooth(1.05, 0.90, star) * head * (o > 0))
        c1 = mix(c1, milk, w)
        c1 = mix(c1, brush, smooth(0.62, 0.74, tail + 0.03 * ragged))
        # Hair by hair; the gaps between locks are dark. White ones show it less.
        shade = 1 + 0.09 * fine + 0.08 * thick + 0.06 * lick
        c1 = c1 * (1 + (np.clip(shade, 0.5, 1.6) - 1) * (1 - 0.45 * w))[..., None]
        # The street on its legs, what it has lain in on its thighs and belly.
        dust = smooth(0.45, 0.02, y) * (0.30 + 0.45 * wild) * (horn < 0.5)
        c1 = mix(c1, rgb("6d604f"), np.clip(dust, 0, 0.45))
        soiled = (
            smooth(0.15, 0.75, c.noise(5.5, seed + 4, 3) + 0.10 * ragged)
            * smooth(0.30, 0.55, z)
            * smooth(1.0, 0.75, y)
            * smooth(0.35, 0.60, y)
        )
        c1 = mix(c1, rgb("3d3223"), np.clip(soiled * 0.55, 0, 0.55))
        # Skin where the hair is thin: udder, ears' insides, lips, lids.
        nose = rgb(k["nose"])
        flesh = np.broadcast_to(mix(rgb("8f6353"), coat, np.array(0.25)), c1.shape)
        flesh = mix(
            flesh,
            rgb("9a6f60") * (0.8 + 0.3 * wild)[..., None],
            bag * (0.4 if coat.mean() < 0.02 else 0.9),
        )
        mottled = smooth(-0.15, 0.25, c.noise(26, seed + 2, 2)) if g("white") else np.zeros_like(x)
        snout = (
            mix(np.broadcast_to(nose, c1.shape), rgb("241b19"), mottled * 0.75)
            * (1 + 0.15 * wild)[..., None]
        )
        flesh = mix(flesh, snout, np.clip(np.maximum(pad * 1.6, lips), 0, 1))
        flesh = mix(flesh, rgb("15100e"), np.clip(lids * 1.2, 0, 1))
        c1 = mix(
            c1, flesh * (1 + 0.05 * fine)[..., None], np.clip(bare * 0.95, 0, 1) * (horn < 0.5)
        )
        # Horns: pale at the root, black at the tip, ringed; hooves ringed along the ground.
        tip = smooth(0.40, 0.80, on + 0.06 * wild)
        ring = 0.5 + 0.5 * np.sin(on * 74 + 1.5 * wild)
        stuff = mix(np.broadcast_to(rgb("7d7263"), c1.shape), rgb("191512"), tip)
        stuff = stuff * (0.80 + 0.22 * ring * smooth(0.45, 0.1, on) + 0.10 * wild)[..., None]
        rows = 0.5 + 0.5 * np.sin(y * 760 + 2.0 * broad + 1.2 * wild)
        hoof = mix(
            np.broadcast_to(rgb("2b2521"), c1.shape),
            rgb("584a3b"),
            0.25 * rows + 0.35 * smooth(0.03, 0.0, y) + 0.2 * wild,
        )
        c1 = mix(c1, np.where((y > 1.0)[..., None], stuff, hoof), smooth(0.4, 0.6, horn))
        c1 *= (0.60 + 0.40 * np.clip(c.open, 0, 1))[..., None]
        sheet = c.picture(c1)
        sheet[-24:, -24:] = 14  # lashes
        return sheet

    # Two at a time: they share nothing but what they read.
    with ThreadPoolExecutor(2) as pool:
        sheets = list(pool.map(sheet_of, range(len(COATS)), COATS.values()))
    rows = [np.hstack(sheets[i : i + ACROSS]) for i in range(0, len(sheets), ACROSS)]
    Image.fromarray(np.vstack(rows)).save(
        os.path.join(folder, "cow_coats.jpg"), quality=88, subsampling=0
    )

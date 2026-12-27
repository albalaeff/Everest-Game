"""The coats of Kathmandu's street dogs: sandy, black and tan, patched, pale, brindled."""

import os

import numpy as np
from coat import Canvas, mix, rgb, smooth
from PIL import Image

# coat, along the back, pale parts, dark points, white; how far each goes; patches of white; ticks.
COATS = dict(
    sand=dict(
        coat="a58258", back="7a5a3a", pale="d2bd9c", dark="2a201a", saddle=0.6, mask=0.55, chest=0.6
    ),
    black=dict(
        coat="211d1a", back="161311", pale="a07448", dark="0f0d0c", saddle=0.5, points=1, chest=0.9
    ),
    pied=dict(
        coat="80593a",
        back="5b3f2a",
        pale="d4c2a4",
        dark="261b15",
        white=0.50,
        socks=1,
        chest=1,
        blaze=1,
    ),
    cream=dict(coat="c4b08e", back="ab926c", pale="dfd4bf", dark="4f3e30", saddle=0.5),
    brown=dict(
        coat="553d2b",
        back="35251a",
        pale="8b6a4a",
        dark="19120e",
        saddle=0.6,
        socks=0.7,
        chest=1,
        blaze=0.7,
    ),
    sable=dict(
        coat="86735a", back="332c27", pale="c6b699", dark="181412", saddle=0.95, mask=0.9, grizzle=1
    ),
    brindle=dict(
        coat="6b4d34", back="4a3524", pale="ab8d68", dark="19130f", stripes=1, mask=0.8, chest=0.8
    ),
    magpie=dict(
        coat="221e1b",
        back="171412",
        pale="3a332d",
        dark="110f0e",
        white=0.58,
        socks=1,
        chest=1,
        blaze=1,
    ),
)


def paint(folder, h, bones, comb, grow, bare, open_, size=1024):
    index = {b[0]: i for i, b in enumerate(bones)}
    limb = lambda *names: sum(h.w[:, index[n + s]] for n in names for s in "RL")  # noqa: B023
    head = h.w[:, index["Head"]] + h.w[:, index["Jaw"]] + limb("Lip", "LidUp", "LidLow")
    ears = limb("Ear1", "Ear2", "Ear3")
    tail = sum(h.w[:, index[f"Tail{i}"]] for i in range(1, 8))
    kinds = [(h.kind == k).astype(float) for k in (2, 6)]
    c = Canvas(size, h, comb, open_, np.c_[grow, bare, head, ears, tail, kinds[0], kinds[1]])
    long_, bare, head, ears, tail, nose, _ = np.moveaxis(c.extra, -1, 0)
    # Ahead, up and out from the middle.
    x, z, y = -c.at[..., 2], c.at[..., 1], np.abs(c.at[..., 0])
    fine, thick, lock = c.streaks(9, 1), c.streaks(16, 2, 2), c.streaks(26, 3, 4)
    wild, broad = c.noise(24, 5), c.noise(7, 9)
    ragged = 0.35 * thick + 0.5 * lock
    down = -c.n[..., 1]
    legs = smooth(0.30, 0.22, z)
    sheets = []
    for i, k in enumerate(COATS.values()):
        g = lambda n: k.get(n, 0.0)  # noqa: B023
        seed = 31 + 7 * i
        coat, back, pale, dark = (rgb(k[n]) for n in ("coat", "back", "pale", "dark"))
        c1 = np.broadcast_to(coat, c.at.shape).copy()
        c1 = mix(c1, coat * 0.72, smooth(-0.2, 0.9, broad + 0.25 * ragged) * 0.5)
        # Darker along the spine, the neck and the top of the tail.
        spine = smooth(
            0.455, 0.545, z + 0.012 * ragged - 0.05 * tail - 0.10 * smooth(0.15, 0.24, x)
        )
        spine = np.maximum(spine * (1 - head), tail * smooth(0.2, -0.7, down))
        c1 = mix(c1, back, spine * g("saddle") * (0.85 + 0.15 * wild))
        # Paler underneath, inside the legs, behind the thighs, under the tail and at the throat.
        under = smooth(0.35, 0.95, down + 0.10 * ragged) * (1 - legs) * (z < 0.52)
        inside = smooth(0.35, 0.85, -np.sign(c.at[..., 0]) * c.n[..., 0]) * (z < 0.42) * (1 - head)
        behind = smooth(0.5, 0.9, c.n[..., 2]) * (x < -0.30) * (z > 0.25)
        c1 = mix(
            c1,
            pale,
            np.maximum(np.maximum(under, inside * 0.7), behind * 0.55) * (0.75 + 0.1 * ragged),
        )
        cheek = head * smooth(0.668, 0.640, z + 0.006 * ragged) * smooth(0.30, 0.36, x)
        c1 = mix(c1, pale, cheek * (0.25 if g("mask") else 0.65))
        if g("points"):
            # Tan: over the eyes, on the cheeks and muzzle, two spots on the chest, the lower legs.
            brow = np.exp(
                -(
                    ((x - 0.372) / 0.008) ** 2
                    + ((y - 0.021) / 0.007) ** 2
                    + ((z - 0.7235) / 0.006) ** 2
                )
                * 0.7
            )
            muzzle = (
                head
                * smooth(0.672, 0.655, z + 0.05 * (0.40 - x) + 0.004 * ragged)
                * smooth(0.325, 0.35, x)
            )
            bib = np.exp(
                -(((x - 0.225) / 0.03) ** 2 + ((y - 0.040) / 0.016) ** 2 + ((z - 0.41) / 0.03) ** 2)
            )
            shins = smooth(0.24, 0.13, z + 0.02 * ragged) * (
                1 - 0.65 * smooth(0.2, 0.9, c.n[..., 1] - c.n[..., 2])
            )
            c1 = mix(
                c1, pale, np.clip(brow * 1.3 + muzzle + bib + shins * 0.95 + under * 0.5, 0, 1)
            )
        if g("grizzle"):
            c1 = mix(
                c1,
                dark,
                smooth(0.2, 1.6, thick + 0.6 * lock) * (0.35 + 0.65 * spine) * (1 - under) * 0.7,
            )
            c1 = mix(c1, pale, smooth(0.9, 2.0, -thick) * 0.35 * (1 - under))
        if g("stripes"):
            bend = c.noise(9, seed, 3) * 0.09
            wave = np.sin(
                (x * 1.1 + 0.5 * z * smooth(0.3, 0.55, z) + bend) * 270 * (1 - 0.3 * head)
            )
            wave = 0.8 * wave + 0.8 * ragged + 2.4 * c.noise(15, seed + 5, 2)
            c1 = mix(
                c1, dark, smooth(-0.5, 2.1, wave) * 0.62 * (1 - under * 0.7) * (1 - 0.5 * legs)
            )
        if g("mask"):
            face = head * smooth(0.352, 0.40, x + 0.006 * ragged)
            face = np.maximum(
                face,
                head * np.exp(-(((x - 0.362) / 0.014) ** 2 + ((z - 0.704) / 0.012) ** 2)) * 0.7,
            )
            c1 = mix(c1, dark, face * g("mask"))
        c1 = mix(
            c1, dark, ears * smooth(0.752, 0.80, z + 0.01 * ragged) * (0.55 if g("coat") else 0.45)
        )
        c1 = mix(c1, dark, smooth(-0.62, -0.72, x + 0.02 * ragged) * tail * 0.55)
        # White: patches with ragged edges, a blaze, a bib, socks.
        milk = rgb("dcd2c0")
        w = np.zeros_like(x)
        if g("white"):
            blot = (
                c.noise(5.2, seed + 3, 2)
                + 0.10 * wild
                + 0.035 * ragged
                + 0.55 * (z < 0.36)
                - 0.25 * spine
                - 1.0 * head
            )
            w = smooth(-0.03, 0.03, blot - (0.5 - g("white")) * 1.4)
        if g("socks"):
            w = np.maximum(
                w, smooth(-0.012, 0.012, 0.10 * g("socks") + 0.035 * broad + 0.008 * ragged - z)
            )
        if g("chest"):
            bib = np.hypot(y / 0.045, (z - 0.42) / 0.10) + 0.10 * ragged + 0.25 * broad
            w = np.maximum(w, smooth(1.08, 0.92, bib) * smooth(0.10, 0.16, x) * g("chest"))
        if g("blaze"):
            strip = 0.0075 + 0.012 * smooth(0.40, 0.43, x) + 0.004 * broad + 0.0012 * ragged
            w = np.maximum(
                w,
                smooth(0.0015, -0.0015, y - strip * g("blaze"))
                * head
                * smooth(0.345, 0.36, x)
                * (z > 0.655),
            )
            w = np.maximum(w, smooth(0.42, 0.435, x + 0.003 * ragged) * head * (g("blaze") >= 1))
        c1 = mix(c1, milk, w)
        # Every hair is a little lighter or darker than the next, and gaps between locks are dark.
        # (White ones show it less.)
        shade = 1 + 0.10 * fine + 0.08 * thick + 0.07 * lock * smooth(0.004, 0.018, long_)
        c1 = c1 * (1 + (np.clip(shade, 0.45, 1.7) - 1) * (1 - 0.5 * w))[..., None]
        # The street on its feet, its belly and its elbows.
        dust = smooth(0.16, 0.0, z) * (0.35 + 0.4 * wild)
        c1 = mix(c1, rgb("6f6151"), np.clip(dust, 0, 0.4))
        # Skin where the hair is thin: the ears' insides, the lips, the lids' rims.
        flesh = mix(
            np.broadcast_to(rgb("8a5e4e"), c1.shape),
            rgb("2a1e1a"),
            0.25 + 0.5 * (coat.mean() < 0.05) + 0.4 * wild,
        )
        rims = np.maximum(smooth(0.6, 0.95, bare) * head * (1 - ears), 0)
        flesh = mix(flesh, rgb("1a1412"), rims)
        pads = smooth(0.014, 0.008, z)
        flesh = mix(flesh, rgb("201a17"), pads)
        c1 = mix(c1, flesh * (1 + 0.10 * wild + 0.05 * fine)[..., None], bare * 0.92)
        c1 = mix(c1, rgb("17120f") * (1 + 0.25 * wild)[..., None], nose)
        c1 *= (0.62 + 0.38 * np.clip(c.open, 0, 1))[..., None]
        sheets.append(c.picture(c1))
    # All of them on one sheet, four across, for Godot to cut into layers.
    rows = [np.hstack(sheets[i : i + 4]) for i in range(0, len(sheets), 4)]
    Image.fromarray(np.vstack(rows)).save(
        os.path.join(folder, "dog_coats.jpg"), quality=90, subsampling=0
    )

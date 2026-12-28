"""Paint Rudi's Blenheim markings on his skinned spaniel mesh.

Work in the original dog's millimetres for the markings, so reshaping the skull
or extending an ear does not move a spot to a different part of the skin.
The light, waves and direction of individual hairs follow the finished shape.
"""

import os

import numpy as np
from coat import Canvas, mix, rgb, smooth
from hide import KINDS
from PIL import Image


def paint(folder, h, bones, comb, grow, bare, open_, original, size=2048):
    index = {b[0]: i for i, b in enumerate(bones)}
    ears = sum(h.w[:, index[f"Ear{i}{s}"]] for i in range(1, 4) for s in "RL")
    tail = sum(h.w[:, index[f"Tail{i}"]] for i in range(1, 8))
    c = Canvas(
        size, h, comb, open_, np.c_[original, grow, bare, ears, tail, h.kind == KINDS["nose"]]
    )
    side, z, back, length, bare, ear, plume, nose = np.moveaxis(c.extra, -1, 0)
    x, z, side = -1000 * back, 1000 * z, 1000 * side
    out = np.abs(side)
    # Keep the 2K intermediate layers in the same precision as the canvas.
    step = lambda a, b, v: smooth(a, b, v).astype(np.float32)
    dye = lambda code: rgb(code).astype(np.float32)
    fine = c.streaks(13, 741)
    strand = c.streaks(29, 742, 2)
    lock = c.streaks(44, 743, 5)
    fleck = c.noise(41, 117)
    bloom = c.noise(8, 53)
    fringe = 0.26 * fine + 0.36 * strand + 0.38 * lock
    # Ragged edges taper along the hair. Most of the variation is continuous
    # across UV islands, only the last few hairs stray across the line.
    drift = 18 * bloom + 6 * fleck + 4 * fringe
    flank = x + 0.16 * side + drift
    # A cape over the shoulder, a break, then the broad middle patch. A narrow
    # white notch runs partway down the side from the top of that patch.
    cape = np.minimum(flank - 93 + 0.22 * (z - 511), 212 - flank - 0.22 * (z - 505))
    cape = np.minimum(cape, z - 433 + 0.11 * side + drift)
    saddle = np.minimum(flank + 215 - 0.11 * (z - 463), 53 - flank + 0.13 * (z - 487))
    notch = np.abs(flank + 82 + 0.39 * (z - 530)) - 0.14 * (z - 462 + 0.39 * side)
    saddle = np.minimum(saddle, notch)
    saddle = np.minimum(saddle, z - 352 + 24 * np.sin(0.035 * x) + drift)
    rump = np.minimum(-265 - flank + 0.19 * (469 - z), z - 263 + drift)
    patch = step(-5, 5, np.maximum(np.maximum(cape, saddle), rump))
    # The tail has chestnut roots and a white flag. Hind stockings are higher
    # on the inside. The underside of the breast and both forelegs stay white.
    patch *= step(17, 49, out + 0.68 * (z - 422))
    patch = np.where(plume > 0.4, step(-460, -432, x + drift), patch)

    # White down the forehead, narrow between the eyes and wide again over
    # the stop. The blaze leans slightly towards his right at the crown.
    centre = 1.9 * np.sin((z - 713) * 0.112) + 1.6 * step(720, 744, z) + 1.3 * fleck
    width = 4.8 + 8.4 * step(709, 741, z + 0.26 * side) + 5.1 * step(708, 685, z)
    blaze = width - np.abs(side - centre) + 1.95 * fringe
    muzzle = x - 388 - 0.58 * (z - 672) - 0.54 * out + 3.1 * fringe + 4.3 * fleck
    chin = np.minimum(635 - z, x - 382 + 2 * fringe)
    white = step(-2.2, 2.3, np.maximum(np.maximum(blaze, muzzle), chin))
    face = step(244, 266, x + 3 * fringe) * step(588, 626, z - 0.45 * out)
    patch = patch * (1 - face) + face * (1 - white)
    # One small rusty tick on the right whisker pad.
    dot = np.hypot((x - 431) / 5.0, (z - 656) / 3.5)
    dust = np.hypot((x - 448) / 3.8, (z - 672 + 0.3 * (x - 448)) / 2.5)
    tick = step(1.35, 0.43, dot + 0.33 * fringe) * step(10, 21, side)
    tick += 0.48 * step(1.4, 0.28, dust + 0.42 * strand) * step(7, 16, side)
    ear = step(0.04, 0.70, ear)
    patch = np.maximum(np.maximum(patch, tick * 0.92), ear)

    # Chestnut changes from deeper russet on the back and cheek to amber
    # above each eye. The narrow dark rim fades into the surrounding hair.
    russet = mix(dye("a4481c"), dye("c77032"), 0.49 + 0.46 * bloom + 0.22 * fleck)
    russet = mix(russet, dye("743516"), 0.38 * step(465, 552, z) * (1 - face) * (1 - ear))
    orbit = np.sqrt(((x - 368) / 15) ** 2 + ((out - 30) / 17) ** 2 + ((z - 705) / 13) ** 2)
    brow = np.hypot((x - 363) / 13, (z - 724 + 0.23 * (out - 26)) / 7.4)
    brow = np.hypot(brow, (out - 24) / 16)
    russet = mix(russet, dye("e39549"), step(1.88, 0.27, brow + 0.25 * strand) * 0.72)
    russet = mix(russet, dye("72351b"), step(1.35, 0.73, orbit + 0.18 * fringe))
    russet = mix(russet, dye("261915"), step(0.95, 0.64, orbit + 0.13 * fine))
    # Honey tips, dark roots and long, loose waves on the falling ears.
    curl = np.sin(0.31 * (x - 295) + 1.8 * np.sin(z * 0.20 + side * 0.19) + 2 * bloom)
    wave = 0.46 * lock + 0.27 * strand + 0.14 * fine + 0.60 * fleck + 0.26 * curl
    ends = step(711, 794, z + 8 * wave)
    copper = mix(dye("853816"), dye("d89056"), 0.18 + 0.56 * ends + 0.25 * wave)
    copper = mix(copper, dye("f1bd89"), step(0.37, 1.5, wave) * (0.24 + 0.48 * ends))
    russet = mix(russet, copper, ear)
    milk = mix(dye("fbf8f0"), dye("d8c5a9"), 0.13 + 0.18 * bloom + 0.31 * step(81, 2, z))
    # A soft grey shadow just below the nose, warm hair around the mouth.
    muzzle_hair = step(429, 453, x) * step(667, 652, z)
    silver = step(14, 2, out + 2.8 * fringe) * muzzle_hair
    milk = mix(milk, dye("887d78"), silver * 0.64)
    # The centre part fades into pale, downward-growing hairs above the lip.
    cleft = step(3.4, 0.5, out + fringe) * muzzle_hair * step(636, 654, z)
    milk = mix(milk, dye("574845"), cleft * 0.43)
    down = step(638, 629, z + 1.7 * fringe) * step(382, 420, x) * step(17, 4, out)
    milk = mix(milk, dye("d29c8d"), down * (0.69 + 0.12 * fleck))
    colour = mix(milk, russet, patch)
    long_hair = step(0.009, 0.048, length)
    tone = 0.072 * fine + 0.085 * strand + (0.055 + 0.075 * long_hair) * lock
    colour *= (1 + np.clip(tone, -0.54, 0.80) * (0.58 + 0.42 * patch))[..., None]

    # Lid and lip edges, warm pads and the damp charcoal nose. Eye glints
    # and the texture of the nose itself come from the shared animal shader.
    skin = mix(dye("221813"), dye("875146"), ear * 0.65 + 0.20 * fleck)
    skin = mix(skin, dye("68413b"), step(15, 6, z) * (0.71 + 0.42 * fleck))
    # A muted brown lip rim with warmer skin just inside the chin.
    lip = step(382, 411, x) * step(655, 639, z)
    skin = mix(skin, mix(dye("362220"), dye("72453e"), down), lip)
    skin = mix(skin, dye("100e10"), step(1.3, 0.75, orbit))
    colour = mix(colour, skin, bare)
    colour = mix(colour, dye("19171a") * (1 + 0.30 * fleck)[..., None], nose)
    colour *= (0.63 + 0.37 * np.clip(c.open, 0, 1))[..., None]
    Image.fromarray(c.picture(colour)).save(
        os.path.join(folder, "rudi_coats.jpg"), quality=96, subsampling=0
    )

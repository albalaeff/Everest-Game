"""Paint the front/back pairs for Kathmandu shelves. Use Pillow with RAQM and the game's fonts."""

import math
import random
import sys
from functools import lru_cache
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, features

FONTS = Path(__file__).resolve().parents[2] / "fonts"
PAPER = "#ffefc7"
GILT = "#eeb85c"
BLACK = "#272023"
# Family, English, Nepali, colour, package quantity, ornament.
# Order is shared with ShopParcels.gd. The caddies use 4 and 7.
GOODS = (
    ("R I D G E", "WOOL LINERS", "ऊनी पन्जा", "#313553", "1 PAIR", "yarn"),
    ("S U M M I T", "SEAL KIT", "जगेडा सामान", "#14517a", "4 RINGS", "rings"),
    ("A S O N", "CARDAMOM", "अलैँची", "#295645", "50 g", "sprig"),
    ("C O U R T Y A R D", "INCENSE", "धूप", "#913831", "24 CONES", "smoke"),
    ("I L A M", "GOLDEN TIPS", "सुनौलो चिया", "#124e42", "80 g", "sprig"),
    ("K H A J A", "MOMO MASALA", "मोमो मसला", "#9f3821", "60 g", "peppers"),
    ("C H I Y A", "MASALA TEA", "मसला चिया", "#794030", "100 g", "cup"),
    ("I L A M", "GREEN TEA", "हरियो चिया", "#50662c", "80 g", "sprig"),
    ("A S A N", "COTTON WRAP", "सुती सल", "#813850", "1 PIECE", "yarn"),
    ("S E W A", "DRESSINGS", "पट्टी", "#176665", "10 PIECES", "cross"),
    ("S A J H A", "USB CABLE", "चार्जिङ तार", "#22466e", "1.5 m", "cord"),
    ("P A S A L", "SHAVE SOAP", "साबुन", "#174749", "100 g", "comb"),
    ("S I Y O", "SEWING SET", "सियो धागो", "#61294c", "12 COLOURS", "yarn"),
    ("B A Z A R", "MEAT MASALA", "मासु मसला", "#812922", "80 g", "peppers"),
    ("M A R P H A", "DRIED APPLE", "सुकेको स्याउ", "#8c3927", "150 g", "fruit"),
    ("M I T H A I", "PEDA", "पेडा", "#a24528", "6 PIECES", "sweets"),
    ("L O K T A", "NOTE CARDS", "शुभकामना कार्ड", "#793350", "8 CARDS", "paper"),
    ("T H I M I", "CLAY LAMPS", "माटोको दियो", "#923b25", "2 PIECES", "lamp"),
    ("L O K T A", "ENVELOPES", "खाम", "#175868", "10 PIECES", "paper"),
    ("K H A J A", "CHIURA", "चिउरा", "#9c4819", "150 g", "grain"),
    ("P A L P A", "SPICE CUPS", "मसला कचौरा", "#713928", "3 PIECES", "bowls"),
    ("H I L L", "ARABICA", "कफी", "#4c2927", "200 g", "coffee"),
    ("A S O N", "TURMERIC", "बेसार", "#953917", "75 g", "grain"),
    ("I L A M", "BLACK TEA", "कालो चिया", "#42203a", "100 g", "cup"),
)


# Keep a consistent maker's mark across the range, including both Ilam tins.
# Brand, English product name, Devanagari product name.
FACES = {
    "RIDGE": ("ArchivoBlack", "Overpass", "Khand"),
    "SUMMIT": ("Overpass", "Khand", "Mukta"),
    "ASON": ("YatraOne", "Khand", "YatraOne"),
    "COURTYARD": ("Laila", "YatraOne", "Laila"),
    "ILAM": ("Laila", "Laila", "YatraOne"),
    "KHAJA": ("Mukta", "ArchivoBlack", "Mukta"),
    "CHIYA": ("YatraOne", "Laila", "YatraOne"),
    "ASAN": ("Kalam", "Laila", "Kalam"),
    "SEWA": ("Overpass", "Mukta", "Mukta"),
    "SAJHA": ("ArchivoBlack", "Overpass", "Khand"),
    "PASAL": ("Khand", "YatraOne", "Khand"),
    "SIYO": ("Laila", "Kalam", "Laila"),
    "BAZAR": ("YatraOne", "ArchivoBlack", "Khand"),
    "MARPHA": ("Kalam", "Kalam", "Mukta"),
    "MITHAI": ("YatraOne", "Laila", "YatraOne"),
    "LOKTA": ("Kalam", "YatraOne", "Kalam"),
    "THIMI": ("Khand", "Laila", "Laila"),
    "PALPA": ("Laila", "Khand", "Khand"),
    "HILL": ("ArchivoBlack", "YatraOne", "Mukta"),
}


@lru_cache(maxsize=96)
def font(size, name, weight):
    f = ImageFont.truetype(str(FONTS / (name + ".ttf")), size)
    try:
        axes = f.get_variation_axes()
    except OSError:  # static cut
        axes = []
    if axes:
        f.set_variation_by_axes(
            [weight if ax["name"] == b"Weight" else ax["default"] for ax in axes]
        )
    return f


def type_line(d, y, caption, size, colour, weight=620, face="Overpass"):
    f = font(size, face, weight)
    while d.textlength(caption, font=f) > 425:
        size -= 1
        f = font(size, face, weight)
    # Centre the ink itself. Laila's headline and Kalam's descenders have
    # different bearings, and the top edge of the emblem is only 21 px away.
    left, top, right, bottom = d.textbbox((0, 0), caption, font=f)
    d.text((256 - (left + right) // 2, y - (top + bottom) // 2), caption, fill=colour, font=f)


def medallion(d, kind, ink):
    # Hand-cut lines in a circular woodblock. A small family-specific silhouette
    # sits above the hill bands. All dimensions are pixels at print resolution.
    def disc(x, y, r, c):
        d.ellipse((x - r, y - r, x + r, y + r), fill=c)

    def tile(cx, cy, a, b, theta, c):
        cs, sn = math.cos(theta), math.sin(theta)
        p = []
        for i in range(56):
            x, y = a * math.cos(i * math.pi / 28), b * math.sin(i * math.pi / 28)
            p.append((cx + x * cs - y * sn, cy + x * sn + y * cs))
        d.polygon(p, c)

    if kind in ("cord", "rings", "cross"):
        d.rounded_rectangle((152, 180, 360, 388), radius=16, fill=PAPER, outline=ink, width=8)
    else:
        disc(256, 284, 104, GILT)
        disc(256, 284, 100, ink)
        disc(256, 284, 95, PAPER)
        for i in range(48):
            a = i * math.pi / 24
            disc(256 + 98 * math.cos(a), 284 + 98 * math.sin(a), 2, GILT)
    for i in range(11):
        y = 330 + 4 * i
        dx = math.sqrt(95**2 - (y - 284) ** 2)
        d.line((256 - dx, y, 256 + dx, y), fill=GILT, width=2)

    def line(points, w=5, c=ink):
        d.line(points, fill=c, width=w, joint="curve")

    if kind in ("sprig", "grain", "peppers", "coffee", "fruit"):
        line([(226, 342), (246, 290), (259, 259), (292, 223)])
        if kind in ("sprig", "grain"):
            for i in range(7):
                s = (-1) ** i
                x, y = 236 + 6 * i, 311 - 14 * i
                tile(x + 25 * s, y - 15, 34 if kind == "sprig" else 24, 12, -s * 0.57, ink)
                line([(x + 6 * s, y - 4), (x + 42 * s, y - 26)], 2, GILT)
        elif kind == "fruit":
            for s in (-1, 1):
                tile(256 + s * 20, 288, 38, 55, s * 0.21, ink)
            tile(246, 236, 27, 10, 0.4, ink)
            d.arc((211, 249, 265, 333), 169, 248, fill=PAPER, width=5)
        elif kind == "coffee":
            for x, y in [(228, 276), (275, 310), (286, 249)]:
                tile(x, y, 21, 32, 0.42, ink)
                line([(x + 10, y - 23), (x - 1, y), (x + 1, y + 6), (x - 10, y + 22)], 3, GILT)
        else:
            for x, y in [(223, 254), (274, 237)]:
                line([(x, y), (x - 11, y - 18)], 6)
                d.polygon(
                    [
                        (x - 21, y + 7),
                        (x - 5, y - 3),
                        (x + 17, y + 3),
                        (x + 20, y + 45),
                        (x + 44, y + 86),
                        (x + 6, y + 62),
                    ],
                    ink,
                )
                line([(x - 11, y + 10), (x + 7, y + 50)], 3, GILT)
    elif kind in ("cup", "bowls", "lamp", "sweets", "smoke"):
        if kind == "sweets":
            for x, y in [(256, 251), (226, 281), (286, 281)]:
                disc(x, y, 27, ink)
                disc(x, y, 21, GILT)
                tile(x, y, 11, 5, -0.6, ink)
        if kind == "lamp":
            tile(256, 258, 17, 34, 0.25, ink)
            tile(256, 268, 8, 23, 0.18, GILT)
        if kind in ("cup", "smoke"):
            for x in [232, 255, 278]:
                line([(x + 6 * math.sin(i * 0.28), 273 - i * 1.8) for i in range(31)], 4)
        if kind == "cup":
            d.ellipse((286, 281, 330, 319), outline=ink, width=8)
        for j in range(3 if kind == "bowls" else 1):
            y = 288 - 24 * j
            d.chord((196, y - 51, 316, y + 48), 0, 180, fill=ink)
            d.ellipse((196, y - 5, 316, y + 6), fill=GILT, outline=ink, width=3)
        line([(201, 338), (311, 338)], 7)
    elif kind == "yarn":
        disc(250, 289, 52, ink)
        for i in range(7):
            d.arc((196 + i * 6, 241, 308 + i * 4, 364), 207, 277, fill=GILT, width=3)
            d.arc((169, 174 + i * 7, 304, 300 + i * 5), 18, 90, fill=GILT, width=3)
        line([(221, 327), (302, 219)], 6)
        disc(302, 219, 7, ink)
    elif kind == "cross":
        for a in (-0.72, 0.72):
            tile(256, 283, 82, 24, a, ink)
        disc(256, 283, 18, GILT)
        for i in range(3):
            for j in range(3):
                disc(249 + i * 7, 276 + j * 7, 2, ink)
    elif kind == "paper":
        for j in range(3):
            x, y = 205 - 5 * j, 229 + 14 * j
            d.rectangle((x, y, x + 117, y + 82), fill=PAPER, outline=ink, width=5)
            line([(x, y), (x + 57, y + 50), (x + 117, y)], 4)
        disc(253, 305, 12, GILT)
    elif kind == "comb":
        d.rounded_rectangle((201, 253, 311, 327), radius=10, fill=ink)
        for i in range(12):
            line([(213 + i * 8, 274), (213 + i * 8, 329)], 4, PAPER)
    else:
        for i in range(4):
            r = 32 + i * 8
            d.ellipse((256 - r, 284 - r, 256 + r, 284 + r), outline=ink, width=5)
        if kind == "cord":
            for x in (215, 294):
                line([(x, 245), (x, 221)], 6)
                d.rectangle((x - 9, 214, x + 9, 231), fill=ink)


def panel(index, reverse):
    brand, name, title, ink, amount, kind = GOODS[index]
    maker = brand.replace(" ", "")
    logo, latin, nepali = FACES[maker]
    technical = maker in ("RIDGE", "SUMMIT", "SEWA", "SAJHA")
    if latin in ("Laila", "Kalam", "YatraOne"):
        name = name.title()
    rng = random.Random(655 + index)
    base = Image.new("RGB", (512, 640), ink)
    d = ImageDraw.Draw(base)
    tea = maker in ("ILAM", "CHIYA", "HILL")
    paper = maker in ("LOKTA", "SIYO", "ASAN", "THIMI")
    provisions = maker in ("KHAJA", "BAZAR", "MARPHA", "ASON")
    if technical:
        # Folded retail carton. Keep the model spec larger than the brand.
        d.rectangle((0, 0, 511, 114), fill="#f6f7ef")
        d.rectangle((0, 114, 511, 122), fill="#80dacc")
        type_line(d, 65, maker, 56, ink, 820, logo)
        for x in range(-24, 540, 32):
            d.polygon([(x, 579), (x+13, 579), (x+42, 616), (x+29, 616)], "#80dacc")
        if not reverse:
            d.rectangle((0, 251, 511, 314), fill="#d1e1e1")
            type_line(d, 150, title, 34, PAPER, 700, nepali)
            type_line(d, 427, name, 66, "#ffffff", 850, latin)
            type_line(d, 514, amount, 37, "#80dacc", 700, "RobotoMono")
    elif paper:
        # A two-ink wrap printed on uneven buff stock.
        d.rectangle((0, 0, 511, 639), fill="#f4d7aa")
        for _ in range(2100):
            x, y = rng.randrange(512), rng.randrange(640)
            d.line((x, y, x+2, y+1), "#e8c697")
        for x in (36, 476):
            d.line((x, 16, x, 625), ink, 3)
            for y in range(13, 640, 23):
                d.ellipse((x-5, y, x+5, y+10), fill=ink)
        type_line(d, 81, maker.title(), 70, ink, 700, logo)
        if not reverse:
            type_line(d, 146, title, 35, ink, 710, nepali)
            type_line(d, 418, name, 51, ink, 760, latin)
            d.rectangle((120, 455, 392, 512), fill=ink)
            type_line(d, 482, amount, 31, PAPER, 680)
        type_line(d, 566, "Kathmandu, Nepal", 32, ink, 680, "Kalam")
    elif tea:
        # A foil-stamped landscape spanning the tin, with the blend above it.
        for y in (23, 581, 591):
            d.line((0, y, 511, y), GILT, 4)
        type_line(d, 71, brand, 46, GILT, 750, logo)
        if not reverse:
            type_line(d, 137, name, 53, PAPER, 720, latin)
            d.polygon([(0, 309),(75, 242),(103, 255),(150, 205),(300, 331),
                (411, 219),(511, 309),(511, 464),(0, 464)], GILT)
            d.polygon([(0, 370),(110, 280),(224, 346),(388, 279),(511, 354),
                (511, 483),(0, 483)], PAPER)
            type_line(d, 438, title, 44, ink, 750, nepali)
            type_line(d, 535, amount, 30, PAPER, 630)
    elif provisions:
        # Bright heat-sealed packet with a curved contrast band.
        for y in range(10, 42, 8):
            for r in (y, 639-y):
                d.line((0, r, 511, r), GILT, 2)
        type_line(d, 86, maker, 51, PAPER, 770, logo)
        if not reverse:
            d.ellipse((-187, 275, 699, 753), fill=PAPER)
            d.arc((-194, 265, 706, 744), 180, 359, fill=GILT, width=4)
            type_line(d, 144, title, 38, PAPER, 700, nepali)
            type_line(d, 445, name, 65, ink, 845, latin)
            type_line(d, 511, amount, 31, ink, 680)
            type_line(d, 565, "KATHMANDU    •    NEPAL", 22, ink)
    else:
        for y in range(14, 640, 30):
            for x in range(0, 520, 32):
                if (y // 30) % 2:
                    x += 16
                d.polygon([(x, y - 8), (x + 7, y), (x, y + 8), (x - 7, y)], outline=GILT, width=2)
        d.rounded_rectangle((23, 36, 489, 604), radius=33, fill=ink, outline=PAPER, width=4)
        d.rounded_rectangle((31, 44, 481, 596), radius=26, outline=GILT, width=2)
        for y in (111, 542):
            d.line((56, y, 456, y), GILT, 3)
            d.polygon([(235, y), (256, y - 8), (277, y), (256, y + 8)], GILT)
        type_line(d, 81, brand, 36, GILT, 750, logo)
        if not reverse:
            # Three different fronts: full ink, an ivory ticket, or a split belt.
            if index % 3 == 1:
                d.rounded_rectangle((43, 122, 469, 531), radius=22, fill=PAPER)
            if index % 3 == 2:
                d.rectangle((33, 409, 479, 475), fill=PAPER)
            type_line(d, 143, title, 32, ink if index % 3 == 1 else PAPER, 740, nepali)
            type_line(d, 439, name, 51, ink if index % 3 else PAPER, 820, latin)
            type_line(d, 502, amount, 32, ink if index % 3 == 1 else GILT, 650)
            for x in range(70, 451, 30):
                for side in (-1, 1):
                    y = 281 + side * 26 * math.sin(math.pi * x / 60)
                    if abs(x - 256) > 135:
                        d.polygon([(x, y - 10), (x + 7, y), (x, y + 10), (x - 7, y)], GILT)
        type_line(d, 566, "K A T H M A N D U    •    N E P A L", 21, PAPER)
    if not reverse:
        medallion(d, kind, ink)
    else:
        d.rounded_rectangle((48, 125, 464, 520), radius=12, fill=PAPER)
        type_line(d, 174, title, 41, ink, 780, nepali)
        type_line(d, 231, name, 40, BLACK, 750, latin)
        type_line(d, 280, amount, 29, ink)
        d.line((81, 310, 431, 310), ink, 2)
        type_line(d, 343, "Packed in Kathmandu", 27, BLACK)
        type_line(d, 382, f"LOT    KTM   {index + 11} / 07", 24, ink, face="RobotoMono")
        # Fictional inventory bars, not a retail code.
        x = 125
        while x < 386:
            w = rng.randint(2, 6)
            d.rectangle((x, 414, x + w, 465), BLACK)
            x += w + rng.randint(2, 6)
        type_line(d, 488, f"0 1 4    {15743 + index * 148}    {index + 14} 6", 20, BLACK, face="RobotoMono")
    return base


def main():
    assert features.check("raqm"), "Nepali lettering requires text shaping"
    atlas = Image.new("RGB", (4096, 3840))
    for index in range(24):
        for reverse in (0, 1):
            x, y = index % 8 * 512, (index // 8 + reverse * 3) * 640
            atlas.paste(panel(index, reverse), (x, y))
    atlas.save(sys.argv[1], subsampling=0, quality=96, optimize=True)


if __name__ == "__main__":
    main()

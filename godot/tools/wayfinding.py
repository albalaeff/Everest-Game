# /// script
# requires-python = ">=3.12"
# dependencies = ["fonttools==4.59.2", "uharfbuzz==0.51.0"]
# ///
"""uv run godot/tools/wayfinding.py converts the cabinet artwork to outlined SVG.

Dimensions are in atlas pixels. Fit the actual ink after shaping each complete
line. Tracking is for Latin capitals only. Keep the margin around each panel
for the mip chain, matching the rectangles in Wayfinding.cs.
"""

from functools import cache
from pathlib import Path
from xml.sax.saxutils import escape

import uharfbuzz as hb
from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
IVORY = "#fff8e5"
GOLD = "#ffd16a"
NAVY = "#102c46"
WHITE = "#fbfffa"


@cache
def face(family):
    path = ROOT / "fonts" / f"{family}.ttf"
    source = TTFont(path)
    font = hb.Font(hb.Face(path.read_bytes()))
    axes = {"wght": 730} if family == "Overpass" else {}
    font.set_variations(axes)
    return font, source.getGlyphSet(location=axes), source.getGlyphOrder()


def number(n):
    return str(round(n, 2))


def lettering(words, family, x, y, width, height, color=WHITE, tracking=0):
    font, glyphs, order = face(family)
    buf = hb.Buffer()
    buf.add_str(words)
    buf.guess_segment_properties()
    buf.language = "ne" if buf.script == "Deva" else "en"
    hb.shape(font, buf)
    pen = BoundsPen(glyphs)
    line = []
    cursor = 0
    for info, pos in zip(buf.glyph_infos, buf.glyph_positions, strict=True):
        if not info.codepoint:
            raise ValueError(f"Missing glyph in {family} for {words}")
        glyph = glyphs[order[info.codepoint]]
        dx, dy = cursor + pos.x_offset, pos.y_offset
        glyph.draw(TransformPen(pen, (1, 0, 0, 1, dx, dy)))
        line.append((glyph, dx, dy))
        cursor += pos.x_advance + tracking * font.face.upem
    left, bottom, right, top = pen.bounds
    factor = min(width / (right - left), height / (top - bottom))
    ox, oy = x - (left + right) * factor / 2, y + (top + bottom) * factor / 2
    outline = SVGPathPen(glyphs, ntos=number)
    for glyph, dx, dy in line:
        matrix = (factor, 0, 0, -factor, ox + dx * factor, oy - dy * factor)
        glyph.draw(TransformPen(outline, matrix))
    return f'<path fill="{color}" d="{outline.getCommands()}"><title>{escape(words)}</title></path>'


def rect(x, y, w, h, color, radius=0):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{radius}" fill="{color}"/>'


def disk(x, y, r, color):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{color}"/>'


def mark(x, y, d, color, scale=1):
    return f'<path transform="translate({x} {y}) scale({scale})" fill="{color}" d="{d}"/>'


def arrow(x, y, color, scale=1):
    # Blunt shoulders and a straight shaft. The marker never comes from a font.
    return mark(x, y, "M-20 100V-18L-67 28V-27L0-100L67-27V28L20-18V100Z", color, scale)


def plane(x, y, color, scale=1):
    return mark(
        x,
        y,
        "M-89-45L-68-45L-44-19L-14-11L-40-71L-16-68L27 1L76 16"
        "Q99 26 85 35L-9 14L-58 36L-74 32L-44 5L-69-4Z M-90 60H90V72H-90Z",
        color,
        scale,
    )


def panel(name, x, y, w, h, bg, *parts):
    return "\n".join(
        [
            f'<g id="{name}" transform="translate({x} {y})">',
            rect(-8, -8, w + 16, h + 16, bg),
            *parts,
            "</g>",
        ]
    )


def road(inbound):
    ink = "#07533f"
    parts = [
        rect(12, 12, 1996, 336, WHITE, 31),
        rect(21, 21, 1978, 318, ink, 23),
        arrow(154, 180, WHITE, 1.12),
    ]
    if inbound:
        parts.extend(
            [
                lettering("त्रिभुवन अन्तर्राष्ट्रिय विमानस्थल", "Mukta", 978, 108, 1340, 129),
                lettering(
                    "TRIBHUVAN INTERNATIONAL AIRPORT",
                    "Overpass",
                    978,
                    249,
                    1380,
                    100,
                    tracking=0.018,
                ),
                plane(1826, 180, WHITE, 1.31),
            ]
        )
    else:
        parts.append(rect(1032, 68, 9, 224, "#cedfd7"))
        for centre, width, ne, en in [
            (643, 674, "गौशाला", "GAUSHALA"),
            (1510, 815, "नगर केन्द्र", "CITY CENTRE"),
        ]:
            parts.extend(
                [
                    lettering(ne, "Mukta", centre, 108, 660, 127),
                    lettering(en, "Overpass", centre, 249, width, 100, tracking=0.028),
                ]
            )
    for sx in [40, 1980]:
        for sy in [48, 312]:
            parts.extend([disk(sx, sy + 2, 6, "#01352a"), disk(sx, sy, 5, "#acb8aa")])
    return panel(
        "inbound" if inbound else "city", 14, 398 if inbound else 14, 2020, 360, ink, *parts
    )


def directory():
    # An open passport, with a portrait on the left and the entry stamp on the right.
    return panel(
        "passport",
        14,
        784,
        1980,
        192,
        NAVY,
        rect(0, 181, 1980, 7, GOLD),
        mark(57, 36, "M0 0H60L75 8L90 0H150V107H90L75 116L60 107H0Z", IVORY),
        disk(94, 70, 15, NAVY),
        mark(73, 113, "M0 0V-10Q21-40 42-10V0Z", NAVY),
        rect(128, 56, 7, 77, NAVY),
        disk(170, 83, 22, NAVY),
        disk(170, 83, 16, IVORY),
        rect(146, 115, 46, 6, NAVY),
        lettering("अध्यागमन", "Mukta", 606, 90, 666, 123, IVORY),
        rect(989, 36, 4, 114, GOLD),
        lettering("Passport Control", "Overpass", 1485, 96, 858, 112, IVORY),
    )


def transom(exit_door):
    if exit_door:
        art = [
            mark(52, 50, "M0 0H86V15H18V115H45V131H0Z", IVORY),
            disk(140, 77, 14, IVORY),
            mark(
                111,
                96,
                "M0 0L23-4L45 20H69V33H39L26 22L19 44L39 56L51 86H32L23 65L0 54"
                "L-21 86H-42L-14 38L-7 17L-19 20L-28 39H-44L-29 7Z",
                IVORY,
            ),
            lettering("बाहिर", "Mukta", 434, 109, 360, 144, IVORY),
            rect(663, 42, 4, 133, GOLD),
            lettering("Exit", "Overpass", 861, 108, 264, 122, IVORY),
            arrow(1118, 110, IVORY, 0.73),
        ]
    else:
        art = [
            plane(129, 109, IVORY, 0.89),
            lettering("आगमन", "Mukta", 439, 109, 337, 129, IVORY),
            rect(658, 42, 4, 133, GOLD),
            lettering("Arrivals", "Overpass", 923, 109, 440, 120, IVORY),
        ]
    return panel(
        "exit" if exit_door else "arrivals",
        14,
        1000 if exit_door else 1254,
        1240,
        230,
        NAVY,
        rect(0, 218, 1240, 8, GOLD),
        *art,
    )


def lane(n):
    live = n == 3
    tone = "#006448" if live else "#224661"
    led = "#72ffb8" if live else "#ff8670"
    badge = [disk(676, 70, 34, led)]
    if not live:
        badge.append(rect(654, 64, 44, 12, NAVY))
    return panel(
        f"lane-{n}",
        1282,
        1000 + (n - 1) * 162,
        752,
        140,
        "#091929",
        rect(0, 0, 193, 140, tone),
        rect(193, 0, 5, 140, GOLD),
        lettering(f"{n:02d}", "Khand", 96, 70, 154, 108, tracking=0.04),
        lettering("खुला" if live else "बन्द", "Mukta", 412, 39, 310, 57, led),
        lettering("OPEN" if live else "CLOSED", "Overpass", 412, 102, 340, 47, IVORY, 0.1),
        *badge,
    )


def parcels():
    # Parcel twine, folded flaps, a wax seal and the same ochre edge on both faces.
    return panel(
        "parcels",
        14,
        1510,
        1240,
        300,
        "#143e35",
        rect(12, 12, 1216, 276, "#d7ac60", 15),
        rect(18, 18, 1204, 264, "#143e35", 11),
        mark(67, 95, "M0 0L102-44L204 0V116L102 160L0 116Z", "#d39c51"),
        mark(67, 95, "M0 0L102-44L204 0L102 45Z", "#ffdc98"),
        mark(67, 95, "M102 45L204 0V116L102 160Z", "#b7793d"),
        mark(
            67, 95, "M43 19V135L56 140V24L159-19L146-25ZM45-20L57-25L159 19V135L146 141V24Z", IVORY
        ),
        disk(216, 166, 21, "#982e23"),
        disk(216, 166, 10, "#dc5b34"),
        rect(324, 55, 4, 190, "#ddb46c"),
        lettering("पार्सल", "YatraOne", 765, 92, 712, 109, GOLD),
        lettering("PARCELS", "Laila", 765, 211, 775, 83, IVORY, 0.085),
        *[disk(x, y, 6, "#d5b37d") for x in (37, 1203) for y in (38, 262)],
    )


if __name__ == "__main__":
    art = [
        '<svg xmlns="http://www.w3.org/2000/svg" width="2048" height="2048" '
        'viewBox="0 0 2048 2048">',
        road(False),
        road(True),
        directory(),
        transom(True),
        transom(False),
        parcels(),
        *(lane(n) for n in range(1, 6)),
        "</svg>",
    ]
    (ROOT / "textures/wayfinding.svg").write_text(
        "\n".join(art) + "\n", encoding="utf-8", newline="\n"
    )

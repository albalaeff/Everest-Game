# /// script
# requires-python = ">=3.12"
# dependencies = ["fonttools==4.59.2", "uharfbuzz==0.51.0"]
# ///
"""Original shop and lane artwork. Run with uv run godot/tools/counter_print.py.

Each 1024 x 256 cell has a 16 px gutter on all sides. Draw in proportion
to the real object before mapping into the common 992 x 224 print area.
"""

from wayfinding import ROOT, arrow, disk, mark, rect
from wayfinding import lettering as line

PAPER = "#fff2d4"
RED = "#912d24"
BLUE = "#193555"
GOLD = "#efbd64"
TEAL = "#07564c"
INK = "#362327"
WHITE = "#fffdf0"
GREEN = "#1c482d"


class Sheet:
    def __init__(self):
        self.faces = []

    def add(self, name, h, bg, *parts):
        i = len(self.faces)
        x, y = 16 + 1024 * (i % 4), 16 + 256 * (i // 4)
        self.faces.append(
            "\n".join(
                [
                    f'<g id="{name}" transform="translate({x} {y})">',
                    rect(-12, -12, 1016, 248, bg),
                    f'<g transform="scale(1 {224 / h:.8f})">',
                    *parts,
                    "</g></g>",
                ]
            )
        )

    def write(self):
        assert len(self.faces) == 32
        (ROOT / "textures/counter_print.svg").write_text(
            "\n".join(
                [
                    '<svg xmlns="http://www.w3.org/2000/svg" width="4096" height="2048" '
                    'viewBox="0 0 4096 2048">',
                    *self.faces,
                    "</svg>",
                    "",
                ]
            ),
            encoding="utf-8",
            newline="\n",
        )


def eyelet(x, y):
    return disk(x, y, 9, "#534532") + disk(x, y, 7, "#cba164") + disk(x, y, 4, "#31251d")


def lotus(x, y, tint):
    return mark(
        x,
        y,
        "M0 34Q-76 27 -76 -21Q-40 -20 0 34M0 34Q76 27 76 -21Q40 -20 0 34"
        "M0 22Q-33 -6 0 -50Q33 -6 0 22M-32 40H32V46H-32Z",
        tint,
    )


def monastery(sheet):
    # Four sign painters, same approach. Straight ahead along each post's own run.
    for i, (panel, trim, ne, en) in enumerate(
        [
            ("#7b231f", GOLD, "YatraOne", "Overpass"),
            ("#143e52", WHITE, "Mukta", "Khand"),
            ("#f5ce79", "#702324", "Laila", "ArchivoBlack"),
            ("#662321", GOLD, "Mukta", "Laila"),
        ]
    ):
        ink = WHITE if i != 2 else "#3c2226"
        sheet.add(
            "shechen" if not i else f"lane{i}",
            198,
            panel,
            rect(7, 6, 978, 186, trim, 11),
            rect(11, 10, 970, 178, panel, 9),
            arrow(108, 99, ink, 0.54),
            rect(192, 28, 3, 142, trim),
            line("शेचेन गुम्बा", ne, 573, 59, 640, 72, trim),
            line("Shechen Monastery", en, 570, 142, 685, 61, ink, 0.02),
        )
    # No plaque or opaque rectangle. The masonry is the ground for the paint.
    sheet.add(
        "court",
        240,
        "none",
        lotus(100, 120, RED),
        lotus(892, 120, RED),
        line("शेचेन गुम्बा", "YatraOne", 496, 67, 536, 98, RED),
        rect(224, 134, 544, 4, RED),
        line("Shechen Tennyi Dargyeling Monastery", "Laila", 496, 183, 627, 57, INK),
    )


def counters(sheet):
    # Hand-cut paper under two strips of tape on the green collection rail.
    sheet.add(
        "collection",
        158,
        "#fff9df",
        rect(0, 0, 992, 7, TEAL),
        rect(0, 151, 992, 7, TEAL),
        mark(93, 77, "M-18 -48H18V-18H48V18H18V48H-18V18H-48V-18H-18Z", TEAL),
        line("औषधि वितरण", "Mukta", 455, 47, 542, 61, TEAL),
        line("Collection", "Kalam", 456, 113, 567, 58, BLUE),
        rect(751, 28, 3, 101, "#6e9784"),
        mark(868, 82, "M-14 -49H14V9L54 -11V9L0 55L-54 9V-11L-14 9Z", RED),
    )
    # The zero mark, pointer and tray belong to the scales and never indicate a price.
    for i, (bg, ink, hue, face, latin) in enumerate(
        [
            ("#891f26", WHITE, GOLD, "YatraOne", "Khand"),
            ("#f6e5ba", "#571722", "#a33122", "Kalam", "Laila"),
            ("#192f38", WHITE, "#f7b355", "Mukta", "Overpass"),
        ]
    ):
        sheet.add(
            "wrap" if not i else f"wrap{i}",
            282,
            bg,
            rect(12, 12, 968, 258, hue, 21),
            rect(18, 18, 956, 246, bg, 16),
            mark(69, 50, "M0 0H183L158 26H102V46H81V26H25Z", hue),
            disk(161, 158, 73, ink),
            disk(161, 158, 58, bg),
            mark(
                161,
                158,
                "M-4 -52H4V-36H-4ZM-42 -28L-29 -16L-24 -23L-35 -34Z"
                "M42 -28L29 -16L24 -23L35 -34ZM-8 -4L42 15L-6 6Z",
                ink,
            ),
            disk(161, 158, 11, hue),
            rect(75, 223, 172, 12, ink, 5),
            line("तौल र प्याकिङ", face, 584, 93, 568, 115, ink),
            line("Weigh & Wrap", latin, 583, 205, 581, 73, hue, 0.025),
            *[eyelet(x, y) for x in (34, 958) for y in (34, 248)],
        )


def banners(sheet):
    for i, (bg, ink, border, face) in enumerate(
        [
            ("#f9d972", GREEN, RED, "YatraOne"),
            ("#215732", PAPER, "#feaa3c", "Kalam"),
            ("#b73421", WHITE, "#fed575", "Mukta"),
        ]
    ):
        sheet.add(
            f"produce{i}" if i else "produce",
            141,
            bg,
            rect(0, 6, 992, 5, border),
            rect(0, 130, 992, 5, border),
            disk(123, 80, 42, "#733524"),
            disk(122, 77, 40, "#ef592c"),
            mark(
                123, 41, "M0 6Q-25 -23 -46 -13L-5 9L-29 19L4 13L24 30L19 9L45 -4L9 3L14 -22Z", GREEN
            ),
            mark(885, 72, "M-46 41Q-31 -51 44 -51Q60 54 -46 41M-45 42L15 -23L-26 39Z", "#79ae4d"),
            line("ताजा तरकारी", face, 496, 48, 586, 68, ink),
            line("FRESH VEGETABLES", "Overpass", 496, 106, 545, 31, ink, 0.145),
            *[eyelet(x, y) for x in (21, 971) for y in (23, 118)],
        )
    for i, (bg, face) in enumerate([(RED, "ArchivoBlack"), (BLUE, "Overpass"), (GREEN, "Khand")]):
        sheet.add(
            f"fitting{i}" if i else "fitting",
            133,
            bg,
            mark(62, 19, "M0 0H66L91 38L134 54L143 74H0ZM0 80H145V95H0Z", PAPER),
            *[rect(105 + j * 6, 32 + j * 10, 17, 5, bg) for j in range(4)],
            line("जुत्ता", "Mukta", 320, 60, 151, 76, GOLD),
            line("BOOT FITTING", face, 674, 59, 511, 62, WHITE, 0.02),
            *[rect(240 + j * 13, 105, 2, 19 if j % 5 == 0 else 10, GOLD) for j in range(55)],
        )
    for i in range(3):
        sheet.add(
            f"returns{i}",
            192,
            BLUE,
            rect(786, 0, 206, 192, GOLD),
            line(f"0{i + 1}", "Khand", 887, 95, 144, 133, BLUE),
            line("CYLINDER RETURNS", "Overpass", 391, 107, 695, 80, WHITE, 0.022),
            rect(28, 29, 716, 7, "#71c9c0"),
            rect(28, 153, 716, 7, "#71c9c0"),
        )


def traders(sheet):
    sheet.add(
        "drinks",
        228,
        "#b4261e",
        mark(0, 140, "M0 0Q240 105 550 51T992 13V88H0Z", "#f16532"),
        *[
            disk(x, y, r, "#ffcc85")
            for x, y, r in [(65, 114, 24), (105, 51, 14), (913, 76, 25), (942, 134, 9)]
        ],
        line("Cold Drinks", "Kalam", 495, 113, 713, 165, WHITE, 0.015),
    )
    sheet.add(
        "chiya",
        167,
        "#174d43",
        rect(0, 150, 992, 6, GOLD),
        mark(69, 53, "M0 0H114Q118 85 57 85Q0 85 0 0M-11 88H129V95H-11Z", PAPER),
        disk(183, 82, 29, PAPER),
        disk(183, 82, 17, "#174d43"),
        line("चिया", "Kalam", 361, 81, 185, 116, GOLD),
        line("Chiya Pasal", "Laila", 688, 83, 429, 96, PAPER),
    )
    sheet.add(
        "gift",
        214,
        "#762536",
        rect(80, 0, 63, 214, GOLD),
        rect(847, 0, 63, 214, GOLD),
        line("Gift Boxes", "Laila", 496, 104, 582, 119, PAPER),
    )
    motifs = []
    for j in range(23):
        x = j * 44 + 10
        for y in (19, 175):
            motifs += [
                mark(x, y, "M0 -15L21 0L0 15L-21 0Z", "#e1754b"),
                mark(x, y, "M0 -7L10 0L0 7L-10 0Z", PAPER),
            ]
    sheet.add(
        "dhaka", 194, "#512036", *motifs, line("Dhaka Cotton", "YatraOne", 496, 99, 867, 94, PAPER)
    )
    sheet.add(
        "barber",
        195,
        PAPER,
        *[
            mark(x, 0, "M0 0H45L-20 195H-65Z", c)
            for x, c in [(78, RED), (128, BLUE), (895, RED), (945, BLUE)]
        ],
        line("कपाल कटाइ", "YatraOne", 496, 95, 643, 139, INK),
    )
    sheet.add(
        "repair",
        175,
        "#143464",
        rect(49, 16, 86, 147, WHITE, 14),
        rect(56, 33, 72, 105, BLUE),
        disk(94, 150, 7, BLUE),
        mark(68, 37, "M0 0L53 57L30 48L51 97L15 36L37 43Z", GOLD),
        line("मोबाइल मर्मत", "Mukta", 539, 89, 694, 120, WHITE),
        rect(938, 0, 19, 175, GOLD),
    )
    sheet.add(
        "pharmacy",
        234,
        "#00503e",
        disk(121, 117, 85, WHITE),
        mark(121, 117, "M-21 -60H21V-21H60V21H21V60H-21V21H-60V-21H-21Z", TEAL),
        line("औषधि पसल", "Mukta", 594, 83, 676, 114, WHITE),
        line("PHARMACY", "Overpass", 589, 185, 597, 53, "#b5f6de", 0.13),
    )
    sheet.add(
        "bakery",
        112,
        "#fbe5b3",
        rect(0, 8, 992, 3, RED),
        rect(0, 101, 992, 3, RED),
        line("Fresh Bakes", "Kalam", 496, 58, 680, 79, "#763416"),
        disk(154, 55, 9, RED),
        disk(838, 55, 9, RED),
    )
    sheet.add(
        "coffee",
        238,
        "#3e2822",
        mark(66, 130, "M0 0L159 -94L292 0L447 -69L618 0L766 -99L869 0Z", "#75573c"),
        line("NUWAKOT", "Laila", 496, 102, 837, 125, PAPER, 0.09),
        line("NEPAL", "Khand", 496, 199, 357, 42, GOLD, 0.3),
    )
    sheet.add(
        "pickup",
        178,
        "#fff4cc",
        line("Pick up here", "Kalam", 408, 91, 666, 123, BLUE),
        mark(876, 90, "M-14 -54H14V1L50 -25V6L0 54L-50 6V-25L-14 1Z", RED),
    )
    sheet.add(
        "tailor", 187, "#49222f", *motifs, line("Daura Suruwal", "Laila", 496, 93, 802, 95, GOLD)
    )
    sheet.add(
        "rice",
        159,
        "#f2c455",
        line("दाल र चामल", "YatraOne", 496, 77, 704, 112, GREEN),
        *[mark(x, 78, "M0 -43L40 0L0 43L-40 0Z", RED) for x in (83, 909)],
    )
    for name, meat, en, bg, face in [
        ("chicken", "कुखुरा", "Chicken", "#84242c", "Khand"),
        ("chops", "मासु", "Chops", BLUE, "Laila"),
    ]:
        sheet.add(
            name,
            177,
            bg,
            line(meat, "Kalam", 253, 88, 345, 125, PAPER),
            rect(462, 19, 5, 139, GOLD),
            line(en, face, 723, 94, 414, 106, WHITE),
        )


if __name__ == "__main__":
    sheet = Sheet()
    monastery(sheet)
    counters(sheet)
    banners(sheet)
    traders(sheet)
    sheet.write()

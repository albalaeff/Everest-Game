"""Paints one side of the harmika: the eyes, the brows, the mark between them and the numeral one.

Every curve was measured on photographs of the real ones after their repair of 2016
(docs/kathmandu-boudhanath.md), in a grid where a metre is 281 units, x runs to the right and y
down, and the nose stands on x = 1012. The eye on the left was measured and the one on the right is
its reflection, as painted. Don't restyle them: these eyes are sacred.
"""

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter1d

UNIT = 281.0  # to a metre
MIDDLE = 1012.0
WIDE, HIGH = 4096, 2048  # 8 m by 4 m
FOOT = 1085.0  # the grid's y at the bottom of the picture

LID = (6, 45, 92)
RING = (4, 52, 108)
IRIS = (12, 140, 226)
WHITE = (236, 230, 224)
RED = (160, 8, 20)
ORANGE = (221, 66, 8)
BROW = (20, 32, 62)
URNA = (158, 62, 38)
LINE = (168, 10, 28)

_RED_TOP = """204.6,450.2 212.5,452.5 221.5,452.2 235,449.3 248.5,444.1 264.3,437.4 280,430
295.8,422.1
311.5,413.8 327.3,406.6 343,399.8 358.8,392.8 374.5,386.3 388,382.3 402,379.4 420,376.8
450,374.4 480,374 510,376.6 533.8,380 551.8,384 569.8,390.1 590,396.9 608,400.3 626,401.2
644,400.7 662,397.6 680,394 700,390 720.3,385.3 740.5,381.3 760.8,380.6 781,381.3 801.3,384
821.5,389.1 839.5,395.9 859.6,410 872.4,414.8 885.2,424.4 898,438.8 909.2,455.6 918.8,478.8
925.2,499.6 928.9,520.4 928,536"""
_RED_LOW = """923,544 919.8,538 920.1,528.4 918,512.4 913.2,494.8 904.4,472.4 894.8,454.8 882,438.8
866,426.8 850,417.2 839.5,410.5 821.5,403.8 801.3,397.7 781,395.4 760.8,394.8 738.5,396.2
720.5,398.5 702.5,403.2 680,408.8 659.8,412 639.5,414.2 619.3,414.2 601.3,412 581,408.8
560.8,403.6 540.5,398.7 520.3,394.6 500,391.7 478,389.5 448.8,387.9 428.5,388.6 410.5,390.8
392.5,395.3 370,402.1 352,407.5 334,414.9 316,422.8 298,432.2 280,440.3 266.5,447.5 250.8,452
237.3,454.9 223.8,455.8 213.6,454.3"""
_LID_TOP = """196.8,466 212.5,468.4 221.5,467.3 241.8,466 259.8,462.1 280,453.8 298,446.4 316,437.4
334,428.4 352,418.7 370,412.2 392.5,405.2 415,402.1 437.5,400.9 457.8,399.6 478,399.8
500,402.1 520.3,405.4 540.5,408.6 560.8,413.3 581,418.7 601.3,422.1 621.5,424.3 639.5,424.8
659.8,422.3 680,420 702.5,416 720.5,410.4 738.5,408.6 758.8,406.8 788,407 806.8,410 824.4,414
840.4,421.2 859.6,433.2 872.4,442.8 885.2,459.6 896.4,478.8 903.6,498 906.8,518.8 907.6,531.6
906,538"""
_LID_LOW = """899,543 894,538 892.4,525.2 888.4,512.4 882,494.8 874,478.8 864.4,466 853.2,454.8
840.4,444.4
822.8,434.8 806.8,429.5 800.4,427.9 786,424.7 770,423.7 754.3,424.3 738.5,427.3 727.3,430
716,436.3 695.8,440.3 680,443.5 662,446.4 644,447.5 621.5,448.2 601.3,447.1 581,444.8
565.3,439 547.3,431.3 529.3,421.6 512.4,421 500,420.5 478,417.1 457.8,417.1 433,418.7
410.5,421.2 393.6,424.6 379,427.7 361,434 347.5,440.8 334,447.1 316,456.5 298,464.4 280,472.7
271,476.3 259.8,477.4 241.8,478.3 227.1,476.3 212.5,471.8"""
_FOOT = """267.6,476.8 280,482.4 300.3,491.8 320.5,499.9 340.8,508.9 361,517.3 381.3,525.1
401.5,530.8
419.5,535.3 439.8,540.4 460,545.4 478,549.2 500,551.7 520.3,555.1 545,556.6 572,558.2
601.3,559.3 626,559.6 657.5,558.4 680,556.6 702.5,555.1 720.5,552.1 738.5,549.2 758.8,545.4
774.5,539.8 788,533 800.4,529.2 819.6,520.9 840.4,515.3 853.2,514 866,514.8 878.8,518
888.4,522 891.6,526.8"""
_ORANGE = """355.4,439.6 350.2,449.8 348.6,463.3 350.4,476.8 355.4,490.3 361,503.8 370,516.1
379,520.6
401.5,528.5 421.8,534.1 440,539.3 478,547.4 500,549.9 520.3,553.3 549.5,554.8 601.3,557.8
626,557.8 657.5,556 693.5,553.7 720.5,549.9 747.5,544.3 770,537.6 800.4,522 819.6,516.9
840.4,511.1 843.6,510 847.6,504.4 851.6,493.2 854,482 854,470.8 852.9,461.2 850,454"""
_WHITE = """393.6,424.6 385.8,436.3 381.3,449.8 381.3,463.3 384,476.8 390.3,492.5 399.3,508.3
409.4,519.5
421.8,529.6 439.8,538.2 460,544.3 478,547.4 500,549.9 520.3,553.3 549.5,554.8 601.3,557.8
626,557.8 657.5,556 693.5,553.7 720.5,549.9 747.5,544.3 770,537.5 786,529.2 800.4,518.8
813.2,504.4 820.4,493.2 824.4,480.4 825.5,470.8 824.9,458 822,448.4 816.4,438.8 807.6,429.5"""
_BROW = """199,272 230,266 260,262 340,250 420,243 477,239 560,232 612,231 680,238 730,249 780,263
820,277 853,292 880,309 893.5,322.8 911.5,340.8 931.8,361 949.8,383.5 963.3,401.5 976.8,417.3
984.7,433 988,446 986,457 978,465 966,466 957,459 940.8,440.8 925,425 911.5,412.8 898,398
880,382 866.5,372.4 853,364 839.5,355.6 821.5,345.4 801,335.7 781,327.4 760.8,319.6
740.5,311.6 700,299.6 665,290.5 640,287.2 610,286 580,286.8 560,287.6 477,289 390,293.4
309,295 250,287 215,277"""
_URNA = """1012,150 1024,170 1048,196 1074,222 1091,247 1094,270 1084,292 1062,310 1036,319 1012,321
988,319 962,310 940,292 930,270 933,247 950,222 976,196 1000,170"""
_DROP = """1012,186 1020,200 1040,220 1057,240 1062,260 1055,278 1038,289 1012,293 986,289 969,278
962,260 967,240 984,220 1004,200"""
_NOSE = """1016.3,557.2 1045,560.5 1069.6,570.8 1090.1,589.2 1104.5,615.9 1109.8,640.5 1106.5,667.1
1094.2,693.8 1075.8,720.4 1064.3,738.9 1060.2,761.4 1060,795 1057.5,807.5 1051.3,826.3
1045,840 1043.8,855 1044.3,870 1043,885 1040,900 1032.5,910 1025,915.8 1018,917.5 1012.5,915
1005,906.3 998.8,895 992.5,880 987.5,865 983.8,850 981.8,835 980,817.5 978.3,800 974.1,781.9
963,757.3 958.1,736.8 954.8,712.2 947.4,691.7 937.6,671.2 928.2,650.7 926.1,628.2 930.2,609.7
940.5,593.3 956.9,576.9 979.4,564.6 999.9,558.5"""
_CURL = """1006.1,647.4 999.1,645.8 995.4,639.6 997,632.3 1004,626.1 1013,625.3 1023.7,629.4
1031.9,638.4
1034.8,650.7 1031.5,663 1023.7,673.3 1012.2,680.2 1002,682.7 989.7,683.5 977.4,678.6 963,667.9
952.8,654.8 948.2,638.4 949.9,620 956.9,604.8 969.2,591.3 985.6,582.2 1002,579 1016.3,578.5
1034.8,581.8 1053.2,591.3 1069.6,606.4 1080.7,624.1 1085.2,642.5 1082.7,663 1075.8,681.5
1063.5,697.9 1049.1,714.3 1040.9,728.6 1037.2,745 1038.4,765.5 1041,784 1040,792.5
1033.8,807.5 1028.8,822.5 1027,837.5 1026.3,855 1027.5,870 1027.5,880 1023.8,890 1018,895.5
1012.5,886.3 1006.3,871.3 1001.3,856.3 997.5,842.5 995.5,825 996.8,805 996.5,790 993.8,769.6
983.5,753.2 976.5,736.8 973.3,716.3 976.1,702 983.5,689.7 989.7,683.5"""


def points(text):
    return np.array([[float(v) for v in p.split(",")] for p in text.split()])


def smooth(p, closed=True, soft=5.0):
    """An even curve through the measured points, without the hand's tremble in them."""
    n = len(p)
    ends = [(i % n, (i + 1) % n) for i in range(n if closed else n - 1)]
    out = []
    for b, c in ends:
        a = (b - 1) % n if closed else max(b - 1, 0)
        d = (c + 1) % n if closed else min(c + 1, n - 1)
        a, b, c, d = p[a], p[b], p[c], p[d]
        each = max(2, int(np.hypot(*(c - b)) / 1.5))
        t = (np.arange(each) / each)[:, None]
        bend = 2 * a - 5 * b + 4 * c - d
        out.append(0.5 * (2 * b + (c - a) * t + bend * t * t + (3 * b - a - 3 * c + d) * t**3))
    if not closed:
        out.append(p[-1:])
    out = np.vstack(out)
    if closed:
        return gaussian_filter1d(out, soft / 1.5, axis=0, mode="wrap")
    even = gaussian_filter1d(out, soft / 1.5, axis=0, mode="nearest")
    # The ends stay where they were measured.
    near = np.minimum(np.arange(len(out)), np.arange(len(out))[::-1])[:, None]
    keep = np.exp(-((near / 6.0) ** 2))
    return out * keep + even * (1 - keep)


def ridge(above, below):
    """A line of changing width, from its two edges."""
    top, low = smooth(points(above), False), smooth(points(below), False)
    return np.vstack([top, low])


def paint(ground, soft=2):
    """The eyes over a picture of the gilt sheets (HIGH x WIDE x 3, 0 to 1). Returns it with how
    much of it is paint."""
    size = (WIDE * soft, HIGH * soft)
    scale = WIDE / 8 / UNIT * soft

    def there(p):
        q = np.empty_like(p)
        q[:, 0] = (p[:, 0] - MIDDLE) * scale + size[0] / 2
        q[:, 1] = size[1] - (FOOT - p[:, 1]) * scale
        return [tuple(v) for v in q]

    picture = Image.fromarray((np.clip(ground, 0, 1) * 255).astype(np.uint8)).resize(
        size, Image.BILINEAR
    )
    mask = Image.new("L", size, 0)
    draw, cover = ImageDraw.Draw(picture), ImageDraw.Draw(mask)

    def fill(p, colour):
        draw.polygon(there(p), fill=colour)
        cover.polygon(there(p), fill=255)

    def disc(x, y, r):
        a = np.linspace(0, 2 * np.pi, 220, endpoint=False)
        return np.stack([x + r * np.cos(a), y + r * np.sin(a)], 1)

    lid = ridge(_LID_TOP, _LID_LOW)
    # What the lids leave open, and no paint outside it.
    under = points(_LID_LOW)[2:-2]
    opening = np.vstack([smooth(under, False), smooth(points(_FOOT), False)])
    for side in (1, -1):

        def turned(p, side=side):
            return p if side > 0 else np.stack([2 * MIDDLE - p[:, 0], p[:, 1]], 1)

        window = Image.new("L", size, 0)
        ImageDraw.Draw(window).polygon(there(turned(opening)), fill=255)
        eye = Image.new("RGB", size, RED)
        inside = ImageDraw.Draw(eye)

        def up(p):
            """The shape carried on under the lid."""
            first, last = p[0], p[-1]
            rise = [[last[0], 380], [first[0], 380]]
            return np.vstack([smooth(p, False), rise])

        for shape, colour in (
            (up(points(_ORANGE)), ORANGE),
            (up(points(_WHITE)), WHITE),
        ):
            inside.polygon(there(turned(shape)), fill=colour)
        iris = eye.copy()
        gaze = ImageDraw.Draw(iris)
        for r, y, colour in ((115, 463, RING), (79, 465, IRIS), (43, 467, RING)):
            gaze.polygon(there(turned(disc(621, y, r))), fill=colour)
        # The iris lies on the white only: the thin red line of the lower lid stays in front of it.
        white = Image.new("L", size, 0)
        ImageDraw.Draw(white).polygon(there(turned(up(points(_WHITE)))), fill=255)
        eye.paste(iris, (0, 0), white)
        picture.paste(eye, (0, 0), window)
        mask.paste(255, (0, 0), window)
        fill(turned(lid), LID)
        fill(turned(ridge(_RED_TOP, _RED_LOW)), RED)
        fill(turned(smooth(points(_BROW), soft=9)), BROW)
    fill(smooth(points(_URNA)), BROW)
    fill(1012 + (smooth(points(_DROP)) - 1012) * [1.16, 1] + [0, 0], (74, 86, 118))
    fill(smooth(points(_DROP)), URNA)
    fill(smooth(points(_NOSE)), WHITE)
    curl = smooth(points(_CURL), False, 2.5)
    # The numeral's line swells through its turns and thins to the tip.
    along = np.linspace(0, 1, len(curl))
    width = 6.4 * scale * (0.86 + 0.22 * np.sin(along * 21))
    at = there(curl)
    for (x, y), w in zip(at, width, strict=True):
        draw.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=LINE)
    for i in range(len(at) - 1):
        draw.line([at[i], at[i + 1]], fill=LINE, width=int(width[i]))
    x, y = there(np.array([[1005.0, 646.6]]))[0]
    draw.ellipse([x - 3.6 * scale, y - 3.6 * scale, x + 3.6 * scale, y + 3.6 * scale], fill=LINE)
    done = np.asarray(picture.resize((WIDE, HIGH), Image.LANCZOS), np.float32) / 255
    return done, np.asarray(mask.resize((WIDE, HIGH), Image.LANCZOS), np.float32) / 255


if __name__ == "__main__":
    import sys

    picture, _ = paint(np.ones((HIGH, WIDE, 3), np.float32) * [0.83, 0.6, 0.12])
    Image.fromarray((picture * 255).astype(np.uint8)).resize((1600, 800), Image.LANCZOS).save(
        sys.argv[1]
    )

using System;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>Normalized controls for a close face. Default is silent. The same voice can belong to many faces.</summary>
internal readonly partial record struct Viseme(float Open, float Round, float Wide, float Seal)
{
    // Hand-marked visual targets in ms from each Remarks.Slot start, in Remarks.Words order. Timings follow
    // the 48 kHz voice*.ogg packet windows, low/high band Vorbis floors and silent runs. Consonant placement
    // between energy peaks is approximate. '-' anchors a breath, 'm' includes /b/ and /p/, 'n' includes /t/.
    private static readonly (int Ms, char Sound)[][][] Tracks =
    [
        // Lad
        [
            [(60, 'e'), (165, 'i'), (300, '-')],
            [(35, 'h'), (125, 'e'), (205, 'r'), (265, 'e'), (320, 'r'), (410, 'i'), (500, 'n'), (565, 'u'), (636, 'n'), (730, 'a'), (935, '-')],
            [(85, 'o'), (230, 'h'), (380, 'o'), (485, 'u'), (585, '-')],
            [(52, 's'), (160, 'a'), (215, 'r'), (280, 'i'), (385, '-'), (450, '-'), (500, 's'), (585, 'a'), (650, 'r'), (710, 'i'), (820, '-')],
            [(65, 'n'), (140, 'a'), (255, '-'), (375, '-'), (445, 's'), (545, 'a'), (625, 'n'), (705, 'u'), (820, 's'), (925, '-')],
            [(100, 'e'), (215, 'i'), (405, 'a'), (550, 'h'), (710, '-')],
            [(40, 'n'), (105, 'a'), (178, 'm'), (227, 'a'), (308, 's'), (373, 'n'), (463, 'e'), (593, 'i'), (690, '-')],
            [(65, 'a'), (142, 'u'), (211, 'n'), (265, 'u'), (343, 's'), (438, '-'), (517, '-'), (577, 'h'), (643, 'e'), (701, 'r'), (735, 'n'), (783, 'u'), (850, 's'), (911, 'n'), (975, 'a'), (1090, '-')]
        ],
        // Man
        [
            [(10, 'm'), (95, 'i'), (213, 's'), (314, 'n'), (370, 'a'), (466, 'r'), (587, 'e'), (721, 'i'), (840, '-'), (1275, '-'), (1325, 'm'), (1380, 'i'), (1465, 's'), (1555, 'n'), (1635, 'a'), (1700, 'r'), (1790, 'e'), (1890, 'i'), (2010, '-')],
            [(55, 'h'), (140, 'e'), (250, 'h'), (335, 'a'), (385, 'r'), (452, 'e'), (532, 'h'), (602, 'o'), (680, 'i'), (765, 'o'), (900, '-')],
            [(105, 'o'), (227, 'h'), (363, 'o'), (467, 'u'), (615, '-')],
            [(65, 's'), (185, 'a'), (249, 'n'), (291, 'u'), (395, 's'), (540, '-'), (595, '-'), (631, 's'), (725, 'a'), (792, 'n'), (846, 'u'), (974, 's'), (1120, '-')],
            [(110, 'e'), (226, 'i'), (337, '-'), (420, '-'), (468, 'm'), (536, 'a'), (601, 'h'), (660, 'n'), (716, 'u'), (791, 's'), (851, 'n'), (940, 'a'), (1090, '-')],
            [(28, 'n'), (98, 'a'), (170, 'm'), (224, 'a'), (305, 's'), (372, 'n'), (495, 'e'), (600, 'i'), (704, '-')],
            [(89, 'a'), (165, 'u'), (220, 'n'), (271, 'u'), (355, 's'), (506, '-'), (740, '-'), (856, 'a'), (931, 'u'), (978, 'n'), (1023, 'u'), (1129, 's'), (1285, '-')]
        ],
        // OldMan
        [
            [(24, 'm'), (135, 'i'), (315, 's'), (409, 'n'), (490, 'a'), (590, 'r'), (710, 'e'), (820, 'i'), (1070, '-'), (1220, '-'), (1300, 'n'), (1410, 'a'), (1530, 'n'), (1650, 'i'), (1830, '-')],
            [(92, 'o'), (265, 'h'), (430, 'o'), (611, 'u'), (811, '-')],
            [(53, 'n'), (142, 'a'), (260, 'n'), (375, 'a'), (610, '-'), (757, '-'), (869, 's'), (960, 'a'), (1040, 'n'), (1105, 'u'), (1230, 's'), (1450, '-')],
            [(65, 'i'), (142, 'n'), (220, 'a'), (298, 'i'), (373, 'a'), (458, 'n'), (514, 'i'), (612, 'h'), (733, 'a'), (836, 'n'), (918, 'a'), (1100, 'a'), (1230, 'r'), (1390, '-')],
            [(57, 'n'), (158, 'a'), (226, 'm'), (299, 'a'), (398, 's'), (513, 'n'), (650, 'e'), (843, 'i'), (1110, '-'), (1335, '-'), (1407, 'n'), (1505, 'a'), (1584, 'm'), (1655, 'a'), (1750, 's'), (1840, 'n'), (1935, 'e'), (2050, 'i'), (2190, '-')]
        ],
        // Woman
        [
            [(105, 'e'), (232, 'i'), (460, 'a'), (628, 'a'), (820, '-')],
            [(41, 'h'), (126, 'e'), (224, 'r'), (300, 'e'), (377, 'r'), (474, 'h'), (565, 'i'), (626, 'n'), (704, 'u'), (812, 's'), (896, 'n'), (987, 'a'), (1150, '-')],
            [(85, 'o'), (214, 'h'), (324, 'o'), (401, 'u'), (521, '-')],
            [(78, 's'), (179, 'a'), (262, 'r'), (345, 'i'), (416, 'h'), (487, 'e'), (564, 'i'), (692, '-')],
            [(61, 's'), (177, 'a'), (244, 'n'), (299, 'u'), (386, 's'), (467, 'n'), (538, 'a'), (735, '-')],
            [(34, 'n'), (105, 'a'), (170, 'm'), (228, 'a'), (287, 's'), (355, 'n'), (453, 'e'), (580, 'i'), (688, '-')],
            [(26, 'm'), (126, 'i'), (183, 'n'), (240, 'r'), (293, 'a'), (365, 'h'), (443, 'e'), (510, 'r'), (556, 'n'), (613, 'u'), (678, 's'), (733, 'n'), (817, 'a'), (943, '-')]
        ],
        // OldWoman
        [
            [(18, 'm'), (83, 'i'), (213, 's'), (323, 'n'), (445, 'a'), (571, 'r'), (656, 'e'), (773, 'n'), (877, 'a'), (989, 'n'), (1138, 'i'), (1380, '-'), (1485, '-'), (1540, 'm'), (1620, 'i'), (1756, 's'), (1834, 'n'), (1901, 'a'), (2017, 'r'), (2114, 'e'), (2215, 'i'), (2360, '-')],
            [(65, 'e'), (192, 'i'), (346, 'a'), (476, 'a'), (585, '-')],
            [(68, 'h'), (133, 'o'), (197, 's'), (274, 'h'), (334, 'a'), (415, 'r'), (495, 'a'), (573, 'h'), (665, 'e'), (755, 'i'), (872, '-')],
            [(82, 'n'), (162, 'a'), (288, '-'), (408, '-'), (503, 's'), (585, 'a'), (702, 'u'), (827, '-')],
            [(59, 'n'), (144, 'a'), (219, 'm'), (287, 'a'), (392, 's'), (498, 'n'), (593, 'e'), (745, 'i'), (917, '-'), (981, '-'), (1060, 'n'), (1149, 'a'), (1249, 'n'), (1350, 'i'), (1537, '-')]
        ],
        // Guest
        [
            [(90, 'o'), (253, 'u'), (419, '-')],
            [(77, 's'), (186, 'o'), (279, 'r'), (401, 'i'), (562, '-')],
            [(55, 'h'), (160, 'e'), (238, 'r'), (320, 'f'), (391, 'u'), (485, 'n'), (624, '-')],
            [(98, 'o'), (178, 'u'), (256, 'a'), (309, 'h'), (374, 'e'), (456, 'n'), (546, '-')],
            [(60, '-'), (115, 'h'), (181, 'e'), (251, 'n'), (411, 'o'), (551, 'u'), (708, '-')]
        ],
        // Fellow
        [
            [(46, 'u'), (155, 'o'), (298, 'u'), (502, '-')],
            [(64, 'o'), (210, 'u'), (425, '-'), (521, '-'), (650, 's'), (816, 'o'), (941, 'r'), (1070, 'i'), (1220, '-')],
            [(78, 'h'), (153, 'e'), (250, 'i'), (389, '-'), (447, '-'), (520, 'i'), (643, 's'), (807, 'i'), (994, '-')],
            [(104, 'a'), (239, 'f'), (306, 'n'), (380, 'r'), (430, 'i'), (512, 'u'), (645, '-')],
            [(59, 'h'), (138, 'e'), (208, 'i'), (269, 'n'), (365, 'e'), (472, 'r'), (612, '-')]
        ]
    ];

    // The slot includes padding between takes. A subtitle response can start once the final
    // cue has finished, while an internal pause always belongs to the recorded performance.
    internal static float End(Speaker voice, int word) => Tracks[(int)voice][word][^1].Ms * .001f;

    private static Viseme Shape(char sound) => sound switch
    {
        'm' => new(0, 0, 0, 1),
        'f' => new(.08f, 0, .25f, .32f),
        's' => new(.12f, 0, .48f, 0),
        'n' => new(.2f, 0, .2f, 0),
        'r' => new(.25f, .19f, 0, 0),
        'h' => new(.33f, 0, 0, 0),
        'a' => new(.92f, 0, .14f, 0),
        'e' => new(.59f, 0, .67f, 0),
        'i' => new(.34f, 0, .86f, 0),
        'o' => new(.66f, .82f, 0, 0),
        'u' => new(.34f, 1, 0, 0),
        _ => default
    };

    private static Viseme Blend(Viseme a, Viseme b, float t)
    {
        t = t * t * (3 - 2 * t);
        return new(a.Open + (b.Open - a.Open) * t, a.Round + (b.Round - a.Round) * t,
            a.Wide + (b.Wide - a.Wide) * t, a.Seal + (b.Seal - a.Seal) * t);
    }

    /// <summary>Source time from the start of this slot. Start moving toward the next sound up to 80 ms early.</summary>
    internal static Viseme Sample(Speaker voice, int word, float seconds) =>
        Sample(Tracks[(int)voice][word], seconds);

    private static Viseme Sample((int Ms, char Sound)[] cues, float seconds)
    {
        float ms = seconds * 1000;
        if (seconds < 0 || ms >= cues[^1].Ms) return default;
        (int Ms, char Sound) previous = (0, '-');
        foreach (var cue in cues)
        {
            if (ms < cue.Ms)
            {
                int start = Math.Max(previous.Ms, cue.Ms - 80);
                if (ms <= start) return Shape(previous.Sound);
                return Blend(Shape(previous.Sound), Shape(cue.Sound), (ms - start) / (cue.Ms - start));
            }
            previous = cue;
        }
        return default;
    }

    // Subtitle-only replies use the actual English letters, including holds at punctuation.
    // No changes to dialogue, speech playback or the time available to read it.
    private static (char Sound, int Ms) Letter(char c) => char.ToLowerInvariant(c) switch
    {
        ' ' => ('-', 47),
        '.' or '!' or '?' or '…' => ('-', 220),
        ',' or '—' or ';' => ('-', 145),
        'p' or 'b' or 'm' => ('m', 66),
        'f' or 'v' => ('f', 58),
        'c' or 's' or 'z' or 'x' or 'j' => ('s', 60),
        'w' or 'u' => ('u', 90),
        'a' => ('a', 96),
        'i' or 'y' => ('i', 82),
        'o' => ('o', 96),
        'e' or 'é' => ('e', 79),
        'r' => ('r', 64),
        'h' or 'g' or 'k' => ('h', 48),
        _ => char.IsLetter(c) ? ('n', 50) : ('-', 0)
    };

    internal static float Duration(string line)
    {
        int total = 0;
        foreach (char c in line) total += Letter(c).Ms;
        return (total + 80) * .001f;
    }

    internal static Viseme Read(string line, float seconds)
    {
        if (seconds < 0) return default;
        float ms = seconds * 1000;
        Viseme previous = default;
        foreach (char c in line)
        {
            var (sound, span) = Letter(c);
            if (span == 0) continue;
            if (ms < span) return Blend(previous, Shape(sound), Math.Min(1, ms / Math.Min(span * .8f, 62)));
            ms -= span;
            previous = Shape(sound);
        }
        return ms < 80 ? Blend(previous, default, ms / 80) : default;
    }
}

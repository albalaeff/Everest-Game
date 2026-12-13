using System;
using System.Collections.Generic;

namespace Everest.Core.Sound;

/// <summary>The six sprites of recordings in `sounds/` (#371), each a mono MP3 of many takes.</summary>
public enum Sprite
{
    Steps,
    Gear,
    Air,
    Glacier,
    Breath,
    Camp,
}

/// <summary>Each kind of take the sprites hold: the boots' steps, the gear's steel and picks, a
/// gust, the glacier's sounds and the player's breath.</summary>
public enum TakeKind
{
    /// <summary>A boot in hard, cold snow, crunching.</summary>
    SnowCold,
    /// <summary>A boot in snow the sun has softened.</summary>
    SnowSoft,
    /// <summary>Crampons on hard ice.</summary>
    Ice,
    /// <summary>A boot on the moraine's stones.</summary>
    Rock,
    /// <summary>A boot on a ladder's aluminium rung.</summary>
    Rung,
    /// <summary>The front points kicked into a face of ice.</summary>
    Face,
    /// <summary>An ice tool's pick going into the ice.</summary>
    Strike,
    /// <summary>A pick that shatters the ice and bites poorly.</summary>
    StrikePoor,
    /// <summary>A pick worked out of the ice.</summary>
    Pull,
    /// <summary>A carabiner's gate opened.</summary>
    Gate,
    /// <summary>A carabiner's gate snapped shut on a rope.</summary>
    Clip,
    /// <summary>A carabiner off a rope, its gate open and shut.</summary>
    Unclip,
    /// <summary>A carabiner off the harness's gear loop, or back on it.</summary>
    Jingle,
    /// <summary>The jumar slid up a rope, its cam biting.</summary>
    Jumar,
    /// <summary>A gust of wind.</summary>
    Gust,
    /// <summary>The glacier's ice creaking and cracking.</summary>
    Creak,
    /// <summary>A deep crack in the ice.</summary>
    Crack,
    /// <summary>The ice moving, a low groan.</summary>
    Groan,
    /// <summary>A serac coming down.</summary>
    Collapse,
    /// <summary>An avalanche.</summary>
    Avalanche,
    /// <summary>Snow giving way and pouring down.</summary>
    Slough,
    /// <summary>A breath out, hard.</summary>
    BreathOut,
    /// <summary>A breath in.</summary>
    BreathIn,
}

/// <summary>The loops the sprites hold: the wind's beds and the camps'.</summary>
public enum LoopKind
{
    /// <summary>The wind over the glacier.</summary>
    Wind,
    /// <summary>A snowstorm's wind.</summary>
    Storm,
    /// <summary>The wind whistling over ridges.</summary>
    Whistle,
    /// <summary>A gas stove's roar.</summary>
    Stove,
    /// <summary>A tent's fabric in the wind.</summary>
    Tent,
}

/// <summary>A take: where it starts in its sprite, and how long it is, in seconds, the silence
/// after it in its length.</summary>
public readonly record struct Take(double Start, double Length);

/// <summary>A kind's takes and the sprite they're in.</summary>
public sealed record TakeSet(Sprite Sprite, IReadOnlyList<Take> Takes);

/// <summary>A loop's stretch of its sprite: where its cycle starts and how long the cycle is, in
/// seconds, the cycle's own end before it and its own start after it, so it plays seamless from
/// anywhere.</summary>
public readonly record struct LoopStretch(Sprite Sprite, double From, double Length);

/// <summary>
/// The recordings' takes as they're packed in `sounds/` (#371, #404): each kind of take, the sprite
/// it's in, and each take's start and length there; each loop's stretch. Written with the sprites
/// from the recordings `sounds/CREDITS.md` lists. The steps are Godot's own: today's takes of each
/// footing, then the ones Albalaeff picked by ear on 13 Dec 2026 (#442), so hard snow, soft snow,
/// ice and the rungs each have several boots and several snows to sound like; the front points'
/// kicks are only the two kicks picked, in place of today's. The other sprites'
/// takes and every loop are today's game's `src/sound/takes.ts`, checked against it while both
/// games live (`TakesTests`).
/// </summary>
public static class Takes
{
    /// <summary>The order the sprites are made ready in: the boots and the wind are heard at once.</summary>
    public static readonly IReadOnlyList<Sprite> Order = [Sprite.Steps, Sprite.Air, Sprite.Gear, Sprite.Breath, Sprite.Glacier, Sprite.Camp];

    private static readonly Dictionary<TakeKind, TakeSet> Sets = new()
    {
        [TakeKind.SnowCold] = Set(Sprite.Steps,
            (0.15, 0.4175), (0.7176, 0.53), (1.3976, 0.5475), (2.0952, 0.485), (2.7303, 0.6725),
            (3.5528, 0.5125), (4.2154, 0.4025), (4.7679, 0.4075), (5.3254, 0.5375), (6.013, 0.7925),
            (6.9556, 0.4005), (7.5062, 0.65), (8.3062, 0.4555), (8.9118, 0.203), (9.2649, 0.3405),
            (9.7555, 0.258), (10.1636, 0.5955), (10.9092, 0.5005), (11.5598, 0.5205), (12.2304, 0.263),
            (12.6435, 0.503), (13.2966, 0.3105), (13.7572, 0.643), (14.5503, 0.4305), (15.1309, 0.65),
            (15.931, 0.65), (16.731, 0.2905), (17.1716, 0.5155), (17.8372, 0.268), (18.2553, 0.3455),
            (18.7509, 0.6455), (19.5465, 0.65), (20.3466, 0.4005), (20.8972, 0.2305), (21.2778, 0.513),
            (21.9409, 0.6105), (22.7015, 0.4255), (23.2771, 0.603), (24.0302, 0.65), (24.8303, 0.65),
            (25.6303, 0.5505), (26.3309, 0.483), (26.964, 0.4805), (27.5946, 0.518), (28.2627, 0.5355),
            (28.9483, 0.423), (29.5214, 0.533), (30.2045, 0.5805), (30.9351, 0.388), (31.4732, 0.3205),
            (31.9438, 0.298), (32.3919, 0.65), (33.192, 0.6255), (33.9676, 0.65)),
        [TakeKind.SnowSoft] = Set(Sprite.Steps,
            (34.7676, 0.4675), (35.3851, 0.345), (35.8802, 0.4125), (36.4427, 0.3625), (36.9552, 0.4875),
            (37.5927, 0.595), (38.3377, 0.4225), (38.9103, 0.5375), (39.5978, 0.48), (40.2279, 0.5025),
            (40.8805, 0.468), (41.4986, 0.618), (42.2666, 0.4405), (42.8572, 0.6405), (43.6478, 0.583),
            (44.3809, 0.6105), (45.1415, 0.65), (45.9415, 0.3005), (46.3921, 0.243), (46.7852, 0.3955),
            (47.3308, 0.323), (47.8039, 0.2305), (48.1845, 0.203), (48.5376, 0.2655), (48.9532, 0.5505),
            (49.6538, 0.558), (50.3619, 0.368), (50.88, 0.4355), (51.4656, 0.5905), (52.2062, 0.6255),
            (52.9818, 0.543), (53.6749, 0.5905), (54.4155, 0.573), (55.1386, 0.65), (55.9386, 0.6405),
            (56.7292, 0.2105), (57.0898, 0.3655), (57.6054, 0.2555), (58.011, 0.2905), (58.4516, 0.528),
            (59.1297, 0.448), (59.7278, 0.4955)),
        [TakeKind.Ice] = Set(Sprite.Steps,
            (60.3734, 0.4625), (60.9859, 0.535), (61.6709, 0.325), (62.146, 0.3975), (62.6936, 0.585),
            (63.4287, 0.73), (64.3088, 0.4775), (64.9364, 0.3325), (65.4189, 0.468), (66.0369, 0.373),
            (66.56, 0.513), (67.2231, 0.468), (67.8412, 0.3105), (68.3018, 0.633), (69.0849, 0.5955),
            (69.8305, 0.318), (70.2986, 0.5355), (70.9842, 0.4655), (71.5998, 0.623), (72.3729, 0.308),
            (72.831, 0.65), (73.631, 0.353), (74.1341, 0.543), (74.8272, 0.3655)),
        [TakeKind.Rock] = Set(Sprite.Steps,
            (75.3428, 0.53), (76.0228, 0.41), (76.5828, 0.4575), (77.1903, 0.52), (77.8603, 0.45),
            (78.4603, 0.3), (78.9103, 0.3175), (79.3779, 0.6275), (80.1554, 0.585), (80.8904, 0.3775)),
        [TakeKind.Rung] = Set(Sprite.Steps,
            (81.418, 0.3), (81.8681, 0.395), (82.4132, 0.3675), (82.9307, 0.3975), (83.4783, 0.4),
            (84.0283, 0.4375), (84.6159, 0.315), (85.081, 0.27), (85.501, 0.8075), (86.4586, 0.3725),
            (86.9811, 0.65), (87.7812, 0.293), (88.2243, 0.65), (89.0244, 0.613), (89.7875, 0.598),
            (90.5356, 0.3705), (91.0562, 0.383), (91.5893, 0.3605), (92.0999, 0.3855), (92.6355, 0.5355),
            (93.3211, 0.4005), (93.8717, 0.4205), (94.4423, 0.253), (94.8454, 0.283), (95.2785, 0.2305),
            (95.6591, 0.403)),
        [TakeKind.Face] = Set(Sprite.Steps,
            (96.2122, 0.65), (97.0122, 0.65), (97.8122, 0.4805), (98.4428, 0.3905), (98.9834, 0.373),
            (99.5065, 0.438), (100.095, 0.363), (100.608, 0.5355), (101.293, 0.2205), (101.664, 0.453),
            (102.267, 0.4155), (102.833, 0.538)),
        [TakeKind.Strike] = Set(Sprite.Gear,
            (0.15, 0.356), (0.606, 0.356), (1.062, 0.356), (1.518, 0.356), (1.974, 0.25),
            (2.324, 0.265), (2.689, 0.275)),
        [TakeKind.StrikePoor] = Set(Sprite.Gear,
            (3.0641, 0.63), (3.7941, 0.65), (4.5441, 0.49), (5.1341, 0.45), (5.6841, 0.445)),
        [TakeKind.Pull] = Set(Sprite.Gear, (6.2291, 0.41), (6.7391, 0.4), (7.2391, 0.39)),
        [TakeKind.Gate] = Set(Sprite.Gear,
            (7.7291, 0.216), (8.0451, 0.216), (8.3611, 0.216), (8.6771, 0.216), (8.9931, 0.216),
            (9.3091, 0.216)),
        [TakeKind.Clip] = Set(Sprite.Gear,
            (9.6251, 0.247), (9.9721, 0.238), (10.3101, 0.237), (10.6471, 0.25), (10.9971, 0.226),
            (11.3232, 0.226), (11.6492, 0.226)),
        [TakeKind.Unclip] = Set(Sprite.Gear, (11.9752, 0.357), (12.4322, 0.362), (12.8942, 0.35)),
        [TakeKind.Jingle] = Set(Sprite.Gear,
            (13.3442, 0.38), (13.8242, 0.48), (14.4042, 0.54), (15.0442, 0.5), (15.6442, 0.5),
            (16.2442, 0.5), (16.8442, 0.51), (17.4542, 0.41)),
        [TakeKind.Jumar] = Set(Sprite.Gear, (17.9642, 0.774), (18.8382, 0.774), (19.7122, 0.724), (20.5361, 0.724)),
        [TakeKind.Gust] = Set(Sprite.Air, (0.15, 5.85), (6.1, 5.85), (12.05, 5.65), (17.8, 5.85)),
        [TakeKind.Creak] = Set(Sprite.Glacier, (0.15, 1.9), (2.15, 1.65), (3.9, 1.81), (5.81, 2.28)),
        [TakeKind.Crack] = Set(Sprite.Glacier, (8.19, 1.62), (9.91, 1.67), (11.68, 1.15), (12.93, 1.67), (14.7, 1.87)),
        [TakeKind.Groan] = Set(Sprite.Glacier, (16.67, 3.9), (20.67, 3.75)),
        [TakeKind.Collapse] = Set(Sprite.Glacier, (24.52, 11.05), (35.67, 9.35), (45.12, 9.75)),
        [TakeKind.Avalanche] = Set(Sprite.Glacier, (54.97, 12.05), (67.12, 12.05)),
        [TakeKind.Slough] = Set(Sprite.Glacier, (79.27, 4.85), (84.22, 2.85), (87.17, 2.85)),
        [TakeKind.BreathOut] = Set(Sprite.Breath,
            (0.15, 0.61), (0.86, 0.629), (1.589, 0.595), (2.284, 0.6), (2.984, 0.632), (3.716, 0.623),
            (4.439, 0.62), (5.159, 0.635)),
        [TakeKind.BreathIn] = Set(Sprite.Breath,
            (5.8941, 0.55), (6.5441, 0.522), (7.1661, 0.598), (7.8641, 0.515), (8.4791, 0.56),
            (9.1391, 0.552), (9.7911, 0.57), (10.4611, 0.543)),
    };

    private static readonly Dictionary<LoopKind, LoopStretch> Loops = new()
    {
        [LoopKind.Wind] = new(Sprite.Air, 24, 20),
        [LoopKind.Storm] = new(Sprite.Air, 44.65, 20),
        [LoopKind.Whistle] = new(Sprite.Air, 65.3, 17.5),
        [LoopKind.Stove] = new(Sprite.Camp, 0.4, 6.8),
        [LoopKind.Tent] = new(Sprite.Camp, 7.85, 14),
    };

    /// <summary>A kind's takes and their sprite.</summary>
    public static TakeSet Of(TakeKind kind) => Sets[kind];

    /// <summary>A loop's stretch of its sprite.</summary>
    public static LoopStretch Of(LoopKind kind) => Loops[kind];

    /// <summary>A sprite's file in `sounds/`, without its `.mp3`: as today's game names it.</summary>
    public static string Name(Sprite sprite) => sprite.ToString().ToLowerInvariant();

    /// <summary>A kind's name as today's game has it (`snow-cold`, `breath-out`): what the counts of
    /// what was played go by.</summary>
    public static string Name(TakeKind kind) => Kebab(kind.ToString());

    /// <summary>A loop's name as today's game has it.</summary>
    public static string Name(LoopKind kind) => Kebab(kind.ToString());

    private static TakeSet Set(Sprite sprite, params (double Start, double Length)[] takes) =>
        new(sprite, Array.ConvertAll(takes, take => new Take(take.Start, take.Length)));

    private static string Kebab(string name)
    {
        var kebab = new System.Text.StringBuilder();
        foreach (var letter in name)
        {
            if (char.IsUpper(letter) && kebab.Length > 0)
            {
                kebab.Append('-');
            }
            kebab.Append(char.ToLowerInvariant(letter));
        }
        return kebab.ToString();
    }
}

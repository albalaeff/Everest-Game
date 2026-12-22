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
/// Offsets and lengths of the field and foley recordings credited in `sounds/CREDITS.md`.
/// `TakesTests` checks the 114 recorded step cuts and compares the other five sprites to the reference.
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
            (6.961204, 0.2905), (7.401804, 0.5155), (8.067404, 0.268), (8.485504, 0.3455), (8.981104, 0.6455),
            (9.776704, 0.65), (10.576804, 0.4005), (11.127404, 0.2305), (11.508004, 0.513), (12.171104, 0.6105),
            (12.931704, 0.4255), (13.507304, 0.603), (14.260404, 0.65), (15.060504, 0.65), (15.860504, 0.5505),
            (16.561104, 0.483), (17.194204, 0.4805), (17.824804, 0.518), (18.492904, 0.5355), (19.178504, 0.423),
            (19.751604, 0.533), (20.434704, 0.5805), (21.165304, 0.388), (21.703404, 0.3205), (22.174004, 0.298),
            (22.622104, 0.65), (23.422204, 0.6255), (24.197804, 0.65)),
        [TakeKind.SnowSoft] = Set(Sprite.Steps,
            (24.997804, 0.4675), (25.615304, 0.345), (26.110404, 0.4125), (26.672904, 0.3625), (27.185404, 0.4875),
            (27.822904, 0.595), (28.567904, 0.4225), (29.140504, 0.5375), (29.828004, 0.48), (30.458104, 0.5025),
            (31.110467, 0.243), (31.503567, 0.3955), (32.049167, 0.323), (32.522267, 0.2305), (32.902867, 0.203),
            (33.255967, 0.2655), (33.671567, 0.5505), (34.372167, 0.558), (35.080267, 0.368), (35.598367, 0.4355),
            (36.183967, 0.5905), (36.924567, 0.6255), (37.700167, 0.543), (38.393267, 0.5905), (39.133867, 0.573),
            (39.856967, 0.65), (40.656967, 0.6405), (41.447567, 0.2105), (41.808167, 0.3655), (42.323767, 0.2555),
            (42.729367, 0.2905), (43.169967, 0.528), (43.848067, 0.448), (44.446167, 0.4955)),
        [TakeKind.Ice] = Set(Sprite.Steps,
            (45.091767, 0.4625), (45.704267, 0.535), (46.389267, 0.325), (46.864367, 0.3975), (47.411967, 0.585),
            (48.147067, 0.73), (49.027167, 0.4775), (49.654767, 0.3325), (50.132069, 0.5355), (50.817669, 0.4655),
            (51.433269, 0.623), (52.206369, 0.308), (52.664469, 0.65), (53.464469, 0.353), (53.967569, 0.543),
            (54.660669, 0.3655)),
        [TakeKind.Rock] = Set(Sprite.Steps,
            (55.176269, 0.53), (55.856269, 0.41), (56.416269, 0.4575), (57.023769, 0.52), (57.693769, 0.45),
            (58.293769, 0.3), (58.743769, 0.3175), (59.211369, 0.6275), (59.988869, 0.585), (60.723869, 0.3775)),
        [TakeKind.Rung] = Set(Sprite.Steps,
            (61.251469, 0.3), (61.701569, 0.395), (62.246669, 0.3675), (62.764169, 0.3975), (63.311769, 0.4),
            (63.861769, 0.4375), (64.449369, 0.315), (64.914469, 0.27), (65.334469, 0.8075), (66.292069, 0.3725)),
        [TakeKind.Face] = Set(Sprite.Steps,
            (66.798322, 0.26), (67.208322, 0.27), (67.628322, 0.36), (68.138322, 0.42), (68.708322, 0.26),
            (69.118322, 0.24)),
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

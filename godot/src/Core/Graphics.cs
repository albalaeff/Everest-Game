using System;
using System.Globalization;

namespace Everest.Core;

/// <summary>
/// How the picture is drawn (#398): each of the settings that cost the laptop's graphics chip most,
/// so that one run of the benchmark can try them all from the command line: the sun's shadows,
/// the smoothing of edges, the glow, how soon simpler versions of the meshes take over, and from
/// how far off the ground is drawn without its finest detail. The defaults are the laptop's
/// second sweep's run 11 (13 Dec 2026): 96 fps or more at every benchmark place, 99 % of frames
/// within 12.2 ms, at 75 % of 1920x1080 with 2x MSAA.
/// </summary>
public sealed record Graphics
{
    /// <summary>The sun's shadow in 0 (none), 1, 2 or 4 splits, the nearest the sharpest.</summary>
    public int ShadowSplits { get; init; } = 2;

    /// <summary>How far from the eye the sun's shadows reach, metres.</summary>
    public double ShadowDistance { get; init; } = 100;

    /// <summary>The side of the sun's shadow map, texels: a power of two, 1024 to 8192 (rounded down to one).</summary>
    public int ShadowSize { get; init; } = 2048;

    /// <summary>How the shadows' edges are softened: 0 hard, to 5 the softest and dearest.</summary>
    public int ShadowFilter { get; init; } = 2;

    /// <summary>The sun's shadow depth bias for this map: Godot grows the normal bias with the map's
    /// texels but not this one, so a 2048 map gets twice a 4096 map's, or the snow seen at a slant
    /// stripes with the sun's own shadow (shadow acne, #398).</summary>
    public double ShadowBias => 0.03 * 4096 / ShadowSize;

    /// <summary>The samples a pixel's edges are smoothed with: 0 (none), 2, 4 or 8.</summary>
    public int Msaa { get; init; } = 2;

    /// <summary>Edges smoothed afterwards in the picture (FXAA), cheaper than samples.</summary>
    public bool Fxaa { get; init; }

    /// <summary>Edges smoothed afterwards by finding them in the picture (SMAA): sharper than
    /// FXAA, dearer, and still cheaper than samples; it takes the place of FXAA.</summary>
    public bool Smaa { get; init; }

    /// <summary>The most samples a texture read takes where the ground is seen at a slant
    /// (anisotropic filtering): 0 (none), 2, 4, 8 or 16; fewer blur the far snow sooner.</summary>
    public int Aniso { get; init; } = 4;

    /// <summary>The bright snow's glow.</summary>
    public bool Glow { get; init; } = true;

    /// <summary>By how many pixels a mesh's simpler version may stray before the full one is drawn
    /// (Godot's mesh LOD threshold): 0 always the full one.</summary>
    public double Lod { get; init; } = 4;

    /// <summary>From how far off, metres, the ground and the ice are drawn without their finest
    /// detail (the scans' bumps and the snow's grain): 0 never.</summary>
    public double Far { get; init; } = 40;

    /// <summary>The ground and the ice drawn first with nothing but their depth, so that the
    /// ground shader then runs only where they show, not on what nearer ground hides.</summary>
    public bool Prepass { get; init; } = true;

    /// <summary>The ground's and the ice's pieces drawn nearest first, ranked again as the eye
    /// moves, so that what nearer ground hides is skipped before the ground shader runs on it.</summary>
    public bool NearFirst { get; init; }

    /// <summary>For finding what costs: the ground and the ice drawn one flat colour, unlit.</summary>
    public bool FlatGround { get; init; }

    /// <summary>These settings with <paramref name="name"/> set to <paramref name="value"/>, as it
    /// comes from the command line; null when <paramref name="name"/> isn't one of them.</summary>
    public Graphics? With(string name, string value) => name switch
    {
        "shadows" => this with { ShadowSplits = Splits(value) },
        "shadow-distance" => this with { ShadowDistance = Math.Clamp(Number(value), 10, 1000) },
        "shadow-size" => this with { ShadowSize = PowerOfTwo(value) },
        "shadow-filter" => this with { ShadowFilter = Math.Clamp((int)Number(value), 0, 5) },
        "msaa" => this with { Msaa = Samples(value) },
        "fxaa" => this with { Fxaa = true },
        "smaa" => this with { Smaa = true },
        "aniso" => this with { Aniso = Anisotropy(value) },
        "no-glow" => this with { Glow = false },
        "lod" => this with { Lod = Math.Clamp(Number(value), 0, 64) },
        "far" => this with { Far = Math.Clamp(Number(value), 0, 10000) },
        "prepass" => this with { Prepass = value is not ("0" or "off") },
        "near-first" => this with { NearFirst = value is not ("0" or "off") },
        "flat-ground" => this with { FlatGround = true },
        _ => null,
    };

    /// <summary>A short name for the settings that differ from these, for a run's results.</summary>
    public string Differences(Graphics from)
    {
        var parts = new System.Collections.Generic.List<string>();
        void Add(bool differs, string text)
        {
            if (differs)
            {
                parts.Add(text);
            }
        }
        Add(ShadowSplits != from.ShadowSplits, $"shadows={ShadowSplits}");
        Add(ShadowDistance != from.ShadowDistance, Invariant($"shadow-distance={ShadowDistance}"));
        Add(ShadowSize != from.ShadowSize, $"shadow-size={ShadowSize}");
        Add(ShadowFilter != from.ShadowFilter, $"shadow-filter={ShadowFilter}");
        Add(Msaa != from.Msaa, $"msaa={Msaa}");
        Add(Fxaa != from.Fxaa, "fxaa");
        Add(Smaa != from.Smaa, "smaa");
        Add(Aniso != from.Aniso, $"aniso={Aniso}");
        Add(Glow != from.Glow, Glow ? "glow" : "no-glow");
        Add(Lod != from.Lod, Invariant($"lod={Lod}"));
        Add(Far != from.Far, Invariant($"far={Far}"));
        Add(Prepass != from.Prepass, Prepass ? "prepass" : "prepass=0");
        Add(NearFirst != from.NearFirst, NearFirst ? "near-first" : "near-first=0");
        Add(FlatGround != from.FlatGround, "flat-ground");
        return string.Join(' ', parts);
    }

    private static int Splits(string value) => value switch
    {
        "off" or "0" => 0,
        "1" => 1,
        "2" => 2,
        "4" => 4,
        _ => throw new ArgumentException($"--shadows takes 0, 1, 2 or 4, not {value}"),
    };

    private static int Samples(string value) => value switch
    {
        "off" or "0" => 0,
        "2" => 2,
        "4" => 4,
        "8" => 8,
        _ => throw new ArgumentException($"--msaa takes 0, 2, 4 or 8, not {value}"),
    };

    private static int Anisotropy(string value) => value switch
    {
        "off" or "0" => 0,
        "2" => 2,
        "4" => 4,
        "8" => 8,
        "16" => 16,
        _ => throw new ArgumentException($"--aniso takes 0, 2, 4, 8 or 16, not {value}"),
    };

    private static int PowerOfTwo(string value)
    {
        var size = (int)Math.Clamp(Number(value), 1024, 8192);
        return 1 << (int)Math.Floor(Math.Log2(size));
    }

    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

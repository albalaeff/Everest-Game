using System;
using System.Globalization;

namespace Everest.Core;

/// <summary>
/// How the picture is drawn (#398): the share of the screen's pixels the 3D is drawn at, and each
/// of the settings that cost the graphics chip most, so that one run of the benchmark can try them
/// all from the command line: the sun's shadows, the smoothing of edges, the glow, how soon simpler
/// versions of the meshes take over, and from how far off the ground is drawn without its finest
/// detail. The defaults are the game at its best, as it's meant to look: the 3D at the screen's
/// own size, nothing simplified (<see cref="GraphicsChoices"/>' High). The player lowers them in the
/// settings, if their computer needs it; Low is what the test laptop was tuned to (#398's second
/// sweep, run 11: 96 fps or more at every place at 75 % of 1920x1080).
/// </summary>
public sealed record Graphics
{
    /// <summary>The share of the window's size, across and down, the 3D is drawn at before it's
    /// scaled to fill it: 1 the screen's own pixels, the sharpest; less, blurred.</summary>
    public double Scale { get; init; } = 1;

    /// <summary>The sun's shadow in 0 (none), 1, 2 or 4 splits, the nearest the sharpest.</summary>
    public int ShadowSplits { get; init; } = 4;

    /// <summary>How far from the eye the sun's shadows reach, metres.</summary>
    public double ShadowDistance { get; init; } = 160;

    /// <summary>The side of the sun's shadow map, texels: a power of two, 1024 to 8192 (rounded down to one).</summary>
    public int ShadowSize { get; init; } = 4096;

    /// <summary>How the shadows' edges are softened: 0 hard, to 5 the softest and dearest.</summary>
    public int ShadowFilter { get; init; } = 2;

    /// <summary>The sun's shadow depth bias for this map: Godot grows the normal bias with the map's
    /// texels but not this one, so a 2048 map gets twice a 4096 map's, or the snow seen at a slant
    /// stripes with the sun's own shadow (shadow acne, #398).</summary>
    public double ShadowBias => 0.03 * 4096 / ShadowSize;

    /// <summary>The samples a pixel's edges are smoothed with: 0 (none), 2, 4 or 8.</summary>
    public int Msaa { get; init; } = 4;

    /// <summary>Edges smoothed afterwards in the picture (FXAA), cheaper than samples.</summary>
    public bool Fxaa { get; init; }

    /// <summary>Edges smoothed afterwards by finding them in the picture (SMAA): sharper than
    /// FXAA, dearer, and still cheaper than samples; it takes the place of FXAA.</summary>
    public bool Smaa { get; init; }

    /// <summary>The most samples a texture read takes where the ground is seen at a slant
    /// (anisotropic filtering): 0 (none), 2, 4, 8 or 16; fewer blur the far snow sooner.</summary>
    public int Aniso { get; init; } = 16;

    /// <summary>The bright snow's glow.</summary>
    public bool Glow { get; init; } = true;

    /// <summary>By how many pixels a mesh's simpler version may stray before the full one is drawn
    /// (Godot's mesh LOD threshold): 0 always the full one.</summary>
    public double Lod { get; init; } = 1;

    /// <summary>From how far off, metres, the ground and the ice are drawn without their finest
    /// detail (the scans' bumps and the snow's grain): 0 never.</summary>
    public double Far { get; init; }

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
        "quality" => GraphicsChoices.Quality(value, this),
        "scale" => this with { Scale = Math.Clamp(Number(value), 0.25, 2.0) },
        "shadows" => this with { ShadowSplits = Splits(value) },
        "shadow-distance" => this with { ShadowDistance = Math.Clamp(Number(value), 10, 1000) },
        "shadow-size" => this with { ShadowSize = PowerOfTwo(value) },
        "shadow-filter" => this with { ShadowFilter = Math.Clamp((int)Number(value), 0, 5) },
        "msaa" => this with { Msaa = Samples(value) },
        "fxaa" => this with { Fxaa = On(value) },
        "smaa" => this with { Smaa = On(value) },
        "aniso" => this with { Aniso = Anisotropy(value) },
        "glow" => this with { Glow = On(value) },
        "no-glow" => this with { Glow = false },
        "lod" => this with { Lod = Math.Clamp(Number(value), 0, 64) },
        "far" => this with { Far = Math.Clamp(Number(value), 0, 10000) },
        "prepass" => this with { Prepass = On(value) },
        "near-first" => this with { NearFirst = On(value) },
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
        Add(Scale != from.Scale, Invariant($"scale={Scale}"));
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

    /// <summary>A switch's value: on when it's given alone, or as anything but 0, off or false.</summary>
    private static bool On(string value) => value is not ("0" or "off" or "false");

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

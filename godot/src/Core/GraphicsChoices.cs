using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core;

/// <summary>
/// The picture's settings as the player chooses them, in the settings' Graphics screen: a quality
/// that sets them all at once, and a row for each, its choices from the best down. High is the game
/// as it's meant to look, the 3D at the screen's own pixels with nothing simplified, and what it
/// starts with (Albalaeff, 14 Dec 2026: "Graphics are really important", never lowered to fit a
/// slower computer); Medium keeps the screen's own pixels and draws the rest for less; Low is what
/// the test laptop was tuned to (#398), the 3D at 75 % of the screen and scaled up. A choice is
/// kept by its row's key and its own, so a later change to what a level means reaches the players
/// who chose it.
/// </summary>
public static class GraphicsChoices
{
    /// <summary>One of a row's choices: its key, and the settings it sets.</summary>
    public sealed record Choice(string Key, Func<Graphics, Graphics> Set)
    {
        /// <summary>Whether <paramref name="graphics"/> is already this choice: setting it changes nothing.</summary>
        public bool Holds(Graphics graphics) => Set(graphics) == graphics;
    }

    /// <summary>A setting's row: its key, and its choices from the best down.</summary>
    public sealed record Row(string Key, IReadOnlyList<Choice> Choices)
    {
        /// <summary>Which of the choices <paramref name="graphics"/> holds, or -1 for none (the
        /// command line set it otherwise).</summary>
        public int Of(Graphics graphics)
        {
            for (var i = 0; i < Choices.Count; i++)
            {
                if (Choices[i].Holds(graphics))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary><paramref name="graphics"/> with this row's choice <paramref name="index"/>.</summary>
        public Graphics Set(Graphics graphics, int index) => Choices[index].Set(graphics);

        public IReadOnlyList<string> Keys => Choices.Select(choice => choice.Key).ToList();
    }

    /// <summary>The share of the screen's pixels the 3D is drawn at.</summary>
    public static readonly Row Resolution = new("resolution",
    [
        Scale("100", 1),
        Scale("85", 0.85),
        Scale("75", 0.75),
        Scale("50", 0.5),
    ]);

    /// <summary>The sun's shadows: how many splits, how far, on how fine a map, how softened.</summary>
    public static readonly Row Shadows = new("shadows",
    [
        new("high", g => g with { ShadowSplits = 4, ShadowDistance = 160, ShadowSize = 4096, ShadowFilter = 2 }),
        new("medium", g => g with { ShadowSplits = 2, ShadowDistance = 100, ShadowSize = 2048, ShadowFilter = 2 }),
        new("low", g => g with { ShadowSplits = 1, ShadowDistance = 60, ShadowSize = 1024, ShadowFilter = 1 }),
        // None, and the smallest map, as nothing is drawn on it.
        new("off", g => g with { ShadowSplits = 0, ShadowDistance = 60, ShadowSize = 1024, ShadowFilter = 1 }),
    ]);

    /// <summary>How the edges are smoothed: by samples (MSAA), found afterwards (SMAA), or not.</summary>
    public static readonly Row Edges = new("edges",
    [
        Smoothing("8x", 8, smaa: false),
        Smoothing("4x", 4, smaa: false),
        Smoothing("2x", 2, smaa: false),
        Smoothing("smaa", 0, smaa: true),
        Smoothing("off", 0, smaa: false),
    ]);

    /// <summary>How sharp the ground stays seen at a slant (anisotropic filtering).</summary>
    public static readonly Row Textures = new("textures",
    [
        new("16x", g => g with { Aniso = 16 }),
        new("8x", g => g with { Aniso = 8 }),
        new("4x", g => g with { Aniso = 4 }),
        new("2x", g => g with { Aniso = 2 }),
    ]);

    /// <summary>How soon far meshes turn simpler, and from how far the ground loses its finest detail.</summary>
    public static readonly Row Detail = new("detail",
    [
        new("high", g => g with { Lod = 1, Far = 0 }),
        new("medium", g => g with { Lod = 2, Far = 80 }),
        new("low", g => g with { Lod = 4, Far = 40 }),
    ]);

    /// <summary>Every row, in the order the screen shows them.</summary>
    public static readonly IReadOnlyList<Row> Rows = [Resolution, Shadows, Edges, Textures, Detail];

    /// <summary>The qualities, from the best down.</summary>
    public static readonly IReadOnlyList<string> Qualities = ["high", "medium", "low"];

    /// <summary>The settings of quality <paramref name="key"/>, high, medium or low: every row set as
    /// it says, on <paramref name="from"/> (High's) for what no row sets.</summary>
    public static Graphics Quality(string key, Graphics? from = null) => key switch
    {
        "high" => Set(from, ("resolution", "100"), ("shadows", "high"), ("edges", "4x"), ("textures", "16x"), ("detail", "high")),
        "medium" => Set(from, ("resolution", "100"), ("shadows", "medium"), ("edges", "2x"), ("textures", "8x"), ("detail", "medium")),
        "low" => Set(from, ("resolution", "75"), ("shadows", "medium"), ("edges", "2x"), ("textures", "4x"), ("detail", "low")),
        _ => throw new ArgumentException($"--quality takes high, medium or low, not {key}"),
    };

    /// <summary>Which quality <paramref name="graphics"/> is, or -1 when it's none of them, each row
    /// set its own way.</summary>
    public static int QualityOf(Graphics graphics)
    {
        for (var i = 0; i < Qualities.Count; i++)
        {
            if (Rows.All(row => row.Of(graphics) == row.Of(Quality(Qualities[i]))))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>The settings the player keeps: each row's key with its choice's, for the rows that
    /// hold one of their choices.</summary>
    public static IReadOnlyDictionary<string, string> Keep(Graphics graphics)
    {
        var kept = new Dictionary<string, string>();
        foreach (var row in Rows)
        {
            var chosen = row.Of(graphics);
            if (chosen >= 0)
            {
                kept[row.Key] = row.Choices[chosen].Key;
            }
        }
        return kept;
    }

    /// <summary>The settings the player kept (<see cref="Keep"/>): High (or <paramref name="from"/>),
    /// with each row they chose set to their choice; a row or a choice the game no longer has is
    /// left as it was.</summary>
    public static Graphics Kept(IReadOnlyDictionary<string, string> kept, Graphics? from = null)
    {
        var graphics = from ?? new Graphics();
        foreach (var row in Rows)
        {
            if (kept.TryGetValue(row.Key, out var key) && row.Choices.FirstOrDefault(choice => choice.Key == key) is { } choice)
            {
                graphics = choice.Set(graphics);
            }
        }
        return graphics;
    }

    private static Graphics Set(Graphics? from, params (string Row, string Choice)[] choices) =>
        Kept(choices.ToDictionary(choice => choice.Row, choice => choice.Choice), from);

    private static Choice Scale(string key, double scale) => new(key, g => g with { Scale = scale });

    private static Choice Smoothing(string key, int msaa, bool smaa) => new(key, g => g with { Msaa = msaa, Smaa = smaa, Fxaa = false });
}

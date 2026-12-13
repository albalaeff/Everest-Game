using System;

namespace Everest.Core;

/// <summary>
/// The Godot game's own colours (#406), for an interface that stands back from the mountain: words
/// in the snow's white, brighter where chosen; the fixed rope's orange for the one mark that says
/// what's chosen; the ice's pale blue for the small words over a title; red for danger alone; and
/// the night's dark glass behind words wherever the mountain could be bright behind them
/// (docs/design/godot-interface.md).
/// </summary>
public static class Palette
{
    /// <summary>Words, and the chosen line's; the line not chosen; a line under another, and the hints.</summary>
    public static readonly Rgba Snow = Rgba.Hex("#f3f6fa");
    public static readonly Rgba Mist = Snow.WithAlpha(0.76);
    public static readonly Rgba Faint = Snow.WithAlpha(0.7);

    /// <summary>The mark beside what's chosen, and the words on the rope's orange.</summary>
    public static readonly Rgba Rope = Rgba.Hex("#ff8a3d");
    public static readonly Rgba RopeInk = Rgba.Hex("#1f0d02");

    /// <summary>The small words over a title.</summary>
    public static readonly Rgba Ice = Rgba.Hex("#a9dcff");

    public static readonly Rgba Danger = Rgba.Hex("#ff5a4f");

    /// <summary>The night: the curtain between the menu and the climb, and the darkest of the shade.</summary>
    public static readonly Rgba Night = Rgba.Hex("#04070e");

    /// <summary>The shade over the mountain where the menu's words stand: how dark at the screen's
    /// left edge, and how dark still over the words' column, a third of the way across.</summary>
    public static readonly Rgba ShadeAtEdge = Night.WithAlpha(0.86);
    public static readonly Rgba ShadeAtWords = Night.WithAlpha(0.72);

    /// <summary>Dark glass behind words over the mountain: a hint, a panel.</summary>
    public static readonly Rgba Glass = new(7, 11, 20, 0.74);

    /// <summary>The climb's screen's dark glass (#406): behind the instruments, the keys, Pemba's
    /// words and a coach's card, all over a mountain that is mostly white; its red for a warning
    /// (the sun on the ice); a sheet's glass, darker still.</summary>
    public static readonly Rgba Plate = new(9, 14, 25, 0.86);
    public static readonly Rgba PlateDanger = new(96, 20, 16, 0.9);
    public static readonly Rgba SheetGlass = new(7, 11, 20, 0.9);

    /// <summary>The sun, in the sun's gold: its picture over the instruments.</summary>
    public static readonly Rgba Sun = Rgba.Hex("#ffd36b");

    /// <summary>Rules and edges, and the glass of a chosen line.</summary>
    public static readonly Rgba Hairline = new(255, 255, 255, 0.16);
    public static readonly Rgba Chosen = new(255, 255, 255, 0.08);

    /// <summary>The contrast between words in <paramref name="words"/> and what's behind them,
    /// <paramref name="behind"/> over <paramref name="ground"/>, as WCAG 2.2 counts it.</summary>
    public static double Contrast(Rgba words, Rgba behind, Rgba ground)
    {
        var back = Over(behind, ground);
        var front = Over(words, back);
        var (light, dark) = (Luminance(front), Luminance(back));
        if (light < dark)
        {
            (light, dark) = (dark, light);
        }
        return (light + 0.05) / (dark + 0.05);
    }

    /// <summary><paramref name="top"/> laid over an opaque <paramref name="under"/>.</summary>
    private static Rgba Over(Rgba top, Rgba under) => new(
        (byte)Math.Round(top.R * top.A + under.R * (1 - top.A)),
        (byte)Math.Round(top.G * top.A + under.G * (1 - top.A)),
        (byte)Math.Round(top.B * top.A + under.B * (1 - top.A)));

    private static double Luminance(Rgba colour) =>
        0.2126 * Linear(colour.R) + 0.7152 * Linear(colour.G) + 0.0722 * Linear(colour.B);

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}

using System;
using System.Collections.Generic;

namespace Everest.Core.Devices;

/// <summary>A bar of a segment screen: its corners, in the units of the digits' height from the top
/// left, and whether it's lit.</summary>
public sealed record SegmentBar(IReadOnlyList<(double X, double Y)> Corners, bool Lit);

/// <summary>
/// A segment screen's digits (#486, today's <c>SegmentDigits</c>, #284), as a radio's and a weather
/// meter's are: each digit seven bars in a cell of its own, the top leaning right as an LCD's figures
/// do; the bars it doesn't light still there on the glass, faint, as an unlit segment shows; a decimal
/// point after any digit, and a minus in a cell of its own. Right-aligned in its cells, as a meter's
/// number is. It writes the few letters a meter's hints need too, "SPd", "dEG" and "chiLL"
/// (gear.wind-meter-layout).
/// </summary>
public sealed class SegmentDigits
{
    /// <summary>Which bars each character lights: a to f clockwise from the top, g the middle.</summary>
    private static readonly Dictionary<char, string> Lit = new()
    {
        ['S'] = "acdfg",
        ['P'] = "abefg",
        ['d'] = "bcdeg",
        ['E'] = "adefg",
        ['G'] = "acdef",
        ['c'] = "deg",
        ['h'] = "cefg",
        ['i'] = "e",
        ['L'] = "def",
        ['0'] = "abcdef",
        ['1'] = "bc",
        ['2'] = "abdeg",
        ['3'] = "abcdg",
        ['4'] = "bcfg",
        ['5'] = "acdfg",
        ['6'] = "acdefg",
        ['7'] = "abc",
        ['8'] = "abcdefg",
        ['9'] = "abcdfg",
        ['-'] = "g",
        ['−'] = "g",
        [' '] = "",
    };

    private const string Bars = "abcdefg";

    /// <summary>A digit's width and a bar's thickness, as shares of its height; the gap between two
    /// bars' ends, the space a cell leaves for its decimal point, and how far the top leans right.</summary>
    private const double Wide = 0.54;
    private const double Thick = 0.13;
    private const double Gap = 0.025;
    private const double PointRoom = 0.24;
    private const double Lean = 0.09;

    public SegmentDigits(int cells, double height)
    {
        if (cells < 1 || !(height > 0))
        {
            throw new ArgumentException($"A segment screen needs whole cells and a height: {cells}, {height}");
        }
        Cells = cells;
        Height = height;
    }

    public int Cells { get; }

    public double Height { get; }

    /// <summary>The width its cells take, the lean of the top included.</summary>
    public double Width => Cells * Pitch + Lean * Height;

    /// <summary>From one cell to the next: a digit and its decimal point's room.</summary>
    private double Pitch => (Wide + PointRoom) * Height;

    /// <summary>The bars of <paramref name="text"/>, lit and faint, right-aligned in the cells.</summary>
    public IReadOnlyList<SegmentBar> Draw(string text)
    {
        var shown = Characters(text);
        var blank = Cells - shown.Count;
        var bars = new List<SegmentBar>();
        for (var cell = 0; cell < Cells; cell++)
        {
            var (character, point) = cell - blank >= 0 ? shown[cell - blank] : (' ', false);
            var lit = Lit[character];
            var left = cell * Pitch;
            foreach (var bar in Bars)
            {
                bars.Add(Bar(bar, left, lit.Contains(bar)));
            }
            bars.Add(Point(left, point));
        }
        return bars;
    }

    /// <summary>The characters one to a cell, each with whether a decimal point follows it.</summary>
    private List<(char Character, bool Point)> Characters(string text)
    {
        var shown = new List<(char Character, bool Point)>();
        foreach (var character in text)
        {
            if (character == '.' && shown.Count > 0 && !shown[^1].Point)
            {
                shown[^1] = (shown[^1].Character, true);
            }
            else if (Lit.ContainsKey(character))
            {
                shown.Add((character, false));
            }
            else
            {
                throw new ArgumentException($"A segment screen can't show “{character}” in “{text}”", nameof(text));
            }
        }
        if (shown.Count > Cells)
        {
            throw new ArgumentException($"“{text}” needs more than the screen's {Cells} cells", nameof(text));
        }
        return shown;
    }

    /// <summary>One bar of a digit whose cell starts at <paramref name="left"/>: a long hexagon
    /// between two ends.</summary>
    private SegmentBar Bar(char name, double left, bool lit)
    {
        var thick = Thick * Height;
        var wide = Wide * Height;
        var gap = Gap * Height;
        var (x0, x1) = (left + thick / 2, left + wide - thick / 2);
        var (top, middle, bottom) = (thick / 2, Height / 2, Height - thick / 2);
        var (fromX, fromY, toX, toY) = name switch
        {
            'a' => (x0, top, x1, top),
            'b' => (x1, top, x1, middle),
            'c' => (x1, middle, x1, bottom),
            'd' => (x0, bottom, x1, bottom),
            'e' => (x0, middle, x0, bottom),
            'f' => (x0, top, x0, middle),
            _ => (x0, middle, x1, middle),
        };
        var across = fromY == toY;
        var half = thick / 2;
        var (start, end) = across ? (fromX + gap, toX - gap) : (fromY + gap, toY - gap);
        (double, double) Along(double at, double side) => across ? (at, fromY + side) : (fromX + side, at);
        return new SegmentBar(Leaned([Along(start, 0), Along(start + half, -half), Along(end - half, -half), Along(end, 0), Along(end - half, half), Along(start + half, half)]), lit);
    }

    /// <summary>The decimal point after a digit whose cell starts at <paramref name="left"/>.</summary>
    private SegmentBar Point(double left, bool lit)
    {
        var size = Thick * Height * 1.1;
        var x = left + (Wide + PointRoom / 2) * Height - size / 2;
        var y = Height - size;
        return new SegmentBar(Leaned([(x, y), (x + size, y), (x + size, y + size), (x, y + size)]), lit);
    }

    /// <summary>Points of a cell, the top leaned right.</summary>
    private List<(double X, double Y)> Leaned(IEnumerable<(double X, double Y)> points)
    {
        var leaned = new List<(double X, double Y)>();
        foreach (var (x, y) in points)
        {
            leaned.Add((x + Lean * (Height - y), y));
        }
        return leaned;
    }
}

using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A level drawn as a row of marks rising from left to right (#489, Your climber), as many lit as the
/// level is high: bars for how much the climber trains, as a signal's strength is drawn, or peaks for
/// how high they've climbed, a hill to an eight-thousander. None lit is the lowest answer.
/// </summary>
public sealed partial class LevelMarks : Control
{
    private readonly int _marks;
    private readonly int _lit;
    private readonly bool _peaks;

    /// <summary><paramref name="lit"/> of <paramref name="marks"/> marks lit, drawn as peaks if
    /// <paramref name="peaks"/>, else as bars.</summary>
    public LevelMarks(int marks, int lit, bool peaks)
    {
        _marks = marks;
        _lit = lit;
        _peaks = peaks;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override Vector2 _GetMinimumSize()
    {
        var width = Constant("level_width");
        var gap = Constant("level_gap");
        // Peaks stand wider than bars, their feet overlapping as a range's do.
        var each = _peaks ? width * 1.9f : width;
        var step = _peaks ? width * 1.25f : width + gap;
        return new Vector2(each + step * (_marks - 1), Constant("level_high"));
    }

    public override void _Draw()
    {
        var width = Constant("level_width");
        var gap = Constant("level_gap");
        var low = (float)Constant("level_low");
        var high = (float)Constant("level_high");
        var bottom = Size.Y;
        var lit = Palette.Snow.Paint();
        var unlit = Palette.Snow.WithAlpha(0.2).Paint();
        for (var i = 0; i < _marks; i++)
        {
            var height = low + (high - low) * (_marks == 1 ? 1 : i / (float)(_marks - 1));
            var colour = i < _lit ? lit : unlit;
            if (_peaks)
            {
                var foot = width * 1.9f;
                var left = i * width * 1.25f;
                // The higher peaks in front, so a range reads from low to high.
                DrawColoredPolygon([new Vector2(left, bottom), new Vector2(left + foot / 2, bottom - height), new Vector2(left + foot, bottom)], colour);
                if (i < _lit)
                {
                    // Snow on the summit: a darker notch under its tip.
                    var cap = height * 0.32f;
                    DrawPolyline([new Vector2(left + foot / 2 - cap * 0.55f, bottom - height + cap), new Vector2(left + foot / 2 - cap * 0.18f, bottom - height + cap * 0.78f), new Vector2(left + foot / 2 + cap * 0.18f, bottom - height + cap * 1.02f), new Vector2(left + foot / 2 + cap * 0.55f, bottom - height + cap)], Palette.Night.WithAlpha(0.55).Paint(), Math.Max(1, width / 8f), true);
                }
            }
            else
            {
                var left = i * (width + gap);
                var bar = new StyleBoxFlat { BgColor = colour, AntiAliasing = true };
                bar.SetCornerRadiusAll((int)Math.Max(1, width / 4f));
                DrawStyleBox(bar, new Rect2(left, bottom - height, width, height));
            }
        }
    }

    private int Constant(string name) => GetThemeConstant(name, BaseCampTheme.BaseCamp);
}

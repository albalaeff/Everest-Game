using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The time a climb took against the hours the sources give it the first time (#488): a line of
/// hours from nought, the sources' hours on it as a band of the ice's blue, with their reach in words
/// under it, and the climb's own time a mark of the rope's orange, so a glance says whether it was
/// quick, as most are, or slow.
/// </summary>
public sealed partial class TimeBar : Control
{
    private readonly double _took;
    private readonly double _min;
    private readonly double _max;
    private readonly string _band;

    /// <param name="took">The climb's time, in hours.</param>
    /// <param name="min">The sources' fewest hours the first time.</param>
    /// <param name="max">And the most.</param>
    /// <param name="band">The sources' hours in words, under their band.</param>
    public TimeBar(double took, double min, double max, string band)
    {
        _took = took;
        _min = min;
        _max = max;
        _band = band;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var line = GetThemeConstant("line", GameTheme.Debriefing);
        var font = GetThemeFont("font", GameTheme.TileCaption);
        var fontSize = GetThemeFontSize("font_size", GameTheme.TileCaption);
        // Whole hours to past the most the sources give, and past the climb's own.
        var span = Math.Ceiling(Math.Max(_max * 1.25, _took * 1.12));
        var width = Size.X;
        float X(double hours) => (float)(Math.Clamp(hours / span, 0, 1) * width);
        var y = Size.Y * 0.36f;

        DrawLine(new Vector2(0, y), new Vector2(width, y), Palette.Hairline.Paint(), line, true);
        for (var hour = 0; hour <= span; hour += 2)
        {
            var x = X(hour);
            DrawLine(new Vector2(x, y - line * 2), new Vector2(x, y + line * 2), Palette.Hairline.Paint(), Math.Max(1, line / 2f), true);
        }
        var band = new Rect2(X(_min), y - line * 3, X(_max) - X(_min), line * 6);
        var ice = Palette.Ice.Paint();
        DrawStyleBox(Rounded(ice with { A = 0.3f }, ice with { A = 0.85f }, band.Size.Y / 2, Math.Max(1, line / 2)), band);
        var bandSize = font.GetStringSize(_band, HorizontalAlignment.Left, -1, fontSize);
        var bandX = Math.Clamp(band.GetCenter().X - bandSize.X / 2, 0, width - bandSize.X);
        DrawString(font, new Vector2(bandX, Size.Y - font.GetDescent(fontSize)), _band, HorizontalAlignment.Left, -1, fontSize, Palette.Ice.Paint());

        // The climb's own time: a mark of the rope's orange, on a dark halo so it stands off the band.
        var mark = X(_took);
        var rope = Palette.Rope.Paint();
        var halo = Palette.Night.WithAlpha(0.8).Paint();
        DrawLine(new Vector2(mark, y - line * 6), new Vector2(mark, y + line * 6), halo, line * 3, true);
        DrawLine(new Vector2(mark, y - line * 6), new Vector2(mark, y + line * 6), rope, line * 1.4f, true);
        var head = line * 4.5f;
        Vector2[] triangle = [new(mark - head, y - line * 6 - head * 1.3f), new(mark + head, y - line * 6 - head * 1.3f), new(mark, y - line * 6)];
        DrawColoredPolygon(triangle, rope);
    }

    private static StyleBoxFlat Rounded(Color fill, Color edge, float radius, int border)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = edge, AntiAliasing = true };
        box.SetBorderWidthAll(border);
        box.SetCornerRadiusAll((int)Math.Round(radius));
        return box;
    }
}

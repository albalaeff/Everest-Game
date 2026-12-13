using System;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A thin meter (#406): how full a bottle is, how heavy a pack: a hairline track, filled from the
/// left in its colour, with a tick where a limit stands, if it has one.
/// </summary>
public sealed partial class Gauge : Control
{
    private double _share;
    private double? _tick;

    public Color Fill { get; set; } = new(1, 1, 1, 0.92f);

    public Color Track { get; set; } = new(1, 1, 1, 0.16f);

    public Color TickColour { get; set; } = new(1, 0.54f, 0.24f);

    public Gauge()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Fills <paramref name="share"/> of the meter, with a tick at <paramref name="tick"/> of it.</summary>
    public void Show(double share, double? tick = null)
    {
        _share = Math.Clamp(share, 0, 1);
        _tick = tick is { } at ? Math.Clamp(at, 0, 1) : null;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var size = Size;
        var radius = size.Y / 2;
        DrawRect(new Rect2(0, 0, size.X, size.Y), Track);
        DrawRect(new Rect2(0, 0, (float)(size.X * _share), size.Y), Fill);
        if (_tick is { } tick)
        {
            var x = (float)(size.X * tick);
            DrawRect(new Rect2(x - radius, -size.Y * 1.25f, size.Y, size.Y * 3.5f), TickColour);
        }
    }
}

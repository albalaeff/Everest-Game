using System;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A round dial (#406, the self-check): a faint ring, filled clockwise from the top in its colour by
/// how much there is, round at both ends, with what it reads in the middle (a number, a glyph).
/// </summary>
public sealed partial class Dial : Container
{
    private double _share;
    private Color _fill = Colors.White;

    public Dial()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Fills <paramref name="share"/> of the ring in <paramref name="fill"/>.</summary>
    public void Show(double share, Color fill)
    {
        _share = Math.Clamp(share, 0, 1);
        _fill = fill;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationSortChildren)
        {
            foreach (var child in GetChildren())
            {
                if (child is Control control)
                {
                    var size = control.GetCombinedMinimumSize();
                    FitChildInRect(control, new Rect2((Size - size) / 2, size));
                }
            }
        }
        else if (what == NotificationThemeChanged)
        {
            UpdateMinimumSize();
        }
    }

    public override Vector2 _GetMinimumSize()
    {
        var size = GetThemeConstant("dial", GameTheme.Sheet);
        return new Vector2(size, size);
    }

    public override void _Draw()
    {
        var width = GetThemeConstant("dial_line", GameTheme.Sheet);
        var centre = Size / 2;
        var radius = Math.Min(Size.X, Size.Y) / 2 - width / 2f - 1;
        DrawArc(centre, radius, 0, Mathf.Tau, 96, new Color(1, 1, 1, 0.12f), width, true);
        if (_share <= 0)
        {
            return;
        }
        var start = -Mathf.Pi / 2;
        var end = start + (float)(Mathf.Tau * _share);
        DrawArc(centre, radius, start, end, Math.Max(8, (int)(96 * _share)), _fill, width, true);
        foreach (var angle in new[] { start, end })
        {
            DrawCircle(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, width / 2f, _fill);
        }
    }
}

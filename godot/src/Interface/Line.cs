using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A line of a screen that can be chosen (#406): a menu's line or a setting's row. One line of a
/// screen is chosen at a time, by the arrow keys, the gamepad's D-pad or stick, or the mouse over it,
/// and it stands out the same however it was chosen: the rope's orange mark at its left, a glass
/// behind it fading to the right, its words brighter and a little to the right. It lights up and
/// down over a moment, never at a jump.
/// </summary>
public abstract partial class Line : Container
{
    /// <summary>How bright a line's words are while it isn't chosen: the palette's mist.</summary>
    public static readonly float Dim = (float)Palette.Mist.A;

    private Tween? _tween;
    private float _lit;

    /// <summary>The line's name, in capitals.</summary>
    protected Label NameLabel { get; } = new() { ThemeTypeVariation = GameTheme.LineName, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>What the line is called in the code, to choose it again when the screen is built anew
    /// (in another language, say).</summary>
    public string Key { get; init; } = "";

    /// <summary>What the line holds: its words, laid out inside its margins.</summary>
    protected abstract Control Content { get; }

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(Content);
        Glow(HasFocus() ? 1 : 0);
    }

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationFocusEnter:
                Light(1);
                break;
            case NotificationFocusExit:
                Light(0);
                break;
            case NotificationMouseEnter:
                if (!HasFocus())
                {
                    GrabFocus();
                }
                break;
            case NotificationSortChildren:
                Fit();
                break;
            case NotificationThemeChanged:
                UpdateMinimumSize();
                QueueSort();
                QueueRedraw();
                break;
        }
    }

    public override Vector2 _GetMinimumSize()
    {
        var inner = Content.GetCombinedMinimumSize();
        return new Vector2(
            inner.X + Margin("left") + Margin("right") + Margin("shift"),
            inner.Y + Margin("top") + Margin("bottom"));
    }

    public override void _Draw()
    {
        if (_lit <= 0.001f)
        {
            return;
        }
        var size = Size;
        var glass = GetThemeColor("glass", GameTheme.Line);
        var lit = glass with { A = glass.A * _lit };
        var clear = glass with { A = 0 };
        // The glass fades out before the line's end, so it never shows a box's edge.
        var reach = size.X * 0.72f;
        DrawPolygon([new Vector2(0, 0), new Vector2(reach, 0), new Vector2(reach, size.Y), new Vector2(0, size.Y)], [lit, clear, clear, lit]);
        // The mark grows from the line's middle as it lights up.
        var mark = GetThemeColor("mark", GameTheme.Line);
        var height = size.Y * (0.35f + 0.65f * _lit);
        DrawRect(new Rect2(0, (size.Y - height) / 2, Margin("mark"), height), mark with { A = mark.A * _lit });
    }

    /// <summary>The line's words take <paramref name="lit"/> of the way from dim to bright: for a
    /// setting's choices, which stay bright or dim by what's chosen.</summary>
    protected virtual void Brighten(float lit)
    {
        NameLabel.Modulate = new Color(1, 1, 1, Mathf.Lerp(Dim, 1, lit));
    }

    protected int Margin(string name) => GetThemeConstant(name, GameTheme.Line);

    private void Light(float to)
    {
        _tween?.Kill();
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        _tween.TweenMethod(Callable.From<float>(Glow), _lit, to, 0.16).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void Glow(float lit)
    {
        _lit = lit;
        Brighten(lit);
        Fit();
        QueueRedraw();
    }

    private void Fit()
    {
        var shift = Margin("shift") * _lit;
        var left = Margin("left") + shift;
        FitChildInRect(Content, new Rect2(left, Margin("top"), Math.Max(0, Size.X - left - Margin("right")), Math.Max(0, Size.Y - Margin("top") - Margin("bottom"))));
    }
}

using System;
using Everest.Core;
using Everest.Core.God;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The day as a band of its sky (#485, the god mode's sheet): midnight's blue at either end, the dawn's
/// gold, the day's pale blue, the dusk; a white needle at the mountain's time now, its time over it. Chosen as a square
/// of a sheet is (its edge turns orange), left and right move an orange needle half an hour at a time,
/// its time over it, and Enter sets the clock on to it; the mouse over it moves the needle, and a click
/// sets it.
/// </summary>
public sealed partial class DayBand : Control
{
    /// <summary>How far a key moves the needle, and the steps the mouse's needle stands on, in minutes.</summary>
    private const int KeyStep = 30;
    private const int MouseStep = 15;

    /// <summary>The sky through the day: an hour and its colour, the colours between them blended.</summary>
    private static readonly (double Hour, Color Sky)[] Sky =
    [
        (0, new Color("#0b1630")),
        (4.4, new Color("#14244c")),
        (5.4, new Color("#3d3f7a")),
        (6.1, new Color("#ef8a56")),
        (7.0, new Color("#f5c27c")),
        (8.4, new Color("#9fd0f2")),
        (12, new Color("#cfeaff")),
        (16, new Color("#9fd0f2")),
        (17.6, new Color("#f5c27c")),
        (18.4, new Color("#ee7f4f")),
        (19.2, new Color("#3d3f7a")),
        (20.2, new Color("#14244c")),
        (24, new Color("#0b1630")),
    ];

    private readonly StyleBoxFlat _glass = new() { AntiAliasing = true };
    private double _now;
    private double? _chosen;
    private float _lit;
    private Tween? _tween;

    public DayBand()
    {
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    /// <summary>The time the needle is moved to, if it's moved, in hours.</summary>
    public event Action<double?>? Chosen;

    /// <summary>Said to set the clock on to a time, in hours.</summary>
    public event Action<double>? Pressed;

    /// <summary>The mountain's time now, in hours.</summary>
    public double Now
    {
        get => _now;
        set
        {
            if (Math.Abs(value - _now) > 1 / 120.0)
            {
                _now = value;
                QueueRedraw();
            }
        }
    }

    /// <summary>The time the needle is moved to, if it is.</summary>
    public double? Moved => _chosen;

    public override Vector2 _GetMinimumSize() => new(0, GetThemeConstant("glyph_tile", GameTheme.Sheet));

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationFocusEnter:
                Light(1);
                Chosen?.Invoke(_chosen);
                break;
            case NotificationFocusExit:
                Light(0);
                Choose(null);
                break;
            case NotificationMouseEnter:
                if (!HasFocus())
                {
                    GrabFocus();
                }
                break;
            case NotificationMouseExit:
                Choose(null);
                break;
            case NotificationThemeChanged:
                UpdateMinimumSize();
                QueueRedraw();
                break;
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        var step = input.IsActionPressed("ui_left", allowEcho: true) ? -KeyStep : input.IsActionPressed("ui_right", allowEcho: true) ? KeyStep : 0;
        if (step != 0)
        {
            AcceptEvent();
            Choose(GodRoute.Step(_chosen ?? _now, step));
            return;
        }
        switch (input)
        {
            case InputEventMouseMotion motion:
                Choose(GodRoute.OnBand(Share(motion.Position.X), MouseStep));
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                AcceptEvent();
                Set(GodRoute.OnBand(Share(click.Position.X), MouseStep));
                break;
            default:
                if (input.IsActionPressed("ui_accept") && !input.IsEcho() && _chosen is { } chosen)
                {
                    AcceptEvent();
                    Set(chosen);
                }
                break;
        }
    }

    public override void _Draw()
    {
        var size = Size;
        var line = Math.Max(1, GetThemeConstant("line", GameTheme.Hud));
        var corner = GetThemeConstant("tile_corner", GameTheme.Sheet);
        _glass.SetCornerRadiusAll(corner);
        _glass.BgColor = new Color(1, 1, 1, Mathf.Lerp(0.04f, 0.07f, _lit));
        _glass.BorderColor = new Color(1, 1, 1, 0.1f).Lerp(Palette.Rope.Paint(), _lit);
        _glass.SetBorderWidthAll((int)Math.Round(Mathf.Lerp(1, line, _lit)));
        DrawStyleBox(_glass, new Rect2(Vector2.Zero, size));

        var band = Band();
        // The sky, blended from hour to hour, its ends rounded.
        var radius = band.Size.Y / 2;
        var points = new System.Collections.Generic.List<Vector2>();
        var colours = new System.Collections.Generic.List<Color>();
        for (var i = 0; i < Sky.Length; i++)
        {
            var x = band.Position.X + (float)(Sky[i].Hour / 24) * band.Size.X;
            points.Add(new Vector2(x, band.Position.Y));
            points.Add(new Vector2(x, band.End.Y));
            colours.Add(Sky[i].Sky);
            colours.Add(Sky[i].Sky);
        }
        var indices = new System.Collections.Generic.List<int>();
        for (var i = 0; i + 1 < Sky.Length; i++)
        {
            var (a, b, c, d) = (i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3);
            indices.AddRange([a, c, b, b, c, d]);
        }
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), [.. indices], [.. points], [.. colours]);
        // Round the ends with the night's own colour, and edge it with a hairline.
        DrawCircle(new Vector2(band.Position.X, band.Position.Y + radius), radius, Sky[0].Sky);
        DrawCircle(new Vector2(band.End.X, band.Position.Y + radius), radius, Sky[^1].Sky);

        // The hours under it: six, noon and six.
        var font = GetThemeFont("font", GameTheme.Chip);
        var fontSize = (int)(GetThemeFontSize("font_size", GameTheme.Chip) * 0.8f);
        foreach (var hour in new[] { 6, 12, 18 })
        {
            var x = band.Position.X + hour / 24f * band.Size.X;
            DrawLine(new Vector2(x, band.End.Y + line), new Vector2(x, band.End.Y + line * 3), Palette.Hairline.Paint(), Math.Max(1, line / 2f));
            var text = $"{hour:00}";
            var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;
            DrawString(font, new Vector2(x - width / 2, band.End.Y + line * 4 + fontSize), text, HorizontalAlignment.Left, -1, fontSize, Palette.Faint.Paint());
        }

        // Now: a white needle through the band; the time chosen: an orange one, its time over it.
        // The time now over its needle, unless a chosen time is over its own.
        Needle(band, _now, Palette.Snow.Paint(), line, _chosen is null ? Readouts.Clock(_now) : null, false);
        if (_chosen is { } chosen)
        {
            Needle(band, chosen, Palette.Rope.Paint(), line, Readouts.Clock(chosen), true);
        }
    }

    private void Needle(Rect2 band, double hours, Color colour, int line, string? time, bool pill)
    {
        var x = band.Position.X + (float)(hours / 24) * band.Size.X;
        var halo = Palette.Night.WithAlpha(0.7).Paint();
        var reach = line * 2.5f;
        DrawLine(new Vector2(x, band.Position.Y - reach), new Vector2(x, band.End.Y + reach), halo, line * 2.5f, true);
        DrawLine(new Vector2(x, band.Position.Y - reach), new Vector2(x, band.End.Y + reach), colour, line, true);
        if (time is null)
        {
            return;
        }
        var font = GetThemeFont("font", GameTheme.TileCount);
        var fontSize = GetThemeFontSize("font_size", GameTheme.TileCount);
        var size = font.GetStringSize(time, HorizontalAlignment.Left, -1, fontSize);
        var pad = new Vector2(fontSize * 0.5f, fontSize * 0.2f);
        var box = new Rect2(x - size.X / 2 - pad.X, band.Position.Y - reach - size.Y - pad.Y * 2 - line, size.X + pad.X * 2, size.Y + pad.Y * 2);
        box.Position = new Vector2(Math.Clamp(box.Position.X, line, Size.X - box.Size.X - line), box.Position.Y);
        if (pill)
        {
            var round = new StyleBoxFlat { BgColor = colour, AntiAliasing = true };
            round.SetCornerRadiusAll((int)(box.Size.Y / 2));
            DrawStyleBox(round, box);
        }
        DrawString(font, new Vector2(box.Position.X + pad.X, box.Position.Y + pad.Y + font.GetAscent(fontSize)), time, HorizontalAlignment.Left, -1, fontSize, (pill ? Palette.RopeInk : Palette.Snow).Paint());
    }

    /// <summary>The band inside the box: room above it for the chosen time, under it for the hours.</summary>
    private Rect2 Band()
    {
        var line = Math.Max(1, GetThemeConstant("line", GameTheme.Hud));
        var height = line * 7f;
        var across = GetThemeConstant("tile_inset", GameTheme.Sheet) * 1.6f + height / 2;
        var middle = Size.Y * 0.55f;
        return new Rect2(across, middle - height / 2, Math.Max(1, Size.X - across * 2), height);
    }

    private double Share(float x)
    {
        var band = Band();
        return (x - band.Position.X) / band.Size.X;
    }

    private void Choose(double? hours)
    {
        if (_chosen == hours)
        {
            return;
        }
        _chosen = hours;
        QueueRedraw();
        Chosen?.Invoke(hours);
    }

    private void Set(double hours)
    {
        Pressed?.Invoke(hours);
        _now = hours;
        Choose(null);
    }

    private void Light(float to)
    {
        _tween?.Kill();
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        _tween.TweenMethod(Callable.From<float>(lit =>
        {
            _lit = lit;
            QueueRedraw();
        }), _lit, to, 0.14).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }
}

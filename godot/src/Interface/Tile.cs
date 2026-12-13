using System;
using System.Collections.Generic;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A thing in a sheet's grid (#406, docs/design/godot-interface.md → Sheets): its picture large on a
/// square of glass, how many in the corner, chosen as a menu's line is (the arrow keys, the D-pad,
/// the mouse over it) and lit the rope's orange round its edge while it's chosen, the picture a
/// little larger. A thing there's none of is drawn faint. Its name and what it's for are said once,
/// under the grid, for the one that's chosen, rather than on every square. Enter, the gamepad's A or a
/// click uses it; the one in force of a row (the god mode's weather, #485) is underlined in orange.
/// A square can also carry a thin meter inside its foot (how full the bottles are), a ring of the
/// rope's orange round its edge (how far a chore in hand has gone, #487) and a small mark on the
/// danger's red in its corner (what a chore lacks).
/// </summary>
public sealed partial class Tile : Control
{
    private readonly TextureRect _picture;
    private readonly Label? _count;
    private double? _meter;
    private double? _progress;
    private readonly string _size;
    private readonly string _pictureSize;
    private readonly StyleBoxFlat _glass = new() { AntiAliasing = true };
    private Tween? _tween;
    private float _lit;
    private bool _inForce;

    /// <summary>A square <paramref name="size"/> (a theme constant of <see cref="GameTheme.Sheet"/>)
    /// with <paramref name="picture"/> on it, <paramref name="pictureSize"/> square, and
    /// <paramref name="count"/> in its corner, if any.</summary>
    public Tile(Texture2D picture, string? count, string size, string pictureSize, bool none = false)
    {
        _size = size;
        _pictureSize = pictureSize;
        None = none;
        _picture = new TextureRect
        {
            Texture = picture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (count is not null)
        {
            _count = new Label { Text = count, ThemeTypeVariation = GameTheme.TileCount, MouseFilter = MouseFilterEnum.Ignore };
            if (none)
            {
                _count.Modulate = new Color(1, 1, 1, 0.5f);
            }
        }
    }

    /// <summary>What the tile is called in the code, to choose it again when the sheet is built anew.</summary>
    public string Key { get; init; } = "";

    /// <summary>Whether there's none of the thing.</summary>
    public bool None { get; }

    /// <summary>Whether the thing is the one in force of its row (the weather held, the speed): the
    /// rope's orange under its picture, as a setting's choice in force is underlined.</summary>
    public bool InForce
    {
        get => _inForce;
        set
        {
            if (_inForce != value)
            {
                _inForce = value;
                QueueRedraw();
            }
        }
    }

    /// <summary>Said when the tile is chosen.</summary>
    public event Action<Tile>? Chosen;

    /// <summary>Said when the chosen tile is used: Enter, the gamepad's A, or a click.</summary>
    public event Action<Tile>? Pressed;

    /// <summary>Said when one of the thing is asked to be left (-, false) or taken (+, true), where
    /// the sheet listens for it (the pack at a camp).</summary>
    public event Action<Tile, bool>? Moved;

    /// <summary>How full the thing's meter is, 0 to 1, a thin bar inside the square's foot; none
    /// for a thing with no meter.</summary>
    public double? Meter
    {
        get => _meter;
        set
        {
            _meter = value is { } share ? Math.Clamp(share, 0, 1) : null;
            QueueRedraw();
        }
    }

    /// <summary>How far through the thing in hand is, 0 to 1, a ring of the rope's orange just inside
    /// the square's edge from the top's middle; none for a thing not in hand.</summary>
    public double? Progress
    {
        get => _progress;
        set
        {
            _progress = value is { } share ? Math.Clamp(share, 0, 1) : null;
            QueueRedraw();
        }
    }

    /// <summary>The colour the picture is drawn in: a line glyph's white tinted; the gear's pictures
    /// keep their own colours.</summary>
    public Color Tint
    {
        get => _picture.SelfModulate;
        init => _picture.SelfModulate = value;
    }

    /// <summary>A glyph (icons/ui/) on a small disc of the danger's red in the square's top right
    /// corner: what the thing lacks; none for a thing that lacks nothing.</summary>
    public string? Badge { get; init; }

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(_picture);
        if (_count is not null)
        {
            AddChild(_count);
        }
        Glow(HasFocus() ? 1 : 0);
    }

    public override void _Notification(int what)
    {
        switch ((long)what)
        {
            case NotificationFocusEnter:
                Light(1);
                Chosen?.Invoke(this);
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
            case NotificationThemeChanged:
                UpdateMinimumSize();
                Fit();
                break;
            case NotificationResized:
                Fit();
                break;
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_accept") && !input.IsEcho()
            || input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            Pressed?.Invoke(this);
        }
        else if (input is InputEventKey { Pressed: true, Echo: false } key
            && key.PhysicalKeycode is Godot.Key.Minus or Godot.Key.KpSubtract or Godot.Key.Equal or Godot.Key.KpAdd
            && Moved is not null)
        {
            Moved.Invoke(this, key.PhysicalKeycode is Godot.Key.Equal or Godot.Key.KpAdd);
            AcceptEvent();
        }
    }

    public override Vector2 _GetMinimumSize()
    {
        var size = GetThemeConstant(_size, GameTheme.Sheet);
        return new Vector2(size, size);
    }

    public override void _Draw()
    {
        var line = Math.Max(1, GetThemeConstant("line", GameTheme.Hud));
        var corner = GetThemeConstant("tile_corner", GameTheme.Sheet);
        _glass.SetCornerRadiusAll(corner);
        _glass.BgColor = new Color(1, 1, 1, Mathf.Lerp(0.055f, 0.12f, _lit));
        var edge = new Color(1, 1, 1, 0.1f).Lerp(Palette.Rope.Paint(), _lit);
        _glass.BorderColor = edge;
        _glass.SetBorderWidthAll((int)Math.Round(Mathf.Lerp(1, line, _lit)));
        DrawStyleBox(_glass, new Rect2(Vector2.Zero, Size));
        if (_meter is { } share)
        {
            var (track, height) = MeterRect();
            DrawRect(track, new Color(1, 1, 1, 0.16f));
            DrawRect(new Rect2(track.Position, new Vector2(track.Size.X * (float)share, height)), (share < 0.2 ? Palette.Rope : Palette.Ice).Paint());
        }
        if (_progress is { } progress)
        {
            Ring(corner, line, (float)progress);
        }
        if (Badge is { } badge)
        {
            var radius = Size.X * 0.15f;
            var centre = new Vector2(Size.X - radius * 0.55f, radius * 0.55f);
            DrawCircle(centre, radius + line, Palette.Night.Paint());
            DrawCircle(centre, radius, Palette.Danger.Paint());
            var glyph = radius * 1.25f;
            DrawTextureRect(Icons.Glyph(badge), new Rect2(centre - new Vector2(glyph, glyph) / 2, new Vector2(glyph, glyph)), false, Palette.Snow.Paint());
        }
        if (_inForce)
        {
            var width = Size.X * 0.3f;
            var height = Math.Max(2, line);
            var bar = new StyleBoxFlat { BgColor = Palette.Rope.Paint(), AntiAliasing = true };
            bar.SetCornerRadiusAll((int)Math.Ceiling(height / 2f));
            DrawStyleBox(bar, new Rect2((Size.X - width) / 2, Size.Y - corner * 0.75f - height, width, height));
        }
    }

    /// <summary>The meter's track, inside the square's foot, and how thick it is.</summary>
    private (Rect2 Track, float Height) MeterRect()
    {
        var inset = GetThemeConstant("tile_inset", GameTheme.Sheet);
        var height = Math.Max(2, GetThemeConstant("line", GameTheme.Hud) + 1);
        return (new Rect2(inset, Size.Y - inset * 0.7f - height, Size.X - inset * 2, height), height);
    }

    /// <summary>The ring of a thing in hand: a rounded square just inside the edge, traced from the
    /// top's middle clockwise as far as <paramref name="share"/> of the way round, on a faint track.</summary>
    private void Ring(int corner, int line, float share)
    {
        // Inside the square's edge, clear of the orange that lights the chosen one, on a faint track
        // all the way round, so that the part gone reads as a part of the whole.
        var width = line * 1.6f;
        var inset = GetThemeConstant("tile_inset", GameTheme.Sheet) * 0.5f + width / 2;
        var box = new Rect2(inset, inset, Size.X - inset * 2, Size.Y - inset * 2);
        var radius = Math.Max(1, Math.Min(corner - inset * 0.5f, Math.Min(box.Size.X, box.Size.Y) / 2));
        var points = RoundedEdge(box, radius);
        DrawPolyline([.. points], new Color(1, 1, 1, 0.14f), width, true);
        if (share <= 0)
        {
            return;
        }
        var lengths = new float[points.Count];
        for (var i = 1; i < points.Count; i++)
        {
            lengths[i] = lengths[i - 1] + points[i].DistanceTo(points[i - 1]);
        }
        var reach = lengths[^1] * share;
        var traced = new List<Vector2> { points[0] };
        for (var i = 1; i < points.Count; i++)
        {
            if (lengths[i] >= reach)
            {
                var part = (reach - lengths[i - 1]) / Math.Max(1e-6f, lengths[i] - lengths[i - 1]);
                traced.Add(points[i - 1].Lerp(points[i], part));
                break;
            }
            traced.Add(points[i]);
        }
        if (traced.Count < 2)
        {
            return;
        }
        DrawPolyline([.. traced], Palette.Rope.Paint(), width, true);
    }

    /// <summary>The edge of a rounded square, from the top's middle, clockwise, back to the start.</summary>
    private static List<Vector2> RoundedEdge(Rect2 box, float radius)
    {
        const int Steps = 8;
        var (left, top, right, bottom) = (box.Position.X, box.Position.Y, box.End.X, box.End.Y);
        var points = new List<Vector2> { new((left + right) / 2, top) };
        // Each corner's centre, and the angle its arc starts at, clockwise from the top right.
        (Vector2 Centre, float From)[] corners =
        [
            (new Vector2(right - radius, top + radius), -Mathf.Pi / 2),
            (new Vector2(right - radius, bottom - radius), 0),
            (new Vector2(left + radius, bottom - radius), Mathf.Pi / 2),
            (new Vector2(left + radius, top + radius), Mathf.Pi),
        ];
        foreach (var (centre, from) in corners)
        {
            for (var step = 0; step <= Steps; step++)
            {
                var angle = from + Mathf.Pi / 2 * step / Steps;
                points.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }
        points.Add(points[0]);
        return points;
    }

    private void Light(float to)
    {
        _tween?.Kill();
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        _tween.TweenMethod(Callable.From<float>(Glow), _lit, to, 0.14).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void Glow(float lit)
    {
        _lit = lit;
        _picture.Scale = Vector2.One * (1 + 0.07f * lit);
        _picture.Modulate = new Color(1, 1, 1, None ? Mathf.Lerp(0.28f, 0.45f, lit) : Mathf.Lerp(0.9f, 1, lit));
        QueueRedraw();
    }

    /// <summary>The picture in the middle, a little above it when a count stands under it; the count
    /// in the bottom right corner.</summary>
    private void Fit()
    {
        if (!IsInsideTree())
        {
            return;
        }
        var picture = GetThemeConstant(_pictureSize, GameTheme.Sheet);
        var lift = _count is null ? 0 : picture * 0.06f;
        _picture.Size = new Vector2(picture, picture);
        _picture.Position = (Size - _picture.Size) / 2 - new Vector2(0, lift);
        _picture.PivotOffset = _picture.Size / 2;
        if (_count is not null)
        {
            var inset = GetThemeConstant("tile_inset", GameTheme.Sheet);
            var size = _count.GetCombinedMinimumSize();
            _count.Size = size;
            _count.Position = Size - size - new Vector2(inset, inset * 0.55f);
        }
    }
}

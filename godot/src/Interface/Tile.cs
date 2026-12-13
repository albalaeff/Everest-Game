using System;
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
/// </summary>
public sealed partial class Tile : Control
{
    private readonly TextureRect _picture;
    private readonly Label? _count;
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
        if (_inForce)
        {
            var width = Size.X * 0.3f;
            var height = Math.Max(2, line);
            var bar = new StyleBoxFlat { BgColor = Palette.Rope.Paint(), AntiAliasing = true };
            bar.SetCornerRadiusAll((int)Math.Ceiling(height / 2f));
            DrawStyleBox(bar, new Rect2((Size.X - width) / 2, Size.Y - corner * 0.75f - height, width, height));
        }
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

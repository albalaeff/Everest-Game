using System;
using System.Collections.Generic;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A thing of the pack chosen at Base Camp (#489), drawn, not named: its picture as many times as a
/// climber carries it, the ones packed bright and the ones left in the tent faint, as today's pack
/// screen draws them, and how many at the right between two arrows, ‹ 2 L ›. The left and right
/// arrows (the gamepad's D-pad) leave one or take one; a click on a picture packs up to it, or
/// leaves the last one, and the mouse's wheel takes and leaves. Its name and what it's for stand on
/// the plate beside the screen while it's chosen.
/// </summary>
public sealed partial class PackLine : Line
{
    private readonly HBoxContainer _row = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly HBoxContainer _pictures = new() { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly HBoxContainer _answer = new() { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    private readonly Label _count = new() { ThemeTypeVariation = BaseCampTheme.RowValue, MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Label _less = new() { Text = "‹", ThemeTypeVariation = BaseCampTheme.Arrow, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _more = new() { Text = "›", ThemeTypeVariation = BaseCampTheme.Arrow, MouseFilter = MouseFilterEnum.Ignore };
    private readonly List<TextureRect> _shown = [];
    private Texture2D _picture = null!;
    private int _most;
    private Func<double> _counted = () => 0;
    private Func<double, bool> _set = _ => false;
    private Func<string> _written = () => "";
    private float _lit;

    /// <summary>Said when the count changes.</summary>
    public event Action? Changed;

    protected override Control Content => _row;

    /// <summary>Words the line: the thing's picture, the most a climber carries, how many are packed,
    /// what packs a count (true if it changed), and the count as the pack writes it.</summary>
    public PackLine Say(Texture2D picture, int most, Func<double> count, Func<double, bool> set, Func<string> written)
    {
        _picture = picture;
        _most = most;
        _counted = count;
        _set = set;
        _written = written;
        return this;
    }

    public override void _Ready()
    {
        // This icon row still owns Line's hidden label when the pack is rebuilt or closed.
        NameLabel.Visible = false;
        _row.AddChild(NameLabel);
        for (var i = 0; i < _most; i++)
        {
            var picture = new TextureRect
            {
                Texture = _picture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            _shown.Add(picture);
            _pictures.AddChild(picture);
        }
        _row.AddChild(_pictures);
        _answer.AddChild(_less);
        _answer.AddChild(_count);
        _answer.AddChild(_more);
        _row.AddChild(_answer);
        Fit();
        Refresh();
        base._Ready();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationThemeChanged && _shown.Count > 0)
        {
            Fit();
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        var by = input.IsActionPressed("ui_left", allowEcho: true) ? -1 : input.IsActionPressed("ui_right", allowEcho: true) ? 1 : 0;
        if (by != 0)
        {
            AcceptEvent();
            Set(Math.Round(_counted()) + by);
            return;
        }
        if (input.IsActionPressed("ui_accept") && !input.IsEcho())
        {
            AcceptEvent();
            (FocusNeighborBottom.IsEmpty ? null : GetNodeOrNull<Control>(FocusNeighborBottom))?.GrabFocus();
            return;
        }
        switch (input)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                AcceptEvent();
                Set(_counted() + 1);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                AcceptEvent();
                Set(_counted() - 1);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                AcceptEvent();
                var at = GetGlobalTransform() * click.Position;
                var picture = _shown.FindIndex(shown => shown.GetGlobalRect().Grow(GetThemeConstant("picture_gap", BaseCampTheme.BaseCamp)).HasPoint(at));
                if (picture >= 0)
                {
                    // Up to the picture clicked, or the last one left if it's the one clicked.
                    Set(Math.Abs(_counted() - (picture + 1)) < 1e-9 ? picture : picture + 1);
                }
                else if (_answer.GetGlobalRect().Grow(Margin("top")).HasPoint(at))
                {
                    Set(_counted() + (at.X < _count.GetGlobalRect().GetCenter().X ? -1 : 1));
                }
                break;
        }
    }

    protected override void Brighten(float lit)
    {
        base.Brighten(lit);
        _lit = lit;
        var count = _counted();
        for (var i = 0; i < _shown.Count; i++)
        {
            var packed = count >= i + 1 ? 1f : count > i ? 0.6f : 0f;
            _shown[i].Modulate = new Color(1, 1, 1, Mathf.Lerp(Mathf.Lerp(0.16f, 0.24f, lit), Mathf.Lerp(0.92f, 1, lit), packed));
        }
        _count.Modulate = new Color(1, 1, 1, Mathf.Lerp(Dim, 1, lit) * (count > 0 ? 1 : 0.55f));
        _less.Modulate = new Color(1, 1, 1, count > 0 ? Mathf.Lerp(0.3f, 0.85f, lit) : 0.1f);
        _more.Modulate = new Color(1, 1, 1, count < _most ? Mathf.Lerp(0.3f, 0.85f, lit) : 0.1f);
    }

    private void Set(double count)
    {
        if (_set(count))
        {
            Refresh();
            Changed?.Invoke();
        }
    }

    private void Refresh()
    {
        _count.Text = _written();
        Brighten(_lit);
    }

    private void Fit()
    {
        var size = GetThemeConstant("picture", BaseCampTheme.BaseCamp);
        foreach (var picture in _shown)
        {
            picture.CustomMinimumSize = new Vector2(size, size);
        }
        _pictures.AddThemeConstantOverride("separation", GetThemeConstant("picture_gap", BaseCampTheme.BaseCamp));
        _answer.AddThemeConstantOverride("separation", GetThemeConstant("arrow_gap", BaseCampTheme.BaseCamp));
        _count.CustomMinimumSize = new Vector2(GetThemeConstant("value_width", BaseCampTheme.BaseCamp) * 0.7f, 0);
    }
}

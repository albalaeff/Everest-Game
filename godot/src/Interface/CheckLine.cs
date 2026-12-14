using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A check of the gear check at Base Camp (#489): the gear's picture, what's checked, and its box at
/// the right, empty until it's ticked, then the rope's orange with a tick. Enter (the gamepad's A) or
/// a click ticks it, or takes the tick off. Nothing is ticked to begin with: a check is something the
/// player does (today's gear check). Why it matters stands on the plate beside the screen while it's
/// chosen.
/// </summary>
public sealed partial class CheckLine : Line
{
    private readonly HBoxContainer _row = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Box _box = new();
    private TextureRect? _picture;
    private string _pictureName = "";
    private Func<bool> _ticked = () => false;
    private Action _toggle = () => { };

    /// <summary>Said when it's ticked or its tick taken off.</summary>
    public event Action? Changed;

    protected override Control Content => _row;

    /// <summary>Words the line: the gear's picture (icons/), what's checked, whether it's ticked, and
    /// what ticks it or takes the tick off.</summary>
    public CheckLine Say(string picture, string words, Func<bool> ticked, Action toggle)
    {
        _pictureName = picture;
        NameLabel.Text = words;
        _ticked = ticked;
        _toggle = toggle;
        return this;
    }

    public override void _Ready()
    {
        NameLabel.ThemeTypeVariation = BaseCampTheme.CheckWords;
        NameLabel.Uppercase = false;
        NameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        NameLabel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        NameLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _picture = Icons.Picture(_pictureName, 56);
        _row.AddChild(_picture);
        _row.AddChild(NameLabel);
        _box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _row.AddChild(_box);
        Fit();
        _box.Ticked = _ticked();
        base._Ready();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationThemeChanged && _picture is not null)
        {
            Fit();
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_accept") && !input.IsEcho() || input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            _toggle();
            _box.Ticked = _ticked();
            Changed?.Invoke();
        }
    }

    protected override void Brighten(float lit)
    {
        base.Brighten(lit);
        _box.Lit = lit;
        if (_picture is not null)
        {
            _picture.Modulate = new Color(1, 1, 1, Mathf.Lerp(0.82f, 1, lit));
        }
    }

    private void Fit()
    {
        var size = GetThemeConstant("check_picture", BaseCampTheme.BaseCamp);
        _picture!.CustomMinimumSize = new Vector2(size, size);
        _row.AddThemeConstantOverride("separation", GetThemeConstant("glyph_gap", BaseCampTheme.BaseCamp));
    }

    /// <summary>The check's box: a hairline square, filled with the rope's orange and a dark tick once ticked.</summary>
    private sealed partial class Box : Control
    {
        private bool _ticked;
        private float _lit;

        public Box()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public bool Ticked
        {
            get => _ticked;
            set
            {
                _ticked = value;
                QueueRedraw();
            }
        }

        public float Lit
        {
            get => _lit;
            set
            {
                _lit = value;
                QueueRedraw();
            }
        }

        public override Vector2 _GetMinimumSize() => Vector2.One * GetThemeConstant("box", BaseCampTheme.BaseCamp);

        public override void _Draw()
        {
            var line = GetThemeConstant("line", BaseCampTheme.BaseCamp);
            var square = new StyleBoxFlat { AntiAliasing = true };
            square.SetCornerRadiusAll((int)Math.Round(Size.X * 0.2f));
            if (_ticked)
            {
                square.BgColor = Palette.Rope.Paint();
                DrawStyleBox(square, new Rect2(Vector2.Zero, Size));
                var s = Size.X;
                DrawPolyline([new Vector2(s * 0.24f, s * 0.52f), new Vector2(s * 0.43f, s * 0.7f), new Vector2(s * 0.77f, s * 0.31f)], Palette.RopeInk.Paint(), Math.Max(2, line * 1.2f), true);
                return;
            }
            square.BgColor = new Color(1, 1, 1, Mathf.Lerp(0.04f, 0.08f, _lit));
            square.BorderColor = new Color(1, 1, 1, Mathf.Lerp(0.45f, 0.85f, _lit));
            square.SetBorderWidthAll(line);
            DrawStyleBox(square, new Rect2(Vector2.Zero, Size));
        }
    }
}

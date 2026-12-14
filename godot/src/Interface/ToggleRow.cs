using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A question with as many answers as apply, or none (#489, Your climber: the illnesses had up high,
/// the conditions doctors ask about): its glyph and its name, and under them each answer as its own
/// glyph on a square, bright and ticked in the rope's orange if it applies, faint if not. The left
/// and right arrows move along the squares, the one there edged in orange while the line is chosen,
/// and named beside them; Enter (the gamepad's A) or a click ticks it or takes its tick off. Off the
/// line, the answers that apply are named there instead.
/// </summary>
public sealed partial class ToggleRow : Line
{
    private readonly HBoxContainer _row = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly VBoxContainer _words = new() { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly HBoxContainer _chips = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly HBoxContainer _under = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _named = new() { ThemeTypeVariation = BaseCampTheme.RowNote, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    private readonly List<Chip> _squares = [];
    private IReadOnlyList<(string Id, string Glyph, string Name)> _answers = [];
    private Func<string, bool> _ticked = _ => false;
    private Action<string> _toggle = _ => { };
    private TextureRect? _glyph;
    private string _glyphName = "";
    private int _cursor;
    private float _lit;

    /// <summary>Said when an answer is ticked or its tick taken off.</summary>
    public event Action? Changed;

    protected override Control Content => _row;

    /// <summary>Words the line: its glyph (icons/ui/) and name, its answers, each by its id, its glyph
    /// and its name, which apply, and what ticks one or takes its tick off.</summary>
    public ToggleRow Say(string glyph, string name, IReadOnlyList<(string Id, string Glyph, string Name)> answers, Func<string, bool> ticked, Action<string> toggle)
    {
        _glyphName = glyph;
        NameLabel.Text = name;
        _answers = answers;
        _ticked = ticked;
        _toggle = toggle;
        return this;
    }

    public override void _Ready()
    {
        NameLabel.ThemeTypeVariation = BaseCampTheme.RowName;
        _named.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _named.ClipText = false;
        _glyph = Icons.GlyphPicture(_glyphName, 30, Palette.Ice.Paint());
        _glyph.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _row.AddChild(_glyph);
        _words.AddChild(NameLabel);
        foreach (var (id, glyph, _) in _answers)
        {
            var chip = new Chip(glyph);
            _squares.Add(chip);
            _chips.AddChild(chip);
        }
        _under.AddChild(_chips);
        _under.AddChild(_named);
        _words.AddChild(_under);
        _row.AddChild(_words);
        Fit();
        base._Ready();
        Refresh();
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationThemeChanged && _glyph is not null)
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
            _cursor = Math.Clamp(_cursor + by, 0, _squares.Count - 1);
            Refresh();
            return;
        }
        if (input.IsActionPressed("ui_accept") && !input.IsEcho())
        {
            AcceptEvent();
            Toggle(_cursor);
            return;
        }
        switch (input)
        {
            case InputEventMouseMotion motion:
                // The mouse over a square puts the cursor there, as a key would.
                var over = Under(GetGlobalTransform() * motion.Position);
                if (over >= 0 && over != _cursor)
                {
                    _cursor = over;
                    Refresh();
                }
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                AcceptEvent();
                var at = Under(GetGlobalTransform() * click.Position);
                if (at >= 0)
                {
                    _cursor = at;
                    Toggle(at);
                }
                break;
        }
    }

    protected override void Brighten(float lit)
    {
        base.Brighten(lit);
        _lit = lit;
        if (_glyph is not null)
        {
            _glyph.Modulate = new Color(1, 1, 1, Mathf.Lerp(0.7f, 1, lit));
        }
        for (var i = 0; i < _squares.Count; i++)
        {
            _squares[i].Cursor = i == _cursor ? lit : 0;
        }
        NameAnswer();
    }

    private void Toggle(int index)
    {
        _toggle(_answers[index].Id);
        Refresh();
        Changed?.Invoke();
    }

    private void Refresh()
    {
        for (var i = 0; i < _squares.Count; i++)
        {
            _squares[i].Ticked = _ticked(_answers[i].Id);
        }
        Brighten(_lit);
    }

    /// <summary>The answer the cursor is on while the line is chosen; off it, the answers that apply.</summary>
    private void NameAnswer()
    {
        if (_answers.Count == 0)
        {
            return;
        }
        var text = _lit > 0.5f
            ? _answers[_cursor].Name
            : string.Join(" · ", _answers.Where(answer => _ticked(answer.Id)).Select(answer => answer.Name));
        // A space keeps the line's height when nothing applies.
        _named.Text = text.Length > 0 ? text : " ";
        _named.Modulate = new Color(1, 1, 1, Mathf.Lerp(0.85f, 1, _lit));
    }

    private int Under(Vector2 point) => _squares.FindIndex(chip => chip.GetGlobalRect().Grow(GetThemeConstant("chip_gap", BaseCampTheme.BaseCamp) / 2f).HasPoint(point));

    private void Fit()
    {
        _glyph!.CustomMinimumSize = Vector2.One * GetThemeConstant("glyph", BaseCampTheme.BaseCamp);
        _row.AddThemeConstantOverride("separation", GetThemeConstant("glyph_gap", BaseCampTheme.BaseCamp));
        _chips.AddThemeConstantOverride("separation", GetThemeConstant("chip_gap", BaseCampTheme.BaseCamp));
        _under.AddThemeConstantOverride("separation", GetThemeConstant("glyph_gap", BaseCampTheme.BaseCamp));
        _words.AddThemeConstantOverride("separation", GetThemeConstant("chip_gap", BaseCampTheme.BaseCamp));
    }

    /// <summary>An answer's square: its glyph, bright with an orange tick in its corner if it applies,
    /// faint if not, and edged in orange where the cursor is.</summary>
    private sealed partial class Chip : Control
    {
        private readonly TextureRect _picture;
        private readonly StyleBoxFlat _square = new() { AntiAliasing = true };
        private bool _ticked;
        private float _cursor;

        public Chip(string glyph)
        {
            MouseFilter = MouseFilterEnum.Ignore;
            _picture = Icons.GlyphPicture(glyph, 32, Palette.Snow.Paint());
        }

        public bool Ticked
        {
            get => _ticked;
            set
            {
                _ticked = value;
                _picture.Modulate = new Color(1, 1, 1, value ? 1 : 0.42f);
                QueueRedraw();
            }
        }

        public float Cursor
        {
            get => _cursor;
            set
            {
                _cursor = value;
                QueueRedraw();
            }
        }

        public override void _Ready()
        {
            AddChild(_picture);
            Fit();
        }

        public override void _Notification(int what)
        {
            if (what is (int)NotificationThemeChanged or (int)NotificationResized && IsInsideTree())
            {
                Fit();
            }
        }

        public override Vector2 _GetMinimumSize() => Vector2.One * GetThemeConstant("chip", BaseCampTheme.BaseCamp);

        public override void _Draw()
        {
            var line = GetThemeConstant("line", BaseCampTheme.BaseCamp);
            _square.SetCornerRadiusAll(GetThemeConstant("chip_corner", BaseCampTheme.BaseCamp));
            _square.BgColor = new Color(1, 1, 1, _ticked ? 0.16f : 0.045f);
            _square.BorderColor = new Color(1, 1, 1, _ticked ? 0.3f : 0.1f).Lerp(Palette.Rope.Paint(), _cursor);
            _square.SetBorderWidthAll((int)Math.Round(Mathf.Lerp(1, line, _cursor)));
            DrawStyleBox(_square, new Rect2(Vector2.Zero, Size));
            if (_ticked)
            {
                // The tick's badge over the square's top right corner.
                var badge = GetThemeConstant("badge", BaseCampTheme.BaseCamp);
                var centre = new Vector2(Size.X - badge * 0.3f, badge * 0.3f);
                DrawCircle(centre, badge / 2f, Palette.Rope.Paint(), true, -1, true);
                var r = badge / 2f;
                DrawPolyline([centre + new Vector2(-r * 0.45f, 0), centre + new Vector2(-r * 0.1f, r * 0.36f), centre + new Vector2(r * 0.48f, -r * 0.34f)], Palette.RopeInk.Paint(), Math.Max(1.5f, r * 0.26f), true);
            }
        }

        private void Fit()
        {
            var glyph = GetThemeConstant("chip_glyph", BaseCampTheme.BaseCamp);
            _picture.CustomMinimumSize = Vector2.One * glyph;
            _picture.Size = Vector2.One * glyph;
            _picture.Position = (Size - _picture.Size) / 2;
        }
    }
}

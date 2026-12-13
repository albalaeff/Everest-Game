using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A question with one answer at a time (#489, Your climber): its glyph and its name at the left,
/// and at the right its answer between two arrows, ‹ 40 ›, a number, a word or a level drawn as
/// marks; the words of what it means under its name, if it has them. The left and right arrows (the
/// gamepad's D-pad) step the answer, held to run on; a click on an arrow or the mouse's wheel over
/// the line does too. Enter goes on to the next line, as a form's does. An arrow fades at its end.
/// </summary>
public sealed partial class ValueRow : Line
{
    private readonly HBoxContainer _row = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly VBoxContainer _words = new() { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _note = new() { ThemeTypeVariation = BaseCampTheme.RowNote, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly HBoxContainer _answer = new() { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    private readonly CenterContainer _shown = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _less = new() { Text = "‹", ThemeTypeVariation = BaseCampTheme.Arrow, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _more = new() { Text = "›", ThemeTypeVariation = BaseCampTheme.Arrow, MouseFilter = MouseFilterEnum.Ignore };
    private TextureRect? _glyph;
    private string _glyphName = "";
    private Func<int, bool> _step = _ => false;
    private Func<Control> _show = () => new Control();
    private Func<string?>? _noteOf;
    private Func<(bool Less, bool More)> _ends = () => (true, true);
    private float _lit;

    /// <summary>Said when the answer changes.</summary>
    public event Action? Changed;

    protected override Control Content => _row;

    /// <summary>Words the line: its glyph (icons/ui/) and name; what steps its answer by one either
    /// way, true if it changed; what draws the answer; what its words under the name say, if any;
    /// and whether it can step down and up from where it is.</summary>
    public ValueRow Say(string glyph, string name, Func<int, bool> step, Func<Control> show, Func<string?>? note, Func<(bool Less, bool More)> ends)
    {
        _glyphName = glyph;
        NameLabel.Text = name;
        _step = step;
        _show = show;
        _noteOf = note;
        _ends = ends;
        return this;
    }

    public override void _Ready()
    {
        NameLabel.ThemeTypeVariation = BaseCampTheme.RowName;
        _note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _glyph = Icons.GlyphPicture(_glyphName, 30, Palette.Ice.Paint());
        _row.AddChild(_glyph);
        _words.AddChild(NameLabel);
        _words.AddChild(_note);
        _words.Alignment = BoxContainer.AlignmentMode.Center;
        _row.AddChild(_words);
        _answer.AddChild(_less);
        _answer.AddChild(_shown);
        _answer.AddChild(_more);
        _row.AddChild(_answer);
        Fit();
        Refresh();
        base._Ready();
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
            Step(by);
            return;
        }
        if (input.IsActionPressed("ui_accept") && !input.IsEcho())
        {
            AcceptEvent();
            // On to the next line, as Tab goes.
            (FocusNeighborBottom.IsEmpty ? null : GetNodeOrNull<Control>(FocusNeighborBottom))?.GrabFocus();
            return;
        }
        switch (input)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                AcceptEvent();
                Step(1);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                AcceptEvent();
                Step(-1);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                AcceptEvent();
                var x = GetGlobalTransform() * click.Position;
                var middle = _shown.GetGlobalRect().GetCenter().X;
                if (_answer.GetGlobalRect().Grow(Margin("top")).HasPoint(x))
                {
                    Step(x.X < middle ? -1 : 1);
                }
                break;
        }
    }

    protected override void Brighten(float lit)
    {
        base.Brighten(lit);
        _lit = lit;
        var shown = Mathf.Lerp(Dim, 1, lit);
        _shown.Modulate = new Color(1, 1, 1, shown);
        if (_glyph is not null)
        {
            _glyph.Modulate = new Color(1, 1, 1, Mathf.Lerp(0.7f, 1, lit));
        }
        var (less, more) = _ends();
        // The arrows show the way the answer can go, brighter on the chosen line.
        _less.Modulate = new Color(1, 1, 1, less ? Mathf.Lerp(0.3f, 0.85f, lit) : 0.1f);
        _more.Modulate = new Color(1, 1, 1, more ? Mathf.Lerp(0.3f, 0.85f, lit) : 0.1f);
    }

    private void Step(int by)
    {
        if (_step(by))
        {
            Refresh();
            Changed?.Invoke();
        }
    }

    /// <summary>Draws the answer as it stands, and the words under the name.</summary>
    private void Refresh()
    {
        foreach (var child in _shown.GetChildren())
        {
            _shown.RemoveChild(child);
            child.QueueFree();
        }
        _shown.AddChild(_show());
        var note = _noteOf?.Invoke();
        _note.Text = note ?? "";
        _note.Visible = note is not null;
        Brighten(_lit);
    }

    private void Fit()
    {
        var glyph = GetThemeConstant("glyph", BaseCampTheme.BaseCamp);
        _glyph!.CustomMinimumSize = new Vector2(glyph, glyph);
        _glyph.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _row.AddThemeConstantOverride("separation", GetThemeConstant("glyph_gap", BaseCampTheme.BaseCamp));
        _answer.AddThemeConstantOverride("separation", GetThemeConstant("arrow_gap", BaseCampTheme.BaseCamp));
        _shown.CustomMinimumSize = new Vector2(GetThemeConstant("value_width", BaseCampTheme.BaseCamp), 0);
        _words.AddThemeConstantOverride("separation", Margin("top") / 3);
    }
}

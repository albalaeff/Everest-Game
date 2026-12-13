using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A sheet over the climb (#406, docs/design/godot-interface.md → Sheets): frosted glass down the
/// right of the screen, the mountain blurred and darkened behind it and fading in at its left edge,
/// so the climb goes on beside and behind it. Its small capitals and its name at the top, as a
/// screen's are, its lines chosen as a menu's are (the rope's orange mark, the glass), and its keys
/// along its foot. It slides in from the right and out again.
/// </summary>
public abstract partial class Sheet : Control
{
    private static readonly Shader Glass = GD.Load<Shader>("res://shaders/sheet.gdshader");

    private readonly ColorRect _glass = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly HintBar _hints = new();
    private VBoxContainer? _column;
    private Tween? _tween;
    private string? _chosen;

    protected ClimbHud Hud { get; private set; } = null!;

    protected Words Words => Hud.Words;

    /// <summary>The sheet's small capitals and its name.</summary>
    protected abstract string Eyebrow { get; }

    protected abstract string Title { get; }

    /// <summary>A line under its name, if it has one.</summary>
    protected virtual string? Lead => null;

    /// <summary>What stands at the right of its name, if anything (the pack's load), and what runs
    /// under its name the sheet's width (the load's meter).</summary>
    protected virtual Control? Aside() => null;

    protected virtual Control? UnderTitle() => null;

    /// <summary>The keys along its foot.</summary>
    public abstract IEnumerable<(Hint Hint, string Words)> Hints();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _glass.Material = new ShaderMaterial { Shader = Glass };
        AddChild(_glass);
        _glass.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_hints);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged && _column is not null)
        {
            Place(0);
        }
    }

    /// <summary>Builds the sheet for <paramref name="hud"/>, in its words and look, the same line chosen.</summary>
    public void Rebuild(ClimbHud hud)
    {
        Hud = hud;
        if (GetViewport()?.GuiGetFocusOwner() is Line line && IsAncestorOf(line))
        {
            _chosen = line.Key;
        }
        if (_column is not null)
        {
            RemoveChild(_column);
            _column.QueueFree();
        }
        _column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _column.AddThemeConstantOverride("separation", 0);
        AddChild(_column);
        var heading = new VBoxContainer { ThemeTypeVariation = GameTheme.Heading, MouseFilter = MouseFilterEnum.Ignore };
        heading.AddChild(new Label { Text = Eyebrow, ThemeTypeVariation = GameTheme.Eyebrow, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
        var title = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        title.AddChild(new Label { Text = Title, ThemeTypeVariation = GameTheme.SheetTitle, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        if (Aside() is { } aside)
        {
            aside.SizeFlagsVertical = SizeFlags.ShrinkEnd;
            title.AddChild(aside);
        }
        heading.AddChild(title);
        if (UnderTitle() is { } under)
        {
            heading.AddChild(under);
        }
        if (Lead is { } lead)
        {
            heading.AddChild(new Label { Text = lead, ThemeTypeVariation = GameTheme.LineNote, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore });
        }
        _column.AddChild(Indented(heading));
        Build(_column);
        _hints.Tell(Hints(), false);
        Place(0);
        Link();
        var lines = Lines();
        (lines.FirstOrDefault(each => each.Key == _chosen) ?? lines.FirstOrDefault())?.GrabFocus();
    }

    /// <summary>Slides the sheet in from the right as it appears.</summary>
    public void Enter()
    {
        _tween?.Kill();
        Modulate = new Color(1, 1, 1, 0);
        Place(Constant("slide"));
        _tween = CreateTween().SetParallel();
        _tween.TweenProperty(this, "modulate:a", 1f, 0.24).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _tween.TweenMethod(Callable.From<int>(Place), Constant("slide"), 0, 0.36).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    /// <summary>Slides the sheet out to the right, then <paramref name="done"/>.</summary>
    public void Leave(Action done)
    {
        _tween?.Kill();
        _tween = CreateTween().SetParallel();
        _tween.TweenProperty(this, "modulate:a", 0f, 0.18).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        _tween.TweenMethod(Callable.From<int>(Place), 0, Constant("slide"), 0.2).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        _tween.Chain().TweenCallback(Callable.From(done));
    }

    /// <summary>Fills the sheet under its heading.</summary>
    protected abstract void Build(VBoxContainer column);

    protected int Constant(string name) => GetThemeConstant(name, GameTheme.Sheet);

    /// <summary>A gap down the sheet.</summary>
    protected static Control Gap(int height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>Words that aren't lines, set in to start where the lines' words do.</summary>
    protected Control Indented(Control inner)
    {
        var indent = new MarginContainer { ThemeTypeVariation = GameTheme.Indent, MouseFilter = MouseFilterEnum.Ignore };
        indent.AddThemeConstantOverride("margin_right", GetThemeConstant("right", GameTheme.Line));
        indent.AddChild(inner);
        return indent;
    }

    /// <summary>A section's name in small capitals.</summary>
    protected Control Section(string name) => Indented(new Label { Text = name, ThemeTypeVariation = GameTheme.Section, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });

    private void Place(int offset)
    {
        var width = Constant("width");
        SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
        OffsetLeft = -width + offset;
        OffsetRight = offset;
        if (_column is null)
        {
            return;
        }
        var lineLeft = GetThemeConstant("left", GameTheme.Line);
        _column.Position = new Vector2(Constant("left") - lineLeft, Constant("top"));
        _column.Size = new Vector2(width - Constant("left") - Constant("right") + lineLeft, 0);
        _hints.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _hints.GrowVertical = GrowDirection.Begin;
        _hints.OffsetLeft = Constant("left");
        _hints.OffsetRight = Constant("left");
        _hints.OffsetTop = -Constant("bottom");
        _hints.OffsetBottom = -Constant("bottom");
    }

    private List<Line> Lines() => _column is null ? [] : Descendants(_column).OfType<Line>().ToList();

    private static IEnumerable<Node> Descendants(Node node) => node.GetChildren().SelectMany(child => Descendants(child).Prepend(child));

    private void Link()
    {
        var lines = Lines();
        for (var i = 0; i < lines.Count; i++)
        {
            var before = lines[(i + lines.Count - 1) % lines.Count];
            var after = lines[(i + 1) % lines.Count];
            lines[i].FocusNeighborTop = lines[i].GetPathTo(before);
            lines[i].FocusNeighborBottom = lines[i].GetPathTo(after);
        }
    }
}

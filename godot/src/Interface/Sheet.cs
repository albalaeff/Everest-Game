using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A sheet over the climb (#406, docs/design/godot-interface.md → Sheets): dark frosted glass down
/// the right of the screen, the mountain blurred and darkened nearly to the night behind it, a
/// hairline of light down its edge and a soft shadow on the mountain beside it, so it stands clear
/// of a white scene while the climb goes on beside and behind it. Its glyph and its name at the top,
/// its things chosen as a menu's lines are (a line's orange mark, a square's orange edge), and its
/// keys along its foot. It slides in from the right and out again.
/// </summary>
public abstract partial class Sheet : Control
{
    private static readonly Shader Glass = GD.Load<Shader>("res://shaders/sheet.gdshader");

    private readonly ColorRect _glass = new() { MouseFilter = MouseFilterEnum.Ignore };
    /// <summary>The keys along its foot, on as many rows as they take to fit its width.</summary>
    private readonly VBoxContainer _hints = new() { MouseFilter = MouseFilterEnum.Ignore };
    private VBoxContainer? _column;
    private Tween? _tween;
    private string? _chosen;

    protected ClimbHud Hud { get; private set; } = null!;

    protected Words Words => Hud.Words;

    /// <summary>The sheet's small capitals over its name, if it has them, its name, and the glyph
    /// before its name (icons/ui/), if it has one.</summary>
    protected virtual string? Eyebrow => null;

    protected abstract string Title { get; }

    protected virtual string? Glyph => null;

    /// <summary>What's chosen when the sheet opens with nothing chosen on it yet, by its key: the first
    /// thing on it, unless it says otherwise.</summary>
    protected virtual string? FirstChosen => null;

    /// <summary>A line under its name, if it has one.</summary>
    protected virtual string? Lead => null;

    /// <summary>What stands at the right of its name, if anything (the pack's load), and what runs
    /// under its name the sheet's width (the load's meter).</summary>
    protected virtual Control? Aside() => null;

    protected virtual Control? UnderTitle() => null;

    /// <summary>The keys along its foot.</summary>
    public abstract IEnumerable<(Hint Hint, string Words)> Hints();

    /// <summary>Whether it stays while what it shows lasts, as the tent's does while the climber is in
    /// the tent (#487): Esc pauses the climb then, rather than closing it.</summary>
    public virtual bool Lasting => false;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _glass.Material = new ShaderMaterial { Shader = Glass };
        AddChild(_glass);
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
        switch (GetViewport()?.GuiGetFocusOwner())
        {
            case Line line when IsAncestorOf(line):
                _chosen = line.Key;
                break;
            case Tile tile when IsAncestorOf(tile):
                _chosen = tile.Key;
                break;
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
        if (Eyebrow is { } eyebrow)
        {
            heading.AddChild(new Label { Text = eyebrow, ThemeTypeVariation = GameTheme.Eyebrow, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore });
        }
        var title = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        title.AddThemeConstantOverride("separation", Constant("glyph") / 3);
        if (Glyph is { } glyph)
        {
            title.AddChild(Icons.GlyphPicture(glyph, Constant("glyph"), Everest.Core.Palette.Ice.Paint()));
        }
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
        TellHints();
        Place(0);
        Link();
        var picks = Picks();
        var chosen = picks.Find(each => each.Key == _chosen).Pick ?? picks.Find(each => each.Key == FirstChosen).Pick ?? (picks.Count > 0 ? picks[0].Pick : null);
        chosen?.GrabFocus();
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

    /// <summary>The keys along the foot, a row filled as far as the sheet's width allows before the
    /// next is begun (the pack's four at a camp in Russian take two).</summary>
    protected void TellHints()
    {
        foreach (var row in _hints.GetChildren())
        {
            _hints.RemoveChild(row);
            row.QueueFree();
        }
        _hints.AddThemeConstantOverride("separation", GetThemeConstant("small_gap", GameTheme.Hud));
        var room = Constant("width") - Constant("left") - Constant("right");
        var bar = new HintBar();
        _hints.AddChild(bar);
        var shown = new List<(Hint Hint, string Words)>();
        foreach (var hint in Hints())
        {
            shown.Add(hint);
            bar.Tell(shown, false);
            if (shown.Count > 1 && bar.GetCombinedMinimumSize().X > room)
            {
                shown.RemoveAt(shown.Count - 1);
                bar.Tell(shown, false);
                shown = [hint];
                bar = new HintBar();
                _hints.AddChild(bar);
                bar.Tell(shown, false);
            }
        }
    }

    private void Place(int offset)
    {
        var width = Constant("width");
        SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
        OffsetLeft = -width + offset;
        OffsetRight = offset;
        // The glass reaches its shadow's width out over the mountain, for the shadow.
        var shadow = Constant("shadow");
        _glass.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _glass.OffsetLeft = -shadow;
        var material = (ShaderMaterial)_glass.Material;
        material.SetShaderParameter("shadow", shadow / (float)(width + shadow));
        material.SetShaderParameter("rim", Math.Max(1, Constant("meter") / 3f) / (width + shadow));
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

    /// <summary>What can be chosen on the sheet, lines and squares, with their keys.</summary>
    private List<(Control Pick, string Key)> Picks() => _column is null
        ? []
        : Descendants(_column)
            .Select(node => node switch
            {
                Line line => ((Control)line, line.Key),
                Tile tile => (tile, tile.Key),
                _ => ((Control?)null, ""),
            })
            .Where(pick => pick.Item1 is not null)
            .Select(pick => (pick.Item1!, pick.Item2))
            .ToList();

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

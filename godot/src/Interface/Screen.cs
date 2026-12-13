using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A screen of the game's menus (#406): a column of words at the left over the shade, its lines
/// chosen one at a time, with the hints along the bottom. Each screen says what it holds
/// (<see cref="Build"/>) and what Esc does (<see cref="Back"/>); this lays it out, slides it in,
/// moves the choice up and down its lines, round from the last to the first, and builds it anew in
/// another language, the same line still chosen.
/// </summary>
public abstract partial class Screen : Control
{
    private string? _chosen;
    private Tween? _tween;

    /// <summary>The screens it's one of.</summary>
    protected Screens Host { get; private set; } = null!;

    protected Words Words => Host.Words;

    /// <summary>The column of words the screen builds into.</summary>
    protected VBoxContainer Column { get; private set; } = null!;

    /// <summary>The hints along the bottom while the screen is up.</summary>
    public abstract IEnumerable<(Hint Hint, string Words)> Hints();

    /// <summary>What Esc and the gamepad's B do: back to the screen before, unless it's the first.</summary>
    public virtual void Back() => Host.Pop();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged && Column is not null)
        {
            Place(0);
        }
    }

    /// <summary>Puts the screen up for <paramref name="host"/>: built, slid in, its first line chosen.</summary>
    public void Open(Screens host)
    {
        Host = host;
        Rebuild();
        Enter();
    }

    /// <summary>Notes which line is chosen, to choose it again when the screen is up again.</summary>
    public void Remember()
    {
        if (GetViewport().GuiGetFocusOwner() is Line line && IsAncestorOf(line))
        {
            _chosen = line.Key;
        }
    }

    /// <summary>Builds the screen again, in the words and the look of the moment, the same line chosen.</summary>
    public void Rebuild()
    {
        Remember();
        if (Column is not null)
        {
            RemoveChild(Column);
            Column.QueueFree();
        }
        Column = new VBoxContainer { ThemeTypeVariation = GameTheme.Column, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(Column);
        Build();
        Link();
        Place(0);
        // A screen under another keeps its choice for when it's up again.
        if (IsVisibleInTree())
        {
            Choose();
        }
    }

    /// <summary>Chooses the line called <paramref name="key"/>.</summary>
    public void Choose(string key)
    {
        _chosen = key;
        Choose();
    }

    /// <summary>Chooses the line chosen last, or the first.</summary>
    public void Choose()
    {
        var lines = Lines();
        var line = lines.FirstOrDefault(each => each.Key == _chosen) ?? lines.FirstOrDefault();
        line?.GrabFocus();
    }

    /// <summary>Slides the screen's words in from a little to the left as they appear.</summary>
    public void Enter()
    {
        _tween?.Kill();
        Column.Modulate = new Color(1, 1, 1, 0);
        Place(-GetThemeConstant("slide", GameTheme.Screen));
        _tween = CreateTween().SetParallel();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        _tween.TweenProperty(Column, "modulate:a", 1f, 0.32).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _tween.TweenProperty(Column, "position:x", (float)Left(), 0.42).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    /// <summary>The screen's words fade as it goes.</summary>
    public Tween Leave(double seconds)
    {
        _tween?.Kill();
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        _tween.TweenProperty(Column, "modulate:a", 0f, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        return _tween;
    }

    /// <summary>Fills the column with what the screen holds.</summary>
    protected abstract void Build();

    /// <summary>Words in one of the theme's looks, in capitals if <paramref name="capitals"/>.</summary>
    protected Label Text(Container into, string look, string words, bool capitals = false)
    {
        var label = new Label { Text = words, ThemeTypeVariation = look, Uppercase = capitals, MouseFilter = MouseFilterEnum.Ignore };
        into.AddChild(label);
        return label;
    }

    /// <summary>A group down the column, in one of the theme's looks: lines, whose marks stand in the
    /// margin left of the words, or other words, set in to start where the lines' words do.</summary>
    protected VBoxContainer Group(string look)
    {
        var group = new VBoxContainer { ThemeTypeVariation = look, MouseFilter = MouseFilterEnum.Ignore };
        if (look == GameTheme.Lines)
        {
            Column.AddChild(group);
        }
        else
        {
            var indent = new MarginContainer { ThemeTypeVariation = GameTheme.Indent, MouseFilter = MouseFilterEnum.Ignore };
            indent.AddChild(group);
            Column.AddChild(indent);
        }
        return group;
    }

    /// <summary>A gap down the column, as high as the theme says.</summary>
    protected void Gap(string look) => Column.AddChild(new MarginContainer { ThemeTypeVariation = look, MouseFilter = MouseFilterEnum.Ignore });

    /// <summary>A menu's line, done by <paramref name="done"/>.</summary>
    protected MenuItem Item(Container into, string key, string name, string? note, Action done)
    {
        var item = new MenuItem { Key = key }.Say(name, note);
        item.Done += done;
        into.AddChild(item);
        return item;
    }

    private List<Line> Lines() => Column is null ? [] : Descendants(Column).OfType<Line>().ToList();

    private static IEnumerable<Node> Descendants(Node node) =>
        node.GetChildren().SelectMany(child => Descendants(child).Prepend(child));

    /// <summary>Up and down move from line to line, and round from the last to the first; Tab too.</summary>
    private void Link()
    {
        var lines = Lines();
        for (var i = 0; i < lines.Count; i++)
        {
            var before = lines[(i + lines.Count - 1) % lines.Count];
            var after = lines[(i + 1) % lines.Count];
            lines[i].FocusNeighborTop = lines[i].GetPathTo(before);
            lines[i].FocusNeighborBottom = lines[i].GetPathTo(after);
            lines[i].FocusPrevious = lines[i].GetPathTo(before);
            lines[i].FocusNext = lines[i].GetPathTo(after);
        }
    }

    /// <summary>Stands the column where the theme says, <paramref name="offset"/> pixels to the right:
    /// its words where the theme says, the lines' marks in the margin left of them.</summary>
    private void Place(int offset)
    {
        Column.Position = new Vector2(Left() + offset, Top());
        Column.Size = new Vector2(GetThemeConstant("width", GameTheme.Screen) + GetThemeConstant("left", GameTheme.Line), 0);
    }

    private int Left() => GetThemeConstant("left", GameTheme.Screen) - GetThemeConstant("left", GameTheme.Line);

    /// <summary>How far down the column stands: where the theme says, unless a screen that holds more
    /// stands it higher.</summary>
    protected virtual int Top() => GetThemeConstant("top", GameTheme.Screen);
}

using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A setting's row (#406): its name at the left, and at the right every choice it has, so the
/// player sees them all at once, the one in force bright and underlined in the rope's orange (none
/// when what's in force is none of them, as the graphics' quality once a row is set its own way).
/// The left and right arrows (the gamepad's D-pad) move to the choice beside it, Enter (the
/// gamepad's A) to the next one, and a click picks the one clicked.
/// </summary>
public sealed partial class ChoiceRow : Line
{
    private readonly HBoxContainer _row = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly HBoxContainer _choices = new() { ThemeTypeVariation = GameTheme.Choices, MouseFilter = MouseFilterEnum.Ignore };
    private readonly List<Label> _labels = [];
    private Action<int> _changed = _ => { };
    private int _chosen;
    private float _lit;

    protected override Control Content => _row;

    /// <summary>Words the row: its name and its choices, which is in force, and what to do when the
    /// player picks another.</summary>
    public ChoiceRow Say(string name, IReadOnlyList<string> choices, int chosen, Action<int> changed)
    {
        NameLabel.Text = name;
        foreach (var label in _labels)
        {
            label.QueueFree();
        }
        _labels.Clear();
        foreach (var choice in choices)
        {
            var label = new Label { Text = choice, ThemeTypeVariation = GameTheme.Choice, Uppercase = true, MouseFilter = MouseFilterEnum.Ignore };
            _labels.Add(label);
            _choices.AddChild(label);
        }
        _chosen = Math.Clamp(chosen, -1, choices.Count - 1);
        _changed = changed;
        Brighten(_lit);
        return this;
    }

    public override void _Ready()
    {
        NameLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _row.AddChild(NameLabel);
        _row.AddChild(_choices);
        // The choices sit on the name's line: the same baseline, though smaller.
        _choices.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        base._Ready();
    }

    public override void _GuiInput(InputEvent input)
    {
        var step = input.IsActionPressed("ui_left", allowEcho: true) ? -1
            : input.IsActionPressed("ui_right", allowEcho: true) ? 1
            : 0;
        if (step != 0)
        {
            AcceptEvent();
            Pick(Math.Clamp(_chosen + step, 0, _labels.Count - 1));
            return;
        }
        if (input.IsActionPressed("ui_accept") && !input.IsEcho())
        {
            AcceptEvent();
            Pick((_chosen + 1) % _labels.Count);
            return;
        }
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
        {
            AcceptEvent();
            for (var i = 0; i < _labels.Count; i++)
            {
                if (Around(_labels[i]).HasPoint(click.Position))
                {
                    Pick(i);
                }
            }
        }
    }

    public override void _Draw()
    {
        base._Draw();
        if (_chosen < 0 || _labels.Count == 0)
        {
            return;
        }
        var label = _labels[_chosen];
        var at = label.GetGlobalRect();
        var origin = GetGlobalRect().Position;
        var thickness = Margin("underline");
        DrawRect(new Rect2(at.Position.X - origin.X, at.End.Y - origin.Y + Margin("underline_gap") - thickness, at.Size.X, thickness), GetThemeColor("mark", GameTheme.Line));
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationSortChildren)
        {
            QueueRedraw();
        }
    }

    protected override void Brighten(float lit)
    {
        base.Brighten(lit);
        _lit = lit;
        // The choice in force is always bright; the others dim, and dimmer while the row isn't chosen.
        for (var i = 0; i < _labels.Count; i++)
        {
            _labels[i].Modulate = new Color(1, 1, 1, i == _chosen ? 1 : Mathf.Lerp(0.42f, 0.62f, lit));
        }
    }

    /// <summary>Shows <paramref name="choice"/> as the one in force (-1 for none), changed by
    /// another row, without telling anyone.</summary>
    public void ShowChosen(int choice)
    {
        choice = Math.Clamp(choice, -1, _labels.Count - 1);
        if (choice == _chosen)
        {
            return;
        }
        _chosen = choice;
        Brighten(_lit);
        QueueRedraw();
    }

    private void Pick(int choice)
    {
        if (choice == _chosen)
        {
            return;
        }
        _chosen = choice;
        Brighten(_lit);
        QueueRedraw();
        _changed(choice);
    }

    /// <summary>Where a click picks a choice: around its words, half the gap to the next on each side,
    /// and the row's whole height.</summary>
    private Rect2 Around(Label label)
    {
        var at = label.GetGlobalRect();
        var half = _choices.GetThemeConstant("separation") / 2f;
        var origin = GetGlobalRect().Position;
        return new Rect2(at.Position.X - origin.X - half, 0, at.Size.X + 2 * half, Size.Y);
    }
}

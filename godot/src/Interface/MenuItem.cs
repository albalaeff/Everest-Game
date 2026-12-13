using System;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A menu's line (#406): what it does, in capitals, and under it, if it needs one, a line of what
/// that means ("You and Pemba, your Sherpa"). Enter, the gamepad's A or a click does it.
/// </summary>
public sealed partial class MenuItem : Line
{
    private readonly VBoxContainer _words = new() { ThemeTypeVariation = GameTheme.LineWords, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _note = new() { ThemeTypeVariation = GameTheme.LineNote, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private bool _pressed;

    /// <summary>When the line is done.</summary>
    public event Action? Done;

    protected override Control Content => _words;

    /// <summary>Words the line: its name, and the line under it, if any.</summary>
    public MenuItem Say(string name, string? note = null)
    {
        NameLabel.Text = name;
        _note.Text = note ?? "";
        _note.Visible = note is not null;
        return this;
    }

    public override void _Ready()
    {
        _words.AddChild(NameLabel);
        _words.AddChild(_note);
        base._Ready();
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_accept") && !input.IsEcho())
        {
            AcceptEvent();
            Done?.Invoke();
            return;
        }
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            return;
        }
        AcceptEvent();
        // Done when the button comes up over the line it went down on, as a button is.
        if (click.Pressed)
        {
            _pressed = true;
        }
        else if (_pressed)
        {
            _pressed = false;
            if (new Rect2(Vector2.Zero, Size).HasPoint(click.Position))
            {
                Done?.Invoke();
            }
        }
    }
}

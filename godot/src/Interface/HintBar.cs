using System.Collections.Generic;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The hints along the bottom of a screen (#406): what the keys do on it, each key drawn on its cap,
/// "Enter Select · Esc Back"; or, once the player picks up a gamepad, its buttons, "A Select · B
/// Back", and the keys again once they touch the keyboard or the mouse.
/// </summary>
public sealed partial class HintBar : HBoxContainer
{
    public override void _Ready()
    {
        ThemeTypeVariation = GameTheme.HintBar;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Shows <paramref name="hints"/>, for the keyboard or, if <paramref name="gamepad"/>,
    /// for a gamepad.</summary>
    public void Tell(IEnumerable<(Hint Hint, string Words)> hints, bool gamepad)
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        foreach (var (hint, words) in hints)
        {
            var pair = new HBoxContainer { ThemeTypeVariation = GameTheme.HintPair, MouseFilter = MouseFilterEnum.Ignore };
            var (key, round) = Cap(hint, gamepad);
            var cap = new PanelContainer { ThemeTypeVariation = round ? GameTheme.ButtonCap : GameTheme.KeyCap, MouseFilter = MouseFilterEnum.Ignore };
            cap.AddChild(new Label { Text = key, ThemeTypeVariation = GameTheme.KeyName, HorizontalAlignment = HorizontalAlignment.Center });
            pair.AddChild(cap);
            pair.AddChild(new Label { Text = words, ThemeTypeVariation = GameTheme.Hint, SizeFlagsVertical = SizeFlags.ShrinkCenter });
            AddChild(pair);
        }
    }

    /// <summary>The key or button for a hint, and whether its cap is round, as a gamepad's buttons are.</summary>
    private static (string Key, bool Round) Cap(Hint hint, bool gamepad) => (hint, gamepad) switch
    {
        (Hint.Select, false) => ("Enter", false),
        (Hint.Select, true) => ("A", true),
        (Hint.Back, false) => ("Esc", false),
        (Hint.Back, true) => ("B", true),
        _ => ("←  →", false),
    };
}

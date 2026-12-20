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
    public void Tell(IEnumerable<(Hint Hint, string Words)> hints, bool gamepad, System.Action? back = null)
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        foreach (var (hint, words) in hints)
        {
            var (key, round) = Cap(hint, gamepad);
            var pair = KeyCaps.Pair(key, words, GameTheme.Hint, round);
            if (hint == Hint.Back && back is not null)
            {
                // Base Camp has no Back row. Make the existing hint usable by mouse too.
                pair.MouseFilter = MouseFilterEnum.Stop;
                pair.MouseDefaultCursorShape = CursorShape.PointingHand;
                pair.GuiInput += input =>
                {
                    if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } click
                        && new Rect2(Vector2.Zero, pair.Size).HasPoint(click.Position))
                    {
                        pair.AcceptEvent();
                        back();
                    }
                };
            }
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
        (Hint.Change, _) => ("←  →", false),
        // Both axes on one cap keep the camp footer compact in Russian.
        (Hint.ChooseInPack, _) => ("↕ ↔", false),
        (Hint.Use, false) => ("Enter", false),
        (Hint.Use, true) => ("A", true),
        (Hint.LeaveTake, _) => ("-  +", false),
        (Hint.Close, false) => ("Esc", false),
        (Hint.Close, true) => ("B", true),
        (Hint.Leave, _) => ("T", false),
        _ => ("↑  ↓", false),
    };
}

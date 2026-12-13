using Godot;

namespace Everest.Interface;

/// <summary>
/// A key drawn on its cap (#406), wherever the game names one: square-cornered for a key, round for
/// a gamepad's button, and filled with the rope's orange for the one key that does what's needed
/// now (clip in here, step onto the ladder).
/// </summary>
public static class KeyCaps
{
    public static PanelContainer Cap(string key, bool round = false, bool now = false)
    {
        var cap = new PanelContainer
        {
            ThemeTypeVariation = now ? GameTheme.KeyCapNow : round ? GameTheme.ButtonCap : GameTheme.KeyCap,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        cap.AddChild(new Label
        {
            Text = key,
            ThemeTypeVariation = now ? GameTheme.KeyNameNow : GameTheme.KeyName,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        return cap;
    }

    /// <summary>A key and what it does beside it, in <paramref name="look"/>.</summary>
    public static HBoxContainer Pair(string key, string words, string look, bool round = false, bool now = false)
    {
        var pair = new HBoxContainer { ThemeTypeVariation = GameTheme.HintPair, MouseFilter = Control.MouseFilterEnum.Ignore };
        pair.AddChild(Cap(key, round, now));
        pair.AddChild(new Label { Text = words, ThemeTypeVariation = look, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore });
        return pair;
    }
}

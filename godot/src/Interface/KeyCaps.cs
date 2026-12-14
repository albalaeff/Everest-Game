using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A key drawn on its cap (#406), wherever the game names one: square-cornered for a key, round for
/// a gamepad's button, and filled with the rope's orange for the one key that does what's needed
/// now (clip in here, step onto the ladder). Keys written apart by two spaces ("W  S") get a cap
/// each; <see cref="Mouse"/> is the mouse, drawn on its cap.
/// </summary>
public static partial class KeyCaps
{
    /// <summary>The mouse, as a key's name.</summary>
    public const string Mouse = "@mouse";

    public static PanelContainer Cap(string key, bool round = false, bool now = false)
    {
        var cap = new PanelContainer
        {
            ThemeTypeVariation = now ? GameTheme.KeyCapNow : round ? GameTheme.ButtonCap : GameTheme.KeyCap,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        if (key == Mouse)
        {
            cap.AddChild(new CapGlyph("mouse", now ? Palette.RopeInk : Palette.Snow));
            return cap;
        }
        cap.AddChild(new Label
        {
            Text = key,
            ThemeTypeVariation = now ? GameTheme.KeyNameNow : GameTheme.KeyName,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        return cap;
    }

    /// <summary>The caps of <paramref name="keys"/>, side by side.</summary>
    public static HBoxContainer Caps(string keys, bool round = false, bool now = false)
    {
        var caps = new HBoxContainer { ThemeTypeVariation = GameTheme.CapRow, MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var key in keys.Split("  ", System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries))
        {
            caps.AddChild(Cap(key, round, now));
        }
        return caps;
    }

    /// <summary>A key and what it does beside it, in <paramref name="look"/>.</summary>
    public static HBoxContainer Pair(string key, string words, string look, bool round = false, bool now = false)
    {
        var pair = new HBoxContainer { ThemeTypeVariation = GameTheme.HintPair, MouseFilter = Control.MouseFilterEnum.Ignore };
        pair.AddChild(Caps(key, round, now));
        pair.AddChild(new Label { Text = words, ThemeTypeVariation = look, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore });
        return pair;
    }

    /// <summary>A key and the glyph of what it does beside it, <paramref name="size"/> pixels square.</summary>
    public static HBoxContainer Glyph(string key, string glyph, int size)
    {
        var pair = new HBoxContainer { ThemeTypeVariation = GameTheme.HintPair, MouseFilter = Control.MouseFilterEnum.Ignore };
        pair.AddChild(Caps(key));
        pair.AddChild(Icons.GlyphPicture(glyph, size, Palette.Mist.Paint()));
        return pair;
    }

    /// <summary>A glyph on a key's cap, a little taller than the key's letters stand.</summary>
    private sealed partial class CapGlyph : TextureRect
    {
        public CapGlyph(string glyph, Rgba ink)
        {
            Texture = Icons.Glyph(glyph);
            ExpandMode = ExpandModeEnum.IgnoreSize;
            StretchMode = StretchModeEnum.KeepAspectCentered;
            TextureFilter = TextureFilterEnum.LinearWithMipmaps;
            SelfModulate = ink.Paint();
            MouseFilter = MouseFilterEnum.Ignore;
        }

        // A TextureRect keeps its own minimum size, so the glyph's size is set as its custom one.
        public override void _Notification(int what)
        {
            if (what is (int)NotificationThemeChanged or (int)NotificationEnterTree)
            {
                var size = GetThemeFontSize("font_size", GameTheme.KeyName) * 1.3f;
                CustomMinimumSize = new Vector2(size, size);
            }
        }
    }
}

using System.Collections.Generic;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The game's pictures (#406): the gear drawn in colour, lit from the top left, as a climber knows it
/// (`icons/`, the pack's items and what's worn), and the plain line glyphs that stand for a reading,
/// a key's job or a symptom in place of words (`icons/ui/`), white and tinted where they're drawn.
/// Both imported at four times their size with mipmaps, so they stay crisp on any screen's size.
/// </summary>
public static class Icons
{
    private static readonly Dictionary<string, Texture2D> Loaded = [];

    /// <summary>The gear's picture, by its name in content/pack.json.</summary>
    public static Texture2D Of(string name) => Load($"res://icons/{name}.svg");

    /// <summary>A line glyph, by its file's name in icons/ui/.</summary>
    public static Texture2D Glyph(string name) => Load($"res://icons/ui/{name}.svg");

    /// <summary>The gear's picture, <paramref name="size"/> pixels square, in its own colours.</summary>
    public static TextureRect Picture(string name, int size) => Rect(Of(name), size, Colors.White);

    /// <summary>A line glyph, <paramref name="size"/> pixels square, in <paramref name="tint"/>.</summary>
    public static TextureRect GlyphPicture(string name, int size, Color tint) => Rect(Glyph(name), size, tint);

    private static Texture2D Load(string path)
    {
        if (!Loaded.TryGetValue(path, out var texture))
        {
            texture = GD.Load<Texture2D>(path);
            Loaded[path] = texture;
        }
        return texture;
    }

    private static TextureRect Rect(Texture2D texture, int size, Color tint) => new()
    {
        Texture = texture,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(size, size),
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        SelfModulate = tint,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };
}

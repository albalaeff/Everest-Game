using System.Collections.Generic;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The gear drawn as line pictures (#406, `icons/`): one weight of line, round ends, white, tinted
/// where they're drawn. Imported at four times their size with mipmaps, so they stay crisp on any
/// screen's size.
/// </summary>
public static class Icons
{
    private static readonly Dictionary<string, Texture2D> Loaded = [];

    public static Texture2D Of(string name)
    {
        if (!Loaded.TryGetValue(name, out var texture))
        {
            texture = GD.Load<Texture2D>($"res://icons/{name}.svg");
            Loaded[name] = texture;
        }
        return texture;
    }

    /// <summary>The picture of <paramref name="name"/>, <paramref name="size"/> pixels square.</summary>
    public static TextureRect Picture(string name, int size, Color tint)
    {
        return new TextureRect
        {
            Texture = Of(name),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(size, size),
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            SelfModulate = tint,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
    }
}

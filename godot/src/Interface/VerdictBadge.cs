using System;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The verdict's badge on the debrief (#488): a round medal in the colour of how the climb went, ice
/// blue, the sun's gold or red, a ring round a darker disc, a fainter ring outside it, and the glyph of
/// what it came to in the middle: a tick for a clean climb, the rope that caught them, the serac that
/// came down.
/// </summary>
public sealed partial class VerdictBadge : Control
{
    private readonly Texture2D _glyph;
    private readonly Color _colour;

    public VerdictBadge(string glyph, Color colour, float size)
    {
        _glyph = Icons.Glyph(glyph);
        _colour = colour;
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public override void _Draw()
    {
        var size = Math.Min(Size.X, Size.Y);
        var centre = Size / 2;
        var line = Math.Max(2f, size / 26);
        var outer = size / 2 - line / 2;
        var ring = outer - line * 2.2f;
        DrawArc(centre, outer, 0, Mathf.Tau, 96, _colour with { A = 0.32f }, Math.Max(1f, line / 2), true);
        DrawCircle(centre, ring, new Color(_colour.R * 0.16f, _colour.G * 0.16f, _colour.B * 0.2f, 0.92f));
        DrawCircle(centre, ring, _colour with { A = 0.12f });
        DrawArc(centre, ring, 0, Mathf.Tau, 96, _colour, line, true);
        var glyph = ring * 1.08f;
        DrawTextureRect(_glyph, new Rect2(centre - new Vector2(glyph, glyph) / 2, new Vector2(glyph, glyph)), false, _colour);
    }
}

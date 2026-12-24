using System;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Houses.Shape;

namespace Everest.Kathmandu.Houses;

internal static partial class Fittings
{
    // A painted sheet over a folded steel box. The placed piece's seed picks the lettering.
    private static Shape Lettered(Skin board, Faces lettered)
    {
        var s = new Shape(3, .6f);
        var deep = Span.Of(-.05f, .05f);
        s.Use(board, Dye.First).Box(Whole, Whole, deep, lettered);
        return s.Use(Skin.Enamel, Dye.First).Box(Whole, Whole, deep, Faces.All & ~lettered);
    }

    // A garden tree: trunk, a few limbs, and leaves in clumps.
    private static Shape Tree()
    {
        var s = new Shape(5, 6, 5);
        var random = new Random(77);
        s.Use(Skin.Timber, Dye.Wood).Turn(new(0, 0, 0), Vector3.Zero, 7, true, (.032f, -.52f, 0), (.022f, -.3f, 0), (.018f, .05f, 0), (.004f, .3f, 0));
        (Vector3 At, float Size)[] clumps = [(new(0, .3f, 0), .22f), (new(.22f, .1f, .08f), .2f), (new(-.2f, .14f, .14f), .19f), (new(-.1f, .06f, -.24f), .2f), (new(.12f, .24f, -.16f), .18f), (new(-.02f, .02f, .2f), .17f)];
        foreach (var (at, size) in clumps)
        {
            s.Use(Skin.Timber, Dye.Wood).Rod(new(new(0, at.Y - .24f, 0), Vector3.Zero), new(at, Vector3.Zero), .06f);
            s.Use(Skin.Leaf, Dye.First, .75f + .25f * (at.Y + .1f) / .4f).Foliage(random, at, new(size * 1.25f, size * .85f, size * 1.25f), 150, .031f, true);
        }
        return s;
    }
}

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

    // Two stacks of worn tyres and one stood against them.
    private static Shape Tyres()
    {
        var s = new Shape();
        s.Use(Skin.Cloth, Dye.Dark, .95f);
        ReadOnlySpan<(float, float, float)> Ring(float y) => new[] { (.17f, 0f, y + .1f), (.2f, 0f, y + .02f), (.29f, 0f, y), (.325f, 0f, y + .05f), (.325f, 0f, y + .14f), (.29f, 0f, y + .19f), (.2f, 0f, y + .17f), (.17f, 0f, y + .1f) };
        for (int i = 0; i < 5; i++) s.Turn(Vector3.Zero, new(-.36f + .02f * (i % 2), 0, .03f * (i % 3)), 11, false, Ring(i * .19f));
        for (int i = 0; i < 3; i++) s.Turn(Vector3.Zero, new(.36f, 0, .04f * (i % 2)), 11, false, Ring(i * .19f));
        return s;
    }

    // Red cooking-gas bottles, waiting to be swapped.
    private static Shape Cylinders()
    {
        var s = new Shape();
        for (int i = 0; i < 7; i++)
        {
            var at = new Vector3(-.55f + i % 4 * .36f + i / 4 * .15f, 0, i / 4 * .33f);
            s.Use(Skin.Enamel, i == 2 ? Dye.Blue : Dye.Red).Turn(Vector3.Zero, at, 9, false, (.12f, 0, 0), (.15f, 0, .06f), (.15f, 0, .43f), (.1f, 0, .52f), (.03f, 0, .54f));
            s.Use(Skin.Enamel, Dye.Steel).Turn(Vector3.Zero, at, 7, false, (.09f, 0, .5f), (.095f, 0, .62f), (.07f, 0, .62f));
        }
        return s;
    }

    // Plastic pipe on end, a coil of hose and tins of enamel.
    private static Shape Pipework()
    {
        var s = new Shape();
        var random = new Random(31);
        for (int i = 0; i < 9; i++)
        {
            float x = -.55f + i * .075f, high = 1.75f + .5f * random.NextSingle();
            s.Use(Skin.Enamel, i % 4 == 0 ? Dye.Blue : i % 3 == 0 ? Dye.Dark : Dye.Steel);
            s.Rod(Point.Metres(x, 0, .3f + .05f * (i % 2)), Point.Metres(x + .16f * (random.NextSingle() - .3f), high, .05f), .05f, 0, true);
        }
        Dye[] tins = [Dye.White, Dye.Brass, Dye.White, Dye.Blue, Dye.White, Dye.Red];
        for (int i = 0; i < 6; i++)
        {
            float x = i < 3 ? .24f + i * .24f : i < 5 ? .36f + (i - 3) * .24f : .48f, y = i < 3 ? 0 : i < 5 ? .22f : .44f;
            s.Use(Skin.Enamel, tins[i]).Turn(Vector3.Zero, new(x, y, .2f), 9, false, (.1f, 0, 0), (.1f, 0, .2f), (.085f, 0, .21f), (0, 0, .2f));
        }
        return s;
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

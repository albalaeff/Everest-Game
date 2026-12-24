using System;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Houses.Shape;

namespace Everest.Kathmandu.Houses;

internal static partial class Fittings
{
    // The ribbed black or blue water tank on nearly every roof.
    private static Shape Tank()
    {
        var s = new Shape(1.25f, 1.35f, 1.25f);
        s.Use(Skin.Enamel, Dye.First).Small();
        s.Turn(Vector3.Zero, Vector3.Zero, 16, true, (.47f, -.5f, 0), (.5f, -.45f, 0), (.5f, -.28f, 0), (.475f, -.26f, 0), (.475f, -.22f, 0), (.5f, -.2f, 0),
            (.5f, -.02f, 0), (.475f, 0, 0), (.475f, .04f, 0), (.5f, .06f, 0), (.49f, .22f, 0), (.36f, .36f, 0), (.2f, .4f, 0), (.2f, .47f, 0), (.17f, .5f, 0), (0, .5f, 0));
        (s.Close, s.Far) = (false, true);
        s.Turn(Vector3.Zero, Vector3.Zero, 7, true, (.5f, -.5f, 0), (.5f, .2f, 0), (.2f, .4f, 0), (0, .5f, 0));
        return s;
    }

    private static Shape Stand()
    {
        var s = new Shape(1.4f, 1.2f, 1.4f);
        s.Use(Skin.Enamel, Dye.First);
        foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                s.Box(Span.At(x * .46f, -.03f, .03f), Whole, Span.At(z * .46f, -.03f, .03f), Faces.All & ~Faces.Bottom);
                s.Rod(new(new(x * .46f, -.4f, z * .46f), Vector3.Zero), new(new(x * -.46f, .4f, z * .46f), Vector3.Zero), .025f);
            }
        s.Box(Whole, Span.At(.5f, -.06f, 0), Whole);
        return s;
    }

    // Evacuated tubes under a hot-water drum.
    private static Shape Heater()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Dark, .9f);
        for (int i = 0; i < 14; i++)
        {
            float x = -.86f + i * .1323f;
            s.Rod(Point.Metres(x, .22f, .78f), Point.Metres(x, 1.12f, -.42f), .058f);
        }
        s.Use(Skin.Enamel, Dye.Steel);
        foreach (int e in new[] { -1, 1 })
        {
            s.Rod(Point.Metres(e * .92f, .12f, .86f), Point.Metres(e * .92f, 1.16f, -.5f), .045f);
            s.Rod(Point.Metres(e * .92f, 0, -.5f), Point.Metres(e * .92f, 1.1f, -.5f), .045f);
            s.Rod(Point.Metres(e * .92f, 0, .8f), Point.Metres(e * .92f, .24f, .8f), .045f);
        }
        s.Rod(Point.Metres(-.95f, .2f, .8f), Point.Metres(.95f, .2f, .8f), .05f);
        const int n = 12;
        s.Use(Skin.Enamel, Dye.First);
        for (int i = 0; i < n; i++)
        {
            Point P(int k, float x, float r) => Point.Metres(x, 1.3f + r * Sin(Tau * k / n), -.5f + r * Cos(Tau * k / n));
            s.Quad(P(i, -1.02f, .23f), P(i, 1.02f, .23f), P(i + 1, 1.02f, .23f), P(i + 1, -1.02f, .23f));
            s.Triangle(P(i, 1.06f, 0), P(i, 1.02f, .23f), P(i + 1, 1.02f, .23f));
            s.Triangle(P(i, -1.06f, 0), P(i + 1, -1.02f, .23f), P(i, -1.02f, .23f));
        }
        return s;
    }

    // Bars left standing out of a column for the storey still to come.
    private static Shape Starters()
    {
        var s = new Shape();
        s.Use(Skin.Concrete, Dye.Cement).Box(Span.Of(-.16f, .16f), Span.At(0, -.1f, 0) with { B = .28f }, Span.Of(-.16f, .16f), Faces.All & ~Faces.Bottom);
        s.Use(Skin.Enamel, Dye.Rust);
        (float X, float Z, float Top, float Lean)[] bars = [(-.11f, -.11f, 1, .05f), (.11f, -.11f, .92f, -.04f), (-.11f, .11f, .96f, -.07f), (.11f, .11f, 1, .03f), (0, .12f, .88f, .02f)];
        foreach (var (x, z, top, lean) in bars)
            s.Rod(new(new(0, .28f, 0), new(x, 0, z)), new(new(0, top, 0), new(x + lean, 0, z - lean * .7f)), .022f);
        foreach (float y in new[] { .4f, .56f })
            foreach (int e in new[] { -1, 1 })
            {
                s.Rod(new(new(0, y, 0), new(-.13f, 0, e * .125f)), new(new(0, y, 0), new(.13f, 0, e * .125f)), .013f);
                s.Rod(new(new(0, y, 0), new(e * .125f, 0, -.13f)), new(new(0, y, 0), new(e * .125f, 0, .13f)), .013f);
            }
        return s;
    }

    private static Shape Aircon()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Cream).Box(Span.Of(-.41f, .41f), Span.Of(0, .56f), Span.Of(.1f, .4f));
        const int n = 14;
        for (int i = 0; i < n; i++)
        {
            Point P(int k, float r, float z) => Point.Metres(-.1f + r * Cos(Tau * k / n), .28f + r * Sin(Tau * k / n), z);
            s.Use(Skin.Room, Dye.Dark, .5f).Triangle(P(0, 0, .405f), P(i, .22f, .405f), P(i + 1, .22f, .405f));
            s.Use(Skin.Enamel, Dye.Cream).Quad(P(i, .22f, .42f), P(i, .245f, .42f), P(i + 1, .245f, .42f), P(i + 1, .22f, .42f));
            if (i % 2 == 0) s.Use(Skin.Enamel, Dye.Steel, .7f).Rod(P(0, 0, .415f), P(i, .23f, .42f), .012f);
        }
        s.Use(Skin.Enamel, Dye.Iron);
        foreach (float x in new[] { -.3f, .3f })
        {
            s.Rod(Point.Metres(x, -.03f, 0), Point.Metres(x, -.03f, .42f), .035f);
            s.Rod(Point.Metres(x, -.32f, .01f), Point.Metres(x, -.05f, .36f), .025f);
        }
        s.Use(Skin.Enamel, Dye.White, .8f);
        s.Rod(Point.Metres(.36f, .12f, .12f), Point.Metres(.52f, .05f, .03f), .045f);
        s.Rod(Point.Metres(.52f, .05f, .03f), Point.Metres(.52f, 1.35f, .03f), .045f);
        return s;
    }

    // Two metres of clothes line: shirts, a sari folded over it, a towel, trousers.
    private static Shape Washing()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.White).Rod(Point.Metres(-1.05f, 0, 0), Point.Metres(1.05f, 0, 0), .012f);
        Point P(float x, float y, float z) => Point.Metres(x, y, z);
        void Cloth(Dye dye, float x, float w, float drop, float swing)
        {
            s.Use(Skin.Cloth, dye);
            const int n = 4;
            for (int i = 0; i < n; i++)
            {
                float u0 = (float)i / n, u1 = (i + 1f) / n;
                float F(float u) => swing * Sin(u * 7 + x * 5);
                s.Quad(P(x + (u0 - .5f) * w, -drop, F(u0)), P(x + (u1 - .5f) * w, -drop, F(u1)), P(x + (u1 - .5f) * w, 0, F(u1) * .15f), P(x + (u0 - .5f) * w, 0, F(u0) * .15f), true);
            }
        }
        void Shirt(Dye dye, float x)
        {
            Cloth(dye, x, .4f, .62f, .03f);
            foreach (int e in new[] { -1, 1 })
                s.Quad(P(x + e * .19f, -.18f, 0), P(x + e * .4f, -.3f, .02f), P(x + e * .33f, -.13f, .02f), P(x + e * .19f, 0, 0), true);
        }
        Cloth(Dye.First, -.72f, .56f, 1.05f, .05f);
        Shirt(Dye.White, -.18f);
        Cloth(Dye.Second, .24f, .22f, .5f, .02f);
        Shirt(Dye.Blue, .62f);
        s.Use(Skin.Cloth, Dye.Iron);
        foreach (int e in new[] { -1, 1 })
            s.Quad(P(1 + e * .1f - .07f, -.85f, .02f * e), P(1 + e * .1f + .05f, -.85f, .02f * e), P(1 + e * .06f + .07f, 0, 0), P(1 + e * .06f - .08f, 0, 0), true);
        return s;
    }

    // Marigolds, a leafy tub and a cactus tin in a row.
    private static Shape Pots()
    {
        var s = new Shape();
        var random = new Random(71);
        void Pot(float x, float r, float h, Dye dye)
        {
            s.Use(Skin.Enamel, dye).Turn(Vector3.Zero, new(x, 0, 0), 8, false, (r * .72f, 0, 0), (r, 0, h), (r * 1.12f, 0, h), (r * 1.12f, 0, h + .04f), (r * .8f, 0, h + .03f));
        }
        Pot(-.42f, .15f, .26f, Dye.Clay);
        s.Use(Skin.Leaf, Dye.Green).Foliage(random, new(-.42f, .52f, 0), new(.22f, .24f, .2f), 34, .1f);
        s.Use(Skin.Leaf, Dye.Brass).Foliage(random, new(-.42f, .6f, .02f), new(.24f, .22f, .22f), 12, .05f);
        Pot(.02f, .17f, .3f, Dye.Second);
        s.Use(Skin.Leaf, Dye.Green).Foliage(random, new(.02f, .75f, 0), new(.24f, .42f, .24f), 48, .14f);
        Pot(.44f, .12f, .22f, Dye.Clay);
        s.Use(Skin.Leaf, Dye.Green).Foliage(random, new(.44f, .44f, 0), new(.18f, .2f, .18f), 26, .09f);
        s.Use(Skin.Leaf, Dye.Pink).Foliage(random, new(.44f, .5f, .02f), new(.2f, .18f, .2f), 10, .05f);
        return s;
    }

    // Bougainvillea spilling over a parapet or a garden wall.
    private static Shape Vine()
    {
        var s = new Shape(2, 1.4f, .5f);
        var random = new Random(37);
        s.Use(Skin.Leaf, Dye.Green);
        s.Foliage(random, new(0, .12f, 0), new(.5f, .32f, .42f), 90, .15f, false);
        for (int i = 0; i < 6; i++)
        {
            float x = -.42f + i * .17f;
            s.Use(Skin.Leaf, Dye.Green).Foliage(random, new(x, -.18f - .13f * (i % 3), .24f), new(.13f, .3f, .1f), 20, .12f);
            s.Use(Skin.Leaf, Dye.Pink).Foliage(random, new(x + .06f, -.05f - .16f * (i % 3), .3f), new(.15f, .26f, .1f), 16, .085f);
        }
        s.Use(Skin.Leaf, Dye.Pink).Foliage(random, new(0, .2f, .1f), new(.52f, .3f, .4f), 44, .09f);
        return s;
    }

    // A clipped shrub or the crown of a small garden tree, stretched to size.
    private static Shape Bush()
    {
        var s = new Shape(1.2f, 1.4f, 1.2f);
        var random = new Random(53);
        s.Use(Skin.Leaf, Dye.Green, .45f).Foliage(random, new(0, .5f, 0), new(.34f, .36f, .34f), 60, .24f, true);
        s.Use(Skin.Leaf, Dye.Green).Foliage(random, new(0, .5f, 0), new(.5f, .5f, .5f), 150, .15f, true);
        return s;
    }

    // Steel posts and a sloping sheet roof over part of a terrace.
    private static Shape Canopy()
    {
        var s = new Shape(3.4f, 2.4f, 3);
        s.Use(Skin.Enamel, Dye.Second);
        foreach (float x in new[] { -.46f, .46f })
        {
            s.Rod(new(new(x, -.5f, .44f), Vector3.Zero), new(new(x, .5f, .44f), new(0, -.38f, 0)), .07f);
            s.Rod(new(new(x, -.5f, -.44f), Vector3.Zero), new(new(x, .5f, -.44f), new(0, -.06f, 0)), .07f);
            s.Rod(new(new(x, .5f, .5f), new(0, -.36f, 0)), new(new(x, .5f, -.5f), new(0, -.04f, 0)), .06f);
        }
        for (int i = 0; i < 4; i++)
        {
            float z = -.44f + i * .29f, y = -.05f - .1f * i;
            s.Rod(new(new(-.5f, .5f, z), new(0, y, 0)), new(new(.5f, .5f, z), new(0, y, 0)), .045f);
        }
        Point P(float x, float z, float y) => new(new(x, .5f, z), new(0, y, 0));
        s.Use(Skin.Sheet, Dye.First).Quad(P(-.55f, .56f, -.36f), P(.55f, .56f, -.36f), P(.55f, -.55f, 0), P(-.55f, -.55f, 0));
        s.Use(Skin.Sheet, Dye.First, .45f).Quad(P(-.55f, -.55f, -.01f), P(.55f, -.55f, -.01f), P(.55f, .56f, -.37f), P(-.55f, .56f, -.37f));
        return s;
    }

    private static Shape Dish()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Steel).Rod(Point.Metres(0, 0, 0), Point.Metres(0, .7f, 0), .05f);
        const int n = 14;
        var tilt = new Basis(Vector3.Right, -.85f);
        Point P(int i, float r) { var p = tilt * new Vector3(r * Sin(Tau * i / n), r * r * .55f, r * Cos(Tau * i / n)); return Point.Metres(p.X, p.Y + .72f, p.Z + .04f); }
        s.Use(Skin.Enamel, Dye.First);
        for (int i = 0; i < n; i++)
        {
            s.Triangle(P(i, 0), P(i, .22f), P(i + 1, .22f));
            s.Triangle(P(i, 0), P(i + 1, .22f), P(i, .22f));
            s.Quad(P(i, .22f), P(i, .45f), P(i + 1, .45f), P(i + 1, .22f), true);
        }
        var focus = tilt * new Vector3(0, .5f, .1f);
        s.Use(Skin.Enamel, Dye.Iron).Rod(P(0, .43f), Point.Metres(focus.X, focus.Y + .72f, focus.Z + .04f), .022f);
        s.Box(Span.Of(focus.X - .04f, focus.X + .04f), Span.Of(focus.Y + .67f, focus.Y + .77f), Span.Of(focus.Z, focus.Z + .1f));
        return s;
    }

    private static Shape Aerial()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Steel).Rod(Point.Metres(0, 0, 0), Point.Metres(0, 3.2f, 0), .035f);
        s.Rod(Point.Metres(0, 3.05f, -.6f), Point.Metres(0, 3.05f, .6f), .02f);
        for (int i = 0; i < 6; i++)
        {
            float z = -.55f + i * .22f, w = .42f - .035f * i;
            s.Rod(Point.Metres(-w, 3.07f, z), Point.Metres(w, 3.07f, z), .012f);
        }
        return s;
    }

    // Soil pipe with its collars and a side branch, against the wall.
    private static Shape Downpipe()
    {
        var s = new Shape(1, 6);
        s.Use(Skin.Enamel, Dye.First);
        Point P(float y, float up, float x = 0) => new(new(0, y, 0), new(x, up, .09f));
        s.Rod(P(-.5f, 0), P(.5f, 0), .1f);
        foreach (float y in new[] { -.36f, -.1f, .16f, .4f }) s.Box(Span.Of(-.07f, .07f), Span.At(y, -.05f, .05f), Span.Of(0, .16f), Faces.All & ~Faces.Back);
        s.Rod(P(-.1f, .1f), P(-.1f, .62f, .34f), .07f);
        s.Rod(P(.16f, .1f), P(.16f, .55f, .3f), .07f);
        return s;
    }

    // Electricity meters, their conduit and the tails that go up to the pole.
    private static Shape Meters()
    {
        var s = new Shape();
        for (int i = 0; i < 3; i++)
        {
            float x = -.26f + i * .26f, y = i % 2 * .07f;
            s.Use(Skin.Enamel, Dye.Steel).Box(Span.Of(x - .1f, x + .1f), Span.Of(y, y + .3f), Span.Of(0, .13f), Faces.All & ~Faces.Back);
            s.Use(Skin.Glass, Dye.First).Box(Span.Of(x - .07f, x + .07f), Span.Of(y + .14f, y + .26f), Span.Of(.13f, .135f), Faces.Front);
            s.Use(Skin.Enamel, Dye.Iron).Rod(Point.Metres(x, y + .3f, .04f), Point.Metres(.1f * (i - 1), .95f, .04f), .022f);
        }
        for (int i = 0; i < 4; i++)
            s.Rod(Point.Metres(.05f * (i - 1.5f), .9f, .04f), Point.Metres(.03f * (i - 1.5f), 1.7f, .05f), .02f);
        return s;
    }

    // The holy basil on its brick plinth, on many a terrace.
    private static Shape Tulsi()
    {
        var s = new Shape();
        s.Use(Skin.Facing, Dye.Red);
        s.Box(Span.Of(-.32f, .32f), Span.Of(0, .14f), Span.Of(-.32f, .32f));
        s.Box(Span.Of(-.22f, .22f), Span.Of(.14f, .78f), Span.Of(-.22f, .22f));
        s.Use(Skin.Plaster, Dye.White);
        s.Box(Span.Of(-.28f, .28f), Span.Of(.78f, .88f), Span.Of(-.28f, .28f));
        s.Use(Skin.Leaf, Dye.Green).Foliage(new Random(9), new(0, 1.12f, 0), new(.2f, .26f, .2f), 40, .08f);
        return s;
    }

    // A hanging cable of unit span: x runs from end to end, y is its sag, the thickness is metres on z and y.
    private static Shape Cable()
    {
        var s = new Shape(20, .6f);
        s.Use(Skin.Enamel, Dye.Dark, .8f);
        const int n = 10;
        Point P(int i, float y, float z) { float t = (float)i / n; return new(new(t, -4 * t * (1 - t), 0), new(0, y, z)); }
        for (int i = 0; i < n; i++)
        {
            const float r = .013f;
            s.Quad(P(i, -r, r), P(i + 1, -r, r), P(i + 1, r, 0), P(i, r, 0));
            s.Quad(P(i, r, 0), P(i + 1, r, 0), P(i + 1, -r, -r), P(i, -r, -r));
            s.Quad(P(i, -r, -r), P(i + 1, -r, -r), P(i + 1, -r, r), P(i, -r, r));
        }
        return s;
    }

    // Spare fibre wound in a ring and hung on the pole.
    private static Shape Coil()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Dark, .75f);
        foreach (var (r, tilt, z) in new[] { (.34f, .1f, 0f), (.3f, -.16f, .05f), (.38f, .02f, -.05f) })
            for (int i = 0; i < 12; i++)
            {
                Point P(int k) => Point.Metres(r * Sin(Tau * k / 12), -r + r * Cos(Tau * k / 12), z + tilt * Cos(Tau * k / 12) * r);
                s.Rod(P(i), P(i + 1), .055f);
            }
        return s;
    }

    private static Shape Transformer()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Steel);
        s.Box(Span.Of(-.42f, .42f), Span.Of(0, 1), Span.Of(-.3f, .3f));
        for (int i = 0; i < 7; i++) foreach (int e in new[] { -1, 1 })
            s.Box(Span.Of(-.38f + i * .12f, -.34f + i * .12f), Span.Of(.12f, .85f), e > 0 ? Span.Of(.3f, .45f) : Span.Of(-.45f, -.3f));
        s.Use(Skin.Ceramic, Dye.Red);
        foreach (float x in new[] { -.25f, 0, .25f })
            s.Turn(Vector3.Zero, new(x, 1, 0), 7, false, (.05f, 0, 0), (.08f, 0, .06f), (.04f, 0, .09f), (.08f, 0, .15f), (.04f, 0, .18f), (.06f, 0, .25f), (0, 0, .27f));
        s.Use(Skin.Enamel, Dye.Iron).Box(Span.Of(-.75f, .75f), Span.Of(-.12f, 0), Span.Of(-.12f, .12f));
        return s;
    }

    // The way up to the flats: a dark stair between two shops.
    private static Shape Stair()
    {
        var s = new Shape(1, 2.4f);
        s.Use(Skin.Room, Dye.Cream, .35f);
        s.Box(Span.At(-.5f, 0, .01f), Whole, Span.Of(-1.6f, 0), Faces.Right);
        s.Box(Span.At(.5f, -.01f, 0), Whole, Span.Of(-1.6f, 0), Faces.Left);
        s.Box(Whole, Span.At(.5f, -.01f, 0), Span.Of(-1.6f, 0), Faces.Bottom);
        s.Use(Skin.Room, Dye.Dark, .25f).Box(Whole, Whole, Span.Of(-1.62f, -1.6f), Faces.Front);
        for (int i = 0; i < 7; i++)
            s.Use(Skin.Concrete, Dye.Cement, .8f - .08f * i).Box(Whole, Span.At(-.5f, i * .18f, (i + 1) * .18f), Span.Of(-1.6f, -.1f - i * .2f), Faces.Front | Faces.Top);
        return s;
    }

    private static Shape Globe()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Iron).Turn(Vector3.Zero, Vector3.Zero, 8, false, (.09f, 0, 0), (.09f, 0, .04f), (.03f, 0, .07f), (.03f, 0, .14f), (.07f, 0, .16f));
        s.Use(Skin.Lamp, Dye.White).Turn(Vector3.Zero, new(0, .27f, 0), 10, false, (.05f, 0, -.12f), (.11f, 0, -.06f), (.125f, 0, 0), (.11f, 0, .06f), (.05f, 0, .115f), (0, 0, .125f));
        return s;
    }

    // A metre of iron spikes on a wall's coping.
    private static Shape Spikes()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.First);
        foreach (float y in new[] { .1f, .36f }) s.Box(Whole, Span.Of(y - .014f, y + .014f), Span.Of(-.014f, .014f), Faces.Open | Faces.Back | Faces.Bottom);
        for (int i = 0; i < 7; i++)
        {
            float x = -.43f + i * .143f;
            s.Rod(new(new(x, 0, 0), Vector3.Zero), new(new(x, 0, 0), new(0, .5f, 0)), .015f);
            foreach (int e in new[] { -1, 1 })
            {
                Point a = new(new(x, 0, 0), new(-.03f * e, .5f, 0)), b = new(new(x, 0, 0), new(.03f * e, .5f, 0)), c = new(new(x, 0, 0), new(0, .62f, 0));
                s.Triangle(a, b, c);
            }
        }
        return s;
    }
}

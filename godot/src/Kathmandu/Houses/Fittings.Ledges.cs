using System;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Houses.Shape;

namespace Everest.Kathmandu.Houses;

internal static partial class Fittings
{
    // A gable's triangle: base along z, the ridge along x at the top.
    private static Shape Gable()
    {
        var s = new Shape(5, 1.5f, 7);
        s.Use(Skin.Given, Dye.First);
        foreach (int e in new[] { -1, 1 })
        {
            Point P(float y, float z) => new(new(e * .5f, y, z), Vector3.Zero);
            s.Triangle(P(-.5f, .5f * e), P(-.5f, -.5f * e), P(.5f, 0));
        }
        return s;
    }

    // Four tiled slopes that meet in a short ridge, boarded below, clay rolls along the hips.
    private static Shape Hip()
    {
        var s = new Shape(9, 1.7f, 8);
        Point P(float x, float y, float z) => new(new(x, y, z), Vector3.Zero);
        const float r = .16f;
        s.Use(Skin.Roof, Dye.First);
        s.Quad(P(-.5f, -.5f, .5f), P(.5f, -.5f, .5f), P(r, .5f, 0), P(-r, .5f, 0));
        s.Quad(P(.5f, -.5f, -.5f), P(-.5f, -.5f, -.5f), P(-r, .5f, 0), P(r, .5f, 0));
        s.Triangle(P(.5f, -.5f, .5f), P(.5f, -.5f, -.5f), P(r, .5f, 0));
        s.Triangle(P(-.5f, -.5f, -.5f), P(-.5f, -.5f, .5f), P(-r, .5f, 0));
        s.Use(Skin.Timber, Dye.White, .5f).Quad(P(-.5f, -.5f, -.5f), P(.5f, -.5f, -.5f), P(.5f, -.5f, .5f), P(-.5f, -.5f, .5f));
        s.Use(Skin.Enamel, Dye.White);
        s.Box(Whole, Span.At(-.5f, -.16f, .02f), Span.At(.5f, -.02f, .04f));
        s.Box(Whole, Span.At(-.5f, -.16f, .02f), Span.At(-.5f, -.04f, .02f));
        s.Box(Span.At(.5f, -.02f, .04f), Span.At(-.5f, -.16f, .02f), Whole);
        s.Box(Span.At(-.5f, -.04f, .02f), Span.At(-.5f, -.16f, .02f), Whole);
        s.Use(Skin.Ceramic, Dye.First, .8f);
        foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
                s.Rod(P(x * .5f, -.5f, z * .5f), P(x * r, .5f, 0), .17f, .13f);
        s.Rod(P(-r - .01f, .5f, 0), P(r + .01f, .5f, 0), .19f, .15f, true);
        return s;
    }

    private static Shape Hood()
    {
        var s = new Shape(1.6f);
        s.Use(Skin.Plaster, Dye.First).Moulding(Whole, 0, (0, 0), (.06f, 0), (.06f, .07f), (.13f, .1f), (.22f, .16f), (.24f, .23f), (0, .26f));
        return s;
    }

    // A thin concrete sunshade, falling a little to its drip.
    private static Shape Chajja()
    {
        var s = new Shape(1.8f, 1, .5f);
        Point P(float x, float z, float y) => new(new(x, 0, z), new(0, y, 0));
        s.Use(Skin.Concrete, Dye.First);
        s.Quad(P(-.5f, 1, 0), P(.5f, 1, 0), P(.5f, 0, .1f), P(-.5f, 0, .1f));
        s.Quad(P(-.5f, 1, -.075f), P(.5f, 1, -.075f), P(.5f, 1, 0), P(-.5f, 1, 0));
        s.Use(Skin.Concrete, Dye.First, .6f).Quad(P(-.5f, 0, -.03f), P(.5f, 0, -.03f), P(.5f, 1, -.075f), P(-.5f, 1, -.075f));
        s.Use(Skin.Concrete, Dye.First, .85f);
        s.Quad(P(.5f, 1, -.075f), P(.5f, 0, -.03f), P(.5f, 0, .1f), P(.5f, 1, 0));
        s.Quad(P(-.5f, 0, -.03f), P(-.5f, 1, -.075f), P(-.5f, 1, 0), P(-.5f, 0, .1f));
        return s;
    }

    // A strip of sloping tiles over a shop row or round a terrace. y is its fall, z its reach.
    private static Shape Skirt()
    {
        var s = new Shape(6, .7f, 1);
        Point P(float x, float y, float z, float up = 0) => new(new(x, y, z), new(0, up, 0));
        s.Use(Skin.Roof, Dye.First).Quad(P(-.5f, 0, 1), P(.5f, 0, 1), P(.5f, 1, 0), P(-.5f, 1, 0));
        s.Use(Skin.Concrete, Dye.White, .5f).Quad(P(-.5f, 1, 0, -.12f), P(.5f, 1, 0, -.12f), P(.5f, 0, 1, -.12f), P(-.5f, 0, 1, -.12f));
        s.Use(Skin.Enamel, Dye.White).Quad(P(-.5f, 0, 1, -.12f), P(.5f, 0, 1, -.12f), P(.5f, 0, 1), P(-.5f, 0, 1));
        s.Use(Skin.Plaster, Dye.White);
        s.Quad(P(.5f, 0, 1, -.12f), P(.5f, 1, 0, -.12f), P(.5f, 1, 0), P(.5f, 0, 1));
        s.Quad(P(-.5f, 1, 0, -.12f), P(-.5f, 0, 1, -.12f), P(-.5f, 0, 1), P(-.5f, 1, 0));
        s.Use(Skin.Ceramic, Dye.First).Rod(P(-.5f, 1, 0, .04f), P(.5f, 1, 0, .04f), .14f, .1f, true);
        return s;
    }

    // Striped canvas on two arms, a cut valance along its front. y is its fall, z its reach. The canvas is held at the wall and
    // on the rod and swells between them. Each flap of the valance is one piece of cloth from the rod to its point.
    private static Shape Awning()
    {
        var s = new Shape(2.6f, .32f, 1);
        Point P(float x, float y, float z, float up = 0) => new(new(x, y, z), new(0, up, 0));
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f - .5f, b = a + .1f, m = (a + b) / 2;
            s.Use(Skin.Cloth, i % 2 == 0 ? Dye.First : Dye.Second);
            s.Quad(P(a, .5f, .5f), P(b, .5f, .5f), P(b, 1, 0), P(a, 1, 0), true);
            s.Quad(P(b, .5f, .5f), P(a, .5f, .5f), P(a, 0, 1), P(b, 0, 1), true);
            s.Quad(P(a, 0, 1, -.16f), P(m, 0, 1, -.23f), P(m, 0, 1), P(a, 0, 1), true);
            s.Quad(P(m, 0, 1, -.23f), P(b, 0, 1, -.16f), P(b, 0, 1), P(m, 0, 1), true);
        }
        s.Use(Skin.Enamel, Dye.Steel);
        foreach (float x in new[] { -.47f, .47f }) s.Rod(P(x, 1, 0, -.45f), P(x, 0, 1, -.02f), .025f);
        s.Rod(P(-.5f, 0, 1, -.01f), P(.5f, 0, 1, -.01f), .03f);
        return s;
    }

    private static Shape Cornice()
    {
        var s = new Shape(8);
        s.Use(Skin.Plaster, Dye.First).Moulding(Whole, 0, (0, -.42f), (.07f, -.42f), (.07f, -.3f), (.04f, -.28f), (.04f, -.13f),
            (.16f, -.08f), (.3f, .03f), (.42f, .07f), (.46f, .16f), (.46f, .24f), (0, .31f));
        return s;
    }

    // One metre of blocks under a cornice.
    private static Shape Dentils()
    {
        var s = new Shape();
        s.Use(Skin.Plaster, Dye.First);
        for (int i = 0; i < 5; i++) s.Box(Span.At(-.4f + i * .2f, -.055f, .055f), Span.Of(-.13f, 0), Span.Of(0, .19f), Faces.All & ~Faces.Back & ~Faces.Top);
        return s;
    }

    private static Shape Belt()
    {
        var s = new Shape(6);
        s.Use(Skin.Plaster, Dye.First).Moulding(Whole, 0, (0, -.1f), (.05f, -.1f), (.05f, -.02f), (.11f, .02f), (.11f, .09f), (0, .13f));
        return s;
    }

    private static Shape Bracket()
    {
        var s = new Shape(.16f, .5f, .8f);
        s.Use(Skin.Concrete, Dye.First);
        Point P(float x, float y, float z) => new(new(x, y, z), Vector3.Zero);
        foreach (int e in new[] { -1, 1 })
        {
            Point a = P(e * .5f, -1, 0), b = P(e * .5f, 0, 0), c = P(e * .5f, 0, 1), d = P(e * .5f, -.3f, 1), m = P(e * .5f, -.72f, .3f);
            if (e > 0) { s.Triangle(m, a, b); s.Quad(d, m, b, c); }
            else { s.Triangle(a, m, b); s.Quad(m, d, c, b); }
        }
        s.Quad(P(-.5f, -1, 0), P(.5f, -1, 0), P(.5f, -.72f, .3f), P(-.5f, -.72f, .3f));
        s.Quad(P(-.5f, -.72f, .3f), P(.5f, -.72f, .3f), P(.5f, -.3f, 1), P(-.5f, -.3f, 1));
        s.Quad(P(-.5f, -.3f, 1), P(.5f, -.3f, 1), P(.5f, 0, 1), P(-.5f, 0, 1));
        return s;
    }

    private static void Rails(Shape s, float width, params ReadOnlySpan<float> heights)
    {
        foreach (float y in heights)
            s.Bar(Whole, Span.At(y, y > .9f ? -width : -width / 2, y > .9f ? 0 : width / 2), Span.Of(-width * .6f, width * .6f), Faces.Open | Faces.Back | Faces.Bottom);
    }

    private static void Post(Shape s, float x, float r) =>
        s.Bar(Span.At(x, x < 0 ? 0 : -2 * r, x < 0 ? 2 * r : 0), Span.At(0, 0, 0) with { B = 1 }, Span.Of(-r, r), Faces.All & ~Faces.Bottom);

    // Plain welded bars with a hoop in every other gap.
    private static Shape Bars()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.First);
        Rails(s, .04f, .1f, .82f, 1);
        Post(s, -.5f, .02f);
        for (int i = 1; i < 8; i++)
            s.Small(i % 2 == 0).Bar(Span.At(i / 8f - .5f, -.007f, .007f), Span.Between(.1f, i % 2 == 0 ? .82f : 1), Span.Of(-.007f, .007f), Faces.Front | Faces.Back | Faces.Left | Faces.Right);
        return s;
    }

    // Cast concrete balusters between two copings.
    private static Shape Balusters()
    {
        var s = new Shape();
        s.Use(Skin.Plaster, Dye.First);
        s.Box(Whole, Span.At(0, 0, .13f), Span.Of(-.09f, .09f), Faces.All & ~Faces.Bottom);
        s.Box(Whole, Span.At(1, -.12f, 0), Span.Of(-.11f, .11f));
        for (int i = 0; i < 4; i++)
        {
            s.Small().Turn(new(i / 4f - .375f, 0, 0), Vector3.Zero, 6, false, (.055f, 0, .13f), (.055f, 0, .18f), (.034f, 0, .22f),
                (.075f, .42f, 0), (.03f, .74f, 0), (.055f, 1, -.17f), (.055f, 1, -.12f));
            (s.Close, s.Far) = (false, true);
            s.Box(Span.At(i / 4f - .375f, -.055f, .055f), new(0, .13f, 1, -.12f), Span.Of(-.04f, .04f), Faces.Front | Faces.Back);
            s.Close = true;
        }
        return s;
    }

    // Pressed steel panels: a framed sheet with a raised lozenge, a gap under the handrail.
    private static Shape Panels()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.First);
        Rails(s, .045f, .08f, .76f, 1);
        Post(s, -.5f, .022f);
        s.Use(Skin.Enamel, Dye.First, .85f).Box(Span.Full(.04f), Span.Between(.08f, .76f), Span.Of(-.008f, .008f), Faces.Front | Faces.Back);
        s.Use(Skin.Enamel, Dye.First);
        s.Small();
        foreach (int side in new[] { 1, -1 })
        {
            Point P(float x, float y) => new(new(x * side, y, 0), new(0, 0, .022f * side));
            foreach (float x in new[] { -.22f, .24f })
            {
                Point top = P(x, .7f), low = P(x, .14f), left = P(x - .17f, .42f), right = P(x + .17f, .42f);
                Point mid = new(new(x * side, .42f, 0), new(0, 0, .055f * side));
                s.Triangle(low, right, mid);
                s.Triangle(right, top, mid);
                s.Triangle(top, left, mid);
                s.Triangle(left, low, mid);
            }
        }
        return s;
    }

    private static Shape Pipes()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Steel);
        Rails(s, .05f, 1);
        Rails(s, .026f, .16f, .37f, .58f, .79f);
        Post(s, -.5f, .025f);
        return s;
    }

    // Pierced concrete blocks laid as a parapet.
    private static Shape Jali()
    {
        var s = new Shape();
        s.Use(Skin.Concrete, Dye.First);
        s.Box(Whole, Span.At(1, -.08f, 0), Span.Of(-.09f, .09f));
        s.Box(Whole, Span.At(0, 0, .08f), Span.Of(-.07f, .07f), Faces.Front | Faces.Back | Faces.Top);
        (s.Close, s.Far) = (false, true);
        s.Use(Skin.Lattice, Dye.First).Box(Whole, new(0, .08f, 1, -.08f), Span.Of(-.05f, .05f), Faces.Front | Faces.Back);
        (s.Close, s.Far) = (true, false);
        s.Use(Skin.Concrete, Dye.First);
        for (int i = 0; i <= 5; i++)
            s.Box(Span.At(i / 5f - .5f, i == 0 ? 0 : -.022f, i == 5 ? 0 : .022f), Span.Full(.08f) with { A = 0, B = 1 }, Span.Of(-.05f, .05f), Faces.Front | Faces.Back | Faces.Left | Faces.Right);
        for (int j = 1; j < 4; j++)
            s.Box(Whole, Span.At(j / 4f, -.022f, .022f), Span.Of(-.05f, .05f), Faces.Front | Faces.Back | Faces.Top | Faces.Bottom);
        s.Use(Skin.Concrete, Dye.First, .75f);
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 4; j++)
            {
                // A quarter-turned square inside each hole.
                Point C(float dx, float dy) => new(new(-.4f + i * .2f + dx, (j + .5f) / 4 + dy, 0), Vector3.Zero);
                foreach (int e in new[] { -1, 1 })
                    foreach (int f in new[] { -1, 1 })
                        s.Quad(C(e * .1f, 0), C(e * .066f, 0), C(0, f * .082f), C(0, f * .125f), true, Vector3.Back);
            }
        return s;
    }

    private static Shape GlassRail()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Steel);
        Rails(s, .05f, 1);
        Post(s, -.5f, .022f);
        s.Use(Skin.Glass, Dye.Blue).Box(Span.Full(.06f), Span.At(0, .1f, 0) with { B = .9f }, Span.Of(-.008f, .008f), Faces.Front | Faces.Back);
        return s;
    }

    // A half-round balcony. x is its width along the wall, z how far it swells out.
    private const int Bow = 14;
    private static Point Swell(int i, float y, float up, float shrink = 0)
    {
        float a = PI * i / Bow;
        var way = new Vector3(-Cos(a), 0, Sin(a));
        return new(new(way.X * .5f, y, way.Z), new Vector3(0, up, 0) - way * shrink);
    }

    private static Shape RoundSlab()
    {
        var s = new Shape(3, .16f, 1.1f);
        for (int i = 0; i < Bow; i++)
        {
            s.Use(Skin.Plaster, Dye.First).Quad(Swell(i, -.5f, 0), Swell(i + 1, -.5f, 0), Swell(i + 1, .5f, 0), Swell(i, .5f, 0));
            Point top = new(new(0, .5f, 0), Vector3.Zero), low = new(new(0, -.5f, 0), Vector3.Zero);
            s.Use(Skin.Floor, Dye.Cement).Triangle(top, Swell(i, .5f, 0), Swell(i + 1, .5f, 0));
            s.Use(Skin.Plaster, Dye.First, .55f).Triangle(low, Swell(i + 1, -.5f, 0), Swell(i, -.5f, 0));
        }
        return s;
    }

    private static Shape RoundRail()
    {
        var s = new Shape(3, 1, 1.1f);
        s.Use(Skin.Enamel, Dye.First);
        for (int i = 0; i < Bow; i++)
        {
            s.Rod(Swell(i, 1, 0, .06f), Swell(i + 1, 1, 0, .06f), .055f, .05f);
            s.Rod(Swell(i, .1f, 0, .06f), Swell(i + 1, .1f, 0, .06f), .03f);
            s.Small().Rod(Swell(i, .8f, 0, .06f), Swell(i + 1, .8f, 0, .06f), .025f);
            s.Small(false);
        }
        for (int i = 0; i <= Bow * 2; i++)
        {
            float a = PI * i / (Bow * 2);
            var way = new Vector3(-Cos(a), 0, Sin(a));
            var foot = new Point(new(way.X * .5f, 0, way.Z), way * -.06f);
            s.Small(i % 3 != 0).Rod(foot, foot with { Anchor = foot.Anchor + Vector3.Up }, i % 7 == 0 ? .034f : .014f);
        }
        return s;
    }

    // Round shaft, moulded foot, leafy head. The width sets its girth.
    private static Shape Column()
    {
        var s = new Shape(.34f, 3, .34f);
        s.Use(Skin.Plaster, Dye.First);
        s.Box(Span.Full(-.07f), Span.At(-.5f, 0, .16f), Span.Full(-.07f), Faces.All & ~Faces.Bottom);
        s.Turn(Vector3.Zero, Vector3.Zero, 14, true, (.62f, -.5f, .16f), (.66f, -.5f, .21f), (.6f, -.5f, .27f), (.52f, -.5f, .33f),
            (.5f, -.1f, 0), (.44f, .5f, -.4f), (.5f, .5f, -.37f), (.45f, .5f, -.33f), (.52f, .5f, -.24f), (.68f, .5f, -.12f));
        s.Box(Span.Full(-.09f), Span.At(.5f, -.12f, 0), Span.Full(-.09f), Faces.All & ~Faces.Top);
        return s;
    }

    private static Shape Pilaster()
    {
        var s = new Shape(.4f, 3);
        s.Use(Skin.Plaster, Dye.First);
        s.Box(Whole, Span.Full(.1f), Span.Of(0, .09f), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Span.Full(.09f), Span.Full(.45f), Span.Of(.09f, .11f), Faces.Open);
        s.Box(Span.Full(-.05f), Span.At(-.5f, 0, .26f), Span.Of(0, .13f), Faces.Open);
        s.Box(Span.Full(-.03f), Span.At(-.5f, .26f, .32f), Span.Of(0, .115f), Faces.Open);
        s.Box(Span.Full(-.03f), Span.At(.5f, -.28f, -.22f), Span.Of(0, .12f), Faces.Open | Faces.Bottom);
        s.Box(Span.Full(-.05f), Span.At(.5f, -.2f, -.09f), Span.Of(0, .13f), Faces.Open | Faces.Bottom);
        s.Box(Span.Full(-.09f), Span.At(.5f, -.09f, 0), Span.Of(0, .17f), Faces.Open | Faces.Bottom);
        return s;
    }

    // An eaves strut leaning out from the wall, thicker where its figure is carved.
    private static Shape Strut()
    {
        var s = new Shape(.13f, 1, .9f);
        s.Use(Skin.Carved, Dye.First);
        Point P(float t, float x, float out_) => new(new(x, -1 + t, t), new(0, 0, out_));
        (float T, float Wide, float Out)[] ring = [(0, .5f, .06f), (.18f, .62f, .1f), (.3f, .45f, .07f), (.62f, .6f, .12f), (.8f, .45f, .07f), (1, .5f, .07f)];
        for (int i = 1; i < ring.Length; i++)
        {
            var (t0, w0, o0) = ring[i - 1];
            var (t1, w1, o1) = ring[i];
            s.Quad(P(t0, -w0, o0), P(t0, w0, o0), P(t1, w1, o1), P(t1, -w1, o1));
            s.Quad(P(t0, w0, o0), P(t0, w0, -.05f), P(t1, w1, -.05f), P(t1, w1, o1));
            s.Quad(P(t0, -w0, -.05f), P(t0, -w0, o0), P(t1, -w1, o1), P(t1, -w1, -.05f));
        }
        return s;
    }

    // San jhya: three lattice bays that lean out under a little roof.
    private static Shape BayWindow()
    {
        var s = new Shape(3.1f, 1.5f, .55f);
        const float lean = .24f;
        Point P(float x, float y, float z, float up = 0) => new(new(x, y, 0), new(0, up, z));
        s.Use(Skin.Timber, Dye.Second);
        for (int i = 0; i < 3; i++)
        {
            float a = i / 3f - .5f, b = a + 1 / 3f;
            s.Use(Skin.Lattice, Dye.Second).Quad(P(a, -.5f, .36f), P(b, -.5f, .36f), P(b, .5f, .36f + lean), P(a, .5f, .36f + lean));
        }
        for (int i = 0; i <= 3; i++)
            s.Use(Skin.Carved, Dye.Second).Rod(P(i / 3f - .5f, -.5f, .38f, -.06f), P(i / 3f - .5f, .5f, .38f + lean, .04f), .13f, .12f);
        foreach (int e in new[] { -1, 1 })
        {
            Point a = P(e * .5f, -.5f, 0), b = P(e * .5f, -.5f, .36f), c = P(e * .5f, .5f, .36f + lean), d = P(e * .5f, .5f, 0);
            s.Use(Skin.Lattice, Dye.Second, .8f);
            if (e > 0) s.Quad(b, a, d, c); else s.Quad(a, b, c, d);
        }
        s.Use(Skin.Carved, Dye.Second);
        s.Box(Span.Full(-.3f), Span.At(-.5f, -.17f, .02f), Span.Of(0, .5f));
        s.Box(Span.Full(-.12f), Span.At(-.5f, -.33f, -.17f), Span.Of(0, .34f));
        s.Box(Span.Full(-.3f), Span.At(.5f, -.02f, .13f), Span.Of(0, .8f));
        s.Use(Skin.Roof, Dye.First).Quad(new(new(-.5f, .5f, 0), new(-.48f, .1f, .98f)), new(new(.5f, .5f, 0), new(.48f, .1f, .98f)),
            new(new(.5f, .5f, 0), new(.48f, .5f, 0)), new(new(-.5f, .5f, 0), new(-.48f, .5f, 0)));
        s.Use(Skin.Timber, Dye.Second, .5f).Quad(new(new(-.5f, .5f, 0), new(-.48f, .13f, 0)), new(new(.5f, .5f, 0), new(.48f, .13f, 0)),
            new(new(.5f, .5f, 0), new(.48f, .06f, .98f)), new(new(-.5f, .5f, 0), new(-.48f, .06f, .98f)));
        foreach (float x in new[] { -.5f, -.167f, .167f, .5f })
            s.Use(Skin.Carved, Dye.Second).Rod(P(x, -.5f, .02f, -.75f), P(x, -.5f, .34f, -.28f), .1f, .1f);
        return s;
    }

    // One bay of the open attic below the eaves: posts, a pierced breast, a dark room behind.
    private static Shape GalleryBay()
    {
        var s = new Shape(1.25f, 2.1f);
        s.Use(Skin.Room, Dye.Dark, .3f).Box(Whole, Span.Between(-.2f, .5f), Span.Of(-.06f, -.05f), Faces.Front);
        s.Use(Skin.Lattice, Dye.Second).Box(Whole, Span.Between(-.42f, -.12f), Span.Of(.04f, .06f), Faces.Front);
        s.Use(Skin.Carved, Dye.Second);
        s.Box(Span.At(-.5f, -.075f, .075f), Whole, Span.Of(0, .19f), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Whole, Span.At(-.5f, 0, .15f), Span.Of(0, .23f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Box(Whole, Span.At(.5f, -.16f, 0), Span.Of(0, .23f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Use(Skin.Timber, Dye.Second).Box(Whole, Span.At(-.1f, -.05f, .05f), Span.Of(0, .21f), Faces.Front | Faces.Top | Faces.Bottom);
        foreach (int e in new[] { -1, 1 })
            s.Use(Skin.Timber, Dye.Second).Rod(P2(e * .5f, .5f, e * -.07f, -.55f), P2(e * .5f, .5f, e * -.42f, -.14f), .07f, .07f);
        return s;
        static Point P2(float x, float y, float dx, float dy) => new(new(x, y, 0), new(dx, dy, .1f));
    }
}

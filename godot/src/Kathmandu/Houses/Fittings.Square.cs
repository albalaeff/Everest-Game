using System;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Houses.Shape;

namespace Everest.Kathmandu.Houses;

// What only the houses round the Boudhanath Stupa have, after photographs of the real ones (docs/kathmandu-boudhanath.md).
internal static partial class Fittings
{
    // The head of an opening: an arch of so many pieces from its left foot to its right one, foot and crown in shares of the height.
    private static Point Curve(int i, int pieces, float foot, float z, float grow = 0, float left = -.5f, float right = .5f, float crown = .5f)
    {
        float a = PI * i / pieces;
        return new(new((left + right) / 2 - (right - left) / 2 * Cos(a), foot + (crown - foot) * Sin(a), 0), new(-Cos(a) * grow, Sin(a) * grow, z));
    }

    // What is left of the wall over an arch, the arch's own thickness, and a band that follows it.
    private static void Head(Shape s, int pieces, float foot, Skin wall, Dye paint, (float Wide, float Proud, Skin Skin, Dye Dye)? band, float deep = .16f, float left = -.5f, float right = .5f, float face = 0)
    {
        Point At(int i, float z, float grow = 0) => Curve(i, pieces, foot, z, grow, left, right);
        for (int i = 0; i < pieces; i++)
        {
            Point a = At(i, face), b = At(i + 1, face);
            s.Use(wall, paint).Quad(a, b, new(new(b.Anchor.X, .5f, 0), new(0, 0, face)), new(new(a.Anchor.X, .5f, 0), new(0, 0, face)), false, Vector3.Back);
            s.Use(wall, paint, .55f).Quad(At(i, face - deep), At(i + 1, face - deep), b, a);
            if (band is not { } rim) continue;
            float z = face + rim.Proud;
            s.Use(rim.Skin, rim.Dye);
            s.Quad(At(i, z, -.012f), At(i + 1, z, -.012f), At(i + 1, z, rim.Wide), At(i, z, rim.Wide), false, Vector3.Back);
            s.Quad(At(i, z, rim.Wide), At(i + 1, z, rim.Wide), At(i + 1, face, rim.Wide), At(i, face, rim.Wide));
            s.Quad(At(i, face, -.012f), At(i + 1, face, -.012f), At(i + 1, z, -.012f), At(i, z, -.012f));
        }
    }

    // Timber sashes: a frame, the uprights between the leaves, the rail under a fixed top light, thin bars across each leaf.
    private static void Sashes(Shape s, float bar, ReadOnlySpan<float> uprights, float rail, ReadOnlySpan<float> thin, float back = -.17f)
    {
        s.Use(Skin.Glass, Dye.First).Box(Whole, Whole, Span.Of(back - .01f, back), Faces.Front);
        s.Use(Skin.Timber, Dye.Second);
        var z = Span.Of(back, back + .075f);
        s.Box(Span.At(-.5f, 0, bar), Whole, z, Faces.Front | Faces.Right);
        s.Box(Span.At(.5f, -bar, 0), Whole, z, Faces.Front | Faces.Left);
        s.Box(Span.Full(bar), Span.At(.5f, -bar, 0), z, Faces.Front | Faces.Bottom);
        s.Box(Span.Full(bar), Span.At(-.5f, 0, bar * 1.3f), z, Faces.Front | Faces.Top);
        foreach (float x in uprights) s.Box(Span.At(x, -bar * .7f, bar * .7f), Span.Full(bar), z, Faces.Front | Faces.Left | Faces.Right);
        if (rail < .5f) s.Box(Span.Full(bar), Span.At(rail, -bar * .55f, bar * .55f), Span.Of(back, back + .085f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Small();
        foreach (float y in thin) s.Box(Span.Full(bar), Span.At(y, -.013f, .013f), Span.Of(back, back + .035f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Small(false);
    }

    // Boards round an opening, standing proud of the wall, and a sill that runs on past them.
    private static void Case(Shape s, float wide, float proud, Skin skin, Dye dye, float ear = .06f, float reach = .09f)
    {
        s.Use(skin, dye);
        s.Box(Span.At(-.5f, -wide, .012f), Span.Full(), Span.Of(-.03f, proud), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Span.At(.5f, -.012f, wide), Span.Full(), Span.Of(-.03f, proud), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Span.Full(-wide - ear), Span.At(.5f, -.012f, wide), Span.Of(-.03f, proud + .015f), Faces.All & ~Faces.Back);
        s.Box(Span.Full(-wide - ear), Span.At(-.5f, -.075f, .01f), Span.Of(-.17f, reach), Faces.All & ~Faces.Back);
    }

    private static Shape Pair()
    {
        var s = new Shape(1, 1.6f);
        Sashes(s, .06f, [0], .23f, [-.27f, -.02f]);
        Case(s, .075f, .03f, Skin.Timber, Dye.Second);
        return s;
    }

    // The same leaves in white plaster under a low arch with a keystone.
    private static Shape Framed()
    {
        var s = new Shape(1, 1.5f);
        Sashes(s, .06f, [0], .2f, [-.28f, -.04f]);
        Head(s, 8, .39f, Skin.Given, Dye.First, (.11f, .05f, Skin.Plaster, Dye.White));
        s.Use(Skin.Plaster, Dye.White);
        foreach (int e in new[] { -1, 1 })
        {
            Span X(float a, float b) => e < 0 ? Span.At(-.5f, -b, -a) : Span.At(.5f, a, b);
            s.Box(X(-.012f, .11f), Span.Between(-.5f, .39f), Span.Of(0, .05f), Faces.Front | Faces.Left | Faces.Right);
            s.Box(X(-.02f, .14f), Span.At(.39f, -.05f, .035f), Span.Of(0, .075f), Faces.All & ~Faces.Back);
        }
        s.Box(Span.At(0, -.06f, .06f), Span.At(.5f, -.02f, .16f), Span.Of(0, .085f), Faces.All & ~Faces.Back);
        s.Box(Span.Full(-.16f), Span.At(-.5f, -.1f, .012f), Span.Of(-.17f, .1f), Faces.All & ~Faces.Back);
        return s;
    }

    // A window as wide as it is high, five bars spread like a fan in its round head.
    private static Shape Fan()
    {
        var s = new Shape(2.3f, 2.1f);
        const float foot = -.05f;
        s.Use(Skin.Glass, Dye.First).Box(Whole, Whole, Span.Of(-.18f, -.17f), Faces.Front);
        s.Use(Skin.Timber, Dye.Second);
        var z = Span.Of(-.17f, -.09f);
        foreach (float x in new[] { -.5f, -.25f, 0, .25f, .5f })
            s.Box(Span.At(x, x < -.4f ? 0 : -.035f, x > .4f ? 0 : .035f), Span.Between(-.5f, foot), z, Faces.Front | Faces.Left | Faces.Right);
        s.Box(Whole, Span.At(foot, -.045f, .045f), Span.Of(-.17f, -.07f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Box(Whole, Span.At(-.5f, 0, .08f), z, Faces.Front | Faces.Top);
        Point Ray(float share, int i) { var p = Curve(i, 6, foot, -.13f); return new(new(p.Anchor.X * share, foot + (p.Anchor.Y - foot) * share, 0), new(0, 0, -.13f)); }
        for (int i = 1; i < 6; i++) s.Rod(Ray(0, i), Ray(1, i), .045f, .06f);
        for (int i = 0; i < 6; i++) s.Rod(Ray(.42f, i), Ray(.42f, i + 1), .045f, .06f);
        s.Small();
        foreach (float y in new[] { -.36f, -.21f }) s.Box(Whole, Span.At(y, -.013f, .013f), Span.Of(-.17f, -.13f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Small(false);
        Head(s, 14, foot, Skin.Given, Dye.First, (.13f, .05f, Skin.Plaster, Dye.White));
        s.Use(Skin.Plaster, Dye.White);
        foreach (int e in new[] { -1, 1 })
            s.Box(e < 0 ? Span.At(-.5f, -.13f, .012f) : Span.At(.5f, -.012f, .13f), Span.Between(-.5f, foot), Span.Of(0, .05f), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Span.Full(-.2f), Span.At(-.5f, -.1f, .012f), Span.Of(-.17f, .12f), Faces.All & ~Faces.Back);
        return s;
    }

    // A Newar window of carved timber: two round-headed lights between turned posts, its sill and lintel running on into the wall.
    private static Shape Twin()
    {
        var s = new Shape(1.5f, 1.5f);
        s.Use(Skin.Glass, Dye.First).Box(Whole, Whole, Span.Of(-.19f, -.18f), Faces.Front);
        foreach (int e in new[] { -1, 1 })
        {
            float a = e < 0 ? -.5f : 0, b = a + .5f;
            Head(s, 8, .16f, Skin.Carved, Dye.Second, (.05f, .025f, Skin.Timber, Dye.Second), .1f, a, b, -.05f);
            // A pierced breast in the lower third of each light.
            s.Use(Skin.Lattice, Dye.Second).Box(Span.Between(a, b, .05f), Span.At(-.5f, .06f, .44f), Span.Of(-.13f, -.12f), Faces.Front);
            s.Use(Skin.Timber, Dye.Second).Box(Span.Between(a, b), Span.At(-.5f, .42f, .48f), Span.Of(-.14f, -.06f), Faces.Front | Faces.Top | Faces.Bottom);
        }
        foreach (float x in new[] { -.5f, 0, .5f })
        {
            s.Use(Skin.Timber, Dye.Second, .95f).Turn(new(x, 0, 0), new(0, 0, -.02f), 8, false, (.075f, -.5f, 0), (.075f, -.5f, .12f), (.045f, -.5f, .16f),
                (.055f, -.2f, 0), (.04f, .05f, 0), (.07f, .16f, -.06f), (.05f, .16f, -.01f), (.08f, .16f, .06f));
            s.Use(Skin.Carved, Dye.Second).Box(Span.At(x, -.085f, .085f), Span.Between(.16f, .5f, .05f), Span.Of(-.06f, .04f), Faces.Front | Faces.Left | Faces.Right);
        }
        s.Use(Skin.Timber, Dye.Second, .9f);
        s.Box(Span.Full(-.1f), Span.At(.5f, -.05f, .09f), Span.Of(-.05f, .07f), Faces.All & ~Faces.Back);
        s.Box(Span.Full(-.1f), Span.At(-.5f, -.09f, .05f), Span.Of(-.19f, .07f), Faces.All & ~Faces.Back);
        s.Use(Skin.Carved, Dye.Second);
        s.Box(Span.Full(-.3f), Span.At(.5f, .09f, .2f), Span.Of(-.05f, .13f), Faces.All & ~Faces.Back);
        s.Box(Span.Full(-.24f), Span.At(-.5f, -.2f, -.09f), Span.Of(-.05f, .13f), Faces.All & ~Faces.Back);
        s.Use(Skin.Timber, Dye.Second, .8f).Box(Span.Full(-.35f), Span.At(.5f, .2f, .245f), Span.Of(-.05f, .17f), Faces.All & ~Faces.Back);
        return s;
    }

    // One tall light with a round head.
    private static Shape Arched()
    {
        var s = new Shape(.74f, 1.75f);
        Sashes(s, .05f, [0], .28f, [-.25f, .02f]);
        Head(s, 10, .28f, Skin.Given, Dye.First, (.06f, .03f, Skin.Timber, Dye.Second));
        s.Use(Skin.Timber, Dye.Second);
        foreach (int e in new[] { -1, 1 })
            s.Box(e < 0 ? Span.At(-.5f, -.06f, .012f) : Span.At(.5f, -.012f, .06f), Span.Between(-.5f, .28f), Span.Of(0, .03f), Faces.Front | Faces.Left | Faces.Right);
        s.Use(Skin.Plaster, Dye.White, .95f).Box(Span.Full(-.1f), Span.At(-.5f, -.08f, .012f), Span.Of(-.17f, .08f), Faces.All & ~Faces.Back);
        return s;
    }

    // One light of a timber gallery that stands out from the wall: a carved breast, a round head, a post on each side.
    private static Shape Bay()
    {
        var s = new Shape(.86f, 1.75f);
        s.Use(Skin.Glass, Dye.First).Box(Whole, Span.Between(-.26f, .5f), Span.Of(-.1f, -.09f), Faces.Front);
        Head(s, 8, .22f, Skin.Timber, Dye.Second, (.04f, .015f, Skin.Carved, Dye.Second), .09f, -.44f, .44f, -.02f);
        s.Use(Skin.Timber, Dye.Second);
        foreach (int e in new[] { -1, 1 })
            s.Box(e < 0 ? new(-.5f, 0, -.44f, .012f) : new(.44f, -.012f, .5f, 0), Whole, Span.Of(-.09f, .015f), Faces.Front | (e < 0 ? Faces.Right : Faces.Left));
        s.Box(Whole, Span.At(-.26f, -.035f, .035f), Span.Of(-.09f, .05f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Box(Whole, Span.At(-.5f, 0, .07f), Span.Of(-.05f, .035f), Faces.Front | Faces.Top);
        s.Use(Skin.Carved, Dye.Second).Box(new(-.44f, 0, .44f, 0), new(-.5f, .07f, -.26f, -.035f), Span.Of(-.05f, -.02f), Faces.Front);
        s.Use(Skin.Timber, Dye.Second);
        s.Box(Span.At(0, -.02f, .02f), Span.Between(-.26f, .5f), Span.Of(-.09f, -.05f), Faces.Front | Faces.Left | Faces.Right);
        s.Small();
        foreach (float y in new[] { -.05f, .15f }) s.Box(new(-.44f, 0, .44f, 0), Span.At(y, -.011f, .011f), Span.Of(-.09f, -.06f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Small(false);
        return s;
    }

    // One pane of a window that runs from post to post.
    private static Shape Pane()
    {
        var s = new Shape(.66f, 1.4f);
        s.Use(Skin.Glass, Dye.First).Box(Whole, Whole, Span.Of(-.13f, -.12f), Faces.Front);
        s.Use(Skin.Timber, Dye.Second);
        var z = Span.Of(-.12f, -.035f);
        s.Box(Span.At(-.5f, 0, .035f), Whole, z, Faces.Front | Faces.Right);
        s.Box(Span.At(.5f, -.035f, 0), Whole, z, Faces.Front | Faces.Left);
        foreach (var y in new[] { Span.At(-.5f, 0, .08f), Span.At(.24f, -.028f, .028f), Span.At(.5f, -.06f, 0) })
            s.Box(Span.Full(.035f), y, z, Faces.Front | Faces.Top | Faces.Bottom);
        s.Small().Box(Span.Full(.035f), Span.At(-.13f, -.012f, .012f), Span.Of(-.12f, -.07f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Small(false);
        return s;
    }

    // A strip of tiled roof over a front: tiles above, boards and rafters below, clay ends along the eave.
    // y runs from the eave up to the ridge, z from the ridge out to the eave.
    private static Shape Pent()
    {
        var s = new Shape(1.35f, .8f, 2.3f);
        Point P(float x, float y, float z, float up = 0, float aside = 0, float ahead = 0) => new(new(x, y, z), new(aside, up, ahead));
        s.Use(Skin.Roof, Dye.First).Quad(P(-.5f, 0, 1), P(.5f, 0, 1), P(.5f, 1, 0), P(-.5f, 1, 0));
        s.Use(Skin.Ceramic, Dye.First, .8f);
        s.Quad(P(-.5f, 0, 1, -.05f), P(.5f, 0, 1, -.05f), P(.5f, 0, 1), P(-.5f, 0, 1));
        s.Use(Skin.Timber, Dye.Second, .62f).Quad(P(-.5f, 1, 0, -.11f), P(.5f, 1, 0, -.11f), P(.5f, 0, 1, -.11f, 0, -.03f), P(-.5f, 0, 1, -.11f, 0, -.03f));
        s.Use(Skin.Timber, Dye.Second);
        s.Quad(P(-.5f, 0, 1, -.17f, 0, -.03f), P(.5f, 0, 1, -.17f, 0, -.03f), P(.5f, 0, 1, -.04f, 0, -.03f), P(-.5f, 0, 1, -.04f, 0, -.03f));
        s.Small();
        // Rafters with their ends cut square.
        foreach (float x in new[] { -1 / 3f, 0, 1 / 3f }) s.Rod(P(x, .8f, .2f, -.15f), P(x, 0, 1, -.15f, 0, -.07f), .06f, .09f, true);
        // Round ends of the under-tiles.
        s.Use(Skin.Ceramic, Dye.First, .9f);
        for (int i = 0; i < 9; i++) s.Box(Span.At((i + .5f) / 9 - .5f, -.032f, .032f), Span.At(0, -.085f, -.05f), new(1, -.02f, 1, .012f), Faces.Open | Faces.Bottom);
        s.Small(false);
        return s;
    }

    // Two of those strips meeting over a corner, a roll along the hip. The ridges come from the left and from behind.
    private static Shape PentCorner()
    {
        var s = new Shape(2.3f, .8f, 2.3f);
        Point P(float x, float y, float z, float up = 0, float inwards = 0) => new(new(x, y, z), new(-inwards, up, -inwards));
        Point ridge = P(0, 1, 0), front = P(0, 0, 1), corner = P(1, 0, 1), side = P(1, 0, 0);
        s.Use(Skin.Roof, Dye.First);
        s.Triangle(front, corner, ridge);
        s.Triangle(corner, side, ridge);
        s.Use(Skin.Timber, Dye.Second, .62f);
        s.Triangle(P(1, 0, 1, -.11f, .03f), new(new(0, 0, 1), new(0, -.11f, -.03f)), P(0, 1, 0, -.11f));
        s.Triangle(new(new(1, 0, 0), new(-.03f, -.11f, 0)), P(1, 0, 1, -.11f, .03f), P(0, 1, 0, -.11f));
        s.Use(Skin.Ceramic, Dye.First, .8f);
        s.Quad(P(0, 0, 1, -.05f), P(1, 0, 1, -.05f), P(1, 0, 1), P(0, 0, 1));
        s.Quad(P(1, 0, 1, -.05f), P(1, 0, 0, -.05f), P(1, 0, 0), P(1, 0, 1));
        s.Use(Skin.Timber, Dye.Second);
        s.Quad(new(new(0, 0, 1), new(0, -.17f, -.03f)), P(1, 0, 1, -.17f, .03f), P(1, 0, 1, -.04f, .03f), new(new(0, 0, 1), new(0, -.04f, -.03f)));
        s.Quad(P(1, 0, 1, -.17f, .03f), new(new(1, 0, 0), new(-.03f, -.17f, 0)), new(new(1, 0, 0), new(-.03f, -.04f, 0)), P(1, 0, 1, -.04f, .03f));
        s.Use(Skin.Ceramic, Dye.First).Rod(P(0, 1, 0, .03f), P(1, 0, 1, .03f, .02f), .15f, .11f, true);
        s.Use(Skin.Timber, Dye.Second).Rod(P(0, 1, 0, -.17f), P(1, 0, 1, -.17f, .09f), .09f, .11f, true);
        return s;
    }

    // The three-cornered end of a sloping roof: upright at the back, running out to nothing at the front. Seen from both sides.
    private static Shape Cheek()
    {
        var s = new Shape(.2f, .8f, 2);
        Point P(float x, float y, float z) => new(new(x, y, z), Vector3.Zero);
        s.Use(Skin.Given, Dye.First);
        s.Triangle(P(.5f, 0, 1), P(.5f, 0, 0), P(.5f, 1, 0));
        s.Triangle(P(-.5f, 0, 0), P(-.5f, 0, 1), P(-.5f, 1, 0));
        s.Quad(P(.5f, 0, 0), P(-.5f, 0, 0), P(-.5f, 1, 0), P(.5f, 1, 0));
        return s;
    }

    // A window with a small gabled roof of its own standing on the tiles. Its foot is at the middle of its front.
    private static Shape Dormer()
    {
        var s = new Shape(1.4f, 1.3f, 2.2f);
        s.Use(Skin.Timber, Dye.Second).Box(Whole, Span.Between(0, .72f), Span.Between(-1, 0), Faces.Left | Faces.Right);
        s.Use(Skin.Glass, Dye.First).Box(Span.Full(.08f), Span.Between(0, .72f, .06f), Span.Of(-.05f, -.04f), Faces.Front);
        s.Use(Skin.Timber, Dye.Second);
        var z = Span.Of(-.05f, .03f);
        foreach (float x in new[] { -.5f, 0, .5f })
            s.Box(Span.At(x, x < 0 ? 0 : x > 0 ? -.09f : -.045f, x < 0 ? .09f : x > 0 ? 0 : .045f), Span.Between(0, .72f), z, Faces.Front | Faces.Left | Faces.Right);
        foreach (var y in new[] { Span.At(0, 0, .09f), Span.At(.72f, -.09f, 0) }) s.Box(Span.Full(.09f), y, z, Faces.Front | Faces.Top | Faces.Bottom);
        s.Small().Box(Span.Full(.09f), Span.At(.46f, -.014f, .014f), Span.Of(-.04f, 0), Faces.Front | Faces.Top | Faces.Bottom);
        s.Small(false);
        Point P(float x, float y, float d, float aside = 0, float up = 0, float ahead = 0) => new(new(x, y, d), new(aside, up, ahead));
        s.Use(Skin.Timber, Dye.Second, .9f).Triangle(P(-.5f, .72f, 0), P(.5f, .72f, 0), P(0, 1, 0, 0, -.05f));
        foreach (int e in new[] { -1, 1 })
        {
            Point eave = P(e * .5f, .72f, 0, e * .16f, -.06f, .2f), far = P(e * .5f, .72f, -1, e * .16f, -.06f), top = P(0, 1, 0, 0, .02f, .2f), end = P(0, 1, -1, 0, .02f);
            Point Under(Point p) => p with { Offset = p.Offset + new Vector3(0, -.08f, 0) };
            s.Use(Skin.Roof, Dye.First);
            if (e > 0) s.Quad(eave, far, end, top); else s.Quad(far, eave, top, end);
            s.Use(Skin.Timber, Dye.Second, .7f);
            if (e > 0) s.Quad(Under(far), Under(eave), Under(top), Under(end)); else s.Quad(Under(eave), Under(far), Under(end), Under(top));
            s.Use(Skin.Timber, Dye.Second);
            if (e > 0) { s.Quad(Under(eave), eave, top, Under(top)); s.Quad(Under(eave), Under(far), far, eave); }
            else { s.Quad(eave, Under(eave), Under(top), top); s.Quad(Under(far), Under(eave), eave, far); }
        }
        s.Use(Skin.Ceramic, Dye.First).Rod(P(0, 1, 0, 0, .04f, .22f), P(0, 1, -1, 0, .04f), .13f, .1f, true);
        return s;
    }

    // A café's parasol, its eight cloths in two colours, stretched tight.
    private static Shape Umbrella()
    {
        var s = new Shape(2.6f, 2.5f, 2.6f);
        const int n = 8;
        Point Rim(int i, float up, float r = .5f, float y = .82f) { float a = Tau * (i + .5f) / n; return new(new(r * Sin(a), y, r * Cos(a)), new(0, up, 0)); }
        var top = new Point(new(0, 1, 0), Vector3.Zero);
        for (int i = 0; i < n; i++)
        {
            s.Use(Skin.Cloth, i % 2 == 0 ? Dye.First : Dye.Second);
            s.Triangle(Rim(i, 0), Rim(i + 1, 0), top, 0);
            s.Quad(Rim(i, -.17f), Rim(i + 1, -.17f), Rim(i + 1, 0), Rim(i, 0), true);
            s.Use(Skin.Cloth, i % 2 == 0 ? Dye.First : Dye.Second, .6f).Triangle(Rim(i + 1, -.01f), Rim(i, -.01f), top with { Offset = new(0, -.02f, 0) }, 0);
        }
        s.Use(Skin.Enamel, Dye.Steel).Rod(new(Vector3.Zero, Vector3.Zero), new(new(0, 1, 0), new(0, .06f, 0)), .05f);
        s.Small();
        for (int i = 0; i < n; i += 2) s.Rod(new(new(0, .74f, 0), Vector3.Zero), Rim(i, -.03f, .3f, .9f), .018f);
        s.Small(false);
        s.Use(Skin.Concrete, Dye.Cement).Box(Span.Of(-.25f, .25f), Span.Of(0, .09f), Span.Of(-.25f, .25f), Faces.All & ~Faces.Bottom);
        return s;
    }

    // Cloth with flowers woven in the second colour: 27 in house.gdshader. The garden trees have 25 and 26.
    private const Skin Brocade = (Skin)27;

    // A metre of brocade hung in pleats along the top of a wall or a shop front. y is its drop.
    private static Shape Valance()
    {
        var s = new Shape(1, .35f);
        // Gathered under the band, falling open towards the foot, no pleat quite like the next.
        Point Hung(float x, float y) =>
            new(new(x - .5f, y - 1, 0), new(0, 0, .046f + (.026f - .018f * y) * Sin(x * Tau * 4 + .5f * Sin(x * Tau)) + .006f * (1 - y) * Sin(x * Tau * 9 + 1)));
        s.Use(Brocade, Dye.First);
        (s.Close, s.Far) = (true, false);
        s.Drape(32, 2, Hung);
        (s.Close, s.Far) = (false, true);
        s.Drape(12, 1, Hung);
        (s.Close, s.Far) = (true, true);
        s.Use(Brocade, Dye.Second).Box(Whole, Span.At(0, -.05f, 0), Span.Of(.02f, .075f), Faces.All & ~Faces.Back);
        return s;
    }

    // A garland of plaster between two knots.
    private static Shape Swag()
    {
        var s = new Shape(1, .24f);
        const int n = 8;
        Point P(int i) { float t = (float)i / n * 2 - 1; return new(new(t * .42f, (t * t - 1) * .8f, 0), new(0, 0, .035f)); }
        s.Use(Skin.Plaster, Dye.First);
        for (int i = 0; i < n; i++) { float swell = .045f + .035f * Sin(PI * (i + .5f) / n); s.Rod(P(i), P(i + 1), swell * 1.3f, swell); }
        foreach (int e in new[] { -1, 1 })
        {
            s.Box(Span.At(e * .42f, -.045f, .045f), Span.Of(-.05f, .045f), Span.Of(0, .075f), Faces.All & ~Faces.Back);
            s.Rod(new(new(e * .42f, 0, 0), new(0, -.04f, .03f)), new(new(e * .47f, -1, 0), new(0, 0, .025f)), .055f, .045f, true);
        }
        return s;
    }

    // A painted half-round over a window, a rim of plaster about it.
    private static Shape Lunette()
    {
        var s = new Shape(.95f, .4f);
        const int n = 12;
        var foot = new Point(Vector3.Zero, new(0, 0, .012f));
        for (int i = 0; i < n; i++)
        {
            Point At(int k, float z, float grow) => Curve(k, n, 0, z, grow, crown: 1);
            s.Use(Skin.Given, Dye.Second).Triangle(foot, At(i + 1, .012f, 0), At(i, .012f, 0));
            s.Use(Skin.Plaster, Dye.First).Quad(At(i, .055f, -.02f), At(i + 1, .055f, -.02f), At(i + 1, .055f, .07f), At(i, .055f, .07f), false, Vector3.Back);
            s.Quad(At(i, .055f, .07f), At(i + 1, .055f, .07f), At(i + 1, 0, .07f), At(i, 0, .07f));
            s.Quad(At(i, .012f, -.02f), At(i + 1, .012f, -.02f), At(i + 1, .055f, -.02f), At(i, .055f, -.02f));
        }
        s.Box(Span.Full(-.12f), Span.Of(-.07f, 0), Span.Of(0, .075f), Faces.All & ~Faces.Back);
        return s;
    }

    // A carved post before a shop, with the bracket that carries the beam.
    private static Shape Post()
    {
        var s = new Shape(.15f, 2.5f, .15f);
        s.Use(Skin.Timber, Dye.First);
        s.Box(Span.Full(-.02f), Span.At(0, 0, .3f), Span.Full(-.02f), Faces.Open);
        s.Turn(Vector3.Zero, Vector3.Zero, 8, true, (.5f, 0, .3f), (.42f, 0, .36f), (.5f, 0, .42f), (.46f, .5f, 0), (.52f, .5f, .05f), (.44f, .5f, .1f), (.4f, 1, -.5f), (.56f, 1, -.44f), (.42f, 1, -.38f));
        s.Use(Skin.Carved, Dye.First).Box(Whole, Span.At(1, -.38f, -.14f), Whole, Faces.Open);
        s.Box(Span.Full(-.24f), Span.At(1, -.14f, 0), Whole);
        return s;
    }

    // Corrugated sheet on two arms over a shop. y is its fall, z its reach.
    private static Shape Lean()
    {
        var s = new Shape(2.6f, .3f, 1.2f);
        Point P(float x, float y, float z, float up = 0) => new(new(x, y, z), new(0, up, 0));
        s.Use(Skin.Sheet, Dye.First).Quad(P(-.5f, 0, 1), P(.5f, 0, 1), P(.5f, 1, 0), P(-.5f, 1, 0));
        s.Use(Skin.Sheet, Dye.First, .5f).Quad(P(-.5f, 1, 0, -.012f), P(.5f, 1, 0, -.012f), P(.5f, 0, 1, -.012f), P(-.5f, 0, 1, -.012f));
        s.Use(Skin.Enamel, Dye.Iron);
        foreach (float x in new[] { -.46f, 0, .46f })
        {
            s.Rod(P(x, 1, 0, -.035f), P(x, 0, .97f, -.035f), .035f);
            if (x != 0) s.Rod(P(x, 1, 0, -.42f), P(x, 0, .94f, -.05f), .03f);
        }
        s.Rod(P(-.5f, 0, .97f, -.04f), P(.5f, 0, .97f, -.04f), .035f);
        return s;
    }

    // Prayer flags on a sagging line over a roof: x runs from end to end, y is the sag.
    private static Shape Pennants()
    {
        var s = new Shape(5, .5f);
        Point P(float t, float down, float z) => new(new(t - .5f, -4 * t * (1 - t), 0), new(0, -down, z));
        const int n = 15;
        s.Use(Skin.Enamel, Dye.White);
        for (int i = 0; i < 6; i++) s.Rod(P(i / 6f, 0, 0), P((i + 1) / 6f, 0, 0), .012f);
        Dye[] five = [Dye.Blue, Dye.White, Dye.Red, Dye.Green, Dye.Brass];
        for (int i = 0; i < n; i++)
        {
            float a = (i + .12f) / n, b = (i + .88f) / n, blown = .05f + .04f * Sin(i * 2.3f);
            s.Use(Skin.Cloth, five[i % 5]).Quad(P(a, .27f, blown), P(b, .27f, blown * .6f), P(b, .01f, 0), P(a, .01f, 0), true);
        }
        return s;
    }

    // The round head of a gateway: the wall over it, half the wall's thickness, and a band of bricks on edge.
    private static Shape Vault()
    {
        var s = new Shape(1.5f, .75f);
        Head(s, 16, -.5f, Skin.Given, Dye.First, (.13f, .03f, Skin.Weathered, Dye.Second), .22f);
        return s;
    }

    // A lamp under an enamel shade, on an iron arm from the wall.
    private static Shape Lantern()
    {
        var s = new Shape();
        s.Use(Skin.Enamel, Dye.Iron);
        s.Box(Span.Of(-.05f, .05f), Span.Of(-.09f, .09f), Span.Of(0, .02f), Faces.All & ~Faces.Back);
        s.Rod(Point.Metres(0, 0, 0), Point.Metres(0, .16f, .16f), .022f);
        s.Rod(Point.Metres(0, .16f, .16f), Point.Metres(0, .13f, .36f), .022f);
        s.Use(Skin.Enamel, Dye.First).Turn(Vector3.Zero, new(0, 0, .36f), 12, false, (.15f, 0, .02f), (.145f, 0, .035f), (.05f, 0, .1f), (.035f, 0, .15f), (0, 0, .155f));
        s.Use(Skin.Enamel, Dye.White, .6f).Turn(Vector3.Zero, new(0, 0, .36f), 12, false, (.05f, 0, .095f), (.145f, 0, .03f), (.15f, 0, .02f));
        s.Use(Skin.Lamp, Dye.White).Turn(Vector3.Zero, new(0, 0, .36f), 8, false, (0, 0, -.045f), (.03f, 0, -.03f), (.04f, 0, 0), (.025f, 0, .04f), (.02f, 0, .08f));
        return s;
    }
}

using Godot;
using static Everest.Kathmandu.Houses.Shape;

namespace Everest.Kathmandu.Houses;

internal static partial class Fittings
{
    // A broad three-light window set into the brick, distinct from the leaning oriel.
    // A wider central opening, a pierced breast and a carved transom share one heavy frame.
    private static Shape CarvedRow()
    {
        var s = new Shape(3.8f, 1.42f);
        s.Use(Skin.Lattice, Dye.Second).Box(Whole, Whole, Span.Of(-.09f, -.06f), Faces.Front);
        s.Use(Skin.Room, Dye.Dark).Box(Span.Between(-.19f, .19f), Span.Between(-.19f, .31f),
            Span.Of(-.04f, -.02f), Faces.Front);
        s.Use(Skin.Carved, Dye.Second);
        s.Moulding(Span.Full(-.24f), -.5f, (0, -.24f), (.12f, -.24f), (.23f, -.15f),
            (.23f, -.08f), (.35f, -.05f), (.38f, .025f), (0, .06f));
        s.Moulding(Span.Full(-.32f), .5f, (0, -.05f), (.24f, -.04f), (.24f, .04f),
            (.31f, .08f), (.31f, .15f), (.42f, .18f), (.42f, .24f), (0, .25f));
        foreach (float y in new[] { -.19f, .31f })
            s.Box(Whole, Span.At(y, -.045f, .045f), Span.Of(-.08f, .12f), Faces.Open | Faces.Bottom);
        foreach (float x in new[] { -.5f, -.19f, .19f, .5f })
        {
            s.Use(Skin.Timber, Dye.Second).Box(Span.At(x, -.069f, .069f), Whole, Span.Of(-.1f, .18f), Faces.Open);
            s.Use(Skin.Carved, Dye.Second).Box(Span.At(x, -.13f, .13f), Span.At(.5f, -.19f, 0),
                Span.Of(-.05f, .25f), Faces.Open | Faces.Bottom);
            s.Small();
            foreach (float y in new[] { -.33f, .22f })
                s.Box(Span.At(x, -.094f, .094f), Span.At(y, -.038f, .038f), Span.Of(.02f, .23f), Faces.Open | Faces.Bottom);
            s.Small(false);
        }
        // Real crossing battens over the breast, retained as a lattice surface at street distance.
        s.Use(Skin.Timber, Dye.Second).Small();
        for (int i = 0; i < 16; i++)
        {
            float x = (i + .5f) / 16 - .5f;
            foreach (int e in new[] { -1, 1 })
            {
                Point End(float t) => new(new(x + t * e / 32, -.345f + .135f * t, 0), new(0, 0, .05f + e * .016f));
                s.Rod(End(-1), End(1), .033f, .026f);
            }
        }
        return s;
    }

    // A glazed landing behind a fixed sal screen. The slanted blades
    // leave daylight between them when viewed from below. The two stiles carry their ends.
    private static Shape StairLight()
    {
        var s = new Shape(1.3f, 2.32f);
        Frame(s, -.18f, .055f, -.19f, -.12f, Dye.Iron, [0], [0]);
        foreach (float x in new[] { -.5f, .5f })
            s.Use(Skin.Timber, Dye.Wood).Box(Span.At(x, -.05f, .05f), Whole, Span.Of(-.07f, .22f), Faces.Open | Faces.Bottom);
        s.Use(Skin.Timber, Dye.Wood);
        for (int i = 0; i < 14; i++)
        {
            float y = (i + .5f) / 14 - .5f;
            Point P(float x, float t, float h = 0) => new(new(x, y, 0), new(0, -.054f * t + h, .09f + .103f * t));
            s.Quad(P(-.5f, 1), P(.5f, 1), P(.5f, -1), P(-.5f, -1));
            s.Quad(P(-.5f, -1, -.026f), P(.5f, -1, -.026f), P(.5f, 1, -.026f), P(-.5f, 1, -.026f));
            s.Small().Quad(P(-.5f, 1, -.026f), P(.5f, 1, -.026f), P(.5f, 1), P(-.5f, 1));
            s.Small(false);
        }
        Sill(s, .26f);
        return s;
    }

    // Painted masonry reveal, deep drip sill and narrow bars between the fanlight panes.
    private static Shape WhiteCase()
    {
        var s = new Shape(1.25f, 1.7f);
        Sashes(s, .065f, [0], .21f, [-.27f, -.025f]);
        Case(s, .095f, .07f, Skin.Plaster, Dye.White, .04f, .18f);
        s.Use(Skin.Plaster, Dye.White).Box(Span.Full(-.16f), Span.At(.5f, .095f, .155f),
            Span.Of(-.02f, .15f), Faces.Open | Faces.Bottom);
        s.Use(Skin.Enamel, Dye.Second).Small();
        foreach (float x in new[] { -.25f, .25f })
            s.Box(Span.At(x, -.014f, .014f), Span.Between(.21f, .5f, .03f), Span.Of(-.14f, -.05f), Faces.Open);
        return s;
    }

    // Aluminium composite cladding returns around the two inner cheeks of the balcony.
    // The backing reads in the joints and survives the switch to the distant model.
    private static Shape CladPier()
    {
        var s = new Shape(.38f, 2.8f, .9f);
        s.Use(Skin.Enamel, Dye.First).Box(Span.Full(.014f), Whole, Span.Between(-.5f, .45f));
        s.Small();
        for (int i = 0; i < 3; i++)
        {
            var panel = Span.Between(i / 3f - .5f, (i + 1) / 3f - .5f, .011f);
            s.Use(Skin.Enamel, Dye.First, i == 1 ? .92f : 1).Box(Whole, panel, Whole, Faces.All & ~Faces.Back);
        }
        return s;
    }
}

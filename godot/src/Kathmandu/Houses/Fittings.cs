using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;
using static Everest.Kathmandu.Houses.Shape;

namespace Everest.Kathmandu.Houses;

internal enum Part
{
    Block, Shell, Gable, Hip,
    // Openings, centred on the hole, their depth in metres behind (-z) and in front of the wall.
    Slider, Casement, Leaves, Grille, Arch, French, Shuttered, Lattice, Vent, BalconyDoor, GlassWall,
    HouseDoor, SteelGate, Roller, Shopfront,
    // Ledges and mouldings, their back edge on the wall.
    Hood, Chajja, Skirt, Awning, Cornice, Dentils, Belt, Bracket,
    // A metre of rail, from its foot.
    Bars, Balusters, Panels, Pipes, Jali, GlassRail, RoundSlab, RoundRail,
    Column, Pilaster, Strut, BayWindow, GalleryBay,
    // On roofs and walls.
    Tank, Stand, Heater, Starters, Aircon, Washing, Pots, Vine, Bush, Canopy, Dish, Aerial, Downpipe, Meters, Tulsi,
    Cable, Coil, Transformer,
    // Behind the shutters.
    Shelves, Garments, Counter, Sacks, Crates, Stair, Bulb, Globe, Spikes,
    // What a trade hangs over its door or stands beside it.
    Sign, Blade, Tyres, Cylinders, Pipework, Tree
}

/// <summary>The city's building parts, modelled once each and placed thousands of times.
/// Forms follow the street photographs listed in docs/kathmandu-houses.md.</summary>
internal static partial class Fittings
{
    private static readonly Span Whole = Span.Full();

    internal static Shape Make(Part part) => part switch
    {
        Part.Block => new Shape().Use(Skin.Given, Dye.First).Box(Whole, Whole, Whole),
        Part.Shell => new Shape().Use(Skin.Shell, Dye.First).Box(Whole, Whole, Whole, Faces.All & ~Faces.Bottom),
        Part.Gable => Gable(),
        Part.Hip => Hip(),
        Part.Slider => Slider(),
        Part.Casement => Casement(),
        Part.Leaves => OpenLeaves(),
        Part.Grille => Grille(),
        Part.Arch => Arch(),
        Part.French => French(),
        Part.Shuttered => Shuttered(),
        Part.Lattice => LatticeWindow(),
        Part.Vent => Vent(),
        Part.BalconyDoor => BalconyDoor(),
        Part.GlassWall => GlassWall(),
        Part.HouseDoor => HouseDoor(),
        Part.SteelGate => SteelGate(),
        Part.Roller => Roller(),
        Part.Shopfront => Shopfront(),
        Part.Hood => Hood(),
        Part.Chajja => Chajja(),
        Part.Skirt => Skirt(),
        Part.Awning => Awning(),
        Part.Cornice => Cornice(),
        Part.Dentils => Dentils(),
        Part.Belt => Belt(),
        Part.Bracket => Bracket(),
        Part.Bars => Bars(),
        Part.Balusters => Balusters(),
        Part.Panels => Panels(),
        Part.Pipes => Pipes(),
        Part.Jali => Jali(),
        Part.GlassRail => GlassRail(),
        Part.RoundSlab => RoundSlab(),
        Part.RoundRail => RoundRail(),
        Part.Column => Column(),
        Part.Pilaster => Pilaster(),
        Part.Strut => Strut(),
        Part.BayWindow => BayWindow(),
        Part.GalleryBay => GalleryBay(),
        Part.Tank => Tank(),
        Part.Stand => Stand(),
        Part.Heater => Heater(),
        Part.Starters => Starters(),
        Part.Aircon => Aircon(),
        Part.Washing => Washing(),
        Part.Pots => Pots(),
        Part.Vine => Vine(),
        Part.Bush => Bush(),
        Part.Canopy => Canopy(),
        Part.Dish => Dish(),
        Part.Aerial => Aerial(),
        Part.Downpipe => Downpipe(),
        Part.Meters => Meters(),
        Part.Tulsi => Tulsi(),
        Part.Cable => Cable(),
        Part.Coil => Coil(),
        Part.Transformer => Transformer(),
        Part.Shelves => Shelves(),
        Part.Garments => Garments(),
        Part.Counter => Counter(),
        Part.Sacks => Sacks(),
        Part.Crates => Crates(),
        Part.Stair => Stair(),
        Part.Bulb => Bulb(),
        Part.Globe => Globe(),
        Part.Spikes => Spikes(),
        Part.Sign => Lettered(Skin.Board, Faces.Front),
        Part.Blade => Lettered(Skin.Blade, Faces.Front | Faces.Back),
        Part.Tyres => Tyres(),
        Part.Cylinders => Cylinders(),
        Part.Pipework => Pipework(),
        Part.Tree => Tree(),
        _ => throw new ArgumentOutOfRangeException(nameof(part))
    };

    private static Point Across(float anchor, float x, float y, float z) => new(new(anchor, 0, 0), new(x, y, z));

    // Glass, its frame and the bars between the panes. The wall's edge hides the outer line of the frame.
    private static void Frame(Shape s, float glass, float bar, float back, float front, Dye dye, ReadOnlySpan<float> uprights, ReadOnlySpan<float> rails)
    {
        s.Use(Skin.Glass, Dye.First);
        s.Box(Whole, Whole, Span.Of(glass - .01f, glass), Faces.Front);
        s.Use(Skin.Enamel, dye);
        var z = Span.Of(back, front);
        s.Box(Span.At(-.5f, 0, bar), Whole, z, Faces.Front | Faces.Right);
        s.Box(Span.At(.5f, -bar, 0), Whole, z, Faces.Front | Faces.Left);
        s.Box(Whole, Span.At(.5f, -bar, 0), z, Faces.Front | Faces.Bottom);
        s.Box(Whole, Span.At(-.5f, 0, bar), z, Faces.Front | Faces.Top);
        foreach (float x in uprights) s.Box(Span.At(x, -bar * .5f, bar * .5f), Span.Full(bar), z, Faces.Front | Faces.Left | Faces.Right);
        foreach (float y in rails) s.Box(Span.Full(bar), Span.At(y, -bar * .4f, bar * .4f), z, Faces.Front | Faces.Top | Faces.Bottom);
    }

    private static void Sill(Shape s, float reach = .07f, Dye dye = Dye.Cement) =>
        s.Use(Skin.Concrete, dye).Box(Span.Full(-.07f), Span.At(-.5f, -.07f, .012f), Span.Of(-.15f, reach), Faces.All & ~Faces.Back);

    // Three aluminium sashes in two tracks, one screened with mosquito net.
    private static Shape Slider()
    {
        var s = new Shape(1.9f, 1.35f);
        Frame(s, -.15f, .045f, -.16f, -.1f, Dye.Second, [], [.2f]);
        s.Use(Skin.Enamel, Dye.Second);
        foreach (float x in new[] { -.17f, .17f })
            s.Box(Span.At(x, -.035f, .035f), Span.Between(-.5f, .2f, .03f), Span.Of(-.15f, -.09f), Faces.Front | Faces.Left | Faces.Right);
        s.Use(Skin.Room, Dye.Steel, .5f).Box(Span.Between(.17f, .5f, .03f), Span.Between(-.5f, .2f, .03f), Span.Of(-.135f, -.13f), Faces.Front);
        Sill(s);
        return s;
    }

    // Two timber or steel leaves under a fixed light, straight bars across the hole.
    private static Shape Casement()
    {
        var s = new Shape(1.3f, 1.4f);
        Frame(s, -.17f, .07f, -.19f, -.09f, Dye.Second, [0], [.22f]);
        s.Use(Skin.Enamel, Dye.Iron).Small();
        for (int i = 1; i < 9; i++)
            s.Box(Span.At(i / 9f - .5f, -.007f, .007f), Whole, Span.Of(-.055f, -.041f), Faces.Front | Faces.Left | Faces.Right);
        foreach (float y in new[] { -.2f, .05f })
            s.Box(Whole, Span.At(y, -.012f, .012f), Span.Of(-.05f, -.036f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Small(false);
        Sill(s);
        return s;
    }

    // Multi-pane timber leaves swung out over the lane.
    private static Shape OpenLeaves()
    {
        var s = new Shape(1.7f, 1.35f);
        Frame(s, -.18f, .08f, -.2f, -.06f, Dye.Second, [-.167f, .167f], [.26f]);
        void Leaf(float hinge, float way, float swing)
        {
            const float w = .5f;
            var arm = new Vector3(way * Cos(swing) * w, 0, Sin(swing) * w);
            Point P(float t, float y, float up) => new(new(hinge, y, 0), arm * t + new Vector3(0, up, -.02f));
            s.Use(Skin.Glass, Dye.First, .9f);
            s.Quad(P(.1f, -.5f, .08f), P(.9f, -.5f, .08f), P(.9f, .26f, -.08f), P(.1f, .26f, -.08f), true);
            s.Use(Skin.Enamel, Dye.Second);
            foreach (float t in new[] { .06f, .94f }) s.Rod(P(t, -.5f, .03f), P(t, .26f, -.03f), .055f, .035f);
            foreach ((float y, float up) in new[] { (-.5f, .05f), (-.25f, 0), (0f, 0f), (.26f, -.05f) })
                s.Small(up == 0).Rod(P(0, y, up), P(1, y, up), .035f, .05f);
            s.Small(false);
        }
        Leaf(-.5f, -1, 1.15f);
        Leaf(.5f, 1, .95f);
        Leaf(-.167f, 1, 1.45f);
        s.Use(Skin.Enamel, Dye.Iron).Small();
        for (int i = 1; i < 10; i++)
            s.Box(Span.At(i / 10f - .5f, -.007f, .007f), Span.Between(-.5f, .26f), Span.Of(-.05f, -.038f), Faces.Front | Faces.Left | Faces.Right);
        s.Small(false);
        Sill(s);
        return s;
    }

    // A welded basket grille standing proud of the wall, with diamonds in its middle.
    private static Shape Grille()
    {
        var s = new Shape(1.5f, 1.35f);
        Frame(s, -.17f, .06f, -.19f, -.09f, Dye.Second, [-.2f, .2f], []);
        s.Use(Skin.Enamel, Dye.White, .95f);
        const float r = .009f, z = .12f;
        foreach (float y in new[] { -.5f, -.28f, .28f, .5f })
        {
            float up = y < -.4f ? .02f : y > .4f ? -.02f : 0;
            s.Box(Span.Full(-.02f), Span.At(y, up - r, up + r), Span.Of(z - r, z + r), Faces.Open | Faces.Bottom);
            s.Small();
            foreach (int e in new[] { -1, 1 })
                s.Rod(new(new(e * .5f, y, 0), new(e * .02f, up, 0)), new(new(e * .5f, y, 0), new(e * .02f, up, z)), .016f);
            s.Small(false);
        }
        for (int i = 0; i <= 10; i++)
        {
            float x = i / 10f - .5f;
            s.Small(i % 5 != 0);
            if (i % 5 == 0) s.Box(Span.At(x, -r, r), Whole, Span.Of(z - r, z + r), Faces.Front | Faces.Left | Faces.Right);
            else foreach (var y in new[] { Span.Between(-.5f, -.28f), Span.Between(.28f, .5f) })
                s.Box(Span.At(x, -r, r), y, Span.Of(z - r, z + r), Faces.Front | Faces.Left | Faces.Right);
        }
        s.Small();
        for (int i = 0; i < 5; i++)
        {
            float x = i / 5f - .5f;
            Point P(float a, float y) => new(new(a, y, 0), new(0, 0, z));
            s.Rod(P(x, -.28f), P(x + .1f, .28f), .013f);
            s.Rod(P(x + .1f, .28f), P(x + .2f, -.28f), .013f);
            s.Rod(P(x, .28f), P(x + .1f, -.28f), .013f);
            s.Rod(P(x + .1f, -.28f), P(x + .2f, .28f), .013f);
        }
        s.Small(false);
        Sill(s);
        return s;
    }

    // The wall closes a half-round head over three lights.
    private static Shape Arch()
    {
        var s = new Shape(1.15f, 1.75f);
        Frame(s, -.17f, .06f, -.19f, -.1f, Dye.Second, [0], [.08f]);
        const int n = 10;
        const float foot = .14f;
        Point Curve(int i, float z, float grow = 0)
        {
            float a = PI * i / n;
            return new(new(-.5f * Cos(a), foot + (.5f - foot) * Sin(a), 0), new(-Cos(a) * grow, Sin(a) * grow, z));
        }
        for (int i = 0; i < n; i++)
        {
            Point a = Curve(i, 0), b = Curve(i + 1, 0);
            float ax = a.Anchor.X, bx = b.Anchor.X;
            Point A = new(new(ax, .5f, 0), Vector3.Zero), B = new(new(bx, .5f, 0), Vector3.Zero);
            s.Use(Skin.Given, Dye.First).Quad(a, b, B, A, false, Vector3.Back);
            s.Use(Skin.Given, Dye.First, .55f).Quad(Curve(i, -.2f), Curve(i + 1, -.2f), b, a);
            // A raised band follows the head.
            s.Use(Skin.Plaster, Dye.White);
            s.Quad(Curve(i, .06f, -.01f), Curve(i + 1, .06f, -.01f), Curve(i + 1, .06f, .13f), Curve(i, .06f, .13f), false, Vector3.Back);
            s.Quad(Curve(i, .06f, .13f), Curve(i + 1, .06f, .13f), Curve(i + 1, 0, .13f), Curve(i, 0, .13f));
        }
        s.Box(Span.At(0, -.09f, .09f), Span.At(.5f, -.03f, .22f), Span.Of(0, .11f));
        foreach (int e in new[] { -1, 1 })
        {
            s.Box(e < 0 ? Span.At(-.5f, -.13f, 0) : Span.At(.5f, 0, .13f), Span.Between(-.5f, foot), Span.Of(0, .06f), Faces.Front | Faces.Left | Faces.Right);
            s.Box(e < 0 ? Span.At(-.5f, -.17f, .02f) : Span.At(.5f, -.02f, .17f), Span.At(foot, -.05f, .05f), Span.Of(0, .1f));
        }
        Sill(s, .13f, Dye.White);
        return s;
    }

    // Rana casements: tall pairs with solid lower panels under a moulded hood.
    private static Shape French()
    {
        var s = new Shape(1.05f, 2.05f);
        Frame(s, -.16f, .06f, -.18f, -.08f, Dye.Second, [0], [-.18f, .3f]);
        s.Use(Skin.Enamel, Dye.Second);
        foreach (int e in new[] { -1, 1 })
        {
            s.Box(e < 0 ? Span.Between(-.5f, 0, .06f) : Span.Between(0, .5f, .06f), Span.Between(-.5f, -.18f, .05f), Span.Of(-.16f, -.12f), Faces.Front);
            s.Box(e < 0 ? Span.Between(-.5f, 0, .13f) : Span.Between(0, .5f, .13f), Span.Between(-.5f, -.18f, .12f), Span.Of(-.12f, -.1f), Faces.Open);
        }
        s.Use(Skin.Plaster, Dye.White);
        s.Box(Span.At(-.5f, -.14f, 0), Span.Full(), Span.Of(0, .05f), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Span.At(.5f, 0, .14f), Span.Full(), Span.Of(0, .05f), Faces.Front | Faces.Left | Faces.Right);
        s.Moulding(Span.Full(-.2f), .5f, (0, 0), (.05f, 0), (.05f, .14f), (.1f, .17f), (.17f, .22f), (.19f, .28f), (0, .31f));
        s.Box(Span.Full(-.17f), Span.At(-.5f, -.1f, .012f), Span.Of(-.16f, .11f), Faces.All & ~Faces.Back);
        return s;
    }

    // Boarded shutters folded back flat on each side of a barred window.
    private static Shape Shuttered()
    {
        var s = new Shape(.95f, 1.5f);
        Frame(s, -.17f, .065f, -.19f, -.09f, Dye.Second, [0], [.2f]);
        s.Use(Skin.Enamel, Dye.Iron).Small();
        for (int i = 1; i < 7; i++)
            s.Box(Span.At(i / 7f - .5f, -.008f, .008f), Whole, Span.Of(-.06f, -.044f), Faces.Front | Faces.Left | Faces.Right);
        s.Small(false);
        foreach (int e in new[] { -1, 1 })
        {
            Span Leaf(float a, float b) => e < 0 ? Span.At(-.5f, -b, -a) : Span.At(.5f, a, b);
            s.Use(Skin.Timber, Dye.Second).Box(Leaf(.03f, .45f), Whole, Span.Of(.02f, .055f), Faces.All & ~Faces.Back);
            s.Small();
            for (int i = 0; i < 9; i++)
            {
                float y = -.44f + i * .11f;
                s.Box(Leaf(.08f, .4f), Span.At(y, -.03f, .03f), Span.Of(.055f, .072f), Faces.Front | Faces.Top | Faces.Bottom);
            }
            s.Small(false);
        }
        s.Use(Skin.Plaster, Dye.White).Box(Span.Full(-.12f), Span.At(.5f, .02f, .12f), Span.Of(0, .09f), Faces.All & ~Faces.Back);
        Sill(s, .1f, Dye.White);
        return s;
    }

    // Tiki jhya: a lattice in a double frame whose sill and lintel run on past the jambs.
    private static Shape LatticeWindow()
    {
        var s = new Shape(1, 1.15f);
        s.Use(Skin.Lattice, Dye.Second).Box(Span.Full(.05f), Span.Full(.05f), Span.Of(-.02f, 0), Faces.Front);
        s.Use(Skin.Timber, Dye.Second, .95f);
        foreach (int e in new[] { -1, 1 })
        {
            Span At(float a, float b) => e < 0 ? Span.At(-.5f, -b, -a) : Span.At(.5f, a, b);
            s.Box(At(-.05f, .1f), Whole, Span.Of(-.05f, .1f), Faces.Front | Faces.Left | Faces.Right);
            s.Use(Skin.Carved, Dye.Second, .9f).Box(At(.1f, .26f), Span.Between(-.36f, .5f), Span.Of(-.05f, .055f), Faces.All & ~Faces.Back);
            s.Use(Skin.Timber, Dye.Second, .95f);
        }
        s.Box(Whole, Span.At(.5f, -.05f, .08f), Span.Of(-.05f, .1f), Faces.Front | Faces.Bottom);
        s.Box(Whole, Span.At(-.5f, -.08f, .05f), Span.Of(-.05f, .1f), Faces.Front | Faces.Top);
        s.Use(Skin.Carved, Dye.Second);
        s.Box(Span.Full(-.42f), Span.At(.5f, .08f, .2f), Span.Of(-.05f, .16f), Faces.All & ~Faces.Back);
        s.Box(Span.Full(-.33f), Span.At(-.5f, -.2f, -.08f), Span.Of(-.05f, .17f), Faces.All & ~Faces.Back);
        s.Use(Skin.Timber, Dye.Second, .8f);
        s.Box(Span.Full(-.48f), Span.At(.5f, .2f, .25f), Span.Of(-.05f, .2f), Faces.All & ~Faces.Back);
        return s;
    }

    private static Shape Vent()
    {
        var s = new Shape(.6f, .55f);
        s.Use(Skin.Room, Dye.Dark, .4f).Box(Whole, Whole, Span.Of(-.17f, -.16f), Faces.Front);
        s.Use(Skin.Enamel, Dye.Second);
        for (int i = 0; i < 6; i++)
        {
            float y = -.42f + i * .17f;
            Point P(float x, float up, float z) => new(new(x, y, 0), new(0, up, z));
            s.Quad(P(-.5f, -.02f, -.02f), P(.5f, -.02f, -.02f), P(.5f, .05f, -.1f), P(-.5f, .05f, -.1f), true);
        }
        Sill(s, .03f);
        return s;
    }

    // A balcony door beside its window, the hole running down to the floor.
    private static Shape BalconyDoor()
    {
        var s = new Shape(2, 2.2f);
        Frame(s, -.17f, .06f, -.19f, -.1f, Dye.Second, [-.08f], [.3f]);
        s.Use(Skin.Given, Dye.First).Box(Span.Between(-.08f, .5f, .02f), Span.Between(-.5f, -.12f), Span.Of(-.17f, -.02f), Faces.Front | Faces.Top);
        s.Use(Skin.Enamel, Dye.Second);
        s.Box(Span.Between(-.5f, -.08f, .1f), Span.Between(-.5f, -.2f, .1f), Span.Of(-.17f, -.115f), Faces.Open);
        s.Box(Span.Between(-.5f, -.08f, .05f), Span.At(-.2f, -.05f, .05f), Span.Of(-.17f, -.105f), Faces.Front | Faces.Top | Faces.Bottom);
        s.Box(Span.At(.21f, -.03f, .03f), Span.Between(-.12f, .3f), Span.Of(-.18f, -.1f), Faces.Front | Faces.Left | Faces.Right);
        s.Use(Skin.Enamel, Dye.Iron).Small();
        for (int i = 1; i < 6; i++)
            s.Box(Span.At(-.08f + i * .097f, -.007f, .007f), Span.Between(-.12f, .5f), Span.Of(-.08f, -.066f), Faces.Front | Faces.Left | Faces.Right);
        return s;
    }

    // One storey of a bolted glass front, two lights wide with an opening pane.
    private static Shape GlassWall()
    {
        var s = new Shape(2.6f, 3);
        Frame(s, 0, .055f, -.02f, .05f, Dye.Second, [-.167f, .167f], [-.22f, .12f]);
        s.Use(Skin.Enamel, Dye.Second);
        s.Box(Span.At(.5f, -.05f, .05f), Whole, Span.Of(0, .1f), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Whole, Span.At(-.5f, -.05f, .05f), Span.Of(0, .08f), Faces.Front | Faces.Top | Faces.Bottom);
        // One top-hung vent stands ajar.
        Point P(float x, float y, float z) => new(new(x, y, 0), new(0, 0, z));
        s.Use(Skin.Glass, Dye.First).Quad(P(-.16f, -.21f, .2f), P(.16f, -.21f, .2f), P(.16f, .11f, .05f), P(-.16f, .11f, .05f), true);
        s.Use(Skin.Enamel, Dye.Second).Rod(P(-.16f, -.21f, .2f), P(.16f, -.21f, .2f), .05f);
        return s;
    }

    // Panelled double door on a step, a barred light above it.
    private static Shape HouseDoor()
    {
        var s = new Shape(1.15f, 2.3f);
        s.Use(Skin.Room, Dye.Dark, .5f).Box(Whole, Whole, Span.Of(-.2f, -.19f), Faces.Front);
        s.Use(Skin.Timber, Dye.Second);
        s.Box(Span.At(-.5f, -.04f, .09f), Whole, Span.Of(-.2f, .02f), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Span.At(.5f, -.09f, .04f), Whole, Span.Of(-.2f, .02f), Faces.Front | Faces.Left | Faces.Right);
        s.Box(Span.Full(-.04f), Span.At(.5f, -.09f, .05f), Span.Of(-.2f, .02f), Faces.Front | Faces.Bottom | Faces.Top);
        s.Box(Span.Full(.09f), Span.At(.36f, -.04f, .04f), Span.Of(-.18f, -.05f), Faces.Front | Faces.Bottom | Faces.Top);
        foreach (int e in new[] { -1, 1 })
        {
            Span X(float gap) => e < 0 ? new(-.5f, .09f + gap, 0, -.005f - gap) : new(0, .005f + gap, .5f, -.09f - gap);
            s.Use(Skin.Timber, Dye.Second, .85f).Box(X(0), Span.Between(-.5f, .36f, .02f), Span.Of(-.17f, -.12f), Faces.Front);
            s.Small();
            foreach (var y in new[] { Span.Between(-.5f, -.2f, .1f), Span.Between(-.2f, .1f, .05f), Span.Between(.1f, .36f, .08f) })
                s.Box(X(.07f), y, Span.Of(-.12f, -.095f), Faces.Open);
            s.Use(Skin.Enamel, Dye.Brass).Box(Span.At(0, e * .05f - .012f, e * .05f + .012f), Span.At(-.05f, -.06f, .06f), Span.Of(-.12f, -.08f));
            s.Small(false);
        }
        s.Use(Skin.Enamel, Dye.Iron).Small();
        for (int i = 1; i < 8; i++)
            s.Box(Span.At(i / 8f - .5f, -.008f, .008f), Span.Between(.36f, .5f), Span.Of(-.14f, -.12f), Faces.Front | Faces.Left | Faces.Right);
        s.Small(false);
        s.Use(Skin.Stone, Dye.Cement).Box(Span.Full(-.18f), Span.At(-.5f, -.16f, .01f), Span.Of(-.2f, .3f), Faces.All & ~Faces.Back);
        return s;
    }

    // Sheet-steel compound gate: two leaves, framed and cross-braced, spear heads along the top.
    private static Shape SteelGate()
    {
        var s = new Shape(3, 2.1f);
        foreach (int e in new[] { -1, 1 })
        {
            Span X(float gap) => e < 0 ? new(-.5f, gap, 0, -.01f - gap) : new(0, .01f + gap, .5f, -gap);
            s.Use(Skin.Enamel, Dye.Second, .9f).Box(X(0), Span.Full(.04f), Span.Of(-.02f, .02f));
            s.Use(Skin.Enamel, Dye.Second);
            foreach (var y in new[] { Span.At(-.5f, .04f, .11f), Span.At(-.02f, -.035f, .035f), Span.At(.5f, -.11f, -.04f) })
                s.Box(X(0), y, Span.Of(.02f, .05f), Faces.Open | Faces.Bottom);
            for (int i = 0; i <= 4; i++)
            {
                float x = e < 0 ? -.5f + i * .125f : i * .125f;
                s.Box(Span.At(x, -.02f, .02f), Span.Full(.04f), Span.Of(.02f, .045f), Faces.Front | Faces.Left | Faces.Right);
            }
            for (int i = 0; i < 9; i++)
            {
                float x = (e < 0 ? -.5f : 0) + (i + .5f) / 18;
                s.Triangle(new(new(x, .5f, 0), new(-.03f, -.04f, .01f)), new(new(x, .5f, 0), new(.03f, -.04f, .01f)), new(new(x, .5f, 0), new(0, .14f, .01f)));
                s.Triangle(new(new(x, .5f, 0), new(.03f, -.04f, .01f)), new(new(x, .5f, 0), new(-.03f, -.04f, .01f)), new(new(x, .5f, 0), new(0, .14f, .01f)));
            }
        }
        s.Use(Skin.Enamel, Dye.Brass).Box(Span.At(0, -.07f, .07f), Span.At(-.04f, -.03f, .03f), Span.Of(.05f, .08f));
        return s;
    }

    // A rolled shutter in its rails, the drum's hood above and two locks on the bottom bar.
    private static Shape Roller()
    {
        var s = new Shape(2.6f, 2.4f);
        s.Use(Skin.Roller, Dye.First).Box(Span.Full(.04f), Whole, Span.Of(-.14f, -.12f), Faces.Front);
        s.Use(Skin.Enamel, Dye.Steel, .8f);
        s.Box(Span.At(-.5f, 0, .07f), Whole, Span.Of(-.14f, -.04f), Faces.Front | Faces.Right);
        s.Box(Span.At(.5f, -.07f, 0), Whole, Span.Of(-.14f, -.04f), Faces.Front | Faces.Left);
        s.Box(Span.Full(.07f), Span.At(-.5f, .02f, .1f), Span.Of(-.13f, -.08f), Faces.Front | Faces.Top);
        s.Use(Skin.Enamel, Dye.First, .7f).Box(Whole, Span.At(.5f, -.3f, 0), Span.Of(-.14f, -.01f), Faces.Front | Faces.Bottom);
        s.Use(Skin.Enamel, Dye.Brass);
        foreach (float x in new[] { -.36f, .36f }) s.Box(Span.At(x, -.035f, .035f), Span.At(-.5f, .06f, .14f), Span.Of(-.08f, -.04f));
        return s;
    }

    // Aluminium shopfront with a door left of centre and goods in the lit window behind.
    private static Shape Shopfront()
    {
        var s = new Shape(3, 2.4f);
        s.Use(Skin.Room, Dye.Cream, .5f).Box(Whole, Whole, Span.Of(-1.12f, -1.1f), Faces.Front);
        s.Use(Skin.Goods, Dye.First, .75f).Box(Span.Full(.1f), Span.Between(-.5f, .28f, .12f), Span.Of(-1.1f, -.95f), Faces.Front);
        s.Use(Skin.Floor, Dye.Cement, .55f).Box(Whole, Span.At(-.5f, 0, .02f), Span.Of(-1.1f, -.16f), Faces.Top);
        s.Use(Skin.Room, Dye.Cream, .4f);
        s.Box(Span.At(-.5f, 0, .01f), Whole, Span.Of(-1.1f, -.16f), Faces.Right);
        s.Box(Span.At(.5f, -.01f, 0), Whole, Span.Of(-1.1f, -.16f), Faces.Left);
        s.Box(Whole, Span.At(.5f, -.01f, 0), Span.Of(-1.1f, -.16f), Faces.Bottom);
        s.Use(Skin.Lamp, Dye.White).Box(Span.Full(.4f), Span.At(.5f, -.1f, -.06f), Span.Of(-.7f, -.62f), Faces.Front | Faces.Bottom);
        s.Use(Skin.Enamel, Dye.Second);
        var z = Span.Of(-.18f, -.11f);
        foreach (float x in new[] { -.5f, -.17f, .17f, .5f })
            s.Box(Span.At(x, x < -.4f ? 0 : -.03f, x > .4f ? 0 : .03f), Whole, z, Faces.Front | Faces.Left | Faces.Right);
        s.Box(Whole, Span.At(.3f, -.04f, .04f), z, Faces.Front | Faces.Top | Faces.Bottom);
        s.Box(Whole, Span.At(.5f, -.05f, 0), z, Faces.Front | Faces.Bottom);
        foreach (var x in new[] { Span.Between(-.5f, -.17f, .03f), Span.Between(.17f, .5f, .03f) })
            s.Box(x, Span.At(-.5f, 0, .42f), z, Faces.Front | Faces.Top);
        s.Box(Span.Between(-.17f, .17f, .03f), Span.At(-.5f, .01f, .16f), z, Faces.Front | Faces.Top);
        s.Box(Span.At(.12f, -.015f, .015f), Span.At(-.05f, -.2f, .2f), Span.Of(-.11f, -.06f));
        // Bills and stickers on the panes.
        s.Use(Skin.Hoarding, Dye.First).Box(Span.Between(.2f, .36f), Span.Between(-.18f, .12f), Span.Of(-.15f, -.14f), Faces.Front);
        s.Use(Skin.Hoarding, Dye.Second).Box(Span.Between(-.46f, -.34f), Span.Between(-.05f, .2f), Span.Of(-.15f, -.14f), Faces.Front);
        return s;
    }
}

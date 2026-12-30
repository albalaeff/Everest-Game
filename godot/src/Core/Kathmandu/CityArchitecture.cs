using System;

namespace Everest.Core.Kathmandu;

internal enum District
{
    Thamel, Basantapur, Asan, Indra, Boudha, Swayambhu, Pashupati, Patan,
    Bhaktapur, Lazimpat, Baluwatar, Baneshwor, NewRoad, Residential
}

/// <summary>Newar brick, shuttered town house, rendered pillar house, bare frame, glass front, garden villa,
/// Rana white front, concrete of the 1970s with sunshade ledges, faced brick with pale bands.</summary>
internal enum Facade { Lattice, Shutters, Plaster, Frame, Curtain, Villa, Arcade, Ledge, Brickwork }
internal enum Roof { Tile, Tank, Solar, Garden, Extension, Sheet, Dish, Terrace }

/// <summary>How the front is put together above the shops.</summary>
internal enum Layout { Flush, Balconies, HalfBay, TwinBays, Round, Boxed }

/// <summary>Street elevations fitted to the finished plot, after any subdivision.</summary>
internal enum Elevation { Original, CarvedRow, Paired, TileBands, Hotel, Veranda, StairScreen }

/// <summary>How the last storey sits on the one below.</summary>
internal enum Crown { Level, Terrace, Left, Right }
internal enum Opening { Slider, Casement, Leaves, Grille, Arch, French, Shuttered, Lattice }

/// <summary>What the party walls show: raw brick between posts, grey render, or the front's own paint.</summary>
internal enum Flank { Raw, Cement, Painted }

/// <summary>Game metres. A parcel's neighbours, name and construction order do not seed its architecture.</summary>
internal readonly record struct CityArchitecture(District Area, Facade Style, Roof Top, int Storeys,
    int Bays, int Rail, float Recess, float Course, string Wall, string Frame, int Detail)
{
    internal Layout Layout { get; init; }
    internal Crown Crown { get; init; }
    internal Opening Opening { get; init; }
    internal Flank Flank { get; init; }
    /// <summary>How far the first floor leans over the shops, and how much further each one above does.</summary>
    internal float Jetty { get; init; }
    internal float Step { get; init; }
    internal string Trim { get; init; } = "e6e0d2";
    /// <summary>Small glazed tiles over the render.</summary>
    internal bool Glazed { get; init; }

    // Ignore variations the selected assembly never draws, including unused rail choices.
    internal (Facade, Layout, Crown, Opening, int, int, Roof, float) Shape =>
        (Style, Layout, Crown, Opening, Storeys, Bays, Top, Jetty + Step);

    // A second choice within each local building tradition. Keep the layout seed and all
    // subsequent draws for shop stock, roof, height and setbacks intact. See kathmandu-houses.md.
    internal Elevation FrontAt(float width)
    {
        if (width < 4.6f || Storeys < 3) return Elevation.Original;
        int pick = (Detail * 73 + 19) % 101;
        if (Style == Facade.Lattice && Crown == Crown.Level && Top == Roof.Tile && pick < 44)
            return Elevation.CarvedRow;
        if (Style == Facade.Arcade && width >= 5.8f && pick < 55)
            return Elevation.Paired;
        if (Style == Facade.Shutters && Top != Roof.Tile && pick < 37 ||
            Style == Facade.Ledge && Area == District.NewRoad && pick < 42)
            return Elevation.TileBands;
        if (Style is not (Facade.Plaster or Facade.Brickwork) || Top == Roof.Tile || Course < 2.8f)
            return Elevation.Original;

        // Only build deep reveals where the slab already projects and stays clear of the wires.
        if (width >= 5.4f && Step == 0 && Jetty <= .15f &&
            Layout is Layout.HalfBay or Layout.TwinBays or Layout.Round or Layout.Balconies)
        {
            if (Storeys >= 4 && Area is (District.Thamel or District.Lazimpat or District.Baneshwor) && pick < 51)
                return Elevation.Hotel;
            if (pick < 65) return Elevation.Veranda;
        }
        if (Layout is Layout.Flush or Layout.Boxed && Step == 0 && pick < 64 &&
            Area is not (District.Basantapur or District.Indra or District.Patan or District.Asan))
            return Elevation.StairScreen;
        return Elevation.Original;
    }

    // Leave one side for a stack of smaller rooms. The rail and both its supporting
    // piers are inside this span. Keep the other end clear of the neighbouring house.
    internal (float Left, float Right) BalconySpan(float width)
    {
        float edge = width / 2 - .22f;
        float span = Math.Clamp(width * (.54f + .045f * (Detail / 11 % 4)), 2.6f, width - 2.05f);
        return Detail % 2 == 0 ? (-edge, -edge + span) : (edge - span, edge);
    }

    internal static District At(float x, float z)
    {
        bool Near(float u, float v, float r) => (x - u) * (x - u) + (z - v) * (z - v) < r * r;
        if (Near(619, -400, 139)) return District.Boudha;
        if (Near(460, -113, 124)) return District.Pashupati;
        if (Near(-703, -154, 95)) return District.Swayambhu;
        if (x < -365 && z < -168) return District.Thamel;
        if (x is > -536 and < -296 && z is > 44 and < 111) return District.NewRoad;
        if (Near(-611, 58, 97) || x < -562 && z is > -82 and < 160) return District.Basantapur;
        if (Near(-525, -13, 46)) return District.Indra;
        if (x < -385 && z < 44) return District.Asan;
        if (x < -145 && z < -213) return District.Lazimpat;
        if (x < 141 && z < -249) return District.Baluwatar;
        if (x > 405 && z > 285) return District.Bhaktapur;
        if (Near(270, 246, 165)) return District.Baneshwor;
        if (z > 303 && x < 128) return District.Patan;
        return District.Residential;
    }

    // Shares out of a hundred, storeys including the ground floor, and the paint seen most there. The shares are
    // read off the street photographs in docs/kathmandu-houses.md, not off a census.
    private readonly record struct Fabric(int Low, int High, string Paint, params (Facade Style, int Share)[] Mix);

    private static Fabric Local(District area) => area switch
    {
        District.Thamel => new(4, 7, "d9b48c e6d9bf c98f86 b9b6ac e3c06f 9fb4bb c9674f", (Facade.Plaster, 34), (Facade.Brickwork, 30), (Facade.Lattice, 9), (Facade.Ledge, 12), (Facade.Curtain, 7), (Facade.Frame, 8)),
        District.Basantapur => new(3, 4, "ede3cc dcc9a4 e2d5b9 c98f86", (Facade.Lattice, 56), (Facade.Shutters, 34), (Facade.Plaster, 10)),
        District.Asan => new(3, 6, "c9b48c c98f86 d8c6a6 af9380 b7b3a8", (Facade.Lattice, 24), (Facade.Shutters, 36), (Facade.Plaster, 28), (Facade.Frame, 12)),
        District.Indra => new(3, 5, "ede6d7 cda883 d2bd95 c98f86", (Facade.Lattice, 38), (Facade.Shutters, 26), (Facade.Arcade, 14), (Facade.Plaster, 22)),
        District.Boudha => new(3, 6, "d79a84 e6b768 e6cdad f1dfbf cf7f63 e9e2d3", (Facade.Plaster, 40), (Facade.Brickwork, 34), (Facade.Shutters, 16), (Facade.Frame, 10)),
        District.Swayambhu => new(2, 4, "dcb184 e5c087 a9b8a2 c98f86", (Facade.Lattice, 24), (Facade.Plaster, 36), (Facade.Frame, 24), (Facade.Shutters, 16)),
        District.Pashupati => new(2, 4, "cf9f7c d3b697 e9d2a4 b9b3a5", (Facade.Lattice, 24), (Facade.Shutters, 26), (Facade.Plaster, 30), (Facade.Frame, 20)),
        District.Patan => new(3, 5, "d6b993 c98f86 e3d9c4", (Facade.Lattice, 54), (Facade.Shutters, 16), (Facade.Brickwork, 20), (Facade.Plaster, 10)),
        District.Bhaktapur => new(2, 4, "d9b48c e3cfa6 b9c2b0 cf9b8d", (Facade.Lattice, 10), (Facade.Frame, 48), (Facade.Plaster, 42)),
        District.Lazimpat => new(3, 6, "ede9dc e4d3b0 e7d1b3 b7bfba dcae9c", (Facade.Villa, 24), (Facade.Plaster, 36), (Facade.Brickwork, 14), (Facade.Curtain, 14), (Facade.Ledge, 12)),
        District.Baluwatar => new(2, 4, "f0e2c4 eac391 efe7d2 dfa892", (Facade.Villa, 74), (Facade.Plaster, 18), (Facade.Brickwork, 8)),
        District.Baneshwor => new(4, 7, "e0b464 b9c6c7 b5a6a0 e7e1d3 cf9b8d", (Facade.Curtain, 24), (Facade.Plaster, 40), (Facade.Ledge, 16), (Facade.Frame, 10), (Facade.Brickwork, 10)),
        District.NewRoad => new(4, 7, "efe9d8 dcb0a4 d9cfb8 b9b6ac e6d9a8", (Facade.Arcade, 22), (Facade.Ledge, 28), (Facade.Curtain, 16), (Facade.Plaster, 34)),
        _ => new(3, 6, "e2c79c d99f95 a9bfc4 d08a6c ddc1b4 b9b2c4 e8dfca a9c0a4 b7b4ab", (Facade.Plaster, 60), (Facade.Frame, 18), (Facade.Brickwork, 15), (Facade.Shutters, 7))
    };

    internal static CityArchitecture Plan(District area, int x, int z, float w)
    {
        var rng = new Random(unchecked((x * 73856093) ^ (z * 19349663) ^ 8848));
        int Pick(int n) => rng.Next(n);
        T One<T>(params T[] from) => from[Pick(from.Length)];
        var local = Local(area);
        int roll = Pick(100);
        var style = Facade.Plaster;
        foreach (var (kind, share) in local.Mix)
        {
            style = kind;
            if ((roll -= share) < 0) break;
        }
        // A curtain wall or a colonnade needs a plot to stand on.
        if (w < 6.2f && style is Facade.Curtain or Facade.Villa) style = Facade.Plaster;
        bool timber = style == Facade.Lattice;
        int storeys = timber ? 3 + Pick(2) : style == Facade.Villa ? 2 + Pick(2) : rng.Next(local.Low, local.High + 1);
        if (w < 5.4f) storeys = Math.Min(storeys, 5);
        float bay = style switch { Facade.Lattice => 2f, Facade.Shutters or Facade.Arcade => 1.95f, Facade.Curtain => 2.7f, Facade.Ledge => 2.2f, _ => 2.55f };
        int bays = Math.Clamp((int)MathF.Round(w / bay) + (Pick(3) == 0 ? -1 : 0), 2, 5);
        string wall = style switch
        {
            Facade.Lattice => One("a85c42", "b0674b", "95503a", "bb7354"),
            Facade.Brickwork => One("a24c38", "b25f45", "8f4333", "bd7458", "a9503f"),
            Facade.Frame => One("a86448", "b57455", "9c5a42"),
            Facade.Arcade => One("efebde", "f0ead7", "e6decb"),
            _ => local.Paint.Split(' ')[Pick(local.Paint.Split(' ').Length)]
        };
        string frame = style switch
        {
            Facade.Lattice => One("4b2b23", "3a231c", "5a3527"),
            Facade.Arcade => One("7d929b", "3f5e52", "5e6f78"),
            Facade.Shutters => One("5a3a2a", "3f5a50", "6a4630", "48626c", "7c4334"),
            Facade.Curtain => One("3a4147", "8f979b", "5a6166"),
            Facade.Frame => One("5a4032", "4b504f", "6d7274"),
            _ => One("ece8dd", "5a4032", "3a3c3e", "7a4b2c", "d7dadb", "6c3f2d")
        };
        var opening = style switch
        {
            Facade.Lattice => Opening.Lattice,
            Facade.Shutters => One(Opening.Shuttered, Opening.French, Opening.Leaves),
            Facade.Arcade => One(Opening.French, Opening.French, Opening.Arch),
            Facade.Brickwork => One(Opening.Arch, Opening.Casement, Opening.Leaves, Opening.Grille),
            Facade.Villa => One(Opening.Arch, Opening.Casement, Opening.Slider),
            Facade.Ledge => One(Opening.Slider, Opening.Casement),
            Facade.Frame => One(Opening.Casement, Opening.Grille),
            _ => One(Opening.Slider, Opening.Slider, Opening.Casement, Opening.Grille, Opening.Leaves)
        };
        var layout = style switch
        {
            Facade.Plaster => One(Layout.HalfBay, Layout.HalfBay, Layout.Balconies, Layout.Balconies, Layout.Flush, Layout.TwinBays, Layout.Round, Layout.Boxed),
            Facade.Brickwork => One(Layout.Flush, Layout.Balconies, Layout.HalfBay, Layout.Round),
            Facade.Frame => One(Layout.Balconies, Layout.HalfBay, Layout.Flush),
            Facade.Shutters => One(Layout.Flush, Layout.Balconies),
            Facade.Villa => One(Layout.HalfBay, Layout.Round, Layout.Balconies),
            _ => Layout.Flush
        };
        if (w < 5.6f && layout is Layout.TwinBays or Layout.Round) layout = Layout.Balconies;
        var crown = style is Facade.Lattice or Facade.Arcade || storeys < 3 ? Crown.Level :
            One(Crown.Level, Crown.Terrace, Crown.Terrace, Crown.Left, Crown.Right);
        if (style == Facade.Shutters && Pick(2) == 0) crown = Crown.Level;
        Roof roof = timber ? Roof.Tile :
            style == Facade.Villa ? (Pick(3) > 0 ? Roof.Tile : Roof.Garden) :
            style == Facade.Shutters && crown == Crown.Level && Pick(5) < 3 ? Roof.Tile :
            style == Facade.Frame ? One(Roof.Extension, Roof.Extension, Roof.Sheet, Roof.Tank) :
            (Roof)(1 + Pick(7));
        int rail = Pick(6);
        float recess = crown == Crown.Terrace ? 1.4f + .5f * Pick(3) : 0;
        float course = timber ? 2.55f + .08f * Pick(3) : style == Facade.Arcade ? 3.2f + .12f * Pick(3) : 2.86f + .11f * Pick(4);
        bool leans = style is Facade.Plaster or Facade.Brickwork or Facade.Frame or Facade.Ledge or Facade.Curtain;
        float jetty = !leans ? 0 : layout is Layout.HalfBay or Layout.TwinBays or Layout.Round ? .15f * Pick(2) : .3f * Pick(4);
        float step = leans && layout is Layout.Flush or Layout.Boxed && Pick(3) == 0 ? .22f : 0;
        var flank = style switch
        {
            Facade.Lattice or Facade.Villa or Facade.Arcade => Flank.Painted,
            Facade.Frame => Flank.Raw,
            _ => One(Flank.Raw, Flank.Raw, Flank.Cement, Flank.Painted)
        };
        string trim = style is Facade.Lattice or Facade.Shutters or Facade.Arcade ? One("e9e2d0", "ded3ba") :
            One("ece7da", "ece7da", "b8b4aa", "8b4a38", "d8b483", "6f7f86");
        return new(area, style, roof, storeys, bays, rail, recess, course, wall, frame, Pick(10000))
        {
            Layout = layout, Crown = crown, Opening = opening, Flank = flank, Jetty = jetty, Step = step, Trim = trim,
            Glazed = style == Facade.Plaster && Pick(area == District.Boudha ? 2 : 6) == 0
        };
    }
}

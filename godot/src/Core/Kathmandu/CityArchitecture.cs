using System;

namespace Everest.Core.Kathmandu;

internal enum District
{
    Thamel, Basantapur, Asan, Indra, Boudha, Swayambhu, Pashupati, Patan,
    Bhaktapur, Lazimpat, Baluwatar, Baneshwor, NewRoad, Residential
}
internal enum Facade { Lattice, Shutters, Plaster, Frame, Curtain, Villa, Arcade }
internal enum Roof { Tile, Tank, Solar, Garden, Extension, Sheet, Dish, Terrace }

/// <summary>Game metres. A parcel's neighbours, name and construction order do not seed its architecture.</summary>
internal readonly record struct CityArchitecture(District Area, Facade Style, Roof Top, int Storeys,
    int Bays, int Rail, float Recess, float Course, string Wall, string Frame, int Detail)
{
    internal bool Balcony => Style is not (Facade.Lattice or Facade.Curtain or Facade.Arcade) && Rail != 0;

    // Ignore variations the selected assembly never draws, including unused rail choices.
    internal (Facade, int, int, Roof, int, float, float) Shape =>
        (Style, Storeys, Bays, Top, Balcony ? Rail : 0, Recess, Course);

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

    internal static CityArchitecture Plan(District area, int x, int z, float w)
    {
        var rng = new Random(unchecked((x * 73856093) ^ (z * 19349663) ^ 8848));
        int Pick(int n) => rng.Next(n);
        int roll = Pick(100);
        (Facade style, int low, int high, string palette) = area switch
        {
            District.Thamel => (roll < 18 ? Facade.Lattice : roll < 53 ? Facade.Frame : Facade.Plaster, 4, 6, "b56a52 d69378 e5bf81 9ca9a2 e3dcca b65546"),
            District.Basantapur => (roll < 67 ? Facade.Lattice : Facade.Shutters, 3, 4, "ede3cc b67a58 e2d5b9"),
            District.Asan => (roll < 27 ? Facade.Lattice : roll < 80 ? Facade.Shutters : Facade.Frame, 3, 6, "c1aa82 b46d55 d8c6a6 af9380"),
            District.Indra => (roll < 50 ? Facade.Lattice : Facade.Arcade, 3, 5, "ede6d7 cda883 d2bd95"),
            District.Boudha => (roll < 38 ? Facade.Shutters : Facade.Plaster, 3, 5, "bb7156 e6b768 e6cdad f1dfbf d58869"),
            District.Swayambhu => (roll < 52 ? Facade.Lattice : Facade.Shutters, 2, 4, "be8854 e5c087 a75947"),
            District.Pashupati => (roll < 42 ? Facade.Lattice : Facade.Shutters, 2, 4, "c39371 d3b697 e9d2a4"),
            District.Patan => (roll < 72 ? Facade.Lattice : Facade.Shutters, 3, 4, "ae634a c2805c bc715d"),
            District.Bhaktapur => (roll < 22 ? Facade.Lattice : Facade.Frame, 2, 4, "aa5740 b66f54 cb9072 ae8071"),
            District.Lazimpat => (roll < 64 ? Facade.Villa : Facade.Curtain, 3, 5, "ede9dc d8bf9c e7d1b3 a5b7b2"),
            District.Baluwatar => (roll < 78 ? Facade.Villa : Facade.Plaster, 2, 4, "edd3af eac391 efdfc5 d89076"),
            District.Baneshwor => (roll < 65 ? Facade.Curtain : Facade.Frame, 4, 7, "dfaa57 b9c6c7 b5a6a0 e7e1d3"),
            District.NewRoad => (roll < 67 ? Facade.Arcade : Facade.Frame, 4, 7, "efe9d8 f2eadb e3dccf"),
            _ => (roll < 39 ? Facade.Frame : Facade.Plaster, 3, 5, "dec29a cea096 96b8ad c48370 dab1a3 a9bac8")
        };
        bool timber = style == Facade.Lattice;
        int storeys = timber ? 3 + Pick(2) : rng.Next(low, high + 1);
        int bays = Math.Clamp((int)(w / 3.2f) + Pick(2) + (style == Facade.Curtain ? 1 : 0), 2, 5);
        var colors = (timber ? "a95740 b5674e 964937 c16f52" : palette).Split(' ');
        string frame = style switch
        {
            Facade.Lattice => Pick(2) == 0 ? "4b2b23" : "34201c",
            Facade.Arcade => "245345",
            Facade.Shutters => area == District.Boudha ? "89392e" : Pick(2) == 0 ? "563937" : "435f59",
            Facade.Curtain => "374854",
            _ => Pick(2) == 0 ? "efe3c9" : "4b504f"
        };
        Roof roof = timber ? Roof.Tile : area == District.Bhaktapur && Pick(2) == 0 ? Roof.Sheet :
            style == Facade.Villa && Pick(3) == 0 ? Roof.Tile : (Roof)(1 + Pick(7));
        int rail = Pick(4);
        float recess = timber ? 0 : style == Facade.Villa ? 1.65f : Pick(4) * .44f;
        float course = timber ? 2.55f + .08f * Pick(3) : 2.86f + .13f * Pick(4);
        return new(area, style, roof, storeys, bays, rail, recess, course, colors[Pick(colors.Length)], frame, Pick(10000));
    }
}

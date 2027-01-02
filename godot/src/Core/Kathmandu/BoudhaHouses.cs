using System;
using System.Linq;
using static Everest.Core.Kathmandu.BoudhaPlan;

namespace Everest.Core.Kathmandu;

/// <summary>What fills the openings of a floor: two leaves in a timber case, the same in white plaster under a low arch, a wide round
/// head with a fan of bars, two small carved arches, one arch by itself, a row of arches in a timber case that stands out, small
/// panes from post to post, leaves swung open, aluminium sashes, a steel grille.</summary>
internal enum Light { Leaves, Framed, Fan, Twin, Arched, Gallery, Band, Ajar, Slider, Grille }

/// <summary>What marks the line between two floors: nothing, a moulding, a small tiled roof, a carved beam, or cloth hung along the top.</summary>
internal enum Course { Plain, Belt, Tiles, Carved, Cloth }

/// <summary>How a front ends at the top: a strip of tiles, a tiled roof with windows in it, balusters, a plain parapet, tin sheets.</summary>
internal enum Crest { Tiles, Mansard, Balusters, Parapet, Sheet }

[Flags] internal enum Finery { None, Struts = 1, Swags = 2, Arches = 4, Pots = 8, Pilasters = 16, Balconies = 32, Attic = 64 }

/// <summary>What the household keeps on its roof.</summary>
[Flags] internal enum Aloft { None, Umbrellas = 1, Shed = 2, Plants = 4, Tank = 8, Panels = 16, Flags = 32, Washing = 64, Dish = 128 }

internal enum Canopy { None, Red, Blue, Green, Grey, Cream, Orange, Sheet }

/// <summary>One floor over the shops. Groups are the windows that stand together, counted from the left: "212" is two, one and two.</summary>
internal readonly record struct Windows(Light Light, string Groups, float Wide, float High, float Sill)
{
    internal const float Between = .28f;
    /// <summary>Windows of a gallery or a band stand side by side in one opening.</summary>
    internal bool Joined => Light is Light.Gallery or Light.Band;
    internal float Gap => Joined ? 0 : Between;
    /// <summary>The wall left on each side of a group, half of what is left between two.</summary>
    internal float Margin(float width)
    {
        var (wide, gap) = (Wide, Gap);
        return (width - Groups.Sum(g => (g - '0') * wide + (g - '1') * gap)) / Groups.Length / 2;
    }
}

/// <summary>One bay of a ground floor: what is sold there (Trading), the board over it, and its awning.</summary>
/// <param name="Trade">The goods, or one of the ways a bay can be without any.</param>
/// <param name="Sign">A board from boudha_signs.jpg, or the trade's own from the rest of the city.</param>
internal readonly record struct Storefront(int Trade, int Sign = Storefront.Own, Canopy Canopy = Canopy.None)
{
    /// <summary>Hall is no shop: the room of the great wheel, as wide as its house.</summary>
    internal const int Stair = -1, Door = -2, Shut = -3, Hall = -4, Own = -1;
    internal bool Sells => Trade >= 0;
    internal bool Narrow => Trade is Stair or Door;
}

/// <summary>A house of the ring round the stupa, drawn after a real one. From and To are along the ring, counted in houses from the
/// south towards the east (BoudhaSquare); seen from the stupa, To is on the left.</summary>
internal sealed record SquareHouse(float From, float To, string Wall, string Frame, Crest Crest, params Windows[] Floors)
{
    internal string Trim { get; init; } = "e6ddca";
    /// <summary>Faced with brick. The others are plastered and painted.</summary>
    internal bool Brick { get; init; }
    /// <summary>How far it stands behind its neighbours.</summary>
    internal float Back { get; init; }
    internal float Storey { get; init; } = 2.7f;
    internal Course Course { get; init; }
    /// <summary>The colour of round posts between the windows.</summary>
    internal string? Posts { get; init; }
    internal Finery Dress { get; init; }
    internal Aloft Aloft { get; init; }
    internal (string First, string Second) Umbrella { get; init; } = ("c23a2e", "efe8d8");
    internal string Tiles { get; init; } = "8d4a37";
    internal Storefront[] Shops { get; init; } = [];
    /// <summary>Shops round the corner, when it stands at a lane.</summary>
    internal Storefront[] Side { get; init; } = [];
    /// <summary>A board on the wall between the shops and the first windows.</summary>
    internal int? Board { get; init; }
    /// <summary>Another house stands close behind it, so that its back has no windows.</summary>
    internal bool Blind { get; init; }
}

/// <summary>One of the first houses along the four lanes. Lanes are counted from the south towards the east, Hand is the side it
/// stands on as one comes in, -1 for the left. Front is how far from the lane's middle its front stands. Its From and To
/// are metres from the stupa's middle.</summary>
internal readonly record struct Wayside(int Lane, int Hand, float Front, float Deep, SquareHouse House);

/// <summary>What is beside a house: another one wall to wall, a narrow alley, or one of the four lanes.</summary>
internal enum Adjoining { House, Alley, Lane }

/// <summary>The houses round the Boudhanath Stupa. Their fronts, colours, windows, roofs and shops follow Christopher J. Fynn's
/// photographs of every house of the real square (docs/kathmandu-boudhanath.md). The names on their boards are invented.</summary>
internal static class BoudhaHouses
{
    /// <summary>Where a house stands: the middle of its front line in metres from the stupa's middle (x east, z south), the turn of
    /// its front about the vertical, its width and its depth.</summary>
    internal readonly record struct Plot(float X, float Z, float Turn, float Width, float Depth);

    /// <summary>The corners of the fronts stand on one circle.</summary>
    internal static readonly float Corner = Fronts / MathF.Cos(BoudhaSquare.House / 2);
    /// <summary>How many times wider than high the square's own boards are.</summary>
    internal const float Lettered = 6;

    private static Storefront Stair => new(Storefront.Stair);
    private static Storefront Door => new(Storefront.Door);
    private static Storefront Shut => new(Storefront.Shut);

    internal static readonly SquareHouse[] All =
    [
        // From the main lane in the south towards the east.
        new(.5f, 1.5f, "a8382b", "ece7da", Crest.Mansard, new(Light.Leaves, "1111", .95f, 1.75f, .5f), new(Light.Leaves, "1111", .95f, 1.7f, .5f))
        {
            Brick = true, Storey = 2.85f, Dress = Finery.Arches, Aloft = Aloft.Tank | Aloft.Flags, Tiles = "9a4a3c",
            Shops = [new(3, Storefront.Own, Canopy.Blue), new(139, 1), new(139, 3, Canopy.Grey)], Side = [new(25, 0), new(8, Storefront.Own, Canopy.Red)]
        },
        new(1.5f, 3.1f, "ad4736", "5f3425", Crest.Mansard, new(Light.Framed, "1111111", .95f, 1.5f, .72f), new(Light.Framed, "1111111", .95f, 1.5f, .72f))
        {
            Course = Course.Belt, Trim = "c06a52", Dress = Finery.Struts, Aloft = Aloft.Plants | Aloft.Panels, Tiles = "8a4a3c",
            Shops = [new(7, 7, Canopy.Green), new(10, 2, Canopy.Red), Stair, new(145, Storefront.Own, Canopy.Red), new(23, 13)]
        },
        new(3.35f, 4.5f, "7f4334", "2b2523", Crest.Parapet, new(Light.Band, "55", .66f, 1.4f, .8f), new(Light.Band, "55", .66f, 1.4f, .8f))
        {
            Brick = true, Course = Course.Cloth, Trim = "d9701f", Dress = Finery.Pots, Aloft = Aloft.Shed | Aloft.Plants | Aloft.Flags, Board = 23,
            Shops = [new(126, 22, Canopy.Sheet), Door, new(14, 14, Canopy.Sheet)]
        },
        // The monastery of the south-east stands between these two.
        new(6.5f, 7.5f, "c4643c", "ece7da", Crest.Balusters, new(Light.Fan, "11", 2.3f, 2.1f, .35f), new(Light.Fan, "11", 2.3f, 2.1f, .35f))
        {
            Brick = true, Storey = 2.8f, Course = Course.Tiles, Aloft = Aloft.Plants | Aloft.Washing, Shops = [new(5, 6), new(110, 8, Canopy.Blue), Stair]
        },
        new(7.5f, 8.2f, "d3d2c8", "3f6b5c", Crest.Tiles, new(Light.Band, "222", .86f, 1.7f, .6f), new(Light.Band, "222", .86f, 1.7f, .6f))
        {
            Back = 1.4f, Course = Course.Tiles, Posts = "2f6b58", Storey = 2.75f, Aloft = Aloft.Shed, Shops = [new(22, 22, Canopy.Cream), Door]
        },
        new(8.2f, 9.4f, "cf7436", "744024", Crest.Tiles, new(Light.Leaves, "22", 1.25f, 1.6f, .62f), new(Light.Leaves, "22", 1.25f, 1.6f, .55f))
        {
            Brick = true, Course = Course.Carved, Trim = "7b8f9d", Aloft = Aloft.Umbrellas | Aloft.Plants, Umbrella = ("3f8a4a", "e2c33c"), Tiles = "a04a38", Board = 23,
            Shops = [new(25, 24, Canopy.Cream), new(139, 3, Canopy.Cream), new(145, 4)]
        },
        new(9.4f, 10.5f, "a5bb48", "693a26", Crest.Tiles, new(Light.Leaves, "2112", .85f, 1.2f, .85f), new(Light.Leaves, "2112", .85f, 1.25f, .8f))
        {
            Course = Course.Tiles, Aloft = Aloft.Tank | Aloft.Flags | Aloft.Washing, Tiles = "b04a3a",
            Shops = [new(12, 20), Stair, new(28, 21, Canopy.Blue)], Side = [new(7), Shut]
        },
        // Past the eastern lane.
        new(11.5f, 12.5f, "8c2f2b", "3a2822", Crest.Parapet, new(Light.Leaves, "22", 1.05f, 1.35f, .8f), new(Light.Leaves, "22", 1.05f, 1.35f, .8f))
        {
            Course = Course.Belt, Trim = "b7a07e", Aloft = Aloft.Shed | Aloft.Umbrellas, Umbrella = ("2f5f9a", "e8e4da"), Board = 5,
            Shops = [new(23, Storefront.Own, Canopy.Cream), new(145, 4, Canopy.Red), new(8, 22)], Side = [new(139, 12), Shut]
        },
        new(12.5f, 13.7f, "874639", "40261e", Crest.Mansard, new(Light.Twin, "111", 1.5f, 1.5f, .6f), new(Light.Twin, "111", 1.5f, 1.5f, .55f))
        {
            Brick = true, Course = Course.Carved, Trim = "4b2d22", Dress = Finery.Struts, Aloft = Aloft.Tank | Aloft.Flags, Tiles = "7d4434",
            Shops = [new(25, 0, Canopy.Green), new(139, 12), new(10, 2, Canopy.Grey)]
        },
        new(13.7f, 14.4f, "dba26f", "e4e2da", Crest.Parapet, new(Light.Slider, "11", 1.75f, 1.35f, .82f), new(Light.Slider, "11", 1.75f, 1.35f, .82f))
        {
            Course = Course.Belt, Trim = "c4c0b4", Storey = 2.85f, Aloft = Aloft.Plants | Aloft.Washing, Shops = [new(110, 8, Canopy.Red), Stair]
        },
        new(14.68f, 15.7f, "b4694b", "2c2624", Crest.Tiles, new(Light.Framed, "111", 1.05f, 1.6f, .62f), new(Light.Framed, "111", 1.05f, 1.6f, .62f))
        {
            Brick = true, Course = Course.Belt, Trim = "c98a6c", Dress = Finery.Struts, Aloft = Aloft.Plants | Aloft.Dish, Tiles = "85473a",
            Shops = [new(11, Storefront.Own, Canopy.Red), new(1, 9, Canopy.Red), new(7)]
        },
        // The old low house, whitewashed.
        new(15.7f, 17, "e6e2d6", "3f878a", Crest.Sheet, new Windows(Light.Leaves, "1111", .85f, .98f, .78f))
        {
            Back = 1.2f, Storey = 2.4f, Trim = "d9d4c6", Tiles = "8f9290", Shops = [new(0, 29, Canopy.Sheet), Door, Shut, new(18, 18, Canopy.Sheet)]
        },
        new(17, 18.3f, "e0ae78", "2c2624", Crest.Balusters, new(Light.Framed, "111", 1.1f, 1.45f, .7f), new(Light.Framed, "111", 1.1f, 1.55f, .6f), new(Light.Framed, "111", 1.1f, 1.4f, .6f))
        {
            Course = Course.Belt, Trim = "eee6d4", Dress = Finery.Swags | Finery.Pilasters, Aloft = Aloft.Tank | Aloft.Flags, Board = 30,
            Shops = [new(5, 30, Canopy.Orange), new(8), Stair, new(9, 14, Canopy.Orange)]
        },
        new(18.3f, 19.3f, "8a3b2e", "34201a", Crest.Parapet, new(Light.Gallery, "33", .86f, 1.75f, .42f), new(Light.Gallery, "33", .86f, 1.75f, .42f))
        {
            Brick = true, Course = Course.Carved, Trim = "4a2a20", Storey = 2.8f, Aloft = Aloft.Shed | Aloft.Plants, Shops = [new(139, 17, Canopy.Cream), new(145, Storefront.Own, Canopy.Cream), Stair]
        },
        // Stands back for the hut where lamps are lit.
        new(19.3f, 20.2f, "e2cf8c", "dedcd4", Crest.Parapet, new(Light.Slider, "12", 1.5f, 1.35f, .82f), new(Light.Slider, "12", 1.5f, 1.35f, .82f))
        {
            Back = 1.7f, Trim = "cfc6b0", Dress = Finery.Balconies, Aloft = Aloft.Tank | Aloft.Washing, Shops = [new(133), Shut, Door]
        },
        new(20.2f, 21.5f, "9c4535", "5a3326", Crest.Tiles, new(Light.Leaves, "121", 1.1f, 1.45f, .72f), new(Light.Leaves, "121", 1.1f, 1.45f, .72f), new(Light.Leaves, "121", 1.1f, 1.4f, .72f))
        {
            Brick = true, Trim = "d6cbb6", Storey = 2.6f, Dress = Finery.Balconies, Aloft = Aloft.Panels | Aloft.Plants, Tiles = "864536",
            Shops = [new(3), new(13, 10, Canopy.Green), Stair, new(131, 9)], Side = [new(139, 19, Canopy.Red), new(23)]
        },
        // Past the northern lane.
        new(22.5f, 23.5f, "e7e4dc", "241f1d", Crest.Tiles, new(Light.Gallery, "33", .86f, 1.7f, .45f), new(Light.Gallery, "33", .86f, 1.7f, .45f))
        {
            Course = Course.Carved, Trim = "2e2724", Dress = Finery.Struts, Aloft = Aloft.Panels | Aloft.Tank, Tiles = "7e4333",
            Shops = [new(139, 19, Canopy.Green), new(10, Storefront.Own, Canopy.Green), Stair], Side = [new(145, 4), new(28, 11, Canopy.Cream)]
        },
        // The northern monastery, and the house that belongs to it, with the great wheel in a room open to the square.
        new(25.5f, 26.2f, "e9e5da", "241d1b", Crest.Parapet, new(Light.Leaves, "111", .95f, 1.5f, .62f), new(Light.Leaves, "111", .95f, 1.5f, .62f))
        {
            Course = Course.Cloth, Trim = "8c2f25", Storey = 2.85f, Aloft = Aloft.Flags, Shops = [new(Storefront.Hall)]
        },
        new(26.2f, 27.4f, "a5553c", "c99a35", Crest.Tiles, new(Light.Leaves, "222", 1, 1.6f, .55f), new(Light.Leaves, "222", 1, 1.6f, .55f))
        {
            Brick = true, Course = Course.Carved, Trim = "3f7a60", Posts = "d8862c", Storey = 2.85f, Aloft = Aloft.Umbrellas | Aloft.Plants, Board = 5,
            Shops = [new(25, 0, Canopy.Red), new(126, 5, Canopy.Red), new(139, 1, Canopy.Red)]
        },
        new(27.65f, 29.4f, "9f4c39", "565b5c", Crest.Tiles, new(Light.Leaves, "3333", .8f, 1.5f, .68f), new(Light.Leaves, "3333", .8f, 1.55f, .62f))
        {
            Brick = true, Course = Course.Belt, Trim = "a85a44", Dress = Finery.Struts, Aloft = Aloft.Plants | Aloft.Flags | Aloft.Tank, Tiles = "8b4a3b",
            Shops = [new(139, 3, Canopy.Cream), new(9, Storefront.Own, Canopy.Cream), Stair, Shut, new(11, 27, Canopy.Cream)]
        },
        new(29.4f, 30.3f, "bf6b45", "47291f", Crest.Tiles, new(Light.Band, "7", .62f, 1.35f, .72f), new(Light.Leaves, "111", 1, 1.4f, .72f))
        {
            Brick = true, Trim = "5a3426", Storey = 2.6f, Dress = Finery.Attic, Aloft = Aloft.Washing, Shops = [new(15, 16), new(18, 18, Canopy.Sheet)]
        },
        new(30.3f, 31.3f, "e8ab22", "231f1e", Crest.Parapet, new(Light.Arched, "1111111", .74f, 1.75f, .42f), new(Light.Arched, "1111111", .74f, 1.75f, .42f))
        {
            Course = Course.Belt, Trim = "6c6f70", Aloft = Aloft.Umbrellas, Umbrella = ("c5352b", "c5352b"), Board = 5, Shops = [new(22, 23, Canopy.Red), new(11, 12, Canopy.Blue), Stair]
        },
        new(31.3f, 31.85f, "e4c868", "dcdad2", Crest.Parapet, new(Light.Grille, "1", 2.4f, 1.3f, .85f), new(Light.Grille, "1", 2.4f, 1.3f, .85f))
        {
            Trim = "bdb7a8", Storey = 2.95f, Aloft = Aloft.Tank | Aloft.Shed, Shops = [new(139)]
        },
        new(31.85f, 32.5f, "9a4939", "2e2826", Crest.Mansard, new(Light.Leaves, "111", .92f, 1.45f, .7f), new(Light.Leaves, "111", .92f, 1.45f, .7f))
        {
            Brick = true, Course = Course.Carved, Trim = "3b2a24", Dress = Finery.Struts, Aloft = Aloft.Flags, Tiles = "7b4637",
            Shops = [new(1, 9, Canopy.Grey), Stair], Side = [new(2), Shut]
        },
        // Past the western lane, where it is quiet.
        new(33.5f, 35, "a7553f", "33302e", Crest.Tiles, new(Light.Leaves, "323", .9f, 1.4f, .75f), new(Light.Leaves, "323", .9f, 1.4f, .7f))
        {
            Brick = true, Course = Course.Carved, Trim = "6a3a2c", Dress = Finery.Struts | Finery.Attic, Aloft = Aloft.Tank | Aloft.Flags, Tiles = "8a4c3a",
            Shops = [new(14, 2, Canopy.Red), Shut, Door, Shut, new(23, 13)], Side = [new(12), Shut]
        },
        new(35, 36, "dcae3a", "3f78a6", Crest.Parapet, new(Light.Ajar, "11", 1.7f, 1.3f, .82f), new(Light.Ajar, "11", 1.7f, 1.3f, .82f))
        {
            Back = 1.5f, Course = Course.Belt, Trim = "b4594a", Aloft = Aloft.Tank | Aloft.Plants, Dress = Finery.Attic, Shops = [new(28, 11, Canopy.Blue), Door, new(145, 4)]
        },
        new(36, 36.9f, "d9cda4", "dedcd4", Crest.Parapet, new(Light.Slider, "11", 2, 1.3f, .88f), new(Light.Slider, "11", 2, 1.3f, .88f), new(Light.Slider, "11", 2, 1.3f, .88f))
        {
            Course = Course.Belt, Trim = "9a4c3a", Storey = 2.55f, Dress = Finery.Pilasters, Aloft = Aloft.Washing | Aloft.Dish, Shops = [new(9), Stair, new(3)]
        },
        new(36.9f, 38, "a05640", "29211e", Crest.Tiles, new(Light.Gallery, "313", .82f, 1.75f, .42f), new(Light.Gallery, "313", .82f, 1.75f, .42f))
        {
            Brick = true, Course = Course.Belt, Trim = "b5705a", Dress = Finery.Struts | Finery.Attic, Aloft = Aloft.Panels, Tiles = "8f5040",
            Shops = [new(110, 21), Stair, new(116, 6)]
        },
        new(38.28f, 39.1f, "c75c32", "ebe6d9", Crest.Tiles, new(Light.Leaves, "11", 1.4f, 1.5f, .72f), new(Light.Leaves, "11", 1.4f, 1.5f, .68f))
        {
            Storey = 2.6f, Trim = "a84a2a", Aloft = Aloft.Shed | Aloft.Plants, Tiles = "5d4a44", Shops = [new(143), new(12, 20)]
        },
        new(39.1f, 40.3f, "9c4a36", "472a20", Crest.Tiles, new(Light.Leaves, "1111", .9f, 1.35f, .75f), new(Light.Twin, "111", 1.5f, 1.55f, .5f))
        {
            Brick = true, Course = Course.Carved, Trim = "54301f", Dress = Finery.Struts | Finery.Attic, Aloft = Aloft.Shed | Aloft.Flags, Board = 24,
            Shops = [new(10, 2, Canopy.Cream), new(139, 17), Stair, new(25, 24)]
        },
        new(40.3f, 41.4f, "e8e6de", "68402a", Crest.Tiles, new(Light.Leaves, "11111", .86f, 1.35f, .78f), new(Light.Leaves, "11111", .86f, 1.35f, .72f))
        {
            Course = Course.Belt, Trim = "dedace", Dress = Finery.Swags, Aloft = Aloft.Umbrellas | Aloft.Plants, Umbrella = ("4a9a3c", "4a9a3c"), Tiles = "87474c", Board = 5,
            Shops = [new(145, 17, Canopy.Sheet), new(126, Storefront.Own), new(139, 12, Canopy.Sheet)]
        },
        new(41.4f, 42, "e0b45a", "7a5230", Crest.Tiles, new(Light.Leaves, "111", .82f, 1.3f, .6f), new(Light.Leaves, "111", .82f, 1.35f, .5f), new(Light.Leaves, "111", .82f, 1.3f, .5f))
        {
            Course = Course.Belt, Trim = "f0ead8", Posts = "efe9da", Storey = 2.3f, Dress = Finery.Swags, Aloft = Aloft.Tank | Aloft.Dish, Tiles = "75453a", Shops = [new(139, 19, Canopy.Sheet), Stair]
        },
        new(42, 42.5f, "a43c2f", "332825", Crest.Tiles, new(Light.Leaves, "11", 1, 1.35f, .75f), new(Light.Leaves, "11", 1, 1.35f, .7f))
        {
            Trim = "8a3226", Storey = 2.55f, Aloft = Aloft.Plants, Tiles = "4f4643", Shops = [new(25, 0, Canopy.Sheet)]
        },
        new(42.5f, 43.5f, "84302a", "3b241d", Crest.Tiles, new(Light.Twin, "111", 1.5f, 1.5f, .6f), new(Light.Twin, "111", 1.5f, 1.5f, .55f))
        {
            Brick = true, Course = Course.Carved, Trim = "46291f", Storey = 2.8f, Dress = Finery.Struts, Aloft = Aloft.Shed | Aloft.Flags, Tiles = "834636",
            Shops = [Stair, new(145, 4), new(139, 1, Canopy.Red)], Side = [new(10, 2), new(7, 7, Canopy.Green)]
        }
    ];

    /// <summary>A narrow way out between two houses: the bearing of its middle, how wide it is between their corners, and how much
    /// the walls on its left and right, seen from the stupa, open for every metre it goes back.</summary>
    internal readonly record struct Passage(float Bearing, float Wide, float Left, float Right)
    {
        public float LeftEdge(float depth) => -Wide / 2 - Left * MathF.Max(0, depth - .14f);
        public float RightEdge(float depth) => Wide / 2 + Right * MathF.Max(0, depth - .14f);

        internal bool Contains(float x, float z, float margin)
        {
            var (sin, cos) = MathF.SinCos(Bearing);
            float depth = x * sin + z * cos - Fronts;
            float across = z * sin - x * cos;
            return depth >= -margin && depth <= Deep + margin &&
                across >= LeftEdge(depth) - margin && across <= RightEdge(depth) + margin;
        }
    }
    internal static readonly Passage[] Alleys = [.. Enumerable.Range(0, All.Length).Where(i => Next(i, -1) == Adjoining.Alley).Select(Between)];

    private static Passage Between(int house)
    {
        var (right, left) = (All[house], Neighbour(house, -1));
        float gap = (left.From - right.To) * BoudhaSquare.House;
        float Opens(SquareHouse h) => MathF.Tan((h.To - h.From) / 2 * BoudhaSquare.House + gap / 2);
        return new((left.From + right.To) / 2 * BoudhaSquare.House, 2 * Corner * MathF.Sin(gap / 2), Opens(left), Opens(right));
    }

    /// <summary>What one passes between the streets round the precinct and the square. On the main lane they sell to visitors,
    /// on the others to those who live there; the western one is quiet.</summary>
    internal static readonly Wayside[] Waysides =
    [
        new(0, 1, 3.15f, 5, new(72.9f, 83.4f, "b0603f", "ebe5d8", Crest.Tiles, new(Light.Leaves, "2112", .95f, 1.5f, .68f), new(Light.Leaves, "2112", .95f, 1.5f, .68f))
        {
            Brick = true, Blind = true, Course = Course.Belt, Trim = "d8ccb4", Dress = Finery.Struts, Aloft = Aloft.Tank | Aloft.Flags, Tiles = "8f4c3c",
            Shops = [new(145, 15, Canopy.Red), new(2, 28), Stair, new(25, 35, Canopy.Cream)], Side = [new(117, 34)]
        }),
        new(0, -1, 4.15f, 2.85f, new(72.9f, 82.8f, "dfb84c", "3c6a55", Crest.Parapet, new(Light.Band, "343", .74f, 1.4f, .8f), new(Light.Band, "343", .74f, 1.4f, .8f))
        {
            Blind = true, Course = Course.Belt, Trim = "efe6d0", Dress = Finery.Pots, Aloft = Aloft.Plants | Aloft.Washing,
            Shops = [new(118, 33, Canopy.Orange), new(139, 26, Canopy.Blue), Door, new(18, 32, Canopy.Sheet)]
        }),
        new(1, 1, 4.15f, 4.85f, new(72.45f, 82.4f, "c9d2bf", "7a4a2e", Crest.Parapet, new(Light.Slider, "111", 1.6f, 1.35f, .82f), new(Light.Slider, "111", 1.6f, 1.35f, .82f), new(Light.Slider, "111", 1.6f, 1.35f, .82f))
        {
            Blind = true, Course = Course.Belt, Trim = "a9785a", Storey = 2.75f, Dress = Finery.Balconies, Aloft = Aloft.Tank | Aloft.Panels | Aloft.Washing,
            Shops = [new(100), new(20, Storefront.Own, Canopy.Blue), Stair, new(104)], Side = [new(16)]
        }),
        new(1, -1, 4.15f, 4.85f, new(72.45f, 82.4f, "98493a", "e7e1d2", Crest.Mansard, new(Light.Leaves, "1111", 1, 1.5f, .7f), new(Light.Leaves, "1111", 1, 1.5f, .7f))
        {
            Brick = true, Blind = true, Course = Course.Carved, Trim = "5a3526", Dress = Finery.Struts, Aloft = Aloft.Plants, Tiles = "84463a",
            Shops = [new(143, 9, Canopy.Red), Shut, Stair, new(31)], Side = [new(118)]
        }),
        new(2, 1, 4.15f, 9.8f, new(72.35f, 82.4f, "dcae62", "533626", Crest.Tiles, new(Light.Framed, "11111", 1, 1.5f, .68f), new(Light.Framed, "11111", 1, 1.5f, .68f))
        {
            Blind = true, Course = Course.Tiles, Trim = "f0e6cf", Aloft = Aloft.Shed | Aloft.Plants, Tiles = "95503d",
            Shops = [new(113), new(107, Storefront.Own, Canopy.Green), Stair, new(7)], Side = [new(21, Storefront.Own, Canopy.Red), Door, new(27)]
        }),
        new(2, -1, 4.15f, 3.4f, new(71.5f, 80.9f, "a34f3a", "2a2624", Crest.Parapet, new(Light.Gallery, "33", .86f, 1.6f, .5f), new(Light.Leaves, "1111", .95f, 1.4f, .72f))
        {
            Brick = true, Blind = true, Course = Course.Carved, Trim = "3b2b24", Aloft = Aloft.Tank | Aloft.Flags, Shops = [new(139, 12), Shut, Stair, new(3, Storefront.Own, Canopy.Sheet)]
        }),
        new(3, 1, 4.15f, 5.85f, new(71.5f, 82.4f, "ddd8ca", "3f6f5c", Crest.Balusters, new(Light.Fan, "111", 2, 1.95f, .4f), new(Light.Fan, "111", 2, 1.95f, .4f))
        {
            Blind = true, Course = Course.Belt, Trim = "bfb9aa", Storey = 2.8f, Aloft = Aloft.Plants | Aloft.Dish, Shops = [Shut, Door, Shut, new(144)], Side = [new(20)]
        }),
        new(3, -1, 4.15f, 7.75f, new(73.2f, 82.4f, "a7573f", "35393c", Crest.Tiles, new(Light.Leaves, "2222", .8f, 1.4f, .74f), new(Light.Leaves, "2222", .8f, 1.4f, .7f))
        {
            Brick = true, Blind = true, Course = Course.Carved, Trim = "6d3b2c", Dress = Finery.Struts, Aloft = Aloft.Panels | Aloft.Flags, Tiles = "7f4637",
            Shops = [new(14, 14), Shut, Stair, Shut], Side = [new(27), Shut]
        })
    ];

    /// <summary>The house or the open ground on its left (-1) or right (1), seen from the stupa.</summary>
    internal static Adjoining Next(int house, int side)
    {
        var next = Neighbour(house, side);
        float gap = ((side < 0 ? next.From - All[house].To : All[house].From - next.To) + Houses) % Houses;
        // The monasteries, two houses wide, stand wall to wall with theirs.
        return gap is < .01f or > 1.5f ? Adjoining.House : gap < .5f ? Adjoining.Alley : gap > .9f && Lane(house, side) ? Adjoining.Lane : Adjoining.House;
    }

    private static bool Lane(int house, int side)
    {
        float edge = side < 0 ? All[house].To : All[house].From, quarter = Houses / 4f;
        return MathF.Abs(MathF.Abs(edge / quarter - MathF.Round(edge / quarter)) * quarter - .5f) < .01f;
    }

    private static SquareHouse Neighbour(int house, int side) => All[(house - side + All.Length) % All.Length];

    // Half of what the house beside this one takes of the ring, as an angle. A monastery stands where the list leaves a wide gap.
    private static float HalfBeside(int house, int side)
    {
        float edge = side < 0 ? All[house].To : All[house].From;
        foreach (float g in Gompas) if (MathF.Abs(MathF.Abs(edge - g) - 1) < .01f) return BoudhaSquare.House;
        var next = Neighbour(house, side);
        return MathF.Abs((side < 0 ? next.From : next.To) - edge) < .01f ? (next.To - next.From) / 2 * BoudhaSquare.House : .35f * BoudhaSquare.House;
    }

    /// <summary>How far a ledge stops short of that end of the front for every metre it stands out, so that it doesn't run into
    /// the house beside it, whose front is turned towards it.</summary>
    internal static float Turned(int house, int side)
    {
        if (Next(house, side) != Adjoining.House) return 0;
        var h = All[house];
        float turn = (h.To - h.From) / 2 * BoudhaSquare.House + HalfBeside(house, side);
        // One that stands back has its neighbour's side wall there. The neighbour has nothing but air.
        return h.Back > 0 ? MathF.Tan(turn) : Neighbour(house, side) is { Back: > 0 } next && (next.To == h.From || next.From == h.To) ? 0 : MathF.Tan(turn / 2);
    }

    /// <summary>Its corners touch the circle, or, for one that stands back, the side walls of its neighbours.</summary>
    internal static Plot Stand(int house)
    {
        var h = All[house];
        float half = (h.To - h.From) / 2 * BoudhaSquare.House, middle = (h.From + h.To) / 2 * BoudhaSquare.House;
        float Reach(int side)
        {
            float edge = Corner * MathF.Sin(half);
            if (h.Back == 0) return edge - .01f;
            var next = Neighbour(house, side);
            return edge + h.Back * MathF.Tan(half + (next.To - next.From) / 2 * BoudhaSquare.House) + .03f;
        }
        float left = Reach(-1), right = Reach(1), outwards = Corner * MathF.Cos(half) + h.Back, aside = (right - left) / 2;
        var (sin, cos) = MathF.SinCos(middle);
        // Seen from the stupa the right hand is towards the smaller numbers.
        return new(sin * outwards - cos * aside, cos * outwards + sin * aside, middle + MathF.PI, left + right, Deep - h.Back);
    }

    internal static Plot Stand(in Wayside w)
    {
        var (sin, cos) = MathF.SinCos(w.Lane * MathF.PI / 2);
        float along = (w.House.From + w.House.To) / 2, aside = w.Hand * w.Front;
        // The right hand of somebody who walks towards the stupa.
        float x = cos * aside, z = -sin * aside;
        return new(sin * along + x, cos * along + z, MathF.Atan2(-w.Hand * cos, w.Hand * sin), w.House.To - w.House.From, w.Deep);
    }
}

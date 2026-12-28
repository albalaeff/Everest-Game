using System;
using System.Collections.Generic;
using static Everest.Core.Kathmandu.BoudhaPlan;

namespace Everest.Core.Kathmandu;

/// <summary>What there is to stop at round the stupa.</summary>
internal enum PlaceKind { Lamps, Shrine, Figurines, ShopFront, Bench, Wheels }

/// <summary>A place where people stop: where the middle one stands, what they look at and how high that is, and how many
/// there is room for, side by side. On a bench they sit: there X and Z are the middle of the seat. Metres from the stupa's
/// middle, x east and z south.</summary>
internal readonly record struct Place(PlaceKind Kind, float X, float Z, float LookX, float LookZ, float LookHigh, int Room)
{
    /// <summary>From the middle of one of them to the middle of the next.</summary>
    internal const float Apart = .66f;

    /// <summary>Where each of them is, counted from the left as they look.</summary>
    internal (float X, float Z) Spot(int i)
    {
        float dx = LookX - X, dz = LookZ - Z, along = (i - (Room - 1) / 2f) * Apart / MathF.Sqrt(dx * dx + dz * dz);
        return (X - dz * along, Z + dx * along);
    }
}

/// <summary>What stands in the square and by the way in, apart from the stupa itself. It keeps off the path walked round, the
/// strip in front of the wheels and the lanes, and comes in groups with quiet paving between them. Where along the ring is
/// counted in houses from the south towards the east, as with the monasteries.</summary>
internal static class BoudhaSquare
{
    /// <summary>One house of the ring, as an angle.</summary>
    internal const float House = 2 * MathF.PI / Houses;

    /// <summary>The racks of butter lamps, one on each side of the way in and one by the main lane, and how far out they stand.</summary>
    internal static readonly float[] Racks = [21.09f, 22.91f, 43.09f];
    internal const float RackOut = 56.6f;

    /// <summary>The hut where lamps are lit for whoever asks, in front of a house that stands back for it.</summary>
    internal const float LampHut = 19.75f, LampHutOut = 57.1f;

    /// <summary>The room with the great wheel, next to the monastery: the wheel's axle, and its radius.</summary>
    internal const float WheelRoom = 25.85f, WheelRoomOut = 59.3f, GreatWheel = .8f;

    /// <summary>Tables of figures in front of the statue makers' shops.</summary>
    internal static readonly float[] Statues = [.95f, 26.75f, 42.55f];
    /// <summary>Tables of other goods along the busy stretches, with what the shop behind sells (BoudhaHouses, SquareTable.gd).</summary>
    internal static readonly (float At, string Sold)[] Goods =
    [
        (1.95f, "bowls"), (2.6f, "shawls"), (8.9f, "crafts"), (11.9f, "bowls"), (23.2f, "lamps"), (27.15f, "paper"), (30.8f, "masks"), (39.77f, "beads"),
        (40.55f, "masks"), (41.1f, "beads")
    ];
    /// <summary>How far out the tables' middles stand, how long they are and how high.</summary>
    internal const float TableOut = 56.95f, TableLong = 2, TableHigh = .84f;

    /// <summary>Benches stand where it is quiet, their backs to the houses.</summary>
    internal static readonly float[] Benches = [4, 15.95f, 16.32f, 28.15f, 28.5f, 35.3f, 35.75f];
    internal const float BenchOut = 55.9f, Seat = .45f;

    /// <summary>Inside the way in, against the north face of the first plinth: the shrine of Ajima, the bells, and niches with
    /// a figure each. All by their x.</summary>
    internal const float Ajima = -6.6f, AjimaDeep = 2.2f, Bells = 7.2f, BellsOut = .9f;
    internal static readonly float[] Niches = [-12.2f, -10.8f, -9.4f, -4.3f, -3, 3, 4.3f, 10.6f, 12, 13.4f];

    /// <summary>The corners of the wheel wall that have a figure in a niche. A corner is counted with the side before it.</summary>
    internal static readonly int[] Corners = [0, 3, 5, 7, 8, 10, 12, 15];
    /// <summary>The outer face of the piers on the corners, and how high the sills of these niches and the plinth's are.</summary>
    internal const float PierOut = 48.72f, NicheSill = 1.02f;

    /// <summary>Everywhere people stop, and what for. The wheels of the wall aren't here: they are all along it.</summary>
    internal static readonly Place[] Places = [.. Stops()];

    /// <summary>Where people talk with each other: the middle of each busy stretch along the houses, and how many stop there.</summary>
    internal static readonly (float X, float Z, int People)[] Gatherings = [.. Busy()];

    // Places with no more than so many houses between them are one stretch.
    private static IEnumerable<(float X, float Z, int People)> Busy(float apart = 1.6f)
    {
        var stops = Array.FindAll(Places, p => p.Kind != PlaceKind.Bench && p.X * p.X + p.Z * p.Z > KoraOut * KoraOut);
        float Slot(Place p) => (MathF.Atan2(p.X, p.Z) / House + Houses) % Houses;
        Array.Sort(stops, (a, b) => Slot(a).CompareTo(Slot(b)));
        for (int i = 0, from = 0; i < stops.Length; i++)
        {
            if (i + 1 < stops.Length && Slot(stops[i + 1]) - Slot(stops[i]) < apart) continue;
            var one = stops[from..(i + 1)];
            int people = 0;
            float x = 0, z = 0;
            foreach (var p in one) (people, x, z) = (people + p.Room, x + p.X * p.Room, z + p.Z * p.Room);
            yield return (x / people, z / people, people);
            from = i + 1;
        }
    }

    private static Place Facing(PlaceKind kind, float slot, float stand, float look, float high, int room)
    {
        var (sin, cos) = MathF.SinCos(slot * House);
        return new(kind, sin * stand, cos * stand, sin * look, cos * look, high, room);
    }

    private static IEnumerable<Place> Stops()
    {
        foreach (float at in Racks) yield return Facing(PlaceKind.Lamps, at, RackOut - .85f, RackOut, .95f, 3);
        yield return Facing(PlaceKind.Lamps, LampHut, LampHutOut - 1.85f, LampHutOut, .95f, 3);
        yield return Facing(PlaceKind.Wheels, WheelRoom, WheelRoomOut - GreatWheel - .5f, WheelRoomOut, 1.2f, 2);
        foreach (float at in Statues) yield return Facing(PlaceKind.Figurines, at, TableOut - 1.05f, TableOut, 1, 2);
        foreach (var (at, _) in Goods) yield return Facing(PlaceKind.ShopFront, at, TableOut - 1.05f, TableOut, .9f, 2);
        foreach (float at in Benches) yield return Facing(PlaceKind.Bench, at, BenchOut, 0, 20, 2);
        foreach (int corner in Corners) yield return Facing(PlaceKind.Figurines, (corner + .5f) * Houses / Sides, PierOut + .7f, PierOut - .1f, NicheSill + .25f, 1);
        float face = -Plinths[0].Out;
        yield return new(PlaceKind.Shrine, Ajima, face - AjimaDeep - .8f, Ajima, face - AjimaDeep + .3f, 1.3f, 3);
        yield return new(PlaceKind.Shrine, Bells, face - BellsOut - 1, Bells, face - BellsOut, 1.35f, 2);
        foreach (float x in Niches) yield return new(PlaceKind.Figurines, x, face - .9f, x, face + .1f, NicheSill + .25f, 1);
    }
}

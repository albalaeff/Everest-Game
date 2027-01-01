using System;
using System.Numerics;

namespace Everest.Core.Kathmandu;

internal enum Neighbour { Annex, GuestHouse, Balcony, Loggia, Garden, Clinic, Laphing, Workshop, Grocer, Terrace, Lodge, Yard }

/// <summary>Metres east and south of Boudha. Front is the outside of the
/// masonry. Balconies, reveals, downpipes and shop steps project from here.</summary>
internal readonly record struct ShechenPlot(Neighbour Kind, Lot Site);

internal static class ShechenPlots
{
    private static ShechenPlot Facing(Neighbour kind, Vector2 front, Vector2 normal, float width, float depth)
    {
        var centre = front - normal * (depth * .5f);
        return new(kind, new(centre.X, centre.Y, width / 2, depth / 2, MathF.Atan2(normal.X, normal.Y), 0));
    }

    // The last alley is oblique to the court. Keep the two facades behind
    // the walls, with space for a planted strip, and step back at the elbow.
    internal static ShechenPlot[] Bend(Vector2 garden, Vector2 corner)
    {
        var east = Vector2.Normalize(corner - garden);
        var south = new Vector2(-east.Y, east.X);
        return [
            Facing(Neighbour.Annex, garden + east * 16.4f - south * 6.3f, south, 14.8f, 7.6f),
            Facing(Neighbour.GuestHouse, garden + east * 13.8f + south * 6.4f, -south, 9.6f, 7.8f),
            Facing(Neighbour.Balcony, corner + east * 5.45f - south * 5.25f, -east, 9, 7.7f),
            Facing(Neighbour.Loggia, corner + east * 4.5f - south * 17.7f, -east, 11.6f, 8.8f)
        ];
    }

    // Preserve the open lawn on the west and the canopy south of the turn.
    internal static ShechenPlot[] Garden(Vector2 door, Vector2 outward)
    {
        var right = new Vector2(outward.Y, -outward.X);
        return [
            Facing(Neighbour.Garden, door + outward * 54 - right * 15, right, 14, 11),
            Facing(Neighbour.Terrace, door + outward * 85 - right * 10, -outward, 10, 8)
        ];
    }

    // The shop pair shares a corner. Its projecting signs face across the lane.
    internal static ShechenPlot[] Shops(Vector2[] path)
    {
        ShechenPlot Shop(Neighbour kind, int i, float t, float setback, float width, float depth)
        {
            var a = path[i-1];
            var b = path[i];
            var d = Vector2.Normalize(b - a);
            var face = new Vector2(d.Y, -d.X) * MathF.Sign(setback);
            return Facing(kind, Vector2.Lerp(a, b, t) - face * MathF.Abs(setback), face, width, depth);
        }
        return [
            Shop(Neighbour.Workshop, 4, .47f, -2.95f, 8.1f, 6.2f),
            Shop(Neighbour.Terrace, 5, .53f, 3.68f, 10.5f, 7),
            Shop(Neighbour.Grocer, 7, .53f, -3.45f, 7.6f, 6.5f),
            Shop(Neighbour.Clinic, 8, .48f, 3.44f, 9.4f, 7),
            Shop(Neighbour.Laphing, 8, .53f, -3.42f, 8.4f, 6.8f),
            Shop(Neighbour.Loggia, 10, .62f, -3.25f, 7.6f, 5.8f),
            Shop(Neighbour.Lodge, 10, .43f, 3.24f, 7.1f, 6.65f),
            Shop(Neighbour.Yard, 11, .57f, -4.35f, 6.1f, 4.3f),
            Shop(Neighbour.Balcony, 12, .21f, 2.85f, 8.5f, 6.7f),
            Shop(Neighbour.Workshop, 12, .56f, -2.72f, 9.2f, 6.9f),
            Shop(Neighbour.Terrace, 13, .39f, -2.92f, 8.4f, 7.4f),
            Shop(Neighbour.Grocer, 14, .51f, -2.78f, 7.3f, 6.2f)
        ];
    }
}

using Godot;
using System;
using System.Linq;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>North-up guide in HUD units. A vignette can sit off the road, but
/// its tether, route, and second pick target always use the actual arrival point.</summary>
internal sealed class CityGuide(float width)
{
    internal const float Sidebar = 300;
    internal readonly float Scale = Math.Clamp((width - Sidebar) / 1760, .455f, .50f);
    internal Vector2 At(Vector3 p) => new((width + Sidebar) / 2 + p.X * Scale, 391 + p.Z * Scale);

    internal readonly record struct Landmark(string Title, string Detail, string Hint, int X, int Y, int Width);
    // Offsets are print layout only. The existing destination order is also
    // the keyboard order, including the three outfitters at their shop doors.
    internal static Landmark Entry(int i) => i switch
    {
        0 => new("Thamel", "Khumbu Alpine", "Red stripes under brick arches", 2,-58,86),
        1 => new("Maitidevi", "Summit Oxygen", "Blue awning on the north side", -20,-57,93),
        2 => new("Ason", "Ason Provisions", "Green stripes east of the junction", 30,-57,70),
        3 => new("Durbar Square", "Palace square", "Double roofs and a brick plaza", -48,57,113),
        4 => new("Boudha Stupa", "Boudhanath", "South lane to the pilgrim path", 48,-57,111),
        5 => new("Ratna Park", "Garden", "A grove beside the old town", 68,1,94),
        6 => new("Airport", "Tribhuvan Airport", "Pickup outside the arrivals hall", 37,-61,78),
        7 => new("Indra Chowk", "Cloth market", "Follow the bend past the stalls", -71,-38,103),
        8 => new("New Road", "Shopping street", "Arcades east of the square", -26,57,84),
        9 => new("Dharahara", "Sundhara", "Look west for the white tower", 29,70,87),
        10 => new("Singha Durbar", "Government palace", "View the columns from the gate", 26,63,112),
        11 => new("Lazimpat", "Garden quarter", "Twin pavilions behind the trees", 12,-58,86),
        12 => new("Baluwatar", "Residential quarter", "White terraces with blue trim", 9,-58,91),
        13 => new("Swayambhu", "Swayambhunath", "Climb the east stair on foot", -16,-65,104),
        14 => new("Pashupatinath", "West bank", "Golden roofs beside the river", -67,-26,111),
        15 => new("Patan", "Krishna Mandir", "Stone spires above the square", 0,41,79),
        16 => new("Baneshwor", "Commercial district", "Glass towers at the junction", -34,61,96),
        17 => new("Bhaktapur", "Bhaktapur outskirts", "Low houses past Baneshwor", 34,55,94),
        18 => new("Shechen Monastery", "North of Boudha", "Follow the lane on foot to the gate", -94,2,156),
        _ => throw new ArgumentOutOfRangeException(nameof(i))
    };

    internal Rect2 Picture(int i)
    {
        var e = Entry(i);
        Vector2 size = new(e.Width, 72);
        return new(At(Places[i].Point) + new Vector2(e.X, e.Y) - size / 2, size);
    }

    internal int Pick(Vector2 mouse)
    {
        for (int i = 0; i < Places.Length; i++)
            if (At(Places[i].Point).DistanceSquaredTo(mouse) < 100) return i;
        for (int i = 0; i < Places.Length; i++)
            if (Picture(i).HasPoint(mouse)) return i;
        return -1;
    }

    internal static int[] Nearby(Vector3 player) => Enumerable.Range(0, Places.Length)
        .OrderBy(i => Places[i].Point.DistanceSquaredTo(player with { Y = 0 })).Take(3).ToArray();

    internal static float Length(Vector3[] path)
    {
        float distance = 0;
        for (int i = 1; i < path.Length; ++i) distance += path[i-1].DistanceTo(path[i]);
        return distance;
    }
}

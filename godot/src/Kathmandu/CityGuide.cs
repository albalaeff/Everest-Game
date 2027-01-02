using Godot;
using System;
using System.Linq;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>The two maps share the same plan. Pictures represent physical
/// sites, while Streets.Places holds the separate public arrival points.</summary>
internal sealed partial class CityGuide(float width, CityGuide.Sites sites)
{
    internal const float Sidebar = 300;
    internal readonly float Scale = Math.Clamp((width - Sidebar) / 1760, .455f, .50f);
    internal Vector2 At(Vector3 p) => new((width + Sidebar) / 2 + p.X * Scale, 400 + p.Z * Scale);

    internal readonly record struct Sites(Vector3 Tower, Vector3 Palace, Vector3 GardenHouse,
        Vector3 Duplex, Vector3 Hill, Vector3 Pashupati, Vector3 Krishna)
    {
        internal int[] Nearby(Vector3 player)
        {
            var sites = this;
            player.Y = 0;
            return Enumerable.Range(0, Places.Length)
                .OrderBy(i => sites.Centre(i).DistanceSquaredTo(player)).Take(3).ToArray();
        }

        internal Vector3 Centre(int i)
        {
            switch (i)
            {
                case 0 or 1 or 2:
                    var shop = Shops[i];
                    // Landmarks.Outfitter has an eight-metre-deep shop behind the door.
                    return shop.Door - Vector3.Back.Rotated(Vector3.Up, shop.Yaw) * 4;
                case 3: return Durbar + P(-20,-17); // double pagoda in Valley.Monuments
                case 4: return Stupa;
                case 5: return Park;
                case 6: return P(677,150); // floor of ArrivalBay, east of the pickup
                case 9: return Tower;
                case 10: return Palace;
                case 11: return GardenHouse;
                case 12: return Duplex;
                case 13: return Hill;
                case 14: return Pashupati;
                case 15: return Krishna;
                case 18: return Shechen.Site.Point(0,-11); // Roof centre behind the hall threshold.
                // Street and district destinations have no single building.
                default: return Places[i].Point;
            }
        }
    }

    // The route still ends at the street gate. Once inside, keep it
    // from pointing the visitor back out through the courtyard.
    internal static bool AtShechen(int destination, Vector3 player)
    {
        if (Places[destination].Point != ShechenGate) return false;
        var p = new System.Numerics.Vector2(player.X - Stupa.X, player.Z - Stupa.Z);
        if (ShechenPlan.WalkLevel(p) > 0) return true;
        var garden = ShechenPlan.Local(p);
        return garden.Y is >= ShechenPlan.LowerFoot and <= 73 && garden.X is >= -7 and <= 6.8f;
    }

    internal enum Side { Above, Below, Left, Right }
    internal readonly record struct Landmark(string Title, string Detail, string Hint,
        int PrintWidth, int LabelWidth, Side Caption = Side.Below);
    // Only type and print size vary. In the market the small adjacent
    // pictures share the available space with labels on alternating sides.
    internal static Landmark Entry(int i) => i switch
    {
        0 => new("Thamel", "Khumbu Alpine", "Red stripes under brick arches", 58,82,Side.Above),
        1 => new("Maitidevi", "Summit Oxygen", "Blue awning on the north side", 54,92,Side.Above),
        2 => new("Ason", "Ason Provisions", "Green stripes east of the junction", 34,58,Side.Above),
        3 => new("Durbar Square", "Palace square", "Double roofs and a brick plaza", 50,116),
        4 => new("Boudha Stupa", "Boudhanath", "South lane to the pilgrim path", 48,114,Side.Left),
        5 => new("Ratna Park", "Garden", "A grove beside the old town", 30,94,Side.Right),
        6 => new("Airport", "Tribhuvan Airport", "Pickup outside the arrivals hall", 58,78),
        7 => new("Indra Chowk", "Cloth market", "Follow the bend past the stalls", 32,104,Side.Left),
        8 => new("New Road", "Shopping street", "Arcades east of the square", 31,86,Side.Right),
        9 => new("Dharahara", "Sundhara", "Look west for the white tower", 32,89),
        10 => new("Singha Durbar", "Government palace", "View the columns from the gate", 64,116),
        11 => new("Lazimpat", "Garden quarter", "Twin pavilions behind the trees", 58,86,Side.Above),
        12 => new("Baluwatar", "Residential quarter", "White terraces with blue trim", 56,91,Side.Above),
        13 => new("Swayambhu", "Swayambhunath", "Climb the east stair on foot", 58,104,Side.Above),
        14 => new("Pashupatinath", "West bank", "Golden roofs beside the river", 53,114),
        15 => new("Patan", "Krishna Mandir", "Stone spires above the square", 61,74),
        16 => new("Baneshwor", "Commercial district", "Glass towers at the junction", 55,98),
        17 => new("Bhaktapur", "Bhaktapur outskirts", "Low houses past Baneshwor", 56,96),
        18 => new("Shechen Monastery", "North of Boudha", "Follow the lane on foot to the gate", 68,156,Side.Left),
        _ => throw new ArgumentOutOfRangeException(nameof(i))
    };

    internal Rect2 Picture(int i)
    {
        float w = Entry(i).PrintWidth;
        // Ason and Ratna Park are only 66 m apart across the plan.
        if (i is 2 or 5) w *= Scale / .50f;
        Vector2 size = new(w, w*5/6f);
        return new(At(sites.Centre(i)) - size/2, size);
    }

    internal Rect2 Label(int i)
    {
        var r = Picture(i);
        var e = Entry(i);
        Vector2 size = new(e.LabelWidth, 22);
        var gap = (r.Size + size)/2 + Vector2.One*2;
        var offset = e.Caption switch
        {
            Side.Left when i == 4 => Vector2.Left*(gap.X + 24), // clear the ring road
            Side.Left => Vector2.Left*gap.X + (i == 7 ? Vector2.Up*10 : Vector2.Zero),
            Side.Right => Vector2.Right*gap.X,
            Side.Above => Vector2.Up*gap.Y,
            _ => Vector2.Down*gap.Y
        };
        return new(r.GetCenter() + offset - size/2, size);
    }

    internal int Pick(Vector2 mouse)
    {
        for (int i = 0; i < Places.Length; i++)
            if (Picture(i).HasPoint(mouse) || Label(i).HasPoint(mouse)) return i;
        for (int i = 0; i < Places.Length; i++)
            if (At(Places[i].Point).DistanceSquaredTo(mouse) < 64) return i;
        return -1;
    }

    internal static float Length(Vector3[] path)
    {
        float distance = 0;
        for (int i = 1; i < path.Length; ++i) distance += path[i-1].DistanceTo(path[i]);
        return distance;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Everest.Kathmandu;

/// <summary>One kind of vehicle as tools/fleet models it: its meshes in metres above the road, facing -z,
/// where its axles, steering and seats are, and the paints and plates it comes in.</summary>
internal sealed class FleetKind
{
    // Widths leave out the mirrors. Plates: r private, b for hire, g electric. Reach is where the model steps down.
    private static readonly Dictionary<string, (float Wide, float Tall, char Plate, float Reach, string Paints)> Makes = new()
    {
        ["Rank"] = (1.48f, 1.44f, 'b', 40, "ece4cf f0f0eb dddcd2 cac8b9"),
        ["Kite"] = (1.52f, 1.50f, 'r', 40, "556776 b1bdc5 a74138 d9d9d4 34383f"),
        ["Crest"] = (1.80f, 1.64f, 'r', 40, "e4e4e0 9aa0a4 23272d 8d2a24 3b5069 4b5054"),
        ["Volt"] = (1.88f, 1.62f, 'g', 40, "cfd8da 5b7f86 2e3338 d9d6cc 6f8096"),
        ["Ridge"] = (1.86f, 1.88f, 'r', 40, "e2e1da 747b82 2c3a33 a45239 3a3d42"),
        ["Local"] = (1.72f, 2.00f, 'b', 44, "e4e2d6 d0d5da c9ced0 dcd3bd"),
        ["Tempo"] = (1.52f, 1.90f, 'b', 40, "f1f0e5 e6e8dc"),
        ["Bus"] = (2.44f, 3.05f, 'b', 60, "e8e6dc 117472 2d6aa0 b5452c"),
        ["Freight"] = (2.44f, 2.75f, 'b', 60, "b8452c 2c5f8f c98a2a 2f6b4a"),
        ["Moto"] = (.72f, 1.10f, 'r', 30, "1c1e22 a3201f 1f3f7a 3a3d42 7d1f1d 2b2d31"),
        ["Scooter"] = (.68f, 1.10f, 'r', 30, "c9c6bc 1f5f7a 7d1f2c 2f3338 b9bcc0 c98f2a"),
        ["Roadster"] = (.58f, 1.10f, 'r', 26, "17181a"),
        ["Trishaw"] = (1.10f, 1.82f, 'b', 32, "2b7d5a 1d4f86 e3b43a 9c2430 e9e2d0"),
        ["Thela"] = (1.02f, .95f, 'r', 30, "2f6f86 8c3a2b 3b6b46 c8892a")
    };

    internal readonly string Name;
    internal readonly Dictionary<string, CityFleet.Part> Parts;
    internal readonly Dictionary<string, Vector3> Places = [];
    /// <summary>Wheel centres, the front ones first and left before right.</summary>
    internal readonly Vector3[] Hubs;
    internal readonly float Radius, Wheelbase, Middle, Track, Length, Centre, Wide, Tall, Reach;
    internal readonly Color[] Paints;
    /// <summary>The middles of its headlamps and its tail lamps.</summary>
    internal readonly Vector3[] Heads, Tails;
    private readonly char _plate;

    internal bool Bike => Hubs.Length == 2;
    /// <summary>Goes by its rider's legs.</summary>
    internal bool Pedalled => Places.ContainsKey("Pedals");
    /// <summary>Whoever is aboard sits out in the open.</summary>
    internal bool Open => Bike || Pedalled;
    internal bool Long => Length > 6;
    /// <summary>Drives on electricity, with no engine to hear.</summary>
    internal bool Silent => Name is "Volt" or "Tempo";
    /// <summary>A diesel's low beat.</summary>
    internal bool Heavy => Name is "Local" or "Bus" or "Freight" or "Ridge";

    internal FleetKind(string name)
    {
        Name = name;
        Parts = CityFleet.Load(name, Places);
        Hubs = [.. Places.Where(p => p.Key.StartsWith("Hub", StringComparison.Ordinal)).Select(p => p.Value).OrderBy(p => p.Z).ThenBy(p => p.X)];
        Radius = Hubs[0].Y;
        float front = Hubs[0].Z, rear = Hubs[^1].Z;
        (Wheelbase, Middle, Track) = (rear - front, (rear + front) / 2, Hubs.Max(h => h.X));
        var box = Parts["Distance"].Mesh.GetAabb();
        (Length, Centre) = (box.Size.Z, box.GetCenter().Z);
        (Wide, Tall, _plate, Reach, var paints) = Makes[name];
        (Heads, Tails) = (Lamps(Parts, 8), Lamps(Parts, 9));
        Paints = [.. paints.Split(' ').Select(hex => new Color(hex))];
    }

    /// <summary>Where a model's lamps are, from what its surfaces are made of (kit.py's STUFF: 8 a bulb, 9 a tail lens).</summary>
    internal static Vector3[] Lamps(Dictionary<string, CityFleet.Part> parts, int stuff)
    {
        var found = new Dictionary<int, (Vector3 Sum, int Count)>();
        foreach (string name in new[] { "Body", "Fork" })
        {
            if (!parts.TryGetValue(name, out var part)) continue;
            var arrays = part.Mesh.SurfaceGetArrays(0);
            var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var made = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            for (int i = 0; i < points.Length; i++)
            {
                if (Mathf.RoundToInt(made[i].X) != stuff) continue;
                int side = MathF.Abs(points[i].X) < .13f ? 0 : MathF.Sign(points[i].X);
                var (sum, count) = found.GetValueOrDefault(side);
                found[side] = (sum + points[i] + part.Origin, count + 1);
            }
        }
        // A strip right across the tail counts as its two ends.
        if (found.Count == 3) found.Remove(0);
        return [.. found.OrderBy(f => f.Key).Select(f => f.Value.Sum / f.Value.Count)];
    }

    /// <summary>The row of this one's number plate in vehicles/Prints.png.</summary>
    internal int Plate(int serial) => _plate switch { 'r' => serial * 5 % 6, 'b' => 6 + serial * 5 % 6, _ => 12 + serial % 3 };

    /// <summary>A left-hand wheel is the right-hand one turned about.</summary>
    internal static Basis Facing(Vector3 hub) => hub.X < -.01f ? new Basis(Vector3.Up, Mathf.Pi) : Basis.Identity;

    /// <summary>The fork, its lamp and bars turned about the steering head.</summary>
    internal Transform3D Turned(float steer)
    {
        var foot = Places["Steer"];
        var turn = new Basis(foot.DirectionTo(Places["SteerTop"]), steer);
        return new(turn, foot - turn * foot);
    }

    /// <summary>Cranks and pedals after a part of a turn forwards. At none of it the left one is down.</summary>
    internal Transform3D Cranked(float turn)
    {
        var axle = Places["Pedals"];
        var spin = new Basis(Vector3.Left, turn * Mathf.Tau);
        return new(spin, axle - spin * axle);
    }

    /// <summary>A solid the size of the body, a hand's breadth off the road.</summary>
    internal CollisionShape3D Solid(float tall = 0)
    {
        tall = tall > 0 ? tall : Tall;
        return new() { Position = new(0, .1f + (tall - .1f) / 2, Centre), Shape = new BoxShape3D { Size = new(Wide, tall - .1f, Length) } };
    }
}

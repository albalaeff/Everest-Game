using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

internal record Shop(string Name, Vector3 Door, float Yaw, int[] Stock)
{
    internal Vector3 Inside => Door - Vector3.Back.Rotated(Vector3.Up, Yaw) * 3;
}

internal readonly record struct Street(Vector3 A, Vector3 B, float Width)
{
    public float Length => A.DistanceTo(B);
    public Vector3 Dir => A.DirectionTo(B);
    public Vector3 Nearest(Vector3 p) => A + Dir * Mathf.Clamp((p - A).Dot(Dir), 0, Length);
    public float Distance(Vector3 p) => p.DistanceTo(Nearest(p));
}

/// <summary>Compressed street plan, metres, north is -Z. Junctions are shared by navigation,
/// street construction and the traffic circuits. Smaller alleys have no motor traffic.</summary>
internal static partial class Streets
{
    internal static Vector3 P(float x, float z) => new(x, 0, z);
    internal static readonly Vector3 Car = P(648, 153), Desk = P(676, 150),
        Airport = P(640, 150), Gate = P(551, 150), Bridge = P(520, 42), Gaushala = P(418, 12),
        Chabahil = P(450, -253), Boudha = P(618, -308), Stupa = P(619, -400),
        Maitidevi = P(175, -44), Dillibazar = P(0, -44), Ratna = P(-315, -63),
        Kanti = P(-294, -224), Thamel = P(-469, -246), North = P(-469, -370),
        Ason = P(-472, -62), Durbar = P(-611, 58), NewRoad = P(-330, 73),
        Baneshwor = P(270, 246), Koteshwor = P(517, 359), Maitighar = P(-173, 201),
        South = P(-352, 250), Naxal = P(48, -283), Park = P(-372, -2);
    // Keep the 65 m shop run on its surveyed game axis. Turn around the north
    // side of the palace instead of cutting through the west-facing gate.
    internal static readonly Vector3 Makhan = Durbar + P(0, -42),
        Indra = Ason + Ason.DirectionTo(Durbar) * 65,
        Chittadhar = P(-582, -122);
    internal static readonly Shop[] Shops =
    [
        new("Khumbu Alpine",P(-475,-292),Mathf.Pi/2,[0,1]),
        new("Summit Oxygen",P(99,-52),0,[2]),
        new("Ason Provisions",P(-438,-55),Mathf.Pi,[3,4])
    ];
    internal static readonly Vector3 ShechenGate = Shechen.Site.Point(0, ShechenPlan.StreetGate);
    internal static readonly (string Name, Vector3 Point)[] Places =
    [
        ("Thamel  /  Khumbu Alpine",Shops[0].Door), ("Maitidevi  /  Summit Oxygen",Shops[1].Door),
        ("Ason  /  Provisions",Shops[2].Door), ("Durbar Square",Durbar), ("Boudha Stupa",Stupa + P(0, BoudhaPlan.Kora)),
        ("Ratna Park",Park), ("Tribhuvan Airport",Airport),
        // Drop the route at a public approach, clear of plinths and compound walls.
        ("Indra Chowk",Indra), ("New Road",NewRoad.Lerp(Durbar,.32f)),
        ("Dharahara  /  Sundhara",P(-335,130)), ("Singha Durbar",P(-90,80)),
        ("Lazimpat",P(-292,-316)), ("Baluwatar",P(-35,-338)),
        ("Swayambhunath  /  East stair",P(-667,-154)), ("Pashupatinath  /  West",P(440,-106)),
        ("Patan  /  Krishna Mandir",P(-42,390)), ("Baneshwor",Baneshwor),
        ("Bhaktapur  /  Outskirts",Koteshwor.Lerp(Baneshwor,.12f)),
        ("Shechen Monastery",ShechenGate)
    ];
    // The way round the houses that ring the stupa, east about.
    internal static readonly Vector3[] BoudhaRing =
    [
        Boudha, Stupa + P(60, 74), Stupa + P(88, 30), Stupa + P(88, -36), Stupa + P(37, -88),
        Stupa + P(-37, -88), Stupa + P(-88, -36), Stupa + P(-88, 30), Stupa + P(-60, 74), Boudha
    ];
    internal static readonly List<Street> Roads = [];
    internal static readonly Street[] Footpaths, Ways;
    private static readonly Street[] _outsideSquare;

    static Streets()
    {
        void Link(float width, params Vector3[] points)
        {
            for (int i = 1; i < points.Length; i++)
                Roads.Add(new(points[i - 1], points[i], width));
        }
        Link(12, P(665, 150), Airport, Gate, Bridge, Gaushala, Chabahil, Boudha, P(674, -225), P(610, -99), Gaushala);
        Link(12, Gaushala, Maitidevi, Dillibazar, Ratna, Kanti, Naxal, Chabahil);
        Link(13, Gate, Koteshwor, Baneshwor, Maitighar, South, NewRoad, Ratna);
        Link(10, Naxal, Dillibazar, Maitighar, NewRoad);
        Link(10, Maitidevi, Baneshwor);
        Link(9, Kanti, Thamel, Ason, Ratna);
        Link(7, Thamel, North, P(-287, -356), Kanti);
        Link(7, North, P(-624, -324), P(-642, -176), Chittadhar, Ason, Indra);
        Link(6, Indra, Makhan, Durbar);
        Link(7, Durbar, P(-583, 203), South);
        Link(8, Thamel, Chittadhar, Makhan);
        Link(8, Durbar, NewRoad);
        // Two short approaches complete the six-way Asan junction.
        Link(4, Ason, Ason + P(27, -17));
        Link(4, Ason, Ason + P(21, 28));
        // Round the houses that ring the stupa, with the four lanes to its square between them.
        Link(7, BoudhaRing);
        Link(8, Naxal, P(251, -349), Chabahil);
        Link(7, P(251, -349), Maitidevi);
        Link(7, P(-287, -356), P(-107, -395), Naxal);
        Link(7, Baneshwor, P(387, 149), Gaushala);
        Link(8, South, P(-61, 371), P(181, 366), Baneshwor);
        Link(7, Maitighar, P(-61, 371));
        Link(7, P(-107, -395), P(-148, -147), Ratna);
        Link(7, P(-148, -147), Dillibazar);
        Link(7, Dillibazar, P(113, 81), Baneshwor);
        Link(7, P(113, 81), Maitidevi);
        Link(7, P(387, 149), Gate);

        // Split the north edge only for directions. Its midpoint is the walk
        // to Shechen, but the road geometry and traffic junctions stay intact.
        var approach = ShechenPlan.Approach;
        var exit = Shechen.Site.World(approach[0]);
        var streets = new List<Street>(Roads);
        int edge = streets.FindIndex(r => r.A == BoudhaRing[4] && r.B == BoudhaRing[5]);
        var north = streets[edge];
        streets[edge] = north with { B = exit };
        streets.Add(north with { A = exit });
        var walks = new List<Street>();
        for (int i = 1; i < approach.Length; i++)
        {
            var end = Shechen.Site.World(approach[i]);
            walks.Add(new(Shechen.Site.World(approach[i - 1]), end, 2 * Shechen.Site.HalfWidth(i)));
            if (end == ShechenGate) break;
        }
        _outsideSquare = [.. streets, .. walks];

        // Connect both halves of the kora at exact shared endpoints. A walker
        // on the square can leave by the north opening without crossing the wall.
        var south = Stupa + P(0, BoudhaPlan.Kora);
        var opening = Stupa - P(0, BoudhaPlan.Kora);
        walks.Add(new(Boudha, south, 2 * BoudhaPlan.Lane));
        walks.Add(new(opening, exit, 2 * BoudhaPlan.Lane));
        foreach (int side in new[] { -1, 1 })
        {
            var previous = south;
            for (int i = 1; i <= BoudhaPlan.Sides; i++)
            {
                float angle = side * i * Mathf.Pi / BoudhaPlan.Sides;
                var next = i == BoudhaPlan.Sides ? opening :
                    Stupa + P(Mathf.Sin(angle), Mathf.Cos(angle)) * BoudhaPlan.Kora;
                walks.Add(new(previous, next, BoudhaPlan.KoraOut - BoudhaPlan.KoraIn));
                previous = next;
            }
        }
        Footpaths = [.. walks];
        Ways = [.. streets, .. walks];
    }

    // Insert the two projections into the graph so a marker halfway down a block
    // doesn't make the driver double back via the far end of that street.
    internal static Vector3[] Guide(Vector3 from, Vector3 to)
    {
        from.Y = to.Y = 0;
        // Parts of the ring road are closer to the stupa than the lane ends.
        // Only use the kora when a trip starts or ends on the square or its lanes.
        static bool OnSquare(Vector3 p) => BoudhaPlan.OnSquare(p.X - Stupa.X, p.Z - Stupa.Z);
        var ways = OnSquare(from) || OnSquare(to) ? Ways : _outsideSquare;
        var begin = ways.MinBy(r => r.Distance(from));
        var end = ways.MinBy(r => r.Distance(to));
        var start = begin.Nearest(from);
        var target = end.Nearest(to);
        if (begin == end) return [from, start, target, to];
        var distances = new Dictionary<Vector3, float> { [start] = 0 };
        var prev = new Dictionary<Vector3, Vector3>();
        var queue = new PriorityQueue<Vector3, float>();
        queue.Enqueue(start, 0);
        void Visit(Vector3 a, Vector3 b)
        {
            float cost = distances[a] + a.DistanceTo(b);
            if (cost >= distances.GetValueOrDefault(b, float.MaxValue)) return;
            prev[b] = a;
            distances[b] = cost;
            queue.Enqueue(b, cost);
        }
        while (queue.TryDequeue(out var a, out float cost))
        {
            if (a == target) break;
            if (cost > distances[a]) continue;
            if (a == start) { Visit(a, begin.A); Visit(a, begin.B); }
            if (a == end.A || a == end.B) Visit(a, target);
            foreach (var road in ways)
            {
                if (a == road.A) Visit(a, road.B);
                if (a == road.B) Visit(a, road.A);
            }
        }
        var result = new List<Vector3> { to, target };
        while (prev.TryGetValue(target, out var next)) result.Add(target = next);
        result.Add(from);
        result.Reverse();
        return result.ToArray();
    }
}

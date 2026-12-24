using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Traffic;
using Godot;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

/// <summary>Who may drive where: the rules of the road for the plan in Streets.cs.</summary>
internal static partial class Streets
{
    internal static Flat Plan(Vector3 p) => new(p.X, p.Z);

    // The big junctions, each with a policeman on his drum by day.
    internal static readonly Vector3[] Chowks = [Ratna, Maitighar, Baneshwor, Gaushala, Chabahil, Dillibazar, Naxal, NewRoad, Maitidevi];

    // Where bus lines end: the old bus park, and the ring road's.
    internal static readonly Vector3[] Terminals = [Ratna, Chabahil, Koteshwor, Gaushala, South, Kanti];

    // The ring round the Boudha stupa runs the way the pilgrims walk, clockwise. The short cut from Ratna Park is one-way too.
    private static readonly (Vector3 A, Vector3 B)[] OneWays =
    [
        (Boudha, P(543, -435)), (P(543, -435), P(662, -467)), (P(662, -467), P(690, -395)), (P(690, -395), Boudha),
        (Ratna, P(-148, -147)), (P(-148, -147), Dillibazar)
    ];

    // The old town between Thamel and the palace. Cars can't get in.
    private static readonly Vector3[] Lanes = [North, P(-624, -324), P(-642, -176), Chittadhar, Makhan, Durbar];

    private static RoadUse? Use(Street r)
    {
        // Asan and the cloth market belong to those on foot, the shrine closes the lane from Thamel, and only the
        // rank's taxis go up to the terminal.
        if (r.A == Ason || r.B == Ason || r.A == Indra || r.A == Thamel && r.B == Chittadhar || r.A.X > 600 && r.A.Z == 150 || r.A == Airport) return null;
        for (int i = 1; i < Lanes.Length; i++)
            if (r.A == Lanes[i - 1] && r.B == Lanes[i]) return RoadUse.Lane;
        return r.Width >= 12 ? RoadUse.Main : RoadUse.Street;
    }

    internal static RoadMap TrafficMap()
    {
        var links = new List<Link>();
        foreach (var r in Roads)
        {
            if (Use(r) is not { } use) continue;
            bool there = Array.IndexOf(OneWays, (r.A, r.B)) >= 0, back = Array.IndexOf(OneWays, (r.B, r.A)) >= 0;
            links.Add(back ? new(Plan(r.B), Plan(r.A), r.Width, use, true) : new(Plan(r.A), Plan(r.B), r.Width, use, there));
        }
        return new RoadMap(links, Chowks.Select(Plan));
    }

    /// <summary>How busy a neighbourhood is. The bazaars and the bus park draw everybody, the outskirts few.</summary>
    internal static float Busy(Flat p)
    {
        float pull = .75f;
        foreach (var (at, reach, more) in new[] { (Ratna, 230f, 1.1f), (Kanti, 170f, .7f), (NewRoad, 170f, .8f), (Thamel, 150f, .5f), (Chabahil, 170f, .7f), (Gaushala, 170f, .6f), (Dillibazar, 170f, .5f), (Baneshwor, 170f, .6f), (Maitighar, 150f, .5f), (Boudha, 140f, .5f) })
            pull += more * Math.Max(0, 1 - Flat.Distance(p, Plan(at)) / reach);
        return pull;
    }
}

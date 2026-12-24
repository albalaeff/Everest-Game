using System;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>The ground round the stupa: the ring of houses, the lanes between them and the streets behind.</summary>
internal sealed partial class Valley
{
    /// <summary>Whether a point is within so many metres of the stupa's middle, or on a lane that leads to it.</summary>
    private static bool Boudha(Vector3 p, float radius, float margin) =>
        p.DistanceSquaredTo(Stupa) < radius * radius || BoudhaPlan.OnLane(p.X - Stupa.X, p.Z - Stupa.Z, margin);

    internal Shrine.Precinct Boudhanath { get; private set; } = null!;
    internal StupaPigeons BoudhaBirds { get; private set; } = null!;

    // How many numbers each street that moved took from the city's stream where it lay before. The first link of
    // the loop stands for the whole of it.
    private static int? Redrawn(Street road)
    {
        if (road.B == Streets.Boudha && road.A == Chabahil) return 399;
        if (road.A == Streets.Boudha && road.Width > 9) return 274;
        if (road.A == Streets.Boudha) return 484;
        return road.A.DistanceTo(Stupa) < 100 && road.B.DistanceTo(Stupa) < 100 ? 0 : null;
    }

    private void BoudhaRing()
    {
        const float turn = Mathf.Tau / BoudhaPlan.Houses;
        // Wall to wall at the fronts: the ring is unbroken but for its four lanes.
        float w = 2 * BoudhaPlan.Fronts * Mathf.Tan(turn / 2) - .02f;
        int ring = ++_block;
        for (int i = 0; i < BoudhaPlan.Houses; ++i)
        {
            // Four lanes, and two monasteries as wide as two houses each.
            if (i % (BoudhaPlan.Houses / 4) == 0 || BoudhaPlan.Gompas.Any(g => Mathf.Abs(g - i) < 1)) continue;
            float a = i * turn;
            var outwards = Vector3.Back.Rotated(Vector3.Up, a);
            var p = Stupa + outwards * (BoudhaPlan.Fronts + BoudhaPlan.Deep / 2);
            var lot = new Lot(p.X, p.Z, w / 2 - .3f, BoudhaPlan.Deep / 2, a + Mathf.Pi, ring);
            if (_trees.Any(t => Lots.Outside(lot, t.X, t.Z) < 1.2f) || !_lots.Free(lot, .3f)) continue;
            var plan = CityArchitecture.Plan(District.Boudha, (int)p.X, (int)p.Z, w);
            p.Y = _m.Sill = Grade.Height(p);
            _m.Box(p - Y(.75f), new(w - .2f, 1.5f, BoudhaPlan.Deep - .2f), new("968479"), a, Finish.Stone, 0, true);
            var kit = Lay(new(_parts, _m, plan, p - outwards * (BoudhaPlan.Deep / 2), w, BoudhaPlan.Deep, a + Mathf.Pi, true));
            kit.Signs = ShopsUnder(kit, District.Boudha, 0, -1, new(plan.Detail));
            _built.Add(plan);
            _plots.Add(p with { Y = 0 });
        }
        _m.Sill = 0;
    }
}

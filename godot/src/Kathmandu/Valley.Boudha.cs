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
    // Shops light the paving before them after dark.
    private readonly Shrine.Shades _feet = new() { Lit = true };

    // How many numbers each street that moved took from the city's stream where it lay before. The first link of
    // the loop stands for the whole of it.
    private static int? Redrawn(Street road)
    {
        if (road.B == Streets.Boudha && road.A == Chabahil) return 399;
        if (road.A == Streets.Boudha && road.Width > 9) return 274;
        if (road.A == Streets.Boudha) return 484;
        return road.A.DistanceTo(Stupa) < 100 && road.B.DistanceTo(Stupa) < 100 ? 0 : null;
    }

    /// <summary>The houses round the stupa, each after a real one (BoudhaHouses).</summary>
    private void BoudhaRing()
    {
        const float turn = Mathf.Tau / BoudhaPlan.Houses;
        float w = 2 * BoudhaPlan.Fronts * Mathf.Tan(turn / 2) - .02f;
        int ring = ++_block;
        // The streets behind keep off the even plots this ring was once divided into, so that no house there has to move.
        for (int i = 0; i < BoudhaPlan.Houses; ++i)
        {
            if (i % (BoudhaPlan.Houses / 4) == 0 || BoudhaPlan.Gompas.Any(g => Mathf.Abs(g - i) < 1)) continue;
            float a = i * turn;
            var p = Stupa + Vector3.Back.Rotated(Vector3.Up, a) * (BoudhaPlan.Fronts + BoudhaPlan.Deep / 2);
            var lot = new Lot(p.X, p.Z, w / 2 - .3f, BoudhaPlan.Deep / 2, a + Mathf.Pi, ring);
            if (_trees.Any(t => Lots.Outside(lot, t.X, t.Z) < 1.2f) || !_lots.Free(lot, .3f)) continue;
            _lots.Add(lot with { HalfWidth = w / 2 });
            _plots.Add(p);
        }
        for (int i = 0; i < BoudhaHouses.All.Length; i++)
        {
            var at = BoudhaHouses.Stand(i);
            var p = Stupa + new Vector3(at.X, 0, at.Z) - Vector3.Back.Rotated(Vector3.Up, at.Turn) * (at.Depth / 2);
            p.Y = _m.Sill = Grade.Height(p);
            _m.Box(p - Y(.75f), new(at.Width - .2f, 1.5f, at.Depth - .2f), new("968479"), at.Turn, Finish.Stone, 0, true);
            var kit = HouseKit.OnSquare(_parts, _m, i, Stupa, p.Y);
            kit.Darken(_feet, p => Grade.Height(p));
            _sites.Add(new(kit, p.Y, false, false));
            _built.Add(kit.Plan);
        }
        _m.Sill = 0;
        Alleyway.Build(_parts, _m, Stupa, p => Grade.Height(p));
    }

    /// <summary>The first houses along the four lanes. Whatever the quarter had put there gives way to them, last of all, so
    /// that nothing else in the city is drawn differently.</summary>
    private void BoudhaLanes()
    {
        for (int i = 0; i < BoudhaHouses.Waysides.Length; i++)
        {
            var at = BoudhaHouses.Stand(BoudhaHouses.Waysides[i]);
            var front = Stupa + new Vector3(at.X, 0, at.Z);
            var middle = front - Vector3.Back.Rotated(Vector3.Up, at.Turn) * (at.Depth / 2);
            var lot = new Lot(middle.X, middle.Z, at.Width / 2, at.Depth / 2, at.Turn, 0);
            Clear(lot);
            middle.Y = _m.Sill = Grade.Height(front);
            Footing(middle, at.Width, at.Depth, at.Turn);
            _block++;
            var kit = HouseKit.OnLane(_parts, _m, i, Stupa, middle.Y);
            kit.Darken(_feet, p => Grade.Height(p));
            Lay(kit);
        }
        _m.Sill = 0;
        _feet.Lay(_root);
    }

    // Takes away the houses that stand on a plot, and what they stood on. A neighbour who shared their footing keeps his part of it.
    private void Clear(Lot lot)
    {
        var gone = _sites.FindAll(s => Lots.Gap(lot, s.Kit.Ground(0)) < -.15f);
        _sites.RemoveAll(gone.Contains);
        bool On(Lot under, Site site) => Lots.Outside(under, site.Kit.Centre.X, site.Kit.Centre.Z) == 0;
        foreach (var footing in _footings.FindAll(f => gone.Exists(s => On(f.Under, s))))
        {
            _footings.Remove(footing);
            foreach (var site in _sites) if (On(footing.Under, site)) _footings.Add((site.Kit.Centre with { Y = footing.At.Y }, site.Kit.Ground(0), footing.Sill));
        }
    }
}

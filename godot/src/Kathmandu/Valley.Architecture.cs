using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class Valley
{
    private readonly List<CityArchitecture> _built = [];

    internal bool CheckBuildings()
    {
        int count = _built.Count;
        if (count < 100) return false;
        var sample = Enumerable.Range(0,100).Select(i => _built[i*count/100]).ToArray();
        int forms = sample.Select(a => a.Shape).Distinct().Count();
        int districts = _built.Select(a => a.Area).Distinct().Count();
        GD.Print($"KTM ARCH built={count} districts={districts} forms={forms}/100 roofs={sample.Select(a => a.Top).Distinct().Count()}");
        foreach (var group in _built.GroupBy(a => a.Area))
            GD.Print($"KTM ARCH area={group.Key} lots={group.Count()} types={group.Select(a => a.Style).Distinct().Count()}");
        return forms >= 80 && districts == Enum.GetValues<District>().Length &&
            sample.Select(a => a.Top).Distinct().Count() >= 5;
    }

    private bool NearTree(Vector3 p) => _trees.Any(t => (t with { Y=0 }).DistanceSquaredTo(p) < 100);

    private void BoudhaRing()
    {
        // Tangent frontages outside the clockwise walking route and both
        // diagonal corners of the 54 x 52 m plaza walks. Keep the four entries.
        const int n = 30;
        const float radius = 38.6f, deep = 7.4f;
        // Eight metres a house: the ring is unbroken but for its lanes.
        const float w = 7.98f;
        int ring = ++_block;
        for (int i = 0; i < n; ++i)
        {
            float a = i * Mathf.Tau / n;
            var outwards = Vector3.Back.Rotated(Vector3.Up, a);
            if (Math.Abs(outwards.X) < .15f || Math.Abs(outwards.Z) < .12f) continue;
            var p = Stupa + outwards * (radius + deep / 2);
            var lot = new Lot(p.X, p.Z, w / 2 - .3f, deep / 2, a + Mathf.Pi, ring);
            if (_trees.Any(t => Lots.Outside(lot, t.X, t.Z) < 1.2f) || !_lots.Free(lot, .3f) ||
                Roads.Any(r => r.Distance(p) < r.Width * .5f + 2.1f + deep / 2)) continue;
            var plan = CityArchitecture.Plan(District.Boudha, (int)p.X, (int)p.Z, w);
            p.Y = _m.Sill = Grade.Height(p);
            _m.Box(p-Y(.75f),new(w-.2f,1.5f,deep-.2f),new("968479"),a,Finish.Stone,0,true);
            var kit = Lay(new(_parts,_m,plan,p-outwards*(deep/2),w,deep,a+Mathf.Pi,true));
            kit.Signs = ShopsUnder(kit, District.Boudha, 0, -1, new(plan.Detail));
            _built.Add(plan);
            _plots.Add(p with {Y=0});
        }
        _m.Sill = 0;
    }
}

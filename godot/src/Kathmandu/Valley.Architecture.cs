using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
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
        int forms = sample.Select(a => (a.Style,a.Storeys,a.Bays,a.Top,a.Rail,a.Recess)).Distinct().Count();
        int districts = _built.Select(a => a.Area).Distinct().Count();
        GD.Print($"KTM ARCH built={count} districts={districts} forms={forms}/100 roofs={sample.Select(a => a.Top).Distinct().Count()}");
        foreach (var group in _built.GroupBy(a => a.Area))
            GD.Print($"KTM ARCH area={group.Key} lots={group.Count()} types={group.Select(a => a.Style).Distinct().Count()}");
        return forms >= 80 && districts == Enum.GetValues<District>().Length &&
            sample.Select(a => a.Top).Distinct().Count() >= 5;
    }

    private void Infill(Vector3 p, District district)
    {
        // Keep the entire footprint inside a 7.3 m disc including its balcony.
        // The 15.65 m centre spacing leaves rear passages for exploration.
        int x = Mathf.RoundToInt(p.X), z = Mathf.RoundToInt(p.Z);
        float w = 5.7f + Math.Abs(x % 6)*.65f;
        float depth = 6.35f + Math.Abs(z % 5)*.54f;
        var plan = CityArchitecture.Plan(district,x,z,w);
        float yaw = Mathf.Pi*.5f*(plan.Detail%4) + (x%5)*.036f;
        var front = Vector3.Back.Rotated(Vector3.Up,yaw);
        float sill = Grade.Height(p);
        for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                sill = Math.Max(sill,Grade.Height(p + P(i*w*.5f,j*depth*.5f).Rotated(Vector3.Up,yaw)));
        p.Y = _m.Sill = sill;
        _m.Box(p-Y(1),new(w,2,depth),new("978876"),yaw,Finish.Stone,0,true);
        var kit = new HouseKit(_m,plan,p+front*(depth*.5f),w,depth,yaw);
        kit.Build(false,false);
        _m.Sill = 0;
    }

    private void BoudhaRing()
    {
        // Tangent frontages outside the clockwise walking route and both
        // diagonal corners of the 54 x 52 m plaza walks. Keep the four entries.
        const int n = 30;
        const float radius = 38.6f;
        for (int i = 0; i < n; ++i)
        {
            float a = i * Mathf.Tau / n;
            var outwards = Vector3.Back.Rotated(Vector3.Up, a);
            if (Math.Abs(outwards.X) < .15f || Math.Abs(outwards.Z) < .12f) continue;
            var p = Stupa + outwards * (radius + 2.8f);
            if (Roads.Any(r => r.Distance(p) < r.Width*.5f+6.9f) ||
                _plots.Any(q => q.DistanceTo(Stupa) >= 45 && q.DistanceSquaredTo(p) < 11*11)) continue;
            float w = 6.85f+.31f*(i%3);
            var plan = CityArchitecture.Plan(District.Boudha, (int)p.X, (int)p.Z, w);
            p.Y = _m.Sill = Grade.Height(p);
            var kit = new HouseKit(_m,plan,p-outwards*2.8f,w,5.6f,a+Mathf.Pi);
            _m.Box(p-Y(.75f),new(w,1.5f,5.6f),Red,a,Finish.Brick,0,true);
            kit.Build(false,false);
            _built.Add(plan);
            _plots.Add(p with {Y=0});
        }
        _m.Sill = 0;
    }
}

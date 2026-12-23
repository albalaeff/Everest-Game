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
        int forms = sample.Select(a => a.Shape).Distinct().Count();
        int districts = _built.Select(a => a.Area).Distinct().Count();
        GD.Print($"KTM ARCH built={count} districts={districts} forms={forms}/100 roofs={sample.Select(a => a.Top).Distinct().Count()}");
        foreach (var group in _built.GroupBy(a => a.Area))
            GD.Print($"KTM ARCH area={group.Key} lots={group.Count()} types={group.Select(a => a.Style).Distinct().Count()}");
        return forms >= 80 && districts == Enum.GetValues<District>().Length &&
            sample.Select(a => a.Top).Distinct().Count() >= 5;
    }

    private bool NearTree(Vector3 p) => _trees.Any(t => (t with { Y=0 }).DistanceSquaredTo(p) < 100);

    private void Infill(Vector3 p, District district)
    {
        // Keep the entire footprint inside a 7.3 m disc including its balcony.
        // The 15.65 m centre spacing leaves rear passages for exploration.
        if (Kathmandu.Asan.Plan.Taken(p)) return;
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

    // Short, street-aligned runs behind the old shop houses. Leave continuous
    // service alleys. This pass cannot advance the plot or trade random streams.
    private void RearRows()
    {
        int streetLots = _plots.Count;
        void Row(Vector3 p, Vector3 front, District area)
        {
            if (Reserved(p) || Civic.Reserved(p) || SacredReserve(p) ||
                p.DistanceTo(CityRelief.Court) < 33 || Roads.Any(r => r.Distance(p) < r.Width*.5f + 15) ||
                NearTree(p)) return;
            for (int j = 0; j < _plots.Count; ++j)
                if (p.DistanceSquaredTo(_plots[j]) < (j < streetLots ? 15*15 : 10*10)) return;
            const float depth = 6.4f;
            float w = 6.4f + .3f * (Math.Abs((int)p.X + (int)p.Z) % 4);
            var plan = CityArchitecture.Plan(area, (int)p.X, (int)p.Z, w);
            float yaw = Mathf.Atan2(front.X, front.Z);
            var side = front.Cross(Vector3.Up);
            float high = Grade.Height(p), low = high;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    float y = Grade.Height(p + (side*x*w + front*z*depth)*.5f);
                    high = Math.Max(high,y);
                    low = Math.Min(low,y);
                }
            if (high-low > 1.15f) return;
            _plots.Add(p);
            if (Kathmandu.Asan.Plan.Taken(p)) return;
            p.Y = _m.Sill = high;
            _m.Box(p-Y(.75f),new(w,1.5f,depth),Red,yaw,Finish.Brick,0,true);
            new HouseKit(_m,plan,p+front*(depth*.5f),w,depth,yaw).Build(false,false);
            _m.Sill = 0;
        }
        // Keep the northeast approach to Krishna Mandir open.
        for (int i = -2; i <= 2; ++i)
        {
            Row(Krishna + P(i*10.4f,26),Vector3.Forward,District.Patan);
            Row(Krishna + P(-26,i*10.4f),Vector3.Right,District.Patan);
            Row(Krishna + P(26,i*10.4f),Vector3.Left,District.Patan);
        }
        foreach (var road in Roads)
        {
            if (road.A.X > -380 || road.B.X > -380) continue;
            foreach (int dir in new[] {-1,1})
            {
                var front = road.Dir.Cross(Vector3.Up) * dir;
                for (float i = 12; i < road.Length-10; i += 10.4f)
                {
                    var p = road.A + road.Dir*i - front*(road.Width*.5f+22);
                    var district = CityArchitecture.At(p.X,p.Z);
                    if (district is District.Asan or District.Indra or District.Thamel or District.Basantapur)
                        Row(p,front,district);
                }
            }
        }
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
            if (NearTree(p) || Roads.Any(r => r.Distance(p) < r.Width*.5f+6.9f) ||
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

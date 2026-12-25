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
}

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
        // Count the assemblies actually selected after splitting lots and excluding bespoke square houses.
        var streets = _sites.Where(s => s.Kit.Street).GroupBy(s => s.Kit.StreetFront).ToArray();
        foreach (var front in streets)
            GD.Print($"KTM ARCH elevation={front.Key} streets={front.Count()} districts={front.Select(s => s.Kit.Plan.Area).Distinct().Count()}");
        return streets.Length == Enum.GetValues<Elevation>().Length && forms >= 80 && districts == Enum.GetValues<District>().Length &&
            sample.Select(a => a.Top).Distinct().Count() >= 5;
    }

    // Oblique street views of one actual example of each new assembly. Keep the
    // fixed district photos alongside them for comparisons with earlier revisions.
    internal IEnumerable<(string Name, Vector3 Eye, Vector3 Target, float High)> ElevationViews()
    {
        foreach (var group in _sites.Select(s => s.Kit)
            .Where(k => k.Street && k.StreetFront != Elevation.Original)
            .GroupBy(k => k.StreetFront))
        {
            var choices = group.Select(k =>
            {
                float distance = Math.Clamp(k.Height * .72f, 7.4f, 12);
                var eye = k.At(-distance * .31f, 0, distance) with { Y = 0 };
                var target = k.Origin with { Y = 0 };
                float clear = Roads.Max(r => r.Width / 2 - r.Distance(eye));
                float score = Math.Min(1, clear) - Math.Abs(k.Width - 8) * .1f -
                    Math.Abs(k.Height - 13) * .1f - (NearTree(eye.Lerp(target, .45f)) ? 4 : 0);
                return (Eye: eye, Target: target, k.Height, Score: score);
            });
            var view = choices.MaxBy(v => v.Score);
            yield return ($"front-{group.Key}", view.Eye, view.Target, view.Height);
        }
    }

    private bool NearTree(Vector3 p) => _trees.Any(t => (t with { Y=0 }).DistanceSquaredTo(p) < 100);
}

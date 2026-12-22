using System;
using System.Collections.Generic;
using Godot;
using static Everest.Kathmandu.CityRelief;
using static System.MathF;

namespace Everest.Kathmandu;

// A repair footprint or a cut for a second road can stop in a neighbouring cell.
// Share the union of split points before evaluating the nonlinear height field.
// Otherwise the coarse side interpolates across a pit that the fine side follows.
internal sealed class RoadSeams
{
    private readonly Dictionary<(int X, int Z, bool Vertical), List<float>> _splits = [];
    private const float Tolerance = .00015f;

    internal void Collect(List<Vector3> poly)
    {
        foreach (var p in poly)
        {
            int x = (int)Round(p.X / Step), z = (int)Round(p.Z / Step);
            bool onX = Abs(p.X - x * Step) < Tolerance, onZ = Abs(p.Z - z * Step) < Tolerance;
            if (onX == onZ) continue;
            var key = onX ? (x, (int)Floor(p.Z / Step), true) : ((int)Floor(p.X / Step), z, false);
            float value = onX ? p.Z : p.X;
            if (!_splits.TryGetValue(key, out var cuts)) _splits[key] = cuts = [];
            int index = cuts.BinarySearch(value);
            if (index >= 0) continue;
            index = ~index;
            if (index > 0 && value - cuts[index-1] < Tolerance ||
                index < cuts.Count && cuts[index] - value < Tolerance) continue;
            cuts.Insert(index,value);
        }
    }

    internal bool Stitch(List<Vector3> poly)
    {
        int count = poly.Count;
        for (int i = count-1; i >= 0; i--)
        {
            var a = poly[i];
            var b = poly[(i+1) % poly.Count];
            bool vertical = a.X == b.X && a.X == Round(a.X / Step) * Step;
            if (!vertical && !(a.Z == b.Z && a.Z == Round(a.Z / Step) * Step)) continue;
            var mid = (a + b) * .5f;
            if (!_splits.TryGetValue(((int)Floor(mid.X / Step), (int)Floor(mid.Z / Step), vertical), out var cuts)) continue;
            float from = vertical ? a.Z : a.X, to = vertical ? b.Z : b.X;
            for (int k = 0; k < cuts.Count; k++)
            {
                float value = cuts[to > from ? cuts.Count-1-k : k];
                if (value <= Min(from,to)+Tolerance || value >= Max(from,to)-Tolerance) continue;
                var p = a.Lerp(b,(value-from)/(to-from));
                if (vertical) p.Z = value;
                else p.X = value;
                poly.Insert(i+1,p);
            }
        }
        return count != poly.Count;
    }
}

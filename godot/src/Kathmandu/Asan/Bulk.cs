using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>How far out from the backbone somebody's clothes come, all the way round from the thighs to the collarbones, in
/// the pose they were modelled in. Figures of one build share their gestures, but a down jacket is thicker than a blouse:
/// with this the arms of each lie on what they wear.</summary>
internal sealed class Bulk
{
    private const int Rings = 30, Sides = 28;
    private readonly float[] _out = new float[Rings * Sides], _middle = new float[Rings];
    private readonly float _low, _step;
    /// <summary>How thick a sleeve is from the elbow to the wrist, in quarters of the way.</summary>
    internal readonly float[] Sleeve = new float[5];

    /// <param name="trunk">Corners of the triangles round the trunk, three by three.</param>
    /// <param name="sleeves">Points of the sleeves: how far down the forearm, and how far from its bone.</param>
    internal Bulk(IReadOnlyList<Vector3> trunk, IEnumerable<(float Along, float Off)> sleeves, float low, float high)
    {
        (_low, _step) = (low, (high - low) / (Rings - 1));
        var front = new float[Rings];
        var back = new float[Rings];
        Array.Fill(front, -9);
        Array.Fill(back, 9);
        foreach (var p in Spread(trunk))
        {
            int ring = (int)Round((p.Y - _low) / _step);
            if (ring is < 0 or >= Rings || Abs(p.X) > .06f) continue;
            (front[ring], back[ring]) = (Max(front[ring], p.Z), Min(back[ring], p.Z));
        }
        for (int r = 0; r < Rings; r++) _middle[r] = front[r] > back[r] ? (front[r] + back[r]) / 2 : r > 0 ? _middle[r - 1] : 0;
        foreach (var p in Spread(trunk))
        {
            int ring = (int)Round((p.Y - _low) / _step);
            if (ring is < 0 or >= Rings) continue;
            float x = p.X, z = p.Z - _middle[ring];
            int side = Mathf.PosMod((int)Round(Atan2(x, z) / Tau * Sides), Sides);
            _out[ring * Sides + side] = Max(_out[ring * Sides + side], Sqrt(x * x + z * z));
        }
        // What no point fell on is like what is beside it. Then a little smoother, but never further in.
        for (int again = 0; again < 6; again++)
        {
            var was = (float[])_out.Clone();
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Sides; s++)
                {
                    float near = Max(was[r * Sides + (s + 1) % Sides], was[r * Sides + (s + Sides - 1) % Sides]), over = Max(was[Math.Max(0, r - 1) * Sides + s], was[Math.Min(Rings - 1, r + 1) * Sides + s]);
                    if (was[r * Sides + s] == 0) _out[r * Sides + s] = near > 0 ? near : over;
                    else if (again == 5) _out[r * Sides + s] = Max(was[r * Sides + s], (was[r * Sides + s] * 2 + was[r * Sides + (s + 1) % Sides] + was[r * Sides + (s + Sides - 1) % Sides]) / 4);
                }
        }
        var all = new List<float>[5];
        for (int i = 0; i < 5; i++) all[i] = [];
        foreach (var (along, off) in sleeves) all[Math.Clamp((int)Round(along * 4), 0, 4)].Add(off);
        for (int i = 0; i < 5; i++)
        {
            all[i].Sort();
            Sleeve[i] = all[i].Count == 0 ? .035f : Math.Clamp(all[i][(int)(all[i].Count * .8f)], .025f, .075f);
        }
    }

    // The triangles are larger than what is kept of them: points all over each.
    private static IEnumerable<Vector3> Spread(IReadOnlyList<Vector3> corners)
    {
        for (int t = 0; t < corners.Count; t += 3)
        {
            Vector3 a = corners[t], b = corners[t + 1], c = corners[t + 2];
            int n = Math.Clamp((int)(Max(a.DistanceTo(b), Max(b.DistanceTo(c), c.DistanceTo(a))) / .02f) + 1, 1, 12);
            for (int i = 0; i <= n; i++) for (int k = 0; k <= n - i; k++) yield return a + (b - a) * ((float)i / n) + (c - a) * ((float)k / n);
        }
    }

    private float At(float ring, float side)
    {
        int r = Math.Clamp((int)ring, 0, Rings - 2), s = (int)Floor(side);
        float a = Math.Clamp(ring - r, 0, 1), b = side - s;
        int s0 = Mathf.PosMod(s, Sides), s1 = (s0 + 1) % Sides;
        return Mathf.Lerp(Mathf.Lerp(_out[r * Sides + s0], _out[r * Sides + s1], b), Mathf.Lerp(_out[(r + 1) * Sides + s0], _out[(r + 1) * Sides + s1], b), a);
    }

    /// <summary>The way out of the clothes for something so thick, where it is in them.</summary>
    internal Vector3 Out(Vector3 at, float thick)
    {
        float ring = (at.Y - _low) / _step;
        if (ring is < 0 or > Rings - 1) return default;
        int r = Math.Min((int)ring, Rings - 2);
        float x = at.X, z = at.Z - Mathf.Lerp(_middle[r], _middle[r + 1], ring - r), far = Max(.02f, Sqrt(x * x + z * z));
        float side = Atan2(x, z) / Tau * Sides, edge = At(ring, side) + thick;
        // It ends softly above and below.
        edge -= .12f * Mathf.SmoothStep(2.5f, 0, Min(ring, Rings - 1 - ring));
        if (far >= edge) return default;
        // Straight out of the cloth, not away from the backbone: a chest is broader than it is deep.
        float slope = (At(ring, side + .5f) - At(ring, side - .5f)) * Sides / Tau / far;
        var way = new Vector3(x, 0, z) / far;
        way -= new Vector3(way.Z, 0, -way.X) * Math.Clamp(slope, -1.2f, 1.2f);
        float steep = way.Length();
        return way / steep * ((edge - far) / steep);
    }
}

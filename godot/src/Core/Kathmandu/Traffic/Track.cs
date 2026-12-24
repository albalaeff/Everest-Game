using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Traffic;

/// <summary>The line a front axle follows across a junction, sampled evenly, with the speed each part of it can be taken at.</summary>
internal sealed class Track
{
    internal const float Step = .5f;
    private readonly Vector2[] _at;
    private readonly float[] _speed;
    internal readonly float Length;
    /// <summary>The tightest radius along it.</summary>
    internal readonly float Radius;

    private Track(List<Vector2> points)
    {
        // Even spacing, so that a station is an index.
        float total = 0;
        for (int i = 1; i < points.Count; i++) total += Vector2.Distance(points[i - 1], points[i]);
        int n = Math.Max(2, (int)MathF.Ceiling(total / Step));
        Length = total;
        _at = new Vector2[n + 1];
        _at[0] = points[0];
        float each = total / n, want = each, gone = 0;
        int k = 1;
        for (int i = 1; i < points.Count && k < n; i++)
        {
            float part = Vector2.Distance(points[i - 1], points[i]);
            while (k < n && want <= gone + part)
            {
                _at[k++] = Vector2.Lerp(points[i - 1], points[i], (want - gone) / part);
                want += each;
            }
            gone += part;
        }
        _at[n] = points[^1];
        _speed = new float[n + 1];
        Radius = 1e4f;
        for (int i = 0; i <= n; i++)
        {
            int a = Math.Clamp(i, 2, n - 2);
            float bend = n < 4 ? 0 : MathF.Abs(Angle(_at[a] - _at[a - 2], _at[a + 2] - _at[a])) / (2 * each);
            float radius = bend < 1e-4f ? 1e4f : 1 / bend;
            Radius = Math.Min(Radius, radius);
            // What passengers put up with sideways, a little under a quarter of their weight.
            _speed[i] = MathF.Sqrt(2.3f * radius);
        }
    }

    internal static float Angle(Vector2 a, Vector2 b) => MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));

    /// <summary>From one lane to another, round a corner as gently as the room allows. <paramref name="keep"/> is a
    /// distance to pass <paramref name="middle"/> at, where a policeman stands, and <paramref name="radius"/> the widest
    /// curve to take.</summary>
    internal static Track Between(Vector2 from, Vector2 along, Vector2 to, Vector2 off, Vector2 middle, float keep, float radius)
    {
        var points = new List<Vector2>(72);
        float turn = MathF.Abs(Angle(along, off)), chord = Vector2.Distance(from, to);
        float cross = along.X * off.Y - along.Y * off.X;
        var gap = to - from;
        // How far each lane runs on before the two lines meet.
        float first = MathF.Abs(cross) < .17f ? -1 : (gap.X * off.Y - gap.Y * off.X) / cross;
        float second = MathF.Abs(cross) < .17f ? -1 : Vector2.Dot(gap - along * first, off);
        void Bend(Vector2 a, Vector2 da, Vector2 b, Vector2 db, float handle)
        {
            Vector2 c = a + da * handle, d = b - db * handle;
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f, u = 1 - t;
                points.Add(u * u * u * a + 3 * u * u * t * c + 3 * u * t * t * d + t * t * t * b);
            }
        }
        if (first > .5f && second > .5f)
        {
            float reach = Math.Min(Math.Min(first, second), radius * MathF.Tan(turn / 2));
            float handle = reach * Math.Min(.92f, 4f / 3 * MathF.Tan(turn / 4) / MathF.Tan(turn / 2));
            if (first - reach > .001f) points.Add(from);
            Bend(from + along * (first - reach), along, to - off * (second - reach), off, handle);
            if (second - reach > .001f) points.Add(to);
        }
        else Bend(from, along, to, off, chord * .38f);
        if (keep > 0) Clear(points, middle, keep);
        return new Track(points);
    }

    // Round the policeman on the side it was going to pass on, drawn out over a few car lengths.
    private static void Clear(List<Vector2> points, Vector2 middle, float keep)
    {
        int near = 0;
        for (int i = 1; i < points.Count; i++)
            if (Vector2.DistanceSquared(points[i], middle) < Vector2.DistanceSquared(points[near], middle)) near = i;
        float short_ = keep - Vector2.Distance(points[near], middle);
        if (short_ <= 0 || near == 0 || near == points.Count - 1) return;
        var way = Vector2.Normalize(points[near + 1] - points[near - 1]);
        var side = new Vector2(way.Y, -way.X);
        if (Vector2.Dot(points[near] - middle, side) < 0) side = -side;
        float before = 0, after = 0;
        for (int i = 0; i < near; i++) before += Vector2.Distance(points[i], points[i + 1]);
        for (int i = near; i < points.Count - 1; i++) after += Vector2.Distance(points[i], points[i + 1]);
        float gone = 0;
        for (int i = 0; i < points.Count; i++)
        {
            var old = points[i];
            float t = gone <= before ? gone / before : 1 - (gone - before) / after;
            points[i] += side * (short_ * t * t * t * (t * (t * 6 - 15) + 10));
            if (i < points.Count - 1) gone += Vector2.Distance(old, points[i + 1]);
        }
    }

    internal Vector2 At(float s)
    {
        float t = Math.Clamp(s / Length, 0, 1) * (_at.Length - 1);
        int i = Math.Min((int)t, _at.Length - 2);
        return Vector2.Lerp(_at[i], _at[i + 1], t - i);
    }

    internal Vector2 Way(float s) => Vector2.Normalize(At(s + .3f) - At(s - .3f));

    /// <summary>How fast to be going now to take what is left of it in comfort.</summary>
    internal float Pace(float s, float brake = 1.9f)
    {
        float each = Length / (_at.Length - 1), best = 30;
        for (int i = (int)Math.Clamp(s / each, 0, _speed.Length - 1); i < _speed.Length; i++)
            best = Math.Min(best, MathF.Sqrt(_speed[i] * _speed[i] + 2 * brake * Math.Max(0, i * each - s)));
        return best;
    }

    /// <summary>Where a point lies along it and how far to the left of it.</summary>
    internal (float S, float Left) Local(Vector2 p, float from = 0)
    {
        float each = Length / (_at.Length - 1), least = float.MaxValue;
        int start = Math.Clamp((int)(from / each) - 6, 0, _at.Length - 2);
        (float, float) best = default;
        for (int i = start; i < _at.Length - 1; i++)
        {
            Vector2 a = _at[i], d = _at[i + 1] - a;
            float t = Vector2.Dot(p - a, d) / d.LengthSquared();
            // The two ends run on, straight.
            t = Math.Clamp(t, i == start ? -40 : 0, i == _at.Length - 2 ? 40 : 1);
            var foot = a + d * t;
            float gap = Vector2.DistanceSquared(p, foot);
            if (gap >= least) continue;
            least = gap;
            var off = p - foot;
            best = ((i + t) * each, MathF.Sqrt(gap) * MathF.Sign(off.X * d.Y - off.Y * d.X));
        }
        return best;
    }
}

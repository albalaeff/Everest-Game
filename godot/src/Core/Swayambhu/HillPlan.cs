using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Swayambhu;

/// <summary>Where everything on Swayambhu's hill stands: metres east (x) and south (z) of 27.7149 N, 85.2904 E, up from the
/// platform's paving. The outlines are OpenStreetMap's (© contributors, ODbL); the heights are fitted to the hill's
/// 60 metres and to the stair's 365 steps. See docs/swayambhu-research.md.</summary>
public static class HillPlan
{
    public const int Steps = 365;
    /// <summary>How wide the stair is between its balustrades, and the railing down its middle's half gap.</summary>
    public const float StairWide = 5.4f, RailGap = .42f;
    /// <summary>The middle of the dome.</summary>
    public static readonly Vector2 Stupa = new(-1, -3);
    public const float DomeRadius = 11.2f, DomeFoot = 1.15f, DomeTop = 10.2f, KoraInner = 15.2f, KoraOuter = 18.6f;
    public static readonly Vector2 Vajra = new(25.2f, 4.1f);

    /// <summary>The eastern stair, from the foot up.</summary>
    public static readonly Vector2[] Way = [new(283, 47), new(278, 47), new(260, 51), new(231, 59), new(168, 45), new(128, 23), new(118, 18), new(98, 13), new(34, 3)];

    /// <summary>The platform's edge, a retaining wall with a balustrade on it.</summary>
    public static readonly Vector2[] Platform =
    [
        new(35.4f, 6.1f), new(34, 13.6f), new(25, 11), new(23, 16), new(21, 21), new(18, 25), new(12, 28), new(7, 28.6f), new(2, 31), new(-4, 33), new(-7, 33), new(-10, 31.4f),
        new(-13, 29), new(-19, 25), new(-31, 21.5f), new(-46, 9), new(-54, -10), new(-55, -30), new(-49, -62), new(-30, -80), new(-12, -95), new(12, -93), new(27, -71), new(25, -51),
        new(44, -36), new(44, -14), new(41, -12), new(38.4f, -7.5f), new(36.3f, .3f)
    ];

    // One straight reach of the stair: how many flights, how many steps in each, how deep and how high a step is.
    private readonly record struct Reach(int Flights, int Steps, float Tread, float Rise);

    private static readonly Reach[] Reaches =
    [
        new(0, 0, 0, 0), new(1, 6, .42f, .15f), new(1, 15, .42f, .15f), new(5, 15, .42f, .15f), new(4, 15, .40f, .15f), new(0, 0, 0, 0), new(1, 15, .40f, .15f), new(4, 0, .286f, .187f)
    ];
    // The last reach is the steep one: its flights grow shorter towards the top.
    private static readonly int[] Steep = [52, 50, 48, 44];

    /// <summary>A run of steps between two landings, along the stair from its foot.</summary>
    public readonly record struct Flight(float From, float To, int Steps, float Low, float High)
    {
        public float Tread => (To - From) / Steps;
        public float Rise => (High - Low) / Steps;
    }

    public static readonly IReadOnlyList<Flight> Flights;
    public static readonly float Length;
    /// <summary>The level of the ground at the foot of the hill.</summary>
    public static readonly float Foot;
    private static readonly float[] Along;

    static HillPlan()
    {
        Along = new float[Way.Length];
        for (int i = 1; i < Way.Length; i++) Along[i] = Along[i - 1] + Vector2.Distance(Way[i - 1], Way[i]);
        Length = Along[^1];
        var flights = new List<Flight>();
        float y = 0;
        for (int i = 0; i < Reaches.Length; i++)
        {
            var r = Reaches[i];
            if (r.Flights == 0) continue;
            int[] steps = r.Steps == 0 ? Steep : [.. Enumerable.Repeat(r.Steps, r.Flights)];
            float room = Along[i + 1] - Along[i] - steps.Sum() * r.Tread;
            // Half a landing at each bend and a whole one between flights. The last flight ends on the platform.
            bool last = i == Reaches.Length - 1;
            float landing = room / (last ? steps.Length - .5f : steps.Length), at = Along[i] + landing / 2;
            foreach (int n in steps)
            {
                flights.Add(new(at, at + n * r.Tread, n, y, y + n * r.Rise));
                at += n * r.Tread + landing;
                y += n * r.Rise;
            }
        }
        Foot = -y;
        Flights = [.. flights.Select(f => f with { Low = f.Low + Foot, High = f.High + Foot })];
    }

    /// <summary>How many of the 365 steps lie below a place on the stair.</summary>
    public static int Climbed(float along)
    {
        int n = 0;
        foreach (var f in Flights) n += along < f.From ? 0 : along >= f.To ? f.Steps : (int)((along - f.From) / f.Tread) + 1;
        return n;
    }

    /// <summary>How high the sun stands over the hill in degrees, on a winter's day like the city's.</summary>
    public static float SunHigh(double hour)
    {
        double north = 27.7149 * Math.PI / 180, lean = -22.9 * Math.PI / 180, turn = (hour - 12.07) * Math.PI / 12;
        return (float)(Math.Asin(Math.Sin(north) * Math.Sin(lean) + Math.Cos(north) * Math.Cos(lean) * Math.Cos(turn)) * 180 / Math.PI);
    }

    /// <summary>The stair's level at a distance from its foot: flat on a landing, one step at a time on a flight.</summary>
    public static float Level(float along)
    {
        float y = Foot;
        foreach (var f in Flights)
        {
            if (along < f.From) return y;
            if (along < f.To) return f.Low + Min(f.Steps, Floor((along - f.From) / f.Tread) + 1) * f.Rise;
            y = f.High;
        }
        return y;
    }

    /// <summary>The same without the steps: a ramp over their noses.</summary>
    public static float Ramp(float along)
    {
        float y = Foot;
        foreach (var f in Flights)
        {
            if (along < f.From) return y;
            if (along < f.To) return f.Low + (along - f.From) / f.Tread * f.Rise;
            y = f.High;
        }
        return y;
    }

    /// <summary>A place on the stair's middle line, which way it climbs there, and which way is square to it at a bend, so
    /// that edges run on without a gap. Square points to the climber's left.</summary>
    public static (Vector2 At, Vector2 Up, Vector2 Square) Line(float along)
    {
        int i = 1;
        while (i < Way.Length - 1 && along > Along[i]) i++;
        var up = Vector2.Normalize(Way[i] - Way[i - 1]);
        var at = Way[i - 1] + up * (along - Along[i - 1]);
        Vector2 Left(Vector2 v) => new(v.Y, -v.X);
        // Within a metre and a half of a bend the square turns from one reach's to the next one's.
        foreach (int j in new[] { i - 1, i })
        {
            if (j <= 0 || j >= Way.Length - 1 || Abs(along - Along[j]) > 1.5f) continue;
            var before = Left(Vector2.Normalize(Way[j] - Way[j - 1]));
            var after = Left(Vector2.Normalize(Way[j + 1] - Way[j]));
            float t = (along - Along[j]) / 3 + .5f;
            return (at, up, Vector2.Normalize(Vector2.Lerp(before, after, t)));
        }
        return (at, up, Left(up));
    }

    /// <summary>A place on the stair, so far to the left of its middle.</summary>
    public static Vector3 OnStair(float along, float left, bool steps = true)
    {
        var (at, _, square) = Line(along);
        var p = at + square * left;
        return new(p.X, steps ? Level(along) : Ramp(along), p.Y);
    }

    /// <summary>The nearest place on the stair's middle line, and how far off it is (left is positive).</summary>
    public static (float Along, float Off) Beside(Vector2 p)
    {
        float best = float.MaxValue, along = 0, off = 0;
        for (int i = 1; i < Way.Length; i++)
        {
            var d = Way[i] - Way[i - 1];
            float long_ = d.Length();
            d /= long_;
            float t = Math.Clamp(Vector2.Dot(p - Way[i - 1], d), 0, long_);
            var away = p - Way[i - 1] - d * t;
            if (away.LengthSquared() >= best) continue;
            (best, along) = (away.LengthSquared(), Along[i - 1] + t);
            off = away.Length() * (away.X * d.Y - away.Y * d.X >= 0 ? 1 : -1);
        }
        return (along, off);
    }

    /// <summary>How far a point is outside an outline: less than nought inside.</summary>
    public static float Outside(IReadOnlyList<Vector2> outline, Vector2 p)
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
        {
            Vector2 a = outline[j], b = outline[i], d = b - a;
            float t = Math.Clamp(Vector2.Dot(p - a, d) / d.LengthSquared(), 0, 1);
            best = Min(best, Vector2.DistanceSquared(p, a + d * t));
            if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside ? -Sqrt(best) : Sqrt(best);
    }

    // How far the hill has fallen so many metres from the platform's edge, on the stair's side.
    private static readonly (float Out, float Down)[] Fall =
        [(0, 4.2f), (10, 9.5f), (30, 20.5f), (64, 38.4f), (84, 40.8f), (96, 43f), (142, 50.5f), (206, 57.6f), (250, 61.6f), (330, 62.2f)];

    private static float Down(float out_)
    {
        if (out_ <= 0) return Fall[0].Down;
        for (int i = 1; i < Fall.Length; i++)
        {
            if (out_ > Fall[i].Out) continue;
            float t = (out_ - Fall[i - 1].Out) / (Fall[i].Out - Fall[i - 1].Out);
            return float.Lerp(Fall[i - 1].Down, Fall[i].Down, t);
        }
        return Fall[^1].Down;
    }

    private static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>The earth's level. Under the platform and the stair it stays just below what is built there.</summary>
    public static float Ground(Vector2 p)
    {
        float out_ = Outside(Platform, p);
        // The hill is long to the east, where the stair climbs, and steep on its other sides.
        var way = Vector2.Normalize(p - new Vector2(0, -20));
        float steeper = 1 + .75f * (1 - Pow(Max(0, way.X), 1.6f));
        float wave = 1.1f * Sin(p.X * .061f + 1.3f) * Cos(p.Y * .053f) + .5f * Sin(p.X * .17f - p.Y * .13f) + .16f * Sin(p.X * .53f + p.Y * .47f);
        float hill = -Down(out_ * steeper) + wave * Smooth(0, 25, out_) * Smooth(330, 200, out_ * steeper);
        hill = Max(hill, Foot - .35f);
        var (along, off) = Beside(p);
        float apart = Abs(off) - StairWide / 2;
        // Beside the stair the slope lies a little under the balustrade's foot.
        float beside = Ramp(along) - .45f;
        float y = float.Lerp(beside, hill, Smooth(1.2f, 16, apart));
        if (Terrace(p) is < 6 and var t) y = float.Lerp(Foot - .12f, y, Smooth(0, 6, t));
        // The ring road runs level past the foot.
        y = float.Lerp(y, Foot - .16f, Smooth(286, 293, p.X) * Smooth(352, 330, p.X));
        return out_ < 0 ? Min(y, -1.6f - 2.6f * Smooth(-2.5f, 0, out_)) : y;
    }

    /// <summary>The paved terrace at the foot, with the three great Buddhas: how far outside it a point is.</summary>
    public static float Terrace(Vector2 p) => Outside(FootTerrace, p);
    public static readonly Vector2[] FootTerrace = [new(249, 41), new(262, 36), new(291, 33), new(294, 47), new(291, 62), new(262, 66), new(250, 62)];
}

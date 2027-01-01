using System;
using System.Numerics;

namespace Everest.Core.Kathmandu;

/// <summary>Metres east and south of Boudha. The local origin is the middle
/// of the main hall threshold. See docs/kathmandu-shechen.md for survey limits.</summary>
internal static class ShechenPlan
{
    internal static readonly Vector2 Door = new(-117, -297);
    internal static readonly Vector2 Outward = Vector2.Normalize(new Vector2(-17, 35));
    private static readonly Vector2 Right = new(Outward.Y, -Outward.X);
    internal static Vector2 At(float x, float z) => Door + Right * x + Outward * z;
    internal static Vector2 Local(Vector2 p) => new(Vector2.Dot(p - Door, Right), Vector2.Dot(p - Door, Outward));

    internal const float Passage = 39, StreetGate = 66.7f, Porch = 5.05f, Landing = Passage + 5.1f;
    internal const int Steps = 8, LowerSteps = 13;
    internal const float Rise = .16f, Run = .37f, Deck = Steps * Rise, Court = LowerSteps * Rise;
    internal const float Foot = Porch + Steps * Run, LowerFoot = Landing + LowerSteps * Run;
    internal static readonly Vector2 Gateway = At(0, Passage);

    // Preserve the existing lane and ring road. Shorten two connector blocks
    // before the pedestrian turn. The two gates and hall keep their spacing.
    internal static readonly Vector2[] Approach = [
        new(0, -BoudhaPlan.LaneEnd), new(0,-94), new(-7,-97), new(-13,-103), new(-23,-118),
        new(-32,-141), new(-32,-151), new(-47,-165), new(-73,-171),
        new(-74,-177), new(-84,-180), new(-89,-189), new(-110,-193),
        new(-126,-198), new(-121,-212), new(-126,-223),
        At(0, StreetGate), At(0, LowerFoot + 2), Gateway
    ];

    internal static readonly ShechenPlot[] Buildings = [
        .. ShechenPlots.Shops(Approach),
        .. ShechenPlots.Bend(Approach[^3], Approach[^4]),
        .. ShechenPlots.Garden(Door, Outward)
    ];

    internal static bool Protected(Vector2 p)
    {
        var q = Local(p);
        return MathF.Abs(q.X) < 14.2f && q.Y is > -23.5f and < Foot + 1;
    }

    internal static float Enclosure(Vector2 p)
    {
        var q = Local(p);
        if (MathF.Abs(q.X) > 13.55f || q.Y < -22.55f) return 0;
        float t = Math.Clamp((2 - q.Y) / 5, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // The fixtures have open slots at x = ±14.9. Water films persist,
    // but a freely draining edge cannot hold the same pool as the court.
    internal static float Retention(Vector2 p)
    {
        var q = Local(p);
        float dx = MathF.Abs(MathF.Abs(q.X) - 14.9f);
        float dz = MathF.Max(0, MathF.Abs(q.Y - 20) - 14.5f);
        float t = Math.Clamp((MathF.Sqrt(dx*dx + dz*dz) - .16f) / 1.24f, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // Used for feet in the open court, whose paving is above the street mesh.
    internal static float WalkLevel(Vector2 p)
    {
        var q = Local(p);
        float x = MathF.Abs(q.X);
        if (x > 20 || q.Y < -23 || q.Y > LowerFoot) return 0;
        if (q.Y > 42.5f && x > 5.75f) return 0;
        if (q.Y > Landing) return Math.Clamp((LowerFoot - q.Y) / Run, 0, LowerSteps) * Rise;
        if (q.Y <= Porch && x <= 13.55f) return Court + Deck;
        return Court + (x <= 7.5f ? Math.Clamp((Foot - q.Y) / Run, 0, Steps) * Rise : 0);
    }
}

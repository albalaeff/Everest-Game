using System;
using System.Collections.Generic;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Asan's ground plan, in metres from its centre: x east, z south. The blocks follow the
/// outline of the real square (© OpenStreetMap contributors, see docs/kathmandu-asan.md), turned
/// to the six directions in which the game's streets leave it.</summary>
internal static class Plan
{
    internal static readonly Vector3 Annapurna = P(1.6f, 9), Ganesh = P(-3.9f, -5.1f), Narayan = P(8.3f, -3.1f), Fish = P(-3.1f, 1.1f);

    // The paved lanes, each as far as Asan's own houses line it.
    private static readonly (Vector3 A, Vector3 B, float Half)[] Lanes =
    [
        (P(-4, 1), P(5, 1), 13),
        (Vector3.Zero, P(.75f, -46), 6.6f),
        (Vector3.Zero, P(24, -.1f), 7.5f),
        (Vector3.Zero, P(27, -17), 5),
        (Vector3.Zero, P(23, 30.6f), 5),
        (Vector3.Zero, P(-49.2f, 42.5f), 5.6f),
        (Vector3.Zero, P(-40, -21.8f), 5.6f)
    ];

    /// <summary>Metres outside the flagged streets, negative inside.</summary>
    internal static float Paving(Vector3 world)
    {
        var p = (world - Ason) with { Y = 0 };
        if (p.LengthSquared() > 80 * 80) return 99;
        float d = 99;
        foreach (var (a, b, half) in Lanes)
            d = Min(d, Geometry3D.GetClosestPointToSegment(p, a, b).DistanceTo(p) - half);
        return d;
    }

    /// <summary>1 on Asan's level flags, easing to 0 where the city's own kerbs and crowns start.</summary>
    internal static float Level(Vector3 world) => 1 - Mathf.SmoothStep(.5f, 4.5f, Paving(world));

    // Plots of the seeded city that Asan's own houses replace: wedges round the square.
    private static readonly (float X, float Z, float R)[] Cleared =
    [
        (-9, -14, 11), (-9, -30, 13), (-9, -43, 7), (-24, -24, 10), (-34, -30, 9), (10, -19, 13), (11, -36, 12), (22, -28, 9),
        (21, -7, 10), (17, 12, 9), (24, 17, 7), (32, 24, 7), (4, 22, 11), (12, 30, 9), (17, 38, 8), (-6, -20, 9), (6, -44, 8)
    ];

    internal static bool Taken(Vector3 world)
    {
        var p = (world - Ason) with { Y = 0 };
        if (p.LengthSquared() > 70 * 70) return false;
        foreach (var (x, z, r) in Cleared)
            if (p.DistanceSquaredTo(P(x, z)) < r * r) return true;
        return false;
    }

    /// <summary>Everything nobody can walk through: boxes with a yaw, in Asan's metres.</summary>
    internal static readonly List<(Vector3 Centre, Vector2 Half, float Yaw)> Solids = [];
}

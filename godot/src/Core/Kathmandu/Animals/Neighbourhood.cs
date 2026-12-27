using System;
using System.Collections.Generic;
using System.Numerics;
using Everest.Core.Kathmandu.Traffic;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>What the animals can tell of the city round them: the same for all, new every moment.</summary>
/// <param name="ground">How high the ground is at a place on the plan.</param>
internal sealed class Neighbourhood(CityTraffic city, Func<Vector2, float> ground)
{
    internal readonly CityTraffic City = city;
    internal readonly Func<Vector2, float> Ground = ground;
    internal readonly List<Mind> Minds = [];

    /// <summary>The player's eyes, or those of whoever sits in their car; which way they look, how they go, and whether on foot.</summary>
    internal Vector3 Eyes;
    internal Vector2 Gaze = -Vector2.UnitY, Going;
    internal bool Afoot;
    internal float Hour { get; set; } = 12;
    internal float Rain { get; set; }

    internal Vector2 Player => new(Eyes.X, Eyes.Z);
    internal bool Night => Hour is < 5.5f or > 20.5f;
    /// <summary>Their right hand as it hangs, a little in front of them.</summary>
    internal Vector3 Hand => new(Eyes.X + .30f * Gaze.X - .22f * Gaze.Y, Eyes.Y - .86f, Eyes.Z + .30f * Gaze.Y + .22f * Gaze.X);

    /// <summary>Barks and horns since the animals last moved: where, how loud, and who made them if it was one of them.</summary>
    internal readonly List<(Vector2 At, float Loud, Mind? Who)> Noises = [];
    private readonly List<(Vector2, float, Mind?)> _next = [];

    internal void Noise(Vector2 at, float loud, Mind? who) => _next.Add((at, loud, who));

    /// <summary>Once a moment, before any of them.</summary>
    internal void Listen()
    {
        Noises.Clear();
        Noises.AddRange(_next);
        _next.Clear();
        foreach (var honk in City.Honks) Noises.Add((honk.From.Front, .7f, null));
    }
}

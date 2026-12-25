using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>Where the flags on a line slide apart for a monkey that hangs there, and the line hangs still in its hands.
/// They are apart by the time it takes hold, and come together again once it has dropped.</summary>
public sealed class Partings
{
    /// <summary>So many monkeys can hang at once and have the flags make way.</summary>
    public const int Most = 4;

    private const float Opening = .20f, Closing = .8f;
    private readonly Monkey?[] _whose = new Monkey?[Most];
    private readonly Parting[] _places = new Parting[Most];

    /// <summary>At is the place on the line, Open goes from 0 to 1, Half is half as wide as the monkey.</summary>
    public readonly record struct Parting(Vector3 At, float Open, float Half);

    public ReadOnlySpan<Parting> Places => _places;

    public void Step(IReadOnlyList<Monkey> troop, float dt)
    {
        for (int i = 0; i < Most; i++)
        {
            bool held = _whose[i]?.Way.Grip is { In: <= Opening };
            var p = _places[i];
            _places[i] = p with { At = held ? _whose[i]!.Way.Grip!.Value.At : p.At, Open = Math.Clamp(p.Open + (held ? dt / Opening : -dt / Closing), 0, 1) };
            if (!held) _whose[i] = null;
        }
        foreach (var m in troop)
        {
            if (m.Way.Grip is not { In: <= Opening } grip || Array.IndexOf(_whose, m) >= 0) continue;
            // The place it has just let go of, or else one that nobody needs.
            int free = Array.FindIndex(_places, p => p.Open > 0 && Vector3.Distance(p.At, grip.At) < .3f);
            if (free < 0 || _whose[free] is not null) free = Array.FindIndex(_places, p => p.Open <= 0);
            if (free < 0) return;
            _whose[free] = m;
            _places[free] = new(grip.At, _places[free].Open, .19f * m.Body.Size);
        }
    }
}

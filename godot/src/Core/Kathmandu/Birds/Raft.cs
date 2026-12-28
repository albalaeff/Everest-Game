using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>A straight river that runs along z, as those who live on it know it.</summary>
/// <param name="X">The middle of the stream.</param>
/// <param name="Half">How far to either side the water is open.</param>
/// <param name="Water">The height of its surface.</param>
/// <param name="Reaches">The middles of the quiet stretches, each with <see cref="Room"/> metres of open water up and down from it.</param>
/// <param name="Flow">How fast it runs towards +z.</param>
/// <param name="Decks">Where streets cross it just above the water, from and to along z.</param>
public sealed record River(float X, float Half, float Water, float From, float To, float[] Reaches, float Flow = .14f, (float From, float To)[]? Decks = null)
{
    public const float Room = 9;

    /// <summary>How far the water is open from a place, up or down the river.</summary>
    public float Open(float z, float along)
    {
        float open = along > 0 ? To - z : z - From;
        foreach (var (from, to) in Decks ?? [])
            if (along > 0 ? to > z : from < z) open = Math.Min(open, along > 0 ? from - z : z - to);
        return open;
    }

    public Vector3 Clamp(Vector3 at, float margin = .3f) =>
        new(Math.Clamp(at.X, X - Half + margin, X + Half - margin), Water, Math.Clamp(at.Z, From + margin, To - margin));
}

/// <summary>Two shelducks that stay together for life, and where they mean to come down.</summary>
public sealed class Pair
{
    internal enum Stage { Out, Turn, Back, Final }
    public Shelduck Drake { get; internal set; } = null!;
    public Shelduck Duck { get; internal set; } = null!;
    /// <summary>The stretch of the river that is theirs for now.</summary>
    public int Reach { get; internal set; }
    // The flight both are on: the stage of it, up or down the river, the side they turn to, how high, and how far past their place.
    internal Stage On;
    internal float Along = 1, Side = 1, High, Past;
    internal Shelduck Other(Shelduck one) => one == Drake ? Duck : Drake;
}

/// <summary>The river's shelducks: who lives where, and whom they watch.</summary>
public sealed class Raft
{
    /// <param name="under">The height of the roof, tree, ground or water below a place.</param>
    public Raft(River river, Func<Vector3, float> under, int seed)
    {
        (River, Under, Chance) = (river, under, new(seed));
        for (int i = 0; i < river.Reaches.Length; i++)
        {
            var pair = new Pair { Reach = i };
            pair.Drake = new(this, pair, Chance, (i * 2 + .5f + .5f * Chance.NextSingle()) % 97, true);
            pair.Duck = new(this, pair, Chance, (i * 2 + 1 + .5f * Chance.NextSingle()) % 97, false);
            Pairs.Add(pair);
            Birds.Add(pair.Drake);
            Birds.Add(pair.Duck);
        }
    }

    public River River { get; }
    internal Func<Vector3, float> Under { get; }
    internal Random Chance { get; }
    public List<Pair> Pairs { get; } = [];
    public List<Shelduck> Birds { get; } = [];
    /// <summary>People near the river, set before every step. The first is the player.</summary>
    public List<Vector3> People { get; } = [];
    /// <summary>1 by day, 0 at night.</summary>
    public float Day { get; set; } = 1;

    private readonly List<(Vector3 At, float Speed)> _people = [];

    public void Step(float dt)
    {
        if (dt <= 0) return;
        for (int i = 0; i < People.Count; i++)
        {
            // A camera that jumps is not somebody who runs.
            float speed = i < _people.Count ? Vector3.Distance(People[i], _people[i].At) / dt : 0;
            speed = speed > 40 ? 0 : speed;
            var now = (People[i], i < _people.Count ? _people[i].Speed + (speed - _people[i].Speed) * Math.Min(1, dt * 6) : 0);
            if (i < _people.Count) _people[i] = now;
            else _people.Add(now);
        }
        if (_people.Count > People.Count) _people.RemoveRange(People.Count, _people.Count - People.Count);
        foreach (var bird in Birds) bird.Step(dt);
    }

    /// <summary>The nearest person: how far, which way from here, and how fast.</summary>
    internal (float Far, Vector3 Way, float Speed) Nearest(Vector3 at)
    {
        (float Far, Vector3 Way, float Speed) best = (float.MaxValue, Vector3.UnitZ, 0);
        foreach (var (who, speed) in _people)
        {
            var to = (who - at) with { Y = 0 };
            float far = to.Length();
            if (far < best.Far && who.Y < at.Y + 8) best = (far, far > .01f ? to / far : Vector3.UnitZ, speed);
        }
        return best;
    }

    /// <summary>A quiet stretch for a pair that leaves its own: nobody's, and far from people.</summary>
    internal int Quiet(Pair pair)
    {
        int best = pair.Reach;
        float most = float.MinValue;
        for (int i = 0; i < River.Reaches.Length; i++)
        {
            var at = new Vector3(River.X, River.Water, River.Reaches[i]);
            float score = Math.Min(Nearest(at).Far, 90) - (Pairs.Any(p => p != pair && p.Reach == i) ? 35 : 0) - (i == pair.Reach ? 25 : 0) + 12 * Chance.NextSingle();
            if (score > most) (most, best) = (score, i);
        }
        return best;
    }
}

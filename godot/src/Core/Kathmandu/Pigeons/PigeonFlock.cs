using System;
using System.Collections.Generic;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>The square's pigeons: flocks that feed at their sites, make way for people, go up
/// together and come down again, and birds that sit along the roofs.</summary>
public sealed class PigeonFlock
{
    /// <summary>How far from the middle of its site a flock spreads.</summary>
    public const float Ring = 1.9f;

    public PigeonFlock(PigeonPlace place, int count, int seed)
    {
        Place = place;
        Chance = new Random(seed);
        int sites = place.Sites.Count;
        _aloft = new float[sites];
        _calm = new float[sites];
        _spin = new int[sites];
        _middle = new Vector3[sites];
        _grain = new List<Vector3>[sites];
        for (int s = 0; s < sites; s++)
        {
            _calm[s] = 40 + 50 * Chance.NextSingle();
            _spin[s] = s % 2 == 0 ? 1 : -1;
            _middle[s] = place.Sites[s];
            _grain[s] = Strew(place.Sites[s]);
        }
        _taken = new bool[place.Perches.Count];
        for (int i = 0; i < count; i++)
        {
            var bird = new Pigeon(this, i % sites, Chance.NextSingle());
            _birds.Add(bird);
            bool high = i % 4 == 3;
            if ((high || !Free(bird, out var spot)) && Ledge(bird, out int roof))
            {
                var perch = place.Perches[roof];
                bird.Start(perch.At, perch.Sit + .9f * (bird.Seed - .5f), roof);
            }
            else
            {
                if (!Free(bird, out spot)) spot = place.Sites[bird.Home];
                bird.Start(spot, Chance.NextSingle() * Tau, -1);
            }
        }
    }

    public PigeonPlace Place { get; }
    internal Random Chance { get; }
    public IReadOnlyList<Pigeon> Birds => _birds;
    /// <summary>Everybody on foot near the birds. The first is the player.</summary>
    public List<Vector3> People { get; } = [];
    /// <summary>People who stand or sit: nothing to fear, only something to walk round.</summary>
    public List<Vector3> Standing { get; } = [];
    /// <summary>Below one, birds leave the paving for the roofs: evening, or rain.</summary>
    public float Day { get; set; } = 1;
    /// <summary>Birds put up by feet, and where the last one was. The caller clears the count.</summary>
    public int Startled { get; set; }
    public Vector3 Fright { get; private set; }

    /// <summary>The middle of the circle a flock flies, over the temple's side of the square.</summary>
    internal Vector3 Hub { get; } = new(1, 0, 3);

    private readonly List<Pigeon> _birds = [];
    private readonly bool[] _taken;
    private readonly float[] _aloft, _calm;
    private readonly int[] _spin;
    private readonly Vector3[] _middle;
    private readonly List<Vector3>[] _grain;
    private Vector3 _player;
    private float _pace;

    /// <summary>Grain and rice thrown down for the birds, by site.</summary>
    public IReadOnlyList<IReadOnlyList<Vector3>> Grains => _grain;

    private List<Vector3> Strew(Vector3 site)
    {
        // A few handfuls, thick where they fell.
        var grains = new List<Vector3>();
        for (int hand = 0; hand < 6; hand++)
        {
            float a = Chance.NextSingle() * Tau, r = Ring * .8f * Sqrt(Chance.NextSingle());
            var fell = new Vector3(site.X + Sin(a) * r, 0, site.Z + Cos(a) * r);
            for (int i = 0; i < 85; i++)
            {
                float b = Chance.NextSingle() * Tau, d = .75f * Chance.NextSingle() * Chance.NextSingle() + .1f * Chance.NextSingle();
                float x = fell.X + Sin(b) * d, z = fell.Z + Cos(b) * d;
                if (Place.Room(x, z) > .05f) grains.Add(new(x, Place.Floor(x, z), z));
            }
        }
        return grains;
    }

    public void Step(float dt)
    {
        dt = Min(dt, .1f);
        var player = People.Count > 0 ? People[0] : new(99, 0, 99);
        if (dt > 0) _pace = Ease.Lerp(_pace, Min(Vector3.Distance(player, _player) / dt, 12), Ease.Near(8, dt));
        _player = player;
        for (int s = 0; s < _middle.Length; s++) Keep(s, dt);
        // Small even steps, so that a slow frame doesn't throw a bird through a wire.
        int n = Math.Clamp((int)Ceiling(dt / .0201f), 1, 5);
        for (int i = 0; i < n; i++) foreach (var bird in _birds) bird.Step(dt / n);
    }

    // Each flock's own clock: what sends all of it up, and what calls it down.
    private void Keep(int site, float dt)
    {
        var sum = Vector3.Zero;
        int down = 0;
        foreach (var bird in _birds)
            if (bird.Home == site && !bird.Flying && bird.Roof < 0) (sum, down) = (sum + bird.At, down + 1);
        _middle[site] = down > 0 ? Vector3.Lerp(Place.Sites[site], (sum / down) with { Y = Place.Sites[site].Y }, .5f) : Place.Sites[site];
        _aloft[site] -= dt;
        _calm[site] -= dt;
        if (_calm[site] > 0) return;
        _calm[site] = 55 + 60 * Chance.NextSingle();
        if (Day < .5f) { _calm[site] = 12; }
        _aloft[site] = 9 + 7 * Chance.NextSingle();
        _spin[site] = -_spin[site];
        // For no reason anybody sees, one goes and all of them go. Some from the roofs join in.
        var first = _middle[site];
        foreach (var bird in _birds)
        {
            if (bird.Home != site || bird.Flying) continue;
            if (bird.Roof >= 0 && (Day < .5f || Chance.NextSingle() < .5f)) continue;
            bird.Alarm(Vector3.Distance(first, bird.At) * .05f + .5f * Chance.NextSingle() * Chance.NextSingle() + (bird.Roof >= 0 ? 1 : 0));
        }
    }

    internal Vector3 Middle(int site) => _middle[site];
    internal float Airtime(int site) => Max(3.5f, _aloft[site]);
    internal int Spin(int site) => _spin[site];

    /// <summary>The nearest person, the way to them, and whether they rush.</summary>
    internal (float Near, Vector3 Way, bool Quick) Threat(Vector3 at)
    {
        float best = 99;
        var way = Vector3.UnitZ;
        bool quick = false;
        for (int i = 0; i < People.Count; i++)
        {
            float x = People[i].X - at.X, z = People[i].Z - at.Z, d = x * x + z * z;
            if (d > 9) continue;
            d = Sqrt(d) + 1e-3f;
            bool rush = i == 0 && _pace > 2.6f;
            if ((rush ? d * .5f : d) >= best) continue;
            best = rush ? d * .5f : d;
            (way, quick) = (new(x / d, 0, z / d), rush);
        }
        foreach (var p in Standing)
        {
            float x = p.X - at.X, z = p.Z - at.Z, d = x * x + z * z;
            if (d > 1) continue;
            d = Sqrt(d) + 1e-3f;
            if (d + .85f < best) (best, way, quick) = (d + .85f, new(x / d, 0, z / d), false);
        }
        return (quick ? best * 2 : best, way, quick);
    }

    /// <summary>One has taken fright: a rush sends the flock up, nearest first.</summary>
    internal void Frightened(Pigeon bird, bool quick)
    {
        (Startled, Fright) = (Startled + 1, bird.At);
        if (!quick) return;
        _aloft[bird.Home] = Max(_aloft[bird.Home], 6 + 5 * Chance.NextSingle());
        foreach (var other in _birds)
        {
            float d = Vector3.Distance(other.At, bird.At);
            if (other != bird && other.Roof < 0 && !other.Flying && !other.Alarmed && d < 4.5f) other.Alarm(.05f + d * .07f + .16f * Chance.NextSingle());
        }
    }

    // ---------------------------------------------------------------- places

    private bool Free(Pigeon bird, out Vector3 spot)
    {
        var site = Place.Sites[bird.Home];
        for (int i = 0; i < 24; i++)
        {
            float a = Chance.NextSingle() * Tau, r = Ring * Sqrt(Chance.NextSingle());
            spot = new(site.X + Sin(a) * r, 0, site.Z + Cos(a) * r);
            if (!Good(bird, spot, .27f)) continue;
            spot.Y = Place.Floor(spot.X, spot.Z);
            return true;
        }
        spot = default;
        return false;
    }

    private bool Good(Pigeon bird, Vector3 spot, float gap)
    {
        if (Place.Room(spot.X, spot.Z) < .22f || Threat(spot).Near < 1.25f) return false;
        foreach (var other in _birds)
        {
            if (other == bird || other.Roof >= 0) continue;
            float x = other.Spot.X - spot.X, z = other.Spot.Z - spot.Z;
            if (x * x + z * z < gap * gap) return false;
        }
        return true;
    }

    private bool Ledge(Pigeon bird, out int roof)
    {
        for (int i = 0; i < _taken.Length; i++) _taken[i] = false;
        foreach (var other in _birds) if (other != bird && other.Roof >= 0) _taken[other.Roof] = true;
        // Beside others rather than alone.
        (roof, float best) = (-1, -9);
        for (int i = 0; i < 14 && _taken.Length > 0; i++)
        {
            int k = Chance.Next(_taken.Length);
            if (_taken[k]) continue;
            float near = 9;
            for (int j = 0; j < _taken.Length; j++) if (_taken[j]) near = Min(near, Vector3.Distance(Place.Perches[j].At, Place.Perches[k].At));
            float good = near < .24f ? -9 : 1 / (.4f + near) + .3f * Chance.NextSingle() - .09f * Vector3.Distance(Hub, Place.Perches[k].At with { Y = 0 });
            if (good > best) (roof, best) = (k, good);
        }
        return roof >= 0;
    }

    /// <summary>Where a bird on the wing should come down: its site, or a roof.</summary>
    internal bool Room(Pigeon bird, out Vector3 spot, out int roof)
    {
        roof = -1;
        if (Chance.NextSingle() < Day * .82f && Free(bird, out spot)) return true;
        if (Ledge(bird, out roof)) { spot = Place.Perches[roof].At; return true; }
        spot = default;
        return false;
    }

    /// <summary>A free spot a short flutter away, on the side away from the feet.</summary>
    internal Vector3? Clearing(Pigeon bird, Vector3 way)
    {
        for (int i = 0; i < 12; i++)
        {
            float a = Atan2(way.X, way.Z) + 1.9f * (Chance.NextSingle() - .5f), r = 1.3f + 2.2f * Chance.NextSingle();
            var spot = new Vector3(bird.At.X + Sin(a) * r, 0, bird.At.Z + Cos(a) * r);
            if (Good(bird, spot, .27f)) return spot with { Y = Place.Floor(spot.X, spot.Z) };
        }
        return null;
    }

    /// <summary>The nearest grain to a point.</summary>
    internal Vector3? Grain(int site, Vector3 near, float reach)
    {
        Vector3? found = null;
        float best = reach * reach;
        foreach (var g in _grain[site])
        {
            float x = g.X - near.X, z = g.Z - near.Z, d = x * x + z * z;
            if (d < best) (found, best) = (g, d);
        }
        return found;
    }

    // ---------------------------------------------------------------- neighbours

    /// <summary>The push off the birds that crowd one on the ground.</summary>
    internal Vector3 Apart(Pigeon bird)
    {
        var push = Vector3.Zero;
        foreach (var other in _birds)
        {
            if (other == bird || other.Flying && other.Doing != Doing.Land || other.Roof >= 0) continue;
            var off = (bird.At - (other.Doing == Doing.Land ? other.Spot : other.At)) with { Y = 0 };
            float d = off.LengthSquared();
            if (d > .24f * .24f || d < 1e-8f) continue;
            d = Sqrt(d);
            push += off / d * ((.24f - d) / .12f);
        }
        return push;
    }

    /// <summary>In the air: keep off the nearest, fly as they fly, and stay with them.</summary>
    internal (Vector3 Apart, Vector3 Along, Vector3 Together) Fellows(Pigeon bird)
    {
        Vector3 apart = Vector3.Zero, along = Vector3.Zero, middle = Vector3.Zero;
        int n = 0;
        foreach (var other in _birds)
        {
            if (other == bird || !other.Flying) continue;
            var off = bird.At - other.At;
            float d = off.LengthSquared();
            if (d > 25 || d < 1e-8f) continue;
            d = Sqrt(d);
            if (d < 1.15f) apart += off / d * ((1.15f - d) / .7f);
            if (other.Home != bird.Home) continue;
            along += other.Going;
            middle += other.At;
            n++;
        }
        if (n == 0) return (apart, Vector3.Zero, Vector3.Zero);
        along = along.LengthSquared() > 1e-6f ? Vector3.Normalize(along) : Vector3.Zero;
        var together = middle / n - bird.At;
        return (apart, along, together / Max(1, together.Length()));
    }

    internal Pigeon? Neighbour(Pigeon bird)
    {
        Pigeon? near = null;
        float best = .9f;
        foreach (var other in _birds)
        {
            if (other == bird || other.Flying || other.Roof >= 0) continue;
            float d = Vector3.Distance(other.At, bird.At);
            if (d < best) (near, best) = (other, d);
        }
        return near;
    }
}

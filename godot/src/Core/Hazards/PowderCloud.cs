using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Hazards;

/// <summary>
/// An avalanche's powder cloud (#315), for the picture alone: the slope it comes down is the valley's
/// wall across from the trail, its path from high on the wall down its fall line, across the glacier
/// and over the trail; it reaches the trail as the hazard comes down. A powder avalanche runs at a
/// motorway's speed, so by the time its roar is heard its front is already out on the glacier, its
/// cloud boiling up behind it all the way up the wall; it rolls on past the trail, slowing, and its
/// powder hangs in the air, drifting on the wind, and thins away over half a minute. Seconds are the
/// hazard's own, from its warning; the wind's drift is the picture's to add.
/// </summary>
public sealed class PowderCloud
{
    /// <summary>How fast its front runs, metres a second, and how far past the trail it rolls on.</summary>
    public const double Speed = 45;
    public const double Runout = 45;

    /// <summary>How high up the wall it comes from, over the wall's foot, in metres, and how far up it
    /// at most, level; the furthest across it looks for the wall; how far apart its puffs are born along
    /// its path, in metres.</summary>
    private const double Released = 240;
    private const double UpTheWall = 400;
    private const double Farthest = 900;
    private const double Spacing = 6;

    private readonly List<V3> _path = [];
    private readonly List<double> _lengths = [];
    private readonly List<Puff> _puffs = [];

    /// <param name="trail">The spot of the trail it comes down on.</param>
    /// <param name="across">The way across the valley to its wall, level.</param>
    /// <param name="wall">How high the valley's wall is at a point of the world.</param>
    /// <param name="approach">How long after its warning it reaches the trail, in seconds.</param>
    /// <param name="seed">Its own seed.</param>
    public PowderCloud(V3 trail, V3 across, Func<double, double, double> wall, double approach, double seed)
    {
        Approach = Math.Max(approach, 0);
        var random = SeededRandom.FromSeed(seed);
        var way = new V3(across.X, 0, across.Z).Normalized();
        // Up the wall from the trail: where it rises from the glacier, then up its fall line.
        var up = new List<V3>();
        var footFound = false;
        for (var out_ = 0.0; out_ < Farthest; out_ += 3)
        {
            var at = trail + way * out_;
            var y = wall(at.X, at.Z);
            if (!double.IsFinite(y))
            {
                continue;
            }
            if (!footFound && y > trail.Y + 3)
            {
                footFound = true;
                Foot = new V3(at.X, y, at.Z);
            }
            if (footFound)
            {
                up.Add(new V3(at.X, y, at.Z));
                var level = new V3(at.X - Foot.X, 0, at.Z - Foot.Z).Length;
                if (y > Foot.Y + Released || level > UpTheWall)
                {
                    break;
                }
            }
        }
        if (!footFound)
        {
            Foot = trail + way * 80;
            up.Add(Foot);
            up.Add(Foot + way * 80 + new V3(0, Released, 0));
        }
        else
        {
            // From its crest: past the highest of the wall it looked over, the ground goes down again.
            var crest = up.IndexOf(up.MaxBy(point => point.Y));
            up.RemoveRange(crest + 1, up.Count - crest - 1);
        }
        // Its path: down the wall, back across the glacier to the trail and on past it.
        up.Reverse();
        _path.AddRange(up);
        _path.Add(trail);
        _path.Add(trail - way * Runout);
        var length = 0.0;
        _lengths.Add(0);
        for (var index = 1; index < _path.Count; index++)
        {
            length += _path[index].DistanceTo(_path[index - 1]);
            _lengths.Add(length);
        }
        ToTrail = _lengths[^2];
        Length = length;
        for (var s = 0.0; s < Length; s += Spacing)
        {
            var born = Born(s);
            var at = Point(s);
            var ahead = (Point(Math.Min(s + 1, Length)) - Point(Math.Max(s - 1, 0))).Normalized();
            var past = s > ToTrail;
            var layers = past ? 3 : 4;
            for (var layer = 0; layer < layers; layer++)
            {
                var size = 4 + 5 * random.Fraction() + layer * 1.5;
                var jitter = new V3((random.Fraction() - 0.5) * 14, layer * 3 + random.Fraction() * 4, (random.Fraction() - 0.5) * 14);
                var surge = ahead * (Speed * (0.25 + 0.2 * random.Fraction()) * (past ? 0.6 : 1));
                _puffs.Add(new Puff(
                    born + 0.08 * random.Fraction(),
                    at + jitter,
                    surge + new V3(0, 2 + 3 * random.Fraction(), 0),
                    0.7,
                    1 + 2.5 * random.Fraction(),
                    (size, size * (2.3 + 1.2 * random.Fraction()), 3 + 3 * random.Fraction()),
                    0.35 + 0.25 * random.Fraction(),
                    9 + 7 * random.Fraction(),
                    1));
            }
        }
        Settles = _puffs.Count == 0 ? Approach : _puffs.Max(puff => puff.Gone);
    }

    /// <summary>How long after its warning it reaches the trail, in seconds.</summary>
    public double Approach { get; }

    /// <summary>The wall's foot, where it comes out onto the glacier.</summary>
    public V3 Foot { get; private set; }

    /// <summary>How long its path is, and how far along it the trail is, in metres.</summary>
    public double Length { get; }

    public double ToTrail { get; }

    /// <summary>When its last powder has gone, in seconds from its warning.</summary>
    public double Settles { get; }

    public IReadOnlyList<V3> Path => _path;

    public IReadOnlyList<Puff> Puffs => _puffs;

    /// <summary>The way across the valley, level, to the wall an avalanche over <paramref name="zone"/>
    /// comes down on <paramref name="trail"/>: Nuptse's, on the right going up the valley (+x), for its
    /// slope; the West Shoulder's, on the left; and for a stretch that names neither, whichever of the
    /// two rises higher within <see cref="UpTheWall"/> of the trail (<paramref name="wall"/>'s heights).</summary>
    public static V3 Wall(string zone, V3 trail, Func<double, double, double> wall)
    {
        if (zone.Contains("nuptse", StringComparison.OrdinalIgnoreCase))
        {
            return new V3(1, 0, 0);
        }
        if (zone.Contains("shoulder", StringComparison.OrdinalIgnoreCase))
        {
            return new V3(-1, 0, 0);
        }
        double Highest(double side)
        {
            var top = double.NegativeInfinity;
            for (var out_ = 0.0; out_ <= UpTheWall; out_ += 10)
            {
                var y = wall(trail.X + side * out_, trail.Z);
                if (double.IsFinite(y))
                {
                    top = Math.Max(top, y);
                }
            }
            return top;
        }
        return new V3(Highest(1) >= Highest(-1) ? 1 : -1, 0, 0);
    }

    /// <summary>When its front passes <paramref name="along"/> metres down its path, in seconds from
    /// its warning: before the warning up the wall, at <see cref="Approach"/> at the trail, slowing
    /// after it.</summary>
    public double Born(double along)
    {
        if (along <= ToTrail)
        {
            return Approach - (ToTrail - along) / Speed;
        }
        var past = Math.Min((along - ToTrail) / Runout, 0.95);
        return Approach - Math.Log(1 - past) * Runout / Speed;
    }

    /// <summary>Where its front is <paramref name="seconds"/> after its warning, metres down its path.</summary>
    public double Front(double seconds)
    {
        if (seconds <= Approach)
        {
            return ToTrail - (Approach - seconds) * Speed;
        }
        return ToTrail + Runout * (1 - Math.Exp(-(seconds - Approach) * Speed / Runout));
    }

    /// <summary>The point <paramref name="along"/> metres down its path.</summary>
    public V3 Point(double along)
    {
        var s = Math.Clamp(along, 0, Length);
        for (var index = 1; index < _path.Count; index++)
        {
            if (s <= _lengths[index] || index == _path.Count - 1)
            {
                var span = _lengths[index] - _lengths[index - 1];
                var share = span > 1e-9 ? (s - _lengths[index - 1]) / span : 0;
                return _path[index - 1].Lerp(_path[index], Math.Clamp(share, 0, 1));
            }
        }
        return _path[^1];
    }

    /// <summary>How hard the picture shakes <paramref name="seconds"/> after its warning, where it
    /// comes down: a rumble as it comes, strongest as it reaches the trail.</summary>
    public double Shake(double seconds)
    {
        if (seconds < 0)
        {
            return 0;
        }
        if (seconds < Approach)
        {
            return 0.3 + 0.4 * seconds / Math.Max(Approach, 1e-6);
        }
        return 0.7 * Math.Exp(-(seconds - Approach) * 0.8);
    }
}

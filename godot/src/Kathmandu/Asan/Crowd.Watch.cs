using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Counts what an eye would catch in the crowd's movement: jitter, moonwalking, bodies in bodies.</summary>
internal sealed partial class Crowd
{
    private sealed class Trace
    {
        internal float Yaw, Turned, Speed, High;
        internal Clip Clip;
        internal bool Seen;
    }

    private readonly Dictionary<Soul, Trace> _traces = [];
    private readonly Dictionary<string, float> _tally = [];

    private readonly Dictionary<(int, int), float> _holds = [];

    private void Tally(string name, bool yes = true, float by = 1)
    {
        if (yes) _tally[name] = _tally.GetValueOrDefault(name) + by;
    }

    /// <summary>One look at everybody, after <see cref="Step"/>. Used by the checks only.</summary>
    internal void Watch(float dt)
    {
        if (_ways is null || !_walking!.IsCompletedSuccessfully || !_riding!.IsCompletedSuccessfully) return;
        Tally("seconds", true, dt);
        foreach (var s in _souls)
        {
            if (!_traces.TryGetValue(s, out var t)) _traces[s] = t = new Trace();
            bool walks = !s.Away && !s.There && !s.Keeper && s.Ride is null;
            float high = _ways.Floor(s.At, s.At.Y);
            if (walks && t.Seen)
            {
                float turned = Mathf.AngleDifference(t.Yaw, s.Yaw);
                Tally("walking", true, dt);
                Tally("paces", true, s.Speed * dt);
                Tally("twitch", turned * t.Turned < 0 && Min(Abs(turned), Abs(t.Turned)) > .008f);
                Tally("jerk", Abs(s.Speed - t.Speed) > 2.5f * dt);
                Tally("sideways", s.Speed > .35f && Abs(Mathf.AngleDifference(s.Yaw, Atan2(s.Way.X, s.Way.Z))) > .9f, dt);
                Tally("step", Abs(high - t.High) > .012f);
                Tally("switch", s.Clip != t.Clip);
                Tally("held", s.Stuck > 1.5f, dt);
                if (s.Stuck > 1.5f) { var c = (s.At - Ason) / 3; var key = ((int)Round(c.X) * 3, (int)Round(c.Z) * 3); _holds[key] = _holds.GetValueOrDefault(key) + dt; }
                Tally("walled", !_ways.Free(s.At) && (s.Goal >= _gates || s.At.DistanceSquaredTo(_spots[Math.Max(0, s.Goal)].At with { Y = s.At.Y }) > 4), dt);
                t.Turned = Abs(turned) > .002f ? turned : 0;
            }
            (t.Seen, t.Yaw, t.Speed, t.Clip, t.High) = (walks, s.Yaw, s.Speed, s.Clip, high);
        }
        var afoot = _souls.Where(s => !s.Away && s.Ride is null).ToArray();
        for (int i = 0; i < afoot.Length; i++)
            for (int j = 0; j < i; j++)
            {
                var (a, b) = (afoot[i], afoot[j]);
                float d = ((a.At - b.At) with { Y = 0 }).LengthSquared();
                if (a.Keeper && b.Keeper || d > .1f) continue;
                Tally("inside", d < .3f * .3f, dt);
                Tally("inside, one standing", d < .3f * .3f && (a.There || a.Keeper || b.There || b.Keeper), dt);
            }
        foreach (var r in _rides)
        {
            if (r.Hidden) continue;
            Tally("rolling", true, dt);
            Tally("wheeled", true, r.Speed * dt);
            Tally("jammed", r.Wait > 5, dt);
            foreach (var s in afoot)
            {
                var d = (s.At - r.At) with { Y = 0 };
                if (Abs(d.Dot(r.Way)) >= r.Long || Abs(d.Dot(new(-r.Way.Z, 0, r.Way.X))) >= r.Wide + .05f) continue;
                Tally(s.Keeper ? "run over, seller" : s.There ? "run over, at a stall" : s.Stuck > .5f ? "run over, stuck" : "run over, walking", true, dt);
            }
        }
    }

    internal string Report()
    {
        float all = Max(1, _tally.GetValueOrDefault("walking")), rides = Max(1, _tally.GetValueOrDefault("rolling"));
        return string.Join(", ", _tally.OrderBy(t => t.Key).Select(t => FormattableString.Invariant($"{t.Key} {t.Value:F1}")))
            + FormattableString.Invariant($"; pace {_tally.GetValueOrDefault("paces") / all:F2} m/s afoot, {_tally.GetValueOrDefault("wheeled") / rides:F2} on wheels, {Cost:F2} ms a frame; held most at ")
            + string.Join(" ", _holds.OrderByDescending(h => h.Value).Take(14).Select(h => FormattableString.Invariant($"({h.Key.Item1},{h.Key.Item2}) {h.Value:F0}")));
    }

    /// <summary>The square from above: # walls and stalls, o a seller, s a spot, digits decimetres to spare.</summary>
    internal string Map(int reach)
    {
        var text = new System.Text.StringBuilder();
        for (float z = -reach; z <= reach; z += .5f)
        {
            text.Append(FormattableString.Invariant($"\n{z,6:F1} "));
            for (float x = -reach; x <= reach; x += .5f)
            {
                var p = Ason + P(x + .01f, z + .01f);
                int spot = _spots.FindIndex(s => _ways!.Name(s.At) >= 0 && _ways.Name(s.At) == _ways.Name(p));
                float room = _ways!.Room(p);
                text.Append(spot >= 0 ? _spots[spot].Keeper ? 'o' : _ways.Free(p) ? 's' : 'S' : !_ways.Free(p) ? '#' : room < .95f ? (char)('0' + (int)(room * 10)) : ' ');
            }
        }
        return text.ToString();
    }
}

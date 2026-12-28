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
    private readonly Dictionary<Haul, Vector3?> _borne = [];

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
            bool walks = !s.Away && !s.There && !s.Keeper && s.Ride is null && s.Haul is null;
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
        foreach (var s in _souls)
        {
            if (s.Away || s.Ride is not null) continue;
            float gap = s.At.Y - _grade.Height(s.At);
            if (s.Keeper && gap is > .12f and < .19f) gap = 0; // The shops' own platform
            Tally("hovering over 3 cm", Abs(gap) > .03f, dt);
            _tally["highest"] = Max(_tally.GetValueOrDefault("highest"), Abs(gap));
        }
        Bearing(dt);
        var afoot = _souls.Where(s => !s.Away && s.Ride is null).ToArray();
        for (int i = 0; i < afoot.Length; i++)
            for (int j = 0; j < i; j++)
            {
                var (a, b) = (afoot[i], afoot[j]);
                float d = ((a.Here - b.Here) with { Y = 0 }).LengthSquared();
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
            var you = (_player - r.Middle) with { Y = 0 };
            Tally("run over, the player", Abs(you.Dot(r.Way)) < r.Long && Abs(you.Dot(new(-r.Way.Z, 0, r.Way.X))) < r.Wide, dt);
            foreach (var s in afoot)
            {
                var d = (s.At - r.Middle) with { Y = 0 };
                if (s == r.Rider || Abs(d.Dot(r.Way)) >= r.Long || Abs(d.Dot(new(-r.Way.Z, 0, r.Way.X))) >= r.Wide + .05f) continue;
                Tally(s.Keeper ? "run over, seller" : s.There ? "run over, at a stall" : s.Stuck > .5f ? "run over, stuck" : "run over, walking", true, dt);
            }
        }
    }

    // A crate comes off the deck, over in his arms and down without a jump, from place to place.
    private void Bearing(float dt)
    {
        foreach (var h in _hauls)
        {
            Vector3? now = h.Hands is null || h.Cart.Hidden ? null : InArms(h).Origin, last = _borne.GetValueOrDefault(h);
            Tally("borne", now is not null, dt);
            // What he had in his arms at the first look didn't jump there.
            if (_borne.ContainsKey(h) && (now ?? last) is not null) Tally("crate flung", (now ?? h.Place.Origin).DistanceTo(last ?? h.Place.Origin) > .03f + 2 * dt);
            _borne[h] = now;
        }
    }

    internal bool Ready => _walking is { IsCompletedSuccessfully: true } && _riding is { IsCompletedSuccessfully: true };

    /// <summary>For pictures: the nth person whose work this is begins it now.</summary>
    internal (Vector3 At, float Yaw)? Stage(Clip clip, int nth)
    {
        var own = clip switch { Clip.Weigh or Clip.Pack => Clip.Tend, Clip.WeighLow => Clip.TendLow, _ => clip };
        var s = _souls.Where(s => s.Keeper && s.Own == own).Skip(nth).FirstOrDefault();
        if (s is null)
        {
            var does = clip switch { Clip.Look => Clip.Choose, Clip.LookLow => Clip.ChooseLow, Clip.Photo => Clip.Pray, _ => clip };
            int k = Enumerable.Range(0, _spots.Count).Where(i => !_spots[i].Keeper && _spots[i].Does == does).Skip(nth).FirstOrDefault(-1);
            if (k < 0) return null;
            foreach (var o in _souls) if (!o.Keeper && o.Goal == k) (o.Goal, o.There, o.Set, o.Away, o.Gone) = (-1, false, false, true, 1e9f);
            s = _souls.Where(o => !o.Keeper && o.Ride is null && o.Haul is null && !o.Set && o.Clip is Clip.Stand or Clip.Walk or Clip.WalkBag && !o.Keeper && o.Ride is null
                && (clip == Clip.Photo ? (o.Look.Role & Role.Visitor) != 0 : (o.Look.Role & (Role.Visitor | Role.Pupil | Role.Porter)) == 0)).Skip(nth * 7).First();
            if (s.Goal >= 0 && s.Goal < _gates) _taken[s.Goal] = false;
            _taken[k] = true;
            s.Bagged = clip is Clip.Choose or Clip.ChooseLow;
            (s.Goal, s.There, s.Set, s.Away, s.At, s.Yaw, s.Swing, s.Stay, s.Laden) = (k, true, true, false, _spots[k].At, _spots[k].Yaw, 0, 0, false);
        }
        Release(s);
        if (_spots[s.Goal].Kit is { } kit)
            for (int i = 0; i < kit.Wares.Length; i++) (kit.Wares[i].Gone, kit.Wares[i].Held, kit.Wares[i].At) = (clip is Clip.Tend or Clip.TendLow && i < 2 || clip == Clip.Offer || clip == Clip.Steam && i > 0, false, kit.Wares[i].Home);
        Play(s, clip, true);
        return (s.At, s.Yaw);
    }

    /// <summary>Where the nth woman on her way somewhere is now.</summary>
    internal (Vector3 At, float Yaw)? Woman(int nth) => _souls.Where(s => !s.Keeper && !s.There && !s.Away && s.Ride is null && s.Haul is null && s.Look.Rig.Woman).Skip(nth)
        .Select(s => ((Vector3, float)?)(s.At, s.Yaw)).FirstOrDefault();

    internal string Measure()
    {
        var text = new System.Text.StringBuilder();
        foreach (var rig in _looks.Select(l => l.Rig).Distinct())
        {
            float Low(Transform3D[] pose)
            {
                float low = 9;
                for (int i = 0; i < rig.Body.Points.Length; i++)
                {
                    float y = 0;
                    for (int k = 0; k < 4; k++)
                        if (rig.Body.Weights[i * 4 + k] is > 0 and var w) y += w * (pose[rig.Body.Bones[i * 4 + k]] * rig.Bind[rig.Body.Bones[i * 4 + k]].AffineInverse() * rig.Body.Points[i]).Y;
                    low = Min(low, y);
                }
                return low;
            }
            text.Append(FormattableString.Invariant($"\n{rig.Id} bind {rig.Body.Points.Min(p => p.Y):F3} stand {Low(rig.Stand):F3} walk {rig.Walk.Min(Low):F3}..{rig.Walk.Max(Low):F3} crown {rig.Stand[rig.Crown].Origin.Y:F2} bones {rig.Count}"));
        }
        foreach (var g in _spots.GroupBy(s => (s.Does, s.Keeper))) text.Append(FormattableString.Invariant($"\n{g.Key} {g.Count()} floor {g.Min(s => s.At.Y - _grade.Height(s.At)):F3}..{g.Max(s => s.At.Y - _grade.Height(s.At)):F3}"));
        // How far each hand stays from what its gestures touch, for every build of figure.
        foreach (var moves in _looks.Select(l => l.Moves).Distinct())
            foreach (var clip in Enum.GetValues<Clip>())
                if (new Acting(_looks.First(l => l.Moves == moves).Rig).Miss(clip, moves) is { By: > .004f } miss) text.Append(FormattableString.Invariant($"\n{clip} misses by {miss.By * 100:F1} cm at {miss.When:F1} s"));
        return text.ToString();
    }

    internal int Kinds => _looks.Count;

    /// <summary>For pictures: one figure of a look by itself, standing at ease, and the file name of its rig's material.</summary>
    internal (Node3D Body, string Rig, float Tall) Portrait(int look, int level, float seed)
    {
        var l = _looks[look];
        var dye = Shade(l.Dyes[0]);
        var (from, count) = l.Rows[Clip.Wait];
        float row = from + count / 20;
        if ((l.Role & Role.Visitor) != 0) seed += 2;
        return (new MultiMeshInstance3D
        {
            Multimesh = new()
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = l.Meshes[level], InstanceCount = 1,
                Buffer = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, dye.R, dye.G, dye.B, 0, row, row, 0, seed]
            },
            MaterialOverride = l.Material
        }, l.Rig.Id, l.Rig.Stand[l.Rig.Crown].Origin.Y * (l.Size < 1 ? 1.02f : 1));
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

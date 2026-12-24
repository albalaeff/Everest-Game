using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Swayambhu;
using Everest.Kathmandu.Asan;
using Godot;
using static System.MathF;
using N2 = System.Numerics.Vector2;

namespace Everest.Swayambhu;

/// <summary>What each of them came for: up the stair on the left, round the stupa clockwise, a prayer here and a picture there,
/// and down again.</summary>
internal sealed partial class Pilgrims
{
    /// <summary>A place to stop: where, facing which way, and what for.</summary>
    internal sealed class Spot(N2 at, float yaw, Clip does)
    {
        internal readonly N2 At = at;
        internal readonly float Yaw = yaw;
        internal readonly Clip Does = does;
        internal bool Taken;
    }

    // A line on the ground to walk along, measured from its beginning.
    private sealed class Track
    {
        private readonly N2[] _p;
        private readonly float[] _far;
        private readonly bool _closed;
        internal float Length => _far[^1];

        internal Track(IReadOnlyList<N2> points, bool closed = false)
        {
            _p = closed ? [.. points, points[0]] : [.. points];
            _closed = closed;
            _far = new float[_p.Length];
            for (int i = 1; i < _p.Length; i++) _far[i] = _far[i - 1] + N2.Distance(_p[i - 1], _p[i]);
        }

        internal N2 At(float far)
        {
            far = _closed ? Mathf.PosMod(far, Length) : Mathf.Clamp(far, 0, Length);
            int i = Array.BinarySearch(_far, far);
            if (i < 0) i = ~i;
            i = Math.Clamp(i, 1, _p.Length - 1);
            float whole = _far[i] - _far[i - 1];
            return whole < 1e-5f ? _p[i] : N2.Lerp(_p[i - 1], _p[i], (far - _far[i - 1]) / whole);
        }

        /// <summary>How far along the nearest place is, near where one was before.</summary>
        internal float Nearest(N2 p, float was, float back, float on)
        {
            float best = was, least = 1e9f;
            // An open way has nothing before its beginning.
            for (float d = _closed ? was - back : Max(0, was - back); d <= was + on; d += .12f)
            {
                if (N2.DistanceSquared(At(d), p) is var off && off >= least) continue;
                (best, least) = (d, off);
            }
            return best;
        }
    }

    private const float Lead = .2f;
    private Walks _above = null!, _below = null!;
    private Track _wheels = null!;
    private readonly List<Track> _rounds = [];
    private readonly List<Spot> _spots = [];
    private readonly float[] _strikes = new float[64];
    private Spot _flowers = null!;
    private static readonly N2 Gate = new(290.5f, 50);
    private readonly List<(float Off, float Room)> _others = [];
    // The tables on the landings and who sits by them, as places to keep clear of.
    private readonly List<Vector3> _stalls = [];
    private float _hour = -1;
    private int _wanted;

    private static N2 Flat(Vector3 p) => new(p.X, p.Z);
    private static float Heading(N2 way) => Atan2(way.X, way.Y);

    private void Learn()
    {
        _above = new Walks(_place.Hard, new(-57, -97), new(40, 35), 0, p => HillPlan.Outside(HillPlan.Platform, p) < -.35f);
        _below = new Walks(_place.Hard, new(247, 31), new(296, 68), HillPlan.Foot, p => HillPlan.Terrace(p) < -.4f);
        // Along the wheels at an arm's length, and out round the shrines between them.
        var way = new List<N2>();
        var racks = _place.Racks.Select(r => (r.Place, r.Half, Bearing: Bearing(r.Place.Origin))).OrderByDescending(r => r.Bearing).ToArray();
        float Gap(int i)
        {
            var (a, b) = (racks[i], racks[(i + 1) % racks.Length]);
            return a.Bearing - (b.Bearing - (i == racks.Length - 1 ? Tau : 0)) - Atan2(a.Half, 13.6f) - Atan2(b.Half, 13.6f);
        }
        for (int i = 0; i < racks.Length; i++)
        {
            var (place, half, bearing) = racks[i];
            // Beside a shrine they have to be out in time to pass its steps.
            bool before = Gap((i + racks.Length - 1) % racks.Length) > .08f, after = Gap(i) > .08f;
            float from = half - (before ? .56f : 0), to = -half + (after ? .56f : 0);
            for (int k = 0; k < 5; k++) way.Add(Flat(place * new Vector3(Mathf.Lerp(from, to, k / 4f), 0, .52f)));
            if (!after) continue;
            float next = racks[(i + 1) % racks.Length].Bearing - (i == racks.Length - 1 ? Tau : 0), wide = Atan2(half, 13.6f), other = Atan2(racks[(i + 1) % racks.Length].Half, 13.6f);
            for (float a = bearing - wide - .006f; a > next + other; a -= .04f) way.Add(Flat(Grounds.Out(a, 15.12f)));
        }
        // Corners walked, not turned on a heel.
        for (int pass = 0; pass < 3; pass++) way = [.. Enumerable.Range(0, way.Count).Select(i => way[(i + way.Count - 1) % way.Count] * .25f + way[i] * .5f + way[(i + 1) % way.Count] * .25f)];
        _wheels = new Track(way, true);
        // And wider rounds, past the towers and the votive stupas that stand in the way.
        for (float wide = 16; wide < 18.2f; wide += .7f)
        {
            const int parts = 20;
            var via = Enumerable.Range(0, parts).Select(i => _above.Near(_above.Free(Flat(Grounds.Out(-i * Tau / parts, wide))))).ToArray();
            var round = new List<N2>();
            for (int i = 0; i < parts; i++) if (_above.Way(via[i], via[(i + 1) % parts]) is { } part) round.AddRange(part.SkipLast(1));
            _rounds.Add(new Track(Eased(round), true));
        }
        void Stop(float x, float z, float yaw, Clip does) => _spots.Add(new(_above.Near(new(x, z)), yaw, does));
        foreach (var (_, bearing, large) in Grounds.Shrines)
            foreach (int side in large ? new[] { -1, 1 } : [0])
            {
                var p = Grounds.Out(bearing + side * .036f, 16.15f);
                Stop(p.X, p.Z, bearing + PI, Clip.Pray);
            }
        foreach (float x in new[] { -.75f, .75f })
        {
            var p = Forge.At(-19.6f, 0, -17.2f, .86f) * new Vector3(x, 0, 3.85f);
            Stop(p.X, p.Z, .86f + PI, Clip.Pray);
        }
        Stop(29.8f, 3.4f, -PI / 2, Clip.Pray);
        foreach (var (x, z) in new[] { (20.6f, .6f), (17.5f, 6.8f), (-2.5f, 17.6f), (-19.5f, -8), (6, -21.5f), (30.5f, -2.5f) }) Stop(x, z, Heading(HillPlan.Stupa - new N2(x, z)), Clip.Photo);
        foreach (var (x, z, yaw) in new[] { (33.4f, 11.6f, .9f), (13, 26.4f, .3f), (-4, 31.4f, .1f), (39, -16, 1.6f), (-26.5f, 21.2f, -.5f) }) Stop(x, z, yaw, Clip.Stand);
        for (int i = 0; i < _place.Gifts.Count; i++)
        {
            Vector3 top = _place.Gifts[i].Top, stool = _place.Stools[i].At, half = (stool - top) with { Y = 0 } / 2;
            for (int k = -1; k <= 2; k++) _stalls.Add(new Vector3(top.X, stool.Y, top.Z) + half * k);
        }
        var table = _place.Gifts.First(g => g.Gift == Gift.Flowers).Top;
        _flowers = new(_below.Near(new(table.X, table.Z + .95f)), PI, Clip.Stand);
        for (int i = 0; i < _looks.Length; i++)
        {
            // Where in the walk the left foot has just come down.
            var rig = _looks[i].Rig;
            int first = 0;
            for (int f = 0; f < rig.Walk.Length; f++) if (rig.Walk[f][rig.Legs[0].End].Origin.Z > rig.Walk[first][rig.Legs[0].End].Origin.Z) first = f;
            _strikes[i] = (float)first / rig.Walk.Length;
        }
    }

    // The same way with its corners cut as people cut them, but not into anything.
    private List<N2> Eased(List<N2> way)
    {
        var fine = new List<N2>();
        for (int i = 0; i < way.Count; i++)
        {
            N2 a = way[i], b = way[(i + 1) % way.Count];
            int n = Math.Max(1, (int)(N2.Distance(a, b) / .5f));
            for (int k = 0; k < n; k++) fine.Add(N2.Lerp(a, b, (float)k / n));
        }
        for (int pass = 0; pass < 6; pass++)
            for (int i = 0; i < fine.Count; i++)
            {
                var mid = (fine[(i + fine.Count - 1) % fine.Count] + fine[(i + 1) % fine.Count]) / 2;
                if (_above.Clear(mid) >= Math.Min(Walks.Room + .1f, _above.Clear(fine[i]))) fine[i] = mid;
            }
        return fine;
    }

    private static float Bearing(Vector3 p) => Atan2(p.X - HillPlan.Stupa.X, p.Z - HillPlan.Stupa.Y);

    // ------------------------------------------------------------------ the day

    // Before work and at dusk the hill is full, at noon half of them have gone home, at night a few old ones are left.
    private static float Busy(float hour) =>
        Mathf.Lerp(.08f, 1, Mathf.SmoothStep(4.2f, 5.8f, hour)) - .3f * Mathf.SmoothStep(8.5f, 10.5f, hour) + .3f * Mathf.SmoothStep(15, 17, hour) - .92f * Mathf.SmoothStep(18.8f, 21.8f, hour);

    private void Hours(float hour)
    {
        _wanted = (int)Round(Busy(hour) * _souls.Count(s => !s.Seated));
        // When the clock is put on, they are found where they would be by then.
        bool jumped = _hour < 0 || Abs(Mathf.PosMod(hour - _hour + 12, 24) - 12) > .3f;
        _hour = hour;
        if (!jumped) return;
        bool shops = hour is > 5.2f and < 19.6f;
        int n = 0;
        foreach (var spot in _spots) spot.Taken = false;
        foreach (var s in _souls)
        {
            if (s.Seated) { s.Away = !shops; continue; }
            s.Away = n++ >= _wanted;
            s.Spot = null;
            if (!s.Away) Arrive(s, n % 5 < 3 ? 2 : n % 2 == 0 ? 1 : 3);
        }
    }

    // Puts somebody into the middle of the visit: 0 at the foot, 1 on the way up, 2 at the stupa, 3 on the way down.
    private void Arrive(Soul s, int stage)
    {
        (s.OnStair, s.Going, s.Speed, s.Swing) = (stage is 1 or 3, default, 0, 0);
        (s.Clip, s.Was, s.Blend, s.Frame) = (Clip.Stand, Clip.Stand, 1, Roll(0, 10));
        if (s.OnStair)
        {
            for (int i = 0; i < 20; i++)
            {
                s.Along = Roll(12, HillPlan.Length - 12);
                if (!_souls.Exists(o => o != s && o.OnStair && !o.Away && Abs(o.Along - s.Along) < 4)) break;
            }
            s.Off = (stage == 1 ? 1 : -1) * Roll(.95f, 2);
            var p = HillPlan.OnStair(s.Along, s.Off, false);
            s.At = new(p.X, p.Y, p.Z);
            var up = HillPlan.Line(s.Along).Up;
            s.Yaw = Heading(stage == 1 ? up : -up);
            (s.Level, s.WasLevel) = (p.Y, p.Y);
        }
        else if (stage == 2)
        {
            float at = 0;
            N2 p = default;
            for (int i = 0; i < 20; i++)
            {
                p = _wheels.At(at = Roll(0, _wheels.Length));
                if (!_souls.Exists(o => o != s && !o.OnStair && !o.Away && N2.Distance(Flat(o.At), p) < 1.2f)) break;
            }
            s.At = new(p.X, 0, p.Y);
            s.Yaw = Heading(_wheels.At(at + .4f) - p);
        }
        else s.At = new(Gate.X, HillPlan.Foot, Gate.Y);
        s.Life = Life(s, stage);
    }

    // Whoever went home comes back when the hill fills up again, through the gate, when nobody looks.
    private bool Back(Soul s)
    {
        if (s.Seated || _souls.Count(o => !o.Seated && !o.Away) >= _wanted || _visitor.DistanceTo(new(Gate.X, HillPlan.Foot, Gate.Y)) < 45 || _dice.NextSingle() > _dt * .2f) return false;
        s.Away = false;
        Arrive(s, 0);
        return true;
    }

    private IEnumerator<bool> Life(Soul s, int stage)
    {
        while (true)
        {
            switch (stage)
            {
                case 0:
                    foreach (var _ in Below(s)) yield return true;
                    break;
                case 1 or 3:
                    foreach (var _ in Stair(s, stage == 1)) yield return true;
                    break;
                default:
                    foreach (var _ in Above(s)) yield return true;
                    break;
            }
            stage = (stage + 1) % 4;
        }
    }

    private IEnumerable<bool> Below(Soul s)
    {
        foreach (var _ in Go(s, _below.Near(Gate + new N2(Roll(-1, 1), Roll(-4, 3))))) yield return true;
        if (_souls.Count(o => !o.Seated && !o.Away) > _wanted && _visitor.DistanceTo(s.At) > 40) { s.Away = true; yield return true; }
        foreach (var _ in Stay(s, Roll(2, 6))) yield return true;
        // Most buy a garland for the shrines before they climb.
        if (!_flowers.Taken && _dice.NextSingle() < .6f) foreach (var _ in Visit(s, _flowers)) yield return true;
        var foot = HillPlan.OnStair(.6f, Roll(.95f, 2), false);
        foreach (var _ in Go(s, _below.Near(new(foot.X, foot.Z)))) yield return true;
    }

    private IEnumerable<bool> Above(Soul s)
    {
        bool wheels = !s.Foreign && _dice.NextSingle() < .7f, beads = !s.Foreign && !wheels && _dice.NextSingle() < .7f;
        var track = wheels ? _wheels : _rounds[_dice.Next(_rounds.Count)];
        float length = track.Length, at;
        var here = Flat(s.At);
        at = track.Nearest(here, 0, 0, length);
        if (N2.Distance(track.At(at), here) > 1.5f)
        {
            // Joins the others a little ahead of where the way in meets them.
            at += 1.5f;
            foreach (var _ in Go(s, track.At(at))) yield return true;
        }
        for (int more = _dice.Next(1, 4); more > 0;)
        {
            float rounds = s.Foreign ? Roll(.3f, .9f) : Roll(.7f, 2.2f);
            foreach (var _ in Follow(s, track, at, rounds * length, beads ? Clip.WalkBeads : Clip.Walk, wheels)) yield return true;
            for (int k = _dice.Next(1, 3); k > 0; k--)
            {
                var free = _spots.Where(p => !p.Taken && (s.Foreign ? p.Does != Clip.Pray : p.Does != Clip.Photo || _dice.NextSingle() < .2f)).OrderBy(p => N2.Distance(p.At, Flat(s.At)) + Roll(0, 25)).FirstOrDefault();
                if (free is not null) foreach (var _ in Visit(s, free)) yield return true;
            }
            if (--more == 0) break;
            at = track.Nearest(Flat(s.At), 0, 0, length) + 1.5f;
            foreach (var _ in Go(s, track.At(at))) yield return true;
        }
        var head = HillPlan.OnStair(HillPlan.Length + .5f, -Roll(.95f, 2), false);
        foreach (var _ in Go(s, _above.Near(new(head.X, head.Z)))) yield return true;
    }

    private IEnumerable<bool> Visit(Soul s, Spot spot)
    {
        spot.Taken = true;
        s.Spot = spot;
        foreach (var _ in Go(s, spot.At)) yield return true;
        foreach (var _ in Turn(s, spot.Yaw)) yield return true;
        foreach (var _ in Stay(s, Roll(.5f, 2.5f))) yield return true;
        if (spot.Does != Clip.Stand)
        {
            Play(s, spot.Does);
            for (int loops = spot.Does == Clip.Pray ? _dice.Next(1, 4) : 1; s.Loops < loops;) { Rest(s); yield return true; }
        }
        foreach (var _ in Stay(s, spot.Does == Clip.Stand ? Roll(5, 14) : Roll(1, 4))) yield return true;
        spot.Taken = false;
        s.Spot = null;
    }

    private void Rest(Soul s) => (s.Speed, s.Going) = (0, default);

    private IEnumerable<bool> Stay(Soul s, float seconds)
    {
        Play(s, Clip.Stand);
        for (float end = _time + seconds; _time < end;) { Rest(s); yield return true; }
    }

    private IEnumerable<bool> Turn(Soul s, float yaw)
    {
        for (float end = _time + 4; _time < end;)
        {
            float off = Abs(Mathf.AngleDifference(s.Yaw, yaw));
            if (off < .06f && Abs(s.Swing) < .15f) break;
            Play(s, off > .35f || s.Clip == Clip.Shuffle && off > .1f ? Clip.Shuffle : Clip.Stand);
            Rest(s);
            Face(s, yaw, _dt);
            yield return true;
        }
        s.Swing = 0;
        Play(s, Clip.Stand);
    }

    // ------------------------------------------------------------------ over the paving

    private IEnumerable<bool> Go(Soul s, N2 to)
    {
        var walks = s.At.Y < HillPlan.Foot / 2 ? _below : _above;
        var from = Flat(s.At);
        if (N2.Distance(from, to) < .15f) yield break;
        var found = Task.Run(() => walks.Way(from, to));
        while (!found.IsCompleted && !Hurried) { Rest(s); yield return true; }
        if (found.Result is not { Count: > 1 } way) yield break;
        var track = new Track(way);
        foreach (var _ in Follow(s, track, 0, track.Length, Clip.Walk, false)) yield return true;
    }

    private IEnumerable<bool> Follow(Soul s, Track track, float at, float length, Clip gait, bool wheels)
    {
        float end = at + length, stuck = 0;
        while (true)
        {
            at = track.Nearest(Flat(s.At), at, .1f, .5f);
            float left = end - at;
            if (left < .14f) break;
            bool hand = wheels && Reaches(s);
            float pace = s.Pace * (hand ? .74f : gait == Clip.WalkBeads ? .86f : 1.02f);
            pace = Min(pace, Sqrt(2 * .9f * left) + .08f);
            // Held up at a corner, one looks less far ahead, but always at a place one hasn't reached yet.
            float far = Min(stuck > 1 ? .22f : .75f, left);
            while (far < left && N2.Distance(track.At(at + far), Flat(s.At)) < .15f) far = Min(far + .1f, left);
            Step(s, track.At(at + far), pace, hand ? Clip.WalkWheels : gait, wheels, hand, stuck > 5);
            s.Stuck = stuck = s.Speed < .15f ? stuck + _dt : Max(0, stuck - _dt * 3);
            yield return true;
        }
        s.Stuck = 0;
        Rest(s);
    }

    // Whether the prayer wheels are at hand.
    private bool Reaches(Soul s)
    {
        foreach (var (place, _, half) in _place.Racks)
        {
            if (place.Origin.DistanceSquaredTo(s.At) > 12) continue;
            var local = place.AffineInverse() * s.At;
            if (Abs(local.X - .1f) < half + .12f && local.Z is > .36f and < .72f) return true;
        }
        return false;
    }

    // One step towards a place, round whoever is in the way. All keep to their left when they meet, as on the roads.
    private void Step(Soul s, N2 to, float pace, Clip gait, bool known, bool wall, bool through)
    {
        N2 at = Flat(s.At), way = to - at;
        if (way.LengthSquared() < 1e-6f) return;
        way = N2.Normalize(way);
        N2 right = new(-way.Y, way.X), push = default;
        float slow = 1;
        void Mind(Vector3 other, N2 going, float room, float high = 1.2f)
        {
            if (Abs(other.Y - s.At.Y) > high) return;
            var off = Flat(other) - at;
            float d = off.Length();
            if (d > 2.4f) return;
            if (d < 1e-3f) (off, d) = (right * -.01f, .01f);
            if (d < room) push -= off / d * (room - d) * 3.2f;
            float ahead = N2.Dot(off, way), side = N2.Dot(off, right), closing = N2.Dot(s.Going - going, way);
            if (ahead < .1f || Abs(side) > room || closing < .02f) return;
            float near = 1 - Mathf.Clamp((ahead - room * .7f) / 1.7f, 0, 1);
            float by = wall || side > -.08f ? -1 : 1;
            push += right * by * near * (.35f + .5f * (1 - Abs(side) / room));
            slow = Min(slow, Mathf.Clamp((ahead - room * .75f) / 1.1f, .12f, 1));
        }
        if (!through)
        {
            foreach (var o in _souls) if (o != s && !o.Away) Mind(o.At, o.Going, o.Seated ? .75f : .56f);
            Mind(_visitor, default, .66f);
            if (_troop is { } troop)
                foreach (var m in troop.Monkeys) if (!m.Carried) Mind(new(m.At.X, m.At.Y, m.At.Z), default, .5f, .25f);
        }
        var want = way * pace * slow + push;
        if (want.Length() is var fast && fast > pace * 1.15f) want *= pace * 1.15f / fast;
        var change = want - s.Going;
        float most = 2.6f * _dt;
        s.Going = change.Length() <= most ? want : s.Going + N2.Normalize(change) * most;
        var next = at + s.Going * _dt;
        if (!known)
        {
            var walks = s.At.Y < HillPlan.Foot / 2 ? _below : _above;
            // Never into a wall: what of the step leads there is left out.
            if (walks.Clear(next) < Walks.Room - .08f && walks.Clear(next) < walks.Clear(at))
            {
                const float e = .15f;
                N2 out_ = new(walks.Clear(at + new N2(e, 0)) - walks.Clear(at - new N2(e, 0)), walks.Clear(at + new N2(0, e)) - walks.Clear(at - new N2(0, e)));
                if (out_.LengthSquared() > 1e-6f)
                {
                    out_ = N2.Normalize(out_);
                    s.Going -= out_ * Min(0, N2.Dot(s.Going, out_));
                    next = at + (s.Going + out_ * .1f) * _dt;
                }
            }
        }
        s.At = new(next.X, s.At.Y, next.Y);
        s.Speed = s.Going.Length();
        if (s.Speed > .12f) Face(s, Heading(s.Going), _dt);
        Play(s, s.Speed > (s.Clip == Clip.Stand ? .2f : .1f) ? gait : Clip.Stand);
    }

    // ------------------------------------------------------------------ up and down the stair

    private IEnumerable<bool> Stair(Soul s, bool up)
    {
        int w = up ? 1 : -1;
        if (!s.OnStair)
        {
            var (along, off) = HillPlan.Beside(Flat(s.At));
            // Beyond the last step the way is measured on in a straight line.
            var (end, on, left) = HillPlan.Line(HillPlan.Length);
            var beyond = Flat(s.At) - end;
            (s.Along, s.Off) = up ? (along, off) : (HillPlan.Length + N2.Dot(beyond, on), N2.Dot(beyond, left));
            (s.OnStair, s.Level, s.WasLevel) = (true, s.At.Y, s.At.Y);
        }
        else s.Blend = 1;
        float lane = w * Roll(.95f, 2.05f), parity = 0, pause = 0;
        bool begun = false;
        int flight = -1, rested = -1;
        while (up ? s.Along < HillPlan.Length + .4f : s.Along > .5f)
        {
            // The flight one is on, or the next one when the last is a step behind.
            int now = flight;
            if (now < 0 || Past(HillPlan.Flights[now]) > Deep(HillPlan.Flights[now]) + .9f)
            {
                now = -1;
                for (int i = 0; i < HillPlan.Flights.Count; i++)
                {
                    int k = up ? i : HillPlan.Flights.Count - 1 - i;
                    if (Past(HillPlan.Flights[k]) < Deep(HillPlan.Flights[k])) { now = k; break; }
                }
                if (now >= 0) flight = now;
            }
            var f = HillPlan.Flights[Math.Max(0, flight)];
            bool steep = f.Tread < .35f;
            float q = Past(f), tread = steep ? .286f : .41f, deep = Deep(f);
            // The figure's step and the stone's are the same to a centimetre.
            float first = up ? -.60f * tread : -.36f * tread, enter = first - .19f, leave = deep - f.Tread * (up ? .9f : .12f);
            var clip = up ? steep ? Clip.ClimbSteep : Clip.Climb : steep ? Clip.DescendSteep : Clip.Descend;
            bool steps = now >= 0 && q > enter && q < leave;
            float lands = Acting.Lands(up, tread), walked = s.Look.Rows[Clip.Walk].Count;
            if (steps && s.Clip != clip && s.Blend >= 1)
            {
                // Whichever foot is nearer to it takes the first step.
                float phase = s.Frame / walked - _strikes[s.Index];
                float Miss(int p) => Abs(Mathf.PosMod((q / f.Tread + p) / 2 - lands - phase + .5f, 1) - .5f);
                parity = s.Clip == Clip.Walk && Miss(1) < Miss(0) ? 1 : 0;
                Play(s, clip);
                // Whoever is found in the middle of a flight has been climbing it.
                if (!begun && q > 0) (s.Was, s.Blend) = (clip, 1);
            }
            begun = true;
            float cycle = Mathf.PosMod((q / f.Tread + parity) / 2, 1);
            if (!steps && Acting.Flight(s.Clip) is not null && s.Blend >= 1)
            {
                Play(s, Clip.Walk);
                s.Frame = Mathf.PosMod(cycle - lands + _strikes[s.Index], 1) * walked;
            }
            float Level(Clip c) => Acting.Flight(c) is null ? up == q < deep / 2 ? f.Low : f.High : up ? f.Low + q / f.Tread * f.Rise : f.High - q / f.Tread * f.Rise;
            if (Acting.Flight(s.Clip) is not null) s.Frame = cycle * Acting.StairFrames;
            if (Acting.Flight(s.Was) is not null) s.WasFrame = cycle * Acting.StairFrames;
            (s.Level, s.WasLevel) = (Level(s.Clip), Level(s.Was));
            // Two steps a second at most, fewer on the steep flights, and now and then a rest on a landing.
            bool landing = Acting.Flight(s.Clip) is null && s.Blend >= 1;
            float pace = s.Pace * (landing ? .95f : up ? steep ? .45f : .70f : steep ? .52f : .76f);
            if (landing && up && rested != flight && q < enter - .5f)
            {
                rested = flight;
                if (_dice.NextSingle() < (s.Elder ? .45f : steep ? .22f : .06f)) pause = Roll(4, 11);
            }
            if (pause > 0) (pause, pace) = (pause - _dt, 0);
            // Who is in the way, how far ahead and how far to the side, and where that leaves room to pass.
            _others.Clear();
            void Mind(float along, float off, float going, float room, bool first)
            {
                float ahead = (along - s.Along) * w;
                if (ahead is < -.35f or > 2.6f || ahead < .35f && !first) return;
                _others.Add((off, room));
                if (Abs(off - s.Off) > room - .04f || ahead > .7f && going >= s.Speed - .03f) return;
                pace = Min(pace, Max(ahead < .35f ? .05f : .12f, Max(going, 0) + Min((ahead - .6f) * .8f, 1)));
            }
            void Near(Vector3 p, float going, float room)
            {
                if ((p - s.At).LengthSquared() > 9) return;
                var (along, off) = HillPlan.Beside(Flat(p));
                Mind(along, off, going, room, true);
            }
            foreach (var o in _souls)
            {
                if (o == s || o.Away || o.Seated) continue;
                if (o.OnStair) { if (o.Off * w > 0) Mind(o.Along, o.Off, o.Speed, .6f, o.Seed > s.Seed); }
                else if (Abs(o.At.Y - s.At.Y) < 1) Near(o.At, 0, .6f);
            }
            foreach (var stall in _stalls) if (Abs(stall.Y - s.At.Y) < 1) Near(stall, 0, .62f);
            Near(_visitor, 0, .7f);
            if (_troop is { } troop) foreach (var m in troop.Monkeys) if (!m.Carried) Near(new(m.At.X, m.At.Y, m.At.Z), 0, .5f);
            float aim = Lane(s.Off * w, lane * w) * w;
            s.Speed = Mathf.MoveToward(s.Speed, pace, _dt * 1.5f);
            s.Off = Mathf.MoveToward(s.Off, aim, Mathf.Clamp(s.Speed * .6f, .10f, .32f) * _dt);
            s.Stuck = pause <= 0 && s.Speed < .15f ? s.Stuck + _dt : 0;
            s.Along += w * s.Speed * _dt;
            if (landing) Play(s, s.Speed > .1f ? Clip.Walk : Clip.Stand);
            var place = HillPlan.OnStair(s.Along, s.Off, false);
            var going_ = new N2(place.X, place.Z) - Flat(s.At);
            s.Going = _dt > 0 ? going_ / _dt : default;
            (s.At.X, s.At.Z) = (place.X, place.Z);
            var ahead_ = HillPlan.Line(Mathf.Clamp(s.Along + w * .5f, 0, HillPlan.Length)).Up;
            Face(s, Heading(ahead_ * w), _dt);
            yield return true;

            float Past(HillPlan.Flight g) => up ? s.Along - g.From : g.To - s.Along;
            static float Deep(HillPlan.Flight g) => g.To - g.From;

            // The lane nearest to one's own that nobody ahead is in, on the half of the stair where one keeps left.
            float Lane(float at, float own)
            {
                float best = Mathf.Clamp(at, .72f, 2.25f), least = 1e9f;
                void Try(float x)
                {
                    if (x is < .72f or > 2.25f || Abs(x - at) + .5f * Abs(x - own) is var far && far >= least) return;
                    foreach (var (off, room) in _others) if (Abs(off * w - x) < room - .02f) return;
                    (best, least) = (x, far);
                }
                Try(own);
                Try(at);
                foreach (var (off, room) in _others) { Try(off * w - room); Try(off * w + room); }
                return best;
            }
        }
        while (s.Blend < 1) yield return true;
        s.OnStair = false;
        s.At.Y = up ? 0 : HillPlan.Foot;
        s.Going = N2.Normalize(HillPlan.Line(up ? HillPlan.Length : 0).Up) * w * s.Speed;
    }
}

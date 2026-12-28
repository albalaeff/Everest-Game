using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Crowds;

internal sealed partial class Kora
{
    /// <summary>From one of a company to the next, side by side.</summary>
    private const float Abreast = .64f;
    // How fast a walk is taken up and given up, m/s², and how fast a body comes round, as a spring and at most.
    private const float Start = 3, Haste = 7, Spin = 3;
    // How long it takes to sit down or get up.
    private const float Down = 1.15f;

    /// <summary>Onward: clockwise seen from above, the stupa on the right.</summary>
    internal static Vector2 Onward(Vector2 at) => new Vector2(-at.Y, at.X) / Max(at.Length(), .01f);

    // How far out the line along the wall is, which has corners.
    private static float Line(float bearing)
    {
        const float side = Tau / BoudhaPlan.Sides;
        return (BoudhaPlan.Wall + Beside) / Cos(bearing - Round(bearing / side) * side);
    }

    // Where each walks in the company: how far before the first one, and how far out from the middle.
    private static (float Along, float Out) Beat(Party party, int place) => party.Souls.Length switch
    {
        1 => (0, 0),
        2 => (place * -.06f, (place == 0 ? -.5f : .5f) * Abreast),
        3 => (place * -.12f, (place == 0 ? 0 : place == 1 ? -1 : 1) * Abreast),
        // Two by two.
        _ => (place / 2 * -1.15f, (place % 2 == 0 ? -.5f : .5f) * Abreast)
    };

    private void Plan(Party party, float dt)
    {
        var first = party.Souls[0];
        switch (party.Stage)
        {
            case Stage.Come:
                if (party.Souls.All(s => s.Leg >= s.Way.Length)) party.Stage = Stage.Round;
                break;
            case Stage.Round:
                float on = Vector2.Dot(first.Going, Onward(first.At)) * dt;
                party.Left -= on;
                party.Next -= on;
                if (party.Souls.Any(s => s.Leg < s.Way.Length)) break;
                if ((party.Left <= 0 || _here > Wanted + 5) && Out(party)) break;
                if (party.Next > 0) break;
                party.Next = Roll(6, 16);
                if (Find(party, 5.5f, 24) is not { } halt) break;
                Take(party, halt);
                party.Next = Pause(party);
                break;
            case Stage.Stop:
                if (!party.Shared && party.Souls.FirstOrDefault(s => s.Halt is not null)?.Halt is { } at && party.Souls.Any(s => (s.At - at.Middle).LengthSquared() < 7)) Share(party, at);
                // Whoever finds the others closed round is let in: everybody shuffles on a little.
                if (party.Souls.Any(s => !s.There && s.Stuck > 1.3f && s.Halt is { Reason: Reason.Talk } h && (s.At - h.Middle).LengthSquared() < 4)) Share(party, first.Halt!);
                // The time counts once all of them are there, or have had the time to be.
                if (party.Souls.Any(s => s.Hears > 0)) break;
                if (party.Souls.All(s => s.There) || party.Souls.Any(s => s.There && s.Wait > 14)) party.Stay -= dt;
                if (party.Stay > 0 || party.Stay > -20 && party.Souls.Any(s => s.There && (s.Engaged || s.Pass.Heeds))) break;
                foreach (var s in party.Souls)
                {
                    Leave(s);
                    // Nobody sets off in the same instant as the others.
                    s.Wait = -Roll(.05f, .9f);
                }
                party.Stage = Stage.Round;
                (party.Speaker, party.Turn) = (-1, Roll(1, 6));
                break;
            case Stage.Leave:
                // Those who are right behind the first one there have come far enough.
                if (party.Souls.FirstOrDefault(s => s.Leg >= s.Way.Length) is not { } there) break;
                foreach (var s in party.Souls) s.There |= s.Leg == s.Way.Length - 1 && (s.At - there.At).LengthSquared() < 3 || s.Leg >= s.Way.Length;
                if (!party.Souls.All(s => s.There)) break;
                // Nobody goes before somebody's eyes. At the end of the lane they look out for a gap in the traffic, and if they are
                // still watched then, they have thought better of it.
                if (party.Souls.Any(s => Seen(s.At)))
                {
                    if ((party.Stay -= dt) > 0) break;
                    var lane = Lanes.MaxBy(l => Vector2.Dot(l, first.At));
                    foreach (var s in party.Souls)
                    {
                        var off = Body.LeftOf(-lane) * (Keep + Beat(party, s.Place).Out * .9f);
                        (s.Way, s.Leg, s.There) = ([lane * (Far - 3) + off, lane * Mouth + off], 0, false);
                    }
                    Settle(party);
                    party.Stage = Stage.Come;
                    break;
                }
                party.Stage = Stage.Away;
                foreach (var s in party.Souls) Forget(s);
                break;
        }
    }

    // Out by the next lane, if there is one just ahead: a turn to the left.
    private bool Out(Party party)
    {
        var at = party.Souls[0].At;
        foreach (var lane in Lanes)
        {
            var side = Body.LeftOf(lane);
            var mouth = lane * Mouth + side * Keep;
            // Nor by one the player looks down. There is another a quarter of the way on.
            if (Along(at, mouth) is < 3.5f or > 8 || Seen(lane * Far) || _parties.Exists(o => o.Stage == Stage.Leave && (o.Souls[0].At - lane * Far).LengthSquared() < 500)) continue;
            (party.Stage, party.Stay) = (Stage.Leave, Roll(6, 14));
            foreach (var s in party.Souls)
            {
                var (_, out_) = Beat(party, s.Place);
                // Whoever walks on the outside is on the left in the lane too.
                var off = side * (out_ * .95f);
                (s.Way, s.Leg) = ([mouth + off, lane * (Far + s.Place * .4f) + side * Keep + off], 0);
            }
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ one step

    private void Go(Soul s, float dt, Press? press, IReadOnlyList<Passer>? near)
    {
        var q = s.Pass;
        if (s.There || s.Sat > 0)
        {
            var was = s.At;
            if (s.There) Stay(s, dt); else Rise(s, dt);
            // Settling down in one's place is no reason to walk into anybody.
            if (s.At == was) return;
            var by = Apart(s, s.At - was, dt, was);
            s.At = was + (q.About && press is not null && near is not null ? press.Past(q, by, near) : by);
            return;
        }
        if (s.Wait < 0)
        {
            s.Wait = Min(0, s.Wait + dt);
            Still(s, dt);
            return;
        }
        s.Wait += dt;
        s.Eyes = null;
        s.Deed = s.Party.ByWall && s.Party.Stage == Stage.Round ? Deed.Wheels : Deed.Walk;
        // Whoever walks goes on from where they have been pushed to.
        if (q.Off != default) s.At += q.Absorb();
        var want = Want(s, out bool there);
        if (there)
        {
            // The first small step to their place is made in this same moment. Left out, it shows as a hitch in the turn.
            Arrive(s);
            Go(s, dt, press, near);
            return;
        }
        if ((s.Think -= dt) <= 0)
        {
            s.Think = .15f + .02f * (s.Id % 5);
            s.Veer = Stroll.Choose(s.At, want, new(s.Turned, s.Share), Others(s), at => Shut(s, at), Math.Clamp((s.Stuck - .5f) / 2, 0, 3));
        }
        // Bearing off and slowing down come on over a step, not from one tick to the next.
        s.Turned = Towards(s.Turned, s.Veer.Turn, 1.5f * dt);
        s.Share = Towards(s.Share, s.Veer.Share, (s.Veer.Share < s.Share ? 2.6f : 1.4f) * dt);
        var (sin, cos) = SinCos(s.Turned);
        var go = (want * cos + Body.LeftOf(want) * sin) * s.Share;
        if (q.About)
        {
            q.Errand = go;
            go = go * q.Pace + q.Drift;
        }
        float fast = go.Length(), faced = s.Yaw;
        if (fast > .12f) Turn(s, Body.Heading(go), dt);
        else Turn(s, s.Yaw + s.Swing * .12f, dt);
        // Nor does a shoulder come round into the player.
        if (q.About && press is not null && press.You.From(new(Centre + s.At, s.Yaw, q.Build)).Gap is < 0 and var gap && gap < press.You.From(new(Centre + s.At, faced, q.Build)).Gap)
            (s.Yaw, s.Swing) = (faced, 0);
        // A body goes the way it faces, and only a little to the side of it.
        var ahead = Body.Ahead(s.Yaw);
        var way = fast > .01f ? go / fast : ahead;
        float straight = Max(0, Vector2.Dot(ahead, way));
        s.Speed = Towards(s.Speed, fast * straight, Start * dt);
        way = Vector2.Normalize(Vector2.Lerp(ahead, way, Smooth((straight - .1f) / .65f)));
        var step = Apart(s, way * s.Speed * dt, dt, s.At);
        // Between a table and somebody each leads one into the other: what both leave open takes a few rounds to find.
        for (int i = 0; i < 3 && Skirt(s.At, step) is var along && along != step; i++) step = Apart(s, along, dt, s.At, push: false);
        if (q.About && press is not null && near is not null)
        {
            Tell(s);
            step = press.Past(q, step, near);
        }
        s.At += step;
        s.Going = dt > 0 ? step / dt : default;
        s.Stuck = want.Length() > .3f && step.Length() < .12f * dt ? s.Stuck + dt : Max(0, s.Stuck - 2 * dt);
        s.Speed = Min(s.Speed, step.Length() / dt + .25f);
    }

    /// <summary>What the player's coming through has to know of them.</summary>
    internal void Tell(Soul s)
    {
        var q = s.Pass;
        (q.At, q.Yaw, q.Going) = (Centre + s.At, s.Yaw, s.There ? default : s.Going);
        q.Busy = s.Sat > 0 ? Busy.Fixed : !s.There ? s.Deed == Deed.Wheels ? Busy.Wheel : Busy.Walking : s.Deed is Deed.Talk or Deed.Stand ? Busy.Idle : Busy.Browsing;
    }

    /// <summary>Where the stupa's middle is, for whoever counts from elsewhere.</summary>
    internal Vector2 Centre { get; init; }

    private static float Towards(float from, float to, float by) => Abs(to - from) <= by ? to : from + CopySign(by, to - from);

    // Turning right round, one keeps to the side already begun.
    private static void Turn(Soul s, float to, float dt)
    {
        float off = Body.Between(s.Yaw, to);
        if (Abs(off) > 2 && s.Swing * off < 0 && Abs(s.Swing) > .15f) off -= CopySign(Tau, off);
        s.Swing += Math.Clamp(off * Haste * Haste - 2 * Haste * s.Swing, -36, 36) * dt;
        s.Swing = Math.Clamp(s.Swing, -Spin, Spin);
        s.Yaw = Body.Between(0, s.Yaw + s.Swing * dt);
    }

    private static void Still(Soul s, float dt)
    {
        s.Speed = Towards(s.Speed, 0, Start * dt);
        s.Going = default;
        Turn(s, s.Yaw + s.Swing * .12f, dt);
    }

    private static void Arrive(Soul s)
    {
        (s.There, s.Wait, s.Turned, s.Share, s.Veer, s.Stuck) = (true, 0, 0, 1, Veer.None, 0);
        s.Deed = Deed.Stand;
    }

    // At their place: the last bit of the way with small steps, round to what they came for, and then they are at it.
    private void Stay(Soul s, float dt)
    {
        s.Wait += dt;
        s.Speed = Towards(s.Speed, 0, Start * dt);
        s.Going = default;
        if (s.Halt is not { } halt) { Turn(s, s.Yaw, dt); return; }
        Hear(s, dt);
        var look = Looks(s);
        bool bench = halt.Reason == Reason.Bench, talks = s.Hears > 0;
        // The seat is behind one who stands before it.
        var seat = halt.Spots[s.Spot];
        var front = seat + (bench ? Vector2.Normalize(look - seat) * Knees : default);
        var to = bench ? Vector2.Lerp(front, seat, Smooth(s.Sat)) : seat;
        var off = to - s.At;
        float far = off.Length();
        if (far > 1e-4f) s.At += off / far * Min(far, (s.Sat > 0 ? 1.2f : Math.Clamp(far * 2.2f, .06f, .4f)) * dt);
        float home = Body.Heading(look - to);
        Turn(s, talks && !bench ? Facing(s, home) : home, dt);
        bool set = far < .03f && Abs(Body.Between(s.Yaw, home)) < .12f;
        if (bench)
        {
            if (set || s.Sat > 0) s.Sat = Min(1, s.Sat + dt / Down);
            s.Deed = s.Sat > 0 ? Deed.Sit : Deed.Stand;
        }
        else if (talks) s.Deed = Deed.Talk;
        else if (set) s.Deed = At(halt);
        if (talks) { (s.Eyes, s.High) = (You, 1.62f); return; }
        s.High = halt.High;
        s.Eyes = s.Deed == Deed.Stand || halt.Reason != Reason.Talk ? look : null;
        if (halt.Reason is not (Reason.Talk or Reason.Bench) || s.Party.Speaker < 0 || s.Party.Souls.Length < 2) return;
        // Whoever listens looks at the one who speaks, and that one at one of the others.
        var other = s.Tells ? s.Party.Souls[(s.Place + 1 + (int)(s.Wait / 3.1f) % (s.Party.Souls.Length - 1)) % s.Party.Souls.Length] : s.Party.Souls[s.Party.Speaker];
        (s.Eyes, s.High) = (other.At, other.Sat > .5f ? 1.2f : 1.52f);
    }

    /// <summary>From the seat to where one stands before it.</summary>
    internal const float Knees = .36f;

    private void Rise(Soul s, float dt)
    {
        // Not into the arms of somebody who goes by.
        if (s.Sat > .97f)
        {
            var before = s.At + Body.Ahead(s.Yaw) * Knees * 1.6f;
            _by.Clear();
            Near(before, 2.6f, _by);
            foreach (var o in _by)
                for (float t = 0; t < 1.7f; t += .4f)
                    if (o.Party != s.Party && (o.At + o.Going * t - before).LengthSquared() < .4f) return;
        }
        s.Sat = Max(0, s.Sat - dt / Down);
        s.At += Body.Ahead(s.Yaw) * (Knees / Down * dt * 6 * s.Sat * (1 - s.Sat));
        (s.Deed, s.Eyes) = (s.Sat > .3f ? Deed.Sit : Deed.Stand, null);
        s.Wait = -Roll01(s) * .5f;
    }

    private static float Roll01(Soul s) => s.Id * .618f % 1;

    // ------------------------------------------------------------------ the way they want to go

    private Vector2 Want(Soul s, out bool there)
    {
        there = false;
        var party = s.Party;
        float pace = party.Pace;
        while (s.Leg < s.Way.Length)
        {
            var leg = s.Way[s.Leg] - s.At;
            float left = leg.Length();
            if (left < (s.Leg == s.Way.Length - 1 && party.Stage == Stage.Leave ? .4f : .8f)) { s.Leg++; continue; }
            // Out to the way in first, along the path, and not across everybody.
            if (s.Leg == 0 && s.Halt is { Within: true } && Along(s.At, s.Way[0]) is > 2 and < 60 and var ahead) return Aside(s, pace, s.Way[0].Length(), ahead);
            return leg / left * pace;
        }
        if (s.Halt is { } halt)
        {
            var spot = halt.Spots[s.Spot];
            // One comes to a bench from the front.
            if (halt.Reason == Reason.Bench) spot += Vector2.Normalize(halt.Look - spot) * Knees;
            var to = spot - s.At;
            float far = to.Length();
            if (far < .09f || far < .45f && s.Stuck > 1.2f) { there = true; return default; }
            if (!halt.Within && Along(s.At, spot) is > 1.7f and < 60 and var ahead) return Aside(s, pace, spot.Length(), ahead);
            return to / far * Min(pace, .24f + 1.5f * far);
        }
        if (party.Stage == Stage.Leave || party.Stage == Stage.Come) { there = party.Stage == Stage.Leave; return Onward(s.At) * pace; }

        // Round the stupa. Whoever is just passing somebody doesn't pull back to their own line yet.
        float r = s.At.Length(), bearing = Atan2(s.At.X, s.At.Y), back = 1 - Smooth((Max(Abs(s.Turned), Abs(s.Veer.Turn)) - .05f) / .2f);
        if (party.ByWall)
        {
            const float side = Tau / BoudhaPlan.Sides;
            var (sin, cos) = SinCos(Round(bearing / side) * side);
            // Away from a lamp or a bench first.
            float off = BoudhaPlan.FromWall(s.At.X, s.At.Y), over = .4f + 1.1f * Smooth((r - Outer) / .8f);
            // The hand passes over the wheels no faster than they are pushed.
            var round = new Vector2(-cos, sin) * (off < 1 ? pace * .8f : pace) + new Vector2(sin, cos) * (Math.Clamp((Beside - off) * 1.8f, -over, over) * back);
            return round * Min(1, (pace + .1f) / round.Length());
        }
        var (along, out_) = Beat(party, s.Place);
        // Whoever comes from a shop or a bench goes over to the path first, and then along it.
        float line = party.Track + out_, off_ = Max(0, Abs(r - Math.Clamp(r, Inner - .4f, Outer + .4f)));
        float most = .32f + 1.2f * Smooth(off_ / .8f), aside = Math.Clamp((line - r) * .6f, -most, most) * (off_ > .1f ? 1 : back);
        float quick;
        if (s.Place == 0)
        {
            // The first waits for whoever has fallen behind.
            float behind = 0;
            foreach (var o in party.Souls)
                if (o != s) behind = Max(behind, Lag(s, o) + Beat(party, o.Place).Along);
            quick = pace * (1 - Math.Clamp((behind - .7f) * .45f, 0, .7f));
        }
        else quick = pace * Math.Clamp(1 + (Lag(party.Souls[0], s) + along) * .55f, .35f, 1.4f);
        var go = Onward(s.At) * quick + s.At / Max(r, .01f) * aside;
        return go * Min(1, Max(quick, .5f) / go.Length());
    }

    // How far one of them is behind the first, along the way.
    private static float Lag(Soul first, Soul s)
    {
        float far = Along(s.At, first.At);
        return far > BoudhaPlan.Kora * PI ? far - BoudhaPlan.Kora * Tau : far;
    }

    // On along the path, and off it to one side only for the last few steps: the places on the way there are other people's.
    private static Vector2 Aside(Soul s, float pace, float line, float ahead)
    {
        float r = s.At.Length(), by = Lerp(line, Math.Clamp(r, Inner, Outer), Smooth((ahead - .8f) / 3.6f));
        return Vector2.Normalize(Onward(s.At) + s.At / r * Math.Clamp((by - r) * 1.8f, -1, 1)) * pace;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    // What it costs to walk where one had better not.
    private static float Shut(Soul s, Vector2 at)
    {
        float r = at.Length(), off = BoudhaPlan.FromWall(at.X, at.Y), cost = Off(at).Length() < Clear(s) ? 6 : 0;
        if (s.Halt is not null || s.Leg < s.Way.Length || s.Party.Stage is Stage.Come or Stage.Leave)
            return off is < .4f and > -1.7f && !(Abs(at.X) < BoudhaPlan.Gate - .35f && at.Y < 0)
                // Round the corner house of a lane, and not along its wall.
                || r > BoudhaPlan.Fronts - .5f && s.Halt is null && !BoudhaPlan.OnLane(at.X, at.Y, -.5f) ? 6 : cost;
        cost += Max(0, r - BoudhaPlan.KoraOut) * 2.2f;
        if (s.Party.ByWall) return cost + Max(0, .47f - off) * 14;
        // The strip along the wall is for those who turn the wheels; near the houses people stand.
        return cost + Max(0, BoudhaPlan.KoraIn - .1f - r) * 1.4f + (off < .5f ? 6 : 0) + (r > BoudhaPlan.KoraOut + .8f ? 5 : 0);
    }

    // How far one keeps from tables and racks. One sits down close to a bench.
    private static float Clear(Soul s) => s.Halt?.Reason == Reason.Bench ? .1f : .3f;

    // Along them rather than into them, however one is hustled.
    private static Vector2 Skirt(Vector2 at, Vector2 step)
    {
        var off = Off(at + step);
        float far = off.Length();
        return far is < .18f and > 1e-4f && Vector2.Dot(step, off) is < 0 and var into ? step - off * (into / (far * far)) : step;
    }

    private readonly List<Soul> _by = [];

    private List<Other> Others(Soul s)
    {
        _others.Clear();
        _by.Clear();
        Near(s.At, 5.5f, _by);
        var ahead = Body.Ahead(s.Yaw);
        foreach (var o in _by)
        {
            if (o == s) continue;
            var to = o.At - s.At;
            if (Vector2.Dot(to, ahead) < -.6f) continue;
            float room = o.Party == s.Party ? .43f : o.There ? .5f : .53f;
            // Two who take their places side by side come nearer than strangers in passing.
            if (s.Halt is not null && o.Halt == s.Halt) room = .42f;
            _others.Add(new(o.At, o.Going, room));
            // Nor does one go through between two who stand there together, unless one is in their midst already.
            if (o.There && o.Halt is { } halt && halt != s.Halt)
                foreach (var p in halt.Who)
                    if (p is { There: true } && p.Id > o.Id && (p.At - o.At).LengthSquared() < 1 && (p.At + o.At) / 2 is var middle && (middle - s.At).LengthSquared() > .16f)
                        _others.Add(new(middle, default, .45f));
        }
        foreach (var stray in Strays) if ((stray.At - s.At).LengthSquared() < 30) _others.Add(stray);
        return _others;
    }

    // Nobody walks into anybody: what of a step leads there is left out, and two who touch all the same move apart.
    private Vector2 Apart(Soul s, Vector2 step, float dt, Vector2 from, bool push = true)
    {
        _by.Clear();
        Near(from, .8f, _by);
        if (_by.Count < 2) return step;
        var you = new Body(from + step, s.Yaw, s.Pass.Build);
        foreach (var o in _by)
        {
            if (o == s) continue;
            var (gap, away, _) = you.From(new Body(o.At, o.Yaw, o.Pass.Build));
            const float keep = .035f;
            if (gap > keep) continue;
            float into = Vector2.Dot(step - (o.There ? default : o.Going * dt), away);
            if (into < 0) step -= away * (into * Smooth((keep - gap) / keep + .4f));
            // Whoever stands stays where they are.
            if (push && gap < .01f) step += away * Min(.012f - gap, (o.There ? .3f : .18f) * dt);
        }
        return step;
    }
}

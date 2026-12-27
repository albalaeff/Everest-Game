using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

// What the people make of the player coming through.
internal sealed partial class Press
{
    /// <summary>From how far off somebody minds who comes, before them and behind them.</summary>
    internal const float Eyesight = 3.4f, Hearing = .75f;
    private const float Touching = .03f;

    /// <summary>Where the wall behind somebody or the next person leaves them room, how much of what is asked they can give:
    /// the shoulders first, then the weight on the other leg, then half a step.</summary>
    private readonly record struct Grant(float Twist, float Sway, float Step, float All);

    private static Grant Give(Passer q, Vector2 outward, float need, IReadOnlyList<Passer> near, IGround ground)
    {
        if (need <= 0) return default;
        var home = q.Home;
        float reach = home.Reach(-outward), got = 0, twist = 0;
        float chest = Body.Between(q.Yaw, Body.Heading(-outward)), back = Body.Between(q.Yaw, Body.Heading(outward));
        float turn = MathF.Abs(chest) - (q.Open ? .5f : -.5f) < MathF.Abs(back) ? chest : back;
        turn = Math.Clamp(turn, -q.Reachable, q.Reachable);
        for (int i = 1; i <= 6 && got < need; i++)
        {
            float by = reach - (home with { Yaw = q.Yaw + turn * i / 6 }).Reach(-outward);
            if (by > got) (got, twist) = (by, turn * i / 6);
        }
        float sway = Math.Clamp(need - got, 0, q.Sway);
        // The feet stay, so only half of what the shoulders move is out of the way of the hips.
        got += sway * .75f;
        // Half a step, or only flat against the wall behind.
        float step = MathF.Min(need - got, q.Stride);
        if (step > .015f) step = MathF.Min(step, Room(q, home, outward, step, near, ground));
        if (step < .012f) step = 0;
        return new Grant(twist, sway, step, got + step);
    }

    /// <summary>How far somebody could step one way before a wall or the next person.</summary>
    private static float Room(Passer q, in Body body, Vector2 way, float far, IReadOnlyList<Passer> near, IGround ground)
    {
        float wide = q.Build.Half * MathF.Abs(Vector2.Dot(Body.Left(body.Yaw), way));
        float room = MathF.Min(far, ground.Clear(body.At, way, far + wide + .04f, q.Build.Deep) - wide - .017f);
        foreach (var r in near)
        {
            if (room <= 0) return 0;
            if (r == q || (r.Here - body.At).LengthSquared() > 1.7f) continue;
            float now = body.From(r.Body).Gap;
            for (float s = room; s > 0; s -= .06f)
            {
                float then = (body with { At = body.At + way * s }).From(r.Body).Gap;
                if (then > .05f || then >= now) break;
                room = s - .06f;
            }
        }
        return MathF.Max(0, room);
    }

    // Who has seen the player, and who of the walkers changes course.
    private static void Attend(Passer q, float dt, in Body you, Vector2 velocity, IReadOnlyList<Passer> near, IGround ground)
    {
        q.Rest = MathF.Max(0, q.Rest - dt);
        q.Jolt = MathF.Max(0, q.Jolt - dt / .6f);
        q.Kept -= dt;
        if (q.Kept < 0) (q.Aim, q.AimTwist, q.AimSwivel, q.AimLean, q.AimTuck, q.Haste, q.Backed) = (default, 0, 0, default, 0, 3.6f, false);
        float far = (you.At - q.Here).Length();
        // Whoever walks looks further ahead than whoever stands about.
        bool aware = far < (q.Busy == Busy.Walking ? 5.4f : Eyesight) && q.Sees(you.At) || far < Hearing || q.Jolt > 0;
        q.Seen = aware ? MathF.Min(1, q.Seen + dt * q.Temper / .22f) : MathF.Max(0, q.Seen - dt / 1.4f);
        float heed = q.Seen >= 1 || q.Notice > 0 && q.Seen > 0 ? Math.Clamp((Eyesight - far) / 1.6f, 0, 1) : 0;
        q.Notice += (heed - q.Notice) * (1 - MathF.Exp(-dt * (heed > q.Notice ? 7 : 2.2f)));
        if (q.Busy == Busy.Walking) Steer(q, dt, you, velocity, near, ground);
        else (q.Drift, q.Pace, q.Side) = (default, 1, 0);
    }

    // Two who are about to meet each give a little, early, to one side, and stay with that side.
    private static void Steer(Passer q, float dt, in Body you, Vector2 velocity, IReadOnlyList<Passer> near, IGround ground)
    {
        Vector2 r = q.Here - you.At, v = q.Going - velocity, drift = default;
        float fast = q.Going.Length(), closing = v.LengthSquared(), pace = 1;
        float t = closing > .02f ? -Vector2.Dot(r, v) / closing : -1;
        bool meets = q.Seen >= 1 && fast > .1f && t is > 0 and < 1.9f && r.LengthSquared() < 25;
        if (meets)
        {
            var way = q.Going / fast;
            var left = Body.LeftOf(way);
            float aside = Vector2.Dot(r + v * t, left);
            // Shoulders all but touching will do: nobody clears a street for one more passer-by.
            float wanted = new Body(default, you.Yaw, you.Build).Reach(left) + q.Home.Reach(left) + .03f;
            if (q.Side != 0 || MathF.Abs(aside) < wanted)
            {
                // People keep left here, as the traffic does.
                if (q.Side == 0) q.Side = MathF.Abs(aside) > .07f ? MathF.Sign(aside) : 1;
                float miss = wanted - aside * q.Side;
                if (miss > 0)
                {
                    float room = Room(q, q.Body, left * q.Side, .3f, near, ground);
                    if (room > .06f) drift = left * (q.Side * MathF.Min(miss / MathF.Max(t, .4f), .42f) * Math.Clamp(room / .2f, 0, 1));
                    // Nowhere to go: rather wait than dance from side to side.
                    if (miss - room > .05f) pace = Math.Clamp((t - .35f) / 1.1f, 0, 1);
                    else pace = 1 - .3f * Math.Clamp(miss / .4f, 0, 1);
                }
                // The near shoulder goes back as the two pass.
                if (t < .75f && MathF.Abs(aside) < wanted + .1f)
                {
                    q.AimTwist = -q.Side * MathF.Min(q.Reachable, .5f) * Math.Clamp((wanted + .1f - MathF.Abs(aside)) / .2f, 0, 1) * (Vector2.Dot(v, way) > 0 ? 1 : 0);
                    q.Kept = MathF.Max(q.Kept, .12f);
                }
            }
            q.Linger = .5f;
        }
        else if ((q.Linger -= dt) < 0) q.Side = 0;
        q.Drift += (drift - q.Drift) * (1 - MathF.Exp(-dt * 6));
        q.Pace += (pace - q.Pace) * (1 - MathF.Exp(-dt * 4.5f));
    }

    // The two beside the gap make it wide enough to get through sideways. Whoever has no room leaves it to the other.
    private void Ask(in Gap gap, Vector2 at, Vector2 way, IReadOnlyList<Passer> near, IGround ground, float dt)
    {
        var left = Body.LeftOf(way);
        // From where they stood before they gave anything, or the gap would never come to rest.
        float a = gap.OnRight is { } r ? Vector2.Dot(r.At - at, left) + r.Home.Reach(left) : gap.Right;
        float b = gap.OnLeft is { } l ? Vector2.Dot(l.At - at, left) - l.Home.Reach(left) : gap.Left;
        float width = b - a, need = MathF.Max(Wanted - width, .35f * (Passage - width));
        if (need <= .004f) return;
        Grant right = default, other = default;
        float half = need / (gap.OnRight != null && gap.OnLeft != null ? 2 : 1);
        if (gap.OnRight is { } one) right = Give(one, -left, half, near, ground);
        if (gap.OnLeft is { } two) other = Give(two, left, MathF.Max(half, need - right.All), near, ground);
        if (gap.OnRight is { } again && need - right.All - other.All is > .01f and var more) right = Give(again, -left, right.All + more, near, ground);
        Set(gap.OnRight, -left, right);
        Set(gap.OnLeft, left, other);

        void Set(Passer? q, Vector2 outward, in Grant grant)
        {
            if (q == null || q.Seen < 1 || q.Last == Reaction.Recover && q.Rest > 0) return;
            if (q.Aim == default && q.AimLean == default && q.AimTwist == 0 && grant.All > .02f && q.Rest <= 0)
                q.React(grant.Step > 0 ? Reaction.Aside : Reaction.Sway, .8f / q.Temper);
            q.AimTwist = grant.Twist;
            q.AimLean = outward * grant.Sway;
            q.Aim = q.Busy == Busy.Walking ? default : outward * grant.Step;
            if (q.Busy == Busy.Walking && grant.Step > 0) q.Drift = outward * .35f;
            q.AimTuck = 1;
            q.Haste = 6.5f * q.Temper;
            // They go back when the player is well past, not on the player's heels.
            q.Kept = .55f + .7f / q.Temper;
            q.Backed = grant.All < need * .3f && grant.Step <= 0;
        }
    }

    // Two who are about to pass close by each draw in the elbow on that side, a moment before they are there.
    private void Elbows(Vector2 at, Vector2 velocity, IReadOnlyList<Passer> near)
    {
        (_onLeft, _onRight) = (0, 0);
        foreach (var q in near)
        {
            var theirs = q.Going * q.Pace;
            if ((q.Here - at).LengthSquared() > 1.9f || (theirs - velocity).LengthSquared() < .04f) continue;
            for (float t = 0; t < .4f; t += .12f)
            {
                var me = Me(at + velocity * t) with { Face = default };
                var (gap, _, touch) = me.From(q.Body with { At = q.Body.At + theirs * t });
                if (gap > .1f) continue;
                // Close to the body will do where there is a hand's breadth between them.
                float side = Vector2.Dot(touch - me.At, Body.Left(me.Yaw)), much = gap < Skin * 2 ? .75f : .4f;
                if (side > .04f) _onLeft = MathF.Max(_onLeft, much);
                if (side < -.04f) _onRight = MathF.Max(_onRight, much);
                (q.AimTuck, q.Kept) = (MathF.Max(q.AimTuck, much), MathF.Max(q.Kept, .3f));
            }
        }
    }

    // What the contact is, and what it does to whoever is touched.
    private void Touch(float dt, Vector2 at, float yaw, Vector2 way, float fast, Vector2 free, Vector2 velocity, IReadOnlyList<Passer> near,
        IGround ground, bool squeeze)
    {
        // Where the step ends, but as fast as it was meant.
        var you = Me(at + velocity * dt);
        Passer? front = null;
        // Walls have their say after this, so what counts is how far the last step got.
        float along = fast > .05f ? MathF.Min(Vector2.Dot(velocity, way), Vector2.Dot(at - _was, way) / dt) / fast : 1;
        _slow = along < .3f ? _slow + dt : 0;
        // Somebody the player only goes along is no hindrance, unless there is no going on.
        float most = _slow > .1f ? .01f : .12f;
        Vector2 from = default, place = default;
        bool fresh = false;
        _brushed = MathF.Max(0, _brushed - dt);
        _shoved = MathF.Max(0, _shoved - dt);
        foreach (var q in near)
        {
            if ((q.Here - at).LengthSquared() > 1.2f) { q.Touched = false; continue; }
            var (gap, away, touch) = you.From(q.Body);
            if (gap > Touching) { q.Touched &= gap < Touching * 2.5f; continue; }
            float into = -Vector2.Dot(free, away);
            if (fast > .05f) _brushed = MathF.Max(_brushed, .15f);
            if (!q.Touched && into > .1f)
            {
                _brushed = .4f;
                if (q.Rest <= 0)
                {
                    q.React(Reaction.Sway, 1.1f + .9f / q.Temper);
                    q.Kept = MathF.Max(q.Kept, .45f);
                }
                if (q.AimLean == default) q.AimLean = -away * (q.Sway * Math.Clamp(into / 1.4f, .3f, 1));
            }
            if (into > most) (front, most, from, place, fresh) = (q, into, away, touch, !q.Touched);
            q.Touched = true;
        }

        bool held = front != null && along < .3f;
        _stopped = held ? _stopped + dt : MathF.Max(0, _stopped - dt * 4);
        bool run = fresh && fast > Run && most > .9f;
        if (run) _haste = .6f;
        bool vain = false;
        if (front != null && (run || held && _stopped > .28f)) vain = !Shove(front, -from, at, way, run, near, ground);

        // Whichever arm is nearer goes between, or the one whose shoulder leads. An arm that is up stays up.
        int arm = MathF.Abs(Turn) > .45f ? MathF.Sign(Turn) : Arm;
        if (front != null)
        {
            float side = Vector2.Dot(place - at, Body.Left(yaw + Turn));
            if (MathF.Abs(Turn) <= .45f && MathF.Abs(side) > .03f) arm = side > 0 ? -1 : 1;
            Against = place;
        }
        if (Brace < .04f) Arm = arm;
        bool pressed = held && _stopped > .15f;
        float brace = _shoved > 0 ? 1 : pressed ? .55f : 0;
        _brace.Go(brace, brace > Brace ? 17 : 9, dt);
        var lean = fast > .05f ? way * (_shoved > 0 ? .1f : pressed ? .04f : squeeze ? .02f : 0) : default;
        _leanX.Go(lean.X, 13, dt);
        _leanY.Go(lean.Y, 13, dt);

        var next = _shoved > 0 && front != null ? Passing.Push
            : pressed && (vain || _stopped > .6f) ? Passing.Blocked
            : squeeze && MathF.Abs(Turn) > .4f ? Passing.Squeeze
            : _shoved > 0 ? Passing.Push
            : _brushed > 0 || MathF.Abs(Turn) > .12f ? Passing.Brush : Passing.Free;
        // Nothing lasts less than a blink.
        if (next == Passing) _held = 0;
        else if ((_held += next == _next ? dt : 0) > .07f) (Passing, _held) = (next, 0);
        _next = next;
    }

    private float _brushed, _shoved;

    // Somebody is leant into. They catch themselves with one short step to where there is room, and that is all there is to
    // be had of them for a while. False when they have nowhere to go.
    private bool Shove(Passer q, Vector2 push, Vector2 at, Vector2 way, bool run, IReadOnlyList<Passer> near, IGround ground)
    {
        if (q.Last == Reaction.Recover && q.Rest > 0) return q.OffSpeed.LengthSquared() > .01f;
        bool rooted = q.Busy is Busy.Fixed or Busy.Wheel;
        float wide = run ? .4f : .27f, best = .07f, side = Vector2.Dot(q.Here - at, Body.LeftOf(way));
        var to = Vector2.Zero;
        if (!rooted)
            foreach (float turn in stackalloc[] { 0, .5f, -.5f, .95f, -.95f, 1.35f, -1.35f })
            {
                var dir = Vector2.Transform(push, Matrix3x2.CreateRotation(-turn));
                // Not a step further than this from where they want to be.
                float step = MathF.Min(wide, .5f - Vector2.Dot(q.Off, dir));
                if (step <= .05f) continue;
                step = Room(q, q.Body, dir, step, near, ground);
                float opens = Vector2.Dot(dir, Body.LeftOf(way)) * (MathF.Abs(side) < .02f ? 1 : MathF.Sign(side));
                float worth = step - .05f * MathF.Abs(turn) + .07f * opens;
                if (step > .06f && worth > best) (best, to) = (worth, dir * step);
            }
        // Whom it is they look round at.
        float face = Body.Between(q.Yaw, Body.Heading(-push));
        q.AimTwist = Math.Clamp(face * .6f, -q.Reachable, q.Reachable);
        q.Kept = 1.3f + .8f / q.Temper;
        if (to == Vector2.Zero)
        {
            q.Backed = true;
            q.AimLean = push * q.Sway;
            q.AimTuck = 1;
            if (q.Rest <= 0) q.React(Reaction.Turn, 2.2f / q.Temper);
            return false;
        }
        q.Aim = q.Off + to;
        q.AimLean = push * q.Sway;
        q.Haste = run ? 9.5f : 7.5f;
        q.Jolt = run ? 1 : .6f;
        q.Backed = false;
        q.Seen = 1;
        q.React(Reaction.Recover, 1.5f + .9f / q.Temper);
        _shoved = run ? .55f : .45f;
        return true;
    }

    // Everybody moves as far as there is room: not into a wall, not into the next person and never into the player.
    private static void Move(Passer q, float dt, in Body you, IReadOnlyList<Passer> near, IGround ground)
    {
        float h = q.Haste;
        q.OffSpeed += ((q.Aim - q.Off) * h * h - 2 * h * q.OffSpeed) * dt;
        float speed = q.OffSpeed.Length(), top = q.Jolt > 0 ? 1.7f : .8f;
        if (speed > top) q.OffSpeed *= top / speed;
        var step = q.OffSpeed * dt;
        var now = q.Body;
        var player = you;
        if (step.LengthSquared() > 1e-9f)
        {
            float far = step.Length();
            step = Walled(step);
            if (step.Length() < far * .999f) q.OffSpeed *= .5f;
            var clear = step;
            step = Apart(now, step, you, Skin * 2);
            foreach (var r in near)
                if (r != q && (r.Here - q.Here).LengthSquared() < 1.2f) step = Apart(now, step, r.Body, .02f);
            // Turned aside by one of them it may lead into the wall after all.
            if (step != clear) step = Walled(step);
            q.Off += step;
            now = q.Body;
        }

        Vector2 Walled(Vector2 step)
        {
            float far = step.Length();
            if (far < 1e-6f) return default;
            var dir = step / far;
            float wide = q.Build.Half * MathF.Abs(Vector2.Dot(Body.Left(now.Yaw), dir));
            return dir * Math.Clamp(ground.Clear(now.At, dir, far + wide + .02f, q.Build.Deep) - wide - .015f, 0, far);
        }
        float before = Tight(q, player, near);
        Turned(ref q.Twist, ref q.TwistSpeed, q.AimTwist, 11);
        Turned(ref q.Swivel, ref q.SwivelSpeed, q.AimSwivel, 8);
        var lean = q.Lean;
        float w = MathF.Min(h * 1.9f, 15);
        q.LeanSpeed += ((q.AimLean - q.Lean) * w * w - 2 * w * q.LeanSpeed) * dt;
        q.Lean += q.LeanSpeed * dt;
        if (!Free()) (q.Lean, q.LeanSpeed) = (lean, default);
        q.TuckSpeed += ((q.AimTuck - q.Tuck) * 121 - 22 * q.TuckSpeed) * dt;
        q.Tuck = Math.Clamp(q.Tuck + q.TuckSpeed * dt, 0, 1);

        // Nobody starts or stops turning all at once.
        void Turned(ref float turn, ref float turning, float to, float haste)
        {
            float was = turn;
            turning += ((to - turn) * haste * haste - 2 * haste * turning) * dt;
            turn += turning * dt;
            if (MathF.Abs(turn - was) > 1e-5f && !Free()) (turn, turning) = (was, 0);
        }

        bool Free()
        {
            float after = Tight(q, player, near);
            if (after < Skin && after < before) return false;
            before = after;
            return true;
        }
    }

    // How near the nearest one is.
    private static float Tight(Passer q, in Body you, IReadOnlyList<Passer> near)
    {
        var body = q.Body;
        float gap = body.From(you).Gap;
        foreach (var r in near)
            if (r != q && (r.Here - q.Here).LengthSquared() < 1.2f) gap = MathF.Min(gap, body.From(r.Body).Gap);
        return gap;
    }

    /// <summary>What is left of a step of their own that would end in the player or the next person. Their crowd asks before
    /// it takes one.</summary>
    internal Vector2 Past(Passer q, Vector2 step, IReadOnlyList<Passer> near)
    {
        step = Apart(q.Body, step, You, Skin * 2);
        foreach (var r in near)
            if (r != q && (r.Here - q.Here).LengthSquared() < 1.6f) step = Apart(q.Body, step, r.Body, .02f);
        // Out of one and into the other: they wait. Along a rounded shoulder there is always a millimetre left over.
        return (Apart(q.Body, step, You, Skin * 2) - step).Length() < .0005f + .12f * step.Length() ? step : default;
    }

    // What is left of a step that would lead into somebody: only what goes along them.
    private static Vector2 Apart(in Body body, Vector2 step, in Body other, float skin)
    {
        var (then, away, _) = (body with { At = body.At + step }).From(other);
        if (then >= skin || then >= body.From(other).Gap) return step;
        float into = -Vector2.Dot(step, away);
        return into > 0 ? step + away * into : step;
    }
}

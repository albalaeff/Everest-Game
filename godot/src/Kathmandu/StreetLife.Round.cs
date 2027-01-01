using System;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

// How the people of the streets walk past each other: everybody a little left of the middle of the pavement, and round
// whoever stands there or comes the other way, in good time and by no more than it takes.
internal sealed partial class StreetLife
{
    // How far apart two middles pass, from how far off somebody is seen to be in the way, and how fast one goes sideways for it.
    private const float Apart = .56f, Foresight = 2.6f, Sideways = .5f;
    private readonly KinematicCollision3D _met = new();

    private static Vector3 LeftOf(Vector3 way) => new(way.Z, 0, -way.X);

    /// <summary>Which way to go, for a goal further along the pavement: along its left half, as the traffic does.</summary>
    private static Vector3 Lane(Walker p, Vector3 delta, Vector3 way)
    {
        const float ahead = 2.4f;
        if (p.Wall == Vector3.Zero || p.Over is { Away: true } || delta.LengthSquared() < ahead * ahead) return way;
        var along = p.A.DirectionTo(p.B) with { Y = 0 };
        if (along.Dot(delta) < 0) along = -along;
        var left = LeftOf(along);
        // Posts and trees stand at the kerb, steps and goods before the houses.
        float side = left.Dot(p.Wall), off = (p.Body.Position - p.A).Dot(left);
        float want = p.Held > 0 ? p.Line * Sign(side) : side > 0 ? .28f : .17f;
        // A parked bike can leave just .33 m from the pavement centre to
        // its edge. Distant walkers have a .24 m radius but skip Round and
        // MoveAndSlide. Steer back to centre before they enter the near set.
        if (!p.Body.Visible && side * want > 0) want = 0;
        return (along * ahead + left * (want - off)).Normalized();
    }

    /// <summary>How far there is room one way, for a body that then goes on so far.</summary>
    private float Space(Walker p, Vector3 aside, float far, Vector3 on)
    {
        var at = p.Body.GlobalTransform;
        float free = p.Body.TestMove(at, aside * far, _met) ? _met.GetTravel().Length() : far;
        return free > .03f && on != Vector3.Zero && p.Body.TestMove(at.Translated(aside * free), on) ? 0 : free;
    }

    // Steps, posts and parked bikes are gone round where it takes least, and that line is kept until they are behind.
    private void Clear(Walker p, Vector3 heading, Vector3 left, bool moving)
    {
        const float reach = 1.15f;
        var at = p.Body.Transform;
        if (!p.Body.TestMove(at, heading * reach, _met) || _met.GetCollider() is CharacterBody3D || moving && _met.GetCollider() is not AnimatableBody3D) return;
        float far = _met.GetTravel().Length();
        // Towards the middle of the pavement first.
        float line = p.Wall == Vector3.Zero ? 0 : (p.Body.Position - p.A).Dot(p.Wall), wall = Sign(left.Dot(p.Wall)), inward = line * wall > 0 ? -1 : 1;
        foreach (float much in stackalloc[] { .2f, .38f, .56f, .74f })
            foreach (float side in stackalloc[] { inward, -inward })
            {
                var by = left * (side * much);
                if (p.Body.TestMove(at, by) || p.Body.TestMove(at.Translated(by), heading * reach)) continue;
                (p.Dodge, p.Line, p.Held) = (side * Mathf.Clamp(much / Max(.3f, far / Max(p.Speed, .6f)), .15f, Sideways), line + side * much * wall, 1.6f);
                return;
            }
    }

    // Whoever comes the other way is passed on the left, whoever stands or dawdles on the side with more room.
    private void Round(Walker p, Vector3 heading)
    {
        var left = LeftOf(heading);
        float soonest = Foresight, side = 0;
        Walker? who = null;
        bool meets = false;
        foreach (var o in _near)
        {
            if (o == p || o == _courier) continue;
            var off = o.Here - p.Body.Position;
            float ahead = off.Dot(heading), aside = off.Dot(left);
            if (ahead is < .05f or > 4.6f || Abs(aside) > 1.2f || Abs(off.Y) > 1.5f) continue;
            float along = o.Going.Dot(heading), closing = Max(p.Speed, .5f) - along;
            if (closing < .12f) continue;
            float time = Max(0, ahead - .5f) / closing;
            aside += (o.Going.Dot(left) - p.Going.Dot(left) * .5f) * time;
            if (time >= soonest || Abs(aside) >= Apart) continue;
            (soonest, side, who, meets) = (time, aside, o, along < -.3f);
        }
        (p.Dodge, p.Slow) = (0, 1);
        // The player who just stands there.
        if (_among is { } among && p.Stuck > .7f && p.Pass is { About: true, Bay: null })
        {
            var off = new Vector3(among.You.At.X, p.Body.Position.Y, among.You.At.Y) - p.Body.Position;
            float ahead = off.Dot(heading), aside = off.Dot(left);
            if (ahead is > .05f and < 1.6f && Abs(aside) < Apart)
            {
                (who, soonest, side, meets) = (p, 0, aside, false);
            }
        }
        if (who is null)
        {
            p.Past = null;
            // Whoever makes room for the player knows where the walls are, and comes back out by themselves, but not where a dog lies.
            bool out_ = p.Pass is { About: true, Line: not null };
            if (!out_ || p.Stuck > .4f) Clear(p, heading, left, moving: out_);
            return;
        }
        if (p.Past != who) (p.Past, p.Side) = (who, meets ? side > .24f ? -1 : 1 : side > 0 ? -1 : 1);
        // Both who meet give way, so each needs to do little more than half of it.
        float Need(int way) => Max(0, Apart + .03f + way * side) * (meets ? .6f : 1);
        var on = heading * Mathf.Clamp(soonest * p.Speed, .3f, 1.1f);
        float need = Need(p.Side), room = Space(p, left * p.Side, need, on);
        if (room < need * .8f)
        {
            float over = Need(-p.Side), there = Space(p, left * -p.Side, over, on);
            // Two who meet both stay on the side they took: changing over, they would only meet again there.
            if (there / Max(over, .01f) > room / Max(need, .01f) + (meets ? .35f : .05f)) (p.Side, need, room) = (-p.Side, over, there);
        }
        p.Dodge = p.Side * Mathf.Clamp(Min(need, room) / Max(soonest * .7f, .35f), 0, Sideways);
        if (room >= need * .8f) return;
        // Not enough for both. Whoever comes later in the row stands and waits, the other goes by.
        bool waits = !meets || p.Person.Id > who.Person.Id;
        float pace = who.Going.Dot(heading);
        p.Slow = pace > .3f ? Mathf.Clamp(pace / 1.3f, .3f, 1) : waits ? Mathf.SmoothStep(.25f, 1.1f, soonest) : .7f;
    }

    /// <summary>To the side with small steps, without turning away: up to a window, or out of the others' way.</summary>
    private void Sidle(Walker p, Vector3 to, float dt)
    {
        var off = (to - p.Body.Position) with { Y = 0 };
        float left = off.Length();
        if (left < .015f) { p.Nook = p.Body.Position; return; }
        var step = off / left * Min(left, Mathf.Clamp(left * 2.2f, .08f, .42f) * dt);
        if (p.Body.Visible && p.Body.TestMove(p.Body.Transform, off / left * Min(left, .08f))) { p.Nook = p.Body.Position; return; }
        p.Body.Position = Ground(p.Body.Position + Beside(p, step));
    }

    // Two who have come to stand in each other, out of sight or out of a crowd, step apart before anything else.
    private void Part(Walker p, float dt)
    {
        const float wide = .483f;
        foreach (var o in _near)
        {
            var off = (p.Body.Position - o.Body.Position) with { Y = 0 };
            float apart = off.Length();
            if (o == p || o == _courier || apart > wide || Abs(p.Body.Position.Y - o.Body.Position.Y) > 1.5f) continue;
            var way = apart > .02f ? off / apart : LeftOf(-p.Body.Basis.Z);
            uint mask = p.Body.CollisionMask;
            p.Body.CollisionMask = mask & ~16u;
            if (p.Body.TestMove(p.Body.Transform, way * .1f)) way = LeftOf(way) * (Space(p, LeftOf(way), .4f, Vector3.Zero) > .3f ? 1 : -1);
            if (!p.Body.TestMove(p.Body.Transform, way * .1f)) p.Body.Position = Ground(p.Body.Position + way * Min(.3f * dt, wide + .002f - apart));
            p.Body.CollisionMask = mask;
            return;
        }
    }

    // Beside the player nobody walks into anybody.
    private Vector3 Beside(Walker p, Vector3 step)
    {
        if (_among is not { } among || p.Pass is not { About: true } q) return step;
        (q.At, q.Yaw) = (Crowds.Passage.Plan(p.Body.Position), p.Body.Rotation.Y + PI);
        var by = among.Press.Past(q, Crowds.Passage.Plan(step), among.People);
        q.At += by;
        return new(by.X, step.Y, by.Y);
    }

    /// <summary>Whoever stands about stands by the wall: up to the window, not in the middle of the way.</summary>
    private void StandAside(Walker p, float far)
    {
        if (p.Shape is null || p.Wall == Vector3.Zero || p.Over is { Away: true }) return;
        float now = (p.Body.Position - p.A).Dot(p.Wall), want = far - now;
        if (Abs(want) < .05f) return;
        var way = p.Wall * Sign(want);
        // Check the whole sidestep once, including for distant figures
        // whose individual steps omit collision queries.
        float room = Space(p, way, Abs(want), Vector3.Zero);
        p.Nook = p.Body.Position + way * Max(0, room - (room < Abs(want) ? .07f : 0));
    }

    // A body turns with some weight. Turning right round, it keeps to the side already begun.
    private static void Turn(Walker p, float dt)
    {
        const float haste = 7;
        float now = p.Body.Rotation.Y, off = Mathf.AngleDifference(now, p.Toward);
        if (Abs(off) > 2 && p.Swing * off < 0 && Abs(p.Swing) > .15f) off -= CopySign(Tau, off);
        p.Swing += Mathf.Clamp(off * haste * haste - 2 * haste * p.Swing, -36, 36) * dt;
        p.Swing = Mathf.Clamp(p.Swing, -3, 3);
        p.Body.Rotation = Vector3.Up * Mathf.Wrap(now + p.Swing * dt, -PI, PI);
    }
}

using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>What the player's way through people is like just now.</summary>
internal enum Passing
{
    Free,
    /// <summary>A shoulder touches, or nearly. Nobody stops.</summary>
    Brush,
    /// <summary>Sideways through a gap too narrow to walk through.</summary>
    Squeeze,
    /// <summary>Leaning into somebody who has room to give.</summary>
    Push,
    /// <summary>Nobody there can move.</summary>
    Blocked
}

/// <summary>The space the player heads for between people, or people and a wall, measured to the left of the way there.</summary>
internal readonly record struct Gap(float Ahead, float Right, float Left, Passer? OnRight, Passer? OnLeft, float Shift)
{
    internal float Width => Left - Right;
}

/// <summary>The player among people. Each tick it finds the gap the player heads for, turns the shoulders to it, lets the
/// people beside it make what room they have, and keeps bodies out of one another. It never moves the player by itself:
/// what comes out is the wanted velocity, less what somebody stands in the way of.</summary>
internal sealed partial class Press
{
    /// <summary>Anything narrower is no normal passage for the player, who is 61 cm wide: people start to turn their
    /// shoulders below about 1.3 of their width between walls (Warren and Whang, 1987) and rather earlier between people
    /// (Hackney and others, 2015).</summary>
    internal const float Passage = .665f;
    /// <summary>What a body turned right round needs, and what the people on both sides try to make of a gap: enough to get
    /// through turned, not enough to walk through.</summary>
    internal const float Thin = .355f, Wanted = .49f;
    private const float Most = 1.38f, Skin = .008f;
    // From this speed on the player runs.
    private const float Run = 3.1f;

    internal Build Build = Build.Traveller;
    /// <summary>How far the eyes are ahead of the spine. Whoever bends to look down brings them further.</summary>
    internal float Eyes { get; set; } = .16f;
    internal Passing Passing { get; private set; }
    /// <summary>How far the shoulders are turned from the gaze, to the left. Then the right one leads.</summary>
    internal float Turn { get; private set; }
    /// <summary>1 with the right shoulder first, -1 with the left, 0 square.</summary>
    internal int Lead => Turn > .25f ? 1 : Turn < -.25f ? -1 : 0;
    /// <summary>How far the elbow on one side is drawn in, -1 the left one and 1 the right one, and how much of an arm is raised
    /// between the player and somebody.</summary>
    internal float Tuck(int side) => side < 0 ? _left.At : _right.At;
    internal float Brace => _brace.At;
    /// <summary>-1 the left arm, 1 the right one, and where it meets them.</summary>
    internal int Arm { get; private set; } = 1;
    internal Vector2 Against { get; private set; }
    /// <summary>How far the shoulders are ahead of the hips, in metres on the plan.</summary>
    internal Vector2 Lean => new(_leanX.At, _leanY.At);
    /// <summary>How long a step is compared with an open road.</summary>
    internal float Stride { get; private set; } = 1;
    /// <summary>How far ahead of the player's middle the next person stands in the way of a foot, or 9.</summary>
    internal float Front { get; private set; } = 9;
    internal Gap? Doorway { get; private set; }
    /// <summary>The player's body as the last tick left it.</summary>
    internal Body You { get; private set; } = new(new(1e5f, 0), 0, Build.Traveller);
    /// <summary>Which shoulder the walk is just bringing forward, -1 the left: an even gap is entered with that one.</summary>
    internal int Swing { get; set; } = 1;

    private float _turning, _stopped, _slow, _aim, _held, _haste, _closing, _led;
    private float _yaw;
    private Vector2 _was;
    private Passing _next;
    private Spring _left, _right, _brace, _leanX, _leanY;
    private float _onLeft, _onRight;

    internal void Reset()
    {
        (Passing, Turn, Stride, Front, Doorway) = (Passing.Free, 0, 1, 9, null);
        (_left, _right, _brace, _leanX, _leanY) = (default, default, default, default, default);
        (_turning, _stopped, _slow, _aim, _held, _haste) = (0, 0, 0, 0, 0, 0);
    }

    /// <summary>One tick. Takes the velocity the player's own legs would give and returns what the people allow of it.</summary>
    internal Vector2 Step(float dt, Vector2 at, float yaw, Vector2 wish, Vector2 velocity, IReadOnlyList<Passer> near, IGround ground)
    {
        float fast = wish.Length();
        var way = fast > .05f ? wish / fast : default;
        _yaw = yaw;
        // The people first, against where the walls really let the last step end.
        var you = You = Me(at);
        foreach (var q in near) Move(q, dt, you, near, ground);
        foreach (var q in near) Attend(q, dt, you, velocity, Dog, near, ground);
        Doorway = fast > .05f ? Find(at, way, fast, near, ground) : null;
        (Front, var leader) = fast > .05f ? Ahead(at, way, near) : (9, null);
        // How fast the one ahead walks on, and how fast the space between the two shrinks.
        _led = leader == null ? 0 : Vector2.Dot(leader.Going, way);
        _closing = MathF.Max(0, Vector2.Dot(velocity, way) - _led);

        // How far round the shoulders have to be by the time they are there.
        float turned = 0;
        bool squeeze = false;
        if (Doorway is { } gap)
        {
            float need = Need(gap);
            squeeze = gap.Width < Passage;
            float time = MathF.Max(0, gap.Ahead - you.Reach(way)) / MathF.Max(1.1f, MathF.Min(fast, 2.6f));
            if (time < .46f)
            {
                turned = Choose(gap, need, Body.Between(yaw, Body.Heading(way)));
                Ask(gap, at, way, near, ground, dt);
            }
        }
        Elbows(at, velocity, near);
        Shoulders(dt, turned, squeeze, fast < .05f, at, yaw, near, ground);

        float pace = Pace(dt, way, fast, yaw);
        if (velocity.Length() is var now && now > pace * MathF.Max(fast, .01f) && fast > .05f)
            velocity *= MathF.Max(pace * fast / now, MathF.Exp(-dt * 16));
        var free = velocity;
        velocity = Bump(dt, at, yaw, velocity, near);
        Touch(dt, at, yaw, way, fast, free, velocity, near, ground, squeeze);
        You = Me(at + velocity * dt);
        _was = at;
        return velocity;
    }

    /// <summary>Where the step has really ended.</summary>
    internal void Stands(Vector2 at) => You = Me(at);

    /// <summary>Where a step ends that the walls have turned aside. Between a wall and somebody there is no sliding along either
    /// of them: it goes no deeper into anybody than they were, and rather stays where it began.</summary>
    internal Vector2 Kept(Vector2 from, Vector2 to, IReadOnlyList<Passer> near)
    {
        if ((to - from).LengthSquared() < 1e-9f) return to;
        foreach (var q in near)
        {
            if ((q.Here - to).LengthSquared() > 1.2f) continue;
            float least = MathF.Min(Skin * .5f, Me(from).From(q.Body).Gap) - 1e-6f;
            for (int i = 0; i < 3 && Me(to).From(q.Body).Gap < least; i++) to = i < 2 ? (from + to) / 2 : from;
        }
        return to;
    }

    private Body Me(Vector2 at) => new(at, _yaw + Turn, Build) { Face = Body.Ahead(_yaw) * Eyes };

    // The first thing in the way, whatever else stands abreast of it, and the space between them that needs the least of a detour.
    private Gap? Find(Vector2 at, Vector2 way, float fast, IReadOnlyList<Passer> near, IGround ground)
    {
        var left = Body.LeftOf(way);
        float look = Math.Clamp(.5f + .42f * fast, .9f, 1.75f), first = 99;
        foreach (var q in near)
        {
            var (nearEnd, farEnd, low, high) = Then(q);
            if (farEnd < -.04f || nearEnd > look || low > .33f || high < -.33f) continue;
            first = MathF.Min(first, nearEnd);
        }
        if (first > 90) return null;
        first = MathF.Max(first, -Build.Half);
        float last = first + .5f, wallLeft = 1.2f, wallRight = 1.2f;
        float open = ground.Clear(at, way, last + .1f, .1f);
        for (float a = MathF.Max(0, first + .04f); a <= MathF.Min(last, open); a += .18f)
        {
            var p = at + way * a;
            wallLeft = MathF.Min(wallLeft, ground.Clear(p, left, 1.1f, .05f) + .05f);
            wallRight = MathF.Min(wallRight, ground.Clear(p, -left, 1.1f, .05f) + .05f);
        }
        _abreast.Clear();
        foreach (var q in near)
        {
            var (nearEnd, farEnd, low, high) = Then(q);
            if (farEnd > first && nearEnd < last && low < 1.2f && high > -1.2f) _abreast.Add((low, high, q));
        }
        _abreast.Sort((a, b) => a.Low.CompareTo(b.Low));
        // Somebody who comes the other way and is already making room will be further over by the time the player is there.
        (float Near, float Far, float Low, float High) Then(Passer q)
        {
            var body = q.Body;
            var off = body.At - at;
            float ahead = Vector2.Dot(off, way), aside = Vector2.Dot(off, left);
            if (q.Busy == Busy.Walking)
                aside += Vector2.Dot(q.Going, left) * Math.Clamp(ahead / MathF.Max(.5f, fast - Vector2.Dot(q.Going, way)), 0, .6f);
            return (ahead - body.Reach(-way), ahead + body.Reach(way), aside - body.Reach(-left), aside + body.Reach(left));
        }
        float Could(float a, Passer? right, float b, Passer? other)
        {
            if (right != null) a = Vector2.Dot(right.At - at, left) + right.Home.Reach(left) - Give(right, -left, .4f, near, ground).All;
            if (other != null) b = Vector2.Dot(other.At - at, left) - other.Home.Reach(-left) + Give(other, left, .4f, near, ground).All;
            return b - a;
        }

        Gap? best = null;
        float least = .3f, from = -wallRight;
        Passer? before = null;
        for (int i = 0; i <= _abreast.Count; i++)
        {
            float to = i < _abreast.Count ? MathF.Min(_abreast[i].Low, wallLeft) : wallLeft;
            var by = i < _abreast.Count ? _abreast[i].Who : null;
            // Too thin now, but the people beside it may yet make something of it.
            if (to - from > Thin || to - from > .03f && Could(from, before, to, by) > Thin)
            {
                float half = MathF.Min(Build.Deep + .01f, (to - from) / 2), shift = MathF.Min(MathF.Max(0, from + half), to - half);
                float cost = MathF.Abs(shift) + (to - from < Thin ? .1f : 0);
                if (cost < least) (least, best) = (cost, new Gap(first, from, to, before, by, shift));
            }
            if (i < _abreast.Count && _abreast[i].High > from) (from, before) = (_abreast[i].High, _abreast[i].Who);
        }
        // A person may fill the passage beyond a narrow entrance. Turn for
        // the jambs, not for the person. A walker already inside a parallel
        // corridor can reach them and back away without starting a new turn.
        if (best == null && wallLeft + wallRight < Passage &&
            MathF.Min(wallLeft, wallRight) > Build.Deep + .03f)
        {
            float across = Build.Across(0) + .03f;
            float here = MathF.Min(ground.Clear(at, left, across, .05f),
                ground.Clear(at, -left, across, .05f)) + .05f;
            if (MathF.Abs(Turn) > .1f || here > MathF.Min(wallLeft, wallRight) + .02f)
                return new Gap(first, -wallRight, wallLeft, null, null, 0);
        }
        return best;
    }

    private readonly List<(float Low, float High, Passer Who)> _abreast = [];

    private static (float Far, Passer? Who) Ahead(Vector2 at, Vector2 way, IReadOnlyList<Passer> near)
    {
        const float leg = .1f;
        float first = 9;
        Passer? who = null;
        foreach (var q in near)
        {
            var body = q.Body;
            if (Vector2.Dot(body.At - at, way) < 0) continue;
            for (float s = 0, gap; s < 1.4f && s + leg < first; s += gap)
            {
                gap = new Body(at + way * s, 0, new(0, leg)).From(body).Gap;
                if (gap >= .01f) continue;
                (first, who) = (s + leg, q);
                break;
            }
        }
        return (first, who);
    }

    private float Need(in Gap gap)
    {
        if (gap.OnLeft == null && gap.OnRight == null)
            return Math.Clamp(Build.Turn(MathF.Min(gap.Left, -gap.Right) - .03f), .5f, Most);
        if (gap.Width < Passage) return Math.Clamp(Build.Turn(gap.Width / 2 - .012f), .5f, Most);
        // Room enough to walk, but not where the shoulder is: a little of a turn, and the rest is stepped round.
        float side = MathF.Min(gap.Left, -gap.Right);
        return side > Build.Across(0) + .02f ? 0 : MathF.Min(.45f, Build.Turn(side - .012f));
    }

    // Which shoulder goes first: the one on the side there is more room. Backing out, the body stays as it is.
    private float Choose(in Gap gap, float need, float beside)
    {
        if (need < .02f) return 0;
        // Already sideways to the way one goes, as in a step to the side.
        if (MathF.Abs(MathF.Cos(Turn - beside)) <= MathF.Cos(need) + .02f && MathF.Abs(Turn) < .1f) return 0;
        bool back = MathF.Cos(beside) < 0;
        float spare = back ? -gap.Right - gap.Left : gap.Left + gap.Right;
        int sign = MathF.Abs(Turn) > .3f ? MathF.Sign(Turn) : MathF.Abs(spare) > .04f ? spare < 0 ? 1 : -1 : Swing >= 0 ? 1 : -1;
        // Straight on or straight back both ends of the turn are the same. On a slant the nearer one is less of it.
        float off = back ? beside - MathF.CopySign(MathF.PI, beside) : beside;
        return Math.Clamp(off + sign * need, -Most, Most);
    }

    private void Shoulders(float dt, float turned, bool squeeze, bool still, Vector2 at, float yaw, IReadOnlyList<Passer> near, IGround ground)
    {
        _aim = turned;
        float haste = MathF.Abs(turned) > MathF.Abs(Turn) ? 11 : 8;
        _turning += ((turned - Turn) * haste * haste - 2 * haste * _turning) * dt;
        float to = Math.Clamp(Turn + _turning * dt, -Most, Most);
        // The shoulders go round only as far as there is room, both ways.
        var now = Me(at);
        var then = now with { Yaw = yaw + to };
        foreach (var q in near)
        {
            if ((q.Here - at).LengthSquared() > 1.2f) continue;
            float gap = then.From(q.Body).Gap;
            // Going in, the hips give way a little. Coming out they wait, and whoever stops between two keeps off both.
            if (gap >= (MathF.Abs(to) > MathF.Abs(Turn) ? -.006f : still ? .05f : Skin) || gap >= now.From(q.Body).Gap) continue;
            (to, _turning) = (Turn, 0);
            break;
        }
        if (MathF.Abs(to) < MathF.Abs(Turn) && MathF.Abs(Turn) > .5f)
            foreach (float s in stackalloc[] { -1f, 1f })
                if (ground.Clear(at, Body.Left(yaw + to) * s, Build.Half, Build.Deep) < Build.Half * .98f) (to, _turning) = (Turn, 0);
        Turn = to;
        float draw = MathF.Max(squeeze ? .55f : 0, Math.Clamp(MathF.Abs(Turn) / .9f, 0, 1));
        _left.Go(MathF.Max(draw, _onLeft), 14, dt);
        _right.Go(MathF.Max(draw, _onRight), 14, dt);
    }

    // Slower the further the shoulders are turned, and slower still while they are not round yet.
    private float Pace(float dt, Vector2 way, float fast, float yaw)
    {
        float pace = 1;
        if (fast > .05f)
        {
            // A step to the side is one already, so only what the turn costs counts.
            float turned = MathF.Min(1, MathF.Abs(Turn) / 1.2f);
            float most = MathF.Max(2.55f * (1 - .5f * turned), .9f);
            if (turned > .2f) pace = MathF.Min(1, most / fast);
            if (Doorway is { } gap && MathF.Abs(_aim) - MathF.Abs(Turn) is var left and > .12f)
            {
                float far = gap.Ahead - new Body(default, yaw + Turn, Build).Reach(way);
                pace = MathF.Min(pace, MathF.Max(.7f, MathF.Max(0, far) / (left / 5.2f)) / fast);
            }
            if (_haste > 0) pace = MathF.Min(pace, 1.15f / fast);
            // A walker stepping into a recess is opening the gap. Keep a
            // walking cadence through the shoulder turn. The actual person
            // ahead, body contact and wall sweeps still limit every step.
            if (_haste <= 0 && Doorway is { } opening &&
                (opening.OnLeft?.Bay != null || opening.OnRight?.Bay != null))
                pace = MathF.Max(pace, MathF.Min(1, 1.6f / fast));
            // Nobody walks into somebody's back at full stride either. Whoever runs has less time to think of it.
            float near = MathF.Max(0, Front - Build.Deep - .02f);
            pace = MathF.Min(pace, MathF.Max(0, _led + (fast > Run ? 1.7f + 5.5f * near : .55f + 3.4f * near)) / fast);
        }
        _haste = MathF.Max(0, _haste - dt);
        // A foot put down ahead stays short of whoever stands there by then.
        float step = MathF.Min(1 - .42f * MathF.Min(1, MathF.Abs(Turn) / 1.1f), Math.Clamp((Front - .12f - .15f * _closing) / .39f, .3f, 1));
        Stride += (step - Stride) * (1 - MathF.Exp(-dt * (step < Stride ? 15 : 8)));
        return pace;
    }

    // Out of everybody the step would lead into. Along them it goes on, as past any corner.
    private Vector2 Bump(float dt, Vector2 at, float yaw, Vector2 velocity, IReadOnlyList<Passer> near)
    {
        if (velocity.LengthSquared() < 1e-6f) return velocity;
        var to = at + velocity * dt;
        // A forearm between the two takes room of its own: nobody comes nearer than it lets them.
        var arm = Build with { Deep = Build.Deep + .06f * Brace };
        for (int pass = 0; pass < 6; pass++)
        {
            float worst = 0;
            foreach (var q in near)
            {
                if ((q.Here - to).LengthSquared() > 1.2f) continue;
                var (gap, away, _) = Me(to).From(q.Body);
                float by = 0;
                // Shoulders that came round into somebody ease the whole body back out.
                if (gap < Skin) by = MathF.Min(Skin, Me(at).From(q.Body).Gap + .6f * dt) - gap;
                if (Brace > .01f && new Body(to, yaw + Turn, arm).From(q.Body) is var held && held.Gap < Skin
                    && MathF.Min(Skin, new Body(at, yaw + Turn, arm).From(q.Body).Gap) - held.Gap is var more && more > by) (by, away) = (more, held.Away);
                if (by <= 0) continue;
                worst = MathF.Max(worst, by);
                to += away * by;
            }
            if (worst < 5e-4f) return (to - at) / dt;
        }
        // Held from both sides.
        return default;
    }
}

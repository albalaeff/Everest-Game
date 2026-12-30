using System;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Godot;
using static System.MathF;
using N2 = System.Numerics.Vector2;

namespace Everest.Kathmandu.Crowds;

/// <summary>Somebody near enough to see their hands and shoes. The gesture still comes from the stage; the feet stay where
/// they are put down, and shoulders, weight and gaze answer to whoever comes past.</summary>
internal sealed partial class Live
{
    /// <summary>The row of the live texture that is theirs.</summary>
    internal int Row;
    /// <summary>Posed at least once, so that <see cref="Palms"/> can be read.</summary>
    internal bool Drawn;
    /// <summary>How much of what is done by hand shows, for coming and going without a jump.</summary>
    internal float In;
    internal bool Leaving;
    internal readonly Transform3D[] Palms = new Transform3D[2];
    internal readonly Footing Feet = new();

    private Cloth _wrap, _hem;
    private N2 _chest, _hips;
    private N2 _was, _velocity, _push;
    private float _brace;
    private float _pace, _go, _sink, _heed, _glance, _swayTo, _swayFor, _since;
    private Spring _look, _up, _guard, _side, _sway, _kick;
    private readonly float[] _ground = new float[2];
    private readonly Aside[] _elbows = new Aside[2], _hands = new Aside[2], _knees = new Aside[2];
    private int _reactions;
    private bool _minded, _right;

    internal void Begin(Figure f, int row)
    {
        (Row, Drawn, In, Leaving) = (row, false, 0, false);
        _brace = 0;
        ResetConversation(f);
        Feet.Reset();
        (_wrap, _hem, _chest, _hips) = (default, default, default, default);
        (_velocity, _pace, _sink, _heed, _glance, _minded) = (default, f.Speed, 0, 0, 0, false);
        (_look, _up, _guard, _side, _sway, _kick, _push) = (default, default, default, default, default, default, default);
        (_was, _since, _go) = (Plan(f.Here), 0, Acting.Gait(f.Clip) ? 1 : 0);
        (_swayTo, _swayFor) = (0, 1 + f.Seed % 1 * 5);
        _ground[0] = _ground[1] = 0;
        (_elbows[0], _elbows[1], _hands[0], _hands[1], _knees[0], _knees[1]) = (default, default, default, default, default, default);
        _reactions = f.Passer?.Reactions ?? 0;
    }

    private static N2 Plan(Vector3 p) => new(p.X, p.Z);

    // Hands that are at something stay at it, whatever the shoulders do.
    private static bool Bound(Clip clip) => clip is >= Clip.Choose and <= Clip.Photo and not (Clip.Photo or Clip.Sip) or >= Clip.Tend and <= Clip.Pack
        or >= Clip.Sort and <= Clip.PickUp or Clip.WalkWheels or Clip.Light or Clip.Lean;

    // A porter's hold the strap on his brow, and go where his head does.
    private static bool Strapped(Clip clip) => clip == Clip.WalkLoad;

    // The right one is up before the body, with beads or a prayer wheel in it.
    private static bool Raised(Clip clip) => clip is Clip.WalkBeads or Clip.WalkMani or Clip.Count or Clip.Twirl;

    /// <summary>This frame's pose, written as the shader reads it.</summary>
    internal void Pose(Figure f, Acting acting, float dt, Vector3 player, in Body you, Footing? shod, ReadOnlySpan<Vector3> legs, Func<Vector3, float>? ground, Span<float> into, Span<float> cloth, N2 wind, float rain)
    {
        var moves = f.Look.Moves;
        In = Math.Clamp(In + dt * (Leaving ? -3.5f : 3), 0, 1);
        float ease = Mathf.SmoothStep(0, 1, In);
        var pass = f.Passer;
        var here = Plan(f.Here);
        float yaw = f.Yaw + (pass?.Swivel ?? 0);
        dt = Max(dt, 1e-4f);
        // Somebody who was put elsewhere starts afresh there.
        bool moved = (here - _was).LengthSquared() > .36f;
        if (moved) { Feet.Reset(); _was = here; }
        // A slow render can invalidate cloth inertia without disturbing foot contacts.
        bool reset = !Drawn || moved || dt > .15f;
        if (reset) (_wrap, _hem) = (default, default);
        // The people of the streets move with the engine's ticks. A frame may come between two of them.
        _since += dt;
        if (here != _was || _since > .034f)
        {
            _velocity = N2.Lerp(_velocity, (here - _was) / _since, 1 - Exp(-_since * 18));
            (_was, _since) = (here, 0);
        }
        float pace = _velocity.Length();

        bool gait = Acting.Gait(f.Clip);
        var (from, count) = moves.Rows[f.Clip == Clip.Shuffle ? Clip.Stand : f.Clip];
        int i = f.Clip == Clip.Shuffle ? 0 : Math.Min((int)f.Frame, count - 1);
        acting.Recall(moves, from + i, from + i + 1, f.Clip == Clip.Shuffle ? 0 : f.Frame - i);
        if (gait && f.Reach < 1) acting.Toward(moves, moves.Still[f.Clip], 1 - f.Reach);
        BlendTurn(f, acting, moves, i);
        acting.Raise();
        _go = Mathf.MoveToward(_go, gait ? 1 : 0, dt * 4.5f);
        Span<Transform3D> palms = [acting.Palm(0), acting.Palm(1)];
        var skull = acting.Skull;

        // The shoes, before anything above them moves.
        var left = Shoe(0);
        var right = Shoe(1);
        Footing.Shoe Shoe(int side)
        {
            var (spot, toe, high) = acting.Shoe(side);
            return new(new N2(spot.X, spot.Y) * f.Size, toe, gait ? moves.Stands[(from + (int)Round(f.Frame) % count) * 2 + side] : high < .05f);
        }
        Span<Body> toes = stackalloc Body[2];
        bool close = shod is not null && (you.At - here).LengthSquared() < 1.2f;
        for (int s = 0; close && s < 2; s++) toes[s] = shod!.Feet[s].Sole;
        Feet.Step(dt, here, yaw, _velocity, _go, left, right, close ? toes : default);
        if (pass is not null) pass.Feet = Feet;

        var poise = new Poise();
        Weigh(f, ref poise, dt, pace, gait, close ? N2.Dot(you.At - here, Body.Left(yaw)) : 0);
        if (pass is not null) Answer(f, pass, ref poise, dt, player);
        Converse(f, dt, ease, yaw, ref poise);
        Gaze(f, ref poise, dt, player, yaw, moves.Skulls[from + i].Origin.Y - .05f);
        Brace(f, ref poise, dt, yaw, wind, rain);
        Fade(ref poise, ease);
        acting.Bear(poise);
        if (PointWeight > .001f) acting.Indicate(PointSide, _direction, PointWeight);
        acting.Nod((.09f * _brace + .11f * _bow + (f.Clip == Clip.Greet ? 0 : _face.Nod)) * ease);
        if (_ack > .001f && f.Hand <= 0 && !Bound(f.Clip)) acting.Acknowledge(f.Seller?.Side ?? 1, _ack * ease);
        if (f.Seller is { } seller)
            acting.Incline(seller.Tilt * ease * _heed);
        if (Strapped(f.Clip)) acting.Clutch(skull, palms);
        bool bound = Bound(f.Clip), held = bound || Strapped(f.Clip);
        // What they are at stays where it is, also when they have shifted out of somebody's way.
        var off = pass?.Off ?? default;
        var back = new Vector3(N2.Dot(off, Body.Left(yaw)), 0, N2.Dot(off, Body.Ahead(yaw))) / f.Size;
        if (bound && (poise.Twist != 0 || poise.Lean != default || poise.Hips != default || off != default))
            for (int s = 0; s < 2; s++) acting.Rest(s, palms[s] with { Origin = palms[s].Origin - back });
        if (f.Hand > 0)
        {
            var own = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * f.Size), f.Here).AffineInverse() * f.Held;
            var palm = acting.Palm(1);
            acting.Rest(1, new Transform3D(palm.Basis.Orthonormalized(), palm.Origin).InterpolateWith(own.Orthonormalized(), Mathf.SmoothStep(0, 1, f.Hand) * ease));
        }
        if (f.CounterHeight > 0 && _clear > 0)
            acting.ClearCounter(f.CounterHeight, ease * Mathf.SmoothStep(0, 1, _clear));
        for (int s = 0; s < 2; s++)
        {
            float limit = pass is null ? 0 : (pass.Build.Half + pass.Build.Deep - .045f) / f.Size, tight = Mathf.SmoothStep(0, .4f, s == 0 ? poise.Tuck.X : poise.Tuck.Y);
            if (pass is not null) acting.Narrow(s, limit, tight, held);
            if (!held && f.Clip is not (Clip.Pull or Clip.Carry) && (s == 0 || f.Hand <= 0 && !Raised(f.Clip))) acting.Lay(s, f.Look.Bulk, ease, limit, tight);
        }
        var to = you.At - here;
        if (to.LengthSquared() < 1.2f)
        {
            // The player's body as it is seen from here.
            var other = new Body(new N2(N2.Dot(to, Body.Left(yaw)), N2.Dot(to, Body.Ahead(yaw))) / f.Size, you.Yaw - yaw, new(you.Build.Half / f.Size, you.Build.Deep / f.Size));
            for (int s = 0; s < 2; s++) acting.Yield(s, other, held, ref _elbows[s], ref _hands[s], dt);
        }

        Span<Vector2> shift = stackalloc Vector2[2];
        Span<float> turn = stackalloc float[2], up = stackalloc float[2];
        for (int s = 0; s < 2; s++)
        {
            var foot = Feet.Feet[s];
            // From the plan to the figure's own space.
            float x = N2.Dot(foot.Moved, Body.Left(yaw)), z = N2.Dot(foot.Moved, Body.Ahead(yaw));
            shift[s] = new Vector2(x, z) * (ease / f.Size);
            turn[s] = foot.Turn * ease;
            float under = 0;
            if (ground is not null)
            {
                var spot = new Vector3(foot.At.X, f.At.Y, foot.At.Y);
                under = Math.Clamp(ground(spot) - f.At.Y, -.2f, .2f);
            }
            _ground[s] = Mathf.Lerp(_ground[s], under, 1 - Exp(-dt * 14));
            up[s] = (_ground[s] / f.Size + foot.Lift * .055f) * ease;
        }
        _sink = Max(0, _sink - dt * .22f);
        _sink = Max(_sink, acting.Plant(shift, turn, up, _sink));
        if (legs.Length > 0 && to.LengthSquared() < 1.2f)
        {
            var own = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * f.Size), f.Here).AffineInverse();
            Span<Vector3> theirs = stackalloc Vector3[legs.Length];
            for (int k = 0; k < legs.Length; k++) theirs[k] = own * legs[k];
            for (int s = 0; s < 2; s++) acting.Knee(s, theirs, ref _knees[s], dt);
        }
        (Palms[0], Palms[1], Drawn) = (acting.Palm(0), acting.Palm(1), true);
        acting.Write(into);

        // The two anchors include the final lean, reach and sidestep. Moving the
        // attachment behind the spine also picks up rotation during a turn in place.
        N2 leftAxis = Body.Left(yaw), forward = Body.Ahead(yaw);
        N2 Anchor(Vector3 p, float behind) => leftAxis * p.X + forward * (p.Z - behind);
        var chest = Anchor(acting.ChestAnchor, .12f);
        var hips = Anchor(acting.HipAnchor, .09f);
        float space = ease * Mathf.SmoothStep(.32f, .84f, to.Length()) * (1 - .7f * (pass?.Tuck ?? 0));
        var velocity = _velocity / f.Size;
        _wrap.Step(dt, velocity + (reset ? default : (chest - _chest) / dt), wind, rain, true);
        _hem.Step(dt, velocity + (reset ? default : (hips - _hips) / dt), wind, rain);
        (_chest, _hips) = (chest, hips);
        WriteStrip(cloth, _wrap, leftAxis, forward, space);
        WriteStrip(cloth[4..], _hem, leftAxis, forward, space);
    }

    private static void WriteStrip(Span<float> row, in Cloth panel, N2 left, N2 ahead, float scale)
    {
        row[0] = N2.Dot(panel.Fold, left) * scale;
        row[1] = N2.Dot(panel.Fold, ahead) * scale;
        row[2] = N2.Dot(panel.Tip, left) * scale;
        row[3] = N2.Dot(panel.Tip, ahead) * scale;
    }

    // The body leans into a start and back into a stop. Standing about, the weight goes from one leg to the other now and then.
    private void Weigh(Figure f, ref Poise poise, float dt, float pace, bool gait, float beside)
    {
        float gain = (pace - _pace) / dt;
        _pace += (pace - _pace) * (1 - Exp(-dt * 7));
        poise.Lean.X += Math.Clamp((pace - _pace) * .16f, -.07f, .07f) * (Abs(gain) < 60 ? 1 : 0);
        bool idle = !gait && (f.Clip is Clip.Stand or Clip.Wait or Clip.Sip or Clip.Photo || Acting.Idle(f.Clip));
        if ((_swayFor -= dt) < 0)
        {
            _swayFor = 3.5f + 5 * Mathf.PosMod(f.Seed * 13.7f + _swayFor * 91.3f, 1);
            _swayTo = _swayTo > 0 ? -.034f : .034f;
        }
        // While somebody comes past it stays on the leg further off.
        if (Abs(beside) > .15f) (_swayTo, _swayFor) = (Abs(_swayTo) * -Sign(beside), Max(_swayFor, 1));
        float sway = _sway.Go(idle ? _swayTo : 0, 4.2f, dt);
        poise.Hips += new Vector3(sway, -.012f * Abs(sway) / .034f, 0);
        poise.Lean.Y -= sway * 1.1f;
        // The weight comes over the shoe that stands.
        poise.Hips.X += .022f * Feet.Weight * (1 - _go);
    }

    // Lean into the drops, turning one shoulder to the wind. A close pass,
    // reaching for an object or speaking always has priority over this layer.
    private void Brace(Figure f, ref Poise poise, float dt, float yaw, N2 wind, float rain)
    {
        float turn = f.Seed * 7.3f % 1;
        bool free = f.Clip is Clip.Walk or Clip.Stand && f.Hand <= 0 && !f.Speaking && !f.Listening
            && f.Passer is not { Heeds: true } and not { Settled: false };
        float gust = Math.Clamp(-N2.Dot(wind, Body.Ahead(yaw)), -.8f, .8f);
        float want = !free || turn < .22f ? 0 : Mathf.SmoothStep(.36f + .21f * turn, .94f, rain)
            * (.54f + .32f * turn + .16f * gust);
        _brace += (want - _brace) * (1 - Exp(-dt * (free ? 3.6f : 14)));
        if (_brace < .001f) return;
        poise.Lean.X += .115f * _brace;
        poise.Twist += (turn < .6f ? -.065f : .065f) * _brace;
    }

    private void Answer(Figure f, Passer pass, ref Poise poise, float dt, Vector3 player)
    {
        float yaw = f.Yaw + pass.Swivel;
        N2 left = Body.Left(yaw), ahead = Body.Ahead(yaw), to = Plan(player) - Plan(f.Here);
        float x = N2.Dot(pass.Lean, left), z = N2.Dot(pass.Lean, ahead);
        poise.Hips += new Vector3(x * .5f, -.2f * pass.Lean.Length(), z * .5f);
        poise.Lean += new Vector2(z, x) * 1.1f;
        poise.Twist += pass.Twist;
        // On the side the player comes past, the elbow comes in.
        float side = to.Length() > .05f ? N2.Dot(N2.Normalize(to), left) : 0;
        _side.Go(side, 13, dt);
        poise.Tuck += new Vector2(Mathf.SmoothStep(-.5f, .5f, _side.At), Mathf.SmoothStep(-.5f, .5f, -_side.At)) * pass.Tuck;
        // Shoved at the shoulder: the back goes first, the hips and a foot follow, then it all comes upright again.
        float kick = _kick.Go(pass.Jolt > .35f ? pass.Jolt : 0, pass.Jolt > .35f ? 17 : 8, dt);
        if (kick > .005f)
        {
            if (pass.OffSpeed.Length() > .15f) _push = N2.Normalize(pass.OffSpeed);
            else if (_push == default) _push = -(to.Length() > .05f ? N2.Normalize(to) : ahead);
            poise.Lean += new Vector2(N2.Dot(_push, ahead), N2.Dot(_push, left)) * (.13f * kick);
            poise.Hips.Y -= .03f * kick;
            poise.Flail = Max(poise.Flail, kick);
        }
        else _push = default;
        if (pass.Reactions != _reactions)
        {
            _reactions = pass.Reactions;
            if (pass.Last is Reaction.Recover or Reaction.Turn) _glance = 1.4f + .8f * (f.Seed % 1);
            else if (pass.Last == Reaction.Aside || (f.Seed * 7 + _reactions * .37f) % 1 < .6f) _glance = Max(_glance, .7f + .6f * (f.Seed % 1));
        }
        // A hand comes up only against somebody right before the chest.
        bool close = pass.Last is Reaction.Recover or Reaction.Turn && pass.Rest > .5f && to.Length() < .62f && N2.Dot(to, ahead) > .12f && !Bound(f.Clip) && !Strapped(f.Clip);
        if (_guard.At < .02f) _right = _side.At <= 0;
        float guard = _guard.Go(close ? 1 : 0, close ? 13 : 6, dt);
        if (guard > .01f) poise.Guard += _right ? new Vector2(0, guard) : new Vector2(guard, 0);
        // Half of all people look up as somebody comes near.
        bool minds = pass.Notice > .45f;
        if (minds && !_minded && (f.Seed * 11.3f) % 1 < .55f) _glance = Max(_glance, .8f + .9f * (f.Seed % 1));
        _minded = minds;
    }

    // The eyes go to the player for a moment and back to their own business. The head comes round after them with some weight.
    private void Gaze(Figure f, ref Poise poise, float dt, Vector3 player, float yaw, float high)
    {
        _glance = Max(0, _glance - dt);
        Vector3? at = _glance > 0 ? player + Vector3.Up * 1.6f : f.Minds;
        if (_refer > .01f && _glance <= 0)
        {
            var from = f.Here + Vector3.Up * high * f.Size;
            var toward = (at ?? from + Vector3.Back.Rotated(Vector3.Up, yaw)) - from;
            at = from + toward.Normalized().Lerp(_direction.Rotated(Vector3.Up, yaw), _refer);
        }
        float look = 0, up = 0;
        if (at is { } p)
        {
            var eyes = f.Here + Vector3.Up * high * f.Size;
            var to = p - eyes;
            look = Mathf.AngleDifference(yaw, Atan2(to.X, to.Z));
            up = Math.Clamp(Atan2(to.Y, new Vector2(to.X, to.Z).Length()), -.6f, .4f);
            // Nobody looks over their own back: round as far as the neck goes, or not at all.
            if (Abs(look) > 2) at = null;
            look = Strapped(f.Clip) ? Math.Clamp(look, -.5f, .5f) : Math.Clamp(look, -1.35f, 1.35f);
        }
        if (at is not null && _display > .001f && f.Seller is { } seller)
        {
            up = Mathf.Lerp(up, -.44f, _display);
            look = Mathf.Lerp(look, (seller.Side == 0 ? 1 : -1) * .21f, _display);
        }
        _heed = Mathf.MoveToward(_heed, at is null ? 0 : 1, dt * 3.2f);
        if (_heed <= 0) (_look, _up) = (default, default);
        (poise.Look, poise.Up) = (_look.Go(at is null ? _look.At : look, 8.5f, dt), _up.Go(at is null ? _up.At : up, 8.5f, dt));
        poise.Heed = Mathf.SmoothStep(0, 1, _heed);
        // Register the target before the head arrives. The shoulders follow the head.
        var residual = at is null ? Vector2.Zero : new Vector2(
            Math.Clamp(look - poise.Look * poise.Heed, -.29f, .29f),
            Math.Clamp(up - poise.Up * poise.Heed, -.18f, .18f));
        _fixation = _fixation.Lerp(residual, 1 - Exp(-dt * 31));
        Eyes = _fixation + new Vector2(_face.Across, -_face.Down);
        float turn = !Bound(f.Clip) && !Strapped(f.Clip) && f.Hand <= 0 && (f.Listening || f.Speaking || f.Passer is { Heeds: true })
            ? Math.Clamp(poise.Look * poise.Heed * .26f, -.19f, .19f) : 0;
        _shoulder += (turn - _shoulder) * (1 - Exp(-dt * 4.5f));
        poise.Twist += _shoulder * (1 - _go) * (1 - Math.Clamp(f.Passer?.Tuck ?? 0, 0, 1));
    }

    private static void Fade(ref Poise p, float by)
    {
        if (by >= 1) return;
        (p.Hips, p.Lean, p.Twist, p.Heed, p.Tuck, p.Guard, p.Flail) = (p.Hips * by, p.Lean * by, p.Twist * by, p.Heed * by, p.Tuck * by, p.Guard * by, p.Flail * by);
    }
}

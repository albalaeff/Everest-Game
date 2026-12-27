using System;
using System.Collections.Generic;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static System.MathF;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>Rock pigeons that wheel over the roofs in a loose bunch, beating together and gliding together.</summary>
public sealed class Flock
{
    public Flock(Vector3 middle, int count, int seed)
    {
        (Middle, _chance) = (middle, new(seed));
        _side = seed % 2 == 0 ? 1 : -1;
        _at = middle + new Vector3(0, 0, _wide);
        _yaw = _side * PI / 2;
        for (int i = 0; i < count; i++) Birds.Add(new(this, i, _chance));
    }

    public Vector3 Middle { get; }
    public List<Rover> Birds { get; } = [];

    // The leading point of the bunch.
    private readonly Random _chance;
    private readonly int _side;
    private Vector3 _at;
    private float _yaw, _clock, _wide = 46, _goal = 46, _next, _sail;
    internal float Yaw => _yaw;
    internal bool Gliding => _sail < 0;
    internal Vector3 At => _at;

    public void Step(float dt)
    {
        _clock += dt;
        if ((_next -= dt) < 0) (_next, _goal) = (3 + 5 * _chance.NextSingle(), 28 + 30 * _chance.NextSingle());
        // They beat for some seconds and then all sail for one or two.
        if ((_sail -= dt) < -1.6f) _sail = 3 + 4 * _chance.NextSingle();
        _wide += (_goal - _wide) * Ease.Near(.5f, dt);
        var off = (_at - Middle) with { Y = 0 };
        float far = Max(1, off.Length()), pull = Math.Clamp((far - _wide) / 22, -.9f, .9f);
        float want = Atan2(off.X, off.Z) + _side * (PI / 2 + pull);
        _yaw += Math.Clamp(Ease.Turn(_yaw, want) * 1.4f, -.75f, .75f) * dt;
        float high = Middle.Y + 3.2f * Sin(_clock * .23f + Middle.X) + 1.8f * Sin(_clock * .61f);
        _at += new Vector3(Sin(_yaw), 0, Cos(_yaw)) * (12.4f * dt);
        _at.Y = high;
        foreach (var bird in Birds) bird.Step(dt);
    }
}

/// <summary>One of the bunch: it holds its place in it, a little late and never quite.</summary>
public sealed class Rover : IFeathered
{
    internal Rover(Flock flock, int place, Random chance)
    {
        (_flock, Seed) = (flock, place * 1.31f + chance.NextSingle());
        // Behind one another and to either side, more than a wing's width apart.
        _slot = new((place % 3 - 1) * 1.7f + chance.NextSingle() * .6f, (place * 5 % 4 - 1.5f) * .55f, -(place / 3) * 2.1f - chance.NextSingle() * .8f);
        Size = .94f + .12f * chance.NextSingle();
        (_yaw, _beat) = (flock.Yaw, chance.NextSingle());
        At = Aim();
        Show();
    }

    private readonly Flock _flock;
    private readonly Vector3 _slot;
    private PigeonPose _pose;
    private Spring _bank, _pitch, _pace = new(12.4f), _rise;
    private float _yaw, _beat, _effort = 1, _clock;

    public Vector3 At { get; private set; }
    public float Size { get; }
    public float Load { get; private set; }
    public float Lid => 0;
    public float Seed { get; }
    public Vector3 Going { get; private set; }
    public void Write(Span<float> bones) => _pose.Write(bones);

    private Vector3 Aim()
    {
        float yaw = _flock.Yaw, t = _clock;
        var slot = _slot + new Vector3(.5f * Sin(t * .7f + Seed * 5), .35f * Sin(t * .9f + Seed * 3), .7f * Sin(t * .4f + Seed * 7));
        return _flock.At + new Vector3(Cos(yaw), 0, -Sin(yaw)) * slot.X + Vector3.UnitY * slot.Y + new Vector3(Sin(yaw), 0, Cos(yaw)) * slot.Z;
    }

    internal void Step(float dt)
    {
        _clock += dt;
        var way = new Vector3(Sin(_yaw), 0, Cos(_yaw));
        var to = Aim() - At;
        // Steers to a point ahead of its place.
        var ahead = to + new Vector3(Sin(_flock.Yaw), 0, Cos(_flock.Yaw)) * 9;
        float off = Ease.Turn(_yaw, Atan2(ahead.X, ahead.Z)), v = Max(6, _pace);
        _bank.To(Math.Clamp(Atan(off * 2.2f * v / 9.81f), -1, 1), 6, dt);
        _yaw += 9.81f * Tan(_bank) / v * dt;
        _pace.To(Math.Clamp(12.4f + Vector3.Dot(to, way) * .9f, 8, 17), 3, dt);
        _rise.To(Math.Clamp(to.Y * 1.4f, -3, 3), 4, dt);
        Going = way * _pace + Vector3.UnitY * _rise;
        At += Going * dt;
        float need = _flock.Gliding && _rise < .8f ? 0 : Math.Clamp(.55f + .15f * _rise + .05f * Vector3.Dot(to, way), .3f, 1);
        _effort = Ease.Lerp(_effort, need, Ease.Near(7, dt));
        if (_effort > .07f || need > 0) _beat = (_beat + 6.3f * (.96f + .06f * Sin(Seed * 9)) * dt) % 1;
        Load = Ease.Lerp(Load, _effort * Sin(Tau * _beat) * (_beat < .5f ? 1 : .45f) + (1 - _effort) * .35f, Ease.Near(40, dt));
        _pitch.To(.06f + .4f * _rise / v, 6, dt);
        Show();
    }

    private void Show()
    {
        var body = Quaternion.CreateFromYawPitchRoll(_yaw, -_pitch, -_bank);
        FootPose Leg(int side) => new()
        {
            At = Vector3.Transform(new(side * .015f, -.047f, -.056f), body), Up = Vector3.Normalize(Vector3.Transform(new(0, 1, -.3f), body)),
            Way = Vector3.Normalize(Vector3.Transform(new(0, -.35f, -1), body)), Curl = 1
        };
        _pose = new()
        {
            Body = body, Head = Quaternion.CreateFromYawPitchRoll(_yaw, .04f, -_bank * .35f), HeadAt = Vector3.Transform(new(0, .046f, .121f), body), Puff = .97f,
            Left = Wing(1), Right = Wing(-1), TailRaise = -.05f, TailFan = .16f + .4f * Abs(_bank), TailRoll = _bank * .4f, LeftFoot = Leg(1), RightFoot = Leg(-1)
        };
    }

    // As the square's pigeons beat at speed; their glide is a shallow V.
    private WingPose Wing(int side)
    {
        float wave = Cos(Tau * _beat), up = _beat > .5f ? Sin(PI * (_beat - .5f) * 2) : 0, down = _beat < .5f ? Sin(Tau * _beat) : 0;
        return new()
        {
            Raise = Ease.Lerp(.24f, .2f + .72f * wave, _effort) - side * .1f * _bank, Reach = Ease.Lerp(.02f, .1f - .16f * wave, _effort), Tilt = Ease.Lerp(.05f, .34f * up - .12f * down, _effort),
            Twist = Ease.Lerp(0, .4f * up - .22f * down, _effort), Fold = Ease.Lerp(.2f, .04f + .42f * up, _effort)
        };
    }
}

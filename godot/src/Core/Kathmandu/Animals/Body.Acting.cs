using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;

namespace Everest.Core.Kathmandu.Animals;

// What it is doing, and how one thing goes over into the next.
internal sealed partial class Body
{
    private readonly Stances _poses;
    private readonly PoseHolder _made = new();
    private Motion? _way;
    private float _wayFor, _actFor;
    private Act? _act;
    private bool _changed;
    // What was shown before the gait went over it, how fast that was changing, and what is left of the last change.
    private Pose _shown, _pace, _off, _offPace;
    private readonly float[] _dice = new float[3];

    /// <summary>The stance it is in, or on its way to.</summary>
    internal Stance Stance { get; private set; }
    internal string? Doing => _act?.Name;
    /// <summary>Whether what it does keeps it on the spot.</summary>
    internal bool Fixed => _act is { From: not null };
    /// <summary>Whether it is between two stances.</summary>
    internal bool Shifting => _way is not null;
    /// <summary>Three numbers from 0 to 1, new for every act: no two are the same.</summary>
    internal ReadOnlySpan<float> Dice => _dice;
    /// <summary>How long since it began what it does.</summary>
    internal float Since => _actFor;

    /// <summary>Into another stance, by the way an animal goes there. False while it is busy with the last.</summary>
    internal bool Settle(Stance to)
    {
        if (to == Stance) return true;
        if (_way is not null) return false;
        Stop();
        if (Stance == Stance.Stand)
            for (int i = 0; i < 3; i++) _down[i] = _chance.NextSingle();
        var way = _poses.Way(Stance, to, _down, out var through);
        (_way, _wayFor, Stance, _changed) = (way, 0, through, true);
        return through == to;
    }

    internal void Begin(Act act)
    {
        for (int i = 0; i < 3; i++) _dice[i] = _chance.NextSingle();
        (_act, _actFor, _changed) = (act, 0, true);
    }

    internal void Stop()
    {
        if (_act is null) return;
        (_act, _changed) = (null, true);
        NoseAt = null;
    }

    private float _beat;

    /// <summary>Whether an act went past a moment of its own just now.</summary>
    internal bool At(float t, float moment) => t >= moment && t - _beat < moment;
    /// <summary>Whether one of its moments, so many seconds apart, came just now.</summary>
    internal bool Every(float t, float apart) => MathF.Floor(t / apart) != MathF.Floor((t - _beat) / apart);

    private Pose Acting(float dt)
    {
        _beat = dt;
        if (_way is not null && (_wayFor += dt) >= _way.Length) (_way, _changed) = (null, true);
        if (_act is { Length: > 0 } a && _actFor + dt >= a.Length) Stop();
        var p = _way is null ? _poses.Rest(Stance, _down) : _way[_wayFor];
        _made.P = p;
        // Rolled up, its nose lies on its hind paws; a cow's lies against its flank.
        if (Stance == Stance.Curl) NoseAt = World(Breed.Cow ? new((_down[0] < .5f ? -1 : 1) * .420f, .175f, -.110f) : new(-.200f, .055f, .150f));
        else if (_act is null) NoseAt = null;
        Idle(_made);
        if (_act is not null)
        {
            _actFor += dt;
            _act.Play(this, _actFor, _made);
        }
        p = _made.P;
        // A foot that is let go of keeps the place it had.
        for (int i = 0; i < 4; i++)
            if (p.Paws[i].Held <= 0) p.Paws[i].At = _shown.Paws[i].At;
            else if (_shown.Paws[i].Held <= .01f)
            {
                // And one that is taken up goes there straight.
                _shown.Paws[i].At = p.Paws[i].At;
                _off.Paws[i].At = _offPace.Paws[i].At = _pace.Paws[i].At = default;
            }
        Span<float> now = p.All, was = _shown.All, pace = _pace.All, off = _off.All, offPace = _offPace.All;
        if (_changed)
        {
            // Whatever it was at carries on for a moment and dies away.
            for (int i = 0; i < Pose.Width; i++) (off[i], offPace[i]) = (was[i] - now[i], Math.Clamp(pace[i], -6, 6));
            _changed = false;
        }
        float quick = Breed.Cow ? 6 : 10, left = MathF.Exp(-quick * dt);
        for (int i = 0; i < Pose.Width; i++)
        {
            float drive = offPace[i] + quick * off[i];
            off[i] = (off[i] + drive * dt) * left;
            offPace[i] = (offPace[i] - quick * drive * dt) * left;
            now[i] += off[i];
            pace[i] = (now[i] - was[i]) / Math.Max(dt, 1e-3f);
        }
        _shown = p;
        return p;
    }

    // How it lies this time; the way down was thrown with the same dice.
    private readonly float[] _down = [.5f, .5f, .5f];
    private float _slow, _swish, _swished = 1;

    // Nobody stands like a statue: the weight goes from foot to foot, the head is never quite still.
    private void Idle(PoseHolder h)
    {
        ref var p = ref h.P;
        float t = Time * (Breed.Cow ? .6f : 1), size = Breed.Cow ? 2.2f : 1, still = 1 - _going;
        float N(float rate, float seed) => MathF.Sin(t * rate + seed) * .6f + MathF.Sin(t * rate * 2.17f + seed * 3.1f) * .4f;
        float stands = Stance == Stance.Stand ? still : 0;
        p.Aside += .010f * size * N(.43f, 1) * stands;
        p.Roll += .018f * N(.43f, 1.4f) * stands;
        p.Aft += .006f * size * N(.31f, 4) * stands;
        p.Neck += .030f * N(.37f, 2) * still;
        p.Head += .030f * N(.53f, 5) * still;
        p.HeadRoll += .025f * N(.29f, 7) * still;
        p.TailSide += .05f * N(.41f, 3);
        if (!Breed.Cow || Stance == Stance.Curl) return;
        // The tail is hardly ever quiet: there are always flies.
        if ((_swish -= _beat) < 0) (_swish, _swished) = (1.2f + 6 * _chance.NextSingle(), _chance.NextSingle() < .5f ? -1 : 1);
        float since = 1.2f - _swish;
        if (since > 0) CowActs.Swish(ref p, since, _swished, Stance == Stance.Lie ? .35f : .65f);
    }
}

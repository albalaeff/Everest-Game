using System;
using System.Collections.Generic;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using static System.MathF;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>What the city hears and sees of a bird: a call, or a splash with its strength.</summary>
public readonly record struct Cue(string What, Vector3 At, float Loud);

/// <summary>What all large birds share: how they fly, how the wings, tail and legs follow from it, and how the head is held.
/// They turn by banking, and climb by beating or on rising air.</summary>
public abstract class Winged : IFeathered
{
    protected Winged(Fowl kind, Random chance, float seed)
    {
        (Kind, Chance, Seed, Bones, _voice) = (kind, chance, seed, new(kind), new((int)(seed * 1000)));
        Silence = Told(4, 45);
        Size = .95f + .10f * (seed * 7.3f % 1);
    }

    protected Fowl Kind { get; }
    protected Skeleton Bones { get; }
    protected Random Chance { get; }
    protected float Any(float from, float to) => Ease.Lerp(from, to, Chance.NextSingle());
    protected bool Odds(float p) => Chance.NextSingle() < p;

    public Vector3 At { get; protected set; }
    public Vector3 Going { get; protected set; }
    public float Yaw { get; protected set; }
    public float Size { get; }
    public float Seed { get; }
    public float Load { get; private set; }
    public float Lid { get; protected set; }
    public FowlPose Pose { get; private set; }
    public void Write(Span<float> bones) => Bones.Write(Pose, bones);
    /// <summary>What there was to hear and see since this was last cleared.</summary>
    public List<Cue> Cues { get; } = [];
    public abstract bool Flying { get; }

    protected static Vector3 Way(float yaw) => new(Sin(yaw), 0, Cos(yaw));
    protected static Vector3 Left(float yaw) => new(Cos(yaw), 0, -Sin(yaw));

    // The body: nose up, and over to the right.
    protected Spring Nose, Roll, Puff = new(1), Gape;
    // The head's pivot from the middle of the body, in the body's heading but level; where it looks from the heading; nose down; over.
    protected Tether Head;
    protected Spring Gaze, Nod, Tilt;
    // The wings: 0 shut and 1 open; where in the beat, how hard, how far drawn in.
    protected float Open, Beat, Effort;
    protected Spring Draw, Lifted;
    protected Spring Fan, TailUp, TailTwist;
    // 0 tucked away, 1 hanging out.
    protected Spring Legs;
    protected float Clock { get; private set; }

    // ---------------------------------------------------------------- flying

    protected float Pace { get; set; }
    protected float Rise { get; set; }
    // Over to the left: the turn goes with it.
    private Spring _bank;
    protected float Bank => _bank;

    protected void Launch(float pace, float rise)
    {
        (Pace, Rise) = (pace, rise);
        _bank.Set(0);
    }

    /// <summary>On in the air: round to a heading by banking, and to a speed and a climb as fast as wings allow.</summary>
    protected void Steer(float dt, float yaw, float pace, float rise, float most, float quick = 3.4f, float push = 2.4f)
    {
        float v = Max(4, Pace), off = Ease.Turn(Yaw, yaw);
        _bank.To(Math.Clamp(Atan(off * 1.3f * v / 9.81f), -most, most), quick, dt);
        Yaw += 9.81f * Tan(_bank) / v * dt;
        Pace += Math.Clamp(pace - Pace, -push * dt, push * dt);
        Rise += Math.Clamp((rise - Rise) * 2.2f, -4.5f, 4.5f) * dt;
        Move(dt);
    }

    protected void Move(float dt)
    {
        Going = Way(Yaw) * Pace + Vector3.UnitY * Rise;
        At += Going * dt;
    }

    /// <summary>The wings' beat goes on: so many a second, so hard. A bird that stops beating does it with its wings level.</summary>
    protected void Flap(float dt, float beats, float effort, float quick = 7)
    {
        Effort = Ease.Lerp(Effort, effort, Ease.Near(quick, dt));
        if (effort > 0 || Effort > .06f)
        {
            float before = Beat;
            Beat = (Beat + beats * dt) % 1;
            // The last stroke ends where the glide begins.
            if (effort <= 0 && before < .25f && Beat >= .25f && Effort < .5f) Effort = Min(Effort, .06f);
        }
        float stroke = Beat < .5f ? Sin(Tau * Beat) : .5f * Sin(Tau * Beat);
        Load = Ease.Lerp(Load, Effort * stroke + (1 - Effort) * .55f * Open, Ease.Near(30, dt));
    }

    /// <summary>How the wings beat: the middle and the width of the stroke in radians, how far the hand folds on the way up, and the wings' angle in a glide.</summary>
    protected readonly record struct Stroke(float Middle, float Width, float Fold, float Glide);
    protected abstract Stroke Style { get; }

    private WingPose Wing(int side)
    {
        if (Open <= 0) return new() { Shut = true, Raise = Lifted * (LiftedSide == side || LiftedSide == 0 ? 1 : 0) };
        var style = Style;
        float wave = Cos(Tau * Beat), up = Beat > .5f ? Sin(PI * (Beat - .5f) * 2) : 0, down = Beat < .5f ? Sin(Tau * Beat) : 0;
        // The hand comes after the arm.
        float late = Cos(Tau * (Beat - .07f));
        var wing = new WingPose
        {
            Raise = Ease.Lerp(style.Glide, style.Middle + style.Width * wave, Effort) - side * .10f * _bank,
            Reach = Ease.Lerp(0, .05f - .14f * wave, Effort) - .10f * Draw,
            Tilt = Ease.Lerp(.04f, .24f * up - .10f * down, Effort) + side * .16f * Math.Clamp(_bank.Rate, -1, 1),
            Twist = Ease.Lerp(.02f, .34f * up - .18f * down - .05f * late, Effort),
            Fold = Math.Clamp(Ease.Lerp(Draw, .03f + Draw * .5f + style.Fold * up, Effort) + side * .05f * _bank, 0, 1)
        };
        if (Open >= 1) return wing;
        // Opening or going away.
        float shut = 1 - Open;
        wing.Fold = Ease.Lerp(wing.Fold, 1, Ease.Step(0, .85f, shut));
        wing.Raise = Ease.Lerp(wing.Raise, 0, Ease.Step(.15f, 1, shut));
        wing.Reach *= Open;
        wing.Tilt *= Open;
        wing.Twist *= Open;
        return wing;
    }

    // Which shut wing is lifted off the flank: 1 the left, -1 the right, 0 both.
    protected int LiftedSide { get; set; }

    // ---------------------------------------------------------------- the head

    private float _nextBlink = 1;

    protected void Blink(float dt, float sleepy = 0)
    {
        _nextBlink -= dt;
        if (_nextBlink < -.18f) _nextBlink = Any(1.8f, 7);
        Lid = Max(sleepy, _nextBlink < 0 ? Sin(PI * -_nextBlink / .18f) : 0);
    }

    protected Quaternion Facing => Quaternion.CreateFromYawPitchRoll(Yaw, -Nose, Roll);

    /// <summary>From the body's heading, level, to the world's axes.</summary>
    protected Vector3 Turned(Vector3 at) => Left(Yaw) * at.X + Vector3.UnitY * at.Y + Way(Yaw) * at.Z;

    /// <summary>Where a foot is, from the middle of the body along the world's axes, for the size it is drawn at.</summary>
    protected abstract FootPose Foot(int side, Quaternion body);

    protected virtual void Tick(float dt)
    {
        Clock += dt;
        Speak(dt);
    }

    // ---------------------------------------------------------------- the voice

    // Its own chance: what it says changes nothing it does.
    private readonly Random _voice;
    private string _word = "";
    private int _calls;
    private float _breath, _said = 9, _long = .3f, _loud;

    protected float Told(float from, float to) => Ease.Lerp(from, to, _voice.NextSingle());
    /// <summary>Seconds until it has something to say again.</summary>
    protected float Silence { get; set; }

    /// <summary>Calls so many times, one breath after the other, each with the bill open for so long.</summary>
    protected void Call(string word, int times, float loud, float seconds) => (_word, _calls, _loud, _long) = (word, times, loud, seconds);

    private void Speak(float dt)
    {
        _said += dt;
        if ((_breath -= dt) > 0 || _calls <= 0) return;
        _calls--;
        (_said, _breath) = (0, _long * Told(1.5f, 2.2f));
        Cues.Add(new(_word, At + Turned(Head.Value), _loud));
    }

    // How far a call opens the bill.
    private float Calling => Ease.Step(0, .05f, _said) * Ease.Step(_long, _long - .10f, _said);

    protected void Show()
    {
        var body = Facing;
        var head = Turned(Head.Value);
        // The neck is only so long.
        var root = Vector3.Transform(Bones.Throat, body);
        var neck = head - root;
        float far = neck.Length(), most = Bones.Neck * 1.06f, call = Calling;
        if (far > most) head = root + neck * (most / far);
        Pose = new()
        {
            Body = body, Head = Quaternion.CreateFromYawPitchRoll(Yaw + Gaze, Nod - .10f * call, Tilt), HeadAt = head, Puff = Puff, Gape = Max(.30f * call, Gape),
            Left = Wing(1), Right = Wing(-1), TailRaise = TailUp, TailFan = Max(0, Fan), TailRoll = TailTwist,
            LeftFoot = Foot(1, body), RightFoot = Foot(-1, body)
        };
    }
}

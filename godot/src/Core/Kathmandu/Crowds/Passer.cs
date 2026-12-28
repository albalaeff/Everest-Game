using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Crowds;

/// <summary>What somebody is busy with, which says how much of them can make room and when.</summary>
internal enum Busy
{
    /// <summary>On the way somewhere: changes course early, by a little.</summary>
    Walking,
    /// <summary>Stands about or talks: shifts the weight, takes half a step.</summary>
    Idle,
    /// <summary>Looks at goods or has both hands at something: turns on the spot, steps only when shoved.</summary>
    Browsing,
    /// <summary>A hand on the prayer wheels: finishes the stroke, leans in to the wall, no steps.</summary>
    Wheel,
    /// <summary>Sits, serves or works in one place.</summary>
    Fixed
}

/// <summary>What the last shove or brush made somebody do.</summary>
internal enum Reaction { None, Sway, Aside, Recover, Turn }

/// <summary>Somebody near the player. Their own crowd says where they are and what they do; <see cref="Press"/> says what
/// the player's coming through makes of them, for the crowd to add to it.</summary>
internal sealed class Passer
{
    // ---- told by their crowd
    /// <summary>Where their own errand has them, how the hips face there and how fast they go just now.</summary>
    internal Vector2 At, Going;
    /// <summary>For walkers: which way and how fast they would go with no player about.</summary>
    internal Vector2 Errand { get; set; }
    internal float Yaw;
    internal Busy Busy = Busy.Idle;
    internal Build Build = new(.1f, .145f);
    /// <summary>Turns the chest to whoever passes, as men mostly do. The others turn their back, as women mostly do
    /// (Collett and Marsh, 1974).</summary>
    internal bool Open = true;
    /// <summary>How soon they notice and how readily they move, about 1.</summary>
    internal float Temper = 1;
    /// <summary>What they sound like, and whether they never say a cross word.</summary>
    internal Speaker Voice = Speaker.Man;
    internal float Pitch = 1;
    internal bool Mild;
    /// <summary>The current recorded word, including its rests. No mouth motion carries over on release.</summary>
    internal Meant Voicing;
    internal Viseme Lips;
    /// <summary>Their feet, once they are near enough for that to matter.</summary>
    internal Footing? Feet { get; set; }
    /// <summary>One of those the player is among just now.</summary>
    internal bool About { get; set; }
    /// <summary>The player stands before them as if to say something: they look up.</summary>
    internal bool Heeds { get; set; }

    // ---- made of it by the press
    /// <summary>How far they have moved out of the way, and how fast they do.</summary>
    internal Vector2 Off, OffSpeed;
    /// <summary>The shoulders against the hips, to the left. The hips against where the errand has them, to the left.</summary>
    internal float Twist, Swivel;
    /// <summary>How far the shoulders lean over from the hips, in metres on the ground's plan.</summary>
    internal Vector2 Lean;
    /// <summary>How much of their attention the player has: eyes, then head, then shoulders.</summary>
    internal float Notice;
    /// <summary>How far the elbows are drawn in.</summary>
    internal float Tuck;
    /// <summary>For walkers: the speed sideways they want, and how much of their own pace they keep.</summary>
    internal Vector2 Drift;
    internal float Pace = 1;
    /// <summary>A shove that is still in the knees, 1 at first.</summary>
    internal float Jolt;
    internal Reaction Last;
    /// <summary>Goes up by one with every reaction, so that whoever poses or voices it does so once.</summary>
    internal int Reactions;
    /// <summary>How many of them have been answered for with a word or with none, and when they last said one.</summary>
    internal int Heard;
    internal float Spoke = -1e5f;
    /// <summary>Until then nothing new is made of a touch.</summary>
    internal float Rest;
    /// <summary>In the way with nowhere to go.</summary>
    internal bool Backed;

    // ---- its own
    internal Vector2 Aim, AimLean, LeanSpeed;
    internal float AimTwist, AimSwivel, AimTuck, Haste = 6.5f, TwistSpeed, SwivelSpeed, TuckSpeed;
    internal float Seen, Side, Kept, Linger, Think, Lacks;
    /// <summary>For walkers: where they wait to let the player by, and where they left the way they were on.</summary>
    internal Vector2? Bay, Line;
    internal bool Touched;

    internal Vector2 Here => At + Off;
    /// <summary>The body as it stands now, shoulders and all.</summary>
    internal Body Body => new(Here + Lean * .5f, Yaw + Swivel + Twist, Build);
    /// <summary>The body where the errand would have it.</summary>
    internal Body Home => new(At, Yaw, Build);

    /// <summary>How far they would step for the player, and how far the shoulders turn: nobody lets go of what they do.</summary>
    internal float Stride => Busy switch { Busy.Walking => .3f, Busy.Idle => .3f, Busy.Browsing => .1f, _ => 0 };
    internal float Reachable => Busy switch { Busy.Walking => .5f, Busy.Idle => .85f, Busy.Browsing => .55f, Busy.Wheel => .22f, _ => .12f };
    internal float Sway => Busy switch { Busy.Walking or Busy.Idle => .07f, Busy.Browsing => .055f, Busy.Wheel => .045f, _ => .015f };

    /// <summary>Back at their own business, with nothing left of whoever came through.</summary>
    internal bool Settled => Off.LengthSquared() + OffSpeed.LengthSquared() + Lean.LengthSquared() + Drift.LengthSquared() < 1e-5f
        && MathF.Abs(Twist) + MathF.Abs(Swivel) + Notice + Tuck + Jolt < .01f && Pace > .99f && Rest <= 0;

    /// <summary>Whoever walks goes on from where they have been pushed to, and doesn't go back for it. Returns how far that is.</summary>
    internal Vector2 Absorb()
    {
        var by = Off;
        (At, Aim, Off) = (At + by, Aim - by, default);
        return by;
    }

    /// <summary>Whether the player is before their eyes.</summary>
    internal bool Sees(Vector2 who)
    {
        var to = who - Here;
        float far = to.Length();
        return far < .3f || Vector2.Dot(to / far, Body.Ahead(Yaw + Swivel)) > -.2f;
    }

    internal void Reset()
    {
        (Off, OffSpeed, Lean, LeanSpeed, Drift, Aim, AimLean) = (default, default, default, default, default, default, default);
        (Twist, Swivel, Notice, Tuck, Jolt, Rest, AimTwist, AimSwivel, AimTuck, Seen, Side, Kept, Linger) = (0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        (TwistSpeed, SwivelSpeed, TuckSpeed, Think, Lacks, Bay, Line) = (0, 0, 0, 0, 0, null, null);
        (Voicing, Lips) = (Meant.None, default);
        (Pace, Backed, Last, Touched) = (1, false, Reaction.None, false);
    }

    internal void React(Reaction what, float rest)
    {
        (Last, Rest) = (what, rest);
        Reactions++;
    }
}

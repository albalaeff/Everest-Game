using System;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu.Crowds;

/// <summary>One person of a crowd as they are seen: who it is, where they stand and what they are at. Their crowd moves
/// them on, <see cref="Troupe"/> draws them, and whoever is close is posed by hand (<see cref="Live"/>).</summary>
internal class Figure
{
    internal Look Look = null!;
    internal Vector3 At;
    internal float Yaw, Size = 1, Seed, Speed;
    internal Color Dye = Colors.White;
    internal uint Props;
    internal bool Sheltered;
    internal Clip Clip = Clip.Stand;
    /// <summary>The frame of the gesture, and how far it has taken over from the row before it.</summary>
    internal float Frame, Blend = 1;
    internal int From;
    // The walk this one is taking over from, step for step, or -1.
    private int _with = -1;
    internal int Index = -1, Detail = -1;
    /// <summary>The troupe's last picture with them in it.</summary>
    internal int Shown = -1;
    /// <summary>What the player's coming through makes of them, while the player is about.</summary>
    internal Passer? Passer;
    internal Live? Live;
    /// <summary>What they look at of their own accord: whom they talk to, a shop's goods.</summary>
    internal Vector3? Minds;
    /// <summary>What this turn is about. Only a visible, reachable destination gets a pointing gesture.</summary>
    internal Vector3? Direction;
    internal bool Speaking, Listening;
    internal string? Line;
    internal float CounterHeight;
    internal VendorManner? Seller;
    internal int Greeting;
    internal bool Calling;
    internal Viseme CallLips;
    /// <summary>What the right palm lies on, and how far it has got there.</summary>
    internal Transform3D Held;
    internal float Hand;

    /// <summary>Where they stand once they have made room.</summary>
    internal Vector3 Here => Passer is { } p ? At + new Vector3(p.Off.X, 0, p.Off.Y) : At;

    /// <summary>A slow walk is one of short steps, not of long ones in slow motion, and whoever stops brings the feet together.</summary>
    internal float Reach => Math.Max(.05f, Math.Clamp(.4f + .68f * Speed, .4f, 1) * Mathf.SmoothStep(0, .22f, Speed));

    /// <summary>Go over to another gesture. One walk goes on in the step of the other.</summary>
    internal bool Begin(Clip clip, bool cut = false)
    {
        if (Clip == clip && !cut) return false;
        var (from, count) = Look.Rows[Clip];
        bool gait = Acting.Gait(Clip);
        From = gait && Reach < .5f ? Look.Moves.Still[Clip] : from + (int)Frame % count;
        gait &= Acting.Gait(clip);
        if (clip == Clip.Greet)
        {
            Greeting++;
            Seller?.Greet();
        }
        Clip = clip;
        if (!gait) Frame = 0;
        _with = gait ? from : -1;
        Blend = cut ? 1 : 0;
        return true;
    }

    /// <summary>A walk goes on by the ground covered.</summary>
    internal void Stride(float dt) => Cover(Speed * dt);

    /// <summary>So many metres further on, or back. Says whether a foot has come down on them.</summary>
    internal bool Cover(float metres)
    {
        int count = Look.Rows[Clip].Count, half = (int)(2 * Frame / count);
        Frame = Mathf.PosMod(Frame + metres / (Look.Rig.Stride * Size * Reach) * count, count);
        return (int)(2 * Frame / count) != half;
    }

    /// <summary>The row of the stage it comes from, so many frames into this one.</summary>
    internal int Before(int frame) => _with >= 0 ? _with + frame : From;

    /// <summary>The two rows of the stage a figure further off is drawn between.</summary>
    internal (int A, int B, float T) Rows()
    {
        var (from, count) = Look.Rows[Clip];
        int f = Math.Min((int)Frame, count - 1);
        bool gait = Acting.Gait(Clip);
        if (Blend < 1) return _with >= 0 ? (_with + f, from + f, Mathf.SmoothStep(0, 1, Blend)) : (From, from + f, Mathf.SmoothStep(0, 1, Blend) * (gait ? Reach : 1));
        return gait && Reach < .98f ? (from + f, Look.Moves.Still[Clip], 1 - Reach) : (from + f, from + f + 1, Frame - f);
    }

    /// <summary>Where a hand holds things, in the figure's own space, in the pose it was last drawn in.</summary>
    internal Transform3D Palm(int side)
    {
        if (Live is { Drawn: true } live) return live.Palms[side];
        var palms = Look.Moves.Palms;
        var (a, b, t) = Rows();
        Transform3D from = palms[a * 2 + side], to = palms[b * 2 + side];
        return new(new Basis(from.Basis.GetRotationQuaternion().Slerp(to.Basis.GetRotationQuaternion(), t)), from.Origin.Lerp(to.Origin, t));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>
/// A climber's skeleton (#403, today's <c>ClimberRig</c>): twenty bones, each a place and a turn in
/// the climber's own frame (<c>x</c> to their right, <c>y</c> up, <c>z</c> behind them), posed from
/// a <see cref="Stance"/>. The hips carry the spine, the chest, the neck and the head, the chest
/// leaning and turning against the hips as a walking body does; each leg and arm reaches its ankle
/// or wrist with two bones, the knee bending forward and the elbow back, and the collarbones lift
/// as a hand goes up. A limb's two bones share one hinge, so neither spins however the limb is
/// turned. The figure's mesh is sculpted in the rest pose (<see cref="Rest"/>), and bent from there.
/// </summary>
public sealed class ClimberRig
{
    public const int Pelvis = 0;
    public const int Spine = 1;
    public const int Chest = 2;
    public const int Neck = 3;
    public const int Head = 4;
    public const int ClavicleL = 5;
    public const int ClavicleR = 6;
    public const int UpperArmL = 7;
    public const int UpperArmR = 8;
    public const int ForearmL = 9;
    public const int ForearmR = 10;
    public const int HandL = 11;
    public const int HandR = 12;
    public const int ThighL = 13;
    public const int ThighR = 14;
    public const int ShinL = 15;
    public const int ShinR = 16;
    public const int FootL = 17;
    public const int FootR = 18;
    public const int Pack = 19;
    public const int Count = 20;

    /// <summary>The bones' names, in their order.</summary>
    public static readonly string[] Names =
    [
        "pelvis", "spine", "chest", "neck", "head", "clavicleL", "clavicleR", "upperArmL", "upperArmR",
        "forearmL", "forearmR", "handL", "handR", "thighL", "thighR", "shinL", "shinR", "footL", "footR", "pack",
    ];

    /// <summary>The bones, in metres: thigh and shin, upper arm and forearm.</summary>
    public const double Thigh = 0.43;
    public const double Shin = 0.43;
    public const double UpperArm = 0.3;
    public const double Forearm = 0.26;

    /// <summary>Where the eyes are from the base of the neck: up, and forward.</summary>
    public const double EyesUp = 0.21;
    public const double EyesForward = 0.09;

    /// <summary>How far a head nods down and up, from level, and tips to a side, in radians.</summary>
    private const double NodDown = -1.25;
    private const double NodUp = 0.6;
    private const double NodTip = 0.5;

    /// <summary>How much of the way an elbow bends anyway is kept when a hold says which way it goes.</summary>
    private const double ElbowKept = 0.25;

    /// <summary>The pose the figure is sculpted in: standing, the legs straight and a little apart,
    /// the arms hanging out from the sides.</summary>
    public static readonly Stance RestStance = new(
        new V3(0, ClimberGait.Hips, 0),
        0,
        0,
        new Pair<V3>(new V3(-0.12, ClimberGait.Ankle, 0), new V3(0.12, ClimberGait.Ankle, 0)),
        new Pair<double>(0, 0),
        new Pair<Hold>(new V3(-0.44, 0.95, -0.03), new V3(0.44, 0.95, -0.03)),
        0,
        0);

    /// <summary>The trunk's bones, each from the one below: where it starts from that one's.</summary>
    private static readonly V3 SpineFrom = new(0, 0.12, 0);
    private static readonly V3 ChestFrom = new(0, 0.18, 0.01);
    private static readonly V3 NeckFrom = new(0, 0.19, 0.01);
    private static readonly V3 HeadFrom = new(0, 0.09, -0.01);
    private const double HipOut = ClimberGait.HipWidth;
    private const double HipDown = 0.04;

    private readonly V3[] _places = new V3[Count];
    private readonly Quat[] _turns = new Quat[Count];

    public ClimberRig()
    {
        Array.Fill(_turns, Quat.Identity);
    }

    /// <summary>Each bone's place, in the climber's frame.</summary>
    public ReadOnlySpan<V3> Places => _places;

    /// <summary>Each bone's turn, in the climber's frame.</summary>
    public ReadOnlySpan<Quat> Turns => _turns;

    /// <summary>A skeleton in its rest pose.</summary>
    public static ClimberRig Rest()
    {
        var rig = new ClimberRig();
        rig.Pose(RestStance);
        return rig;
    }

    /// <summary>The skeleton in a stance, doing what the bearing says besides.</summary>
    public void Pose(Stance stance, Bearing? bearing = null)
    {
        bearing ??= Bearing.Still;
        var (hips, lean, twist, phase, pace) = (stance.Hips, stance.Lean, stance.Twist, stance.Phase, stance.Pace);
        var breath = bearing.Breath;
        // The pelvis rolls a little over the foot it stands on.
        var sway = 0.04 * pace * Math.Sin(2 * Math.PI * phase);
        _places[Pelvis] = hips;
        _turns[Pelvis] = Quat.FromEuler(-lean * 0.3, twist, sway, EulerOrder.Yxz);
        Child(Spine, Pelvis, SpineFrom, -lean * 0.3, -twist * 0.6, -sway * 0.6 - stance.PackLean);
        Child(Chest, Spine, ChestFrom, -lean * 0.4 - 0.025 * breath, -twist * 0.9, -sway * 0.3);
        Child(Neck, Chest, NeckFrom, lean * 0.3 + 0.025 * breath, 0, sway * 0.3);
        Child(Head, Neck, HeadFrom, 0, 0, 0);
        // The head looks where it's told, or ahead at the trail, steadied against the chest's turn.
        var chestYaw = twist * (1 - 0.6 - 0.9);
        var look = bearing.Look;
        _turns[Head] = Quat.FromEuler(
            Math.Clamp(look?.Pitch ?? -0.15 * pace, NodDown, NodUp),
            chestYaw * 0.4 + Math.Clamp(look?.Yaw ?? 0, -1.1, 1.1),
            Math.Clamp(look?.Roll ?? 0, -NodTip, NodTip),
            EulerOrder.Yxz);

        foreach (var left in new[] { true, false })
        {
            var side = left ? 0 : 1;
            var out_ = left ? -1.0 : 1.0;
            var wrist = stance.Wrists[side];
            var clavicle = left ? ClavicleL : ClavicleR;
            var chest = _places[Chest];
            // The collarbone lifts the shoulder as the hand goes above the chest.
            var raise = Math.Clamp((wrist.At.Y - chest.Y - 0.05) * 0.55, 0, 0.32) + 0.015 * breath;
            Child(clavicle, Chest, new V3(out_ * 0.03, 0.14, 0), 0, 0, out_ * raise);
            var shoulder = From(clavicle, out_ * 0.16, -0.01, 0.02);
            // The elbow bends out and back, or the way the hold wants the forearm, as near as the
            // arm lets it, a little of the way it bends anyway kept so it never has to choose.
            var pole = new V3(out_ * 0.3, -0.45, 0.85).Rotated(_turns[Chest]);
            if (wrist.Elbow is { } elbow)
            {
                pole = pole.Normalized() * ElbowKept + elbow;
            }
            var upper = left ? UpperArmL : UpperArmR;
            var lower = left ? ForearmL : ForearmR;
            var hand = left ? HandL : HandR;
            var end = Limb(shoulder, wrist.At, UpperArm, Forearm, upper, lower, pole);
            // The hand turns from palm-in, hanging, to palm-down round what it grips.
            var grip = bearing.Grips[side];
            _places[hand] = end;
            _turns[hand] = _turns[lower] * Quat.FromAxisAngle(V3.Up, out_ * (0.15 + 1.1 * grip));

            var hip = From(Pelvis, out_ * HipOut, -HipDown, 0);
            // A knee bends forward with the pelvis, unless the stance says which way, as sitting
            // cross-legged has them out (#314).
            var knee = stance.Knees is { } knees
                ? knees[side]
                : new V3(out_ * 0.12, 0, -1).Rotated(_turns[Pelvis]);
            var thigh = left ? ThighL : ThighR;
            var shin = left ? ShinL : ShinR;
            var foot = left ? FootL : FootR;
            _places[foot] = Limb(hip, stance.Ankles[side], Thigh, Shin, thigh, shin, knee);
            _turns[foot] = Quat.FromEuler(-stance.Toes[side], stance.Splay is { } splay ? splay[side] : out_ * 0.06, 0, EulerOrder.Yxz);
        }
        Child(Pack, Chest, new V3(0, -bearing.Sag, 0), 0, 0, 0);
    }

    /// <summary>Where a shoulder is in the climber's own frame, the hips at <paramref name="hips"/>
    /// and the trunk leaning <paramref name="lean"/> forward, not turned, as <see cref="Pose"/> has
    /// it with the collarbone down: 0 the left, 1 the right.</summary>
    public static V3 Shoulder(V3 hips, double lean, int side)
    {
        var (x, y, z) = (hips.X + (side == 0 ? -1 : 1) * 0.19, hips.Y, hips.Z);
        // Up the spine, the chest and the collarbone, each turned forward as Pose turns it.
        foreach (var (angle, up, back) in new[] { (-0.3 * lean, SpineFrom.Y, SpineFrom.Z), (-0.6 * lean, ChestFrom.Y, ChestFrom.Z), (-lean, 0.13, 0.02) })
        {
            y += up * Math.Cos(angle) - back * Math.Sin(angle);
            z += up * Math.Sin(angle) + back * Math.Cos(angle);
        }
        return new V3(x, y, z);
    }

    /// <summary>Where the eyes are, in the climber's own frame, the head turned
    /// <paramref name="yaw"/> about the vertical and tipped <paramref name="pitch"/>: they swing
    /// forward over the chest as the head looks down.</summary>
    public V3 Eyes(double yaw, double pitch) =>
        new V3(0, EyesUp, -EyesForward).Rotated(Quat.FromEuler(pitch, yaw, 0, EulerOrder.Yxz)) + _places[Neck];

    /// <summary>A point given in a bone's own frame, in the climber's.</summary>
    public V3 From(int bone, double x, double y, double z) => new V3(x, y, z).Rotated(_turns[bone]) + _places[bone];

    /// <summary>A bone carried by another: <paramref name="offset"/> from it in its frame, turned
    /// further by the Euler, yaw first.</summary>
    private void Child(int bone, int parent, V3 offset, double pitch, double yaw, double roll)
    {
        var turn = _turns[parent];
        _places[bone] = offset.Rotated(turn) + _places[parent];
        _turns[bone] = turn * Quat.FromEuler(pitch, yaw, roll, EulerOrder.Yxz);
    }

    /// <summary>A limb of two bones from <paramref name="start"/> to where its end is wanted, the
    /// middle joint bending towards the pole: a reach too long for the bones stops short. Each
    /// bone's own <c>−y</c> runs down it, and both share the limb's hinge as their <c>x</c>. Where
    /// its end came to.</summary>
    private V3 Limb(V3 start, V3 target, double first, double second, int upper, int lower, V3 pole)
    {
        var way = target - start;
        var far = Math.Min(Math.Max(way.Length, 0.05), (first + second) * 0.995);
        way = way.Normalized();
        var end = start + way * far;
        var reach = (first * first - second * second + far * far) / (2 * far);
        var off = Math.Sqrt(Math.Max(first * first - reach * reach, 0));
        var side = pole - way * pole.Dot(way);
        if (side.LengthSquared < 1e-8)
        {
            side = new V3(0, 0, -1) + way * way.Z;
        }
        side = side.Normalized();
        var hinge = side.Cross(way).Normalized();
        var joint = start + way * reach + side * off;
        _places[upper] = start;
        _turns[upper] = Frame(start, joint, hinge);
        _places[lower] = joint;
        _turns[lower] = Frame(joint, end, hinge);
        return end;
    }

    /// <summary>A bone's turn from its two ends and its hinge: <c>−y</c> from top to bottom,
    /// <c>x</c> the hinge.</summary>
    private static Quat Frame(V3 top, V3 bottom, V3 hinge)
    {
        var y = (top - bottom).Normalized();
        var x = (hinge - y * hinge.Dot(y)).Normalized();
        var z = x.Cross(y);
        return Quat.FromRotation(Affine.Basis(x, y, z));
    }
}

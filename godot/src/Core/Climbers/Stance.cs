using System;

namespace Everest.Core.Climbers;

/// <summary>Two of a thing, the left's and the right's: 0 the left, 1 the right.</summary>
public readonly record struct Pair<T>(T Left, T Right)
{
    public T this[int side] => side == 0 ? Left : Right;

    /// <summary>This with one side's changed.</summary>
    public Pair<T> With(int side, T value) => side == 0 ? this with { Left = value } : this with { Right = value };
}

/// <summary>Where a hand holds something, in a climber's own frame; if it says, which way its
/// elbow goes to hold it there, a way out from the wrist up the forearm, as a tool held at a slant
/// has it; and how much the hand is on it, 0 to 1, a hand reaching for it or letting it go between
/// there and where it would be with nothing to hold.</summary>
public readonly record struct Hold(V3 At, V3? Elbow = null, double? Share = null)
{
    public static implicit operator Hold(V3 at) => new(at);
}

/// <summary>
/// A climber's body at a moment (#403, today's <c>Stance</c>): where the hips are, how far the
/// trunk leans forward and turns, where each ankle and each wrist is, left then right, and how far
/// each boot tips toe-down; which way each knee bends, as a way out from the hips, forward unless
/// it says; how far through a stride they are, 0 to 1, and how much of a walk it is, 0 standing to
/// 1 in full stride; and, if it says, which way each boot points, a yaw from straight ahead (to the
/// left positive), as a boot in its print points, rather than today's slight toe-in. All in the
/// climber's own frame, in metres from the ground under them: <c>x</c> to their right, <c>y</c>
/// up, <c>z</c> behind them.
/// </summary>
public sealed record Stance(
    V3 Hips,
    double Lean,
    double Twist,
    Pair<V3> Ankles,
    Pair<double> Toes,
    Pair<Hold> Wrists,
    double Phase,
    double Pace,
    Pair<V3>? Knees = null,
    Pair<double>? Splay = null)
{
    /// <summary>Additional torso lean on grounded terrain in radians, positive to the right.</summary>
    public double PackLean { get; init; }
}

/// <summary>Where a head looks: about the vertical from the way the chest faces, up from level,
/// and how far it tips to its left, as a head flopping in a fall does.</summary>
public readonly record struct Gaze(double Yaw, double Pitch, double Roll = 0);

/// <summary>What a body does beyond its stance: how far through a breath it is, −1 out to 1 in;
/// where its head looks, or ahead at the trail; how far the pack has sagged behind the body's last
/// bob; and how hard each hand holds something, 0 hanging free to 1 gripping the rope.</summary>
public sealed record Bearing(double Breath, Gaze? Look, double Sag, Pair<double> Grips)
{
    /// <summary>A body doing nothing beyond its stance.</summary>
    public static readonly Bearing Still = new(0, null, 0, new Pair<double>(0, 0));
}

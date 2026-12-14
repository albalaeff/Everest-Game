using Everest.Core.Climbers;

namespace Everest.Core.Ropework;

/// <summary>What a climber's rope work is drawn on: their figure, posed (today's <c>RopeBody</c>).
/// <see cref="FigureBody"/> is the climbers' own; a test makes its own.</summary>
public interface IRopeBody
{
    /// <summary>The figure's own frame in the world: where it stands and how it's turned.</summary>
    Affine Root { get; }

    /// <summary>Where a hand grips, in the world: 0 the left, 1 the right.</summary>
    V3 Hand(int side);

    /// <summary>Where a rung or the rope goes through a closed hand, in the figure's own frame.</summary>
    V3 Fist(int side);

    /// <summary>Where the harness's belay loop is in the world: the cowstails start there.</summary>
    V3 BelayLoop();

    /// <summary>Where a gear loop of the harness is in the world, at the side of the hips: a device
    /// not in use hangs from it.</summary>
    V3 GearLoop(int side);

    /// <summary>Where a forearm is, in the figure's own frame: its elbow and its wrist.</summary>
    (V3 Elbow, V3 Wrist) Forearm(int side);
}

/// <summary>A figure as the rope work sees it (today's <c>ClimberFigure</c>'s harness and hands), as
/// last placed and posed.</summary>
public sealed class FigureBody(FigurePose pose) : IRopeBody
{
    public FigurePose Pose { get; } = pose;

    public Affine Root => Pose.Root;

    public V3 Hand(int side) => Pose.Hand(side);

    public V3 Fist(int side) => Pose.Fist(side);

    public V3 BelayLoop() => Pose.OnBone(ClimberRig.Pelvis, 0, -0.085, -0.17);

    public V3 GearLoop(int side) => Pose.OnBone(ClimberRig.Pelvis, (side * 2 - 1) * 0.165, -0.095, -0.05);

    public (V3 Elbow, V3 Wrist) Forearm(int side) => side == 0
        ? (Pose.Rig.Places[ClimberRig.ForearmL], Pose.Rig.Places[ClimberRig.HandL])
        : (Pose.Rig.Places[ClimberRig.ForearmR], Pose.Rig.Places[ClimberRig.HandR]);
}

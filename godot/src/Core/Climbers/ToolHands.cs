using System;

namespace Everest.Core.Climbers;

/// <summary>A tool's shaft where a hand closes on it, in the tool's own frame (the shaft up
/// <c>y</c>, the pick out along <c>x</c>), in metres: where its middle is along <c>x</c>, how wide
/// it is that way, in the pick's plane, and how thick it is across that.</summary>
public sealed record Shaft(double Middle, double Width, double Depth);

/// <summary>How the right hand closes on a shaft (<see cref="ToolHands.Hold"/> has the words for
/// each), in metres, in the frame <see cref="HandGrip"/> takes.</summary>
public sealed record ShaftHold(double Ahead, double Above, double Slant, ShaftHold.ToElbow Elbow, ShaftHold.ThumbPad Thumb)
{
    public sealed record ToElbow(double Back, double Down, double Out);

    public sealed record ThumbPad(double Across, double Below, double Out);
}

/// <summary>A hand closed round a tool's shaft, in the tool's own frame: the glove's skin and the
/// suit's cuff on its wrist; where the wrist's joint is, and the way from it up the forearm towards
/// the elbow, a length of 1.</summary>
public sealed record ToolGlove(Geometry Glove, Geometry Cuff, V3 Wrist, V3 Forearm);

/// <summary>
/// A climber's hands on a shaft (today's <c>ToolHands</c>): the scanned hand in its liner glove
/// (<see cref="HandScan"/>), the shaft in its palm, its fingers closed round the shaft's edge on the
/// pick's side, each bone stopping where it touches (<see cref="HandGrip"/>); the knuckles running
/// down the shaft at a slant, as a hand hangs from a tool; the thumb round the back of it; the
/// wrist bent towards where the forearm goes, down the shaft and back from the pick. Worked out
/// once, in the tool's own frame: the right hand's, and the left's, the right's mirrored across the
/// pick's plane. The player's own hands closed round a rung or the rope are made this way too
/// (<see cref="OwnHands"/>).
/// </summary>
public sealed class ToolHands
{
    /// <summary>
    /// How the right hand closes on a shaft, in metres in the frame <see cref="HandGrip"/> takes,
    /// <c>x</c> across the shaft from the pick's side, <c>y</c> up it, <c>z</c> out of its side the
    /// fingers close round to: the index finger's knuckle, <c>Ahead</c> of the shaft's back edge, so
    /// the palm lies across the shaft and the ball of the thumb behind it, and <c>Above</c> the
    /// grip; the way the knuckles run down from it, slanting across the palm as they do round a
    /// tool hung from; the way the forearm goes from the wrist, back from the pick, down the shaft
    /// and out from the body; where the thumb's pad rests, round the back of the shaft.
    /// </summary>
    public static readonly ShaftHold Hold = new(0.026, 0.034, 0.2, new(0.62, 0.78, 0.12), new(0.45, 0.018, 0.004));

    /// <summary>How long a piece of the shaft the hand closes on: longer than the hand is wide, so
    /// its ends don't come into it.</summary>
    private const double Length = 0.26;

    /// <summary>How much of the suit's sleeve goes up the forearm from the cuff, into the figure's own.</summary>
    private const double Sleeve = 0.07;

    /// <summary>The right hand from <paramref name="scan"/> closed round <paramref name="shaft"/>
    /// with its middle <paramref name="grip"/> metres up it, as <paramref name="holding"/> says, and
    /// the left mirrored from it.</summary>
    public ToolHands(HandScan scan, double grip, Shaft shaft, ShaftHold? holding = null)
    {
        var rig = new HandRig(scan.Geometry, scan.Bones);
        var hold = new HandGrip(rig, GripOf(shaft, holding ?? Hold));
        var glove = scan.Geometry.Clone();
        rig.Skin(glove);
        // From the grip's frame into the tool's: turned half round its shaft, so the pick's side is
        // the tool's +x, and up to the grip.
        var toTool = (Affine.RotationY(Math.PI) with { Origin = new V3(shaft.Middle, grip, 0) }) * hold.Place;
        glove.Apply(toTool);
        var arm = rig.Matrices[rig.Bone("arm")];
        var cuff = GloveHand.Sleeve(rig, Sleeve).Apply(toTool * arm);
        var wrist = toTool.Point(V3.Zero);
        var forearm = toTool.TurnedWay(arm.TurnedWay(-rig.Along));
        var right = new ToolGlove(glove, cuff, wrist, forearm);
        var left = new ToolGlove(
            GloveHand.Mirrored(glove, 2),
            GloveHand.Mirrored(cuff, 2),
            wrist with { Z = -wrist.Z },
            forearm with { Z = -forearm.Z });
        Gloves = [left, right];
        Triangles = glove.Triangles + cuff.Triangles;
    }

    /// <summary>The left hand and the right, each on the tool.</summary>
    public ToolGlove[] Gloves { get; }

    /// <summary>How many triangles a hand is drawn with, its cuff with it.</summary>
    public int Triangles { get; }

    /// <summary>A shaft as the hand closes round it, in <see cref="HandGrip"/>'s terms, its middle
    /// at the grip: a long box, its edges rounded nearly as far as it's thin.</summary>
    public static CaseShape Shape(Shaft shaft) =>
        new(shaft.Width, Length, shaft.Depth, Math.Min(shaft.Width, shaft.Depth) * 0.48);

    /// <summary>How the right hand holds a shaft, in <see cref="HandGrip"/>'s terms.</summary>
    public static Grip GripOf(Shaft shaft, ShaftHold holding)
    {
        var shape = Shape(shaft);
        var (width, depth) = (shaft.Width, shaft.Depth);
        return new Grip(
            shape.Width,
            shape.Height,
            shape.Depth,
            shape.Round,
            new V3(width / 2 - holding.Ahead, holding.Above, 0),
            new V3(-holding.Slant, -1, 0).Normalized(),
            new V3(holding.Elbow.Back, -holding.Elbow.Down, -holding.Elbow.Out).Normalized(),
            new V3(width / 2 * holding.Thumb.Across, holding.Above - holding.Thumb.Below, depth / 2 + holding.Thumb.Out));
    }
}

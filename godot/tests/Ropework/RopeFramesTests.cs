using Everest.Core.Climbers;
using Everest.Core.Ropework;
using Everest.Physics;
using Xunit;

namespace Everest.Tests.Ropework;

/// <summary>The rope work folded into the climbers' figures (#455): the devices drawn between the
/// climb's steps, the hands' holds in the stance, and which way along the route a body faces.</summary>
public class RopeFramesTests
{
    [Fact]
    public void TheDevicesAreDrawnBetweenTheLastTwoSteps()
    {
        var steps = new DeviceSteps();
        var first = steps.At(1, 0.5, new Pair<Point?>(new Point(1, 1), null));
        // Nothing to come from yet: where the core has them.
        Assert.Equal(new Point(1, 1), first.Left);
        Assert.Null(first.Right);
        var next = steps.At(2, 0.25, new Pair<Point?>(new Point(2, 3), new Point(5, 5)));
        Assert.Equal(new Point(1.25, 1.5), next.Left);
        // The jumar just clipped on: straight where it is.
        Assert.Equal(new Point(5, 5), next.Right);
        // The same step, further through it.
        Assert.Equal(new Point(1.75, 2.5), steps.At(2, 0.75, new Pair<Point?>(new Point(9, 9), null)).Left);
        // Steps skipped: straight to the last.
        Assert.Equal(new Point(7, 7), steps.At(5, 0.1, new Pair<Point?>(new Point(7, 7), null)).Left);
    }

    [Fact]
    public void AHandGoesAsFarAsItsShareOfTheWay()
    {
        var stance = ClimberRig.RestStance;
        var hold = new Hold(new V3(0.3, 1.2, -0.4), new V3(1, 0, 0), 0.5);
        var held = RopeFrames.Held(stance, new RopeHands(new Pair<Hold?>(hold, null), new Pair<double>(1, 0), 0), ground: true);
        var free = stance.Wrists.Left.At;
        Assert.Equal(free.Lerp(hold.At, 0.5), held.Wrists.Left.At);
        Assert.Equal(new V3(1, 0, 0), held.Wrists.Left.Elbow);
        Assert.Equal(stance.Wrists.Right, held.Wrists.Right);
        Assert.Equal(stance.Hips, held.Hips);
        // Nothing held, not stooping: the stance as it was.
        Assert.Same(stance, RopeFrames.Held(stance, new RopeHands(default, default, 0), ground: true));
    }

    [Fact]
    public void TheBodyStoopsForTheRopeOnlyOnTheGround()
    {
        var stance = ClimberRig.RestStance;
        var hands = new RopeHands(new Pair<Hold?>(new Hold(new V3(0, 0.5, -0.5)), null), new Pair<double>(1, 0), 1);
        Assert.True(RopeFrames.Held(stance, hands, ground: true).Hips.Y < stance.Hips.Y);
        Assert.Equal(stance.Hips, RopeFrames.Held(stance, hands, ground: false).Hips);
    }

    [Fact]
    public void ABodyFacesTheWayItHasTurnedWellRound()
    {
        Assert.Equal(1, RopeFrames.Way(-1, 0.2, 0));
        Assert.Equal(-1, RopeFrames.Way(1, Math.PI - 0.2, 0));
        // Across the route, it keeps the way it faced.
        Assert.Equal(-1, RopeFrames.Way(-1, Math.PI / 2, 0));
        Assert.Equal(1, RopeFrames.Way(1, -Math.PI / 2, 0));
    }

    [Fact]
    public void AFiguresHeadingIsTheWayItWasPlaced()
    {
        var pose = new FigurePose();
        pose.Place(1, 2, 3, 0.7);
        Assert.Equal(0.7, RopeFrames.Heading(pose.Root), 12);
    }
}

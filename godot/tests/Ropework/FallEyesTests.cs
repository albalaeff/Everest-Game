using Everest.Core.Climb;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Tests.Ropes;
using Xunit;

namespace Everest.Tests.Ropework;

/// <summary>The player's look while their body is down (#375, today's <c>headLook</c> tests, #455):
/// kept where the neck lets the head turn, and carried round with a body that tumbles.</summary>
public class FallEyesTests
{
    [Fact]
    public void ALookTheNeckLetsThemHaveIsKept()
    {
        // Lying on its back, the body looks up at the sky and along the snow as it likes.
        var figure = Posed(Turned(0, Math.PI / 2));
        foreach (var (yaw, pitch) in new[] { (0.0, 1.2), (Math.PI / 2, 0.3), (Math.PI, 0.4) })
        {
            Assert.Equal((yaw, pitch), FallEyes.Kept(figure, yaw, pitch));
        }
    }

    [Fact]
    public void ALevelLookIsCarriedUpAndOverWithABodyThatFallsOverBackwards()
    {
        // Falling over backwards, a level look ahead is carried up and over with the head until,
        // upside down, it looks up along the body; and it stays there, the body hanging so.
        var look = (Yaw: 0.0, Pitch: 0.0);
        FigurePose figure = Posed(Turned(0, 0));
        for (var over = 0.0; over <= Math.PI + 1e-9; over += 0.05)
        {
            figure = Posed(Turned(0, over));
            look = FallEyes.Kept(figure, look.Yaw, look.Pitch);
        }
        Assert.True(look.Pitch > 1.3, $"looks up {look.Pitch}");
        var hanging = FallEyes.Kept(figure, look.Yaw, look.Pitch);
        Assert.Equal(look.Yaw, hanging.Yaw, 9);
        Assert.Equal(look.Pitch, hanging.Pitch, 9);
        Assert.Equal(FirstPersonLook.Down, FallEyes.HeadLook(figure, look.Yaw, look.Pitch).Tip, 9);
    }

    [Fact]
    public void ALookTurnedPastTheNeckComesBackTheShortWayKeepingItsWholeTurns()
    {
        var look = FallEyes.Kept(Posed(Turned(0, 0)), 4 * Math.PI + 2.5, 0);
        Assert.Equal(4 * Math.PI + FirstPersonLook.Around, look.Yaw, 9);
        Assert.Equal(0, look.Pitch, 9);
    }

    [Fact]
    public void ClimbingBackOverTheRailKeepsTheEyesClearOnceTheHeadIsAboveIt()
    {
        var physics = IcefallPhysics.Physics();
        var slope = new RouteSlope(physics);
        var trail = new Trail(physics.Terrain.Points[^1].X);
        var kit = new RouteKit(slope, trail, new FixedLines(slope, trail, new RopeWorld()));
        var ladder = kit.Ladders.Single(item => item.Id == "first-crevasse");
        var climbing = physics.Climber(physics.Climbers[0]) with
        {
            Falling = true, Hanging = true, Moving = true, First = ladder.Id, Second = ladder.Id,
        };
        // Seed 578324007, step 1164. The view looks up across the rail from just outside it.
        var eyes = ladder.Laid.Point(new V3(-0.21714, 0.016917, 0.875694));
        var head = ladder.Laid.Point(new V3(-0.448638, 0.140518, 1.163784));
        const double pitch = 0.758;
        var clear = FallEyes.OverRail(eyes, head, pitch, climbing, kit);
        Assert.Equal(eyes.X, clear.X);
        Assert.Equal(eyes.Z, clear.Z);
        Assert.Equal(ladder.Start.Y + RouteKit.Rail, clear.Y, 9);
        Assert.Equal(clear, FallEyes.OverRail(clear, head, pitch, climbing, kit));

        Assert.Equal(eyes, FallEyes.OverRail(eyes, head, pitch, climbing with { Moving = false }, kit));
        Assert.Equal(eyes, FallEyes.OverRail(eyes, head, pitch, climbing with { Hanging = false }, kit));
        Assert.Equal(eyes, FallEyes.OverRail(eyes, head, pitch, climbing with { First = null }, kit));
        Assert.Equal(eyes, FallEyes.OverRail(eyes, head, -pitch, climbing, kit));
        Assert.Equal(eyes, FallEyes.OverRail(eyes, head - V3.Up, pitch, climbing, kit));
        Assert.Equal(eyes, FallEyes.OverRail(eyes, head, pitch, climbing with { Hauled = true }, kit));
        var below = eyes - V3.Up * 0.03;
        Assert.Equal(below, FallEyes.OverRail(below, head, pitch, climbing, kit));
        var between = ladder.Laid.Point(new V3(0, 0.017, 0.876));
        Assert.Equal(between, FallEyes.OverRail(between, head, pitch, climbing, kit));
        var longSpan = kit.Ladders.Single(item => item.Id == "big-crevasse");
        var other = longSpan.Laid.Point(new V3(-0.21714, 0.016917, 0.875694));
        Assert.Equal(other, FallEyes.OverRail(other, other + V3.Up, pitch, climbing with { First = longSpan.Id }, kit));
        ladder.Condition = LadderCondition.Broken;
        Assert.Equal(eyes, FallEyes.OverRail(eyes, head, pitch, climbing, kit));
    }

    /// <summary>A turn about the vertical, then up, then over to the right, as a camera's.</summary>
    private static Quat Turned(double yaw, double pitch) => Quat.FromEuler(pitch, yaw, 0, EulerOrder.Yxz);

    /// <summary>The figure at rest, its root so turned.</summary>
    private static FigurePose Posed(Quat turn)
    {
        var figure = new FigurePose();
        figure.PlaceTurned(V3.Zero, turn);
        figure.Pose(ClimberRig.RestStance);
        return figure;
    }
}

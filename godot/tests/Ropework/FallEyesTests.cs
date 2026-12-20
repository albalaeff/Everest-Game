using Everest.Core.Climb;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Simulation;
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

    [Theory]
    [InlineData(0.72936, 0.33127, -0.07051, 1.62582, -0.35371, 0.45866, 0.23774, -0.23217, 0.82414, -3.62185, 0.51973)]
    [InlineData(0.60251, 0.21978, -0.07843, 1.62764, -0.18045, 0.31698, 0.20587, -0.24410, 0.89306, -3.75941, 0.58074)]
    public void OnlyClimbingBackUnderTheLadderClearsTheCrossedCuff(double lean, double twist,
        double x, double y, double z, double qx, double qy, double qz, double qw, double yaw, double pitch)
    {
        // Seed 578324007, steps 1078 and 1079. Replay the trunk, left hold, root rotation and look.
        var pose = new FigurePose();
        pose.PlaceTurned(V3.Zero, new Quat(qx, qy, qz, qw).Normalized());
        var left = new Hold(new V3(x, y, z), new V3(-0.8, 0.2, 0.55));
        pose.Pose(ClimberRig.RestStance with
        {
            Lean = lean, Twist = twist, Pace = 0.3, Wrists = ClimberRig.RestStance.Wrists.With(0, left),
        });
        var physics = IcefallPhysics.Physics();
        var slope = new RouteSlope(physics);
        var trail = new Trail(physics.Terrain.Points[^1].X);
        var kit = new RouteKit(slope, trail, new FixedLines(slope, trail, new RopeWorld()));
        var climbing = physics.Climber(physics.Climbers[0]) with
        {
            Falling = true, Hanging = true, Moving = true, Walking = Direction.Up,
            First = "first-crevasse", Second = "first-crevasse",
        };
        var ground = new FlatGround(-2);
        V3 Eyes(ClimberView view) => FallEyes.Of(pose, yaw, pitch, ground, view, kit);
        var stock = FallEyes.Of(pose, yaw, pitch, ground, climbing, null);
        var cuff = pose.OnBone(ClimberRig.HandL, 0, 0.05, 0);
        // Clearance to the actual near rectangle at 70 degrees vertical, 16:9.
        double Gap(V3 eyes)
        {
            const double near = 0.03;
            var half = near * Math.Tan(35 * Math.PI / 180);
            var extent = new V3(half * 16 / 9, half, 0);
            var point = (cuff - eyes).Rotated(Quat.FromEuler(pitch, yaw, 0, EulerOrder.Yxz).Inverse());
            var fromCentre = point + new V3(0, 0, near);
            return fromCentre.DistanceTo(fromCentre.Min(extent).Max(-extent));
        }
        var clear = Eyes(climbing);
        Assert.True(Gap(stock) < 0.06);
        Assert.True(Gap(clear) > 0.06);
        Assert.InRange(clear.DistanceTo(stock), 0, ClimberRig.EyesForward + 1e-9);
        Assert.Equal(stock, Eyes(climbing with { Moving = false }));
        Assert.Equal(stock, Eyes(climbing with { Walking = Direction.Stop }));
        Assert.Equal(stock, Eyes(climbing with { Hanging = false }));
        Assert.Equal(stock, Eyes(climbing with { Hauled = true }));
        Assert.Equal(stock, Eyes(climbing with { Second = null }));
        Assert.Equal(stock, Eyes(climbing with { First = "big-crevasse", Second = "big-crevasse" }));
        var ice = new FlatGround(stock.Y - FallEyes.OffTheGround - 0.01);
        var limited = FallEyes.Of(pose, yaw, pitch, ice, climbing, kit);
        Assert.Equal(0.01, limited.DistanceTo(stock), 8);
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

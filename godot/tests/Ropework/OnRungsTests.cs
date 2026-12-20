using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Ropework;
using Xunit;

namespace Everest.Tests.Ropework;

/// <summary>Hands and boots on a ladder's real rungs (#455, today's <c>onRungs</c> and
/// <c>gripRungs</c>): a figure facing a ladder up a wall, its rungs 28 cm apart, posed as it climbs.</summary>
public class OnRungsTests
{
    private const double Lowest = 0.14;
    private const double Highest = 0.14 + 20 * LadderHolds.Spacing;
    private static readonly LadderHolds OnTheWall = new(Lowest, Highest);

    /// <summary>The ladder 30 cm ahead of the figure's feet (it faces −z), straight up.</summary>
    private static V3 Rung(double up) => new(0, up, -0.3);

    // Seed 1, facing slightly across the block ladder. The bar is level in the world,
    // not parallel to the shoulders. Its height here is relative to the player's feet.
    private static (FigureFrame Frame, Pair<V3?> Hands) Block(double height, int? rope = null)
    {
        var pose = new FigurePose();
        pose.Place(0.055815, 0, 0.253934, 0.21643);
        var middle = new V3(0, height, 0.055);
        var half = new V3(0.18, 0, 0);
        var bar = new KitBar(middle + half, middle - half, RouteKit.Rung);
        var target = pose.Root.Inverse().Point(middle);
        var hands = new Pair<V3?>(target - half, target + half);
        if (rope is { } held)
        {
            hands = hands.With(held, null);
        }
        var stance = ClimberRig.RestStance with { Hips = new V3(0, 0.93, 0.06), Lean = 0.16, Pace = 1 };
        var frame = new FigureFrame(FigureOf.Own, "player", 1.0 / 30, GaitMode.Upright, pose, stance, new(1, 1));
        pose.Pose(stance, frame.Seconds, grips: frame.Grips);
        var neck = pose.Rig.Places[ClimberRig.Neck];
        OnRungs.Dismount(frame, bar, ref hands);
        Assert.Equal(neck, pose.Rig.Places[ClimberRig.Neck]);
        Assert.Equal(stance.Ankles, frame.Stance.Ankles);
        return (frame, hands);
    }

    [Theory]
    [InlineData(0.810)]
    [InlineData(0.777)]
    public void BothFreeFistsCloseOnTheFiniteLastBar(double height)
    {
        var (frame, hands) = Block(height);
        for (var side = 0; side < 2; side++)
        {
            var centre = frame.Pose.Root.Point(frame.Pose.Fist(side));
            Assert.NotNull(hands[side]);
            Assert.Equal(1, frame.Grips[side]);
            Assert.InRange(centre.X * (side == 0 ? -1 : 1), 0.06, 0.12);
            Assert.InRange(Math.Abs(centre.Y - height), 0, 0.002);
            Assert.InRange(Math.Abs(centre.Z - 0.055), 0, 0.002);
        }
    }

    [Fact]
    public void TheBarFallsOutOfReachOnceAndTheHandsStayOpen()
    {
        var (previous, _) = Block(0.777);
        for (var height = 0.761; height > 0.05; height -= 0.016)
        {
            var (frame, hands) = Block(height);
            for (var side = 0; side < 2; side++)
            {
                Assert.Null(hands[side]);
                Assert.True(frame.Grips[side] < OwnHands.ClosedFrom);
                Assert.True(frame.Grips[side] <= previous.Grips[side]);
                var wrist = frame.Pose.HandFrame(side).Origin;
                Assert.True(wrist.DistanceTo(previous.Pose.HandFrame(side).Origin) < 0.08);
            }
            previous = frame;
        }
        Assert.Equal(default, previous.Grips);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AHandOnTheRopeKeepsItsWristAndGrip(int side)
    {
        foreach (var height in new[] { 0.81, 0.74, 0.067 })
        {
            var (frame, hands) = Block(height, side);
            Assert.Null(hands[side]);
            Assert.Equal(ClimberRig.RestStance.Wrists[side], frame.Stance.Wrists[side]);
            Assert.Equal(1, frame.Grips[side]);
        }
    }

    [Fact]
    public void EachFistClosesRoundTheRungItHolds()
    {
        var pose = new FigurePose();
        pose.Place(0, 0, 0, 0);
        var worst = 0.0;
        for (var up = 0.4; up < 2.4; up += 0.05)
        {
            pose.Place(0, up, 0, 0);
            var holds = OnRungs.Of(OnTheWall.At(up), Rung, pose.Root);
            var hands = new Pair<V3?>(holds.Hands.Left, holds.Hands.Right);
            var stance = OnRungs.On(ClimberRig.RestStance, holds, hands);
            var grips = new Pair<double>(1, 1);
            pose.Pose(stance, 0, grips: grips);
            OnRungs.Grip(pose, stance, hands, grips);
            for (var side = 0; side < 2; side++)
            {
                if (holds.Limbs[side].Moving == 0)
                {
                    worst = Math.Max(worst, pose.Fist(side).DistanceTo(holds.Hands[side]));
                }
            }
        }
        Assert.True(worst < 0.02, $"a fist {worst:F3} m off its rung");
    }

    [Fact]
    public void EachBootStandsOnItsRungOrOnTheGroundUnderTheLowest()
    {
        for (var up = 0.0; up < 2.4; up += 0.05)
        {
            var limbs = OnTheWall.At(up);
            var holds = OnRungs.Of(limbs, Rung, Affine.Compose(new V3(0, up, 0), Quat.Identity, V3.One));
            for (var side = 0; side < 2; side++)
            {
                var (on, moving) = limbs[2 + side];
                if (moving > 0)
                {
                    Assert.True(holds.Toes[side] > 0, "a boot moving between rungs tips its toe");
                    continue;
                }
                Assert.Equal(0, holds.Toes[side]);
                var ankle = holds.Ankles[side].Y + up;
                Assert.Equal(on == 0 ? ClimberGait.Ankle : on + 0.014 + ClimberGait.Ankle, ankle, 9);
                Assert.Equal(-0.3 + 0.07, holds.Ankles[side].Z, 9);
            }
        }
    }

    /// <summary>Up a ladder flat against a wall, its rungs as near as 21 cm ahead of the feet as the
    /// figure is drawn there, a bent knee goes out to the side, not through the rungs into the wall:
    /// nor does a falling body start with its legs through the ladder.</summary>
    [Theory]
    [InlineData(0.3)]
    [InlineData(0.21)]
    public void AKneeGoesOutToTheSideNotThroughTheLadder(double ahead)
    {
        var pose = new FigurePose();
        var worst = double.NegativeInfinity;
        for (var up = 0.0; up < 2.4; up += 0.02)
        {
            pose.Place(0, up, 0, 0);
            var holds = OnRungs.Of(OnTheWall.At(up), along => new V3(0, along, -ahead), pose.Root);
            var stance = OnRungs.On(ClimberRig.RestStance, holds, new Pair<V3?>(holds.Hands.Left, holds.Hands.Right));
            pose.Pose(stance, 0, grips: new Pair<double>(1, 1));
            foreach (var shin in (ReadOnlySpan<int>)[ClimberRig.ShinL, ClimberRig.ShinR])
            {
                // The knee's front, its capsule's 6 cm round it, past the rungs' plane.
                worst = Math.Max(worst, -pose.OnBone(shin, 0, 0, 0).Z + 0.06 - ahead);
            }
        }
        Assert.True(worst <= 0, $"a knee {worst:F3} m through the ladder");
    }

    [Fact]
    public void AHandTheRopeWorkHasIsLeftWhereItWas()
    {
        var holds = OnRungs.Of(OnTheWall.At(1), Rung, Affine.Compose(new V3(0, 1, 0), Quat.Identity, V3.One));
        var rest = ClimberRig.RestStance;
        var stance = OnRungs.On(rest, holds, new Pair<V3?>(holds.Hands.Left, null));
        Assert.Equal(rest.Wrists.Right, stance.Wrists.Right);
        Assert.Equal(OnRungs.Wrist(holds.Hands.Left), stance.Wrists.Left.At);
        Assert.Equal(holds.Ankles, stance.Ankles);
    }
}

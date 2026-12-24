using Everest.Core;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class OnRouteTests
{
    private static readonly Lazy<Route> Icefall = new(() => Route.Parse(File.ReadAllText(Path.Combine(Today.Project, "level", "route.json"))));

    private static (Walking Walking, OnRoute Body) Body()
    {
        var walking = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        return (walking, new OnRoute(Icefall.Value, walking));
    }

    [Fact]
    public void OnTheGroundItWalksOnItsPrints()
    {
        var (walking, body) = Body();
        var (root, stance) = body.Next(20, 0.8, 0.1, 0, 1.0 / 60);
        Assert.Equal(GaitMode.Ground, body.Mode);
        Assert.Equal(walking.At(20, 0.8, 0.1), stance);
        Assert.True(root.Origin.DistanceTo(walking.Root(20, 0.1).Origin) < 1e-12);
    }

    [Theory]
    [InlineData(316.0)]
    [InlineData(382.0)]
    public void BigCrevasseBanksBraceWithoutMovingThePrints(double along)
    {
        var distance = Icefall.Value.DistanceAt(along);
        var (walking, body) = Body();
        var plain = walking.At(distance, 0.8, 0.1);
        var (root, braced) = body.Next(distance, 0.8, 0.1, 0, 1.0 / 60);
        Assert.Equal(GaitMode.Ground, body.Mode);
        Assert.Equal(walking.Root(distance, 0.1).Origin, root.Origin);
        Assert.Equal(plain.Ankles, braced.Ankles);
        Assert.Equal(plain.Toes, braced.Toes);
        Assert.Equal(plain.Splay, braced.Splay);
        Assert.Equal(plain.Phase, braced.Phase);
        Assert.Equal(plain.Pace, braced.Pace);
        Assert.InRange(plain.Hips.Y - braced.Hips.Y, 0.01, 0.06);
        Assert.InRange(braced.Lean - plain.Lean, 0.03, 0.13);
        Assert.True(Math.Abs(braced.Twist) < Math.Abs(plain.Twist));
        Assert.True(braced.Wrists.Left.At.X < plain.Wrists.Left.At.X);
        Assert.True(braced.Wrists.Right.At.X > plain.Wrists.Right.At.X);
        AssertBootsReach(braced);
    }

    private static void AssertBootsReach(Stance stance)
    {
        var rig = new ClimberRig();
        rig.Pose(stance);
        Assert.True(rig.Places[ClimberRig.FootL].DistanceTo(stance.Ankles.Left) < 0.002);
        Assert.True(rig.Places[ClimberRig.FootR].DistanceTo(stance.Ankles.Right) < 0.002);
    }

    [Fact]
    public void BigCrevasseBridgeBracesWithoutMovingTheLadderContacts()
    {
        var route = Icefall.Value;
        var distance = route.DistanceAt(350);
        var (_, body) = Body();
        var (_, braced) = body.Next(distance, 0, 0, 0, 1.0 / 60);
        var gait = new ClimberGait();
        var plain = gait.Next(new GaitFrame(0, 1.0 / 60, GaitMode.Across, _ => 0, Standing: 1));
        Assert.Equal(GaitMode.Across, body.Mode);
        Assert.Equal(plain.Ankles, braced.Ankles);
        Assert.Equal(plain.Toes, braced.Toes);
        Assert.Equal(plain.Wrists, braced.Wrists);
        Assert.InRange(plain.Hips.Y - braced.Hips.Y, 0.01, 0.06);
        Assert.InRange(braced.Lean - plain.Lean, 0.03, 0.13);
        // Mid-step over the left boot, then over the right one.
        foreach (var step in new[] { 0.28, 0.56 })
        {
            var next = distance + step;
            (_, braced) = body.Next(next, 1, 0, 0, 0.4);
            plain = gait.Next(new GaitFrame(next - distance, 0.4, GaitMode.Across, _ => 0, Standing: 1));
            Assert.Equal(plain.Ankles, braced.Ankles);
            Assert.Equal(plain.Toes, braced.Toes);
            Assert.Equal(plain.Wrists, braced.Wrists);
            Assert.Equal(Math.Sign(plain.Ankles.Left.Y - plain.Ankles.Right.Y), Math.Sign(braced.Hips.X));
            AssertBootsReach(braced);
            distance = next;
        }
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    public void ThePlayersHarnessKeepsItsHeightThroughTheJumarHandover(int hz)
    {
        var route = Icefall.Value;
        var gait = Footfalls.Gait.Player;
        var player = new OnRoute(route, new Walking(route, gait));
        var control = OrdinaryCrossing(gait);
        var body = new Everest.Core.Ropework.FigureBody(new FigurePose());
        var ordinary = new Everest.Core.Ropework.FigureBody(new FigurePose());
        var seconds = 1.0 / hz;
        // The hand starts to release on the last rungs and takes the jumar again on snow.
        // Compare the actual pelvis attachment used by ClimberRopes, one pose before each reach.
        var rung = false;
        var bank = false;
        for (var distance = route.DistanceAt(350); distance <= route.DistanceAt(380.4); distance += 1.4 * seconds)
        {
            var (root, stance) = player.Next(distance, 1, 0, 0, seconds);
            var (plainRoot, plain) = control.Next(distance, 1, 0, 0, seconds);
            body.Pose.PlaceTurned(root.Origin, Quat.FromRotation(root));
            ordinary.Pose.PlaceTurned(plainRoot.Origin, Quat.FromRotation(plainRoot));
            body.Pose.Pose(stance, seconds);
            ordinary.Pose.Pose(plain, seconds);
            if (route.At(distance).Along < 372)
            {
                continue;
            }
            rung |= player.Mode == GaitMode.Across;
            bank |= player.Mode == GaitMode.Ground;
            // A small rotation from leaning is fine. An extra crouch made the hand let go early.
            Assert.InRange(Math.Abs(body.BelayLoop().Y - ordinary.BelayLoop().Y), 0, 0.005);
        }
        Assert.True(rung && bank);
    }

    [Fact]
    public void TheFirstCrevasseKeepsItsUsualCrossing()
    {
        var (_, body) = Body();
        var (_, stance) = body.Next(41.5, 0, 0, 0, 1.0 / 60);
        Assert.Equal(new ClimberGait().Next(new GaitFrame(0, 1.0 / 60, GaitMode.Across, _ => 0, Standing: 1)), stance);
    }

    private static OnRoute OrdinaryCrossing(Footfalls.Gait gait)
    {
        // Same route and transitions with an ordinary crossing in place of the named pilot.
        var control = new Route(Icefall.Value.Points.Select(point =>
            point.Ladder == "big-crevasse" ? point with { Ladder = "ordinary" } : point).ToArray());
        return new OnRoute(control, new Walking(control, gait));
    }

    private static void PoseAndCheckSteps(Affine root, Stance stance, Affine plainRoot, Stance plain, ClimberRig rig)
    {
        Assert.Equal(plainRoot, root);
        Assert.Equal(plain.Ankles, stance.Ankles);
        Assert.Equal(plain.Toes, stance.Toes);
        Assert.Equal(plain.Splay, stance.Splay);
        Assert.Equal(plain.Phase, stance.Phase);
        Assert.Equal(plain.Pace, stance.Pace);
        rig.Pose(stance);
        for (var foot = 0; foot < 2; foot++)
        {
            var bone = foot == 0 ? ClimberRig.FootL : ClimberRig.FootR;
            var ankle = root.Point(rig.Places[bone]);
            var miss = ankle.DistanceTo(plainRoot.Point(plain.Ankles[foot]));
            Assert.True(miss < 0.002, $"Boot {foot} missed by {miss:F4} m at {root.Origin}");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BigCrevasseBraceEasesAtAStopAndPicksUpInReverse(bool player)
    {
        var route = Icefall.Value;
        var gait = player ? Footfalls.Gait.Player : Footfalls.Gait.Pemba;
        var body = new OnRoute(route, new Walking(route, gait));
        var usual = OrdinaryCrossing(gait);
        var rig = new ClimberRig();
        var distance = route.DistanceAt(350);
        double? previous = null;
        foreach (var step in new[] { 0.015, 0, -0.015 })
        {
            var pace = step == 0 ? 0 : 0.8;
            for (var frame = 0; frame < 60; frame++)
            {
                distance += step;
                var (root, stance) = body.Next(distance, pace, 0, 0, 1.0 / 60);
                var (plainRoot, plain) = usual.Next(distance, pace, 0, 0, 1.0 / 60);
                Assert.Equal(GaitMode.Across, body.Mode);
                PoseAndCheckSteps(root, stance, plainRoot, plain, rig);
                Assert.Equal(plain.Wrists, stance.Wrists);
                var lean = stance.Lean - plain.Lean;
                if (previous is { } was)
                {
                    Assert.True(Math.Abs(lean - was) < 0.005);
                }
                previous = lean;
            }
            // Still braced at rest, but less than when taking a step either way.
            Assert.InRange(previous!.Value, step == 0 ? 0.04 : 0.075, step == 0 ? 0.065 : 0.10);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BigCrevassePilotBlendsInBothDirectionsAndDoesNotLeakAfterTeleport(bool player)
    {
        var route = Icefall.Value;
        var start = route.DistanceAt(311);
        var end = route.DistanceAt(388);
        var walking = new Walking(route, player ? Footfalls.Gait.Player : Footfalls.Gait.Pemba);
        var body = new OnRoute(route, walking);
        var usual = OrdinaryCrossing(walking.Gait);
        var rig = new ClimberRig();
        foreach (var direction in new[] { 1, -1 })
        {
            (V3 Hips, V3 Eyes, double Lean)? before = null;
            var distance = direction > 0 ? start : end;
            while (distance >= start && distance <= end)
            {
                var (root, stance) = body.Next(distance, 0.8, 0, 0, 1.0 / 60);
                var (plainRoot, plain) = usual.Next(distance, 0.8, 0, 0, 1.0 / 60);
                PoseAndCheckSteps(root, stance, plainRoot, plain, rig);
                var hips = root.Point(stance.Hips);
                var eyes = root.Point(rig.Eyes(0, 0));
                if (before is { } was)
                {
                    Assert.True(hips.DistanceTo(was.Hips) < 0.08, $"Hip jump at {distance:F2}, {body.Mode}");
                    Assert.True(eyes.DistanceTo(was.Eyes) < 0.08, $"Eye jump at {distance:F2}, {body.Mode}");
                    Assert.True(Math.Abs(stance.Lean - was.Lean) < 0.02, $"Lean jump at {distance:F2}, {body.Mode}");
                }
                else
                {
                    Assert.Equal(walking.At(distance, 0.8), stance);
                }
                before = (hips, eyes, stance.Lean);
                distance += direction * 0.015;
            }
        }
        body.Next(route.DistanceAt(350), 0.8, 0, 0, 1.0 / 60);
        var (_, away) = body.Next(20, 0.8, 0, 0, 1.0 / 60);
        Assert.Equal(walking.At(20, 0.8), away);
    }

    [Fact]
    public void ItClimbsTheLaddersAndTheFacesOfIce()
    {
        var (_, body) = Body();
        Assert.Equal(GaitMode.Upright, body.ModeAt(35));
        Assert.Equal(GaitMode.Across, body.ModeAt(41.5));
        Assert.Equal(GaitMode.Ice, body.ModeAt(65));
        Assert.Equal(GaitMode.Upright, body.ModeAt(103));
        Assert.Equal(GaitMode.Ground, body.ModeAt(37));
    }

    [Fact]
    public void UpAWallItFacesTheWallAndStandsBackOffIt()
    {
        var route = Icefall.Value;
        foreach (var (distance, back) in new[] { (35.0, OnRoute.OffTheLadder), (65.0, OnRoute.OffTheWall), (103.0, OnRoute.OffTheLadder) })
        {
            var (_, body) = Body();
            var (root, _) = body.Next(distance, 0, 0, 0, 1.0 / 60);
            var at = route.At(distance);
            var off = root.Origin - new V3(at.X, at.Y, at.Z);
            Assert.Equal(back, off.Length, 9);
            // Stood back from the wall it faces: off its back.
            var facing = root.Direction(new V3(0, 0, -1));
            Assert.True(off.Normalized().Dot(facing) < -0.999, $"at {distance} it stands {off} off, facing {facing}");
        }
    }

    [Fact]
    public void ItGoesOntoALadderAndOffItOverAMoment()
    {
        var (_, body) = Body();
        V3? before = null;
        for (var distance = 25.0; distance < 80; distance += 1.1 / 60)
        {
            var (root, stance) = body.Next(distance, 1, 0, 0, 1.0 / 60);
            var hips = root.Point(stance.Hips);
            if (before is { } was)
            {
                Assert.True(hips.DistanceTo(was) < 0.06, $"the hips jumped {hips.DistanceTo(was):F3} m at {distance:F2} ({body.Mode})");
            }
            before = hips;
        }
    }

    [Fact]
    public void PutSomewhereNewItIsThereAtOnce()
    {
        var (walking, body) = Body();
        body.Next(20, 1, 0, 0, 1.0 / 60);
        var (_, stance) = body.Next(35, 0, 0, 0, 1.0 / 60);
        Assert.Equal(GaitMode.Upright, body.Mode);
        var (_, back) = body.Next(20.01, 0, 0, 0, 1.0 / 60);
        Assert.NotEqual(stance, back);
        Assert.Equal(walking.At(20.01, 0), back);
    }
}

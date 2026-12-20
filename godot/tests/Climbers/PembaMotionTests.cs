using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Core.Ropework;
using LadderCondition = Everest.Physics.LadderCondition;
using Everest.Tests.Ropes;
using Xunit;

namespace Everest.Tests.Climbers;

public class PembaMotionTests
{
    private static readonly Lazy<Route> Icefall = new(() => Route.Parse(File.ReadAllText(Path.Combine(Today.Project, "level", "route.json"))));

    private static RungHolds Rungs() =>
        OnRungs.Of(new LadderHolds(0.14, 3.5).At(0), y => new V3(0, y, -0.18), Affine.Identity);

    [Theory]
    [InlineData(GaitMode.Across)]
    [InlineData(GaitMode.Upright)]
    public void TheShouldersRiseWithTheRopeHands(GaitMode mode)
    {
        var stance = ClimberRig.RestStance;
        var hands = new RopeHands(new(new Hold(new V3(-0.15, 0.6, -0.4)), null), new(1, 0), 0.96);
        var rig = new ClimberRig();
        var last = RopeFrames.Held(stance, hands, true);
        rig.Pose(last);
        var spring = new Sprung(12);
        spring.Put(hands.Stoop);
        for (var i = 0; i < 60; i++)
        {
            var head = rig.Places[ClimberRig.Head];
            hands = hands with { Stoop = spring.Go(0, 1.0 / 60) };
            last = PembaMotion.AtRope(stance, hands, mode, 0);
            rig.Pose(last);
            Assert.Equal(hands.Holds.Left!.Value.At, last.Wrists.Left.At);
            Assert.True(rig.Places[ClimberRig.Head].DistanceTo(head) < 0.095);
        }
        Assert.Equal(stance.Hips.Y, last.Hips.Y, 4);
        Assert.Equal(stance.Lean, last.Lean, 3);
    }

    [Fact]
    public void TurningForTheApproachRopeKeepsTheBootsOnTheirPrints()
    {
        var walk = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var rig = new ClimberRig();
        var last = V3.Zero;
        // The left knee used to flip as the lifted boot passed under him at 21.39 m.
        for (var i = 0; i < 28; i++)
        {
            var at = 21.5 + 0.024 * i;
            var turn = -1.05 + i * 0.01;
            var stance = walk.At(at, 1);
            var held = PembaMotion.AtRope(stance, new RopeHands(default, default, 0.98), GaitMode.Ground, turn);
            var root = walk.Root(at, turn);
            rig.Pose(held);
            for (var leg = 0; leg < 2; leg++)
            {
                var wanted = walk.Root(at).Point(stance.Ankles[leg]);
                var ankle = root.Point(rig.Places[ClimberRig.FootL + leg]);
                Assert.True(ankle.DistanceTo(wanted) < 0.002);
                Assert.Equal(stance.Splay!.Value[leg], held.Splay!.Value[leg] + turn, 9);
            }
            var knee = root.Point(rig.Places[ClimberRig.ShinL]);
            if (i > 0)
            {
                Assert.True(knee.DistanceTo(last) < 0.13, $"Knee moved {knee.DistanceTo(last):F3} m at {at:F3}");
            }
            last = knee;
        }
    }

    [Theory]
    [InlineData(0, 30.187)]
    [InlineData(1, 26.914)]
    public void TheLoadedBootStaysPutThroughAStopAndLookBack(int leg, double at)
    {
        var steps = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var rig = new ClimberRig();
        var standing = steps.At(at, 0);
        var expected = steps.Root(at).Point(standing.Ankles[leg]);
        Assert.InRange(steps.OnPrint(leg, at), 0.15, 0.58);
        for (var i = 0; i <= 20; i++)
        {
            var settled = Math.Min(1, i / 10.0);
            var turn = -0.55 * Math.Max(0, i - 10) / 10;
            var walk = steps.At(at, 0, turn, settled);
            var pose = PembaMotion.Settle(walk, steps, at, turn, settled);
            rig.Pose(pose);
            var boot = steps.Root(at, turn).Point(rig.Places[ClimberRig.FootL + leg]);
            Assert.True(boot.DistanceTo(expected) < 0.001, $"Drift {boot.DistanceTo(expected)}");
            Assert.Equal(standing.Splay!.Value[leg], pose.Splay!.Value[leg] + turn, 9);
            Assert.Equal(standing.Toes[leg], pose.Toes[leg], 9);
            Assert.Equal(walk, pose with { Ankles = walk.Ankles, Splay = walk.Splay, Toes = walk.Toes });
        }
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.05)]
    [InlineData(0.18)]
    public void EvenAShallowReachKeepsBothBootsOnCourse(double stoop)
    {
        var steps = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        for (var i = 0; i < 60; i++)
        {
            var at = 25.0 + i * 0.024;
            var walk = steps.At(at, 1);
            var turn = -0.1 - 0.14 * Math.Sin(Math.PI * i / 60);
            var hands = new RopeHands(default, default, stoop);
            var held = PembaMotion.AtRope(walk, hands, GaitMode.Ground, turn);
            for (var leg = 0; leg < 2; leg++)
            {
                var wanted = steps.Root(at).Point(walk.Ankles[leg]);
                Assert.True(steps.Root(at, turn).Point(held.Ankles[leg]).DistanceTo(wanted) < 1e-8);
                Assert.Equal(walk.Splay!.Value[leg], held.Splay!.Value[leg] + turn, 9);
            }
            Assert.Equal(RopeFrames.Held(walk, hands, true).Wrists, held.Wrists);
        }
    }

    [Fact]
    public void ResidualRopeYawDoesNotMoveTheBootsBeforeASlip()
    {
        var steps = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var walk = steps.At(50.63, 1);
        Assert.Same(walk, PembaMotion.AtRope(walk, new RopeHands(default, default, 0), GaitMode.Ground, 0.045));
        var lift = PembaMotion.Mount(walk, Rungs(), 0.65 * Footfalls.Gait.Pemba.Step);
        Assert.Equal(walk.Splay, lift.Splay);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    public void FallingOutOfTheSideStepStartsFromTheWalkButDrawsFromTheBoots(int hz)
    {
        var dt = 1.0 / hz;
        var motion = new PembaMotion();
        var walk = new Walking(Icefall.Value, Footfalls.Gait.Pemba).At(37.2, 0.87, -1.37);
        var step = motion.StepAside(walk, -1.37, 0.46, 0.8, 0.6);
        var grip = new Pair<double>(1, 0.45);
        var wrists = new Pair<Hold>(new V3(-0.2, 1, -0.3), new V3(0.35, 1.2, -0.3));
        var pose = new FigurePose();
        var frame = new FigureFrame(FigureOf.Pemba, "pemba", dt, GaitMode.Ground, pose, step with { Wrists = wrists }, grip);
        motion.AfterStep(frame, step, walk);
        pose.Pose(frame.Stance, dt, grips: grip);
        var feet = new Pair<V3>(pose.Rig.Places[ClimberRig.FootL], pose.Rig.Places[ClimberRig.FootR]);

        var reference = new FigurePose();
        reference.Pose(walk with { Wrists = wrists }, dt, grips: grip);
        motion.BeforeFall(pose, fallen: true, reset: false);
        foreach (var point in FallingBody.Points)
        {
            var p = point.At;
            Assert.Equal(reference.OnBone(point.Bone, p.X, p.Y, p.Z), pose.OnBone(point.Bone, p.X, p.Y, p.Z));
        }
        frame.Mode = GaitMode.Hanging;
        frame.Stance = walk with { Splay = null };
        pose.PlaceTurned(new V3(0.04, -0.12, 0), Quat.Identity);
        motion.AfterStep(frame, step, null);
        Assert.Equal(walk.Wrists, frame.Stance.Wrists);
        Assert.Equal(grip, frame.Grips);
        for (var leg = 0; leg < 2; leg++)
        {
            Assert.True(feet[leg].DistanceTo(walk.Ankles[leg]) > 0.1);
            Assert.True(feet[leg].DistanceTo(pose.Root.Point(frame.Stance.Ankles[leg])) < 0.05);
        }

        var caught = frame.Stance;
        frame.Mode = GaitMode.Ground;
        for (var i = 0; i <= hz * ClimberFall.Rising; i++)
        {
            motion.BeforeFall(pose, fallen: false, reset: false);
            frame.Stance = step with { Wrists = wrists };
            motion.AfterStep(frame, step, walk);
            Assert.Equal(wrists, frame.Stance.Wrists);
            Assert.True(frame.Stance.Ankles.Left.X < frame.Stance.Ankles.Right.X);
            if (i == 0)
            {
                Assert.True(frame.Stance.Ankles.Left.DistanceTo(caught.Ankles.Left) < 0.005);
                Assert.True(frame.Stance.Ankles.Right.DistanceTo(caught.Ankles.Right) < 0.005);
            }
        }
        Assert.Equal(step with { Wrists = wrists }, frame.Stance);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheStepDoesNotReplaceNewFootingOrSurviveAJump(bool jump)
    {
        var motion = new PembaMotion();
        var pose = new FigurePose();
        var walk = ClimberRig.RestStance;
        var step = motion.StepAside(walk, -1.3, 0.46, 0.8, 0.6);
        var shown = jump ? step : step with { Ankles = step.Ankles.With(0, new V3(-0.2, 0.2, 0)) };
        var frame = new FigureFrame(FigureOf.Pemba, "pemba", 1.0 / 60, GaitMode.Ground, pose, shown, default);
        motion.AfterStep(frame, step, walk);
        pose.Pose(shown);
        var bones = pose.Rig.Places.ToArray();
        motion.BeforeFall(pose, fallen: true, reset: jump);
        Assert.Equal(bones, pose.Rig.Places.ToArray());
        frame.Mode = GaitMode.Hanging;
        frame.Stance = walk;
        motion.AfterStep(frame, step, null);
        Assert.Same(walk, frame.Stance);
    }

    [Theory]
    [InlineData(30, false)]
    [InlineData(60, false)]
    [InlineData(30, true)]
    [InlineData(60, true)]
    public void TheStepOutToHoldTheLineDoesNotCrossOrSpinTheBoots(int hz, bool descending)
    {
        var motion = new PembaMotion();
        var steps = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var rig = new ClimberRig();
        var count = (int)(0.8 * hz);
        var previous = new double[2];
        for (var i = 0; i <= 2 * count; i++)
        {
            var progress = 1 - Math.Abs(1 - (double)i / count);
            var share = progress * progress * (3 - 2 * progress);
            var turn = motion.Turn(-Math.PI * share, descending && i == 0, i <= count, 1.0 / hz, false);
            var walk = steps.At(36.94 + 0.6 * share, 0.8, turn, i > count ? Math.Pow(0.9, i - count) : 0);
            var pose = motion.StepAside(walk, turn, progress, 0.8, i <= count ? 0.6 : -0.6);
            Assert.Equal(walk, pose with { Ankles = walk.Ankles, Splay = walk.Splay, Toes = walk.Toes });
            rig.Pose(pose);
            if (share >= 0.3)
            {
                Assert.True(rig.Places[ClimberRig.FootR].X - rig.Places[ClimberRig.FootL].X > 0.12);
                double Sole(int foot, double z) => rig.Places[foot].Y +
                    new V3(0, -ClimberGait.Ankle, z).Rotated(rig.Turns[foot]).Y;
                double Contact(int foot) => Math.Min(Sole(foot, 0.104), Sole(foot, -0.17));
                Assert.InRange(Math.Min(Contact(ClimberRig.FootL), Contact(ClimberRig.FootR)), -0.031, -0.029);
            }
            for (var leg = 0; leg < 2; leg++)
            {
                var yaw = turn + pose.Splay!.Value[leg];
                if (i > 0)
                {
                    Assert.True(Math.Abs(yaw - previous[leg]) * hz < 18);
                }
                previous[leg] = yaw;
            }
        }
    }

    [Theory]
    [InlineData(0, 0.25)]
    [InlineData(1, 0.25)]
    [InlineData(0, 1.33)]
    [InlineData(1, 1.33)]
    public void OnlyTheBootOverTheRisingBankClearsItDuringTheSideStep(int leg, double grade)
    {
        var stance = ClimberRig.RestStance with
        {
            Hips = new V3(0, 0.94, 0),
            Ankles = new(new V3(-0.12, 0.07, 0), new V3(0.12, 0.07, 0)),
            Splay = new Pair<double>(0, 0),
        };
        // A finite strip under just this boot. The other boot is outside both triangles.
        var x = stance.Ankles[leg].X;
        var sheet = new Sheet(2, 2, 0);
        for (var i = 0; i < 4; i++)
        {
            var z = i < 2 ? 0.1 : -0.3;
            sheet.Positions[3 * i] = (float)(x + (i % 2 == 0 ? -0.08 : 0.08));
            sheet.Positions[3 * i + 1] = (float)(-grade * z);
            sheet.Positions[3 * i + 2] = (float)z;
        }
        var bank = new DrawnGround([sheet]);
        var pose = PembaMotion.ClearStep(stance, Affine.Identity, 0.25, bank);
        var rig = new ClimberRig();
        rig.Pose(pose);
        var toe = rig.From(ClimberRig.FootL + leg, 0, -ClimberGait.Ankle, -0.17);
        Assert.Equal(-0.03, toe.Y - bank.HeightAt(toe.X, toe.Z), 6);
        Assert.Equal(stance, pose with { Ankles = pose.Ankles.With(leg, stance.Ankles[leg]) });
        Assert.Equal(stance, PembaMotion.ClearStep(stance, Affine.Identity, 0, bank));
        Assert.Equal(stance, PembaMotion.ClearStep(stance, Affine.Identity, 1, bank));
        for (var i = 0; i < 4; i++)
        {
            sheet.Positions[3 * i + 1] += 1;
        }
        Assert.Equal(stance, PembaMotion.ClearStep(stance, Affine.Identity, 0.25, bank));
    }

    [Fact]
    public void TheFirstUphillPushRollsAboutTheFrontPoints()
    {
        var steps = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var rig = new ClimberRig();
        var toe = new V3(0, -ClimberGait.Ankle, -0.17);
        V3 Front() => rig.Places[ClimberRig.FootL] + toe.Rotated(rig.Turns[ClimberRig.FootL]);
        const double turn = -0.034;
        var print = steps.At(30.309, 0.322, turn);
        rig.Pose(print);
        var pivot = Front();
        var walk = steps.At(30.309, 0.322, turn, 0.59);
        var restart = PembaMotion.Settle(walk, steps, 30.309, turn, 0.59);
        rig.Pose(restart);
        Assert.True(restart.Toes.Left > print.Toes.Left);
        Assert.True(Front().DistanceTo(pivot) < 0.001);
        Assert.True(rig.Places[ClimberRig.FootL].DistanceTo(restart.Ankles.Left) < 1e-6);
        Assert.Equal(walk.Hips, restart.Hips);
    }

    [Fact]
    public void TheBootMeetsTheUsualRungYawWithoutBringingTheRopeTurnAlong()
    {
        var steps = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var walk = steps.At(101.9, 1);
        var hands = new RopeHands(default, default, 0.9);
        var approach = PembaMotion.AtRope(walk, hands, GaitMode.Ground, -1.25);
        var mount = PembaMotion.Mount(approach, Rungs(), 0.01);
        var on = PembaMotion.AtRope(walk, hands, GaitMode.Upright, -1.25, onRungs: true);
        var rig = new ClimberRig();
        rig.Pose(mount);
        var left = rig.Turns[ClimberRig.FootL];
        var right = rig.Turns[ClimberRig.FootR];
        rig.Pose(OnRungs.On(on, Rungs(), default));
        Assert.True(left.AngleTo(rig.Turns[ClimberRig.FootL]) < 0.01);
        Assert.True(right.AngleTo(rig.Turns[ClimberRig.FootR]) < 0.01);
        Assert.Equal(walk.Ankles, on.Ankles);
        Assert.Equal(walk.Toes, on.Toes);
    }

    [Fact]
    public void TheLastStepMeetsTheRungWithoutTakingOverTheHands()
    {
        var walk = new Walking(Icefall.Value, Footfalls.Gait.Pemba);
        var stance = walk.At(Icefall.Value.DistanceAt(32.8), 0.8);
        var rungs = Rungs();
        var arrived = PembaMotion.Mount(stance, rungs, 0);
        Assert.Equal(rungs.Ankles, arrived.Ankles);
        Assert.Equal(rungs.Toes, arrived.Toes);
        Assert.Equal(stance.Wrists, arrived.Wrists);
        Assert.Equal(stance.Hips, arrived.Hips);
        var first = PembaMotion.Mount(stance, rungs, Footfalls.Gait.Pemba.Step);
        Assert.Equal(stance.Ankles, first.Ankles);
        var lifting = PembaMotion.Mount(stance, rungs, 0.5);
        Assert.True(lifting.Ankles.Left == first.Ankles.Left || lifting.Ankles.Right == first.Ankles.Right);
    }

    [Fact]
    public void OnlyTheNearEndOfAnIntactUprightTakesTheBoots()
    {
        var physics = IcefallPhysics.Physics();
        var slope = new RouteSlope(physics);
        var trail = new Trail(physics.Terrain.Points[^1].X);
        var kit = new RouteKit(slope, trail, new FixedLines(slope, trail, new RopeWorld()));
        var wall = kit.Ladders.Single(item => item.Id == "block");
        var bridge = kit.Ladders.Single(item => item.Id == "big-crevasse");
        var walk = ClimberRig.RestStance;
        Stance At(V3 end, int facing) => PembaMotion.Approach(walk, Affine.Identity with { Origin = end }, kit, physics, facing);
        Assert.Same(walk, At(bridge.Start, 1));
        Assert.Same(walk, At(bridge.End, -1));
        Assert.Same(walk, At(wall.End, 1));
        Assert.Same(walk, At(wall.Start, -1));
        Assert.NotEqual(walk.Ankles, At(wall.Start, 1).Ankles);
        Assert.NotEqual(walk.Ankles, At(wall.End, -1).Ankles);
        wall.Condition = LadderCondition.Broken;
        Assert.Same(walk, At(wall.Start, 1));
        wall.Condition = LadderCondition.Whole;
        wall.Swung = true;
        Assert.Same(walk, At(wall.End, -1));
    }

    [Fact]
    public void TheLastRungStaysInReachUntilTheBootsComeOff()
    {
        var last = ClimberRig.RestStance with
        {
            Hips = new V3(0, 0.93, 0.06),
            Lean = 0.16,
            Ankles = new(new V3(-0.1, 0, -0.12), new V3(0.1, 0, -0.14)),
        };
        var rig = new ClimberRig();
        rig.Pose(last);
        Assert.True(rig.Places[ClimberRig.FootR].DistanceTo(last.Ankles.Right) > 0.05);
        var held = PembaMotion.ReachRungs(last);
        rig.Pose(held);
        Assert.Equal(last.Wrists, held.Wrists);
        Assert.Equal(last.Ankles, held.Ankles);
        Assert.True(rig.Places[ClimberRig.FootL].DistanceTo(last.Ankles.Left) < 0.001);
        Assert.True(rig.Places[ClimberRig.FootR].DistanceTo(last.Ankles.Right) < 0.001);
        var first = new PembaMotion().LeaveRungs(last, rig, true, 1.0 / 60, false);
        Assert.InRange(first.Hips.Y - held.Hips.Y, 0, 0.002);
    }

    [Fact]
    public void PlantedRungsAndIcePosesKeepTheirTargets()
    {
        var gait = ClimberRig.RestStance;
        var hands = new RopeHands(default, default, 0.8);
        var on = PembaMotion.AtRope(gait, hands, GaitMode.Upright, -1.2, onRungs: true);
        Assert.Equal(gait.Ankles, on.Ankles);
        Assert.Equal(gait.Splay, on.Splay);
        Assert.Equal(gait.Toes, on.Toes);
        Assert.Equal(RopeFrames.Held(gait, hands, false), PembaMotion.AtRope(gait, hands, GaitMode.Ice, -1.2));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void LetGoFromThePosedLimbsAndForgetThemOnAJump(int fps)
    {
        var motion = new PembaMotion();
        var rig = new ClimberRig();
        var rungs = Rungs();
        var walk = ClimberRig.RestStance;
        var high = OnRungs.On(walk, rungs, new(rungs.Hands.Left, rungs.Hands.Right));
        rig.Pose(high);
        var dt = 1.0 / fps;
        var first = motion.LeaveRungs(walk, rig, true, dt, false);
        for (var leg = 0; leg < 2; leg++)
        {
            Assert.True(first.Ankles[leg].DistanceTo(rig.Places[ClimberRig.FootL + leg]) < 0.025);
            Assert.True(first.Wrists[leg].At.DistanceTo(rig.Places[ClimberRig.HandL + leg]) < 0.06);
        }
        Stance last = first;
        for (var i = 0; i < fps / 3; i++)
        {
            last = motion.LeaveRungs(walk, rig, false, dt, false);
        }
        Assert.Same(walk, last);
        motion.LeaveRungs(walk, rig, true, dt, false);
        Assert.Same(walk, motion.LeaveRungs(walk, rig, false, dt, true));
        Assert.Same(walk, motion.LeaveRungs(walk, rig, false, dt, false));
    }

    [Fact]
    public void AlreadyFacingTheLadderAtTheBottomAndReadyToLookAgainAfterRecovery()
    {
        var motion = new PembaMotion();
        const double dt = 1.0 / 60;
        Assert.Equal(-Math.PI, motion.Turn(0, true, false, dt, false));
        for (var i = 0; i < 48; i++)
        {
            Assert.Equal(-Math.PI, motion.Turn(-Math.PI * i / 48, false, true, dt, false), 9);
        }
        var look = new Gaze(-1.1, -0.12);
        Assert.True(Math.Abs(motion.Look(look, dt, false).Yaw) < 0.05);
        Assert.Equal(look, motion.Look(look, dt, true));
        Assert.Equal(0, motion.Turn(0, false, false, dt, true));
    }
}

using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.IceTools;

public class IceBraceTests
{
    private static readonly Lazy<OwnHands> Hands = new(() =>
        new OwnHands(HandScan.Read(Climbers.Today.Bytes("hands/hand.glb"))));

    private static BraceFace Wall(double tilt = 0)
    {
        var sheet = new Sheet(2, 2, 0);
        new float[] { -1, 0, (float)-tilt, 1, 0, (float)tilt, -1, 3, (float)-tilt, 1, 3, (float)tilt }
            .CopyTo(sheet.Positions, 0);
        return new BraceFace(sheet, 0, 1);
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(0, 60)]
    [InlineData(1, 30)]
    [InlineData(1, 60)]
    public void OpenHandApproachesWithoutTakingTheAxeEarly(int free, int hz)
    {
        var tools = new ClimberTools(own: true, axeGloves: Grips.Value);
        var brace = new IceBrace(Hands.Value);
        var face = Wall();
        var pose = new FigurePose();
        var gait = new ClimberGait();
        var holding = free == 0 ? Everest.Simulation.Hand.Right : Everest.Simulation.Hand.Left;
        var dt = 1.0 / hz;
        var last = Affine.Identity;
        var take = (int)(0.9 * hz);
        for (var i = 0; i <= take; i++)
        {
            var height = Math.Min(0.55, i * dt * 0.68);
            pose.Place(0, height, OnRoute.OffTheWall, 0);
            var side = i < take ? holding : (Everest.Simulation.Hand)free;
            var y = i < take ? 1.95 : 2.5;
            var pick = new ToolPick(new(0, y), new(0, y - height, -OnRoute.OffTheWall), new(1, 0, 0), ClimberTools.Wall, side);
            var holds = tools.Update(dt, new([pick], false, 1, true), pose.Root);
            var stance = gait.Next(new GaitFrame(dt * 0.68, dt, GaitMode.Ice, _ => 0, Standing: 1));
            var frame = new FigureFrame(FigureOf.Own, "own", dt, GaitMode.Ice, pose, stance, new(1, 1));
            brace.Reach(frame, 1 - (int)side, 3, face);
            frame.Receiving = tools.Receiving();
            frame.Stance = frame.Stance with { Wrists = frame.Stance.Wrists.With((int)side, holds[(int)side]!.Value) };
            pose.Pose(frame.Stance, dt, grips: frame.Grips);
            var owner = pose.HandFrame((int)side);
            brace.Touch(frame);
            Assert.Equal(owner, pose.HandFrame((int)side));
            Assert.Equal((int)side, tools[ToolOf.Axe].Side < 0 ? 0 : 1);
            Assert.Null(holds[1 - (int)side]);
            Assert.True(frame.Grips[1 - (int)side] < OwnHands.ClosedFrom);
            var now = pose.HandFrame(free);
            if (i * dt > 0.28)
            {
                var turn = Quat.FromRotation(last).AngleTo(Quat.FromRotation(now));
                Assert.InRange(turn, 0, i == take ? 0.75 : 22 * dt);
                Assert.InRange(now.Origin.DistanceTo(last.Origin), 0, i == take ? 0.14 : 3.5 * dt);
            }
            if (i == take - 1)
            {
                Assert.InRange(now.Origin.DistanceTo(frame.Receiving!.Value.At), 0.05, 0.12);
            }
            last = now;
        }
    }

    private static readonly Lazy<GloveGrip[]> Grips = new(() =>
    {
        var grip = ClimberTools.AxeShape.Grip;
        var shaft = ToolModels.ShaftOf(ToolModels.Axe(Climbers.Today.Gear), grip);
        var hands = new ToolHands(HandScan.Read(Climbers.Today.Bytes("hands/hand.glb")), grip, shaft);
        return hands.Gloves.Select(glove => new GloveGrip(glove.Wrist, glove.Forearm)).ToArray();
    });

    [Fact]
    public void PreviewNeedsOneSoundAxeOnTheFace()
    {
        var tool = new ClimberTools(own: true, axeGloves: Grips.Value);
        var pick = new ToolPick(new(0, 1.5), new(0, 1.5, -0.35), new(1, 0, 0), ClimberTools.Wall, Everest.Simulation.Hand.Right);
        tool.Update(1, new([pick], false, 1, true), Affine.Identity);
        Assert.NotNull(tool.Receiving());
        tool.Update(1, new([pick], true, 1, true), Affine.Identity);
        Assert.Null(tool.Receiving());
        tool.Update(1, new([pick with { Into = -V3.Up }], false, 1, true), Affine.Identity);
        Assert.Null(tool.Receiving());
        tool.Update(1, new([pick], false, 2, true), Affine.Identity);
        Assert.Null(tool.Receiving());
        tool.Update(1, new([], false, 1, false), Affine.Identity);
        Assert.Null(tool.Receiving());
    }

    [Theory]
    [InlineData(0, 0.085)]
    [InlineData(1, -0.085)]
    [InlineData(0, -0.27)]
    [InlineData(1, 0.27)]
    public void EmptyGloveFindsFaceAndLeavesItBelowTheLip(int free, double turn)
    {
        var brace = new IceBrace(Hands.Value);
        var pose = new FigurePose();
        var gait = new ClimberGait();
        var face = Wall();
        var held = new Hold(new V3(free == 0 ? 0.22 : -0.22, 1.48, -0.08));
        var last = V3.Zero;
        for (var i = 0; i < 145; i++)
        {
            var height = i * 0.02;
            pose.Place(0, height, OnRoute.OffTheWall, turn);
            var stance = gait.Next(new GaitFrame(0.02, 1.0 / 30, GaitMode.Ice, _ => 0, Standing: 1));
            stance = stance with { Wrists = stance.Wrists.With(1 - free, held) };
            var frame = new FigureFrame(FigureOf.Own, "own", 1.0 / 30, GaitMode.Ice, pose, stance, new(1, 1));
            brace.Reach(frame, free, 3, face);
            pose.Pose(frame.Stance, frame.Seconds, grips: frame.Grips);
            var eyes = pose.FirstPersonEyes(0, -0.12);
            var toolHand = pose.HandFrame(1 - free);
            brace.Touch(frame);
            Assert.Equal(eyes, pose.FirstPersonEyes(0, -0.12));
            Assert.Equal(toolHand, pose.HandFrame(1 - free));
            Assert.Equal(held, frame.Stance.Wrists[1 - free]);
            Assert.Equal(1d, frame.Grips[1 - free]);
            Assert.True(frame.Grips[free] < OwnHands.ClosedFrom);
            var wrist = pose.HandFrame(free).Origin;
            if (i > 10)
            {
                Assert.InRange(wrist.DistanceTo(last), 0, 0.065);
                if (height < 1.45)
                {
                    var glove = Hands.Value.Open[free];
                    var world = pose.Root * pose.HandFrame(free) * glove.Fit;
                    var points = glove.Glove[Geometry.Position];
                    var gap = Enumerable.Range(0, points.Count).Min(j => world.Point(points.Vector(j)).Z);
                    Assert.InRange(gap, -0.003, 0.003);
                }
                if (height > 2)
                {
                    Assert.True(wrist.Y < 1.1);
                }
            }
            last = wrist;
        }
    }

    [Theory]
    [InlineData(0.04)]
    [InlineData(0.8)]
    public void LaterHoldTakesPriorityAndInterruptionClearsTheBrace(double seconds)
    {
        var brace = new IceBrace(Hands.Value);
        var pose = new FigurePose();
        pose.Place(0, 0, OnRoute.OffTheWall, 0);
        var frame = new FigureFrame(FigureOf.Own, "own", seconds, GaitMode.Ice, pose, ClimberRig.RestStance, new(1, 1));
        brace.Reach(frame, 0, 3, Wall());
        frame.Receiving = new Hold(new V3(0.15, 1.2, -0.25), -V3.Up);
        var rope = new Hold(new V3(-0.2, 1.3, -0.1));
        frame.Stance = frame.Stance with { Wrists = frame.Stance.Wrists.With(0, rope) };
        pose.Pose(frame.Stance, frame.Seconds, grips: frame.Grips);
        var hand = pose.HandFrame(0);
        brace.Touch(frame);
        Assert.Equal(rope, frame.Stance.Wrists[0]);
        Assert.Equal(hand, pose.HandFrame(0));
        brace.Leave(frame, false);
        Assert.False(brace.Active);
    }

    [Fact]
    public void TopOutReturnsToWalkingWithoutRaisingAnEmptyFist()
    {
        var brace = new IceBrace(Hands.Value);
        var pose = new FigurePose();
        var high = new Hold(new V3(0.24, 1.62, -0.3));
        var ground = ClimberRig.RestStance;
        var frame = new FigureFrame(FigureOf.Own, "own", 0.04, GaitMode.Ice, pose, ground, new(1, 1));
        brace.Reach(frame, 1, 0.2, Wall());
        frame.Mode = GaitMode.Ground;
        frame.Stance = ground with { Wrists = ground.Wrists.With(1, high) };
        brace.Leave(frame, true);
        Assert.Equal(0.95, frame.Stance.Wrists[1].At.Y);
        Assert.Equal(0d, frame.Grips[1]);
        frame.Stance = ground;
        brace.Leave(frame, true);
        Assert.False(brace.Active);
        Assert.Equal(ground, frame.Stance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FingersFollowTheTiltAndEaseOffAtTheEdge(int free)
    {
        var brace = new IceBrace(Hands.Value);
        var pose = new FigurePose();
        var gait = new ClimberGait();
        const double tilt = 0.08;
        var face = Wall(tilt);
        var last = V3.Zero;
        for (var i = 0; i < 80; i++)
        {
            var x = (free == 0 ? -1 : 1) * Math.Min(i * 0.02, 0.95);
            pose.Place(x, 0, OnRoute.OffTheWall, 0);
            var stance = gait.Next(new GaitFrame(0, 1.0 / 60, GaitMode.Ice, _ => 0, Standing: 1));
            var frame = new FigureFrame(FigureOf.Own, "own", 1.0 / 60, GaitMode.Ice, pose, stance, new(1, 1));
            brace.Reach(frame, free, 3, face);
            pose.Pose(frame.Stance, frame.Seconds, grips: frame.Grips);
            brace.Touch(frame);
            var wrist = pose.HandFrame(free).Origin;
            if (i is >= 18 and <= 25)
            {
                var glove = Hands.Value.Open[free];
                var world = pose.Root * pose.HandFrame(free) * glove.Fit;
                var points = glove.Glove[Geometry.Position];
                var gap = Enumerable.Range(0, points.Count).Select(j => world.Point(points.Vector(j)))
                    .Min(p => p.Z - tilt * p.X);
                Assert.InRange(gap, 0, 0.001);
            }
            if (i >= 30)
            {
                Assert.InRange(wrist.DistanceTo(last), 0, 0.075);
            }
            last = wrist;
        }
        Assert.InRange(last.Y, 0.94, 0.96);
    }

    [Theory]
    [InlineData(0, 0.27)]
    [InlineData(1, -0.27)]
    public void ScannedGloveAtTheSideOfTheFirstIceFace(int free, double turn)
    {
        var ice = Level.TodaysIcefall.Place;
        var ends = new Everest.Physics.FaceEnds(84.25, 88.875);
        var foot = ice.Terrain.Point(ends.Foot);
        var face = BraceFace.Find(ice, ends)!.Value;
        var brace = new IceBrace(Hands.Value);
        var pose = new FigurePose();
        var gait = new ClimberGait();
        var x = ice.Trail.Aside(foot.X) + (free == 0 ? -1.2 : 1.2);
        pose.Place(x, foot.Y + 1, -foot.X + OnRoute.OffTheWall, turn);
        for (var i = 0; i < 22; i++)
        {
            var stance = gait.Next(new GaitFrame(0.01, 1.0 / 60, GaitMode.Ice, _ => 0, Standing: 1));
            var frame = new FigureFrame(FigureOf.Own, "own", 1.0 / 60, GaitMode.Ice, pose, stance, new(1, 1));
            brace.Reach(frame, free, ice.Terrain.Point(ends.Top).Y, ice, ends);
            pose.Pose(frame.Stance, frame.Seconds, grips: frame.Grips);
            brace.Touch(frame);
        }
        var glove = Hands.Value.Open[free];
        var world = pose.Root * pose.HandFrame(free) * glove.Fit;
        var points = glove.Glove[Geometry.Position];
        var gap = Enumerable.Range(0, points.Count).Select(i => world.Point(points.Vector(i)))
            .Min(p => p.Z - face.At(p)!.Value.Z);
        Assert.InRange(gap, 0, 0.001);
    }

    [Fact]
    public void OnlyTheTwoFiniteTrianglesOfTheSelectedCellCanBeHit()
    {
        var face = Wall();
        face.Sheet.Positions[11] = 0.3f;
        Assert.Equal(0d, face.At(new V3(-0.5, 0.75, 0))!.Value.Z);
        Assert.InRange(face.At(new V3(0.5, 2.25, 0))!.Value.Z, 0.14999, 0.15001);
        Assert.Null(face.At(new V3(1.01, 1, 0)));
        Assert.Null(face.At(new V3(0, 3.01, 0)));
        Assert.Null(face.At(new V3(0, -0.01, 0)));
    }
}

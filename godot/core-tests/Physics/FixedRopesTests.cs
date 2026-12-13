using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

/// <summary>What fixed-ropes.test.ts's tests share: two ropes up the slope and an anchor between
/// them.</summary>
internal static class TwoRopes
{
    public static double Up(double metres) => TestMountain.UpTheSlope(metres);

    /// <summary>Two fixed ropes up the 40° slope of <see cref="TestMountain.Slope"/>, each 20 m with a
    /// metre slack, and an anchor between them 30 m up it.</summary>
    public static readonly RopeLayout LowerRope = new("lower", Up(10), Up(30), 21);

    public static readonly RopeLayout UpperRope = new("upper", Up(30), Up(50), 21);

    public static readonly Point Bottom = TestMountain.Slope.Terrain.Point(LowerRope.From);

    public static readonly Point Anchor = TestMountain.Slope.Terrain.Point(LowerRope.To);

    /// <summary>Slipping on a rope, a climber on its carabiner goes no further than half the slack
    /// and a cowstail past an anchor.</summary>
    public static readonly double HeldWithin = 0.5 + TestMountain.Settings.Cowstail;

    public static SlopeLayout OnTheLine(double along) =>
        TestMountain.Slope.Layout([new ClimberLayout("anna", along)], [LowerRope, UpperRope]);

    public static Point At(ClimberView view) => new(view.X, view.Y);

    /// <summary>How far a point is from a rope's chain of points: its nearest link.</summary>
    public static double FromTheRope(IReadOnlyList<Point> rope, Point point)
    {
        var nearest = double.PositiveInfinity;
        for (var index = 0; index < rope.Count - 1; index += 1)
        {
            var (from, to) = (rope[index], rope[index + 1]);
            var x = to.X - from.X;
            var y = to.Y - from.Y;
            var length = x * x + y * y;
            var share = Math.Min(
                Math.Max(((point.X - from.X) * x + (point.Y - from.Y) * y) / (length == 0 ? 1 : length), 0),
                1);
            nearest = Math.Min(nearest, Distance(point, new Point(from.X + x * share, from.Y + y * share)));
        }
        return nearest;
    }

    /// <summary>Anna, 20 m up the slope, goes up the lower rope on the jumar until it stops her past
    /// the anchor.</summary>
    public static Climb ToTheAnchor()
    {
        var climb = new Climb(TestMountain.Calm, OnTheLine(Up(20)));
        climb.Play(600, [Clip("anna", Cowstail.First), Jumar("anna", true), Walk("anna", Direction.Right)]);
        return climb;
    }
}

public class SlopePhysicsAnchorsBetweenRopesTests
{
    [Fact]
    public void StopsAClimberACowstailPastTheAnchorWhereTheNextRopeIsTheOneToClip()
    {
        var climb = TwoRopes.ToTheAnchor();

        climb.Play(1, [Clip("anna", Cowstail.Second)]);
        var anna = climb.Physics.Climber("anna");
        var fromAnchor = Distance(TwoRopes.At(anna), TwoRopes.Anchor);

        Assert.Equal(("lower", "upper"), (anna.First, anna.Second));
        Assert.True(anna.Y > TwoRopes.Anchor.Y);
        Assert.True(fromAnchor <= TwoRopes.HeldWithin + 0.01);
        Assert.True(fromAnchor > TwoRopes.HeldWithin - 0.05);
    }

    [Fact]
    public void GoesOnUpTheNextRopeOnceTheFirstCowstailIsOffTheOldOneAndOnItToo()
    {
        var climb = TwoRopes.ToTheAnchor();
        climb.Play(1, [Clip("anna", Cowstail.Second)]);
        var there = climb.Physics.Climber("anna");

        climb.Play(400, [Unclip("anna", Cowstail.First), Clip("anna", Cowstail.First)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal(("upper", "upper"), (anna.First, anna.Second));
        Assert.True(anna.Y > there.Y);
        Assert.True(Distance(TwoRopes.At(anna), TwoRopes.At(there)) > 3);
    }

    [Fact]
    public void HoldsASlipAtTheAnchorWhenTheSecondWentOnTheNextRopeFirst()
    {
        var climb = TwoRopes.ToTheAnchor();
        climb.Play(1, [Clip("anna", Cowstail.Second), Unclip("anna", Cowstail.First)]);

        var gust = climb.Under(TestMountain.Harsh);
        gust.Step("anna", Direction.Right);
        gust.Play(400);
        var anna = gust.Physics.Climber("anna");

        Assert.Equal((null, "upper", false), (anna.First, anna.Second, anna.Falling));
        Assert.Single(anna.Falls);
        Assert.True(Distance(TwoRopes.At(anna), TwoRopes.Anchor) <= TwoRopes.HeldWithin + 0.01);
    }

    [Fact]
    public void LetsAClimberTakeTheirLastCowstailOffAndThenNothingHoldsASlip()
    {
        var climb = TwoRopes.ToTheAnchor();
        climb.Play(1, [Unclip("anna", Cowstail.First)]);

        var gust = climb.Under(TestMountain.Harsh);
        gust.Step("anna", Direction.Right);
        gust.Play(400);
        var anna = gust.Physics.Climber("anna");

        Assert.Equal(((string?)null, (string?)null, false), (anna.First, anna.Second, anna.Falling));
        Expect.Close(0, anna.Y, 6);
        Assert.True(anna.Falls[0].Drop > 15);
    }
}

public class SlopePhysicsAClipAtASharedAnchorTests
{
    /// <summary>A rope along the flat to the foot of <see cref="TestMountain.Wall"/>'s wall, the
    /// ladder's own up it from that anchor to its top, and a third on from there along the ledge:
    /// each starts where the last ends, at the ladder's ends, where a step stops.</summary>
    private static SlopeLayout InALine(double along) =>
        TestMountain.Wall.Layout(
            [new ClimberLayout("anna", along)],
            [new RopeLayout("flat", 10, 20, 10.5), new RopeLayout("wall", 20, 30, 10.5), new RopeLayout("ledge", 30, 40, 10.5)],
            [new LadderLayout("ladder", 20, 30)]);

    /// <summary>Both cowstails across at an anchor, the second first, one always on.</summary>
    private static readonly GameAction[] Across = [Unclip("anna", Cowstail.Second), Clip("anna", Cowstail.Second)];

    private static readonly GameAction[] JumarAcross = [Unclip("anna", Cowstail.First), Clip("anna", Cowstail.First)];

    private static GameAction[] Clipped(Direction direction) =>
        [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true), Walk("anna", direction)];

    [Fact]
    public void TakesTheRopeThatGoesOnUpAtALaddersFootWhereTheOneTheyCameOnEnds()
    {
        var climb = new Climb(TestMountain.Calm, InALine(17));
        climb.Play(200, Clipped(Direction.Right));
        var atTheFoot = climb.Physics.Climber("anna");
        var within = climb.Physics.RopeWithin("anna");
        climb.Play(1, Across);
        var half = climb.Physics.Climber("anna");
        climb.Play(1, JumarAcross);

        Assert.Equal((20.0, 0.0, "flat", "flat"), (atTheFoot.X, atTheFoot.Y, atTheFoot.First, atTheFoot.Second));
        Assert.Equal("wall", within);
        Assert.Equal(("flat", "wall"), (half.First, half.Second));
        Assert.Equal(("wall", "wall"), (climb.Physics.Climber("anna").First, climb.Physics.Climber("anna").Second));
    }

    [Fact]
    public void TakesTheNextRopeAgainAtTheLaddersTopAndClimbsAllOfItOnItsOwnRope()
    {
        var climb = new Climb(TestMountain.Calm, InALine(17));
        climb.Play(200, Clipped(Direction.Right));
        climb.Play(1, Across);
        climb.Play(1, JumarAcross);
        climb.Play(2400, [Walk("anna", Direction.Up)]);
        var atTheTop = climb.Physics.Climber("anna");

        Assert.Equal((20.0, 10.0, (string?)null, (HeldBack?)null), (atTheTop.X, atTheTop.Y, atTheTop.Ladder, atTheTop.HeldBack));
        Assert.Equal(("wall", "wall"), (atTheTop.First, atTheTop.Second));
        Assert.Equal("ledge", climb.Physics.RopeWithin("anna"));
    }

    [Fact]
    public void TakesTheRopeThatGoesOnDownAtTheLaddersTopAndAtItsFootComingDown()
    {
        var climb = new Climb(TestMountain.Calm, InALine(33));
        climb.Play(200, Clipped(Direction.Left));
        var atTheTop = climb.Physics.Climber("anna");
        var within = climb.Physics.RopeWithin("anna");
        climb.Play(1, Across);
        climb.Play(1, JumarAcross);
        var onTheWalls = climb.Physics.Climber("anna");
        climb.Play(2400, [Walk("anna", Direction.Down)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal((20.0, 10.0, "ledge", "ledge"), (atTheTop.X, atTheTop.Y, atTheTop.First, atTheTop.Second));
        Assert.Equal("wall", within);
        Assert.Equal(("wall", "wall"), (onTheWalls.First, onTheWalls.Second));
        Assert.Equal((20.0, 0.0, (string?)null), (anna.X, anna.Y, anna.Ladder));
        Assert.Equal("flat", climb.Physics.RopeWithin("anna"));
    }

    [Fact]
    public void TakesTheNearerRopeWhereverOneIsNearerWhicheverWayTheyFace()
    {
        // A metre short of the anchor, facing it, the rope she walks along; a cowstail past it, held
        // there, the next one, as before.
        var shortOfIt = new Climb(TestMountain.Calm, TwoRopes.OnTheLine(TwoRopes.Up(29)));
        var past = TwoRopes.ToTheAnchor();

        Assert.Equal("lower", shortOfIt.Physics.RopeWithin("anna"));
        Assert.Equal("upper", past.Physics.RopeWithin("anna"));
    }
}

public class SlopePhysicsWhatHeldAClimberBackTests
{
    /// <summary>A rope along the flat to the foot of <see cref="TestMountain.Wall"/>'s wall, its
    /// ladder up the wall.</summary>
    private static SlopeLayout ToTheWall(double along) =>
        TestMountain.Wall.Layout(
            [new ClimberLayout("anna", along)],
            [new RopeLayout("flat", 10, 20, 10.5)],
            [new LadderLayout("wall", 20, 30)]);

    [Fact]
    public void SaysTheJumarHeldBackAClimberWhoWalksOnWithoutSlidingIt()
    {
        var climb = new Climb(TestMountain.Calm, TwoRopes.OnTheLine(TwoRopes.Up(15)));

        climb.Play(600, [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);

        Assert.Equal((false, HeldBack.Jumar), (climb.Physics.Climber("anna").Moving, climb.Physics.Climber("anna").HeldBack));
    }

    [Fact]
    public void SaysTheRopeHeldBackOneWhoSlidTheJumarUpToItsAnchorAndNothingOneOnTheMove()
    {
        var going = new Climb(TestMountain.Calm, TwoRopes.OnTheLine(TwoRopes.Up(20)));
        going.Play(20, [Clip("anna", Cowstail.First), Jumar("anna", true), Walk("anna", Direction.Right)]);
        var held = TwoRopes.ToTheAnchor();

        Assert.Equal((true, (HeldBack?)null), (going.Physics.Climber("anna").Moving, going.Physics.Climber("anna").HeldBack));
        Assert.Equal((false, HeldBack.Rope), (held.Physics.Climber("anna").Moving, held.Physics.Climber("anna").HeldBack));
    }

    [Fact]
    public void SaysTheRopeHeldBackOneWhoClimbsALadderOffTheEndOfTheRopeTheyCameOn()
    {
        var climb = new Climb(TestMountain.Calm, ToTheWall(20));

        climb.Play(200, [Clip("anna", Cowstail.First), Jumar("anna", true), Walk("anna", Direction.Up)]);
        var anna = climb.Physics.Climber("anna");

        // Two cowstails and the rope's half metre of slack up the 10 m wall, and no higher.
        Assert.Equal(("wall", false, HeldBack.Rope), (anna.Ladder, anna.Moving, anna.HeldBack));
        Assert.True(anna.Y > 1);
        Assert.True(anna.Y < 3);
    }

    [Fact]
    public void SaysNothingHeldBackOneWhomAWallStopsNorOneStandingStill()
    {
        var climb = new Climb(TestMountain.Calm, ToTheWall(17));
        climb.Play(200, [Clip("anna", Cowstail.First), Jumar("anna", true), Walk("anna", Direction.Right)]);
        var atTheWall = climb.Physics.Climber("anna");
        climb.Play(2, [Walk("anna", Direction.Stop), Jumar("anna", false)]);

        Assert.Equal((20.0, false, (HeldBack?)null), (atTheWall.X, atTheWall.Moving, atTheWall.HeldBack));
        Assert.Null(climb.Physics.Climber("anna").HeldBack);
    }

    [Fact]
    public void KeepsWhatHeldThemBackThroughASaveThroughJson()
    {
        var held = TwoRopes.ToTheAnchor();

        var resumed = new Climb(TestMountain.Calm, held.ThroughJson());

        Assert.Equal(HeldBack.Rope, resumed.Physics.Climber("anna").HeldBack);
    }
}

public class SlopePhysicsTheJumarTests
{
    [Fact]
    public void GripsWhereItsLetGoItsClimberGoesNoFurtherThanACowstailAndTheSlack()
    {
        var climb = new Climb(TestMountain.Calm, TwoRopes.OnTheLine(TwoRopes.Up(15)));
        var start = TwoRopes.At(climb.Physics.Climber("anna"));

        climb.Play(600, [Clip("anna", Cowstail.First), Walk("anna", Direction.Right)]);
        var anna = climb.Physics.Climber("anna");
        var went = Distance(TwoRopes.At(anna), start);

        Assert.Equal("lower", anna.First);
        Assert.True(went > TestMountain.Settings.Cowstail / 2);
        Assert.True(went < TestMountain.Settings.Cowstail + 1);
    }

    [Fact]
    public void SlidesAlongTheRopeWithItsClimberWhileHeldAndGripsAgainWhenLetGo()
    {
        var climb = new Climb(TestMountain.Calm, TwoRopes.OnTheLine(TwoRopes.Up(15)));
        var start = TwoRopes.At(climb.Physics.Climber("anna"));

        climb.Play(200, [Clip("anna", Cowstail.First), Jumar("anna", true), Walk("anna", Direction.Right)]);
        var held = TwoRopes.At(climb.Physics.Climber("anna"));
        climb.Play(600, [Jumar("anna", false)]);
        var letGo = TwoRopes.At(climb.Physics.Climber("anna"));

        Assert.True(Distance(held, start) > 3);
        Assert.True(Distance(letGo, held) < TestMountain.Settings.Cowstail + 1);
    }

    [Fact]
    public void HoldsASlipWhereItIsHeldOrNotOnTheCarabinerAloneItSlidesToTheAnchor()
    {
        var onTheJumar = new Climb(TestMountain.Harsh, TwoRopes.OnTheLine(TwoRopes.Up(25)));
        onTheJumar.Step("anna", Direction.Right, [Clip("anna", Cowstail.First), Jumar("anna", true)]);
        onTheJumar.Play(400);
        var onTheCarabiner = new Climb(TestMountain.Harsh, TwoRopes.OnTheLine(TwoRopes.Up(25)));
        onTheCarabiner.Step("anna", Direction.Right, [Clip("anna", Cowstail.Second)]);
        onTheCarabiner.Play(400);
        var jumared = onTheJumar.Physics.Climber("anna");
        var slid = onTheCarabiner.Physics.Climber("anna");

        Assert.Equal(("lower", false), (jumared.First, jumared.Falling));
        Assert.True(Assert.Single(jumared.Falls).Drop < 2);
        Assert.True(Distance(TwoRopes.At(jumared), TwoRopes.Bottom) > 12);
        Assert.True(slid.Falls[0].Drop > 8);
        Assert.True(Distance(TwoRopes.At(slid), TwoRopes.Bottom) <= TwoRopes.HeldWithin + 0.01);
    }

    [Fact]
    public void GripsWhereItsClimberStandsPastTheRopesLastAnchorTheSlackTakenUpASlipThereIsHeldWithNoJerk()
    {
        var climb = TwoRopes.ToTheAnchor();
        var stood = TwoRopes.At(climb.Physics.Climber("anna"));

        climb.Physics.Upset("anna", 0);
        climb.Play(400, [Walk("anna", Direction.Stop)]);
        var anna = climb.Physics.Climber("anna");

        Assert.True(Distance(stood, TwoRopes.Anchor) > TwoRopes.HeldWithin - 0.05);
        Assert.Equal(("lower", false), (anna.First, anna.Falling));
        var fall = Assert.Single(anna.Falls);
        // Down the slope past the anchor, as far below it as she stood above it, under 2 m of height,
        // at the few metres a second a slide that long comes to: nothing snaps her back to the anchor.
        Assert.True(anna.Y < TwoRopes.Anchor.Y);
        Assert.True(Distance(TwoRopes.At(anna), TwoRopes.Anchor) <= TwoRopes.HeldWithin + 0.05);
        Assert.True(fall.Drop < 2);
        Assert.True(fall.Speed < 6);
    }

    [Fact]
    public void LetsAClimberStoppedPastTheLastAnchorWalkBackDownWithTheJumarLetGoWhereItIs()
    {
        var climb = TwoRopes.ToTheAnchor();
        var stopped = TwoRopes.At(climb.Physics.Climber("anna"));

        climb.Play(200, [Jumar("anna", false), Walk("anna", Direction.Left)]);
        var anna = climb.Physics.Climber("anna");

        // To the anchor and as far below it again, where the jumar holds her.
        Assert.True(anna.Y < TwoRopes.Anchor.Y);
        Assert.True(Distance(TwoRopes.At(anna), stopped) > 2 * TwoRopes.HeldWithin - 0.1);
        Assert.True(Distance(TwoRopes.At(anna), TwoRopes.Anchor) <= TwoRopes.HeldWithin + 0.01);
        Assert.Equal(("lower", false, HeldBack.Jumar), (anna.First, anna.Moving, anna.HeldBack));
    }

    [Fact]
    public void ShowsWhereEachCarabinerIsOnItsRopeWithinACowstailOfItsClimberForThePicture()
    {
        var climb = new Climb(TestMountain.Calm, TwoRopes.OnTheLine(TwoRopes.Up(15)));
        var unclipped = climb.Physics.Climber("anna");

        climb.Play(200, [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true), Walk("anna", Direction.Right)]);
        var anna = climb.Physics.Climber("anna");
        var rope = climb.Physics.Rope("lower");

        Assert.Equal(((Point?)null, (Point?)null, false), (unclipped.FirstAt, unclipped.SecondAt, unclipped.JumarHeld));
        Assert.True(anna.JumarHeld);
        foreach (var at in new[] { anna.FirstAt, anna.SecondAt })
        {
            var carabiner = at ?? new Point(double.PositiveInfinity, double.PositiveInfinity);
            Assert.True(Distance(TwoRopes.At(anna), carabiner) < TestMountain.Settings.Cowstail + 0.1);
            Assert.True(TwoRopes.FromTheRope(rope, carabiner) < 1e-9);
        }
    }

    [Fact]
    public void GoesOnExactlyFromASaveWithTheJumarHeldThroughJson()
    {
        GameAction[] actions = [Clip("anna", Cowstail.First), Jumar("anna", true), Walk("anna", Direction.Right)];
        var straight = new Climb(TestMountain.Settings, TwoRopes.OnTheLine(TwoRopes.Up(15)), 7);
        straight.Play(400, actions);
        var halfway = new Climb(TestMountain.Settings, TwoRopes.OnTheLine(TwoRopes.Up(15)), 7);
        halfway.Play(200, actions);

        var resumed = new Climb(TestMountain.Settings, halfway.ThroughJson());
        resumed.Play(200);

        Expect.SameJson(straight.Expedition.Save(), resumed.Expedition.Save());
    }
}

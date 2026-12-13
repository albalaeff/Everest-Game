using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

// ladder.test.ts's tests (#414): the slope physics' ladders, and a ladder sliding off its lip.
// LadderTests.cs holds #408's own, the ladder held to today's numbers digest by digest.

/// <summary>What ladder.test.ts's tests share: a ladder across the crevasse, a rope beside it, and a
/// ladder up the wall.</summary>
internal static class Ladders
{
    /// <summary>A ladder across the crevasse of <see cref="TestMountain.Crevasse"/>, from its edge at
    /// x = 20 to the one at x = 23, and a rope beside it from a metre before the one to a metre past
    /// the other.</summary>
    public static readonly LadderLayout Bridge = new("bridge", 20, 83);

    public static readonly RopeLayout Handline = new("handline", 19, 84, 5.2);

    /// <summary>A ladder up the wall of <see cref="TestMountain.Wall"/>, from its foot to its
    /// top.</summary>
    public static readonly LadderLayout UpTheWall = new("wall", 20, 30);

    public static SlopeLayout AtTheCrevasse(double along, IReadOnlyList<RopeLayout>? ropes = null) =>
        TestMountain.Crevasse.Layout([new ClimberLayout("anna", along)], ropes, [Bridge]);

    public static SlopeLayout AtTheWall(double along) =>
        TestMountain.Wall.Layout([new ClimberLayout("anna", along)], [], [UpTheWall]);
}

public class SlopePhysicsLaddersTests
{
    [Fact]
    public void CrossesACrevasseOnALadderAtTheLaddersSpeedAndWalksOnPastIt()
    {
        var climb = new Climb(TestMountain.Calm, Ladders.AtTheCrevasse(19));

        // A second to the edge on flat ground, then two at half a metre a second on the ladder.
        climb.Play(60, [Walk("anna", Direction.Right)]);
        var onIt = climb.Physics.Climber("anna");
        climb.Play(200);
        var past = climb.Physics.Climber("anna");

        Assert.Equal([new Point(20, 0), new Point(23, 0)], climb.Physics.Ladder("bridge"));
        Assert.Equal((0.0, false, "bridge"), (onIt.Y, onIt.Falling, onIt.Ladder));
        Expect.Close(21, onIt.X, 1);
        Assert.Equal((0.0, (string?)null), (past.Y, past.Ladder));
        Assert.Empty(past.Falls);
        Assert.True(past.X > 23);
    }

    [Fact]
    public void CrossesItTheOtherWayToo()
    {
        var climb = new Climb(TestMountain.Calm, Ladders.AtTheCrevasse(88));

        climb.Play(300, [Walk("anna", Direction.Left)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal((0.0, (string?)null), (anna.Y, anna.Ladder));
        Assert.Empty(anna.Falls);
        Assert.True(anna.X < 20);
    }

    [Fact]
    public void LeavesAloneAKeyThatPointsAcrossItUpAndDownOnALadderAcrossACrevasse()
    {
        var climb = new Climb(TestMountain.Calm, Ladders.AtTheCrevasse(20));

        climb.Play(100, [Walk("anna", Direction.Up)]);
        climb.Play(100, [Walk("anna", Direction.Down)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal((20.0, 0.0, (string?)null), (anna.X, anna.Y, anna.Ladder));
    }

    [Fact]
    public void DropsAClimberWhoSlipsOnItIntoTheCrevasseTheLaddersSlipsNotTheGrounds()
    {
        var climb = new Climb(TestMountain.IcyLadders, Ladders.AtTheCrevasse(15));

        climb.Play(400, [Walk("anna", Direction.Right)]);
        climb.Play(400, [Walk("anna", Direction.Stop)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal((-30.0, false, (string?)null), (anna.Y, anna.Falling, anna.Ladder));
        Expect.Close(30, Assert.Single(anna.Falls).Drop, 6);
    }

    [Fact]
    public void HoldsAClimberClippedToTheRopeBesideItWhoSlipsOffItHangingInTheCrevasse()
    {
        var climb = new Climb(TestMountain.Harsh, Ladders.AtTheCrevasse(20, [Ladders.Handline]));
        // Its anchors 5 m apart: hanging, she's on the ellipse they are the foci of.
        var deepest = -Math.Sqrt(3.4 * 3.4 - 2.5 * 2.5);

        climb.Step("anna", Direction.Right, [Clip("anna", Cowstail.Second)]);
        var lowest = 0.0;
        for (var step = 0; step < 400; step += 1)
        {
            climb.Play(1);
            lowest = Math.Min(lowest, climb.Physics.Climber("anna").Y);
        }

        Assert.Equal(("handline", (string?)null), (climb.Physics.Climber("anna").Second, climb.Physics.Climber("anna").Ladder));
        Assert.True(lowest < -1.5);
        Assert.True(lowest > deepest - 0.05);
    }

    [Fact]
    public void ClimbsALadderUpAWallWithUpAndDownAndStepsOffAtItsEnds()
    {
        var climb = new Climb(TestMountain.Calm, Ladders.AtTheWall(18));

        climb.Play(100, [Walk("anna", Direction.Right)]);
        var atTheFoot = climb.Physics.Climber("anna");
        // Ten metres at 0.3 m/s up it, and 0.4 down.
        climb.Play(700, [Walk("anna", Direction.Up)]);
        var atTheTop = climb.Physics.Climber("anna");
        climb.Play(20, [Walk("anna", Direction.Right)]);
        var onTop = climb.Physics.Climber("anna");
        climb.Play(100, [Walk("anna", Direction.Left)]);
        var backAtTheEdge = climb.Physics.Climber("anna");
        climb.Play(600, [Walk("anna", Direction.Down)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal((20.0, 0.0, (string?)null), (atTheFoot.X, atTheFoot.Y, atTheFoot.Ladder));
        Assert.Equal((20.0, 10.0, (string?)null), (atTheTop.X, atTheTop.Y, atTheTop.Ladder));
        Expect.Close(21, onTop.X, 9);
        Assert.Equal((20.0, 10.0, (string?)null), (backAtTheEdge.X, backAtTheEdge.Y, backAtTheEdge.Ladder));
        Assert.Empty(backAtTheEdge.Falls);
        Assert.Equal((20.0, 0.0, (string?)null), (anna.X, anna.Y, anna.Ladder));
        Assert.Empty(anna.Falls);
    }

    [Fact]
    public void GoesUpAWallAtTheLaddersSpeedForItsSteepness()
    {
        var climb = new Climb(TestMountain.Calm, Ladders.AtTheWall(20));

        climb.Play(100, [Walk("anna", Direction.Up)]);

        Assert.Equal((20.0, "wall"), (climb.Physics.Climber("anna").X, climb.Physics.Climber("anna").Ladder));
        Expect.Close(1.5, climb.Physics.Climber("anna").Y, 9);
    }

    [Fact]
    public void GoesOnExactlyFromASaveOnALadderThroughJson()
    {
        var straight = new Climb(TestMountain.Settings, Ladders.AtTheCrevasse(19), 3);
        straight.Play(260, [Walk("anna", Direction.Right)]);
        var halfway = new Climb(TestMountain.Settings, Ladders.AtTheCrevasse(19), 3);
        halfway.Play(60, [Walk("anna", Direction.Right)]);

        var resumed = new Climb(TestMountain.Settings, halfway.ThroughJson());
        resumed.Play(200);

        Assert.Equal("bridge", halfway.Physics.Climber("anna").Ladder);
        Expect.SameJson(straight.Expedition.Save(), resumed.Expedition.Save());
    }

    [Fact]
    public void RefusesALadderOffTheGroundOfNoLengthOrWithItsEndsTheWrongWayRound()
    {
        void Laid(LadderLayout ladder) =>
            SlopePhysics.StartState(TestMountain.Crevasse.Layout([new ClimberLayout("anna", 1)], [], [ladder]));

        Assert.ThrowsAny<ArgumentException>(() => Laid(Ladders.Bridge with { To = 1000 }));
        Assert.ThrowsAny<ArgumentException>(() => Laid(Ladders.Bridge with { To = 20 }));
        Assert.ThrowsAny<ArgumentException>(() => Laid(Ladders.Bridge with { From = 83, To = 20 }));
    }
}

public class LadderSlidingOffItsLipTests
{
    private static Ladder Bridge() => new(Ladders.Bridge, TestMountain.Crevasse.Terrain);

    [Fact]
    public void SlidesOnlyAcrossACrevasseWholeThenItCreaksTheEndSaidTornFreeAndASaveKeepsThatItSlid()
    {
        var ladder = Bridge();
        ladder.SlideOff(5, LadderEnd.Finish);
        var wall = new Ladder(Ladders.UpTheWall, TestMountain.Wall.Terrain);
        wall.SlideOff(5, LadderEnd.Start);

        Assert.Equal((LadderCondition.Creaking, LadderEnd.Finish, true), (ladder.Condition, ladder.Torn, ladder.Slipped));
        Assert.False(ladder.Slidable);
        var save = ladder.Save();
        Assert.Equal((5, LadderEnd.Finish, true), (save.Creaking, save.Free, save.Slid));
        Assert.True(new Ladder(ladder.Save(), TestMountain.Crevasse.Terrain).Slipped);
        Assert.Equal((LadderCondition.Whole, false, false), (wall.Condition, wall.Slipped, wall.Slidable));
    }

    [Fact]
    public void FallsWhenItHasCreakedItsTimeAndForgetsItSlidOnceItsHauledBackAcross()
    {
        var ladder = Bridge();
        ladder.SlideOff(5, LadderEnd.Start);
        // Creaking, a second slide changes nothing.
        ladder.SlideOff(6, LadderEnd.Finish);

        Assert.False(ladder.Snap(7, 3));
        Assert.True(ladder.Snap(8, 3));
        Assert.Equal((LadderCondition.Broken, LadderEnd.Start, true), (ladder.Condition, ladder.Torn, ladder.Slipped));
        ladder.Raise(1);
        Assert.Equal(
            (LadderCondition.Whole, (LadderEnd?)null, false, true),
            (ladder.Condition, ladder.Torn, ladder.Slipped, ladder.Slidable));
        Expect.SameJson(Ladders.Bridge, ladder.Save());
    }
}

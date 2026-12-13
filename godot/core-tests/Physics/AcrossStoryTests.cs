using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>What across.story.test.ts's stories share: the ground, and a rescuer's gear.</summary>
internal static class OffTheTrail
{
    public static readonly SlopeSettings Calm = TestMountain.Calm;

    /// <summary>Anna alone on <see cref="TestMountain.Flat"/>, <paramref name="along"/> it, a fixed
    /// rope along it from 5 m to 60 if asked.</summary>
    public static SlopeLayout OnTheFlat(double along, bool roped = false) =>
        TestMountain.Flat.Layout([new ClimberLayout("anna", along)], roped ? [new RopeLayout("fixed", 5, 60, 56)] : []);

    /// <summary>Anna on the flat before <see cref="TestMountain.Wall"/>'s wall, 10 m high at 20 m
    /// along the ground, with a ladder up it and two tools in her pack.</summary>
    public static SlopeLayout AtTheWall(double along, bool ladder) =>
        TestMountain.Wall.Layout(
            [new ClimberLayout("anna", along, Gear: new Gear(true, 2))],
            [],
            ladder ? [new LadderLayout("ladder", 20, 30)] : []);

    /// <summary>The jumar and the axe, and the kits a rescuer carries.</summary>
    public static readonly Gear Rescuer = new(true, 1, FirstAid: true, RescueKit: true);
}

/// <summary>
/// Free movement in the shared simulation (#338): a climber's place across the glacier is the
/// physics', as their place along the ground is, so every player in a room sees them there, and a
/// save keeps it. The player's game says how far the glacier is clear; the physics walks them
/// there at their own pace, and keeps the route's ladders, faces, ropes and tents on the trail.
/// </summary>
public class WalkingAcrossTheGlacierTests
{
    private static readonly SlopeSettings Calm = OffTheTrail.Calm;

    [Fact]
    public void WalksAcrossAtThePaceOfTheLevelAsFarAsTheGlacierIsClearAndStaysThere()
    {
        var climb = new Climb(Calm, OffTheTrail.OnTheFlat(10));
        climb.Play(Steps(1), [Across("anna", 1, 3)]);
        var afterASecond = climb.Physics.Climber("anna");
        climb.Play(Steps(5));
        var there = climb.Physics.Climber("anna");

        Assert.Equal(10, afterASecond.X);
        Assert.True(afterASecond.OnTrail);
        Assert.Equal(1, afterASecond.Across);
        Assert.True(afterASecond.Moving);
        Expect.Close(1, afterASecond.Side, 9);
        Assert.Equal(10, there.X);
        Assert.Equal(3, there.Side);
        Assert.False(there.OnTrail);
        Assert.Equal(0, there.Across);
        Assert.False(there.Moving);
    }

    [Fact]
    public void GoesTheWayAWalkAlongAndOneAcrossMakeTogetherSharingThePaceBetweenThem()
    {
        var climb = new Climb(Calm, OffTheTrail.OnTheFlat(10));
        climb.Play(Steps(1), [Walk("anna", Direction.Right), Across("anna", 0.6, 50)]);
        var anna = climb.Physics.Climber("anna");

        Expect.Close(10.8, anna.X, 9);
        Expect.Close(0.6, anna.Side, 9);
    }

    [Fact]
    public void StopsAtAShareOfNoughtAtATurnToFaceOutOfTheSlopeAndOnceLetGo()
    {
        var stopped = new Climb(Calm, OffTheTrail.OnTheFlat(10));
        var turned = new Climb(Calm, OffTheTrail.OnTheFlat(10));
        stopped.Play(Steps(1), [Across("anna", -1, -5)]);
        turned.Play(Steps(1), [Across("anna", -1, -5)]);
        stopped.Play(Steps(2), [Across("anna", 0, 0)]);
        turned.Play(Steps(2), [new Turn("anna", Toward.Viewer)]);

        foreach (var climb in new[] { stopped, turned })
        {
            var anna = climb.Physics.Climber("anna");
            Assert.Equal(0, anna.Across);
            Assert.False(anna.Moving);
            Expect.Close(-1, anna.Side, 9);
        }
    }

    [Fact]
    public void GoesNoFurtherThanTheValleysWalls()
    {
        var climb = new Climb(Calm, OffTheTrail.OnTheFlat(10));
        climb.Play(Steps(Slope.Valley + 10), [Across("anna", 1, 1000)]);

        Assert.Equal(Slope.Valley, climb.Physics.Climber("anna").Side);
    }

    [Fact]
    public void IsHeldWithinACowstailsReachOfTheRopeItsClippedToAndGoesOnUnclipped()
    {
        var climb = new Climb(Calm, OffTheTrail.OnTheFlat(10, roped: true));
        climb.Play(1, [Clip("anna", Cowstail.Second)]);
        climb.Play(Steps(5), [Across("anna", 1, 5)]);
        var right = climb.Physics.Climber("anna");
        climb.Play(Steps(5), [Across("anna", -1, -5)]);
        var left = climb.Physics.Climber("anna");
        climb.Play(Steps(6), [Unclip("anna", Cowstail.Second), Across("anna", -1, -5)]);
        var free = climb.Physics.Climber("anna");
        climb.Play(1, [Clip("anna", Cowstail.Second)]);

        var cowstail = Calm.Cowstail;
        Expect.Close(Slope.RopeSide + cowstail, right.Side, 9);
        Assert.Equal(HeldBack.Cowstail, right.HeldBack);
        Assert.Equal("fixed", right.Second);
        Expect.Close(Slope.RopeSide - cowstail, left.Side, 9);
        Assert.Equal(-5, free.Side);
        Assert.Null(free.Second);
        Assert.Null(free.HeldBack);
        // Out of a cowstail's reach of it, no rope takes a clip.
        Assert.Null(climb.Physics.Climber("anna").Second);
        Assert.Null(climb.Physics.RopeWithin("anna"));
    }

    [Fact]
    public void KeepsWhereTheyStandAcrossTheGlacierAndTheirWalkAcrossItThroughASave()
    {
        var climb = new Climb(Calm, OffTheTrail.OnTheFlat(10));
        climb.Play(Steps(1), [Across("anna", 1, 4)]);
        var resumed = new Climb(Calm, climb.Expedition.Save());
        climb.Play(Steps(1));
        resumed.Play(Steps(1));

        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Expect.Close(2, climb.Physics.Climber("anna").Side, 9);
    }
}

public class OffTheTrailTests
{
    private static readonly SlopeSettings Calm = OffTheTrail.Calm;

    [Fact]
    public void TakesNoLadderTheyreOnTheTrailsMiddleWhichTakesWhoeverStepsOnFromBesideItOntoIt()
    {
        var off = new Climb(Calm, OffTheTrail.AtTheWall(15, true));
        var beside = new Climb(Calm, OffTheTrail.AtTheWall(15, true));
        off.Play(Steps(3), [Across("anna", 1, 3)]);
        beside.Play(Steps(1), [Across("anna", 1, 1)]);
        off.Play(Steps(8), [Walk("anna", Direction.Right)]);
        beside.Play(Steps(6), [Walk("anna", Direction.Right)]);
        beside.Play(Steps(1), [Walk("anna", Direction.Up)]);

        var offAnna = off.Physics.Climber("anna");
        Assert.Equal(20, offAnna.X);
        Assert.Equal(0, offAnna.Y);
        Assert.Null(offAnna.Ladder);
        Assert.Equal(3, offAnna.Side);
        var besideAnna = beside.Physics.Climber("anna");
        Assert.Equal("ladder", besideAnna.Ladder);
        Assert.Equal(0, besideAnna.Side);
    }

    [Fact]
    public void StopsAtAnEdgeWhereOnTheTrailAStepWouldGoOffIt()
    {
        var off = new Climb(Calm, TestMountain.Crevasse.Layout([new ClimberLayout("anna", 15)]));
        var on = new Climb(Calm, TestMountain.Crevasse.Layout([new ClimberLayout("anna", 15)]));
        off.Play(Steps(3), [Across("anna", -1, -3)]);
        off.Play(Steps(8), [Walk("anna", Direction.Right)]);
        on.Play(Steps(8), [Walk("anna", Direction.Right)]);

        var anna = off.Physics.Climber("anna");
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
        Assert.False(anna.Falling);
        Assert.Empty(anna.Falls);
        Assert.Single(on.Physics.Climber("anna").Falls);
    }

    [Fact]
    public void SwingsNoToolAtAFaceOfIceTheRoutesFacesAreOnTheTrail()
    {
        var off = new Climb(Calm, OffTheTrail.AtTheWall(18, false));
        off.Play(Steps(2), [Across("anna", 1, 2)]);
        off.Play(Steps(5), [Walk("anna", Direction.Right)]);
        off.Play(1, [Swing("anna", 20, 2)]);

        var anna = off.Physics.Climber("anna");
        Assert.Equal(20, anna.X);
        Assert.False(anna.OnIce);
        Assert.Empty(anna.Picks);
    }
}

public class ACasualtyAcrossTheGlacierTests
{
    private static readonly SlopeSettings Calm = OffTheTrail.Calm;

    /// <summary>Anna down with a broken leg, 4 m off the trail; Boris on its middle, level with her,
    /// with a rescuer's kits, holding the haul.</summary>
    private static Climb DownOffTheTrail()
    {
        var climb = new Climb(
            Calm,
            TestMountain.Flat.Layout([new ClimberLayout("anna", 20), new ClimberLayout("boris", 19.5, Gear: OffTheTrail.Rescuer)]));
        climb.Play(Steps(4), [Across("anna", 1, 4)]);
        climb.Physics.Injure("anna", InjuryPart.Leg, InjuryKind.Fracture, 1);
        climb.Play(Steps(2), [Haul("boris", true)]);
        return climb;
    }

    [Fact]
    public void IsTreatedOnlyByARescuerWhoComesAcrossToWhereTheyLie()
    {
        var climb = DownOffTheTrail();
        var fromTheTrail = climb.Physics.Climber("boris");
        climb.Play(Steps(3.5), [Haul("boris", false), Across("boris", 1, 3.5)]);
        climb.Play(Steps(3.2), [Haul("boris", true)]);

        Assert.Null(fromTheTrail.Helping);
        var injury = Assert.Single(climb.Physics.Climber("anna").Injuries);
        Assert.True(injury.Splinted);
    }

    [Fact]
    public void GoesWhereTheRescuerGoesOnTheirBackAcrossTheGlacierTooAndIsSetDownThere()
    {
        var climb = DownOffTheTrail();
        climb.Play(Steps(3.5), [Haul("boris", false), Across("boris", 1, 3.5)]);
        climb.Play(Steps(4.3), [Haul("boris", true)]);
        var lifted = climb.Physics.Climber("anna");
        // At the carry's half of Boris's stride: 3.5 m in 7 s.
        climb.Play(Steps(7.5), [Haul("boris", false), Across("boris", -1, 0)]);
        var carried = climb.Physics.Climber("anna");
        climb.Play(Steps(1.1), [Haul("boris", true)]);
        climb.Play(1, [Haul("boris", false)]);

        Assert.Equal("boris", lifted.CarriedBy);
        Assert.Equal(3.5, lifted.Side);
        Assert.False(lifted.OnTrail);
        Assert.Equal("boris", carried.CarriedBy);
        Assert.Equal(0, carried.Side);
        Assert.True(carried.OnTrail);
        var anna = climb.Physics.Climber("anna");
        Assert.Null(anna.CarriedBy);
        Assert.True(anna.Down);
        Assert.Equal(0, anna.Side);
    }
}

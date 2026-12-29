using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

/// <summary>What slope-physics.test.ts's tests share: a fixed rope up the slope, and a climber
/// alone.</summary>
internal static class OnTheSlope
{
    /// <summary>A rope on the 40° slope of <see cref="TestMountain.Slope"/>, from 10 m up it to 30 m
    /// up, a metre slack.</summary>
    public static readonly RopeLayout Fixed = new("fixed", TestMountain.UpTheSlope(10), TestMountain.UpTheSlope(30), 21);

    /// <summary>Its lower anchor, and the top one.</summary>
    public static readonly Point Lower = TestMountain.Slope.Terrain.Point(Fixed.From);

    public static readonly Point Upper = TestMountain.Slope.Terrain.Point(Fixed.To);

    /// <summary>Slipping on it, a clipped climber goes no further than half the slack and a
    /// cowstail.</summary>
    public static readonly double HeldWithin = 0.5 + TestMountain.Settings.Cowstail;

    /// <summary>The second cowstail's carabiner, which slides: the first's jumar is
    /// fixed-ropes.test.ts's.</summary>
    public static GameAction ClipOn(string climber) => Climb.Clip(climber, Cowstail.Second);

    public static GameAction UnclipOff(string climber) => Climb.Unclip(climber, Cowstail.Second);

    public static SlopeLayout Alone(TestMountain mountain, double along, IReadOnlyList<RopeLayout>? ropes = null) =>
        mountain.Layout([new ClimberLayout("anna", along)], ropes);

    /// <summary>The crevasse of <see cref="TestMountain.Crevasse"/>, from its edge 20 m along the
    /// ground to the other.</summary>
    public static readonly LadderLayout Bridge = new("bridge", 20, 83);
}

public class SlopePhysicsWalkingTests
{
    [Fact]
    public void WalksAlongTheGroundUntilToldToStopAtTheSpeedForItsSteepness()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));

        climb.Play(20, [Walk("anna", Direction.Right)]);
        var afterOneSecond = climb.Physics.Climber("anna");
        climb.Play(100, [Walk("anna", Direction.Stop)]);

        Expect.Close(11, afterOneSecond.X, 9);
        Assert.Equal(afterOneSecond.X, climb.Physics.Climber("anna").X);
        Assert.Equal(0, climb.Physics.Climber("anna").Y);
    }

    [Fact]
    public void ClimbsASteepSlopeSlowerThanItWalksTheFlatAndComesDownItFaster()
    {
        var start = TestMountain.UpTheSlope(20);
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, start));
        var from = Seen(climb);

        climb.Play(200, [Walk("anna", Direction.Right)]);
        var up = Distance(from, Seen(climb));
        var top = Seen(climb);
        climb.Play(200, [Walk("anna", Direction.Left)]);
        var down = Distance(top, Seen(climb));

        Assert.True(up > 1);
        Assert.True(up < 10);
        Assert.True(down > up);
    }

    [Fact]
    public void GoesNoFurtherThanTheEndsOfItsGround()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 99));

        climb.Play(100, [Walk("anna", Direction.Right)]);
        var end = climb.Physics.Climber("anna");
        climb.Play(2100, [Walk("anna", Direction.Left)]);

        Assert.Equal(100, end.X);
        Assert.Equal(0, climb.Physics.Climber("anna").X);
    }

    [Fact]
    public void CantWalkUpAWall()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Crevasse, 51.5));

        climb.Play(100, [Walk("anna", Direction.Left)]);

        var anna = climb.Physics.Climber("anna");
        Assert.Equal((20.0, -30.0, false), (anna.X, anna.Y, anna.Falling));
    }

    [Fact]
    public void LeavesUpAndDownToLaddersAndRopesAndADiagonalWalksItsWay()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));

        climb.Play(20, [Walk("anna", Direction.Up)]);
        var afterUp = climb.Physics.Climber("anna").X;
        climb.Play(20, [Walk("anna", Direction.DownLeft)]);

        Assert.Equal(10, afterUp);
        Expect.Close(9, climb.Physics.Climber("anna").X, 9);
    }

    [Fact]
    public void HearsOnlyWhatsItsOwnThePaceTheOxygenAndTheRadioChangeNothingHere()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        var before = climb.Physics.Climber("anna");

        climb.Play(20,
        [
            new Pace("anna", Gait.Faster),
            new Oxygen("anna", FlowChange.Up),
            new Radio("anna", RadioChannel.Guide, "ok"),
        ]);

        Expect.SameJson(before, climb.Physics.Climber("anna"));
    }

    [Fact]
    public void RefusesAnActionForAClimberWhoIsntOnItsSlope()
    {
        var start = SlopePhysics.StartState(OnTheSlope.Alone(TestMountain.Flat, 10));
        var scenario = new Scenario(1, ["anna", "boris"], new Dictionary<string, System.Text.Json.JsonElement>
        {
            [SlopePhysics.RuleName] = start,
        });
        var expedition = Expedition.Start(scenario, [new SlopePhysics(TestMountain.Calm)]);

        Assert.ThrowsAny<ArgumentException>(() => expedition.Advance([Walk("boris", Direction.Right)]));
    }

    internal static Point Seen(Climb climb, string id = "anna")
    {
        var view = climb.Physics.Climber(id);
        return new Point(view.X, view.Y);
    }
}

public class SlopePhysicsTurnTests
{
    private static GameAction TurnAround(string climber) => new Turn(climber, Toward.Viewer);

    [Fact]
    public void FacesUpTheRouteToBeginWithAndTheWayLastWalkedAfter()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        Assert.Equal((1, false), Facing(climb));

        climb.Play(20, [Walk("anna", Direction.Left)]);
        Assert.Equal((-1, false), Facing(climb));
        climb.Play(20, [Walk("anna", Direction.Stop)]);
        Assert.Equal(-1, climb.Physics.Climber("anna").Facing);
        climb.Play(20, [Walk("anna", Direction.UpRight)]);
        Assert.Equal(1, climb.Physics.Climber("anna").Facing);
    }

    [Fact]
    public void TurnsAClimberOnTheirFeetToFaceTheViewerStandingAndKeepsTheWayTheyFaced()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        climb.Play(20, [Walk("anna", Direction.Right)]);
        var walking = climb.Physics.Climber("anna");

        climb.Play(20, [TurnAround("anna")]);
        var turned = climb.Physics.Climber("anna");

        Assert.Equal((true, 1, Direction.Stop, false), (turned.TowardViewer, turned.Facing, turned.Walking, turned.Moving));
        Expect.Close(walking.X, turned.X, 1);
        climb.Play(20);
        Assert.Equal(turned.X, climb.Physics.Climber("anna").X);
    }

    [Fact]
    public void TurnsThemSideOnAgainWithTheNextWalkTheWayItPointsAndTheyWalk()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        climb.Play(5, [TurnAround("anna")]);
        var from = climb.Physics.Climber("anna").X;

        climb.Play(20, [Walk("anna", Direction.Left)]);

        Assert.Equal((-1, false), Facing(climb));
        Assert.True(climb.Physics.Climber("anna").X < from - 0.5);
    }

    [Fact]
    public void StaysTurnedThroughAStopAClipAndAHeldJumarOnlyAWalkTurnsThemBack()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        climb.Play(5, [TurnAround("anna")]);

        climb.Play(5, [Walk("anna", Direction.Stop), OnTheSlope.ClipOn("anna"), Jumar("anna", true)]);

        Assert.True(climb.Physics.Climber("anna").TowardViewer);
    }

    [Fact]
    public void TurnsNobodyOnALadderNorFallingThereAClimberFacesWhatHoldsThem()
    {
        var onLadder = new Climb(
            TestMountain.Calm,
            TestMountain.Crevasse.Layout([new ClimberLayout("anna", 19)], [], [OnTheSlope.Bridge]));
        onLadder.Play(80, [Walk("anna", Direction.Right)]);
        Assert.Equal("bridge", onLadder.Physics.Climber("anna").Ladder);
        onLadder.Play(5, [TurnAround("anna")]);
        Assert.False(onLadder.Physics.Climber("anna").TowardViewer);
        Assert.Equal("bridge", onLadder.Physics.Climber("anna").Ladder);

        var falling = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20)));
        falling.Physics.Knock("anna", falling.Expedition.Step);
        falling.Play(2, [TurnAround("anna")]);
        Assert.False(falling.Physics.Climber("anna").TowardViewer);
    }

    [Fact]
    public void IsKnockedOutOfTheTurnByAFall()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20)));
        climb.Play(5, [TurnAround("anna")]);

        climb.Physics.Knock("anna", climb.Expedition.Step);

        Assert.False(climb.Physics.Climber("anna").TowardViewer);
        Assert.True(climb.Physics.Climber("anna").Falling);
    }

    [Fact]
    public void GoesOnFromASaveTurnedAsTheyWereFacingTheWayTheyFaced()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        climb.Play(20, [Walk("anna", Direction.Left)]);
        climb.Play(5, [TurnAround("anna")]);

        var resumed = new Climb(TestMountain.Calm, climb.ThroughJson());

        Assert.Equal((-1, true), Facing(resumed));
        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
    }

    private static (int, bool) Facing(Climb climb)
    {
        var view = climb.Physics.Climber("anna");
        return (view.Facing, view.TowardViewer);
    }
}

public class SlopePhysicsStrideTests
{
    [Fact]
    public void WalksAClimberAtTheirStridesShareOfTheSpeedAndNotAtAllAtNought()
    {
        var layout = TestMountain.Flat.Layout([new ClimberLayout("anna", 10), new ClimberLayout("boris", 50)]);
        var climb = new Climb(TestMountain.Calm, layout);

        climb.Physics.Stride("anna", 0.5);
        climb.Physics.Stride("boris", 0);
        climb.Play(20, [Walk("anna", Direction.Right), Walk("boris", Direction.Right)]);

        Expect.Close(10.5, climb.Physics.Climber("anna").X, 9);
        Assert.Equal((50.0, false), (climb.Physics.Climber("boris").X, climb.Physics.Climber("boris").Moving));
    }

    [Fact]
    public void ClimbsALadderAtTheStridesShareOfTheLaddersSpeed()
    {
        var climb = new Climb(
            TestMountain.Calm,
            TestMountain.Crevasse.Layout([new ClimberLayout("anna", 20)], [], [OnTheSlope.Bridge]));

        climb.Physics.Stride("anna", 0.5);
        climb.Play(40, [Walk("anna", Direction.Right)]);

        var anna = climb.Physics.Climber("anna");
        Assert.Equal(("bridge", 0.0), (anna.Ladder, anna.Y));
        Expect.Close(20.5, anna.X, 6);
    }

    [Fact]
    public void SaysWhetherAClimberTookAStepNotStandingHeldBackByTheGroundOrFalling()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Crevasse, 51.5));
        var standing = climb.Physics.Climber("anna").Moving;

        climb.Play(1, [Walk("anna", Direction.Left)]);
        var walking = climb.Physics.Climber("anna").Moving;
        climb.Play(100);
        var atTheWall = climb.Physics.Climber("anna");

        Assert.Equal((false, true), (standing, walking));
        Assert.Equal((20.0, false), (atTheWall.X, atTheWall.Moving));
    }

    [Fact]
    public void SlipsAsOftenAMetreAtAShorterStrideAStepsChanceIsItsMetres()
    {
        // One slip in twenty metres; on this gentle slope, a slip is over at once.
        var slippery = TestMountain.Calm with { SlipChance = [new(0, 0.05)] };
        // The slips of 30 climbers, each on a seed of their own, over 20 m at `stride`.
        int Slips(double stride)
        {
            var count = 0;
            for (var seed = 1; seed <= 30; seed += 1)
            {
                var climb = new Climb(slippery, OnTheSlope.Alone(TestMountain.Gentle, 50), seed);
                climb.Physics.Stride("anna", stride);
                climb.Play(1, [Walk("anna", Direction.Right)]);
                for (var step = 0; step < 4000 && climb.Physics.Along("anna") < 70; step += 1)
                {
                    climb.Play(1);
                }
                Expect.Close(0.05, climb.Physics.Climber("anna").SlipChance, 9);
                count += climb.Physics.Climber("anna").Falls.Count;
            }
            return count;
        }

        var whole = Slips(1);
        var half = Slips(0.5);
        // About one each, at either speed.
        Assert.True(whole > 15);
        Assert.True(whole < 50);
        Assert.True(half > whole * 0.6);
        Assert.True(half < whole / 0.6);
    }

    [Fact]
    public void DrawsNothingForAClimberWhoCantMove()
    {
        var still = new Climb(TestMountain.Harsh, OnTheSlope.Alone(TestMountain.Gentle, 50));
        var spent = new Climb(TestMountain.Harsh, OnTheSlope.Alone(TestMountain.Gentle, 50));

        spent.Physics.Stride("anna", 0);
        still.Play(20);
        spent.Play(20, [Walk("anna", Direction.Right)]);

        Assert.Equal(still.Physics.Climber("anna").X, spent.Physics.Climber("anna").X);
        Assert.Empty(spent.Physics.Climber("anna").Falls);
        Assert.Equal(still.Expedition.Save().Random, spent.Expedition.Save().Random);
    }

    [Fact]
    public void KeepsTheStrideInASaveAndRefusesOneBelowNought()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        climb.Physics.Stride("anna", 0.5);
        var resumed = new Climb(TestMountain.Calm, climb.ThroughJson());

        resumed.Play(20, [Walk("anna", Direction.Right)]);

        Expect.Close(10.5, resumed.Physics.Climber("anna").X, 9);
        Assert.ThrowsAny<ArgumentException>(() => climb.Physics.Stride("anna", -0.5));
    }
}

public class SlopePhysicsStepCostTests
{
    [Fact]
    public void GoesUpAsFastAsTheStridesPowerBuysOverTheEnergyEachMetreTakes()
    {
        var start = TestMountain.UpTheSlope(20);
        var layout = TestMountain.Slope.Layout([new ClimberLayout("anna", start), new ClimberLayout("boris", start)]);
        var climb = new Climb(TestMountain.Calm, layout);
        var from = SlopePhysicsWalkingTests.Seen(climb);

        climb.Physics.Stride("boris", 0.5);
        climb.Play(20, [Walk("anna", Direction.Right), Walk("boris", Direction.Right)]);

        var strong = Distance(from, SlopePhysicsWalkingTests.Seen(climb));
        Assert.True(strong > 0.1);
        Assert.True(strong < 0.5);
        Expect.Close(strong / 2, Distance(from, SlopePhysicsWalkingTests.Seen(climb, "boris")), 9);
        Assert.Equal(1, climb.Physics.Climber("anna").Exertion);
        Assert.Equal(1, climb.Physics.Climber("boris").Exertion);
    }

    [Fact]
    public void CostsEachMetreOfHeightTheSamePastTheSteepestGradientMeasured()
    {
        // 21 m up over 20, about 46°, then 4 up over 3, about 53°: both past the test's 45°.
        var steep = TestMountain.Steep.Layout([new ClimberLayout("anna", 1), new ClimberLayout("boris", 30)]);
        var climb = new Climb(TestMountain.Calm, steep);
        var before = new[] { "anna", "boris" }.Select(id => climb.Physics.Climber(id).Y).ToArray();

        climb.Play(20, [Walk("anna", Direction.Right), Walk("boris", Direction.Right)]);

        var lower = climb.Physics.Climber("anna").Y - before[0];
        var upper = climb.Physics.Climber("boris").Y - before[1];
        Assert.True(lower > 0.1);
        Expect.Close(lower, upper, 9);
    }

    [Fact]
    public void WalksTheFlatNoFasterThanTheFastestWalkHoweverStrongItTakesLessOfTheirPower()
    {
        var layout = TestMountain.Flat.Layout([new ClimberLayout("anna", 10), new ClimberLayout("boris", 50)]);
        var climb = new Climb(TestMountain.Calm, layout);

        climb.Physics.Stride("boris", 2);
        climb.Play(20, [Walk("anna", Direction.Right), Walk("boris", Direction.Right)]);

        Assert.Equal(1, climb.Physics.Climber("anna").Exertion);
        Expect.Close(11, climb.Physics.Climber("anna").X, 9);
        Assert.Equal(0.5, climb.Physics.Climber("boris").Exertion);
        Expect.Close(51, climb.Physics.Climber("boris").X, 9);
    }

    [Fact]
    public void ComesDownAGentleSlopeFasterThanItGoesUpOnLessOfItsPower()
    {
        var layout = TestMountain.Gentle.Layout([new ClimberLayout("anna", 50), new ClimberLayout("boris", 50)]);
        var climb = new Climb(TestMountain.Calm, layout);
        var from = SlopePhysicsWalkingTests.Seen(climb);

        climb.Play(20, [Walk("anna", Direction.Left), Walk("boris", Direction.Right)]);
        var down = climb.Physics.Climber("anna");
        var up = climb.Physics.Climber("boris");

        Assert.True(Distance(from, new Point(down.X, down.Y)) > Distance(from, new Point(up.X, up.Y)));
        Assert.True(down.Exertion > 0.5);
        Assert.True(down.Exertion < 1);
        Assert.Equal(1, up.Exertion);
    }

    [Fact]
    public void TakesNothingOfAClimberStandingAndAllOfTheirStrideOnALadder()
    {
        var climb = new Climb(
            TestMountain.Calm,
            TestMountain.Crevasse.Layout([new ClimberLayout("anna", 20)], [], [OnTheSlope.Bridge]));
        var standing = climb.Physics.Climber("anna").Exertion;

        climb.Physics.Stride("anna", 2);
        climb.Play(20, [Walk("anna", Direction.Right)]);

        Assert.Equal(0, standing);
        Assert.Equal(("bridge", 1.0), (climb.Physics.Climber("anna").Ladder, climb.Physics.Climber("anna").Exertion));
    }

    [Fact]
    public void KeepsHowHardTheLastStepWasInASave()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Gentle, 50));
        climb.Play(1, [Walk("anna", Direction.Left)]);
        var resumed = new Climb(TestMountain.Calm, climb.ThroughJson());

        Assert.Equal(climb.Physics.Climber("anna").Exertion, resumed.Physics.Climber("anna").Exertion);
        Assert.True(resumed.Physics.Climber("anna").Exertion < 1);
    }
}

public class SlopePhysicsTechniqueTests
{
    /// <summary>Anna at the edge of the crevasse, at the foot of a ladder across it, with this
    /// technique.</summary>
    private static SlopeLayout AtTheLadder(double technique) =>
        TestMountain.Crevasse.Layout([new ClimberLayout("anna", 20, technique)], [], [OnTheSlope.Bridge]);

    [Fact]
    public void GoesAtTheClimbersTechniquesShareOfTheSpeedOnALadderAndOnTheGroundClippedOrNot()
    {
        var ladder = new Climb(TestMountain.Calm, AtTheLadder(0.5));
        var start = TestMountain.UpTheSlope(15);
        var layout = TestMountain.Slope.Layout(
            [new ClimberLayout("anna", start, 0.5), new ClimberLayout("boris", start), new ClimberLayout("vera", start, 0.5)],
            [OnTheSlope.Fixed]);
        var slope = new Climb(TestMountain.Calm, layout);
        var from = SlopePhysicsWalkingTests.Seen(slope);

        ladder.Play(40, [Walk("anna", Direction.Right)]);
        slope.Play(1, [OnTheSlope.ClipOn("anna"), OnTheSlope.ClipOn("boris")]);
        slope.Play(100, [.. new[] { "anna", "boris", "vera" }.Select(id => Walk(id, Direction.Right))]);

        Expect.Close(20.5, ladder.Physics.Climber("anna").X, 6);
        var (clipped, usual, unclipped) = (
            Distance(from, SlopePhysicsWalkingTests.Seen(slope, "anna")),
            Distance(from, SlopePhysicsWalkingTests.Seen(slope, "boris")),
            Distance(from, SlopePhysicsWalkingTests.Seen(slope, "vera")));
        Assert.True(usual > 2);
        Expect.Close(usual / 2, clipped, 6);
        Expect.Close(usual / 2, unclipped, 6);
    }

    [Fact]
    public void SlipsAtTheSameChanceAMetreAtALesserTechniqueSlowerOnALadderNoSurer()
    {
        var rungs = TestMountain.Calm with { LadderSlipChance = [new(0, 0.002)] };
        double Chance(double technique)
        {
            var climb = new Climb(rungs, AtTheLadder(technique));
            climb.Play(10, [Walk("anna", Direction.Right)]);
            return climb.Physics.Climber("anna").SlipChance;
        }

        Expect.Close(0.002, Chance(1), 9);
        Expect.Close(0.002, Chance(0.5), 9);
    }

    [Fact]
    public void KeepsTheTechniqueInASaveAndRefusesOneOfNoughtOrLess()
    {
        var climb = new Climb(TestMountain.Calm, AtTheLadder(0.5));
        var resumed = new Climb(TestMountain.Calm, climb.ThroughJson());

        resumed.Play(40, [Walk("anna", Direction.Right)]);

        Expect.Close(20.5, resumed.Physics.Climber("anna").X, 6);
        var none = TestMountain.Flat.Layout([new ClimberLayout("anna", 10, 0)]);
        Assert.ThrowsAny<ArgumentException>(() => SlopePhysics.StartState(none));
    }
}

public class SlopePhysicsSlipsAndFallsTests
{
    [Fact]
    public void NeverSlipsWhereTheSlipChanceIsNought()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(5)));

        climb.Play(600, [Walk("anna", Direction.Right)]);

        Assert.Empty(climb.Physics.Climber("anna").Falls);
    }

    [Fact]
    public void MakesASlipOnSteepGroundAFallDownToWhereTheGroundEases()
    {
        var climb = new Climb(TestMountain.Harsh, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20)));
        var start = climb.Physics.Climber("anna");

        climb.Step("anna", Direction.Right);
        climb.Play(400);
        var anna = climb.Physics.Climber("anna");

        Assert.False(anna.Falling);
        Expect.Close(0, anna.Y, 6);
        Assert.True(anna.X < 40);
        var fall = Assert.Single(anna.Falls);
        Assert.Equal(0, fall.Step);
        Expect.Close(start.Y, fall.Drop, 1);
        Assert.True(fall.Speed > 5);
    }

    [Fact]
    public void MakesASlipWhereFrictionHoldsNoFallTheClimberIsOnTheirFeetAtOnce()
    {
        var climb = new Climb(TestMountain.Harsh, OnTheSlope.Alone(TestMountain.Gentle, 50));

        climb.Step("anna", Direction.Right);
        climb.Play(8);
        var anna = climb.Physics.Climber("anna");

        Assert.False(anna.Falling);
        Assert.True(Assert.Single(anna.Falls).Drop < 0.01);
    }

    [Fact]
    public void MakesWalkingOffTheEdgeOfACrevasseAFallToItsBottom()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Crevasse, 19));

        climb.Play(200, [Walk("anna", Direction.Right)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Equal((-30.0, false), (anna.Y, anna.Falling));
        Assert.InRange(anna.X, 20, 23);
        var fall = Assert.Single(anna.Falls);
        Expect.Close(30, fall.Drop, 6);
        Expect.Close(Math.Sqrt(2 * 9.8 * 30), fall.Speed, 0);
    }

    [Fact]
    public void LaunchesASlipAtTheSpeedTheyWalkAtInLifeHoweverFastTheMountainsPace()
    {
        // Anna's slip on the flat, a step into her walk at the pace: how fast it went, and how far
        // she slid.
        (double Speed, double Slid) Slip(double pace)
        {
            var settings = TestMountain.Harsh with { Pace = pace, WalkingPower = pace, FastestWalk = pace };
            var climb = new Climb(settings, OnTheSlope.Alone(TestMountain.Flat, 10));
            climb.Step("anna", Direction.Right);
            var from = climb.Physics.Climber("anna").X;
            climb.Play(100);
            var anna = climb.Physics.Climber("anna");
            return (anna.Falls.Count > 0 ? anna.Falls[0].Speed : 0, anna.X - from);
        }

        // She walks at 1 m/s in life, six times as fast over the drawn ground: she slips at 1 m/s and
        // stops within a few centimetres, where at 6 m/s she'd slide 4 m.
        Expect.Close(1, Slip(1).Speed, 6);
        Expect.Close(1, Slip(6).Speed, 6);
        Assert.True(Slip(6).Slid < 0.1);
    }
}

public class SlopePhysicsAsTheHazardsGroundTests
{
    [Fact]
    public void NamesItsClimbersInTheLayoutsOrderAndSaysHowFarAlongTheGroundEachIs()
    {
        var layout = TestMountain.Flat.Layout([new ClimberLayout("boris", 30), new ClimberLayout("anna", 10)]);
        var climb = new Climb(TestMountain.Calm, layout);

        climb.Play(20, [Walk("anna", Direction.Right)]);

        Assert.Equal(["boris", "anna"], climb.Physics.Climbers);
        Assert.Equal(30, climb.Physics.Along("boris"));
        Expect.Close(11, climb.Physics.Along("anna"), 9);
    }

    [Fact]
    public void KnocksAClimberOffTheirFeetDownTheSlopeUnclippedTheyFallToItsFoot()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20)));

        climb.Physics.Knock("anna", climb.Expedition.Step);
        var knocked = climb.Physics.Climber("anna");
        climb.Play(400);
        var anna = climb.Physics.Climber("anna");

        Assert.True(knocked.Falling);
        Assert.False(anna.Falling);
        Expect.Close(0, anna.Y, 6);
        Assert.Equal(0, Assert.Single(anna.Falls).Step);
        Assert.True(climb.Physics.Along("anna") < TestMountain.UpTheSlope(0));
    }

    [Fact]
    public void KnocksOverAClimberOnFlatGroundTooAtTheKnocksSpeed()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 50));

        climb.Physics.Knock("anna", 0);
        climb.Play(100);
        var anna = climb.Physics.Climber("anna");

        Expect.Close(TestMountain.Settings.Knock, Assert.Single(anna.Falls).Speed, 1);
        Assert.True(anna.X < 50);
    }

    [Fact]
    public void HoldsAKnockedClimberClippedToARopeAtTheAnchorBelow()
    {
        var layout = OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20), [OnTheSlope.Fixed]);
        var climb = new Climb(TestMountain.Calm, layout);

        climb.Play(1, [OnTheSlope.ClipOn("anna")]);
        climb.Physics.Knock("anna", climb.Expedition.Step);
        climb.Play(400);
        var anna = climb.Physics.Climber("anna");

        Assert.Single(anna.Falls);
        Assert.True(Distance(new Point(anna.X, anna.Y), OnTheSlope.Lower) <= OnTheSlope.HeldWithin + 0.01);
    }

    [Fact]
    public void SaysWhoIsClippedToARope()
    {
        var layout = OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20), [OnTheSlope.Fixed]);
        var climb = new Climb(TestMountain.Calm, layout);
        var before = climb.Physics.Clipped("anna");

        climb.Play(1, [OnTheSlope.ClipOn("anna")]);

        Assert.False(before);
        Assert.True(climb.Physics.Clipped("anna"));
    }

    [Fact]
    public void KillsAClimberTheyFallLieWhereTheyComeToRestAndDoNothingMore()
    {
        var layout = TestMountain.Slope.Layout([new ClimberLayout("anna", TestMountain.UpTheSlope(20)), new ClimberLayout("boris", 10)]);
        var climb = new Climb(TestMountain.Calm, layout);

        climb.Physics.Kill("anna", 0);
        climb.Play(400);
        var lying = climb.Physics.Climber("anna");
        climb.Play(100, [Walk("anna", Direction.Right)]);

        Assert.Equal((true, false), (lying.Dead, lying.Falling));
        Assert.Single(lying.Falls);
        Expect.SameJson(lying, climb.Physics.Climber("anna"));
        Assert.Equal(["boris"], climb.Physics.Climbers);
        Assert.False(climb.Physics.Climber("boris").Dead);
    }

    [Fact]
    public void KeepsTheDeadDeadFromASave()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 50));
        climb.Physics.Kill("anna", 0);
        climb.Play(10);

        var resumed = new Climb(TestMountain.Calm, climb.Expedition.Save());
        resumed.Play(100, [Walk("anna", Direction.Right)]);

        Assert.True(resumed.Physics.Climber("anna").Dead);
        Assert.True(resumed.Physics.Climber("anna").X < 50);
        Assert.Empty(resumed.Physics.Climbers);
    }

    [Fact]
    public void MakesNoSecondFallOfAKnockInAFall()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20)));

        climb.Physics.Knock("anna", 0);
        climb.Play(5);
        climb.Physics.Knock("anna", 5);
        climb.Play(400);

        Assert.Equal(0, Assert.Single(climb.Physics.Climber("anna").Falls).Step);
    }
}

public class SlopePhysicsSelfArrestTests
{
    /// <summary>Driving the ice axe into the ground <paramref name="ahead"/> metres up it from where
    /// anna's body is.</summary>
    private static GameAction Axe(Climb climb, double ahead, ToolKind tool = ToolKind.IceAxe)
    {
        var point = TestMountain.Slope.Terrain.Point(climb.Physics.Along("anna") + ahead);
        return new Tool("anna", tool, point.X, point.Y);
    }

    /// <summary>Anna knocked off her feet 20 m up the 40° slope, sliding for
    /// <paramref name="steps"/>.</summary>
    private static Climb Sliding(int steps)
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20)));
        climb.Physics.Knock("anna", 0);
        climb.Play(steps);
        return climb;
    }

    [Fact]
    public void StopsASlideEarlyWithTheAxeDrivenIntoTheSlopeJustAboveTheyStandThere()
    {
        var climb = Sliding(4);
        var before = climb.Physics.Along("anna");

        climb.Play(1, [Axe(climb, 1)]);
        var arrested = climb.Physics.Climber("anna");
        climb.Play(100);

        Assert.False(arrested.Falling);
        Assert.Single(arrested.Falls);
        Assert.True(climb.Physics.Along("anna") > before - 1);
        // Standing there, all stays as it was.
        Expect.SameJson(arrested, climb.Physics.Climber("anna"));
    }

    [Fact]
    public void CantHoldASlideGrownTooFastItGoesOnToTheFootOfTheSlope()
    {
        var climb = Sliding(40);

        climb.Play(1, [Axe(climb, 1)]);
        var late = climb.Physics.Climber("anna");
        climb.Play(400);

        Assert.True(late.Falling);
        Expect.Close(0, climb.Physics.Climber("anna").Y, 6);
    }

    [Fact]
    public void HoldsOnlyWithTheAxeInTheSlopeAboveWithinReachNotBelowNorTooFar()
    {
        var below = Sliding(4);
        below.Play(1, [Axe(below, -1)]);
        var far = Sliding(4);
        far.Play(1, [Axe(far, TestMountain.Settings.AxeReach + 1)]);
        var crampons = Sliding(4);
        crampons.Play(1, [Axe(crampons, 1, ToolKind.Crampons)]);

        Assert.True(below.Physics.Climber("anna").Falling);
        Assert.True(far.Physics.Climber("anna").Falling);
        Assert.True(crampons.Physics.Climber("anna").Falling);
    }

    [Fact]
    public void HasNothingToDriveTheAxeIntoInTheAir()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Crevasse, 19));
        climb.Play(30, [Walk("anna", Direction.Right)]);
        var body = climb.Physics.Climber("anna");

        climb.Play(1, [new Tool("anna", ToolKind.IceAxe, 20, body.Y + 0.5)]);

        Assert.True(body.Falling);
        Assert.True(climb.Physics.Climber("anna").Falling);
    }

    [Fact]
    public void StopsTheSameSlideResumedFromASaveAsItWouldHaveUnbroken()
    {
        var unbroken = Sliding(4);
        var resumed = new Climb(TestMountain.Calm, unbroken.Expedition.Save());

        unbroken.Play(1, [Axe(unbroken, 1)]);
        resumed.Play(1, [Axe(resumed, 1)]);

        Assert.False(resumed.Physics.Climber("anna").Falling);
        Expect.SameJson(unbroken.Expedition.Save(), resumed.Expedition.Save());
    }
}

public class SlopePhysicsLayoutTests
{
    [Fact]
    public void ListsItsRopesAndLaddersInTheLayoutsOrderForTheRenderingToDraw()
    {
        var layout = TestMountain.Crevasse.Layout(
            [new ClimberLayout("anna", 1)],
            [new RopeLayout("far", 90, 105, 16), new RopeLayout("near", 2, 18, 17)],
            [OnTheSlope.Bridge]);
        var climb = new Climb(TestMountain.Calm, layout);

        Assert.Equal(["far", "near"], climb.Physics.Ropes);
        Assert.Equal(["bridge"], climb.Physics.Ladders);
        Assert.Equal([new Point(20, 0), new Point(23, 0)], climb.Physics.Ladder("bridge"));
    }

    [Fact]
    public void NamesTheFacesOfIceNoLadderStandsOnForThePictureNotACrevassesSidesUnderItsCrossing()
    {
        SlopePhysics Bridged(params LadderLayout[] ladders) =>
            new Climb(TestMountain.Calm, TestMountain.Crevasse.Layout([new ClimberLayout("anna", 1)], [], ladders)).Physics;

        Assert.Empty(Bridged(OnTheSlope.Bridge).BareFaces);
        // With no ladder over it, its sides are faces to go down and up on the tools.
        Assert.Equal([new FaceEnds(50, 20), new FaceEnds(53, 83)], Bridged().BareFaces);
        var wall = new Climb(TestMountain.Calm, TestMountain.Wall.Layout([new ClimberLayout("anna", 1)], [], [])).Physics;
        Assert.Equal([new FaceEnds(20, 30)], wall.BareFaces);
    }
}

public class SlopePhysicsRopeTests
{
    [Fact]
    public void ClipsACowstailOntoTheNearestRopeWithinItsReachAndOntoNothingBeyondIt()
    {
        var layout = TestMountain.Slope.Layout(
            [new ClimberLayout("anna", TestMountain.UpTheSlope(20)), new ClimberLayout("boris", TestMountain.UpTheSlope(40))],
            [OnTheSlope.Fixed]);
        var climb = new Climb(TestMountain.Calm, layout);

        climb.Play(1, [OnTheSlope.ClipOn("anna"), OnTheSlope.ClipOn("boris")]);

        Assert.Equal((null, "fixed"), (climb.Physics.Climber("anna").First, climb.Physics.Climber("anna").Second));
        Assert.Equal((null, null), (climb.Physics.Climber("boris").First, climb.Physics.Climber("boris").Second));
    }

    [Fact]
    public void HoldsAClippedClimberWhoSlipsTheySlideDownToTheAnchorBelowAndStop()
    {
        var layout = OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20), [OnTheSlope.Fixed]);
        var climb = new Climb(TestMountain.Harsh, layout);

        climb.Step("anna", Direction.Right, [OnTheSlope.ClipOn("anna")]);
        climb.Play(400);
        var anna = climb.Physics.Climber("anna");

        Assert.False(anna.Falling);
        Assert.Single(anna.Falls);
        Assert.True(anna.Y < OnTheSlope.Lower.Y);
        Assert.True(Distance(new Point(anna.X, anna.Y), OnTheSlope.Lower) <= OnTheSlope.HeldWithin + 0.01);
        Assert.Equal("fixed", anna.Second);
    }

    [Fact]
    public void HoldsNothingOnceTheCowstailIsOffIt()
    {
        var layout = OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20), [OnTheSlope.Fixed]);
        var climb = new Climb(TestMountain.Harsh, layout);

        climb.Step("anna", Direction.Right, [OnTheSlope.ClipOn("anna"), OnTheSlope.UnclipOff("anna")]);
        climb.Play(400);
        var anna = climb.Physics.Climber("anna");

        Assert.Null(anna.Second);
        Expect.Close(0, anna.Y, 6);
    }

    [Fact]
    public void KeepsAClippedClimberFromWalkingPastTheReachOfItsTopAnchor()
    {
        var layout = OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(25), [OnTheSlope.Fixed]);
        var climb = new Climb(TestMountain.Calm, layout);

        climb.Play(600, [OnTheSlope.ClipOn("anna"), Walk("anna", Direction.Right)]);
        var anna = climb.Physics.Climber("anna");
        var fromTop = Distance(new Point(anna.X, anna.Y), OnTheSlope.Upper);

        Assert.True(anna.X > OnTheSlope.Upper.X);
        Assert.True(fromTop <= OnTheSlope.HeldWithin);
        Assert.True(fromTop > OnTheSlope.HeldWithin - 0.05);
    }

    [Fact]
    public void HoldsAClimberWhoWalksOffIntoACrevasseHangingFromARopeAcrossIt()
    {
        var across = new RopeLayout("across", 20, 83, 6);
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Crevasse, 19.5, [across]));
        // Its ends 3 m apart: hanging, she's on the ellipse they are the foci of.
        var deepest = -Math.Sqrt(3.8 * 3.8 - 1.5 * 1.5);

        climb.Play(1, [OnTheSlope.ClipOn("anna"), Walk("anna", Direction.Right)]);
        var lowest = 0.0;
        for (var step = 0; step < 400; step += 1)
        {
            climb.Play(1);
            lowest = Math.Min(lowest, climb.Physics.Climber("anna").Y);
        }

        Assert.True(climb.Physics.Climber("anna").Falling);
        Assert.True(lowest < -2);
        Assert.True(lowest > deepest - 0.05);
    }

    [Fact]
    public void LiesOnTheGroundUnderItsOwnWeightBetweenAnchorsThatStayPut()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, 0, [OnTheSlope.Fixed]));
        var ground = TestMountain.Slope.Terrain;

        climb.Play(200);
        var points = climb.Physics.Rope("fixed");
        var links = points.Skip(1).Select((point, link) => Distance(points[link], point));

        Assert.Equal(OnTheSlope.Lower, points[0]);
        Assert.Equal(OnTheSlope.Upper, points[^1]);
        Assert.All(points, point => Assert.True(point.Y >= ground.Height(point.X) - 1e-9));
        Assert.True(links.Sum() <= OnTheSlope.Fixed.Length * 1.001);
    }

    [Fact]
    public void LiesStillOnceSettledWhileNobodyIsOnItAndMovesUnderAClimberWhoFalls()
    {
        var layout = OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20), [OnTheSlope.Fixed]);
        var climb = new Climb(TestMountain.Harsh, layout);

        climb.Play(400);
        var settled = climb.Physics.Rope("fixed");
        climb.Play(100);
        var later = climb.Physics.Rope("fixed");
        climb.Step("anna", Direction.Right, [OnTheSlope.ClipOn("anna")]);
        climb.Play(100);

        Assert.Equal(settled, later);
        Assert.NotEqual(settled, climb.Physics.Rope("fixed"));
    }

    [Fact]
    public void RefusesARopeShorterThanTheWayBetweenItsAnchorsAndAClimberOffTheGround()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            SlopePhysics.StartState(OnTheSlope.Alone(TestMountain.Slope, 1, [OnTheSlope.Fixed with { Length = 10 }])));
        Assert.ThrowsAny<ArgumentException>(() => SlopePhysics.StartState(OnTheSlope.Alone(TestMountain.Slope, -1)));
        Assert.ThrowsAny<ArgumentException>(() => SlopePhysics.StartState(OnTheSlope.Alone(TestMountain.Slope, 1000)));
    }
}

public class SlopePhysicsOnTheSnowTests
{
    private static SlopeLayout Snowy(SlopeLayout layout) => layout with { Snow = TestMountain.Snow };

    [Fact]
    public void WalksTheSnowsHummocksSlowerThanTheFlatHarderUpEachAndNoFasterDown()
    {
        var flat = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        var bumpy = new Climb(TestMountain.Calm, Snowy(OnTheSlope.Alone(TestMountain.Flat, 10)));
        var heights = new List<double>();
        var exertions = new List<double>();

        foreach (var climb in new[] { flat, bumpy })
        {
            climb.Play(1, [Walk("anna", Direction.Right)]);
        }
        for (var step = 1; step < 400; step += 1)
        {
            flat.Play(1);
            bumpy.Play(1);
            var anna = bumpy.Physics.Climber("anna");
            heights.Add(anna.Y);
            exertions.Add(anna.Exertion);
        }

        Assert.True(bumpy.Physics.Climber("anna").X < flat.Physics.Climber("anna").X - 0.3);
        Assert.True(heights.Max() - heights.Min() > 0.15);
        Assert.True(exertions.Min() < 0.9);
        Assert.Equal(1, exertions.Max());
    }

    [Fact]
    public void LaysTheLaddersTheRopesAndTheClimbersWhereTheLayoutHasThemOnTheSnow()
    {
        var rope = new RopeLayout("fixed", 2, 18, 16.5);
        var layout = Snowy(TestMountain.Crevasse.Layout([new ClimberLayout("anna", 10)], [rope], [OnTheSlope.Bridge]));
        var climb = new Climb(TestMountain.Calm, layout);
        var ground = climb.Physics.Terrain;

        climb.Play(200);

        Assert.Equal((10, ground.Height(10)), (climb.Physics.Climber("anna").X, climb.Physics.Climber("anna").Y));
        Assert.Equal([new Point(20, 0), new Point(23, 0)], climb.Physics.Ladder("bridge"));
        Assert.All(climb.Physics.Rope("fixed"), point => Assert.True(point.Y >= ground.Height(point.X) - 1e-9));
        Assert.True(ground.Points.Count > TestMountain.Crevasse.Ground.Count * 10);
    }

    [Fact]
    public void KeepsTheLineAndHowTheSnowLiesOnItInASaveNotTheSnowsEveryPoint()
    {
        var save = SlopePhysics.StartState(Snowy(OnTheSlope.Alone(TestMountain.Flat, 10)));

        Assert.True(System.Text.Json.JsonElement.DeepEquals(JsonState.From(TestMountain.Flat.Ground), save.GetProperty("terrain")));
        Assert.True(System.Text.Json.JsonElement.DeepEquals(JsonState.From(TestMountain.Snow), save.GetProperty("snow")));
        Assert.False(SlopePhysics.StartState(OnTheSlope.Alone(TestMountain.Flat, 10)).TryGetProperty("snow", out _));
    }

    [Fact]
    public void GoesOnExactlyFromASaveTheSnowAndAllThroughJson()
    {
        var climb = new Climb(TestMountain.Calm, Snowy(OnTheSlope.Alone(TestMountain.Flat, 10)));
        climb.Play(100, [Walk("anna", Direction.Right)]);
        var resumed = new Climb(TestMountain.Calm, climb.ThroughJson());

        climb.Play(100);
        resumed.Play(100);

        Assert.Equal(climb.Physics.Terrain.Points, resumed.Physics.Terrain.Points);
        Expect.SameJson(climb.Expedition.Save(), resumed.Expedition.Save());
    }

    [Fact]
    public void RefusesSnowLyingLevelOffTheGround()
    {
        var off = TestMountain.Snow with { Level = [new Stretch(90, 120)] };

        Assert.ThrowsAny<ArgumentException>(() =>
            SlopePhysics.StartState(OnTheSlope.Alone(TestMountain.Flat, 10) with { Snow = off }));
    }
}

public class SlopePhysicsInATentTests
{
    [Fact]
    public void KeepsAShelteredClimberWhereTheyAreWhateverTheirKeysSayUntilTheyreLetOut()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));

        climb.Play(20, [Walk("anna", Direction.Right)]);
        climb.Physics.Shelter("anna", true);
        var inside = climb.Physics.Climber("anna");
        climb.Play(40, [Walk("anna", Direction.Right)]);

        Assert.Equal((true, Direction.Stop), (inside.Sheltered, inside.Walking));
        Assert.Equal((inside.X, false), (climb.Physics.Climber("anna").X, climb.Physics.Climber("anna").Moving));

        climb.Physics.Shelter("anna", false);
        climb.Play(20, [Walk("anna", Direction.Right)]);

        Assert.False(climb.Physics.Climber("anna").Sheltered);
        Expect.Close(inside.X + 1, climb.Physics.Climber("anna").X, 9);
    }

    [Fact]
    public void KeepsWhosUnderCoverThroughASaveAndStandsThemOutsideWhereTheGodModePutsThem()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        climb.Physics.Shelter("anna", true);
        climb.Play(1);

        var resumed = new Climb(TestMountain.Calm, climb.ThroughJson());
        Assert.True(resumed.Physics.Climber("anna").Sheltered);

        resumed.Physics.Stand("anna", 14, false);
        Assert.False(resumed.Physics.Climber("anna").Sheltered);
    }
}

public class SlopePhysicsTheSameClimbEverywhereTests
{
    private static readonly SlopeLayout Layout = TestMountain.Slope.Layout(
        [new ClimberLayout("anna", TestMountain.UpTheSlope(12)), new ClimberLayout("boris", TestMountain.UpTheSlope(5))],
        [OnTheSlope.Fixed]);

    private static readonly ActionLog Script = new(
    [
        new LoggedStep(0, [OnTheSlope.ClipOn("anna"), Walk("anna", Direction.Right), Walk("boris", Direction.Right)]),
        new LoggedStep(300, [Walk("anna", Direction.Left)]),
    ]);

    private static ExpeditionSave Played(double seed, int steps)
    {
        var expedition = Expedition.Start(TestMountain.Scenario(seed, Layout), [new SlopePhysics(TestMountain.Settings)]);
        new HeadlessRunner(expedition, Script).Play(steps);
        return expedition.Save();
    }

    [Fact]
    public void GivesTheSameClimbForTheSameSeedAndActions() => Expect.SameJson(Played(7, 600), Played(7, 600));

    [Fact]
    public void GoesOnExactlyFromASaveThroughJsonAsItsStoredAndSent()
    {
        var halfway = System.Text.Json.JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(Played(7, 300)), JsonState.Options)!;
        var resumed = Expedition.Resume(halfway, [new SlopePhysics(TestMountain.Settings)]);
        new HeadlessRunner(resumed, Script).Play(300);

        Expect.SameJson(Played(7, 600), resumed.Save());
    }

    [Fact]
    public void SlipsByTheSeedsChanceTheSameSeedSlipsAtTheSameStepsAnotherAtOthers()
    {
        int[] Falls(double seed)
        {
            var physics = new SlopePhysics(TestMountain.Firm);
            var expedition = Expedition.Start(TestMountain.Scenario(seed, Layout), [physics]);
            new HeadlessRunner(expedition, Script).Play(600);
            return [.. physics.Climber("boris").Falls.Select(fall => fall.Step)];
        }

        Assert.NotEmpty(Falls(7));
        Assert.Equal(Falls(7), Falls(7));
        Assert.NotEqual(Falls(7), Falls(8));
    }

    [Fact]
    public void DrawsNothingForStepsOnGroundThatCantSlipTheRestOfTheExpeditionsChanceGoesOnTheSame()
    {
        var walked = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));
        var stood = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Flat, 10));

        walked.Play(200, [Walk("anna", Direction.Right)]);
        stood.Play(200);

        Assert.True(walked.Physics.Along("anna") > stood.Physics.Along("anna") + 5);
        Assert.Equal(stood.Expedition.Save().Random, walked.Expedition.Save().Random);
    }
}

public class SlopePhysicsStagedByTheGodModeTests
{
    /// <summary>Anna walking up the 40° slope, clipped to its rope, with a technique and a gear of her
    /// own.</summary>
    private static Climb WalkingUp()
    {
        var climb = new Climb(
            TestMountain.Calm,
            OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(12), [OnTheSlope.Fixed]) with
            {
                Climbers = [new ClimberLayout("anna", TestMountain.UpTheSlope(12), 0.8, Gear: new Gear(false, 2))],
            });
        climb.Play(1, [OnTheSlope.ClipOn("anna")]);
        climb.Play(20, [Walk("anna", Direction.Right)]);
        return climb;
    }

    [Fact]
    public void StandsAClimberStillOnTheirFeetWhereTheyrePutBothCowstailsOnTheRopeThere()
    {
        var climb = WalkingUp();

        climb.Physics.Stand("anna", TestMountain.UpTheSlope(25), true);
        var there = climb.Physics.Climber("anna");
        climb.Play(40);

        Assert.Equal(TestMountain.UpTheSlope(25), climb.Physics.Along("anna"));
        Assert.Equal(
            (Direction.Stop, false, false, (string?)null, "fixed", "fixed"),
            (there.Walking, there.Moving, there.Falling, there.Ladder, there.First, there.Second));
        Assert.Equal(TestMountain.UpTheSlope(25), climb.Physics.Along("anna"));
    }

    [Fact]
    public void StandsThemClippedToNothingWhereNoRopeIsWithinReachOrWhereTheyrePutUnclipped()
    {
        var climb = WalkingUp();

        climb.Physics.Stand("anna", 5, true);
        var offTheRope = climb.Physics.Climber("anna");
        climb.Physics.Stand("anna", TestMountain.UpTheSlope(20), false);

        Assert.Equal((null, null), (offTheRope.First, offTheRope.Second));
        Assert.Equal((null, null), (climb.Physics.Climber("anna").First, climb.Physics.Climber("anna").Second));
    }

    [Fact]
    public void KeepsWhoTheyAreTheirTechniqueTheirGearAndTheirFalls()
    {
        var climb = WalkingUp();
        climb.Physics.Stand("anna", 10, false);

        Assert.Equal(new Gear(false, 2), climb.Physics.Climber("anna").Gear);
        var saved = climb.Expedition.Save().Rules[SlopePhysics.RuleName].GetProperty("climbers")[0];
        Assert.Equal(
            ("anna", 0.8, 10.0),
            (saved.GetProperty("id").GetString(), saved.GetProperty("technique").GetDouble(), saved.GetProperty("along").GetDouble()));

        var fell = new Climb(TestMountain.Harsh, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(20)));
        fell.Step("anna", Direction.Right);
        fell.Play(400);
        var fallen = fell.Physics.Climber("anna");
        fell.Physics.Stand("anna", 10, false);

        Assert.Single(fallen.Falls);
        Assert.Equal(fallen.Falls, fell.Physics.Climber("anna").Falls);
    }

    [Fact]
    public void TheDebriefIncludesADeadClimbersFallBeforeItSettles()
    {
        const string player = "anna";
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(30)));
        climb.Physics.Kill(player, 0);
        climb.Play(5);

        var sliding = climb.Physics.Climber(player);
        Assert.True(sliding.Dead);
        Assert.True(sliding.Falling);
        Assert.Empty(sliding.Falls);
        var before = climb.Expedition.Save();
        var pending = Assert.Single(climb.Physics.DebriefFalls(player));
        Assert.Equal(0, pending.Step);
        Assert.True(pending.Drop > 0);
        Expect.SameJson(before, climb.Expedition.Save());

        climb.Play(400);
        var settled = climb.Physics.Climber(player);
        Assert.False(settled.Falling);
        Assert.Single(settled.Falls);
        Assert.Equal(settled.Falls, climb.Physics.DebriefFalls(player));
    }

    [Fact]
    public void BringsADeadClimberBackToTheirFeetOutOfTheirFall()
    {
        var climb = new Climb(TestMountain.Calm, OnTheSlope.Alone(TestMountain.Slope, TestMountain.UpTheSlope(30)));
        climb.Physics.Kill("anna", 0);
        climb.Play(5);
        var killed = climb.Physics.Climber("anna");

        climb.Physics.Stand("anna", TestMountain.UpTheSlope(30), false);

        Assert.Equal((true, true), (killed.Dead, killed.Falling));
        Assert.Equal(["anna"], climb.Physics.Climbers);
        Assert.Equal((false, false), (climb.Physics.Climber("anna").Dead, climb.Physics.Climber("anna").Falling));
        Assert.Equal(TestMountain.UpTheSlope(30), climb.Physics.Along("anna"));
    }

    [Fact]
    public void GoesOnFromASaveAsItStoodThemThroughJsonAsItsStored()
    {
        var climb = WalkingUp();
        climb.Physics.Stand("anna", TestMountain.UpTheSlope(25), true);
        var save = climb.ThroughJson();

        var resumed = new Climb(TestMountain.Calm, save);
        climb.Play(40, [Walk("anna", Direction.Right)]);
        resumed.Play(40, [Walk("anna", Direction.Right)]);

        Expect.SameJson(climb.Expedition.Save(), resumed.Expedition.Save());
    }

    [Fact]
    public void PutsNobodyOffTheGround()
    {
        var climb = WalkingUp();

        Assert.ThrowsAny<ArgumentException>(() => climb.Physics.Stand("anna", -1, true));
        Assert.ThrowsAny<ArgumentException>(() => climb.Physics.Stand("anna", 1000, true));
    }
}

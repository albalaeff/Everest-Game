using Everest.Agents.Testing;
using Everest.Physics;
using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Agents.Testing.GuidedClimb;

namespace Everest.Agents.Tests;

/// <summary>What rescue.story.test.ts's stories share: Anna, a client who gets hurt, and Pemba, her Sherpa,
/// with the kits a Sherpa carries (#241).</summary>
internal static class Rescued
{
    /// <summary>Nobody slips, and every hard landing hurts a leg: from 5 m/s a sprain, from 7.7 a fracture,
    /// from 9.9 an open one, and 12 kills.</summary>
    public static readonly SlopeSettings Hurts = TestMountain.Calm with
    {
        LethalLanding = 12,
        Injury = TestMountain.Calm.Injury with { Sprain = 5, Fracture = 7.7, Open = 9.9 },
    };

    /// <summary>Base Camp, the ground's first 8 m, and the camp the climbs are bound for, its last 10.</summary>
    public static readonly SherpaStretch Base = new(0, 8);

    /// <summary>Flat ground from Base Camp to a crevasse 4 m wide and 4.5 m deep, its lips 20 and 33 m along
    /// the ground, a ladder across it and a rope along the ladder, and flat beyond to the camp.</summary>
    public static readonly IReadOnlyList<Pair> Crevasse = [new(0, 0), new(20, 0), new(20, -4.5), new(24, -4.5), new(24, 0), new(60, 0)];

    public static readonly RopeLayout AlongTheLadder = new("fixed", 16, 37, 12.5);

    /// <summary>Pemba, with the kits a Sherpa carries.</summary>
    public static ClimberLayout Pemba(double along) => new("pemba", along, Gear: new Gear(true, 2, true, true));

    /// <summary>Flat ground from Base Camp to a step of ice <paramref name="height"/> high at x = 20, its
    /// fixed rope down it, and flat on top to the camp, a rope along it. Anna stands on top, 2 m from the
    /// lip, off the rope; Pemba 4 m further on.</summary>
    public static GuidedClimb AStep(double height) =>
        new(
            new SlopeLayout(
                [new(0, 0), new(20, 0), new(20, height), new(60, height)],
                new SectionAltitude(TestMountain.Foot, TestMountain.Foot + height),
                [new RopeLayout("down", 19, 21 + height, height + 2.5), new RopeLayout("top", 21 + height, 40 + height, 19.5)],
                [],
                [new ClimberLayout("anna", 22 + height), Pemba(26 + height)]),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(50 + height, 60 + height), Base),
            settings: Hurts);

    /// <summary>The crevasse's ground and ropes, with its ladder as <paramref name="ladder"/> lays it, and
    /// these climbers.</summary>
    public static SlopeLayout AtTheCrevasse(IReadOnlyList<ClimberLayout> climbers, LadderLayout? ladder = null) =>
        new(
            Crevasse,
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [AlongTheLadder],
            [ladder ?? new LadderLayout("across", 20, 33)],
            climbers);

    /// <summary>Anna down on the crevasse's floor with a broken leg, as a fall off the ladder left her, and
    /// Pemba <paramref name="along"/> the ground.</summary>
    public static GuidedClimb InTheCrevasse(double along)
    {
        var climb = new GuidedClimb(
            AtTheCrevasse([new ClimberLayout("anna", 12), Pemba(along)]),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(59, 69), Base),
            settings: Hurts);
        climb.Play(1);
        climb.Physics.Stand("anna", 26.5, false);
        climb.Physics.Injure("anna", InjuryPart.Leg, InjuryKind.Fracture, 1);
        return climb;
    }

    /// <summary>Plays until Pemba is <paramref name="doing"/>, within <paramref name="seconds"/>: whether he
    /// came to it.</summary>
    public static bool ComesTo(GuidedClimb climb, SherpaDoing doing, double seconds) =>
        climb.Until(() => climb.Sherpa.View.Doing == doing, Steps(seconds));
}

/// <summary>Pemba and a client who lies hurt (#241): he goes to them, treats what he finds, takes one who
/// can't walk on his back and carries them down to Base Camp.</summary>
public class PembaAndAClientWithABrokenLegTests
{
    [Fact]
    public void ComesDownTheStepsRopeToAClientWhoWalkedOffItsEdgeAndSplintsTheLeg()
    {
        var climb = Rescued.AStep(4);
        climb.Play(Steps(4), [Walk("anna", Direction.Left)]);
        var fallen = climb.Physics.Climber("anna");
        var reaching = climb.Sherpa.View;
        var there = Rescued.ComesTo(climb, SherpaDoing.Treating, 40);
        var kneeling = climb.Physics.Climber("pemba");
        climb.Until(() => climb.Physics.AidDue("anna") is null, Steps(10));

        Assert.True(fallen.Down);
        var injury = Assert.Single(fallen.Injuries);
        Assert.Equal((InjuryPart.Leg, InjuryKind.Fracture), (injury.Part, injury.Kind));
        Assert.Equal((SherpaDoing.Reaching, "anna"), (reaching.Doing, reaching.Client));
        Assert.True(there);
        Assert.Equal((false, true, 0.0), (kneeling.Falling, kneeling.HaulHeld, kneeling.Y));
        Assert.Empty(kneeling.Falls);
        Assert.True(Assert.Single(climb.Physics.Climber("anna").Injuries).Splinted);
        Assert.Equal(1, climb.Physics.KitsSpent("pemba").FirstAid);
    }

    [Fact]
    public void TakesThemOnHisBackCarriesThemDownToBaseCampAndSetsThemDownThere()
    {
        var climb = Rescued.AStep(4);
        climb.Play(Steps(4), [Walk("anna", Direction.Left)]);
        var carrying = climb.Until(() => climb.Physics.Climber("pemba").Carrying == "anna", Steps(60));
        climb.Play(Steps(4));
        var onTheWay = climb.Sherpa.View;
        var walking = climb.Physics.Climber("pemba");
        var evacuated = Rescued.ComesTo(climb, SherpaDoing.Evacuated, 90);
        var anna = climb.Physics.Climber("anna");

        Assert.True(carrying);
        Assert.Equal((SherpaDoing.Carrying, "anna"), (onTheWay.Doing, onTheWay.Client));
        Assert.Equal((true, false, 1.0), (walking.Moving, walking.HaulHeld, walking.Exertion));
        Assert.True(evacuated);
        Assert.Equal(((string?)null, true, false), (anna.CarriedBy, anna.Down, anna.Dead));
        Assert.True(climb.Along("anna") <= Rescued.Base.To);
        var pemba = climb.Physics.Climber("pemba");
        Assert.Equal(((string?)null, false), (pemba.Carrying, pemba.Moving));
    }

    [Fact]
    public void StaysWithThemInBaseCampAndDoesntPickThemUpAgain()
    {
        var climb = Rescued.AStep(4);
        climb.Play(Steps(4), [Walk("anna", Direction.Left)]);
        Rescued.ComesTo(climb, SherpaDoing.Evacuated, 160);
        var lies = climb.Along("anna");
        climb.Play(Steps(20));

        Assert.Equal((SherpaDoing.Evacuated, "anna"), (climb.Sherpa.View.Doing, climb.Sherpa.View.Client));
        Assert.Equal(lies, climb.Along("anna"));
        Assert.Null(climb.Physics.Climber("pemba").Carrying);
    }

    [Fact]
    public void GoesOnFromASaveTakenOnTheCarry()
    {
        var climb = Rescued.AStep(4);
        climb.Play(Steps(4), [Walk("anna", Direction.Left)]);
        climb.Until(() => climb.Physics.Climber("pemba").Carrying == "anna", Steps(60));
        climb.Play(Steps(3));
        var resumed = new GuidedClimb(climb.ThroughJson(), Rescued.Hurts);
        resumed.Play(Steps(30));
        climb.Play(Steps(30));

        Expect.SameJson(climb.Physics.Climber("pemba"), resumed.Physics.Climber("pemba"));
        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Assert.Equal(climb.Sherpa.View, resumed.Sherpa.View);
    }
}

/// <summary>A client down in a crevasse (#241): Pemba anchors a rope at its edge, goes down it to them,
/// treats them, climbs back up and hauls them out, and carries them to Base Camp.</summary>
public class PembaAndAClientDownInACrevasseTests
{
    [Fact]
    public void BuildsHisAnchorAtTheEdgeOnBaseCampsSideBackAcrossTheLadderAndGoesDownTheRope()
    {
        var climb = Rescued.InTheCrevasse(40);
        var anchoring = Rescued.ComesTo(climb, SherpaDoing.Anchoring, 60);
        var at = climb.Along("pemba");
        climb.Until(() => climb.Physics.Lines.Count > 0 && climb.Physics.Lines[0].Built == 1, Steps(10));
        var line = climb.Physics.Lines[0];
        var down = climb.Until(() => climb.Physics.DeadEnd(climb.Along("pemba")), Steps(20));

        Assert.True(anchoring);
        Expect.Close(20, at, 0);
        Assert.Equal((20.0, 1.0), (line.Top, line.Built));
        Assert.True(down);
        var pemba = climb.Physics.Climber("pemba");
        Assert.Equal((false, (string?)null, (string?)null), (pemba.Falling, pemba.First, pemba.Second));
        Assert.Empty(pemba.Falls);
    }

    [Fact]
    public void SplintsTheLegWhereTheyLieClimbsBackUpTheRopeAndHaulsThemOutToTheEdge()
    {
        var climb = Rescued.InTheCrevasse(14);
        var treating = Rescued.ComesTo(climb, SherpaDoing.Treating, 60);
        var splinted = climb.Until(() => climb.Physics.AidDue("anna") is null, Steps(10));
        var hauling = Rescued.ComesTo(climb, SherpaDoing.HaulingOut, 30);
        var pembaAt = climb.Along("pemba");
        var out_ = climb.Until(() => !climb.Physics.Climber("anna").Hauled && climb.Along("anna") == 20, Steps(40));

        Assert.True(treating);
        Assert.True(splinted);
        Assert.True(hauling);
        Expect.Close(20, pembaAt, 0);
        Assert.True(out_);
        Assert.Equal(new KitsUsed(1, 1), climb.Physics.KitsSpent("pemba"));
    }

    [Fact]
    public void CarriesThemFromTheEdgeToBaseCamp()
    {
        var climb = Rescued.InTheCrevasse(14);
        var evacuated = Rescued.ComesTo(climb, SherpaDoing.Evacuated, 240);

        Assert.True(evacuated);
        Assert.True(climb.Along("anna") <= Rescued.Base.To);
        var anna = climb.Physics.Climber("anna");
        Assert.Equal((true, false, (string?)null), (anna.Down, anna.Dead, anna.CarriedBy));
        Assert.Empty(climb.Physics.Climber("pemba").Falls);
    }

    [Fact]
    public void AnchorsOnHisOwnSideWhereTheLadderIsDownAndGetsThemOutThere()
    {
        var climb = new GuidedClimb(
            Rescued.AtTheCrevasse(
                [new ClimberLayout("anna", 12), Rescued.Pemba(40)],
                new LadderLayout("across", 20, 33, Breaks: 2, Trainees: ["anna"])),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(59, 69), Rescued.Base),
            settings: Rescued.Hurts);
        // The ladder breaks under Anna, who isn't clipped, and she falls to the floor.
        climb.Play(1, [Walk("anna", Direction.Right)]);
        climb.Until(() => climb.Physics.Climber("anna").Down, Steps(60));
        var anna = climb.Physics.Climber("anna");
        var anchoring = Rescued.ComesTo(climb, SherpaDoing.Anchoring, 60);
        var at = climb.Along("pemba");
        var out_ = climb.Until(() => climb.Along("anna") == 33 && !climb.Physics.Climber("anna").Hauled, Steps(120));

        Assert.Equal((true, -4.5), (anna.Down, anna.Y));
        Assert.Equal(LadderCondition.Broken, climb.Physics.LadderCondition("across"));
        Assert.True(anchoring);
        Assert.True(Math.Abs(at - 33) <= 0.6);
        Assert.True(out_);
        Assert.True(Assert.Single(climb.Physics.Climber("anna").Injuries).Splinted);
    }
}

/// <summary>A sprain (#241): the client goes on, limping, and Pemba wraps it where they stand still.</summary>
public class PembaAndAClientWithASprainedAnkleTests
{
    [Fact]
    public void WrapsItWhereTheyStandStillNearHimAndLeadsOn()
    {
        var climb = Rescued.AStep(2);
        climb.Play(Steps(3), [Walk("anna", Direction.Left)]);
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        var sprained = climb.Physics.Climber("anna");
        var treating = Rescued.ComesTo(climb, SherpaDoing.Treating, 40);
        var wrapped = climb.Until(() => climb.Physics.AidDue("anna") is null, Steps(10));
        climb.Play(Steps(2));

        Assert.False(sprained.Down);
        Assert.Equal(InjuryKind.Sprain, Assert.Single(sprained.Injuries).Kind);
        Assert.True(treating);
        Assert.True(wrapped);
        Assert.True(Assert.Single(climb.Physics.Climber("anna").Injuries).Splinted);
        Assert.NotEqual(SherpaDoing.Treating, climb.Sherpa.View.Doing);
        Assert.Null(climb.Physics.Climber("pemba").Carrying);
    }
}

/// <summary>A client who lies hurt off the trail, across the glacier (#338): Pemba goes along the route to
/// be level with them, then across to them, his cowstails off where the rope he's clipped to would hold
/// him back; and he carries them back onto the trail's middle before he goes on down.</summary>
public class PembaAndAClientWhoLiesHurtOffTheTrailTests
{
    /// <summary>Flat ground from Base Camp to the camp, a rope along it, Anna 4 m off the trail with a
    /// broken leg and Pemba ahead of her, clipped to the rope.</summary>
    private static GuidedClimb OffTheTrail()
    {
        var climb = new GuidedClimb(
            new SlopeLayout(
                [new(0, 0), new(60, 0)],
                new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
                [new RopeLayout("fixed", 2, 50, 49)],
                [],
                [new ClimberLayout("anna", 20), Rescued.Pemba(24)]),
            new SherpaStart("pemba", ["anna"], new SherpaStretch(50, 60), Rescued.Base),
            settings: Rescued.Hurts);
        climb.Play(Steps(5), [new Across("anna", 1, 4)]);
        climb.Physics.Injure("anna", InjuryPart.Leg, InjuryKind.Fracture, 1);
        return climb;
    }

    [Fact]
    public void GoesAcrossToThemUnclippedAndSplintsTheLegWhereTheyLie()
    {
        var climb = OffTheTrail();
        var clipped = climb.Physics.Climber("pemba");
        var there = Rescued.ComesTo(climb, SherpaDoing.Treating, 60);
        var kneeling = climb.Physics.Climber("pemba");
        climb.Until(() => climb.Physics.AidDue("anna") is null, Steps(10));

        Assert.Equal((0.0, true), (clipped.Side, clipped.OnTrail));
        Assert.Equal("fixed", clipped.First ?? clipped.Second);
        Assert.True(there);
        Assert.Equal(((string?)null, (string?)null, false), (kneeling.First, kneeling.Second, kneeling.OnTrail));
        Assert.True(Math.Abs(kneeling.Side - 4) <= 1.2);
        Assert.True(Assert.Single(climb.Physics.Climber("anna").Injuries).Splinted);
    }

    [Fact]
    public void CarriesThemBackOntoTheTrailsMiddleAndDownItToBaseCamp()
    {
        var climb = OffTheTrail();
        var carrying = climb.Until(() => climb.Physics.Climber("pemba").Carrying == "anna", Steps(60));
        var evacuated = Rescued.ComesTo(climb, SherpaDoing.Evacuated, 120);
        var pemba = climb.Physics.Climber("pemba");

        Assert.True(carrying);
        Assert.True(evacuated);
        var anna = climb.Physics.Climber("anna");
        Assert.Equal(((string?)null, true, 0.0), (anna.CarriedBy, anna.Down, anna.Side));
        Assert.Equal((0.0, true, 0.0), (pemba.Side, pemba.OnTrail, pemba.Across));
        Assert.Equal("fixed", pemba.First ?? pemba.Second);
    }
}

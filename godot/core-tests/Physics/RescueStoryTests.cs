using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>What rescue.story.test.ts's stories share: the numbers, the gear, the ground, and a fall
/// off an edge.</summary>
internal static class Rescue
{
    /// <summary>Nobody slips, and a landing hurts as the test says: from 5 m/s a sprain, from 7.7 a
    /// fracture, from 9.9 an open one, and 12 kills; every hard landing hurts, a leg on ground a
    /// climber could stand on and an arm on a face. A sprain halves the pace, and a wrap gives four
    /// fifths back.</summary>
    public static readonly SlopeSettings Hurts = TestMountain.Calm with
    {
        LethalLanding = 12,
        Injury = new InjurySettings(
            Sprain: 5,
            Fracture: 7.7,
            Open: 9.9,
            Unhurt: new UnhurtChances(Soft: 0, Hard: 0),
            Leg: new LegShares(Flat: 1, Steep: 0),
            Sore: 0.5,
            Wrapped: 0.8),
    };

    /// <summary>The same landings, which chance lets half of the climbers walk away from.</summary>
    public static readonly SlopeSettings ByChance = Hurts with
    {
        Injury = Hurts.Injury with { Unhurt = new UnhurtChances(Soft: 0.5, Hard: 0.5) },
    };

    /// <summary>The jumar and the axe, and the kits a rescuer carries.</summary>
    public static readonly Gear Rescuer = new(true, 1, FirstAid: true, RescueKit: true);

    public static readonly Gear FirstAider = new(true, 1, FirstAid: true);

    /// <summary>Flat ground to a step of ice <paramref name="height"/> high at x = 20, and flat on
    /// top. Anna stands on top, a metre back from its lip; Boris at its foot, 2 m out, with what
    /// <paramref name="gear"/> he carries.</summary>
    public static SlopeLayout Step(double height, Gear? gear = null) =>
        new(
            [new(0, 0), new(20, 0), new(20, height), new(40, height)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot + height),
            [new RopeLayout("top", 20 + height + 0.5, 20 + height + 8, 8)],
            [],
            [new ClimberLayout("anna", 20 + height + 1), new ClimberLayout("boris", 18, Gear: gear ?? Rescuer)]);

    /// <summary>Flat ground with a crevasse 3 m wide and 4.5 m deep, its lips 20 and 32 m along the
    /// ground and its floor from 24.5 to 27.5. Anna stands a metre from its near lip; Boris beside
    /// her.</summary>
    public static SlopeLayout Crevasse(Gear? gear = null) =>
        new(
            [new(0, 0), new(20, 0), new(20, -4.5), new(23, -4.5), new(23, 0), new(50, 0)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [],
            [],
            [new ClimberLayout("anna", 19), new ClimberLayout("boris", 18, Gear: gear ?? Rescuer)]);

    /// <summary>Anna walks off the edge ahead of her, with no rope, and stops where the fall leaves
    /// her.</summary>
    public static void FallOff(Climb climb, Direction direction)
    {
        climb.Play(1, [Walk("anna", direction)]);
        for (var step = 0; step < Steps(8); step += 1)
        {
            var anna = climb.Physics.Climber("anna");
            if ((anna.Falls.Count > 0 || anna.Dead) && !anna.Falling)
            {
                break;
            }
            climb.Play(1);
        }
        climb.Play(1, [Walk("anna", Direction.Stop)]);
    }
}

/// <summary>
/// A hard landing injures, by how fast the ice came up and how the climber came down on it (#241):
/// a sprain, a fracture, an open fracture, and past that the fall kills. A rope that holds the fall
/// hurts nobody.
/// </summary>
public class AHardLandingTests
{
    private static readonly SlopeSettings Hurts = Rescue.Hurts;

    [Fact]
    public void LeavesAClimberWhoDropsAMetreUnhurtAndSprainsTheAnkleOfOneWhoDropsTwo()
    {
        var low = new Climb(Hurts, Rescue.Step(1));
        var higher = new Climb(Hurts, Rescue.Step(2));
        Rescue.FallOff(low, Direction.Left);
        Rescue.FallOff(higher, Direction.Left);

        var unhurt = low.Physics.Climber("anna");
        Assert.Empty(unhurt.Injuries);
        Assert.False(unhurt.Down);
        Assert.False(unhurt.Dead);
        var sprained = higher.Physics.Climber("anna");
        var injury = Assert.Single(sprained.Injuries);
        Assert.Equal(InjuryPart.Leg, injury.Part);
        Assert.Equal(InjuryKind.Sprain, injury.Kind);
        Assert.False(injury.Splinted);
        Assert.False(sprained.Down);
        Assert.False(sprained.Falling);
    }

    [Fact]
    public void LimpsOnASprainedAnkleAtHalfThePace()
    {
        var sprained = new Climb(Hurts, Rescue.Step(2));
        var whole = new Climb(Hurts, Rescue.Step(1));
        foreach (var climb in new[] { sprained, whole })
        {
            Rescue.FallOff(climb, Direction.Left);
            var from = climb.Physics.Along("anna");
            climb.Play(Steps(4), [Walk("anna", Direction.Left)]);
            climb.Play(1, [Walk("anna", Direction.Stop)]);
            Expect.Close(climb == whole ? 4 : 2, from - climb.Physics.Along("anna"), 0);
        }
    }

    [Fact]
    public void BreaksALegOffAStepOf4mDownWhereTheyCameToRestAndNoStepFromThere()
    {
        var climb = new Climb(Hurts, Rescue.Step(4));
        Rescue.FallOff(climb, Direction.Left);
        var lies = climb.Physics.Along("anna");
        climb.Play(Steps(3), [Walk("anna", Direction.Left)]);
        var anna = climb.Physics.Climber("anna");

        var injury = Assert.Single(anna.Injuries);
        Assert.Equal(InjuryPart.Leg, injury.Part);
        Assert.Equal(InjuryKind.Fracture, injury.Kind);
        Assert.False(injury.Tourniquet);
        Assert.False(injury.Splinted);
        Assert.True(anna.Down);
        Assert.False(anna.Falling);
        Assert.False(anna.Dead);
        Assert.False(anna.Moving);
        Assert.Equal(lies, climb.Physics.Along("anna"));
        Assert.Single(anna.Falls);
        Assert.False(climb.Physics.Movable("anna"));
    }

    [Fact]
    public void BreaksTheBoneOpenOffAStepOf6mWhichBleedsAndKillsOffOneOf9()
    {
        var open = new Climb(Hurts, Rescue.Step(6));
        var deadly = new Climb(Hurts, Rescue.Step(9));
        Rescue.FallOff(open, Direction.Left);
        Rescue.FallOff(deadly, Direction.Left);

        var bleeding = open.Physics.Climber("anna");
        var injury = Assert.Single(bleeding.Injuries);
        Assert.Equal(InjuryKind.OpenFracture, injury.Kind);
        Assert.False(injury.Tourniquet);
        Assert.True(bleeding.Down);
        var due = open.Physics.AidDue("anna");
        Assert.NotNull(due);
        Assert.Equal(AidKind.Tourniquet, due.What);
        Assert.Equal(InjuryPart.Leg, due.Part);
        var killed = deadly.Physics.Climber("anna");
        Assert.True(killed.Dead);
        Assert.False(killed.Down);
        Assert.Empty(killed.Injuries);
    }

    [Fact]
    public void HurtsAnArmWhereTheClimberIsThrownAgainstAFaceOfIce()
    {
        // A wall 7.85 m high over a ramp of ice at 50°: she drops down the wall onto the ramp, which
        // throws her sideways, and slides on down it.
        var climb = new Climb(Hurts, Rescue.Step(15) with { Terrain = [new(0, 0), new(14, 0), new(20, 7.15), new(20, 15), new(40, 15)] });
        climb.Play(Steps(1.5), [Walk("anna", Direction.Left)]);
        InjuryPart? first = null;
        for (var step = 0; step < Steps(6) && first is null; step += 1)
        {
            climb.Play(1);
            first = climb.Physics.Climber("anna").Injuries.FirstOrDefault()?.Part;
        }

        Assert.Equal(InjuryPart.Arm, first);
        Assert.True(climb.Physics.Climber("anna").Y > 1);
    }

    [Fact]
    public void HurtsNobodyTheRopeHoldsOffALadderThatKillsTheOneWhoIsntClipped()
    {
        // A ladder over a crevasse 30 m deep, its rungs so icy that the first step slips.
        var icy = Hurts with { LadderSlipChance = [new(0, TestMountain.Sure)] };
        Climb Crossing() =>
            new(
                icy,
                TestMountain.Crevasse.Layout(
                    [new ClimberLayout("anna", 19.5)],
                    [new RopeLayout("across", 18, 85, 7.5)],
                    [new LadderLayout("ladder", 20, 83)]));
        var clipped = Crossing();
        var unclipped = Crossing();
        clipped.Play(Steps(1), [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second)]);
        clipped.Play(Steps(8), [Walk("anna", Direction.Right)]);
        unclipped.Play(Steps(8), [Walk("anna", Direction.Right)]);

        var held = clipped.Physics.Climber("anna");
        Assert.True(held.Hanging);
        Assert.Empty(held.Injuries);
        Assert.False(held.Dead);
        Assert.True(unclipped.Physics.Climber("anna").Dead);
    }

    [Fact]
    public void IsHowTheyCameDownWhichChanceHasOfTwentyWhoDrop4mSomeWalkAway()
    {
        var hurt = 0;
        for (var seed = 1; seed <= 20; seed += 1)
        {
            var climb = new Climb(Rescue.ByChance, Rescue.Step(4), seed);
            Rescue.FallOff(climb, Direction.Left);
            hurt += climb.Physics.Climber("anna").Injuries.Count;
        }
        Assert.True(hurt > 4);
        Assert.True(hurt < 16);
    }

    [Fact]
    public void IsTheSameOnTheSameSeedAndGoesOnFromASave()
    {
        var first = new Climb(Rescue.ByChance, Rescue.Step(4), 7);
        var second = new Climb(Rescue.ByChance, Rescue.Step(4), 7);
        Rescue.FallOff(first, Direction.Left);
        Rescue.FallOff(second, Direction.Left);
        var resumed = new Climb(Rescue.ByChance, first.ThroughJson());
        resumed.Play(Steps(1));
        second.Play(Steps(1));

        Expect.SameJson(second.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
    }
}

/// <summary>
/// First aid, where the casualty lies (#241): whoever holds the haul by them, a first-aid kit in
/// their pack, puts the tourniquet on what bleeds, then the splint on what's broken; a casualty
/// isn't moved before that.
/// </summary>
public class FirstAidTests
{
    private static readonly SlopeSettings Hurts = Rescue.Hurts;

    [Fact]
    public void IsTheTourniquetFirstOnALegThatBleedsThenTheSplintAndUsesTheKitUp()
    {
        var climb = new Climb(Hurts, Rescue.Step(6));
        Rescue.FallOff(climb, Direction.Left);
        climb.Play(Steps(3), [Walk("boris", Direction.Right)]);
        climb.Play(Steps(0.5), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        var during = climb.Physics.Climber("boris");
        climb.Play(Steps(0.6));
        var tourniquetOn = climb.Physics.Climber("anna");
        climb.Play(Steps(3.2));
        var anna = climb.Physics.Climber("anna");

        Assert.Equal(RescueKind.Aid, during.Helping?.Kind);
        Assert.Equal("anna", during.Helping?.Whom);
        Assert.False(during.Moving);
        var tied = Assert.Single(tourniquetOn.Injuries);
        Assert.True(tied.Tourniquet);
        Assert.False(tied.Splinted);
        Assert.Null(climb.Physics.AidDue("anna"));
        var treated = Assert.Single(anna.Injuries);
        Assert.True(treated.Tourniquet);
        Assert.True(treated.Splinted);
        Assert.True(climb.Physics.Movable("anna"));
        Assert.Equal(new KitsUsed(FirstAid: 1, RescueKit: 0), climb.Physics.KitsSpent("boris"));
    }

    [Fact]
    public void IsntGivenWithoutAFirstAidKitOrOutOfReachOrWithTheHaulLetGo()
    {
        var noKit = new Climb(Hurts, Rescue.Step(4, new Gear(true, 1)));
        var far = new Climb(Hurts, Rescue.Step(4));
        var letGo = new Climb(Hurts, Rescue.Step(4));
        foreach (var climb in new[] { noKit, far, letGo })
        {
            Rescue.FallOff(climb, Direction.Left);
        }
        noKit.Play(Steps(3), [Walk("boris", Direction.Right)]);
        noKit.Play(Steps(5), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        far.Play(Steps(5), [Haul("boris", true)]);
        letGo.Play(Steps(3), [Walk("boris", Direction.Right)]);
        letGo.Play(Steps(5), [Walk("boris", Direction.Stop)]);

        foreach (var climb in new[] { noKit, far, letGo })
        {
            Assert.False(Assert.Single(climb.Physics.Climber("anna").Injuries).Splinted);
            Assert.Null(climb.Physics.Climber("boris").Helping);
        }
    }

    [Fact]
    public void WrapsASprainAndGivesBackSomeOfThePace()
    {
        var climb = new Climb(Hurts, Rescue.Step(2));
        Rescue.FallOff(climb, Direction.Left);
        climb.Play(Steps(3), [Walk("boris", Direction.Right)]);
        climb.Play(Steps(2.2), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        climb.Play(1, [Haul("boris", false)]);
        var from = climb.Physics.Along("anna");
        climb.Play(Steps(5), [Walk("anna", Direction.Left)]);

        var injury = Assert.Single(climb.Physics.Climber("anna").Injuries);
        Assert.Equal(InjuryKind.Sprain, injury.Kind);
        Assert.True(injury.Splinted);
        Expect.Close(4, from - climb.Physics.Along("anna"), 0);
    }
}

/// <summary>
/// The carry (#241): a casualty who can't walk, once they can be moved, goes onto a rescuer's
/// back, and down the route with them, at the carry's share of their stride.
/// </summary>
public class ACasualtyOnARescuersBackTests
{
    private static readonly SlopeSettings Hurts = Rescue.Hurts;

    /// <summary>Anna with a broken leg at the foot of a 4 m step, splinted by Boris, who still holds
    /// the haul by her.</summary>
    private static Climb Splinted()
    {
        var climb = new Climb(Hurts, Rescue.Step(4));
        Rescue.FallOff(climb, Direction.Left);
        climb.Play(Steps(3), [Walk("boris", Direction.Right)]);
        climb.Play(Steps(3.2), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        return climb;
    }

    [Fact]
    public void IsLiftedThereOnceTheyreSplintedTheHaulHeldASecondMore()
    {
        var climb = Splinted();
        var before = climb.Physics.Climber("boris");
        climb.Play(Steps(1.1));
        var boris = climb.Physics.Climber("boris");
        var anna = climb.Physics.Climber("anna");

        Assert.Null(before.Carrying);
        Assert.Equal("anna", boris.Carrying);
        Assert.Equal("boris", anna.CarriedBy);
        Assert.False(anna.Down);
        Assert.Equal(boris.X, anna.X);
        Assert.Equal(boris.Y, anna.Y);
    }

    [Fact]
    public void CannotEnterATentWhileBeingCarried()
    {
        var climb = Splinted();
        climb.Play(Steps(1.1));
        var physics = climb.Physics;
        var clock = new MountainClock(60);
        var stores = new Everest.Simulation.Tests.TentWorld();
        var pitched = new TentStart([new TentCamp("base-camp", [physics.Along("boris")], null, null, false)], []);
        var tents = new Tents(Everest.Simulation.Tests.Camping.Numbers, clock, physics, stores, stores, pitched);
        var saved = climb.ThroughJson();
        var states = new Dictionary<string, System.Text.Json.JsonElement>(saved.Rules)
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-05-01", "22:00")),
        };
        var expedition = Expedition.Resume(saved with { Rules = states }, [clock, tents, physics]);
        Assert.Equal("boris", physics.Climber("anna").CarriedBy);

        expedition.Advance([new TentDoorway("anna", Going.In)]);

        Assert.Null(tents.Tent("anna"));
        Assert.False(physics.Climber("anna").Sheltered);
        Assert.Equal("boris", physics.Climber("anna").CarriedBy);
        Assert.Equal("anna", physics.Climber("boris").Carrying);
        Assert.Null(tents.Door("anna"));
    }

    [Fact]
    public void GoesWhereTheRescuerGoesAtHalfTheirStrideAllTheirPowerInEveryStep()
    {
        var climb = Splinted();
        climb.Play(Steps(1.1));
        var from = climb.Physics.Along("boris");
        climb.Play(Steps(4), [Haul("boris", false), Walk("boris", Direction.Left)]);
        var boris = climb.Physics.Climber("boris");
        var anna = climb.Physics.Climber("anna");

        Expect.Close(2, from - climb.Physics.Along("boris"), 1);
        Assert.True(boris.Moving);
        Assert.Equal(1, boris.Exertion);
        Assert.Equal(new Point(boris.X, boris.Y), new Point(anna.X, anna.Y));
        Expect.Close(climb.Physics.Along("boris"), climb.Physics.Along("anna"), 6);
    }

    [Fact]
    public void IsSetDownWhereTheRescuerStandsStillAndHoldsTheHaulAgain()
    {
        var climb = Splinted();
        climb.Play(Steps(1.1));
        climb.Play(Steps(4), [Haul("boris", false), Walk("boris", Direction.Left)]);
        climb.Play(Steps(1.1), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        climb.Play(Steps(1), [Haul("boris", false), Walk("boris", Direction.Left)]);
        var anna = climb.Physics.Climber("anna");

        Assert.Null(anna.CarriedBy);
        Assert.True(anna.Down);
        Assert.Null(climb.Physics.Climber("boris").Carrying);
        Assert.True(climb.Physics.Along("anna") > climb.Physics.Along("boris") + 0.5);
    }

    [Fact]
    public void StaysThereHoweverLongTheHaulThatLiftedThemIsHeldItsLetGoAndHeldAgainToSetThemDown()
    {
        var climb = Splinted();
        climb.Play(Steps(1.1));
        var lifted = climb.Physics.Climber("boris");
        climb.Play(Steps(6));
        var held = climb.Physics.Climber("boris");
        climb.Play(Steps(1.1), [Haul("boris", false)]);
        climb.Play(Steps(1.1), [Haul("boris", true)]);

        Assert.Equal("anna", lifted.Carrying);
        Assert.Equal("anna", held.Carrying);
        Assert.Null(held.Helping);
        Assert.True(held.HaulHeld);
        Assert.Null(climb.Physics.Climber("boris").Carrying);
        var anna = climb.Physics.Climber("anna");
        Assert.Null(anna.CarriedBy);
        Assert.True(anna.Down);
    }

    [Fact]
    public void StaysDownHoweverLongTheHaulThatSetThemDownIsHeldAndGoesOnFromASaveSo()
    {
        var climb = Splinted();
        climb.Play(Steps(1.1));
        climb.Play(Steps(0.5), [Haul("boris", false)]);
        climb.Play(Steps(1.1), [Haul("boris", true)]);
        var resumed = new Climb(Hurts, climb.ThroughJson());
        climb.Play(Steps(6));
        resumed.Play(Steps(6));
        var held = climb.Physics.Climber("boris");
        climb.Play(Steps(0.5), [Haul("boris", false)]);
        climb.Play(Steps(1.1), [Haul("boris", true)]);

        Assert.Null(held.Carrying);
        Assert.Null(held.Helping);
        Expect.SameJson(held, resumed.Physics.Climber("boris"));
        Assert.Equal("anna", climb.Physics.Climber("boris").Carrying);
    }

    [Fact]
    public void IsntLiftedBeforeTheSplintIsOnNorDoesACasualtyTakeAStepOnAnyonesBack()
    {
        var unsplinted = new Climb(Hurts, Rescue.Step(4, new Gear(true, 1)));
        Rescue.FallOff(unsplinted, Direction.Left);
        unsplinted.Play(Steps(3), [Walk("boris", Direction.Right)]);
        unsplinted.Play(Steps(4), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        var climb = Splinted();
        climb.Play(Steps(1.1));
        climb.Play(Steps(2), [Walk("anna", Direction.Right)]);

        Assert.Null(unsplinted.Physics.Climber("boris").Carrying);
        var anna = climb.Physics.Climber("anna");
        Assert.Equal("boris", anna.CarriedBy);
        Assert.False(anna.Moving);
    }

    [Fact]
    public void GoesOnFromASave()
    {
        var climb = Splinted();
        climb.Play(Steps(1.1));
        climb.Play(Steps(1), [Haul("boris", false), Walk("boris", Direction.Left)]);
        var resumed = new Climb(Hurts, climb.ThroughJson());
        resumed.Play(Steps(2));
        climb.Play(Steps(2));

        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Expect.SameJson(climb.Physics.Climber("boris"), resumed.Physics.Climber("boris"));
        Assert.Equal("boris", resumed.Physics.Climber("anna").CarriedBy);
    }
}

/// <summary>
/// Down into a crevasse after a climber (#241): they lie where the route doesn't reach, so a
/// rescuer with a rescue kit builds an anchor at the edge over them and throws a rope down, goes
/// down it to them, treats them, goes back up it and hauls them out.
/// </summary>
public class AClimberDownInACrevasseTests
{
    private static readonly SlopeSettings Hurts = Rescue.Hurts;

    /// <summary>Anna, who walked into the crevasse and broke her leg on its floor.</summary>
    private static Climb Fallen(Gear? gear = null)
    {
        var climb = new Climb(Hurts, Rescue.Crevasse(gear));
        Rescue.FallOff(climb, Direction.Right);
        return climb;
    }

    /// <summary>The same, the rescue line built by Boris at the lip over her.</summary>
    private static Climb Roped()
    {
        var climb = Fallen();
        climb.Play(Steps(2), [Walk("boris", Direction.Right)]);
        climb.Play(Steps(4.1), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        climb.Play(1, [Haul("boris", false)]);
        return climb;
    }

    /// <summary>The same, Boris down the line beside her, and her leg splinted.</summary>
    private static Climb Treated()
    {
        var climb = Roped();
        climb.Play(Steps(8), [Walk("boris", Direction.Down)]);
        climb.Play(Steps(3.2), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        climb.Play(1, [Haul("boris", false)]);
        return climb;
    }

    [Fact]
    public void LiesOnItsFloorWhereTheRouteDoesntReachAnEdgeToAnchorAtOnEachSide()
    {
        var climb = Fallen();
        var anna = climb.Physics.Climber("anna");

        Assert.True(anna.Down);
        Assert.Equal(-4.5, anna.Y);
        Assert.Equal(InjuryKind.Fracture, Assert.Single(anna.Injuries).Kind);
        Assert.True(climb.Physics.DeadEnd(climb.Physics.Along("anna")));
        Assert.Equal([20, 32], climb.Physics.AnchorSpots("anna"));
        Assert.Empty(climb.Physics.AnchorSpots("boris"));
    }

    [Fact]
    public void GetsARopeDownToThemFromTheEdgeTheHaulHeldThereByARescuerWithARescueKit()
    {
        var climb = Fallen();
        climb.Play(Steps(2), [Walk("boris", Direction.Right)]);
        climb.Play(Steps(2), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        var building = climb.Physics.Climber("boris");
        var half = climb.Physics.Lines;
        climb.Play(Steps(2.1));
        var line = climb.Physics.Lines[0];

        Assert.Equal(RescueKind.Anchor, building.Helping?.Kind);
        Assert.Equal("anna", building.Helping?.Whom);
        Assert.Equal(20, Assert.Single(half).Top);
        Expect.Close(0.5, half[0].Built, 6);
        Assert.Equal(20, line.Top);
        Assert.Equal(climb.Physics.Along("anna"), line.Foot);
        Assert.Equal(1, line.Built);
        Assert.Equal(new Point(20, 0), line.Shape[0]);
        Assert.Equal(-4.5, line.Shape[^1].Y);
        Assert.Equal(new KitsUsed(FirstAid: 0, RescueKit: 1), climb.Physics.KitsSpent("boris"));
    }

    [Fact]
    public void GetsNoRopeFromOneWhoCarriesNoRescueKitOrStandsBackFromTheEdge()
    {
        var noKit = Fallen(Rescue.FirstAider);
        var back = Fallen();
        noKit.Play(Steps(2), [Walk("boris", Direction.Right)]);
        noKit.Play(Steps(5), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        back.Play(Steps(5), [Haul("boris", true)]);

        Assert.Empty(noKit.Physics.Lines);
        Assert.Empty(back.Physics.Lines);
    }

    [Fact]
    public void IsReachedDownTheRopeAtTheRappelsSpeedHeldByItAllTheWay()
    {
        var climb = Roped();
        climb.Play(Steps(2), [Walk("boris", Direction.Down)]);
        var onTheWay = climb.Physics.Climber("boris");
        climb.Play(Steps(6));
        var down = climb.Physics.Climber("boris");

        Assert.True(onTheWay.Lowering);
        Assert.False(onTheWay.Falling);
        Assert.Equal(20, onTheWay.X);
        Assert.Equal("rescue-1", onTheWay.OnLine);
        Assert.True(onTheWay.Y < -1);
        Assert.True(onTheWay.Y > -3);
        Assert.False(down.Lowering);
        Assert.False(down.Falling);
        Assert.Equal(-4.5, down.Y);
        Assert.Null(down.OnLine);
        Assert.Empty(down.Falls);
        Expect.Close(climb.Physics.Along("anna"), climb.Physics.Along("boris"), 6);
    }

    [Fact]
    public void IsTreatedWhereTheyLieAndIsntLiftedThereTheWayOutIsTheRope()
    {
        var climb = Treated();
        climb.Play(Steps(3), [Haul("boris", true)]);

        Assert.True(climb.Physics.Movable("anna"));
        var boris = climb.Physics.Climber("boris");
        Assert.Null(boris.Carrying);
        Assert.Null(boris.Helping);
    }

    [Fact]
    public void IsHauledUpTheRopeFromItsAnchorToTheEdgeWhereTheyLieOnTheRoutesGround()
    {
        var climb = Treated();
        climb.Play(Steps(16), [Walk("boris", Direction.Up)]);
        var boris = climb.Physics.Climber("boris");
        climb.Play(Steps(6), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        var halfway = climb.Physics.Climber("anna");
        var hauling = climb.Physics.Climber("boris");
        for (var step = 0; step < Steps(12) && climb.Physics.Climber("anna").Hauled; step += 1)
        {
            climb.Play(1);
        }
        var anna = climb.Physics.Climber("anna");

        Assert.Equal(20, boris.X);
        Assert.Equal(0, boris.Y);
        Assert.False(boris.Lowering);
        Assert.Null(boris.OnLine);
        Assert.True(hauling.Hauling);
        Assert.Equal(RescueKind.LineHaul, hauling.Helping?.Kind);
        Assert.Equal("anna", hauling.Helping?.Whom);
        Assert.True(halfway.Hauled);
        Assert.Equal("rescue-1", halfway.OnLine);
        Assert.True(halfway.Down);
        Assert.True(halfway.Y > -4.5);
        Assert.True(halfway.Y < 0);
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
        Assert.False(anna.Hauled);
        Assert.Null(anna.OnLine);
        Assert.True(anna.Down);
        Assert.False(climb.Physics.DeadEnd(climb.Physics.Along("anna")));
    }

    [Fact]
    public void StaysWhereTheHaulStoppedHeldByTheRopeAndComesOnUpWhenItsTakenUpAgain()
    {
        var climb = Treated();
        climb.Play(Steps(16), [Walk("boris", Direction.Up)]);
        climb.Play(Steps(6), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        climb.Play(Steps(3), [Haul("boris", false)]);
        var held = climb.Physics.Climber("anna");
        var resumed = new Climb(Hurts, climb.ThroughJson());
        resumed.Play(Steps(12), [Haul("boris", true)]);

        Assert.True(held.Hauled);
        Assert.False(held.Falling);
        var anna = resumed.Physics.Climber("anna");
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
        Assert.Null(anna.OnLine);
    }

    [Fact]
    public void IsntHauledBeforeTheSplintIsOn()
    {
        var climb = Roped();
        climb.Play(Steps(6), [Haul("boris", true)]);

        var anna = climb.Physics.Climber("anna");
        Assert.Equal(-4.5, anna.Y);
        Assert.False(anna.Hauled);
        Assert.Null(climb.Physics.Climber("boris").Helping);
    }

    [Fact]
    public void GoesOntoTheRescuersBackAtTheEdgeAndAwayFromTheCrevasse()
    {
        var climb = Treated();
        climb.Play(Steps(16), [Walk("boris", Direction.Up)]);
        climb.Play(Steps(20), [Walk("boris", Direction.Stop), Haul("boris", true)]);
        climb.Play(Steps(4), [Haul("boris", false), Walk("boris", Direction.Left)]);

        Assert.Equal("boris", climb.Physics.Climber("anna").CarriedBy);
        Assert.True(climb.Physics.Along("anna") < 19);
        var boris = climb.Physics.Climber("boris");
        Assert.False(boris.Falling);
        Assert.False(boris.Lowering);
    }

    [Fact]
    public void LetsAClimberWhoIsWholeGoDownTheRopeAndBackUpItToo()
    {
        var climb = Roped();
        climb.Play(Steps(8), [Walk("boris", Direction.Down)]);
        climb.Play(Steps(14), [Walk("boris", Direction.Up)]);

        var boris = climb.Physics.Climber("boris");
        Assert.Equal(20, boris.X);
        Assert.Equal(0, boris.Y);
        Assert.Null(boris.OnLine);
        Assert.Empty(boris.Falls);
    }
}

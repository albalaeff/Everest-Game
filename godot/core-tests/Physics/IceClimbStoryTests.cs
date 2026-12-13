using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>What ice-climb.story.test.ts's stories share: the swings, the numbers, the gear, the
/// ground and the climb up a face.</summary>
internal static class OnTheIce
{
    /// <summary>The crampons kicked in at a point of the slope.</summary>
    public static GameAction Kick(string climber, double x, double y) => Swing(climber, x, y, ToolKind.Crampons);

    /// <summary>The tool in <paramref name="hand"/> swung in at a point of the slope (#344).</summary>
    public static GameAction SwingWith(string climber, Hand hand, double x, double y) => Swing(climber, x, y, hand: hand);

    /// <summary>Nobody slips. On the test mountain a pick goes in up to 2.2 m above the feet, bites
    /// poorly above 2 m, and the feet stop 1.4 m under it; two tools climb at 0.5 m/s and the axe
    /// alone at half that.</summary>
    public static readonly SlopeSettings Calm = TestMountain.Calm;

    /// <summary>The ice slips only on a pick that bites poorly, and then at once.</summary>
    public static readonly SlopeSettings PoorSlips = Calm with { IceClimb = Calm.IceClimb with { Slip = 1e-9, Poor = 1e18 } };

    /// <summary>A swing of the axe alone always comes off.</summary>
    public static readonly SlopeSettings BadSwings = Calm with { IceClimb = Calm.IceClimb with { SwingSlip = TestMountain.Sure } };

    public static readonly Gear TwoTools = new(true, 2);
    public static readonly Gear AxeAlone = new(true, 1);

    /// <summary>Flat ground to a wall of ice 6 m high at x = 20, and flat above it: its foot is
    /// 20 m along the ground, its lip 26. <paramref name="brittle"/> ice from 2.5 to 3.5 m up it,
    /// if asked for; a rope down it from a metre past the lip to a metre before the foot, if asked
    /// for.</summary>
    public static SlopeLayout Wall(Gear gear, double along = 20, bool brittle = false, bool roped = false) =>
        new(
            [new(0, 0), new(20, 0), new(20, 6), new(40, 6)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot + 6),
            roped ? [new RopeLayout("fixed", 19, 27, 8.5)] : [],
            [],
            [new ClimberLayout("anna", along, Gear: gear)],
            Brittle: brittle ? [new Stretch(22.5, 23.5)] : null);

    /// <summary>Flat ground with a crevasse 2 m wide and 6 m deep, from x = 20 to 22: its near lip
    /// is 20 m along the ground, its foot from 26 to 28, and its far lip 34.</summary>
    public static SlopeLayout Crevasse(double along, Gear gear) =>
        new(
            [new(0, 0), new(20, 0), new(20, -6), new(22, -6), new(22, 0), new(40, 0)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [],
            [],
            [new ClimberLayout("anna", along, Gear: gear)]);

    /// <summary>A crevasse 2 m wide and 30 m deep, from x = 20 to 22, a ladder across it from lip to
    /// lip (20 m along the ground to 82), and a rope along the ladder from 2 m before it to 2 m past
    /// it, 3 m slack: a climber who comes off the ladder on it hangs a few metres down, in reach of
    /// a wall.</summary>
    public static SlopeLayout Bridged(Gear gear) =>
        new(
            [new(0, 0), new(20, 0), new(20, -30), new(22, -30), new(22, 0), new(40, 0)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [new RopeLayout("fixed", 18, 84, 9)],
            [new LadderLayout("long", 20, 82)],
            [new ClimberLayout("anna", 20, Gear: gear)]);

    /// <summary>Climbs the face above Anna's feet, a pick at a time: each swung in 1.9 m above her
    /// feet, or <paramref name="over"/> the lip once that's within her reach, then up until the pick
    /// stops her. Says how many seconds it took, or infinity if she isn't off the ice after 20
    /// picks.</summary>
    public static double ClimbUp(Climb climb, double x, double lip, double over = 0.4)
    {
        var taken = 0;
        for (var pick = 0; pick < 20; pick += 1)
        {
            var y = climb.Physics.Climber("anna").Y;
            var place = y + 1.9 >= lip ? Swing("anna", x + over, lip) : Swing("anna", x, y + 1.9);
            climb.Play(1, [place, Walk("anna", Direction.Up)]);
            taken += 1;
            for (var step = 0; step < Steps(10); step += 1)
            {
                var before = climb.Physics.Climber("anna").Y;
                climb.Play(1);
                taken += 1;
                var anna = climb.Physics.Climber("anna");
                if (!anna.OnIce)
                {
                    return (double)taken / SimulationClock.StepsPerSecond;
                }
                if (anna.Y == before)
                {
                    break;
                }
            }
        }
        return double.PositiveInfinity;
    }

    /// <summary>A save as builds before the hands kept it (#344): its picks, and no word of whose
    /// they are.</summary>
    public static ExpeditionSave WithoutHands(ExpeditionSave save)
    {
        var node = JsonNode.Parse(JsonState.Text(save))!;
        Strip(node);
        return JsonSerializer.Deserialize<ExpeditionSave>(node.ToJsonString(), JsonState.Options)!;

        static void Strip(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject fields:
                    if (fields.ContainsKey("picks") && fields.ContainsKey("hands"))
                    {
                        fields.Remove("hands");
                    }
                    foreach (var (_, value) in fields.ToArray())
                    {
                        Strip(value);
                    }
                    break;
                case JsonArray items:
                    foreach (var item in items)
                    {
                        Strip(item);
                    }
                    break;
            }
        }
    }
}

/// <summary>
/// Ice too steep to walk is climbed on the tools: a pick swung in above, the feet walked up under
/// it on the front points, the next pick higher. The player places each pick, and the picks they
/// place decide how far they go and how surely.
/// </summary>
public class AWallOfIceOnTheToolsTests
{
    private static readonly SlopeSettings Calm = OnTheIce.Calm;

    [Fact]
    public void StopsAClimberWhoWalksIntoItAndTakesThemOntoItWithTheFirstPickTheySwingIn()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, along: 18));
        climb.Play(Steps(5), [Walk("anna", Direction.Right)]);
        var stopped = climb.Physics.Climber("anna");
        climb.Play(1, [Swing("anna", 20, 2)]);
        var onIt = climb.Physics.Climber("anna");

        Assert.Equal(20, stopped.X);
        Assert.Equal(0, stopped.Y);
        Assert.False(stopped.OnIce);
        Assert.False(stopped.Falling);
        Assert.Equal(20, onIt.X);
        Assert.True(onIt.OnIce);
        Assert.False(onIt.Falling);
        Assert.False(onIt.PickPoor);
        // On the pick from the step it went in: her feet only just leaving the ground under it.
        Assert.True(onIt.Y < 0.05);
        Assert.Equal([new Point(20, 2)], onIt.Picks);
    }

    [Fact]
    public void StepsThemUpUnderAPickThatBitesSoundlyOnTheirOwnUntilTheyHangFromItOnABentArmAndAKeyTakesThemOnToTheLockOff()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(5), [Swing("anna", 20, 2)]);
        var hanging = climb.Physics.Climber("anna");
        climb.Play(Steps(5), [Walk("anna", Direction.Up)]);
        var lockedOff = climb.Physics.Climber("anna");

        // 1.6 m under the pick, and then 1.4.
        Assert.True(hanging.OnIce);
        Assert.Equal(20, hanging.X);
        Assert.False(hanging.Falling);
        Expect.Close(0.4, hanging.Y, 9);
        Expect.Close(0.6, lockedOff.Y, 9);
    }

    [Fact]
    public void StepsThemUpUnderAPickOnlyOnceItHasBittenTheSwingsHalfASecondOn()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(Calm.IceClimb.Swing), [Swing("anna", 20, 2)]);
        var swinging = climb.Physics.Climber("anna");
        climb.Play(Steps(0.2));
        var stepping = climb.Physics.Climber("anna");

        Assert.True(swinging.OnIce);
        Assert.Equal(0, swinging.Y);
        Assert.True(stepping.Y > 0.05);
        Assert.True(stepping.Y < 0.4);
    }

    [Fact]
    public void LeavesThemWhereTheyAreOnAPickThatBitesPoorlyToSwingAgainOrMoveOnItAsTheyChoose()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(5), [Swing("anna", 20, 2.15)]);
        var onAPoorPick = climb.Physics.Climber("anna");
        climb.Play(Steps(5), [Swing("anna", 20, 1.9)]);
        var onASoundOne = climb.Physics.Climber("anna");

        Assert.True(onAPoorPick.OnIce);
        Assert.True(onAPoorPick.PickPoor);
        Assert.Equal(0, onAPoorPick.Y);
        Assert.True(onASoundOne.OnIce);
        Assert.False(onASoundOne.PickPoor);
        Expect.Close(0.3, onASoundOne.Y, 9);
    }

    [Fact]
    public void StopsTheStepUpAtAKeyThatPointsDownWhichTakesThemDownTheFace()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(5), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        climb.Play(Steps(5), [Swing("anna", 20, 2.6)]);
        var risen = climb.Physics.Climber("anna").Y;
        climb.Play(1, [Swing("anna", 20, risen + 2)]);
        climb.Play(Steps(0.2), [Walk("anna", Direction.Down)]);
        var turned = climb.Physics.Climber("anna").Y;
        climb.Play(Steps(1), [Walk("anna", Direction.Stop)]);

        Expect.Close(1.2, risen, 9);
        Assert.True(turned < risen + 0.03);
        Assert.Equal(turned, climb.Physics.Climber("anna").Y);
    }

    [Fact]
    public void IsClimbedAndToppedOutOnSwingsAloneOneHandsAndThenTheOthersWithNoKey()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        var hand = Hand.Right;
        var swings = 0;
        while (swings < 30 && climb.Physics.Climber("anna").Y < 6)
        {
            var y = climb.Physics.Climber("anna").Y;
            var place = y + 1.95 >= 6 ? OnTheIce.SwingWith("anna", hand, 20.4, 6) : OnTheIce.SwingWith("anna", hand, 20, y + 1.95);
            climb.Play(Steps(5), [place]);
            hand = hand == Hand.Right ? Hand.Left : Hand.Right;
            swings += 1;
        }

        // From the foot, 0.35 m a swing, the last over the lip.
        var anna = climb.Physics.Climber("anna");
        Assert.Equal(20, anna.X);
        Assert.Equal(6, anna.Y);
        Assert.False(anna.OnIce);
        Assert.False(anna.Falling);
        Assert.Empty(anna.Falls);
        Assert.Equal(13, swings);
    }

    [Fact]
    public void WalksTheirFeetUpUntilThePickIsAtTheirShoulderAndNoFurtherTillTheNextOneGoesIn()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(10), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        var lockedOff = climb.Physics.Climber("anna");
        climb.Play(Steps(10), [Swing("anna", 20, 2.5)]);
        var higher = climb.Physics.Climber("anna");

        Expect.Close(0.6, lockedOff.Y, 9);
        Assert.True(lockedOff.OnIce);
        Assert.Equal(20, lockedOff.X);
        Expect.Close(1.1, higher.Y, 9);
        // The pick before stays in the ice under the new one.
        Assert.Equal([2.5, 2], higher.Picks.Select(pick => pick.Y));
    }

    [Fact]
    public void TakesNoPickOutOfTheirReachTooHighOrTooLowAndNoneOffTheIce()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(1, [Swing("anna", 20, 2.5)]);
        var tooHigh = climb.Physics.Climber("anna").OnIce;
        climb.Play(1, [Swing("anna", 20, 1)]);
        var tooLow = climb.Physics.Climber("anna").OnIce;
        climb.Play(1, [Swing("anna", 18, 2)]);
        var inTheAir = climb.Physics.Climber("anna").OnIce;

        Assert.Equal([false, false, false], [tooHigh, tooLow, inTheAir]);
    }

    [Fact]
    public void TopsOutOverTheLipOnAPickPlantedPastItAndTheyWalkOn()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        var seconds = OnTheIce.ClimbUp(climb, 20, 6);
        var onTop = climb.Physics.Climber("anna");
        climb.Play(Steps(2), [Walk("anna", Direction.Right)]);

        Assert.True(seconds < 30);
        Assert.Equal(20, onTop.X);
        Assert.Equal(6, onTop.Y);
        Assert.False(onTop.OnIce);
        Assert.False(onTop.Falling);
        Assert.Empty(onTop.Falls);
        Assert.True(climb.Physics.Climber("anna").X > 21);
    }

    [Fact]
    public void LeavesAClimberOnTheirFeetOnTheLipWhenAPickIsSwungOverItOnceTheyreUp()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        OnTheIce.ClimbUp(climb, 20, 6);
        climb.Play(Steps(1), [Swing("anna", 20.4, 6), Walk("anna", Direction.Up)]);
        var swungAgain = climb.Physics.Climber("anna");
        climb.Play(Steps(2), [Walk("anna", Direction.Right)]);

        Assert.Equal(20, swungAgain.X);
        Assert.Equal(6, swungAgain.Y);
        Assert.False(swungAgain.OnIce);
        Assert.False(swungAgain.Falling);
        Assert.True(climb.Physics.Climber("anna").X > 21);
    }

    [Fact]
    public void IsClimbedOnTheIceAxeAloneAtHalfTheSpeedASinglePickInTheIce()
    {
        var twoTools = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        var axeAlone = new Climb(Calm, OnTheIce.Wall(OnTheIce.AxeAlone));
        axeAlone.Play(Steps(1), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        twoTools.Play(Steps(1), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        axeAlone.Play(Steps(5), [Swing("anna", 20, 2.25)]);

        Expect.Close(0.5, twoTools.Physics.Climber("anna").Y, 9);
        Assert.Equal([new Point(20, 2.25)], axeAlone.Physics.Climber("anna").Picks);
        Assert.True(
            OnTheIce.ClimbUp(new Climb(Calm, OnTheIce.Wall(OnTheIce.AxeAlone)), 20, 6)
                > 1.8 * OnTheIce.ClimbUp(new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools)), 20, 6));
    }

    [Fact]
    public void IsntClimbedWithNoToolAtAll()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(new Gear(true, 0)));
        climb.Play(Steps(2), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);

        var anna = climb.Physics.Climber("anna");
        Assert.False(anna.OnIce);
        Assert.Equal(0, anna.Y);
    }

    [Fact]
    public void SlipsAClimberWhoHangsStillOnTheirFrontPointsNowAndThenMoreOnTheAxeAloneAndNeverOneWhoClimbsOn()
    {
        // Standing still on the front points slips a twentieth of the time a second, on two tools.
        var tiring = Calm with { Footing = Calm.Footing with { Still = Calm.Footing.Still with { FrontPoints = 0.05 } } };
        var seeds = Enumerable.Range(1, 20).ToArray();
        bool HangsStill(Gear gear, int seed)
        {
            var climb = new Climb(tiring, OnTheIce.Wall(gear), seed);
            climb.Play(Steps(2), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
            climb.Play(Steps(10));
            var anna = climb.Physics.Climber("anna");
            return anna.Falling || anna.Falls.Count > 0;
        }
        var twoTools = seeds.Count(seed => HangsStill(OnTheIce.TwoTools, seed));
        var axeAlone = seeds.Count(seed => HangsStill(OnTheIce.AxeAlone, seed));
        var climbsOn = new Climb(tiring, OnTheIce.Wall(OnTheIce.TwoTools), 1);
        OnTheIce.ClimbUp(climbsOn, 20, 6);

        Assert.True(twoTools > 0);
        Assert.True(axeAlone > twoTools);
        Assert.Empty(climbsOn.Physics.Climber("anna").Falls);
    }

    [Fact]
    public void LetsAClimberWhoSlipsOffTheFaceOnARopeAnchoredAtItsFootDownToTheFootWhereTheyStand()
    {
        // The rope comes from the flat and ends half a metre up the face: no higher.
        var anchored = OnTheIce.Wall(OnTheIce.TwoTools) with { Ropes = [new RopeLayout("below", 15, 20.5, 6)] };
        var slipping = Calm with { Footing = Calm.Footing with { Still = Calm.Footing.Still with { FrontPoints = TestMountain.Sure } } };
        var climb = new Climb(slipping, anchored);
        climb.Play(1, [Clip("anna", Cowstail.First), Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        climb.Play(Steps(0.4));
        // Standing still 0.2 m up the face, short of where the rope holds her, the pick she swung
        // not yet bitten for her to step up under it on her own: her calves give.
        climb.Play(2, [Walk("anna", Direction.Stop)]);
        var hanging = climb.Physics.Climber("anna");
        climb.Play(Steps(10), [Walk("anna", Direction.Up)]);

        Assert.True(hanging.Falling);
        var anna = climb.Physics.Climber("anna");
        Assert.False(anna.Falling);
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
    }

    [Fact]
    public void TiresAClimberWhoHangsStillOnTheirTools()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(2), [Swing("anna", 20, 2)]);

        var anna = climb.Physics.Climber("anna");
        Assert.True(anna.OnIce);
        Assert.True(anna.Moving);
        Assert.Equal(Calm.IceClimb.Hang, anna.Exertion);
    }

    [Fact]
    public void GoesOnTheSameFromASaveMadeOnTheIce()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(1), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        var resumed = new Climb(Calm, climb.ThroughJson());
        climb.Play(Steps(3));
        resumed.Play(Steps(3));

        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Assert.True(resumed.Physics.Climber("anna").OnIce);
    }

    [Fact]
    public void GoesOnSteppingUpUnderAPickFromASaveMadeAsTheyDid()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(Steps(0.3), [Swing("anna", 20, 2)]);
        var resumed = new Climb(Calm, climb.ThroughJson());
        climb.Play(Steps(3));
        resumed.Play(Steps(3));

        Expect.SameJson(climb.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Expect.Close(0.4, resumed.Physics.Climber("anna").Y, 9);
    }
}

public class WhereThePickGoesInTests
{
    private static readonly SlopeSettings Calm = OnTheIce.Calm;

    [Fact]
    public void BitesPoorlyAtFullStretchAndInBrittleIce()
    {
        var stretched = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        stretched.Play(1, [Swing("anna", 20, 2.15)]);
        var brittle = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, brittle: true));
        brittle.Play(Steps(10), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        var sound = brittle.Physics.Climber("anna").PickPoor;
        // From 0.6 m up, a pick 2 m higher goes into the brittle ice, from 2.5 to 3.5 m up the wall.
        brittle.Play(1, [Swing("anna", 20, 2.6)]);

        Assert.True(stretched.Physics.Climber("anna").OnIce);
        Assert.True(stretched.Physics.Climber("anna").PickPoor);
        Assert.False(sound);
        Assert.True(brittle.Physics.Climber("anna").OnIce);
        Assert.True(brittle.Physics.Climber("anna").PickPoor);
    }

    [Fact]
    public void HoldsTheClimberWhoPlacesTheirPicksWellAndDropsTheOneWhoMovesOnAPoorOne()
    {
        var careful = new Climb(OnTheIce.PoorSlips, OnTheIce.Wall(OnTheIce.TwoTools));
        var seconds = OnTheIce.ClimbUp(careful, 20, 6);
        var careless = new Climb(OnTheIce.PoorSlips, OnTheIce.Wall(OnTheIce.TwoTools));
        careless.Play(Steps(2), [Swing("anna", 20, 2.15), Walk("anna", Direction.Up)]);

        Assert.True(seconds < 30);
        Assert.Empty(careful.Physics.Climber("anna").Falls);
        var anna = careless.Physics.Climber("anna");
        Assert.False(anna.OnIce);
        Assert.Equal(0, anna.Y);
        Assert.Single(anna.Falls);
    }

    [Fact]
    public void LeavesAClimberOnTheAxeAloneOnTheirFrontPointsAsItSwingsASwingThatComesOffIsAFall()
    {
        var axeAlone = new Climb(OnTheIce.BadSwings, OnTheIce.Wall(OnTheIce.AxeAlone));
        axeAlone.Play(Steps(3), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        var before = axeAlone.Physics.Climber("anna");
        axeAlone.Play(Steps(3), [Swing("anna", 20, before.Y + 2)]);
        var twoTools = new Climb(OnTheIce.BadSwings, OnTheIce.Wall(OnTheIce.TwoTools));
        twoTools.Play(Steps(3), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        twoTools.Play(Steps(3), [Swing("anna", 20, before.Y + 2)]);

        // The first pick goes in from the ground, on their feet.
        Assert.True(before.OnIce);
        var fell = axeAlone.Physics.Climber("anna");
        Assert.False(fell.OnIce);
        Assert.Equal(0, fell.Y);
        Assert.Single(fell.Falls);
        Assert.True(twoTools.Physics.Climber("anna").OnIce);
        Assert.Empty(twoTools.Physics.Climber("anna").Falls);
    }
}

public class DownTheIceTests
{
    private static readonly SlopeSettings Calm = OnTheIce.Calm;

    [Fact]
    public void StepsDownFromTheLipOntoTheFrontPointsTheAxePlantedOverItAndDownClimbsAPickAtATime()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, along: 26));
        climb.Play(Steps(10), [OnTheIce.Kick("anna", 20, 5), Walk("anna", Direction.Down)]);
        var underTheLip = climb.Physics.Climber("anna");
        for (var pick = 0; pick < 12 && climb.Physics.Climber("anna").OnIce; pick += 1)
        {
            var y = climb.Physics.Climber("anna").Y;
            climb.Play(Steps(5), [Swing("anna", 20, y + Calm.IceClimb.LockOff)]);
        }
        var atTheFoot = climb.Physics.Climber("anna");

        // Their arm straight under the axe: its reach below the lip.
        Assert.True(underTheLip.OnIce);
        Assert.Equal(20, underTheLip.X);
        Expect.Close(6 - Calm.IceClimb.Reach, underTheLip.Y, 9);
        Assert.False(atTheFoot.OnIce);
        Assert.False(atTheFoot.Falling);
        Assert.Equal(20, atTheFoot.X);
        Assert.Equal(0, atTheFoot.Y);
        Assert.Empty(atTheFoot.Falls);
    }

    [Fact]
    public void DoesntStepOffALipThatIsntOneOrWithTheCramponsPointedAnywhereElse()
    {
        var farFromTheLip = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, along: 30));
        farFromTheLip.Play(1, [OnTheIce.Kick("anna", 20, 5)]);
        var pointedAway = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, along: 26));
        pointedAway.Play(1, [OnTheIce.Kick("anna", 22, 6)]);

        Assert.False(farFromTheLip.Physics.Climber("anna").OnIce);
        Assert.False(pointedAway.Physics.Climber("anna").OnIce);
    }
}

/// <summary>
/// A tool in each hand (#344): the player names the hand that swings, its tool comes out of the
/// ice and goes in where it's swung, and the other hand's pick stays in. A swing that names no hand
/// takes the tools in turns, as climbers do and as Pemba's footwork always has.
/// </summary>
public class AToolInEachHandTests
{
    private static readonly SlopeSettings Calm = OnTheIce.Calm;

    [Fact]
    public void SwingsTheToolInTheHandNamedItGoesInWhereItsSwungTheOtherHandsStayingIn()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Left, 20, 2)]);
        var first = climb.Physics.Climber("anna");
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Right, 20, 1.75)]);
        var second = climb.Physics.Climber("anna");
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Right, 20, 1.5)]);
        var again = climb.Physics.Climber("anna");

        Assert.Equal([new Point(20, 2)], first.Picks);
        Assert.Equal([Hand.Left], first.PickHands);
        Assert.Equal([new Point(20, 1.75), new Point(20, 2)], second.Picks);
        Assert.Equal([Hand.Right, Hand.Left], second.PickHands);
        Assert.Equal([new Point(20, 1.5), new Point(20, 2)], again.Picks);
        Assert.Equal([Hand.Right, Hand.Left], again.PickHands);
    }

    [Fact]
    public void TakesTheToolsInTurnsWhenASwingNamesNoHandTheFirstInTheRight()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(1, [Swing("anna", 20, 1.5)]);
        climb.Play(1, [Swing("anna", 20, 1.75)]);
        var two = climb.Physics.Climber("anna");
        climb.Play(1, [Swing("anna", 20, 2)]);

        Assert.Equal([Hand.Left, Hand.Right], two.PickHands);
        var anna = climb.Physics.Climber("anna");
        Assert.Equal([new Point(20, 2), new Point(20, 1.75)], anna.Picks);
        Assert.Equal([Hand.Right, Hand.Left], anna.PickHands);
    }

    [Fact]
    public void DropsNowAndThenAClimberWhoSwingsWithNoOtherPickInTheIceAndNeverOneWhoKeepsOneIn()
    {
        var sameHand = new Climb(OnTheIce.BadSwings, OnTheIce.Wall(OnTheIce.TwoTools));
        sameHand.Play(Steps(3), [OnTheIce.SwingWith("anna", Hand.Left, 20, 2), Walk("anna", Direction.Up)]);
        var before = sameHand.Physics.Climber("anna");
        sameHand.Play(Steps(3), [OnTheIce.SwingWith("anna", Hand.Left, 20, before.Y + 2)]);
        var turns = new Climb(OnTheIce.BadSwings, OnTheIce.Wall(OnTheIce.TwoTools));
        turns.Play(Steps(3), [OnTheIce.SwingWith("anna", Hand.Left, 20, 2), Walk("anna", Direction.Up)]);
        turns.Play(1, [OnTheIce.SwingWith("anna", Hand.Right, 20, before.Y + 2)]);
        // The left again, the right's pick in the ice.
        turns.Play(Steps(3), [OnTheIce.SwingWith("anna", Hand.Left, 20, before.Y + 1.9)]);

        Assert.True(before.OnIce);
        var fell = sameHand.Physics.Climber("anna");
        Assert.False(fell.OnIce);
        Assert.Equal(0, fell.Y);
        Assert.Single(fell.Falls);
        var held = turns.Physics.Climber("anna");
        Assert.True(held.OnIce);
        Assert.Equal([Hand.Left, Hand.Right], held.PickHands);
        Assert.Empty(held.Falls);
    }

    [Fact]
    public void MovesTheAxeAloneIntoTheHandThatSwingsIt()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.AxeAlone));
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Right, 20, 1.5)]);
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Left, 20, 1.75)]);

        var anna = climb.Physics.Climber("anna");
        Assert.Equal([new Point(20, 1.75)], anna.Picks);
        Assert.Equal([Hand.Left], anna.PickHands);
    }

    [Fact]
    public void PlantsTheAxeOverTheLipInTheHandNamedSteppingDownOntoTheFace()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, along: 26));
        climb.Play(1, [Swing("anna", 20, 5, ToolKind.Crampons, Hand.Left)]);

        var anna = climb.Physics.Climber("anna");
        Assert.True(anna.OnIce);
        Assert.Equal([Hand.Left], anna.PickHands);
    }

    [Fact]
    public void KeepsWhoseEachPickIsInASaveAndGivesASaveFromBeforeTheHandsTheRightsFirst()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Left, 20, 1.5)]);
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Right, 20, 1.75)]);
        climb.Play(1, [OnTheIce.SwingWith("anna", Hand.Left, 20, 2)]);
        var saved = climb.ThroughJson();

        Assert.Equal([Hand.Left, Hand.Right], new Climb(Calm, saved).Physics.Climber("anna").PickHands);
        var old = new Climb(Calm, OnTheIce.WithoutHands(saved)).Physics.Climber("anna");
        Assert.True(old.OnIce);
        Assert.Equal([Hand.Right, Hand.Left], old.PickHands);
    }
}

/// <summary>
/// How a pick would bite, asked before it's swung (#344): the 3D picture's mark, in training,
/// shows where the next pick goes and how it bites, as the physics will judge it when it's swung.
/// </summary>
public class APickJudgedBeforeItsSwungTests
{
    private static readonly SlopeSettings Calm = OnTheIce.Calm;

    [Fact]
    public void BitesSoundlyWithinReachPoorlyAtFullStretchAndNotAtAllOutOfReachOrOffTheIce()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools));
        Bite? BiteAt(double y, double x = 20) => climb.Physics.PickBite("anna", new Swing(ToolKind.IceAxe, x, y));

        Assert.Equal(Bite.Sound, BiteAt(1.75));
        Assert.Equal(Bite.Poor, BiteAt(2.125));
        Assert.Null(BiteAt(2.5));
        Assert.Null(BiteAt(1));
        Assert.Null(BiteAt(0, 10));
        // Nothing swung.
        var anna = climb.Physics.Climber("anna");
        Assert.False(anna.OnIce);
        Assert.Empty(anna.Picks);
    }

    [Fact]
    public void BitesPoorlyInBrittleIceOnTheFaceAsTheyClimbIt()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, brittle: true));
        climb.Play(Steps(10), [Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        var y = climb.Physics.Climber("anna").Y;

        // From 0.6 m up, the brittle ice is 2.5 to 3.5 m up the wall.
        Assert.Equal(Bite.Sound, climb.Physics.PickBite("anna", new Swing(ToolKind.IceAxe, 20, y + 1.5)));
        Assert.Equal(Bite.Poor, climb.Physics.PickBite("anna", new Swing(ToolKind.IceAxe, 20, y + 2)));
    }

    [Fact]
    public void StepsDownFromALipSoundlyOntoItsFaceAndNowhereElse()
    {
        var climb = new Climb(Calm, OnTheIce.Wall(OnTheIce.TwoTools, along: 26));

        Assert.Equal(Bite.Sound, climb.Physics.PickBite("anna", new Swing(ToolKind.Crampons, 20, 5)));
        Assert.Null(climb.Physics.PickBite("anna", new Swing(ToolKind.Crampons, 22, 6)));
        Assert.False(climb.Physics.Climber("anna").OnIce);
    }
}

public class OutOfACrevasseOnTheToolsTests
{
    private static readonly SlopeSettings Calm = OnTheIce.Calm;

    [Fact]
    public void TakesAClimberAliveAtItsFootWithNoRopeUpItsWallAndOverTheLip()
    {
        var climb = new Climb(Calm, OnTheIce.Crevasse(27, OnTheIce.AxeAlone));
        var atTheFoot = climb.Physics.DeadEnd(27);
        climb.Play(Steps(4), [Walk("anna", Direction.Right)]);
        var atTheWall = climb.Physics.Climber("anna");
        var seconds = OnTheIce.ClimbUp(climb, 22, 0);

        Assert.True(atTheFoot);
        Assert.Equal(22, atTheWall.X);
        Assert.Equal(-6, atTheWall.Y);
        Assert.False(atTheWall.OnIce);
        Assert.True(seconds < 60);
        var anna = climb.Physics.Climber("anna");
        Assert.Equal(22, anna.X);
        Assert.Equal(0, anna.Y);
        Assert.False(anna.OnIce);
        Assert.False(climb.Physics.DeadEnd(climb.Physics.Along("anna")));
    }

    [Fact]
    public void PutsAClimberWhoHangsInOneOnACarabinerAloneWhichClimbsNoRopeOntoTheIce()
    {
        var climb = new Climb(TestMountain.IcyLadders, OnTheIce.Bridged(OnTheIce.TwoTools));
        climb.Play(Steps(2));
        climb.Play(Steps(8), [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        var hanging = climb.Physics.Climber("anna");
        climb.Play(Steps(20), [Walk("anna", Direction.Up)]);
        var still = climb.Physics.Climber("anna");
        var wall = still.X < 21 ? 20 : 22;
        climb.Play(1, [Swing("anna", wall, still.Y + 1.6)]);
        var onIt = climb.Physics.Climber("anna");
        var seconds = OnTheIce.ClimbUp(climb, wall, 0, wall == 20 ? -0.4 : 0.4);
        var @out = climb.Physics.Climber("anna");

        Assert.True(hanging.Falling);
        Assert.True(hanging.Hanging);
        Assert.Null(hanging.First);
        Assert.Equal("fixed", hanging.Second);
        Assert.True(hanging.Y < -2);
        Assert.True(still.Falling);
        Assert.True(still.Hanging);
        Expect.Close(hanging.Y, still.Y, 1);
        Assert.True(onIt.OnIce);
        Assert.False(onIt.Falling);
        Assert.Equal(wall, onIt.X);
        Assert.True(Assert.Single(onIt.Falls).Held);
        Assert.True(seconds < 60);
        Assert.False(@out.OnIce);
        Assert.False(@out.Falling);
        Assert.Equal(wall, @out.X);
        Assert.Equal(0, @out.Y);
    }

    [Fact]
    public void TakesThemUpTheRopeOnceTheJumarIsOnItAndNeverWithNoJumarInTheirPack()
    {
        var withJumar = new Climb(TestMountain.IcyLadders, OnTheIce.Bridged(OnTheIce.TwoTools));
        withJumar.Play(Steps(2));
        withJumar.Play(Steps(8), [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        withJumar.Play(Steps(30), [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);
        var without = new Climb(TestMountain.IcyLadders, OnTheIce.Bridged(new Gear(false, 2)));
        without.Play(Steps(2));
        without.Play(Steps(8), [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        without.Play(Steps(30), [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);

        var up = withJumar.Physics.Climber("anna");
        Assert.False(up.Falling);
        Assert.Equal(0, up.Y);
        Assert.True(Assert.Single(up.Falls).Held);
        var stuck = without.Physics.Climber("anna");
        Assert.True(stuck.Falling);
        Assert.True(stuck.Hanging);
        Assert.Equal("fixed", stuck.First);
    }

    [Fact]
    public void TakesAClimberWhoSlippedOffTheIceUpTheRopeOnTheJumarToTheTopOfTheFace()
    {
        var climb = new Climb(OnTheIce.PoorSlips, OnTheIce.Wall(OnTheIce.TwoTools, roped: true));
        climb.Play(Steps(3));
        climb.Play(
            Steps(1),
            [Clip("anna", Cowstail.First), Clip("anna", Cowstail.Second), Jumar("anna", true), Swing("anna", 20, 2), Walk("anna", Direction.Up)]);
        climb.Play(Steps(4), [Swing("anna", 20, 2.4)]);
        climb.Play(Steps(1), [Swing("anna", 20, climb.Physics.Climber("anna").Y + 2.15)]);
        climb.Play(Steps(6), [Jumar("anna", false)]);
        var slipped = climb.Physics.Climber("anna");
        climb.Play(Steps(30), [Walk("anna", Direction.Up)]);

        Assert.True(slipped.Falling);
        Assert.True(slipped.Hanging);
        var anna = climb.Physics.Climber("anna");
        Assert.False(anna.Falling);
        Assert.Equal(20, anna.X);
        Assert.Equal(6, anna.Y);
    }
}

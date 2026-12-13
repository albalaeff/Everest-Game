using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>
/// What training.story.test.ts's stories share. Training events on the ladders (#209): a ladder
/// staged to break creaks once a climber steps past the rung it breaks at, then breaks, and swings
/// down into the crevasse. The rope holds the climber who clipped in, and up they come to the lip,
/// by their own climb or hauled by a partner holding the haul at the lip; nobody crosses until two
/// of them haul the ladder back (#228).
/// </summary>
internal static class Training
{
    /// <summary>Nobody slips, a ladder creaks a second before it breaks and two at whole strides
    /// haul it back in 8 s, a whole stride hauls a partner at 0.5 m/s from 3 m, and a landing
    /// faster than 12 m/s, a drop of about 7 m, kills.</summary>
    public static readonly SlopeSettings Settings = TestMountain.Calm with
    {
        LadderBreak = new LadderBreakSettings(Creak: 1, Reset: 8, Overload: 0),
        LethalLanding = 12,
    };

    /// <summary>Flat to a crevasse 8 m wide and 30 m deep, from x = 20 to 28, and flat beyond: its
    /// near lip is 20 m along the ground, its far one 88.</summary>
    public static readonly Pair[] Wide = [new(0, 0), new(20, 0), new(20, -30), new(28, -30), new(28, 0), new(60, 0)];

    /// <summary>A ladder across it, staged to break 3 m out from the near lip.</summary>
    public static readonly LadderLayout Staged = new("long", 20, 88, Breaks: 3);

    /// <summary>A rope fixed along it, from 4 m before it to 4 m past it, a metre slack.</summary>
    public static readonly RopeLayout AlongIt = new("fixed", 16, 92, 17);

    /// <summary>The wide crevasse with its staged ladder, the rope along it, and these
    /// climbers.</summary>
    public static SlopeLayout OverTheCrevasse(IReadOnlyList<ClimberLayout> climbers) =>
        new(Wide, new SectionAltitude(TestMountain.Foot, TestMountain.Foot), [AlongIt], [Staged], climbers);

    /// <summary>Anna at the near lip, clipped to the rope and walking onto the ladder, and Boris
    /// behind her, <paramref name="back"/> metres along the ground. At 0.5 m/s she steps past its
    /// third metre at 6 s, it creaks, and it breaks a second later.</summary>
    public static Climb Crossing(double back = 18)
    {
        var climb = new Climb(Settings, OverTheCrevasse([new ClimberLayout("anna", 20), new ClimberLayout("boris", back)]));
        climb.Play(1, [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        return climb;
    }
}

public class ALadderStagedToBreakTests
{
    private static readonly SlopeSettings Settings = Training.Settings;

    [Fact]
    public void CreaksAsAClimberStepsPastTheRungItBreaksAtThenBreaksAndTheRopeHoldsTheOneClippedIn()
    {
        var climb = Training.Crossing();
        climb.Play(Steps(6.2));
        var creaking = climb.Physics.LadderCondition("long");
        climb.Play(Steps(1));
        var anna = climb.Physics.Climber("anna");

        Assert.Equal(LadderCondition.Creaking, creaking);
        Assert.Equal(LadderCondition.Broken, climb.Physics.LadderCondition("long"));
        // The end behind her tore free.
        Assert.Equal(LadderEnd.Start, climb.Physics.LadderTorn("long"));
        Assert.True(anna.Falling);
        Assert.Null(anna.Ladder);
        Assert.Equal("fixed", anna.Second);
        Assert.False(anna.Dead);
        climb.Play(Steps(3));
        Assert.True(climb.Physics.Climber("anna").Hanging);
        Assert.False(climb.Physics.Climber("anna").Dead);
    }

    [Fact]
    public void SaysWhereTheOneHangingWouldBeHauledUpToTheLipBehindThemAndNowhereForOneOnTheirFeet()
    {
        var climb = Training.Crossing();
        climb.Play(Steps(10));

        Assert.Equal(new Point(20, 0), climb.Physics.LiftPoint("anna"));
        Assert.Null(climb.Physics.LiftPoint("boris"));
    }

    [Fact]
    public void CreaksOnlyUnderAStepOfTheClimbersItsStagedForWhenItNamesThem()
    {
        static Climb StagedFor(IReadOnlyList<string> trainees)
        {
            var climb = new Climb(
                Settings,
                Training.OverTheCrevasse([new ClimberLayout("pemba", 20)]) with { Ladders = [Training.Staged with { Trainees = trainees }] });
            climb.Play(1, [Clip("pemba", Cowstail.Second), Walk("pemba", Direction.Right)]);
            climb.Play(Steps(8));
            return climb;
        }

        var guided = StagedFor(["anna"]);
        Assert.Equal(LadderCondition.Whole, guided.Physics.LadderCondition("long"));
        var pemba = guided.Physics.Climber("pemba");
        Assert.False(pemba.Falling);
        Assert.Equal("long", pemba.Ladder);
        Assert.Equal(LadderCondition.Broken, StagedFor(["pemba"]).Physics.LadderCondition("long"));
    }

    [Fact]
    public void DropsOneWhoIsntClippedInToTheCrevassesFloorToTheirDeath()
    {
        var climb = new Climb(Settings, Training.OverTheCrevasse([new ClimberLayout("anna", 20)]));
        climb.Play(Steps(15), [Walk("anna", Direction.Right)]);
        var anna = climb.Physics.Climber("anna");

        Assert.True(anna.Dead);
        Assert.Equal(-30, anna.Y);
        var fall = Assert.Single(anna.Falls);
        Assert.True(fall.Broke);
        Assert.False(fall.Held);
    }

    [Fact]
    public void BringsTheOneHangingBackUpTheRopeToTheLipBehindThemNotOntoTheBrokenLadder()
    {
        var climb = Training.Crossing();
        climb.Play(Steps(10));
        climb.Play(1, [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);
        climb.Play(Steps(20));
        var anna = climb.Physics.Climber("anna");

        Assert.False(anna.Falling);
        Assert.False(anna.Hanging);
        Assert.Null(anna.Ladder);
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
        var fall = Assert.Single(anna.Falls);
        Assert.True(fall.Broke);
        Assert.True(fall.Held);
        Assert.Null(fall.Pulled);
    }

    [Fact]
    public void IsStagedBetweenStepsByTheGodModeAsAScenarioStagesItAndCreaksUnderTheTraineesItNames()
    {
        var climb = new Climb(
            Settings,
            Training.OverTheCrevasse([new ClimberLayout("pemba", 20), new ClimberLayout("anna", 18)]) with
            {
                Ladders = [new LadderLayout("long", 20, 88)],
            });

        climb.Physics.StageBreak("long", 3, ["anna"]);
        climb.Play(1, [Clip("pemba", Cowstail.Second), Walk("pemba", Direction.Right)]);
        climb.Play(Steps(8));
        var underPemba = climb.Physics.LadderCondition("long");
        climb.Physics.Stand("pemba", 88, true);
        climb.Physics.Stand("anna", 20, true);
        climb.Play(1, [Jumar("anna", true), Walk("anna", Direction.Right)]);
        climb.Play(Steps(6.2));
        var creaking = climb.Physics.LadderCondition("long");
        climb.Play(Steps(1));

        Assert.Equal(LadderCondition.Whole, underPemba);
        Assert.Equal(LadderCondition.Creaking, creaking);
        Assert.Equal(LadderCondition.Broken, climb.Physics.LadderCondition("long"));
        var anna = climb.Physics.Climber("anna");
        Assert.True(anna.Falling);
        Assert.Equal("fixed", anna.Second);
    }

    [Fact]
    public void LiesAcrossAgainWholeStagedAgainAfterItBroke()
    {
        var climb = Training.Crossing();
        climb.Play(Steps(10));
        var broken = climb.Physics.LadderCondition("long");

        climb.Physics.StageBreak("long", 3, ["anna"]);

        Assert.Equal(LadderCondition.Broken, broken);
        Assert.Equal(LadderCondition.Whole, climb.Physics.LadderCondition("long"));
        Assert.Null(climb.Physics.LadderTorn("long"));
        var anna = climb.Physics.Climber("anna");
        Assert.True(anna.Hanging);
        Assert.Equal("fixed", anna.Second);
        Expect.Throws<ArgumentException>(() => climb.Physics.StageBreak("nowhere", 3, ["anna"]));
    }
}

public class AFallenLadderSetBackTests
{
    /// <summary>Anna, out of the crevasse at the near lip of the ladder that broke under her, and
    /// Boris <paramref name="boris"/> metres along the ground.</summary>
    private static Climb OutOfIt(double boris = 18)
    {
        var climb = Training.Crossing(boris);
        climb.Play(Steps(10));
        climb.Play(1, [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);
        climb.Play(Steps(16));
        climb.Play(1, [Walk("anna", Direction.Stop)]);
        return climb;
    }

    /// <summary>Both hold the haul.</summary>
    private static readonly GameAction[] BothHaul = [Haul("anna", true), Haul("boris", true)];

    [Fact]
    public void StaysDownHoweverLongTheyWaitAndLetsNobodyOntoIt()
    {
        var climb = OutOfIt();
        climb.Play(1, [Jumar("anna", true), Walk("anna", Direction.Right)]);
        climb.Play(Steps(90));

        Assert.Equal(LadderCondition.Broken, climb.Physics.LadderCondition("long"));
        Assert.Equal(0, climb.Physics.LadderRaised("long"));
        var anna = climb.Physics.Climber("anna");
        Assert.Equal(20, anna.X);
        Assert.Null(anna.Ladder);
        Assert.False(anna.Falling);
    }

    [Fact]
    public void ComesBackUpWhileTwoHoldTheHaulWithinReachOfItsEndsInItsTimeAtWholeStridesAndThenItHolds()
    {
        var climb = OutOfIt();
        climb.Play(1, BothHaul);
        climb.Play(Steps(4) - 1);
        var halfway = climb.Physics.LadderRaised("long");
        var hauling = new[] { "anna", "boris" }.Select(id => climb.Physics.Climber(id)).ToArray();
        climb.Play(Steps(4.2));
        var set = climb.Physics.LadderCondition("long");
        climb.Play(1, [Haul("anna", false), Haul("boris", false), Jumar("anna", true), Walk("anna", Direction.Right)]);
        climb.Play(Steps(30));

        Expect.Close(0.5, halfway, 2);
        foreach (var climber in hauling)
        {
            Assert.True(climber.Hauling);
            Assert.True(climber.HaulHeld);
            Assert.True(climber.Moving);
            Assert.Equal(1, climber.Exertion);
        }
        Assert.Equal(LadderCondition.Whole, set);
        Assert.Equal(0, climb.Physics.LadderRaised("long"));
        Assert.True(climb.Physics.Climber("anna").X > 28);
        Assert.Single(climb.Physics.Climber("anna").Falls);
    }

    [Fact]
    public void ComesBackUpAsWellWithOneAtEachLip()
    {
        var climb = OutOfIt(90);
        climb.Play(1, BothHaul);
        climb.Play(Steps(8.2));

        Assert.Equal(LadderCondition.Whole, climb.Physics.LadderCondition("long"));
    }

    [Fact]
    public void DoesntMoveForOneAloneNorForTwoOutOfReachOfItsEndsAndStaysWhereItCameToOnceTheyLetGo()
    {
        var alone = OutOfIt();
        alone.Play(1, [Haul("anna", true)]);
        alone.Play(Steps(10));
        var far = OutOfIt(10);
        far.Play(1, BothHaul);
        far.Play(Steps(10));
        var paused = OutOfIt();
        paused.Play(1, BothHaul);
        paused.Play(Steps(2));
        paused.Play(1, [Haul("boris", false)]);
        var partway = paused.Physics.LadderRaised("long");
        paused.Play(Steps(5));

        Assert.Equal(0, alone.Physics.LadderRaised("long"));
        var anna = alone.Physics.Climber("anna");
        Assert.False(anna.Hauling);
        Assert.True(anna.HaulHeld);
        Assert.Equal(0, far.Physics.LadderRaised("long"));
        Assert.True(partway > 0.2);
        Expect.Close(partway, paused.Physics.LadderRaised("long"), 9);
        Assert.Equal(LadderCondition.Broken, paused.Physics.LadderCondition("long"));
    }

    [Fact]
    public void ComesUpSlowerAtTheirStridesShareTwiceAsLongAtHalfAStrideEach()
    {
        var climb = OutOfIt();
        climb.Physics.Stride("anna", 0.5);
        climb.Physics.Stride("boris", 0.5);
        climb.Play(1, BothHaul);
        climb.Play(Steps(8) - 1);

        Expect.Close(0.5, climb.Physics.LadderRaised("long"), 2);
    }
}

public class HaulingAPartnerOutTests
{
    /// <summary>Anna hanging under the broken ladder, Boris <paramref name="back"/> metres along the
    /// ground.</summary>
    private static Climb HangingUnder(double back = 18)
    {
        var climb = Training.Crossing(back);
        climb.Play(Steps(10));
        return climb;
    }

    /// <summary>The seconds Anna takes to be on her feet from now, playing
    /// <paramref name="actions"/> first, up to 60.</summary>
    private static double OutIn(Climb climb, IReadOnlyList<GameAction> actions)
    {
        climb.Play(1, actions);
        for (var step = 1; step < Steps(60); step += 1)
        {
            if (!climb.Physics.Climber("anna").Falling)
            {
                return (double)step / SimulationClock.StepsPerSecond;
            }
            climb.Play(1);
        }
        return double.PositiveInfinity;
    }

    [Fact]
    public void HaulsTheOneHangingUpToTheLipWhileAPartnerThereHoldsTheHaulOnTheirOwnPower()
    {
        var climb = HangingUnder();
        climb.Play(1, [Haul("boris", true), Walk("boris", Direction.Right)]);
        climb.Play(Steps(1));
        var boris = climb.Physics.Climber("boris");
        var @out = OutIn(climb, []);
        var anna = climb.Physics.Climber("anna");

        Assert.True(boris.Hauling);
        Assert.True(boris.HaulHeld);
        Assert.True(boris.Moving);
        Assert.Equal(1, boris.Exertion);
        Assert.Equal(18, boris.X);
        Assert.True(@out < 30);
        Assert.False(anna.Falling);
        Assert.Equal(20, anna.X);
        Assert.Equal(0, anna.Y);
        // The fall says who pulled her out (#212).
        var fall = Assert.Single(anna.Falls);
        Assert.True(fall.Broke);
        Assert.True(fall.Held);
        Assert.True(fall.Pulled);
        Assert.Equal(["boris"], fall.PulledBy!);
        climb.Play(1);
        var after = climb.Physics.Climber("boris");
        Assert.False(after.Hauling);
        Assert.True(after.HaulHeld);
    }

    [Fact]
    public void BringsThemOutTwiceAsFastWithTheirOwnClimbAsWithEitherAlone()
    {
        var hauled = OutIn(HangingUnder(), [Haul("boris", true)]);
        var jumar = Clip("anna", Cowstail.First);
        var climbed = OutIn(HangingUnder(), [jumar, Walk("anna", Direction.Up)]);
        var both = OutIn(HangingUnder(), [Haul("boris", true), jumar, Walk("anna", Direction.Up)]);

        Expect.Close(climbed, hauled, 0);
        Assert.True(both < climbed * 0.6);
    }

    [Fact]
    public void DoesNothingFromOutOfReachOrOnceTheHaulIsLetGo()
    {
        var far = HangingUnder(10);
        far.Play(Steps(5), [Haul("boris", true)]);
        var near = HangingUnder();
        near.Play(Steps(1), [Haul("boris", true)]);
        var partway = near.Physics.Climber("anna").Y;
        near.Play(1, [Haul("boris", false)]);
        near.Play(Steps(3));

        Assert.False(far.Physics.Climber("boris").Hauling);
        var anna = far.Physics.Climber("anna");
        Assert.True(anna.Falling);
        Assert.True(anna.Hanging);
        Expect.Close(partway, near.Physics.Climber("anna").Y, 1);
    }
}

public class ASaveKeepsTheTrainingsLadderAndTheHaulTests
{
    private static readonly SlopeSettings Settings = Training.Settings;

    [Fact]
    public void GoesOnFromASaveMadeMidCreakMidBreakAndMidHaulAsItWouldHave()
    {
        var whole = Training.Crossing();
        var broken = Training.Crossing();
        whole.Play(Steps(6.5));
        broken.Play(Steps(6.5));
        var resumed = new Climb(Settings, broken.ThroughJson());
        foreach (var climb in new[] { whole, resumed })
        {
            climb.Play(Steps(4));
            climb.Play(1, [Haul("boris", true)]);
            climb.Play(Steps(3));
        }

        Assert.Equal(whole.Physics.LadderCondition("long"), resumed.Physics.LadderCondition("long"));
        Expect.SameJson(whole.Physics.Climber("anna"), resumed.Physics.Climber("anna"));
        Expect.SameJson(whole.Physics.Climber("boris"), resumed.Physics.Climber("boris"));
        Expect.SameJson(whole.Expedition.Save(), resumed.Expedition.Save());
    }

    [Fact]
    public void GoesOnFromASaveMadeWhileTheFallenLadderIsHauledBackAsItWouldHave()
    {
        static Climb Go(Climb climb)
        {
            climb.Play(Steps(10));
            climb.Play(1, [Clip("anna", Cowstail.First), Walk("anna", Direction.Up)]);
            climb.Play(Steps(16));
            climb.Play(1, [Walk("anna", Direction.Stop), Haul("anna", true), Haul("boris", true)]);
            climb.Play(Steps(3));
            return climb;
        }
        var whole = Go(Training.Crossing());
        var resumed = new Climb(Settings, Go(Training.Crossing()).ThroughJson());
        foreach (var climb in new[] { whole, resumed })
        {
            climb.Play(Steps(6));
        }

        Assert.Equal(whole.Physics.LadderRaised("long"), resumed.Physics.LadderRaised("long"));
        Assert.Equal(LadderCondition.Whole, resumed.Physics.LadderCondition("long"));
        Expect.SameJson(whole.Expedition.Save(), resumed.Expedition.Save());
    }
}

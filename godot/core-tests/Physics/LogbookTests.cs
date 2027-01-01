using System.Text.Json;
using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;
using static Everest.Physics.Testing.Story;

namespace Everest.Physics.Tests;

/// <summary>The clock, the hazards, the physics and the logbook, in the game's order: a hundred
/// metres of flat ground, where the logbook counts from 10 m to 90, a rope runs from 30 m to 40, blue
/// ice from 40 m to 50, and seracs stand over 60 m to 70.</summary>
internal sealed class Logged
{
    /// <summary>A mountain hour in six minutes of play.</summary>
    public const double Compression = 10;

    /// <summary>The mountain's seconds a second of play.</summary>
    public const double MountainSeconds = Compression;

    /// <summary>Seracs that never come down.</summary>
    private static readonly HazardOdds StillOdds = new(Rate: 0, Warmth: 1, Snow: 1, Wind: 1, Warning: 0, Fall: 0, Deadly: 0, DeadlyClipped: 0);

    private static readonly HazardSettings Settings = new(
        new Dictionary<HazardKind, HazardOdds>
        {
            [HazardKind.Serac] = StillOdds,
            [HazardKind.Avalanche] = StillOdds,
            [HazardKind.Crevasse] = StillOdds,
            [HazardKind.Cornice] = StillOdds,
        },
        new WarmthHours(6, 14, 20),
        new SunShares(0.5, 0),
        new HazardTraining(5));

    private static readonly SlopeLayout Layout = TestMountain.Flat.Layout(
        [new ClimberLayout("anna", 5)],
        [new RopeLayout("fixed", 30, 40, 11)],
        [],
        null,
        [new Stretch(40, 50)]);

    public Logged(IReadOnlyList<ClimberLayout>? climbers = null)
    {
        var layout = climbers is null ? Layout : Layout with { Climbers = climbers };
        var climberIds = layout.Climbers.Select(climber => climber.Id).ToArray();
        Clock = new MountainClock(Compression);
        Physics = new SlopePhysics(TestMountain.Calm);
        var hazards = new ObjectiveHazards(Settings, Clock, Physics);
        // Base Camp is the ground's first 8 m.
        Logbook = new Logbook(Physics, hazards, Clock, new Stretch(10, 90), 8);
        var scenario = new Scenario(1, climberIds, new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", "03:00")),
            [ObjectiveHazards.RuleName] = ObjectiveHazards.StartState(new HazardStart(
                HazardWeather.Clear,
                [new HazardZone("seracs", HazardKind.Serac, 60, 70)])),
            [SlopePhysics.RuleName] = SlopePhysics.StartState(layout),
            [Logbook.RuleName] = Logbook.StartState(climberIds),
        });
        Expedition = Expedition.Start(scenario, [Clock, hazards, Physics, Logbook]);
    }

    public MountainClock Clock { get; }

    public SlopePhysics Physics { get; }

    public Logbook Logbook { get; }

    public Expedition Expedition { get; }

    /// <summary>Plays <paramref name="steps"/> steps, with <paramref name="actions"/> in the
    /// first.</summary>
    public void Play(int steps, IReadOnlyList<GameAction>? actions = null)
    {
        Expedition.Advance(actions ?? []);
        for (var step = 1; step < steps; step += 1)
        {
            Expedition.Advance();
        }
    }

    /// <summary>Plays until anna is <paramref name="along"/> the ground, at most two minutes of
    /// play.</summary>
    public void WalkTo(double along)
    {
        for (var step = 0; step < 120 * SimulationClock.StepsPerSecond; step += 1)
        {
            if (Physics.Along("anna") >= along)
            {
                return;
            }
            Expedition.Advance();
        }
    }
}

public class LogbookWhatTheClimbWasTests
{
    [Fact]
    public void CountsNothingBeforeTheRouteNeedsARope()
    {
        var log = new Logged();
        log.Play(1, [Walk("anna", Direction.Right)]);
        log.WalkTo(9);
        var page = log.Logbook.Page("anna");

        Assert.Equal((0.0, 0.0), (page.Unclipped, page.Exposed));
    }

    [Fact]
    public void CountsTheTimeUnclippedOnTheRouteAndOnTheIceOfItAsWhereASlipWasAFall()
    {
        var log = new Logged();
        log.Play(1, [Walk("anna", Direction.Right)]);
        log.WalkTo(55);
        var page = log.Logbook.Page("anna");

        // 45 m at 1 m/s, the ice's 10 m of it: a mountain second for each of play, ten.
        Expect.Close(45 * Logged.MountainSeconds, page.Unclipped, -1);
        Expect.Close(10 * Logged.MountainSeconds, page.Exposed, -1);
    }

    [Fact]
    public void CountsNothingUnclippedWhileACowstailIsOnTheRope()
    {
        var log = new Logged();
        log.Play(1, [Walk("anna", Direction.Right)]);
        log.WalkTo(31);
        var before = log.Logbook.Page("anna").Unclipped;
        log.Play(1, [Clip("anna", Cowstail.Second)]);
        log.WalkTo(39);

        Expect.Close(before, log.Logbook.Page("anna").Unclipped, -1);
    }

    [Fact]
    public void CountsTheTimeUnderTheSeracsAndOfItTheTimeStandingStill()
    {
        var log = new Logged();
        log.Play(1, [Walk("anna", Direction.Right)]);
        log.WalkTo(65);
        log.Play(1, [Walk("anna", Direction.Stop)]);
        log.Play(3 * SimulationClock.StepsPerSecond);
        var page = log.Logbook.Page("anna");

        Expect.Close(8 * Logged.MountainSeconds, page.UnderSeracs, -1);
        Expect.Close(3 * Logged.MountainSeconds, page.Stopped, -1);
    }

    [Fact]
    public void WritesTheHourOfTheArrivalAndCountsNoMoreAfterIt()
    {
        var log = new Logged();
        log.Play(1, [Walk("anna", Direction.Right)]);
        log.WalkTo(91);
        log.Play(2);
        var page = log.Logbook.Page("anna");
        log.Play(5 * SimulationClock.StepsPerSecond);

        Assert.NotNull(page.Arrived);
        Assert.True(page.Arrived > 3 * 3600);
        Assert.Equal(page, log.Logbook.Page("anna"));
    }

    [Fact]
    public void WritesALaterDeathWithoutChangingTheRecordedArrivalOrExposure()
    {
        var log = new Logged();
        log.Play(1, [Walk("anna", Direction.Right)]);
        log.WalkTo(91);
        var arrived = log.Logbook.Page("anna");
        Assert.NotNull(arrived.Arrived);
        Assert.Null(arrived.Died);

        log.Physics.Kill("anna", log.Expedition.Step);
        log.Play(1);
        var died = log.Logbook.Page("anna");

        Assert.True(log.Physics.Climber("anna").Dead);
        Assert.True(log.Clock.TimeOfDay > arrived.Arrived.Value);
        Assert.Equal(arrived with { Died = log.Clock.TimeOfDay }, died);
        log.Play(5);
        Assert.Equal(died, log.Logbook.Page("anna"));
    }

    [Fact]
    public void GoesOnExactlyFromASave()
    {
        var log = new Logged();
        log.Play(1, [Walk("anna", Direction.Right)]);
        log.WalkTo(45);
        var saved = JsonState.Parse(log.Logbook.Save().GetRawText());
        var resumed = new Logged();
        resumed.Logbook.Load(saved);

        Assert.Equal(log.Logbook.Page("anna"), resumed.Logbook.Page("anna"));
    }

    [Fact]
    public void RefusesAClimberWithNoPage() =>
        Expect.Throws<ArgumentException>(() => new Logged().Logbook.Page("boris"), "boris has no page in the logbook");
}

public class LogbookAClimberCarriedDownHurtTests
{
    [Fact]
    public void WritesTheHourAClimberWithABrokenLegLiesInTheCampTheySetOffFromAndNoMore()
    {
        var log = new Logged();
        log.Play(20, [Walk("anna", Direction.Right)]);
        log.Physics.Injure("anna", InjuryPart.Leg, InjuryKind.Fracture, 20);
        log.Play(20);
        var hurt = log.Logbook.Page("anna");
        var saved = log.Expedition.Step;
        log.Play(200);
        var later = log.Logbook.Page("anna");

        Assert.True(log.Physics.Along("anna") < 8);
        Expect.Close(3 * 3600 + 21.0 / 20 * Logged.MountainSeconds, hurt.Evacuated ?? double.NaN, 0);
        Assert.Equal(((double?)null, (double?)null), (hurt.Arrived, hurt.Died));
        Assert.Equal(40, saved);
        Assert.Equal(hurt, later);
    }

    [Fact]
    public void RecordsAnEvacuationAfterReturningFromCampOne()
    {
        const string climber = "anna";
        var log = new Logged();
        log.Play(1, [Walk(climber, Direction.Right)]);
        log.WalkTo(91);
        var arrival = log.Logbook.Page(climber);
        Assert.NotNull(arrival.Arrived);

        log.Play(1, [Walk(climber, Direction.Left)]);
        for (var step = 0; step < 120 * SimulationClock.StepsPerSecond && log.Physics.Along(climber) > 7; step += 1)
        {
            log.Play(1);
        }
        log.Play(1, [Walk(climber, Direction.Stop)]);
        Assert.InRange(log.Physics.Along(climber), 0, 7);
        Assert.Equal(arrival, log.Logbook.Page(climber));

        log.Physics.Injure(climber, InjuryPart.Leg, InjuryKind.Fracture, log.Expedition.Step);
        log.Play(1);
        Assert.True(log.Physics.Climber(climber).Down);
        var evacuated = log.Logbook.Page(climber);
        Assert.Equal(arrival with { Evacuated = log.Clock.TimeOfDay }, evacuated);

        log.Play(20);
        Assert.Equal(evacuated, log.Logbook.Page(climber));
    }

    [Fact]
    public void CountsSeracExposureWithoutCountingACarriedClimberAsStoppedWhileMoving()
    {
        const string casualty = "anna";
        const string carrier = "boris";
        var log = new Logged(
            [new ClimberLayout(casualty, 65), new ClimberLayout(carrier, 64.5, Gear: Rescue.Rescuer)]);
        log.Physics.Injure(casualty, InjuryPart.Leg, InjuryKind.Fracture, log.Expedition.Step);
        log.Play(Steps(5), [Haul(carrier, true)]);
        Assert.Equal(carrier, log.Physics.Climber(casualty).CarriedBy);
        var before = log.Logbook.Page(casualty);

        log.Play(Steps(1), [Haul(carrier, false), Walk(carrier, Direction.Left)]);
        Assert.True(log.Physics.Climber(carrier).Moving);
        Assert.InRange(log.Physics.Along(casualty), 60, 70);
        var moving = log.Logbook.Page(casualty);

        Assert.True(moving.UnderSeracs > before.UnderSeracs);
        Assert.Equal(before.Stopped, moving.Stopped);

        log.Play(Steps(1), [Walk(carrier, Direction.Stop)]);
        Assert.Equal(carrier, log.Physics.Climber(casualty).CarriedBy);
        var stopped = log.Logbook.Page(casualty);
        Assert.True(stopped.Stopped > moving.Stopped);
    }

    [Fact]
    public void WritesNoneForOneWhoLiesHurtOnTheRouteNorForOneOnTheirFeetInTheCamp()
    {
        var log = new Logged();
        log.Play(40, [Walk("anna", Direction.Right)]);
        var inCamp = log.Logbook.Page("anna");
        log.WalkTo(20);
        log.Physics.Injure("anna", InjuryPart.Leg, InjuryKind.Fracture, 1);
        log.Play(40);

        Assert.Null(inCamp.Evacuated);
        Assert.Null(log.Logbook.Page("anna").Evacuated);
        Assert.True(log.Physics.Climber("anna").Down);
    }
}

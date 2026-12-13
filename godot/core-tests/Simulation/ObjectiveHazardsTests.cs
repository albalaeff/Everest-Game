using System.Text.Json;
using Everest.Replays;
using Everest.Simulation.Testing;
using Xunit;
using static Everest.Simulation.Tests.Exposed;

namespace Everest.Simulation.Tests;

/// <summary>What the hazards' tests share (<c>objective-hazards.test.ts</c>): the test's own
/// numbers, not the game's, which are the knowledge base's <c>hazards.*</c>. At a ratio of 10 a step
/// is half a mountain second, so 72 strikes an hour is a chance of 1 in 100 a step.</summary>
internal static class Exposed
{
    public const double Compression = 10;
    public const double Hour = 3600;

    /// <summary>Nobody it catches dies: the tests of who's caught leave death to the tests of
    /// death; and nothing falls from above but where a test says (#229). The numbers of the
    /// <c>HazardChance</c> tests, which share them today.</summary>
    public static readonly HazardSettings Settings = HazardChanceTests.Settings;

    /// <summary>Every step a climber spends under a serac, it goes, and comes down at once.</summary>
    public static readonly HazardSettings Certain = With(
        Settings,
        HazardKind.Serac,
        new HazardOdds(Rate: 100_000, Warmth: 1, Snow: 1, Wind: 1, Warning: 0, Fall: 0, Deadly: 0, DeadlyClipped: 0));

    /// <summary>The same serac, and it kills whoever it catches unclipped, and nobody on the rope.</summary>
    public static readonly HazardSettings Deadly = With(
        Certain,
        HazardKind.Serac,
        Certain.Kinds[HazardKind.Serac] with { Deadly = 1, DeadlyClipped = 0 });

    /// <summary>The same, with a crack five mountain seconds before it comes down: ten steps at 10.</summary>
    public static readonly HazardSettings Warned = With(
        Settings,
        HazardKind.Serac,
        Certain.Kinds[HazardKind.Serac] with { Warning = 5 });

    public static readonly HazardZone Serac = new("serac", HazardKind.Serac, 20, 30);
    public static readonly HazardZone Slope = new("slope", HazardKind.Avalanche, 50, 70);

    /// <summary><paramref name="settings"/> with <paramref name="kind"/>'s odds in place of its own.</summary>
    public static HazardSettings With(HazardSettings settings, HazardKind kind, HazardOdds odds) =>
        settings with { Kinds = new Dictionary<HazardKind, HazardOdds>(settings.Kinds) { [kind] = odds } };

    public static Scenario ScenarioOf(double seed, string time, HazardStart start) => new(
        seed,
        ["first", "second"],
        new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", time)),
            [ObjectiveHazards.RuleName] = ObjectiveHazards.StartState(start),
        });

    public static HazardStart Under(HazardZone zone, HazardWeather weather = HazardWeather.Clear) => new(weather, [zone]);
}

/// <summary>An expedition of the clock and the hazards alone, on ground a test moves its climbers on.</summary>
internal sealed class HazardExposure
{
    public HazardExposure(TestGround ground, string time, HazardStart start, HazardSettings? settings = null, double seed = 1)
    {
        Ground = ground;
        Hazards = new ObjectiveHazards(settings ?? Settings, Clock, ground);
        Expedition = Expedition.Start(ScenarioOf(seed, time, start), [Clock, Hazards]);
    }

    public MountainClock Clock { get; } = new(Compression);

    public TestGround Ground { get; }

    public ObjectiveHazards Hazards { get; }

    public Expedition Expedition { get; }

    public HazardExposure Play(int steps)
    {
        for (var step = 0; step < steps; step += 1)
        {
            Expedition.Advance();
        }
        return this;
    }
}

public class ObjectiveHazardsTests
{
    [Fact]
    public void FeelsTheSunsWarmthOnTheIceAtTheClocksHourInItsWeather()
    {
        var night = new HazardExposure(new TestGround(("first", 10), ("second", 40)), "04:00", Under(Serac));
        var noon = new HazardExposure(new TestGround(("first", 10), ("second", 40)), "14:00", Under(Serac));
        var cloudy = new HazardExposure(
            new TestGround(("first", 10), ("second", 40)),
            "14:00",
            Under(Serac, HazardWeather.Cloud));

        Assert.Equal(0, night.Hazards.Warmth);
        Expect.Close(1, noon.Hazards.Warmth, 3);
        Expect.Close(0.5, cloudy.Hazards.Warmth, 3);
    }

    [Fact]
    public void DrawsNothingWhileNobodyIsUnderAHazardSoTheRestOfTheGameDrawsAsBefore()
    {
        var away = new HazardExposure(new TestGround(("first", 10), ("second", 40)), "14:00", Under(Serac));
        var clockOnly = new MountainClock(Compression);
        var without = Expedition.Start(ScenarioOf(1, "14:00", Under(Serac)), [clockOnly]);

        away.Play(500);
        for (var step = 0; step < 500; step += 1)
        {
            without.Advance();
        }

        Assert.Empty(away.Hazards.Strikes);
        Assert.Equal(without.Save().Random, away.Expedition.Save().Random);
    }

    [Fact]
    public void StrikesAClimberUnderASeracInTheAfternoonSunFarMoreOftenThanBeforeDawn()
    {
        static TestGround Ground() => new(("first", 25), ("second", 0));
        var dawn = new HazardExposure(Ground(), "04:00", Under(Serac)).Play(2000);
        var afternoon = new HazardExposure(Ground(), "14:00", Under(Serac)).Play(2000);

        Assert.True(dawn.Hazards.Strikes.Count > 5);
        Assert.True(afternoon.Hazards.Strikes.Count > 3 * dawn.Hazards.Strikes.Count);
    }

    [Fact]
    public void BringsDownMoreAvalanchesInSnowThanOnAClearNight()
    {
        static TestGround Ground() => new(("first", 60), ("second", 0));
        var clear = new HazardExposure(Ground(), "02:00", Under(Slope)).Play(2000);
        var snow = new HazardExposure(Ground(), "02:00", Under(Slope, HazardWeather.Snow)).Play(2000);

        Assert.True(clear.Hazards.Strikes.Count > 5);
        Assert.True(snow.Hazards.Strikes.Count > 2 * clear.Hazards.Strikes.Count);
    }

    [Fact]
    public void KnocksEveryoneUnderTheZoneThatWentAndNobodyElseAndRecordsTheStrike()
    {
        var ground = new TestGround(("first", 22), ("second", 30));
        var start = new HazardStart(HazardWeather.Clear, [Serac, Slope]);
        var exposure = new HazardExposure(ground, "14:00", start, Certain);

        exposure.Play(1);

        Assert.Equal([("first", 0), ("second", 0)], ground.Knocks);
        Expect.SameJson<IReadOnlyList<Strike>>(
            [new Strike("serac", HazardKind.Serac, 0, 14 * Hour + Compression / 20, ["first", "second"], [])],
            exposure.Hazards.Strikes);
    }

    [Fact]
    public void KillsAClimberItCatchesAtItsKindsOddsTheRopeSavesFromTheFallNotTheIce()
    {
        var ground = new TestGround(("first", 22), ("second", 25));
        ground.Clip("second");
        var exposure = new HazardExposure(ground, "14:00", Under(Serac), Deadly);

        exposure.Play(1);

        Assert.Equal([("first", 0)], ground.Kills);
        Assert.Equal([("second", 0)], ground.Knocks);
        var strike = Assert.Single(exposure.Hazards.Strikes);
        Assert.Equal(["first", "second"], strike.Climbers);
        Assert.Equal(["first"], strike.Killed);
    }

    [Fact]
    public void KillsAboutTheShareOfThoseCaughtItsOddsSay()
    {
        var halfDeadly = With(Certain, HazardKind.Serac, Certain.Kinds[HazardKind.Serac] with { Deadly = 0.5 });
        var ground = new TestGround(("first", 25), ("second", 0));
        new HazardExposure(ground, "04:00", Under(Serac), halfDeadly).Play(400);

        Assert.Equal(400, ground.Kills.Count + ground.Knocks.Count);
        Assert.True(ground.Kills.Count > 150);
        Assert.True(ground.Kills.Count < 250);
    }

    [Fact]
    public void LetsASeracsIceFallItsFallsTimeAfterTheCrackLifeSizeAndSaysWhenItBreaksOff()
    {
        var falling = With(Warned, HazardKind.Serac, Warned.Kinds[HazardKind.Serac] with { Fall = 1 });
        var ground = new TestGround(("first", 25), ("second", 0));
        var exposure = new HazardExposure(ground, "14:00", Under(Serac), falling);

        exposure.Play(1);
        var warned = exposure.Hazards.Warnings;
        exposure.Play(29);
        var before = exposure.Hazards.Strikes.Count;
        exposure.Play(1);

        // Ten steps of crack, then a second of play, twenty steps, as the ice falls.
        Assert.Equal([new Warning("serac", HazardKind.Serac, 0, 10, 30)], warned);
        Assert.Equal(0, before);
        var strike = Assert.Single(exposure.Hazards.Strikes);
        Assert.Equal(30, strike.Step);
        Assert.Equal(["first"], strike.Climbers);
    }

    [Fact]
    public void WarnsBeforeASeracComesDownAndSparesWhoeverGetsClearInTime()
    {
        var ground = new TestGround(("first", 22), ("second", 28));
        var exposure = new HazardExposure(ground, "14:00", Under(Serac), Warned);

        exposure.Play(1);
        var (warnings, at) = (exposure.Hazards.Warnings, exposure.Hazards.WarningAt(25));
        ground.Put("first", 35);
        exposure.Play(9);
        var before = exposure.Hazards.Strikes.Count;
        exposure.Play(1);

        Assert.Equal([new Warning("serac", HazardKind.Serac, 0, null, 10)], warnings);
        Assert.Equal(HazardKind.Serac, at);
        Assert.Null(exposure.Hazards.WarningAt(40));
        Assert.Equal(0, before);
        Assert.Equal([("second", 10)], ground.Knocks);
        var strike = Assert.Single(exposure.Hazards.Strikes);
        Assert.Equal(10, strike.Step);
        Assert.Equal(["second"], strike.Climbers);
        Assert.Empty(exposure.Hazards.Warnings);
        Assert.Null(exposure.Hazards.WarningAt(25));
    }

    [Fact]
    public void ComesDownAfterItsWarningEvenOnceEveryoneIsClearANearMissKept()
    {
        var ground = new TestGround(("first", 22), ("second", 0));
        var exposure = new HazardExposure(ground, "14:00", Under(Serac), Warned);

        exposure.Play(1);
        ground.Put("first", 10);
        exposure.Play(10);

        Assert.Empty(ground.Knocks);
        var strike = Assert.Single(exposure.Hazards.Strikes);
        Assert.Equal("serac", strike.Zone);
        Assert.Equal(10, strike.Step);
        Assert.Empty(strike.Climbers);
    }

    [Fact]
    public void GivesNoWarningWhereItsKindHasNoneASnowBridgeGivesWayAtOnce()
    {
        var bridge = new HazardZone("bridge", HazardKind.Crevasse, 20, 30);
        var settings = With(Settings, HazardKind.Crevasse, Certain.Kinds[HazardKind.Serac]);
        var ground = new TestGround(("first", 25), ("second", 0));
        var exposure = new HazardExposure(ground, "04:00", Under(bridge), settings);

        exposure.Play(1);

        Assert.Empty(exposure.Hazards.Warnings);
        Assert.Equal([("first", 0)], ground.Knocks);
    }

    [Fact]
    public void GoesOnFromASaveAsItWouldHaveItsStrikesKept()
    {
        static TestGround Ground() => new(("first", 25), ("second", 60));
        var start = new HazardStart(HazardWeather.Snow, [Serac, Slope]);
        var unbroken = new HazardExposure(Ground(), "13:00", start).Play(1200);
        var broken = new HazardExposure(Ground(), "13:00", start).Play(600);
        var clock = new MountainClock(Compression);
        var resumedGround = Ground();
        var hazards = new ObjectiveHazards(Settings, clock, resumedGround);
        var resumed = Expedition.Resume(broken.Expedition.Save(), [clock, hazards]);

        for (var step = 600; step < 1200; step += 1)
        {
            resumed.Advance();
        }

        Assert.NotEmpty(unbroken.Hazards.Strikes);
        Expect.SameJson(unbroken.Hazards.Strikes, hazards.Strikes);
        Expect.SameJson(unbroken.Expedition.Save(), resumed.Save());
    }

    [Fact]
    public void KeepsTheWeatherTheScenarioSetsAndItsZones()
    {
        var exposure = new HazardExposure(new TestGround(), "04:00", Under(Slope, HazardWeather.Wind));

        Assert.Equal(HazardWeather.Wind, exposure.Hazards.Weather);
        Assert.Equal([Slope], exposure.Hazards.Zones);
    }

    [Fact]
    public void RefusesAZoneThatEndsWhereItBeginsOrAWeatherItDoesNotKnow()
    {
        var backwards = Serac with { From = 30, To = 20 };
        Expect.Throws<ArgumentException>(
            () => ObjectiveHazards.StartState(Under(backwards)),
            "The zone serac has to run forward along the ground, not 30–20 m");
        Expect.Throws<ArgumentException>(
            () => ObjectiveHazards.StartState(new HazardStart((HazardWeather)99, [])),
            "The hazards don't know the weather 99");
        // A weather the hazards don't know comes only from JSON in C#, which doesn't read it.
        Expect.Throws<JsonException>(() => JsonState.To<HazardStart>(JsonState.Parse("""{"weather":"fog","zones":[]}""")));
    }
}

public class ObjectiveHazardsACollapseStagedForTrainingTests
{
    /// <summary>A serac staged to come down on 40 to 48 m along, cracking once a climber comes
    /// within 3 m.</summary>
    private static readonly HazardEvent Collapse = new("collapse", HazardKind.Serac, 40, 48, Lead: 3);

    /// <summary>Its crack runs five mountain seconds: ten steps at 10.</summary>
    private static HazardStart Staged(IReadOnlyList<HazardZone>? zones = null) =>
        new(HazardWeather.Clear, zones ?? [], [Collapse]);

    [Fact]
    public void CracksAsLongAsItDoesThenLetsItsIceFallItsFallsTimeLifeSize()
    {
        var falling = With(Settings, HazardKind.Serac, Settings.Kinds[HazardKind.Serac] with { Fall = 0.5 });
        var ground = new TestGround(("first", 37.5), ("second", 0));
        var exposure = new HazardExposure(ground, "04:00", Staged(), falling);

        exposure.Play(1);
        var cracking = exposure.Hazards.Warnings;
        ground.Put("first", 42);
        exposure.Play(20);

        Assert.Equal([new Warning("collapse", HazardKind.Serac, 0, 10, 20)], cracking);
        Assert.Equal([("first", 20)], ground.Knocks);
    }

    [Fact]
    public void CracksAsTheFirstClimberComesWithinItsLeadAndComesDownOnItsStretchWhenTheCrackRunsOut()
    {
        var ground = new TestGround(("first", 30), ("second", 0));
        var exposure = new HazardExposure(ground, "04:00", Staged());

        exposure.Play(5);
        var quiet = exposure.Hazards.Warnings;
        ground.Put("first", 37.5);
        exposure.Play(1);
        var (cracking, at) = (exposure.Hazards.Warnings, exposure.Hazards.WarningAt(38));
        ground.Put("first", 42);
        exposure.Play(10);

        Assert.Empty(quiet);
        Assert.Equal([new Warning("collapse", HazardKind.Serac, 5, null, 15)], cracking);
        Assert.Equal(HazardKind.Serac, at);
        Assert.Equal([("first", 15)], ground.Knocks);
        Expect.SameJson<IReadOnlyList<Strike>>(
            [new Strike("collapse", HazardKind.Serac, 15, 4 * Hour + 8, ["first"], [], Training: true)],
            exposure.Hazards.Strikes);
    }

    [Fact]
    public void CracksOnlyAsOneOfTheClimbersItsStagedForComesNearWhenItNamesThem()
    {
        var ground = new TestGround(("first", 38), ("second", 0));
        var exposure = new HazardExposure(ground, "04:00", Staged() with { Events = [Collapse with { Trainees = ["second"] }] });

        exposure.Play(3);
        var ahead = exposure.Hazards.Warnings;
        ground.Put("second", 37.5);
        exposure.Play(1);

        Assert.Empty(ahead);
        var warning = Assert.Single(exposure.Hazards.Warnings);
        Assert.Equal("collapse", warning.Zone);
        Assert.Equal(3, warning.Began);
    }

    [Fact]
    public void SparesAClimberWhoStopsShortOfItOrBacksOffAndComesDownAllTheSame()
    {
        var ground = new TestGround(("first", 38), ("second", 0));
        var exposure = new HazardExposure(ground, "04:00", Staged());

        exposure.Play(1);
        ground.Put("first", 35);
        exposure.Play(10);

        Assert.Empty(ground.Knocks);
        var strike = Assert.Single(exposure.Hazards.Strikes);
        Assert.Equal("collapse", strike.Zone);
        Assert.Empty(strike.Climbers);
    }

    [Fact]
    public void GoesOnceAClimberComingBackPastItLaterSetsNothingOff()
    {
        var ground = new TestGround(("first", 38), ("second", 0));
        var exposure = new HazardExposure(ground, "04:00", Staged());

        exposure.Play(20);
        ground.Put("first", 44);
        exposure.Play(40);

        Assert.Single(exposure.Hazards.Strikes);
        Assert.Empty(exposure.Hazards.Warnings);
    }

    [Fact]
    public void DrawsNothingToGoTheZonesChancesComeOutAsTheyWouldWithoutIt()
    {
        static TestGround Ground() => new(("first", 25), ("second", 39));
        var without = new HazardExposure(Ground(), "13:00", Under(Serac)).Play(400);
        var withIt = new HazardExposure(Ground(), "13:00", Staged([Serac])).Play(400);

        static IReadOnlyList<Strike> Zones(HazardExposure exposure) =>
            [.. exposure.Hazards.Strikes.Where(strike => strike.Zone == "serac")];
        Expect.SameJson(Zones(without), Zones(withIt));
        Assert.Contains(withIt.Hazards.Strikes, strike => strike.Zone == "collapse");
    }

    [Fact]
    public void GoesOnFromASaveAsItWouldHaveItsCrackAndItsStrikeKept()
    {
        static TestGround Ground() => new(("first", 38), ("second", 0));
        var unbroken = new HazardExposure(Ground(), "04:00", Staged()).Play(30);
        var broken = new HazardExposure(Ground(), "04:00", Staged()).Play(5);
        var clock = new MountainClock(Compression);
        var hazards = new ObjectiveHazards(Settings, clock, Ground());
        var resumed = Expedition.Resume(broken.Expedition.Save(), [clock, hazards]);
        for (var step = 5; step < 30; step += 1)
        {
            resumed.Advance();
        }

        Assert.Equal([Collapse], hazards.Events);
        Expect.SameJson(unbroken.Expedition.Save(), resumed.Save());
    }

    [Fact]
    public void GoesOnFromASaveOfABuildBeforeTrainingEventsWithNone()
    {
        var exposure = new HazardExposure(new TestGround(("first", 38)), "04:00", Under(Serac));
        var save = exposure.Expedition.Save();

        Assert.False(save.Rules[ObjectiveHazards.RuleName].TryGetProperty("events", out _));
        Assert.Empty(exposure.Hazards.Events);
    }

    [Fact]
    public void RefusesAnEventThatIsNotAStretchOrAHazardItDoesNotKnow()
    {
        var backwards = Collapse with { From = 48, To = 40 };
        Expect.Throws<ArgumentException>(
            () => ObjectiveHazards.StartState(Staged() with { Events = [backwards] }),
            "The training event collapse is no stretch a hazard comes down on");
        var flood = Collapse with { Kind = (HazardKind)99 };
        Expect.Throws<ArgumentException>(
            () => ObjectiveHazards.StartState(Staged() with { Events = [flood] }),
            "The training event collapse is no stretch a hazard comes down on");
        // A hazard the game doesn't know comes only from JSON in C#, which doesn't read it.
        Expect.Throws<JsonException>(() => JsonState.To<HazardEvent>(JsonState.Parse(
            """{"id":"collapse","kind":"flood","from":40,"to":48,"lead":3}""")));
    }
}

public class ObjectiveHazardsStagedBetweenStepsByTheGodModeTests
{
    private static readonly HazardEvent OverThem = new("god-serac-1", HazardKind.Serac, 38, 42, Lead: 3);

    [Fact]
    public void StagesACollapseAsAScenarioDoesItCracksWithAClimberOnItAndComesDownOnItsStretch()
    {
        var ground = new TestGround(("first", 40), ("second", 0));
        var exposure = new HazardExposure(ground, "04:00", Under(Slope));
        exposure.Play(3);

        exposure.Hazards.StageEvent(OverThem);
        exposure.Play(1);
        var cracking = exposure.Hazards.Warnings;
        exposure.Play(10);

        Assert.Equal([OverThem], exposure.Hazards.Events);
        Assert.Equal([new Warning("god-serac-1", HazardKind.Serac, 3, null, 13)], cracking);
        Assert.Equal([("first", 13)], ground.Knocks);
        var strike = Assert.Single(exposure.Hazards.Strikes);
        Assert.Equal("god-serac-1", strike.Zone);
        Assert.Equal(["first"], strike.Climbers);
        Assert.True(strike.Training);
    }

    [Fact]
    public void KeepsTheSeedsEventsBesideItAndTakesThePlaceOfOneOfTheSameStretchsId()
    {
        var seeds = new HazardEvent("serac-collapse", HazardKind.Serac, 80, 88, Lead: 3);
        var exposure = new HazardExposure(new TestGround(("first", 0)), "04:00", Under(Slope) with { Events = [seeds] });

        exposure.Hazards.StageEvent(OverThem);
        exposure.Hazards.StageEvent(OverThem with { From = 60, To = 64 });

        Assert.Equal([seeds, OverThem with { From = 60, To = 64 }], exposure.Hazards.Events);
    }

    [Fact]
    public void ChangesTheWeatherBetweenStepsAndASaveKeepsIt()
    {
        var exposure = new HazardExposure(new TestGround(("first", 0)), "04:00", Under(Slope));

        exposure.Hazards.ChangeWeather(HazardWeather.Snow);

        Assert.Equal(HazardWeather.Snow, exposure.Hazards.Weather);
        Assert.Equal("snow", exposure.Expedition.Save().Rules[ObjectiveHazards.RuleName].GetProperty("weather").GetString());
    }

    [Fact]
    public void RefusesAnEventThatIsNotAStretchAndAWeatherItDoesNotKnow()
    {
        var exposure = new HazardExposure(new TestGround(("first", 0)), "04:00", Under(Slope));

        Expect.Throws<ArgumentException>(
            () => exposure.Hazards.StageEvent(OverThem with { From = 42, To = 38 }),
            "The training event god-serac-1 is no stretch a hazard comes down on");
        Expect.Throws<ArgumentException>(
            () => exposure.Hazards.ChangeWeather((HazardWeather)99),
            "The hazards don't know the weather 99");
    }
}

/// <summary>Not in today's tests: the hazards held to today's game draw for draw, till the replays
/// of whole climbs hold the joined core to it (#399). The steps, the draws and the JSON were
/// recorded from today's game (<c>objective-hazards.ts</c>) playing the same scenarios, and the climbs' states
/// are the replays' own.</summary>
public class ObjectiveHazardsAsTodaysGameTests
{
    /// <summary>The climbs today's game recorded with the hazards in them (<c>core-tests/Replays/</c>).</summary>
    public static TheoryData<string> Climbs =>
        [.. Replay.Names.Where(name => Replay.Read(name).RuleNames.Contains(ObjectiveHazards.RuleName))];

    [Theory]
    [MemberData(nameof(Climbs))]
    public void SavesTheStateOfAClimbTodaysGameRecordedAsItLoadedIt(string climb)
    {
        var state = Replay.Read(climb).Checkpoint.Rules[ObjectiveHazards.RuleName];
        var hazards = new ObjectiveHazards(Settings, new MountainClock(Compression), new TestGround());

        hazards.Load(state);

        Assert.Equal(state.GetRawText(), hazards.Save().GetRawText());
    }

    [Fact]
    public void SavesTheSameJsonAsTodaysGameToTheLetter()
    {
        var settings = With(Deadly, HazardKind.Serac, Deadly.Kinds[HazardKind.Serac] with { Warning = 5, Fall = 0.5 });
        var collapse = new HazardEvent("collapse", HazardKind.Serac, 40, 48, Lead: 3, Trainees: ["first"]);
        var ground = new TestGround(("first", 42), ("second", 25));
        ground.Clip("second");
        var start = new HazardStart(HazardWeather.Clear, [Serac], [collapse]);

        // The serac goes on the first step and the collapse cracks under the first climber: each
        // cracks for ten steps and falls for ten, killing the first climber, off the rope, and
        // knocking the second, on it; the serac goes again on the next step.
        var exposure = new HazardExposure(ground, "04:00", start, settings).Play(25);

        Assert.Equal(
            OneLine("""
                {"scenario":{"seed":1,"climbers":["first","second"],"start":{
                "mountain-clock":{"date":"2026-04-20","time":"04:00","steps":0,"skipped":0},
                "objective-hazards":{"weather":"clear","zones":[{"id":"serac","kind":"serac","from":20,"to":30}],
                "events":[{"id":"collapse","kind":"serac","from":40,"to":48,"lead":3,"trainees":["first"]}],"warnings":[],"strikes":[]}}},
                "step":25,"random":[-128137314,1918187588,-261996856,1628581094],
                "rules":{"mountain-clock":{"date":"2026-04-20","time":"04:00","steps":25,"skipped":0},
                "objective-hazards":{"weather":"clear","zones":[{"id":"serac","kind":"serac","from":20,"to":30}],
                "events":[{"id":"collapse","kind":"serac","from":40,"to":48,"lead":3,"trainees":["first"]}],
                "warnings":[{"zone":"serac","kind":"serac","began":21,"breaks":31,"comes":41}],
                "strikes":[{"zone":"serac","kind":"serac","step":20,"timeOfDay":14410.5,"climbers":["second"],"killed":[]},
                {"zone":"collapse","kind":"serac","step":20,"timeOfDay":14410.5,"climbers":["first"],"killed":["first"],"training":true}]}},
                "actions":[]}
                """),
            JsonState.Text(exposure.Expedition.Save()));
        Assert.Equal([("first", 20)], ground.Kills);
        Assert.Equal([("second", 20)], ground.Knocks);
    }

    [Fact]
    public void StrikesOnTheSameStepsAsTodaysGameForTheSameSeed()
    {
        var start = new HazardStart(HazardWeather.Snow, [Serac, Slope]);
        var exposure = new HazardExposure(new TestGround(("first", 25), ("second", 60)), "13:00", start).Play(1200);

        Assert.Equal(
            [
                ("slope", 45), ("slope", 109), ("serac", 129), ("slope", 136), ("slope", 176), ("slope", 292),
                ("slope", 323), ("slope", 416), ("slope", 456), ("slope", 506), ("slope", 549), ("slope", 585),
                ("serac", 588), ("serac", 621), ("slope", 624), ("slope", 670), ("slope", 709), ("serac", 761),
                ("slope", 805), ("serac", 836), ("slope", 837), ("serac", 866), ("slope", 869), ("slope", 904),
                ("slope", 940), ("serac", 945), ("slope", 1007), ("serac", 1026), ("slope", 1033), ("serac", 1065),
                ("slope", 1123), ("slope", 1150), ("slope", 1185),
            ],
            exposure.Hazards.Strikes.Select(strike => (strike.Zone, strike.Step)));
        Assert.Equal([-1573076774, -1062042313, 1187828956, 1931745399], exposure.Expedition.Save().Random);
    }

    /// <summary>Today's JSON, laid over lines here to be read: it's one line, with no spaces.</summary>
    private static string OneLine(string text) => string.Concat(text.Split('\n').Select(line => line.Trim()));
}

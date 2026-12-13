using Everest.Agents;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>The mountain as the game has it, as <c>mountain.test.ts</c> says.</summary>
public class MountainTests
{
    private const double Hour = 3600;
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    [Fact]
    public void BuildsTheSameExpeditionOnThePageAndOnTheRoomServerOneSeedOneClimb()
    {
        var page = new Mountain(Knowledge);
        var server = new Mountain(Knowledge);
        var pageRules = page.Rules();
        var serverRules = server.Rules();
        var onThePage = Expedition.Start(page.Scenario(7), pageRules.All);
        var onTheServer = Expedition.Start(server.Scenario(7), serverRules.All);
        var walk = new Walk(Section.Player, Direction.Right);

        onThePage.Advance([walk]);
        onTheServer.Advance([walk]);
        for (var step = 1; step < 200; step += 1)
        {
            onThePage.Advance();
            onTheServer.Advance();
        }

        Assert.True(pageRules.Physics.Climber(Section.Player).X > 10.5);
        Expect.SameJson(pageRules.Physics.Climber(Section.Player), serverRules.Physics.Climber(Section.Player));
        Expect.SameJson(onThePage.Save(), onTheServer.Save());
    }

    [Fact]
    public void SetsThePlayerOffAsTheirAnswersMakeThemTheTypicalClientAsTheRouteHasThemAHeavyNoviceSlower()
    {
        var mountain = new Mountain(Knowledge);
        var typical = mountain.Questionnaire.Typical;
        double Walked(ClimberAnswers answers)
        {
            var rules = mountain.Rules();
            var expedition = Expedition.Start(mountain.Scenario(7, answers), rules.All);
            expedition.Advance([new Walk(Section.Player, Direction.Right)]);
            for (var step = 1; step < 200; step += 1)
            {
                expedition.Advance();
            }
            return rules.Physics.Climber(Section.Player).X;
        }

        Expect.SameJson(mountain.Scenario(7), mountain.Scenario(7, typical));
        Assert.True(Walked(typical with { Weight = 110, Training = "none" }) < Walked(typical) - 0.5);
    }

    [Fact]
    public void SetsThePlayerOffWithWhatTheyCheckedOfTheirKitALitreShortIfNotTheirWater()
    {
        var mountain = new Mountain(Knowledge);
        var typical = mountain.Questionnaire.Typical;
        var skipped = new Kit(false, false, false);
        static IReadOnlyDictionary<string, double> ShortOf(Scenario scenario) =>
            scenario.Start[Body.RuleName].GetProperty("climbers").EnumerateArray().ToDictionary(
                climber => climber.GetProperty("id").GetString() ?? "",
                climber => climber.GetProperty("water").GetDouble());
        var rules = mountain.Rules();
        var unchecked_ = mountain.Scenario(7, typical, skipped);
        Expedition.Start(unchecked_, rules.All);
        var checked_ = ShortOf(mountain.Scenario(7, typical, Climber.Checked));

        Assert.Equal(skipped, rules.Physics.Climber(Section.Player).Kit);
        foreach (var id in unchecked_.Climbers.Where(climber => climber != Section.Player))
        {
            Assert.Equal(Climber.Checked, rules.Physics.Climber(id).Kit);
            Assert.Equal(checked_[id], ShortOf(unchecked_)[id]);
        }
        Assert.Equal(checked_[Section.Player] + Knowledge.Number("body.unchecked-water"), ShortOf(unchecked_)[Section.Player]);
        Assert.Equal(checked_, ShortOf(mountain.Scenario(7, typical)));
    }

    [Fact]
    public void PutsOutTheLampOfAPlayerWhoDidntCheckItAnHourOutAndLightsTheRest()
    {
        var mountain = new Mountain(Knowledge);
        var typical = mountain.Questionnaire.Typical;
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(7, typical, Climber.Checked with { Lamp = false });
        var expedition = Expedition.Start(scenario, rules.All);
        var hour = Hour / Knowledge.Number(Mountain.Compression);
        for (var step = 0; step < 1.1 * hour * SimulationClock.StepsPerSecond; step += 1)
        {
            expedition.Advance();
        }

        Assert.False(rules.Lamps.Lit(Section.Player));
        Assert.True(rules.Lamps.InTheDark(Section.Player));
        foreach (var id in scenario.Climbers.Where(climber => climber != Section.Player))
        {
            Assert.True(rules.Lamps.Lit(id));
        }
    }

    [Fact]
    public void StagesTheTrainingEventsFromTheSeedASeracCollapseInASeracZoneAndALongCrossingsLadderToBreak()
    {
        var mountain = new Mountain(Knowledge);
        var plans = new[] { 1, 2, 3, 4, 5, 6, 7, 8 }.Select(seed => mountain.Route.Staged(seed)).ToList();
        var seracs = mountain.Route.Hazards.Zones.Where(zone => zone.Kind == HazardKind.Serac).ToList();
        var ladders = mountain.Route.Layout.Ladders;
        var scenario = mountain.Scenario(7);
        var hazards = JsonState.To<HazardStart>(scenario.Start[ObjectiveHazards.RuleName]);
        var laid = scenario.Start[SlopePhysics.RuleName].GetProperty("ladders").EnumerateArray()
            .Select(ladder => JsonState.To<LadderLayout>(ladder));

        Expect.SameJson(mountain.Route.Staged(7), mountain.Route.Staged(7));
        Assert.True(plans.Select(plan => JsonState.Text(plan)).Distinct().Count() > 4);
        foreach (var (collapse, ladder) in plans)
        {
            Assert.NotNull(collapse);
            Assert.Contains(seracs, zone => collapse.From >= zone.From && collapse.To <= zone.To);
            Assert.Equal(Knowledge.Number("hazards.training-serac-lead"), collapse.Lead);
            var id = ladder?.Id ?? "";
            Assert.Contains(id, new[] { "popcorn-crevasse", "wide-crevasse", "big-crevasse", "upper-crevasse", "top-crevasse" });
            Assert.Contains(ladders, ladder => ladder.Id == id);
        }
        // Staged for the players, not their Sherpa (#212).
        Expect.SameJson<IReadOnlyList<HazardEvent>?>(
            [mountain.Route.Staged(7).Collapse! with { Trainees = ["player", "teammate"] }],
            hazards.Events);
        var breaking = Assert.Single(laid, ladder => ladder.Breaks is not null);
        Assert.Equal(["player", "teammate"], breaking.Trainees ?? []);
        var untrained = mountain.Scenario(7, training: false);
        Assert.False(untrained.Start[ObjectiveHazards.RuleName].TryGetProperty("events", out _));
    }

    [Fact]
    public void RunsTheMountainsClockAtTheKnowledgeBasesRatio()
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var expedition = Expedition.Start(mountain.Scenario(1), rules.All);

        expedition.Advance();

        Expect.Close(Knowledge.Number(Mountain.Compression) * SimulationClock.StepSeconds, rules.Clock.Elapsed, 9);
    }

    [Fact]
    public void HandsThePictureHowFarAFixedRopeGivesUnderAClimberAFewPerCentOfItsLength()
    {
        var ropeStretch = new Mountain(Knowledge).RopeStretch;

        Assert.Equal(Knowledge.Number("gear.fixed-rope-stretch"), ropeStretch);
        // Static rope: under the 6 % of its standard, and not nothing.
        Assert.True(ropeStretch > 0.01);
        Assert.True(ropeStretch < 0.06);
    }

    [Fact]
    public void GivesEachExpeditionRulesOfItsOwnSoTwoRoomsOnOneServerShareNothing()
    {
        var mountain = new Mountain(Knowledge);

        var first = mountain.Rules();
        var second = mountain.Rules();

        Assert.NotSame(first.Physics, second.Physics);
        Assert.NotSame(first.Clock, second.Clock);
        Assert.NotSame(first.Body, second.Body);
        Assert.NotSame(first.Hazards, second.Hazards);
        Assert.NotSame(first.Jolts, second.Jolts);
        Assert.NotSame(first.Logbook, second.Logbook);
        Assert.NotSame(first.Packs, second.Packs);
        Assert.NotSame(first.Sherpa, second.Sherpa);
        Assert.NotSame(first.Tents, second.Tents);
        Assert.NotSame(first.Devices, second.Devices);
        Assert.NotSame(first.Weather, second.Weather);
        // The weather right after the clock (#272), and the packs after it.
        Assert.Same(first.Weather, first.All[1]);
        Assert.Same(first.Packs, first.All[2]);
        Assert.Equal(
            new IRule[]
            {
                first.Clock,
                first.Tents,
                first.Oxygen,
                first.Body,
                first.Hazards,
                first.Jolts,
                first.Physics,
                first.Logbook,
                first.Devices,
                first.Sherpa,
            },
            first.All.Take(1).Concat(first.All.Skip(3)));
    }

    [Fact]
    public void GivesEveryClimberARadioAndATrackerOnTheKnowledgeBasesNumbers()
    {
        var mountain = new Mountain(Knowledge);
        var scenario = mountain.Scenario(1);
        var rules = mountain.Rules();
        var expedition = Expedition.Start(scenario, rules.All);

        // A point every 10 minutes, a battery of 14 days, and a message out in a few minutes.
        Assert.Equal(new DeviceNumbers(10 * 60, 14 * 24 * 3600, 3 * 60, 5 * 60), mountain.DeviceNumbers());
        foreach (var climber in scenario.Climbers)
        {
            var tracker = rules.Devices.Tracker(climber);
            Assert.Equal((false, 1.0), (tracker.Tracking, tracker.Charge));
            Assert.True(rules.Devices.Radio(climber).Contact);
        }

        expedition.Advance(
        [
            new Radio(Section.Player, RadioChannel.BaseCamp, "radio-check"),
            new Tracker(Section.Player, TrackerCommand.Track),
        ]);
        var call = Assert.Single(rules.Devices.Calls);
        Assert.Equal(("radio-check", true), (call.Phrase, call.Heard));
        var tracking = rules.Devices.Tracker(Section.Player);
        Assert.Equal((true, 1.0), (tracking.Tracking, tracking.Points));
    }

    [Fact]
    public void ReadsTheIcefallsWindFromItsRecordsStillAtNightAGaleInAGust()
    {
        var mountain = new Mountain(Knowledge);
        var (still, thermal, snow, strong, _, gust, scale) = mountain.WindSpeeds();

        Assert.Equal([4, 12, 20, 45, 70], new[] { still, thermal, snow, strong, gust });
        // Each is held to the facts it was fitted to: under the breeze felt on the face at night, at
        // the warmest of a clear day about Camp II's usual wind (in m/s), the strongest the drones
        // flew in, and a gust at the low end of the storms that wreck Camp II's tents, a gale.
        const double kilometresAnHour = 3.6;
        var campTwo = Knowledge.Range("weather.camp-2-wind");
        Assert.True(still < Knowledge.Range("weather.beaufort-light-breeze").Min);
        Assert.True(still + thermal >= campTwo.Min * kilometresAnHour);
        Assert.True(still + thermal <= campTwo.Max * kilometresAnHour);
        Assert.True(snow > campTwo.Min * kilometresAnHour);
        Assert.True(snow < Knowledge.Range("weather.beaufort-near-gale").Min);
        Assert.Equal(Knowledge.Number("weather.icefall-drone-wind"), strong);
        Assert.True(strong < Knowledge.Range("weather.beaufort-near-gale").Min);
        var gale = Knowledge.Range("weather.beaufort-gale");
        Assert.InRange(gust, gale.Min, gale.Max);
        Assert.Equal(Knowledge.Range("weather.camp-2-storm-wind").Min, gust);
        Assert.Equal(1, mountain.DayWarmth().At(14 * 3600, HazardWeather.Clear));
        // The names the meter gives a wind start where the Beaufort scale's forces do.
        Assert.Equal(new WindScale(6, 29, 50, 62), scale);
    }

    [Fact]
    public void ReadsTheAirFromItsRecordsBaseCampsAprilColderAKilometreHigher()
    {
        var mountain = new Mountain(Knowledge);
        var (days, coldest, warmest, lapse, station) = mountain.AirSettings();

        Assert.Equal(
            new Dictionary<HazardWeather, AirDay>
            {
                [HazardWeather.Clear] = new(-10, 2),
                [HazardWeather.Cloud] = new(-7, -2),
                [HazardWeather.Snow] = new(-6, -3),
                [HazardWeather.Wind] = new(-13, -6),
                [HazardWeather.Storm] = new(-13, -8),
            },
            days);
        Assert.Equal((6.0, 13.0), (coldest, warmest));
        Expect.Close(6.6, lapse, 9);
        Assert.Equal(5315, station);
        // Held to what the station and the climbers measured: within April's nights and afternoons,
        // never as cold as the spring's lowest or as warm as the shade's highest of 1953; coldest as
        // the sun comes onto the ice.
        var april = Knowledge.Range("weather.base-camp-april-temperatures");
        foreach (var (min, max) in days.Values)
        {
            Assert.True(min >= april.Min);
            Assert.True(max <= april.Max);
            Assert.True(min > Knowledge.Number("weather.base-camp-spring-lowest"));
            Assert.True(max < Knowledge.Number("weather.icefall-shade-high"));
        }
        Assert.Equal(mountain.HazardSettings().Warmth.From, coldest);
        Assert.Equal(Knowledge.Number("weather.premonsoon-lapse-rate"), lapse);
        // Carried up to the summit by the lapse rate, a clear day spans what the summit measured in
        // mid-May.
        var colder = lapse * (Knowledge.Number("route.summit-altitude") - station) / 1000;
        var summit = Knowledge.Range("weather.summit-temperature");
        Assert.True(days[HazardWeather.Clear].Min - colder <= summit.Min);
        Assert.True(days[HazardWeather.Clear].Max - colder >= summit.Max);
    }

    [Fact]
    public void ReadsTheWeatherFromItsRecordsBadDaysInSpellsASpringDaysHoursATurn()
    {
        var (bad, windy, stormy, hours, turn) = new Mountain(Knowledge).WeatherNumbers();

        // About four days in ten bad, about one day in two with precipitation at Phortse in spring
        // (26% of 171 events in March to May), and a bad day more likely after a bad one: spells.
        var share = bad.AfterGood / (1 - bad.AfterBad + bad.AfterGood);
        var events = Knowledge.Number("weather.premonsoon-precipitation-events") / 100;
        Assert.True(share > 0.3);
        Assert.True(share < events * 171 / 92);
        Assert.True(bad.AfterBad > share);
        Assert.True(new[] { windy, stormy }.All(each => each > 0 && each < 0.5));
        // The day's parts in order, none overlapping: a clear morning, cloud by noon, snow in the
        // afternoon, easing by night; a windy day's wind by day; a storm through the day.
        Assert.True(hours.Cloud.Max <= hours.Snow.Min);
        Assert.True(hours.Snow.Min >= 12);
        Assert.True(hours.Snow.Max <= hours.Clearing.Min);
        Assert.True(hours.Wind.Max <= hours.Calm.Min);
        Assert.True(hours.Storm.Max <= hours.Easing.Min);
        Assert.Equal(40 * 60, turn);
    }

    [Fact]
    public void ReadsTheColdFromItsRecordsHypothermiasStagesTheBodysHeatAndTheFrost()
    {
        var cold = new Mountain(Knowledge).ColdNumbers();
        var (normal, stages, holds, cooling, rewarming) = (cold.Normal, cold.Stages, cold.Holds, cold.Cooling, cold.Rewarming);

        Assert.Equal([37, 35, 32, 28, 24], new[] { normal, stages.Mild, stages.Moderate, stages.Severe, stages.Death });
        Assert.True(holds.Moving < holds.Resting);
        // A summit night's wind chill, on the move for twelve hours, leaves a climber short of mild
        // hypothermia.
        var summit = Knowledge.Range("cold.summit-wind-chill");
        var night = (holds.Moving - (summit.Min + summit.Max) / 2) * cooling * 12;
        Assert.True(night < normal - stages.Mild);
        var shivering = Knowledge.Range("cold.shivering-rewarming");
        var safe = Knowledge.Range("cold.safe-rewarming");
        Expect.Close((shivering.Min + shivering.Max) / 2, rewarming.Shivering, 9);
        Expect.Close((safe.Min + safe.Max) / 2, rewarming.Sheltered, 9);
        Assert.True(cold.Frost.Numb < cold.Frost.Nip);
        Assert.True(cold.Frost.Nip < cold.Frost.Bite);
        Assert.True(cold.Covers[FrostPart.Fingers] > cold.Covers[FrostPart.Face]);
    }

    [Fact]
    public void ReadsTheForecastersFromTheirRecordsBaseCampsBetterThanTheGeneralModels()
    {
        var mountain = new Mountain(Knowledge);
        var baseCamp = mountain.ForecastNumbers(Forecaster.BaseCamp);
        var general = mountain.ForecastNumbers(Forecaster.General);

        for (var day = 0; day < 3; day += 1)
        {
            Assert.True(baseCamp.Right[day] > general.Right[day]);
        }
        Assert.True(baseCamp.Right[0] > baseCamp.Right[2]);
        // A mountain's three days no surer than the plain's five (nine times in ten).
        Assert.True(baseCamp.Right[2] <= Knowledge.Number("weather.forecast-five-day") / 100);
        Assert.True(general.Storms < baseCamp.Storms);
        Expect.Close(Knowledge.Number("weather.forecast-temperature-accuracy"), general.Air, 9);
    }

    [Fact]
    public void ReadsTheWindChillFromItsRecordsTheIndexTheMetersFactorAndCanadasBands()
    {
        var chill = new Mountain(Knowledge).WindChill();

        Assert.Equal(
            (13.12, 0.6215, 11.37, 0.3965, 0.16, 10.0, 4.8, 1.5),
            (chill.Constant, chill.Air, chill.Wind, chill.AirInWind, chill.Power, chill.Warmest, chill.Calmest, chill.Factor));
        Assert.Equal(
            new Dictionary<FrostbiteRisk, RiskBand>
            {
                [FrostbiteRisk.Moderate] = new(-10, null),
                [FrostbiteRisk.High] = new(-28, new FreezeMinutes(10, 30)),
                [FrostbiteRisk.VeryHigh] = new(-40, new FreezeMinutes(5, 10)),
                [FrostbiteRisk.Severe] = new(-48, new FreezeMinutes(2, 5)),
                [FrostbiteRisk.Extreme] = new(-55, new FreezeMinutes(2, 2)),
            },
            chill.Risks);
    }

    [Fact]
    public void GivesTheClimbersTheirSherpaPembaAnNpcWhoGuidesThePlayersOnTheKnowledgeBasesNumbers()
    {
        var mountain = new Mountain(Knowledge);
        var together = mountain.Scenario(1);
        var alone = mountain.Scenario(1, alone: true);
        var settings = mountain.SherpaSettings();
        var guide = JsonState.To<SherpaStart>(together.Start[Sherpa.RuleName]);
        var (destination, first) = (mountain.Route.Destination, mountain.Route.Camps[0]);
        var (lead, behind) = (Knowledge.Range("technique.sherpa-lead"), Knowledge.Range("technique.sherpa-behind"));

        Assert.Equal(["player", "teammate", "pemba"], together.Climbers);
        Assert.Equal(["pemba"], together.Npcs ?? []);
        Assert.Equal(("pemba", new SherpaStretch(destination.From, destination.To)), (guide.Climber, guide.Arrival));
        Assert.Equal(["player", "teammate"], guide.Clients);
        // Alone, the player climbs with Pemba, and nobody has a teammate's seat.
        Assert.Equal(["player", "pemba"], alone.Climbers);
        Assert.Equal(["pemba"], alone.Npcs ?? []);
        Assert.Equal(["player"], JsonState.To<SherpaStart>(alone.Start[Sherpa.RuleName]).Clients);
        Assert.Equal(2, Expedition.Start(alone, mountain.Rules().All).Scenario.Climbers.Count);
        Assert.Equal(
            new SherpaSettings(
                new SherpaReach(lead.Min, lead.Max),
                Knowledge.Number("technique.sherpa-wait"),
                new SherpaReach(behind.Min, behind.Max),
                Knowledge.Number("technique.sherpa-rest") * 60,
                Knowledge.Number("technique.sherpa-pass"),
                Knowledge.Number("technique.haul-reach"),
                Knowledge.Number("technique.rescue-reach")),
            settings);
        // He carries a client who can't walk down to the camp the section sets off from (#241).
        Assert.Equal(new SherpaStretch(first.From, first.To), guide.Base);
        Assert.True(settings.Lead.Near < settings.Lead.Far);
        Assert.True(settings.Lead.Far < settings.Wait);
    }

    [Fact]
    public void LaysTheRoutesHazardsInItsWeatherWhereTheClimbersStartClearOfThem()
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(1);
        Expedition.Start(scenario, rules.All);

        Assert.Equal(mountain.Route.Hazards.Weather, rules.Hazards.Weather);
        Assert.Equal(
            [
                HazardKind.Crevasse,
                HazardKind.Crevasse,
                HazardKind.Serac,
                HazardKind.Serac,
                HazardKind.Serac,
                HazardKind.Avalanche,
                HazardKind.Crevasse,
            ],
            rules.Hazards.Zones.Select(zone => zone.Kind));
        foreach (var id in scenario.Climbers)
        {
            var along = rules.Physics.Along(id);
            Assert.True(rules.Hazards.Zones.All(zone => along < zone.From));
        }
    }

    [Fact]
    public void HandsTheHazardsTheKnowledgeBasesNumbersTheAfternoonWorseThanTheDawn()
    {
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var chance = new HazardChance(mountain.HazardSettings());

        Assert.Equal(Knowledge.Number("hazards.serac-rate"), mountain.HazardSettings().Kinds[HazardKind.Serac].Rate);
        foreach (var kind in new[] { HazardKind.Serac, HazardKind.Avalanche, HazardKind.Crevasse, HazardKind.Cornice })
        {
            Assert.True(chance.PerHour(kind, 14 * Hour, HazardWeather.Clear) > chance.PerHour(kind, 4 * Hour, HazardWeather.Clear));
        }
        Assert.True(
            chance.PerHour(HazardKind.Avalanche, 4 * Hour, HazardWeather.Snow)
                > chance.PerHour(HazardKind.Avalanche, 4 * Hour, HazardWeather.Clear));
    }

    [Fact]
    public void StartsEveryClimberOfTheSectionAtItsFootSoARoomsPlayersSetOffTogether()
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(1);
        Expedition.Start(scenario, rules.All);

        foreach (var id in scenario.Climbers)
        {
            var climber = rules.Physics.Climber(id);
            Assert.Equal(rules.Physics.Terrain.Height(climber.X), climber.Y);
            Assert.False(climber.Falling);
            Assert.True(climber.X < 20);
        }
    }
}

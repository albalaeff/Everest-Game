using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>What the body's tests share: the actions they play, and the cold of
/// <c>body.test.ts</c>.</summary>
internal static class Bodies
{
    public static readonly TestCold TestCold = new();

    public static GameAction Walk(string climber) => new Walk(climber, Direction.Up);

    public static GameAction Stop(string climber) => new Walk(climber, Direction.Stop);

    public static GameAction Pace(string climber, Gait chosen) => new Pace(climber, chosen);

    /// <summary>A save as it's stored and sent, through JSON.</summary>
    public static ExpeditionSave ThroughJson(ExpeditionSave save) =>
        JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(save), JsonState.Options)!;
}

public class BodyBloodOxygenTests
{
    [Fact]
    public void ReadsSpo2OffTheAltitudeBetweenTheDatasPointsAndHoldsItPastTheLast()
    {
        var hike = Hike.On([new("anna", 0), new("boris", 2500), new("vera", 6500), new("gleb", 9000)]);

        hike.Hours(1);

        var readings = new[] { "anna", "boris", "vera", "gleb" }.Select(id => hike.Body.Climber(id).Oximeter);
        Assert.Equal([98, 89, 70, 60], readings);
    }

    [Fact]
    public void FeelsLowerOnOxygenAtRestFarLowerThanOnTheMove()
    {
        var hike = Hike.On([new("anna", 8000), new("boris", 8000, Flow: 2), new("vera", 8000, Flow: 2)]);

        hike.Hours(1, [Bodies.Walk("vera")]);

        Assert.Equal(60, hike.Body.Climber("anna").Oximeter);
        // On 2 L/min, 8,000 m feels like sea level at rest, and like 7,000 m on the move.
        Assert.Equal(98, hike.Body.Climber("boris").Oximeter);
        Assert.Equal(67, hike.Body.Climber("vera").Oximeter);
    }
}

public class BodyTheStrideTests
{
    [Fact]
    public void IsAFreshClimbersWholeStrideAtSeaLevelAtASteadyPaceWithNothingToCarry()
    {
        var hike = Hike.On([new("anna", 0)]);

        hike.Hours(1, [Bodies.Walk("anna")]);

        Assert.Equal(1, hike.Stride("anna"));
    }

    [Fact]
    public void LosesWhatTheAltitudeTakesFromCapacityAndWhatTheLoadTakes()
    {
        // Capacity falls 10% for each 1,000 m above 1,000 m; 10 kg on 70 kg leave 7/8 of the speed.
        var hike = Hike.On([new("anna", 3000), new("boris", 3000, Load: 10), new("vera", 12000)]);

        hike.Hours(1);

        Expect.Close(0.8, hike.Stride("anna"), 9);
        Expect.Close(0.7, hike.Stride("boris"), 9);
        Assert.Equal(0, hike.Stride("vera"));
    }

    [Fact]
    public void GoesAsFarAsTheirFitnessTakesThemTheirVo2maxAsAShareOfTheTypicalClients()
    {
        var hike = Hike.On([new("anna", 3000, Fitness: 1.25), new("boris", 3000, Fitness: 0.5, Load: 10)]);

        hike.Hours(1);

        Expect.Close(1, hike.Stride("anna"), 9);
        Expect.Close(0.35, hike.Stride("boris"), 9);
    }

    [Fact]
    public void GetsBackWithOxygenTheCapacityOfTheAltitudeTheBodyFeelsOnTheMove()
    {
        var hike = Hike.On([new("anna", 6000), new("boris", 6000, Flow: 2)]);

        hike.Hours(1);

        Expect.Close(0.5, hike.Stride("anna"), 9);
        Expect.Close(0.6, hike.Stride("boris"), 9);
    }

    [Fact]
    public void GoesAtThePaceChosenTheRestStepShorterThanTheSteadyPaceTheFasterLonger()
    {
        var hike = Hike.On([new("anna", 0), new("boris", 0), new("vera", 0)]);

        hike.Hours(0.5, [Bodies.Pace("anna", Gait.RestStep), Bodies.Pace("vera", Gait.Faster)]);

        Assert.Equal([0.5, 1, 2], new[] { "anna", "boris", "vera" }.Select(hike.Stride));
        Assert.Equal(Gait.RestStep, hike.Body.Climber("anna").Pace);
    }

    [Fact]
    public void TakesAClimberHigherOnTheSameRidgeAtAFasterPace()
    {
        var hike = Hike.On([new("anna", 0), new("boris", 0)], 100);

        hike.Hours(1, [Bodies.Pace("anna", Gait.Faster), Bodies.Walk("anna"), Bodies.Walk("boris")]);

        Assert.True(hike.Ridge.Climber("anna").Altitude > 1.9 * hike.Ridge.Climber("boris").Altitude);
    }
}

public class BodyFatigueTests
{
    [Fact]
    public void RisesOnTheMoveTheFasterThePaceTheFasterAndNotStandingStill()
    {
        // Ten hours of the steady pace exhaust a fresh climber, who's tired at half of them.
        var hike = Hike.On([new("anna", 0), new("boris", 0), new("vera", 0), new("gleb", 0)]);
        Tiredness[] Tiredness() => [.. new[] { "anna", "boris", "vera", "gleb" }.Select(id => hike.Body.Climber(id).Tiredness)];

        hike.Hours(1.5, [
            Bodies.Pace("anna", Gait.RestStep),
            Bodies.Walk("anna"),
            Bodies.Walk("boris"),
            Bodies.Pace("vera", Gait.Faster),
            Bodies.Walk("vera"),
        ]);
        var early = Tiredness();
        hike.Hours(4.5);

        Assert.Equal([Simulation.Tiredness.Fresh, Simulation.Tiredness.Fresh, Simulation.Tiredness.Tired, Simulation.Tiredness.Fresh], early);
        Assert.Equal(
            [Simulation.Tiredness.Fresh, Simulation.Tiredness.Tired, Simulation.Tiredness.Fresh],
            Tiredness().Where((_, index) => index != 2));
    }

    [Fact]
    public void TiresAClimberByTheShareOfTheirStridesPowerTheirStepsTake()
    {
        // Where the ground holds them back to half of it, as down a gentle slope, half as fast; at the
        // faster pace held back to the steady pace's power, as fast as at the steady pace.
        var hike = Hike.On([new("anna", 0), new("boris", 0, Exertion: 0.5), new("vera", 0, Exertion: 0.5)]);

        hike.Hours(6, [Bodies.Walk("anna"), Bodies.Walk("boris"), Bodies.Pace("vera", Gait.Faster), Bodies.Walk("vera")]);

        Assert.Equal(
            [Tiredness.Tired, Tiredness.Fresh, Tiredness.Tired],
            new[] { "anna", "boris", "vera" }.Select(id => hike.Body.Climber(id).Tiredness));
    }

    [Fact]
    public void TiresALessFitClimberMoreOnTheSameClimbWhichTakesThemLonger()
    {
        // At half the fitness, 300 m take six hours instead of three: tired past half of ten.
        var hike = Hike.On([new("anna", 0), new("boris", 0, Fitness: 0.5)], 100);

        hike.Hours(3, [Bodies.Walk("anna"), Bodies.Walk("boris")]);
        var fit = hike.Body.Climber("anna").Tiredness;
        hike.Hours(3, [Bodies.Stop("anna")]);

        Expect.Close(hike.Ridge.Climber("anna").Altitude, hike.Ridge.Climber("boris").Altitude, 6);
        Assert.Equal(Tiredness.Fresh, fit);
        Assert.Equal(Tiredness.Tired, hike.Body.Climber("boris").Tiredness);
    }

    [Fact]
    public void LetsAProfoundlyTiredClimberOnlyRestStepWhateverThePaceChosen()
    {
        var hike = Hike.On([new("anna", 0, Fatigue: 0.7)]);

        hike.Hours(1, [Bodies.Pace("anna", Gait.Faster), Bodies.Walk("anna")]);

        var view = hike.Body.Climber("anna");
        Assert.Equal(Tiredness.ProfoundlyTired, view.Tiredness);
        Assert.Equal(Gait.RestStep, view.Pace);
        Assert.Empty(view.Symptoms);
        Assert.Equal(0.5, hike.Stride("anna"));
    }

    [Fact]
    public void StopsAnExhaustedClimberUntilRestBringsThemBackBelowProfoundFatigue()
    {
        var hike = Hike.On([new("anna", 0, Fatigue: 0.95)]);

        hike.Hours(1.75, [Bodies.Walk("anna")]);
        var exhausted = hike.Body.Climber("anna");
        var stopped = hike.Ridge.Climber("anna");
        hike.Hours(1.25);

        Assert.Equal(Tiredness.Exhausted, exhausted.Tiredness);
        Assert.Equal((0.0, false), (stopped.Stride, stopped.Moving));
        var view = hike.Body.Climber("anna");
        Assert.Equal((Tiredness.ProfoundlyTired, Gait.RestStep), (view.Tiredness, view.Pace));
        var walking = hike.Ridge.Climber("anna");
        Assert.Equal((0.5, true), (walking.Stride, walking.Moving));
    }

    [Fact]
    public void FallsAtRestButNotInTheDeathZoneWithoutOxygen()
    {
        var hike = Hike.On([
            new("anna", 7000, Fatigue: 0.6),
            new("boris", 8500, Fatigue: 0.6),
            new("vera", 8500, Fatigue: 0.6, Flow: 1),
        ]);

        hike.Hours(2);

        var tiredness = new[] { "anna", "boris", "vera" }.Select(id => hike.Body.Climber(id).Tiredness);
        Assert.Equal([Tiredness.Fresh, Tiredness.Tired, Tiredness.Fresh], tiredness);
    }
}

public class BodyWaterFoodAndSleepTests
{
    [Fact]
    public void RunsShortOfThemAsTheHoursPassAndFeelsIt()
    {
        // 2.4 L of water a day: thirsty past 2% of 70 kg in 14 hours; 4,800 kcal a day: hungry past
        // half a day's in 12; sleepy past 16 hours awake.
        var hike = Hike.On([new("anna", 0)]);
        IReadOnlyList<Symptom> Symptoms() => hike.Body.Climber("anna").Symptoms;

        hike.Hours(13);
        var at13 = Symptoms();
        hike.Hours(2);
        var at15 = Symptoms();
        hike.Hours(2);

        Assert.Equal([Symptom.Hungry], at13);
        Assert.Equal([Symptom.Thirsty, Symptom.Hungry], at15);
        Assert.Equal([Symptom.Thirsty, Symptom.Hungry, Symptom.Sleepy], Symptoms());
    }

    [Fact]
    public void TiresAClimberFasterForEachOneTheyreShortOf()
    {
        // Each short enough to cost 40% of their endurance: 4% of body mass past the threshold, two
        // days' food, 40 hours past a night's sleep.
        string[] climbers = ["anna", "boris", "vera", "gleb"];
        var hike = Hike.On([
            new("anna", 0),
            new("boris", 0, Water: 4.2),
            new("vera", 0, Food: 9600),
            new("gleb", 0, Awake: 56),
        ]);

        hike.Hours(4, [.. climbers.Select(Bodies.Walk)]);

        var views = climbers.Select(id => hike.Body.Climber(id)).ToList();
        Assert.Equal([Tiredness.Fresh, Tiredness.Tired, Tiredness.Tired, Tiredness.Tired], views.Select(view => view.Tiredness));
        Expect.SameJson<IReadOnlyList<IReadOnlyList<Symptom>>>(
            [[], [Symptom.Thirsty], [Symptom.Hungry], [Symptom.Sleepy]],
            [.. views.Select(view => view.Symptoms)]);
    }

    [Fact]
    public void TakesTheHoursAwakeOffAClimberWhoSleepsTwoForEachHourSleptAndRestsThem258()
    {
        // Both 20 hours awake, sleepy past 16, and half spent: Boris sleeps four hours, Anna sits up.
        var hike = Hike.On([new("anna", 0, Awake: 20, Fatigue: 0.5), new("boris", 0, Awake: 20, Fatigue: 0.5)]);

        for (var step = 0; step < 4 * SimulationClock.StepsPerSecond; step += 1)
        {
            hike.Body.Sleep("boris");
            hike.Expedition.Advance();
        }

        double? Awake(string id) =>
            hike.Body.Save().GetProperty("climbers").EnumerateArray()
                .Where(climber => climber.GetProperty("id").GetString() == id)
                .Select(climber => (double?)climber.GetProperty("awake").GetDouble())
                .FirstOrDefault();
        Expect.Close(24, Awake("anna")!.Value, 6);
        Expect.Close(12, Awake("boris")!.Value, 6);
        Assert.Contains(Symptom.Sleepy, hike.Body.Climber("anna").Symptoms);
        Assert.DoesNotContain(Symptom.Sleepy, hike.Body.Climber("boris").Symptoms);
        // Rest is rest, asleep or not: both are fresh again.
        Assert.Equal(Tiredness.Fresh, hike.Body.Climber("boris").Tiredness);
    }

    [Fact]
    public void LeavesAClimberOutOfBreathAtTheFasterPaceOnTheMoveAndNotStanding()
    {
        var hike = Hike.On([new("anna", 0), new("boris", 0)]);

        hike.Hours(0.5, [Bodies.Pace("anna", Gait.Faster), Bodies.Walk("anna"), Bodies.Pace("boris", Gait.Faster)]);

        Assert.Equal([Symptom.OutOfBreath], hike.Body.Climber("anna").Symptoms);
        Assert.Empty(hike.Body.Climber("boris").Symptoms);
    }
}

public class BodyWhatThePlayerSeesTests
{
    [Fact]
    public void SaysHowAClimberFeelsInWordsWithNoNumberButTheOximeters()
    {
        var hike = Hike.On([new("anna", 0, Fatigue: 0.6)]);

        hike.Hours(1, [Bodies.Walk("anna")]);

        var view = hike.Body.Climber("anna");
        var numbers = JsonState.From(view).EnumerateObject()
            .Where(entry => entry.Value.ValueKind == JsonValueKind.Number)
            .Select(entry => (entry.Name, entry.Value.GetDouble()));
        Assert.Equal([("oximeter", 98.0)], numbers);
        Expect.SameJson(new BodyView(Tiredness.Tired, [], 98, Gait.Steady), view);
    }
}

public class BodyTheColdTests
{
    private static readonly TestCold TestCold = Bodies.TestCold;

    [Fact]
    public void FeelsTheWeathersColdWhereAClimberStandsAndSaysItInWordsNoNumber()
    {
        var hike = Hike.On([new("anna", 6000)], 0, TestRidge.Numbers, TestCold.In());

        hike.Hours(1);

        var view = hike.Body.Climber("anna");
        Assert.Equal([Symptom.Cold, Symptom.Frostnip], view.Symptoms);
        var numbers = JsonState.From(view).EnumerateObject()
            .Where(entry => entry.Value.ValueKind == JsonValueKind.Number)
            .Select(entry => entry.Value.GetDouble());
        Assert.Equal([view.Oximeter], numbers);
        Expect.Close(37 - TestCold.Cooling(), hike.Body.Chilled("anna")!.Core, 6);
    }

    [Fact]
    public void KeepsAClimberOnTheMoveWarmInAStormAndOneStandingInItCools()
    {
        RidgeStart[] climbers = [new("anna", 6000), new("boris", 6000)];
        var hike = Hike.On(climbers, 10, TestRidge.Numbers, TestCold.In());

        hike.Hours(6, [Bodies.Walk("anna")]);

        Assert.Equal(37, hike.Body.Chilled("anna")!.Core);
        Assert.True(hike.Body.Chilled("boris")!.Core < 35);
        Assert.Contains(Symptom.Shivering, hike.Body.Climber("boris").Symptoms);
    }

    [Fact]
    public void SlowsAMildlyHypothermicClimberStopsAModeratelyOneAndTheColdKillsOneLeftInIt()
    {
        var hike = Hike.On([new("anna", 6000)], 10, TestRidge.Numbers, TestCold.In());
        var warm = Hike.On([new("anna", 6000)], 10);
        int HoursTo(double core) => (int)Math.Ceiling((37 - core) / TestCold.Cooling());

        // A step of the walk, before the work warms her again.
        foreach (var each in new[] { hike, warm })
        {
            each.Hours(HoursTo(34.5));
            each.Expedition.Advance([Bodies.Walk("anna")]);
        }
        Expect.Close(0.8, hike.Stride("anna") / warm.Stride("anna"), 6);
        hike.Hours(HoursTo(31.5) - HoursTo(34.5) - 1, [Bodies.Stop("anna")]);
        Assert.Equal(0, hike.Stride("anna"));
        Assert.Contains(Symptom.Confused, hike.Body.Climber("anna").Symptoms);
        Assert.Null(hike.Ridge.Climber("anna").Dead);
        hike.Hours(HoursTo(24) - HoursTo(31.5) + 1);
        Assert.True(hike.Ridge.Climber("anna").Dead);
        Assert.True(hike.Body.Chilled("anna")!.Froze);
    }

    [Fact]
    public void KeepsTheColdInItsSavesAndASaveFromBeforeItGoesOnWarm()
    {
        var hike = Hike.On([new("anna", 6000)], 0, TestRidge.Numbers, TestCold.In());
        hike.Hours(2);
        var saved = Bodies.ThroughJson(hike.Expedition.Save());
        var resumed = new Hike(saved, TestRidge.Numbers, TestCold.In());
        hike.Hours(1);
        resumed.Hours(1);
        Expect.SameJson(hike.Body.Chilled("anna"), resumed.Body.Chilled("anna"));
        var warm = Hike.On([new("anna", 6000)]);
        warm.Hours(2);
        Assert.Null(warm.Body.Chilled("anna"));
        var before = new Hike(Bodies.ThroughJson(warm.Expedition.Save()), TestRidge.Numbers, TestCold.In());
        Assert.Equal(37, before.Body.Chilled("anna")!.Core);
    }
}

public class BodyTheSameBodyEverywhereTests
{
    [Fact]
    public void GoesOnExactlyFromASaveThroughJsonAsItsStoredAndSent()
    {
        RidgeStart[] climbers =
        [
            new("anna", 4000, Water: 1),
            new("boris", 7800, Flow: 1, Load: 12),
            new("vera", 8400, Fatigue: 0.9, Awake: 20),
        ];
        var whole = Hike.On(climbers, 100);
        whole.Hours(3, [Bodies.Pace("anna", Gait.Faster), Bodies.Walk("anna"), Bodies.Walk("boris"), Bodies.Walk("vera")]);
        var halfway = Bodies.ThroughJson(whole.Expedition.Save());
        var resumed = new Hike(halfway);

        whole.Hours(3, [Bodies.Pace("boris", Gait.RestStep)]);
        resumed.Hours(3, [Bodies.Pace("boris", Gait.RestStep)]);

        Expect.SameJson(whole.Expedition.Save(), resumed.Expedition.Save());
        Expect.SameJson(whole.Body.Climber("vera"), resumed.Body.Climber("vera"));
    }

    [Fact]
    public void RefusesAPaceForAClimberItHasNoBodyFor()
    {
        var scenario = TestRidge.Scenario(1, [new("anna", 0), new("boris", 0)]);
        var hike = new Hike(scenario.With(Body.RuleName, Body.StartState([TestRidge.Fresh("anna")])));

        Expect.Throws<ArgumentException>(() => hike.Hours(0.05, [Bodies.Pace("boris", Gait.Faster)]));
    }

    [Fact]
    public void RefusesASaveFromBeforeTheClimbersHadAFitnessSoAnOlderBuildsClimbStartsAnew()
    {
        var save = Hike.On([new("anna", 0)]).Expedition.Save();
        var body = JsonNode.Parse(save.Rules[Body.RuleName].GetRawText())!;
        foreach (var climber in body["climbers"]!.AsArray())
        {
            climber!.AsObject().Remove("fitness");
        }
        var rules = new Dictionary<string, JsonElement>(save.Rules) { [Body.RuleName] = JsonState.Parse(body.ToJsonString()) };
        var before = Bodies.ThroughJson(save with { Rules = rules });

        Expect.Throws<ArgumentException>(() => new Hike(before));
    }

    [Fact]
    public void RefusesABodyOfNoMassOrFitnessMoreThanExhaustedOrShortOfLessThanNothing()
    {
        var anna = TestRidge.Fresh("anna");

        Expect.Throws<ArgumentException>(() => Body.StartState([anna with { Mass = 0 }]));
        Expect.Throws<ArgumentException>(() => Body.StartState([anna with { Fitness = 0 }]));
        Expect.Throws<ArgumentException>(() => Body.StartState([anna with { Fatigue = 1.5 }]));
        Expect.Throws<ArgumentException>(() => Body.StartState([anna with { Water = -1 }]));
        Expect.Throws<ArgumentException>(() => Body.StartState([anna with { Load = -1 }]));
    }
}

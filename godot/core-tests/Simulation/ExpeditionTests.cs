using System.Text.Json;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>What the expedition tests share: the test slope's script, and two rules that show
/// what the expedition does with its rules.</summary>
internal static class Played
{
    public static GameAction Walk(string climber, Direction direction) => new Walk(climber, direction);

    public static GameAction Clip(string climber) => new Clip(climber, Cowstail.First);

    public static void Advance(Expedition expedition, int steps)
    {
        for (var step = 0; step < steps; step += 1)
        {
            expedition.Advance();
        }
    }

    /// <summary>Anna clips on, Boris doesn't, both walk up; Anna rests a while on the way.</summary>
    public static readonly ActionLog Script = new([
        new(0, [Clip("anna"), Walk("anna", Direction.Up), Walk("boris", Direction.Up)]),
        new(300, [Walk("anna", Direction.Stop)]),
        new(340, [Walk("anna", Direction.Up)]),
    ]);

    public static void PlayTo(Expedition expedition, int step)
    {
        while (expedition.Step < step)
        {
            expedition.Advance(Script.ActionsAt(expedition.Step));
        }
    }

    public static ExpeditionSave Out(double seed, TestConditions? conditions = null)
    {
        var scenario = TestSlope.Scenario(seed, ["anna", "boris"], conditions);
        var expedition = Expedition.Start(scenario, [new TestSlope()]);
        PlayTo(expedition, 2500);
        return expedition.Save();
    }

    public static Scenario Of(double seed, IReadOnlyList<string> climbers, params string[] rules) =>
        new(seed, climbers, rules.ToDictionary(rule => rule, _ => JsonState.From<object?>(null)));
}

/// <summary>Writes down what it's told, to see what the expedition does with its rules.</summary>
internal sealed class Listening(string name, List<string> diary) : IRule
{
    public List<string> Heard { get; } = [];

    public string Name => name;

    public void Load(JsonElement state) { }

    public JsonElement Save() => JsonState.From<object?>(null);

    public void Advance(Moment moment)
    {
        diary.Add($"{Name} {moment.Step}");
        Heard.AddRange(moment.Actions.Select(action => action.Climber));
    }
}

/// <summary>An NPC's agent for the tests: it walks its climber up the test slope until they're
/// <paramref name="top"/> metres up, then stops them.</summary>
internal sealed class Guiding(TestSlope slope, string climber, double top = 10) : IRule
{
    private bool _walking;

    public string Name => "guiding";

    public void Load(JsonElement state) => _walking = state.ValueKind == JsonValueKind.True;

    public JsonElement Save() => JsonState.From(_walking);

    public IReadOnlyList<GameAction> Act(Moment moment)
    {
        var up = slope.Climber(climber).Metres < top;
        if (up == _walking)
        {
            return [];
        }
        _walking = up;
        return [Played.Walk(climber, up ? Direction.Up : Direction.Stop)];
    }

    public void Advance(Moment moment) { }
}

public class ExpeditionInRealTimeTests
{
    [Fact]
    public void GoesOnWhileNobodyDoesAnything()
    {
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"]), [new TestSlope()]);

        Played.Advance(expedition, 40);

        Assert.Equal(40, expedition.Step);
        Assert.Equal(2, expedition.Seconds);
    }

    [Fact]
    public void KeepsAClimberWalkingWithNoFurtherActionUntilToldToStop()
    {
        var slope = new TestSlope();
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"], TestSlope.Calm), [slope]);

        expedition.Advance([Played.Walk("anna", Direction.Up)]);
        Played.Advance(expedition, 19);
        var afterOneSecond = slope.Climber("anna").Metres;
        expedition.Advance([Played.Walk("anna", Direction.Stop)]);
        Played.Advance(expedition, 100);

        Expect.Close(1, afterOneSecond);
        Assert.Equal(afterOneSecond, slope.Climber("anna").Metres);
    }

    [Fact]
    public void MovesEveryClimberInTheSameStepsWithoutOneWaitingForAnother()
    {
        var slope = new TestSlope();
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna", "boris", "chen"], TestSlope.Calm), [slope]);

        expedition.Advance([Played.Walk("anna", Direction.Up), Played.Walk("boris", Direction.Up)]);
        Played.Advance(expedition, 9);
        expedition.Advance([Played.Walk("chen", Direction.Up)]);
        Played.Advance(expedition, 9);

        Expect.Close(1, slope.Climber("anna").Metres);
        Assert.Equal(slope.Climber("anna").Metres, slope.Climber("boris").Metres);
        Expect.Close(0.5, slope.Climber("chen").Metres);
    }

    [Fact]
    public void GivesTheSameResultWhicheverPlayersActionReachedItFirst()
    {
        var scenario = TestSlope.Scenario(1, ["anna", "boris"]);
        ExpeditionSave ArrivingAs(IReadOnlyList<GameAction> actions)
        {
            var expedition = Expedition.Start(scenario, [new TestSlope()]);
            expedition.Advance(actions);
            Played.Advance(expedition, 100);
            return expedition.Save();
        }

        Expect.SameJson(
            ArrivingAs([Played.Clip("anna"), Played.Walk("boris", Direction.Up)]),
            ArrivingAs([Played.Walk("boris", Direction.Up), Played.Clip("anna")]));
    }

    [Fact]
    public void KeepsOneClimbersOwnActionsOfAStepInTheOrderTheyCame()
    {
        var slope = new TestSlope();
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"]), [slope]);

        expedition.Advance([Played.Walk("anna", Direction.Up), Played.Walk("anna", Direction.Stop)]);
        Assert.Equal(Direction.Stop, slope.Climber("anna").Walking);

        expedition.Advance([Played.Walk("anna", Direction.Stop), Played.Walk("anna", Direction.Up)]);
        Assert.Equal(Direction.Up, slope.Climber("anna").Walking);
    }

    [Fact]
    public void RefusesAnActionForAClimberWhoIsNotOnTheExpedition()
    {
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"]), [new TestSlope()]);

        Expect.Throws<ArgumentException>(() => expedition.Advance([Played.Walk("nobody", Direction.Up)]), "nobody");
    }

    [Fact]
    public void RunsTheRulesInTheOrderItWasGivenEachOnceAStep()
    {
        var diary = new List<string>();
        IRule[] rules = [new Listening("body", diary), new Listening("weather", diary)];

        Played.Advance(Expedition.Start(Played.Of(1, [], "body", "weather"), rules), 2);

        Assert.Equal(["body 0", "weather 0", "body 1", "weather 1"], diary);
    }

    [Fact]
    public void TellsEveryRuleEachStepsActionsInTheScenariosOrderOfClimbers()
    {
        var rule = new Listening("body", []);
        var expedition = Expedition.Start(Played.Of(1, ["anna", "boris"], "body"), [rule]);

        expedition.Advance([Played.Walk("boris", Direction.Up), Played.Walk("anna", Direction.Up), Played.Walk("boris", Direction.Stop)]);

        Assert.Equal(["anna", "boris", "boris"], rule.Heard);
    }
}

public class ExpeditionAndItsAgentsTests
{
    private static Scenario Scenario(IReadOnlyList<string> climbers) =>
        TestSlope.Scenario(1, climbers, TestSlope.Calm)
            .With("guiding", JsonState.From(false))
            .With("body", JsonState.From<object?>(null));

    [Fact]
    public void LetsAnAgentSteerItsClimberThroughTheSameDoorAsAPlayer()
    {
        var slope = new TestSlope();
        var expedition = Expedition.Start(Scenario(["anna", "pemba"]), [slope, new Guiding(slope, "pemba")]);

        expedition.Advance([Played.Walk("anna", Direction.Up)]);
        Played.Advance(expedition, 399);

        Expect.Close(20, slope.Climber("anna").Metres, 6);
        Assert.Equal(Direction.Stop, slope.Climber("pemba").Walking);
        Expect.Close(10, slope.Climber("pemba").Metres, 0);
    }

    [Fact]
    public void TellsEveryRuleAnAgentsActionsInTheStepTheyAreForInTheScenariosOrder()
    {
        var slope = new TestSlope();
        var heard = new Listening("body", []);
        var expedition = Expedition.Start(Scenario(["pemba", "anna"]), [new Guiding(slope, "pemba"), heard, slope]);

        expedition.Advance([Played.Walk("anna", Direction.Up)]);

        Assert.Equal(["pemba", "anna"], heard.Heard);
        Assert.True(slope.Climber("pemba").Metres > 0);
    }

    [Fact]
    public void LogsThePlayersActionsAloneAReplaySteersTheAgentsClimberAgain()
    {
        Expedition Play()
        {
            var slope = new TestSlope();
            var expedition = Expedition.Start(Scenario(["anna", "pemba"]), [slope, new Guiding(slope, "pemba")]);
            expedition.Advance([Played.Walk("anna", Direction.Up)]);
            Played.Advance(expedition, 300);
            return expedition;
        }
        var save = Play().Save();

        var slope = new TestSlope();
        var replayed = Expedition.Start(save.Scenario, [slope, new Guiding(slope, "pemba")]);
        var log = new ActionLog(save.Actions);
        while (replayed.Step < save.Step)
        {
            replayed.Advance(log.ActionsAt(replayed.Step));
        }

        Assert.Equal(["anna"], save.Actions.SelectMany(step => step.Actions.Select(action => action.Climber)));
        Expect.SameJson(save, replayed.Save());
    }
}

public class ExpeditionAndChanceTests
{
    [Fact]
    public void GivesTheSameExpeditionForTheSameSeedAndTheSameActions()
    {
        Expect.SameJson(Played.Out(2026), Played.Out(2026));
    }

    [Fact]
    public void GivesADifferentExpeditionForEachSeedWithTheSameActions()
    {
        var expeditions = Enumerable.Range(0, 100).Select(seed => JsonState.Text(Played.Out(seed).Rules)).ToHashSet();

        Assert.Equal(100, expeditions.Count);
    }

    [Fact]
    public void GivesAnotherEndingForAnotherActionOnTheSameSeed()
    {
        bool Ending(IReadOnlyList<GameAction> actions)
        {
            var slope = new TestSlope();
            var expedition = Expedition.Start(TestSlope.Scenario(7, ["boris"]), [slope]);
            expedition.Advance(actions);
            while (!slope.EveryoneDone)
            {
                expedition.Advance();
            }
            return slope.Climber("boris").Fallen;
        }

        Assert.True(Ending([Played.Walk("boris", Direction.Up)]));
        Assert.False(Ending([Played.Clip("boris"), Played.Walk("boris", Direction.Up)]));
    }

    [Fact]
    public void BringsAMistakesPriceLaterAtAMomentTheSeedDecides()
    {
        int? FallingStep(double seed)
        {
            var slope = new TestSlope();
            var expedition = Expedition.Start(TestSlope.Scenario(seed, ["anna", "boris"]), [slope]);
            Played.PlayTo(expedition, 2500);
            return slope.Climber("boris").Slips.Count > 0 ? slope.Climber("boris").Slips[0] : null;
        }

        var moments = Enumerable.Range(0, 50).Select(seed => FallingStep(seed)).ToList();

        Assert.All(moments, moment => Assert.NotNull(moment));
        Assert.True(moments.ToHashSet().Count > 1);
    }

    [Fact]
    public void KeepsConditionsSetInAdvanceOnEverySeed()
    {
        bool Fallen(double seed, TestConditions conditions)
        {
            var slope = new TestSlope();
            slope.Load(Played.Out(seed, conditions).Rules["test-slope"]);
            return slope.Climber("boris").Fallen;
        }

        for (var seed = 0; seed < 50; seed += 1)
        {
            Assert.False(Fallen(seed, TestSlope.Calm));
            Assert.True(Fallen(seed, TestSlope.Harsh));
        }
    }
}

public class ExpeditionSavesTests
{
    [Fact]
    public void StartsFromAScenariosStartStateWhichHasTheFormOfASave()
    {
        var scenario = TestSlope.Scenario(1, ["anna", "boris"]);

        Expect.SameJson(scenario.Start, Expedition.Start(scenario, [new TestSlope()]).Save().Rules);
    }

    [Fact]
    public void GoesOnFromASaveThroughJsonAsIfItHadNeverStopped()
    {
        var scenario = TestSlope.Scenario(11, ["anna", "boris"]);
        var whole = Expedition.Start(scenario, [new TestSlope()]);
        Played.PlayTo(whole, 1500);

        var interrupted = Expedition.Start(scenario, [new TestSlope()]);
        Played.PlayTo(interrupted, 700);
        var save = JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(interrupted.Save()), JsonState.Options)!;
        var resumed = Expedition.Resume(save, [new TestSlope()]);
        Played.PlayTo(resumed, 1500);

        Expect.SameJson(whole.Save(), resumed.Save());
    }

    [Fact]
    public void RefusesANegativeSavedStepBeforeLoadingRules()
    {
        var scenario = TestSlope.Scenario(1, ["anna"], TestSlope.Calm);
        var slope = new TestSlope();
        var live = Expedition.Start(scenario, [slope]);
        live.Advance([Played.Walk("anna", Direction.Up)]);
        var before = live.Save();
        var invalid = Expedition.Start(scenario, [new TestSlope()]).Save() with { Step = -1 };

        Assert.Throws<ArgumentOutOfRangeException>(() => Expedition.Resume(invalid, [slope]));
        Expect.SameJson(before, live.Save());
    }

    [Fact]
    public void KeepsASaveAsItWasWhileTheExpeditionGoesOn()
    {
        var expedition = Expedition.Start(TestSlope.Scenario(13, ["anna", "boris"]), [new TestSlope()]);
        Played.PlayTo(expedition, 500);
        var save = expedition.Save();
        var whenSaved = JsonState.Text(save);

        Played.PlayTo(expedition, 1000);

        Assert.Equal(whenSaved, JsonState.Text(save));
    }

    [Fact]
    public void ReplaysFromItsScenarioAndItsLogStepForStep()
    {
        var save = Played.Out(12);

        var replayed = Expedition.Start(save.Scenario, [new TestSlope()]);
        var log = new ActionLog(save.Actions);
        while (replayed.Step < save.Step)
        {
            replayed.Advance(log.ActionsAt(replayed.Step));
        }

        Expect.SameJson(save, replayed.Save());
    }

    [Fact]
    public void RefusesARuleTheScenarioGivesNoStartState()
    {
        IRule[] rules = [new TestSlope(), new Listening("weather", [])];

        Expect.Throws<ArgumentException>(() => Expedition.Start(TestSlope.Scenario(1, ["anna"]), rules), "weather");
    }

    [Fact]
    public void RefusesTwoRulesOfOneNameASaveCouldNotTellThemApart()
    {
        Expect.Throws<ArgumentException>(() => Expedition.Start(TestSlope.Scenario(1, ["anna"]), [new TestSlope(), new TestSlope()]), "test-slope");
    }

    [Fact]
    public void WritesASaveAsTodaysGameDoes()
    {
        var save = JsonState.From(Played.Out(5));

        Assert.Equal(["scenario", "step", "random", "rules", "actions"], save.EnumerateObject().Select(field => field.Name));
        Assert.Equal(["seed", "climbers", "start"], save.GetProperty("scenario").EnumerateObject().Select(field => field.Name));
        Assert.Equal(
            """{"step":0,"actions":[{"kind":"clip","climber":"anna","cowstail":"first"},{"kind":"walk","climber":"anna","direction":"up"},{"kind":"walk","climber":"boris","direction":"up"}]}""",
            save.GetProperty("actions")[0].GetRawText());
    }
}

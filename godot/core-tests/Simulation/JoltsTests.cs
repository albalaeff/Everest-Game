using System.Text.Json;
using Everest.Replays;
using Everest.Simulation.Testing;
using Xunit;
using static Everest.Simulation.Tests.Jolting;

namespace Everest.Simulation.Tests;

/// <summary>What the jolts' tests share (<c>jolts.test.ts</c>): the test's own numbers, not the
/// game's, which are the knowledge base's <c>hazards.gust-*</c> and <c>hazards.twist-*</c>. At a
/// ratio of 10 a step is half a mountain second, so 72 jolts an hour is a chance of 1 in 100 a
/// step.</summary>
internal static class Jolting
{
    public const double Compression = 10;

    public static readonly JoltSettings Settings = new(
        new Dictionary<JoltKind, JoltOdds>
        {
            [JoltKind.Gust] = new(Rate: 72, Warmth: 5, Snow: 2, Wind: 10, Warning: 5, Slip: 1),
            [JoltKind.Twist] = new(Rate: 72, Warmth: 3, Snow: 1, Wind: 2, Warning: 0, Slip: 1),
        },
        new WarmthHours(From: 6, Peak: 14, Until: 20),
        new SunShares(Cloud: 0.5, Snow: 0));

    /// <summary>Every step a climber spends on a gust's stretch, one comes, five mountain seconds
    /// later.</summary>
    public static readonly JoltSettings Certain = Settings with
    {
        Kinds = new Dictionary<JoltKind, JoltOdds>
        {
            [JoltKind.Gust] = Settings.Kinds[JoltKind.Gust] with { Rate = 100_000 },
            [JoltKind.Twist] = Settings.Kinds[JoltKind.Twist] with { Rate = 100_000 },
        },
    };

    public static readonly JoltZone Open = new("open", JoltKind.Gust, 20, 40);
    public static readonly JoltZone Lashed = new("lashed", JoltKind.Twist, 50, 60);

    public static Scenario ScenarioOf(double seed, string time, JoltStart start) => new(
        seed,
        ["first", "second"],
        new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", time)),
            [Jolts.RuleName] = Jolts.StartState(start),
        });
}

/// <summary>An expedition of the clock and the jolts alone, on ground a test moves its climbers on.</summary>
internal sealed class Jolted
{
    public Jolted(TestGround ground, JoltStart start, JoltSettings? settings = null, string time = "03:00", double seed = 1)
    {
        Ground = ground;
        Jolts = new Jolts(settings ?? Settings, Clock, ground);
        Expedition = Expedition.Start(ScenarioOf(seed, time, start), [Clock, Jolts]);
    }

    public MountainClock Clock { get; } = new(Compression);

    public TestGround Ground { get; }

    public Jolts Jolts { get; }

    public Expedition Expedition { get; }

    public Jolted Play(int steps)
    {
        for (var step = 0; step < steps; step += 1)
        {
            Expedition.Advance();
        }
        return this;
    }
}

/// <summary>
/// The jolts (#197): a gust across the open slope and a lashed ladder twisting under whoever is on
/// it come from time to time, more often in the morning's warmth and in wind, and only on a stretch
/// someone is on; each shows coming first, and then slips those it catches at its chance, as
/// unsteady as they are where they stand.
/// </summary>
public class JoltsTests
{
    [Fact]
    public void BringsAGustOntoTheOpenSlopeWithSomeoneOnItWarnedOfFirstAndSlipsWhomItCatches()
    {
        var ground = new TestGround(("first", 30), ("second", 10));
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Clear, [Open]), Certain);
        jolted.Play(1);
        var (coming, below) = (jolted.Jolts.ComingTo("first"), jolted.Jolts.ComingTo("second"));
        jolted.Play(10);

        Assert.Equal(JoltKind.Gust, coming);
        Assert.Null(below);
        var jolt = jolted.Jolts.Came[0];
        Assert.Equal("open", jolt.Zone);
        Assert.Equal(JoltKind.Gust, jolt.Kind);
        Assert.Equal(["first"], jolt.Caught);
        Assert.Equal(["first"], jolt.Slipped);
        Assert.Equal([("first", 10)], ground.Upsets);
    }

    [Fact]
    public void DrawsNothingOnAStretchNobodyIsOn()
    {
        var ground = new TestGround(("first", 10), ("second", 12));
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Wind, [Open, Lashed]), Certain);
        jolted.Play(200);

        Assert.Empty(jolted.Jolts.Came);
        Assert.Empty(jolted.Jolts.Warnings);
    }

    [Fact]
    public void TwistsALashedLadderUnderWhoeverIsOnItAndSparesOneBesideItOnTheGround()
    {
        var ground = new TestGround(("first", 55), ("second", 51));
        ground.Onto("first");
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Clear, [Lashed]), Certain);
        jolted.Play(1);

        var jolt = jolted.Jolts.Came[0];
        Assert.Equal(JoltKind.Twist, jolt.Kind);
        Assert.Equal(["first"], jolt.Caught);
        Assert.Equal(["first"], ground.Upsets.Select(upset => upset.Climber));
    }

    [Fact]
    public void SlipsNobodyWhereNothingSlipsAndOneBracedAtTheShareOfTheChanceTheyKeep()
    {
        var seeds = Enumerable.Range(1, 40);
        var slipped = seeds.Select(seed =>
        {
            var each = new TestGround(("first", 25), ("second", 35));
            each.Steady("first", 0);
            each.Steady("second", 0.5);
            new Jolted(each, new JoltStart(HazardWeather.Clear, [Open]), Certain, "03:00", seed).Play(11);
            return each.Upsets.Select(upset => upset.Climber).ToList();
        }).ToList();

        Assert.All(slipped, upset => Assert.DoesNotContain("first", upset));
        var halves = slipped.Count(upset => upset.Contains("second"));
        Assert.True(halves > 10);
        Assert.True(halves < 30);
    }

    [Fact]
    public void ComesMoreOftenInTheMorningsWarmthAndInWindThanInTheColdOfTheNight()
    {
        var jolts = new Jolts(Settings, new MountainClock(Compression), new TestGround());
        var night = jolts.PerHour(JoltKind.Gust, 3 * 3600, HazardWeather.Clear);
        var warmest = jolts.PerHour(JoltKind.Gust, 14 * 3600, HazardWeather.Clear);
        var windy = jolts.PerHour(JoltKind.Gust, 3 * 3600, HazardWeather.Wind);

        Assert.Equal(72, night);
        Assert.Equal(72 * 5, warmest);
        Assert.Equal(72 * 10, windy);
    }

    [Fact]
    public void GoesOnTheSameFromASaveMadeWhileAGustIsOnItsWay()
    {
        IReadOnlyList<Jolt> Run(int? saveAt)
        {
            var ground = new TestGround(("first", 30), ("second", 35));
            var jolted = new Jolted(ground, new JoltStart(HazardWeather.Clear, [Open]), Settings, "09:00");
            if (saveAt is not { } at)
            {
                jolted.Play(400);
                return jolted.Jolts.Came;
            }
            jolted.Play(at);
            var saved = JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(jolted.Expedition.Save()), JsonState.Options)!;
            var clock = new MountainClock(Compression);
            var again = new Jolts(Settings, clock, ground);
            var resumed = Expedition.Resume(saved, [clock, again]);
            for (var step = at; step < 400; step += 1)
            {
                resumed.Advance();
            }
            return again.Came;
        }

        Assert.NotEmpty(Run(null));
        Expect.SameJson(Run(null), Run(137));
    }

    [Fact]
    public void KnowsOnlyGustsAndTwistsOnStretchesThatRunForward()
    {
        static JsonElement Start(JoltZone zone) => Jolts.StartState(new JoltStart(HazardWeather.Clear, [zone]));

        Expect.Throws<ArgumentException>(
            () => Start(Open with { Kind = (JoltKind)99 }),
            "The zone open is of a jolt the game doesn't know, 99");
        Expect.Throws<ArgumentException>(
            () => Start(Open with { From = 40, To = 20 }),
            "The zone open has to run forward along the ground, not 40–20 m");
        Expect.Throws<ArgumentException>(
            () => Jolts.StartState(new JoltStart((HazardWeather)99, [])),
            "The jolts don't know the weather 99");
        // A kind or a weather the jolts don't know comes only from JSON in C#, which doesn't read it.
        Expect.Throws<JsonException>(() => JsonState.To<JoltZone>(JsonState.Parse(
            """{"id":"open","kind":"serac","from":20,"to":40}""")));
        Expect.Throws<JsonException>(() => JsonState.To<JoltStart>(JsonState.Parse("""{"weather":"fog","zones":[]}""")));
    }
}

public class JoltsBroughtBetweenStepsByTheGodModeTests
{
    [Fact]
    public void BringsAGustOnItsWayToAClimberOnItsStretchNowWarnedOfFirstAsTheChanceBringsOne()
    {
        var ground = new TestGround(("first", 30), ("second", 10));
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Clear, [Open, Lashed]));

        var brought = jolted.Jolts.Bring(JoltKind.Gust, "first", 0);
        var coming = jolted.Jolts.Warnings;
        jolted.Play(11);

        Assert.True(brought);
        Assert.Equal([new JoltWarning("open", JoltKind.Gust, 0, 10)], coming);
        var jolt = jolted.Jolts.Came[0];
        Assert.Equal("open", jolt.Zone);
        Assert.Equal(JoltKind.Gust, jolt.Kind);
        Assert.Equal(["first"], jolt.Caught);
        Assert.Equal(("first", 10), ground.Upsets[0]);
    }

    [Fact]
    public void BringsATwistOntoTheLashedLadderAClimberIsAtAndCatchesThemOnIt()
    {
        var ground = new TestGround(("first", 55), ("second", 10));
        ground.Onto("first");
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Clear, [Open, Lashed]));

        var brought = jolted.Jolts.Bring(JoltKind.Twist, "first", 4);
        jolted.Play(5);

        Assert.True(brought);
        var jolt = jolted.Jolts.Came[0];
        Assert.Equal("lashed", jolt.Zone);
        Assert.Equal(JoltKind.Twist, jolt.Kind);
        Assert.Equal(4, jolt.Step);
    }

    [Fact]
    public void BringsNoneWhereNoStretchOfItsKindIsUnderTheClimberOrOneIsOnItsWayThereAlready()
    {
        var ground = new TestGround(("first", 30), ("second", 10));
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Clear, [Open, Lashed]));

        var twist = jolted.Jolts.Bring(JoltKind.Twist, "first", 0);
        var below = jolted.Jolts.Bring(JoltKind.Gust, "second", 0);
        jolted.Jolts.Bring(JoltKind.Gust, "first", 0);
        var again = jolted.Jolts.Bring(JoltKind.Gust, "first", 0);

        Assert.Equal([false, false, false], [twist, below, again]);
        Assert.Single(jolted.Jolts.Warnings);
    }

    [Fact]
    public void IsCalmedBetweenStepsTheJoltOnItsWayNeverComesNoneCanBeBroughtAndASaveKeepsIt()
    {
        var jolted = new Jolted(new TestGround(("first", 30)), new JoltStart(HazardWeather.Wind, [Open]));
        jolted.Jolts.Bring(JoltKind.Gust, "first", 0);

        jolted.Jolts.Calm();
        jolted.Play(72_000);

        Assert.Empty(jolted.Jolts.Warnings);
        Assert.Empty(jolted.Jolts.Came);
        Assert.False(jolted.Jolts.Bring(JoltKind.Gust, "first", jolted.Expedition.Step));
        var saved = jolted.Expedition.Save().Rules[Jolts.RuleName];
        Assert.Equal(0, saved.GetProperty("zones").GetArrayLength());
        Assert.Equal(0, saved.GetProperty("warnings").GetArrayLength());
    }

    [Fact]
    public void ChangesTheWeatherBetweenStepsAndASaveKeepsIt()
    {
        var jolted = new Jolted(new TestGround(("first", 0)), new JoltStart(HazardWeather.Clear, [Open]));

        jolted.Jolts.ChangeWeather(HazardWeather.Wind);

        Assert.Equal("wind", jolted.Expedition.Save().Rules[Jolts.RuleName].GetProperty("weather").GetString());
        Expect.Throws<ArgumentException>(() => jolted.Jolts.ChangeWeather((HazardWeather)99), "The jolts don't know the weather 99");
    }
}

/// <summary>Not in today's tests: the jolts held to today's game draw for draw, till the replays
/// of whole climbs hold the joined core to it (#399). The steps, the draws and the JSON were
/// recorded from today's game (<c>jolts.ts</c>) playing the same scenarios, and the climbs' states
/// are the replays' own.</summary>
public class JoltsAsTodaysGameTests
{
    /// <summary>The climbs today's game recorded with the jolts in them (<c>core-tests/Replays/</c>).</summary>
    public static TheoryData<string> Climbs =>
        [.. Replay.Names.Where(name => Replay.Read(name).RuleNames.Contains(Jolts.RuleName))];

    [Theory]
    [MemberData(nameof(Climbs))]
    public void SavesTheStateOfAClimbTodaysGameRecordedAsItLoadedIt(string climb)
    {
        var state = Replay.Read(climb).Checkpoint.Rules[Jolts.RuleName];
        var jolts = new Jolts(Settings, new MountainClock(Compression), new TestGround());

        jolts.Load(state);

        Assert.Equal(state.GetRawText(), jolts.Save().GetRawText());
    }

    [Fact]
    public void SavesTheSameJsonAsTodaysGameToTheLetter()
    {
        var ground = new TestGround(("first", 30), ("second", 55));
        ground.Onto("second");
        ground.Steady("first", 0.5);

        // In a wind at ten in the morning, gusts come over the first climber, braced to half the
        // chance, and the lashed ladder twists under the second; a gust is on its way at the end.
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Wind, [Open, Lashed]), Settings, "10:00").Play(61);

        Assert.Equal(
            OneLine("""
                {"scenario":{"seed":1,"climbers":["first","second"],"start":{
                "mountain-clock":{"date":"2026-04-20","time":"10:00","steps":0,"skipped":0},
                "jolts":{"weather":"wind","zones":[{"id":"open","kind":"gust","from":20,"to":40},
                {"id":"lashed","kind":"twist","from":50,"to":60}],"warnings":[],"jolts":[]}}},
                "step":61,"random":[-849655999,854339038,1286514698,779898170],
                "rules":{"mountain-clock":{"date":"2026-04-20","time":"10:00","steps":61,"skipped":0},
                "jolts":{"weather":"wind","zones":[{"id":"open","kind":"gust","from":20,"to":40},
                {"id":"lashed","kind":"twist","from":50,"to":60}],
                "warnings":[{"zone":"open","kind":"gust","began":60,"comes":70}],
                "jolts":[{"zone":"open","kind":"gust","step":17,"timeOfDay":36009,"caught":["first"],"slipped":["first"]},
                {"zone":"open","kind":"gust","step":32,"timeOfDay":36016.5,"caught":["first"],"slipped":["first"]},
                {"zone":"lashed","kind":"twist","step":34,"timeOfDay":36017.5,"caught":["second"],"slipped":["second"]},
                {"zone":"lashed","kind":"twist","step":40,"timeOfDay":36020.5,"caught":["second"],"slipped":["second"]},
                {"zone":"open","kind":"gust","step":44,"timeOfDay":36022.5,"caught":["first"],"slipped":["first"]},
                {"zone":"lashed","kind":"twist","step":45,"timeOfDay":36023,"caught":["second"],"slipped":["second"]},
                {"zone":"open","kind":"gust","step":56,"timeOfDay":36028.5,"caught":["first"],"slipped":[]}]}},
                "actions":[]}
                """),
            JsonState.Text(jolted.Expedition.Save()));
        Assert.Equal(
            [("first", 17), ("first", 32), ("second", 34), ("second", 40), ("first", 44), ("second", 45)],
            ground.Upsets);
    }

    [Fact]
    public void JoltsOnTheSameStepsAsTodaysGameForTheSameSeed()
    {
        var ground = new TestGround(("first", 30), ("second", 35));
        var jolted = new Jolted(ground, new JoltStart(HazardWeather.Clear, [Open]), Settings, "09:00").Play(400);

        Assert.Equal([114, 152, 185, 227, 238, 293, 313], jolted.Jolts.Came.Select(jolt => jolt.Step));
        Assert.All(jolted.Jolts.Came, jolt => Assert.Equal(["first", "second"], jolt.Slipped));
        Assert.Equal([-630557432, -524774934, 239426591, 1207510572], jolted.Expedition.Save().Random);
    }

    /// <summary>Today's JSON, laid over lines here to be read: it's one line, with no spaces.</summary>
    private static string OneLine(string text) => string.Concat(text.Split('\n').Select(line => line.Trim()));
}

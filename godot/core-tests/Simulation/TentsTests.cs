using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The slope, the bottles and the bodies under the tents: where everyone stands, who's under
/// cover, the water each carries of the three litres their bottles hold, what they ate, and the
/// steps each slept through.</summary>
internal sealed class TentWorld : ICampground, IFlasks, ISleeper
{
    public OrderedDictionary<string, double> Places { get; } = new(StringComparer.Ordinal)
    {
        ["anna"] = 3,
        ["boris"] = 7.5,
        ["pemba"] = 12,
    };

    public HashSet<string> Sheltered { get; } = [];

    public HashSet<string> Fallen { get; } = [];

    /// <summary>Who lies with a bone broken (#241).</summary>
    public HashSet<string> Hurt { get; } = [];

    /// <summary>Who has walked off the trail across the glacier (#338).</summary>
    public HashSet<string> OffTrail { get; } = [];

    /// <summary>Whom each rescuer carries on their back (#241).</summary>
    public Dictionary<string, string> Carried { get; } = [];

    public Dictionary<string, double> Bottles { get; } = new() { ["anna"] = 1, ["boris"] = 1, ["pemba"] = 1 };

    public Dictionary<string, double> Eaten { get; } = [];

    public Dictionary<string, int> Slept { get; } = [];

    public IReadOnlyList<string> Climbers => [.. Places.Keys];

    public double Along(string id) => Places.GetValueOrDefault(id);

    public CampgroundClimber Climber(string id) =>
        new(Fallen.Contains(id), false, Hurt.Contains(id), Carried.GetValueOrDefault(id), !OffTrail.Contains(id));

    public void Shelter(string id, bool inside)
    {
        if (inside)
        {
            Sheltered.Add(id);
        }
        else
        {
            Sheltered.Remove(id);
        }
    }

    public double Water(string id) => Bottles.GetValueOrDefault(id);

    public double Room(string id) => 3 - Water(id);

    public void Pour(string id, double litres) => Bottles[id] = Math.Min(3, Math.Max(0, Water(id) + litres));

    public void Eat(string id, double kcal) => Eaten[id] = Eaten.GetValueOrDefault(id) + kcal;

    public void Sleep(string id) => Slept[id] = Slept.GetValueOrDefault(id) + 1;
}

/// <summary>What the tents' tests share: their numbers, the camps, and a night at them.</summary>
internal static class Camping
{
    /// <summary>A step from a door is near enough to go in. A litre of snow melts in 12 minutes on
    /// 40 g of gas; a meal of 600 kcal takes 15 minutes, 10 g and 0.4 L; a nap is an hour, and the
    /// alarm rings at 02:00.</summary>
    public static readonly TentNumbers Numbers = new(
        Reach: 1,
        Melt: new MeltNumbers(12 * 60, 40, 1),
        Meal: new MealNumbers(15 * 60, 10, 0.4, 600),
        Nap: 3600,
        Wake: 2 * 3600);

    /// <summary>Base Camp, its tents' doors at 3 and 7 m along, never short of gas or meals, with a
    /// guitar; Camp 1, a door at 103 m, with 100 g of gas and two meals. Pemba is the Sherpa.</summary>
    public static readonly TentStart Pitched = new(
        [
            new TentCamp("base-camp", [3, 7], null, null, true),
            new TentCamp("camp-1", [103], 100, 2, false),
        ],
        ["pemba"]);

    /// <summary>A minute of the mountain's time in a second of play, from 22:00.</summary>
    public static (Expedition Expedition, Tents Tents, TentWorld World, MountainClock Clock) Camp(string time = "22:00", ExpeditionSave? resumed = null)
    {
        var clock = new MountainClock(60);
        var world = new TentWorld();
        var tents = new Tents(Numbers, clock, world, world, world, Pitched);
        var scenario = new Scenario(
            1,
            ["anna", "boris", "pemba"],
            new Dictionary<string, JsonElement>
            {
                [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-05-01", time)),
                [Tents.RuleName] = Tents.StartState(Pitched),
            },
            ["pemba"]);
        IRule[] rules = [clock, tents];
        var expedition = resumed is null ? Expedition.Start(scenario, rules) : Expedition.Resume(resumed, rules);
        return (expedition, tents, world, clock);
    }

    /// <summary>Takes a step with <paramref name="actions"/>, then plays <paramref name="minutes"/>
    /// of the mountain's time.</summary>
    public static void Play(Expedition expedition, double minutes, IReadOnlyList<GameAction>? actions = null)
    {
        expedition.Advance(actions ?? []);
        for (var step = 0; step < minutes * SimulationClock.StepsPerSecond; step += 1)
        {
            expedition.Advance();
        }
    }

    public static GameAction GoIn(string climber) => new TentDoorway(climber, Going.In);

    public static GameAction GoOut(string climber) => new TentDoorway(climber, Going.Out);

    public static GameAction Doing(string climber, Chore what) => new TentChore(climber, what);
}

public class TentsGoingInAndOutTests
{
    [Fact]
    public void TakesAClimberInAtTheDoorTheyStandAtAndLetsThemOutAgain()
    {
        var (expedition, tents, world, _) = Camping.Camp();

        Assert.Equal(new TentDoor("base-camp", 0, 3), tents.Door("anna"));
        Assert.Null(tents.Tent("anna"));

        expedition.Advance([Camping.GoIn("anna")]);

        var tent = tents.Tent("anna")!;
        Assert.Equal("base-camp", tent.Camp);
        Assert.Equal(0, tent.Tent);
        Assert.Null(tent.Chore);
        Assert.Null(tents.Door("anna"));
        Assert.Contains("anna", world.Sheltered);

        expedition.Advance([Camping.GoOut("anna")]);

        Assert.Null(tents.Tent("anna"));
        Assert.DoesNotContain("anna", world.Sheltered);
    }

    [Fact]
    public void GoesIntoTheNearerOfTwoDoorsWithinAStepOfIt()
    {
        var (expedition, tents, _, _) = Camping.Camp();

        expedition.Advance([Camping.GoIn("boris")]);

        Assert.Equal("base-camp", tents.Tent("boris")!.Camp);
        Assert.Equal(1, tents.Tent("boris")!.Tent);
    }

    [Fact]
    public void TakesNobodyInWhoStandsAwayFromEveryDoorOrWhosOffTheirFeet()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Places["anna"] = 5;
        world.Fallen.Add("boris");

        Assert.Null(tents.Door("anna"));
        expedition.Advance([Camping.GoIn("anna"), Camping.GoIn("boris")]);

        Assert.Null(tents.Tent("anna"));
        Assert.Null(tents.Tent("boris"));
    }

    /// <summary>#241.</summary>
    [Fact]
    public void TakesNobodyInWhoLiesWithABoneBrokenOrHasACasualtyOnTheirBack()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Hurt.Add("anna");
        world.Carried["boris"] = "anna";

        Assert.Null(tents.Door("anna"));
        Assert.Null(tents.Door("boris"));
        expedition.Advance([Camping.GoIn("anna"), Camping.GoIn("boris")]);

        Assert.Null(tents.Tent("anna"));
        Assert.Null(tents.Tent("boris"));
        Assert.Empty(world.Sheltered);
    }

    /// <summary>#338.</summary>
    [Fact]
    public void TakesNobodyInFromOffTheTrailAcrossTheGlacierFromTheDoors()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.OffTrail.Add("anna");

        Assert.Null(tents.Door("anna"));
        Assert.NotNull(tents.Door("boris"));
        expedition.Advance([Camping.GoIn("anna")]);

        Assert.Null(tents.Tent("anna"));
        Assert.DoesNotContain("anna", world.Sheltered);
    }

    [Fact]
    public void PutsOutWhoeverIsKnockedOffTheirFeetOrStoodSomewhereElse()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna"), Camping.GoIn("boris")]);

        world.Fallen.Add("anna");
        world.Places["boris"] = 60;
        expedition.Advance();

        Assert.Null(tents.Tent("anna"));
        Assert.Null(tents.Tent("boris"));
        Assert.Empty(world.Sheltered);
    }
}

public class TentsTheStoveTests
{
    private sealed class Flasks(double water, double room) : IFlasks
    {
        public List<string> Reads { get; } = [];

        public double Room(string id)
        {
            Reads.Add(nameof(Room));
            return room;
        }

        public double Water(string id)
        {
            Reads.Add(nameof(Water));
            return water;
        }

        public void Pour(string id, double litres) => throw new InvalidOperationException("Checking a chore must not pour water.");
    }

    [Theory]
    [InlineData(0d, 0d, 3, 0, Lack.Gas, Lack.Meals)]
    [InlineData(0d, 1d, 0, 3, Lack.Gas, Lack.Water, "Water")]
    [InlineData(1e-6, 1d, 3, 0, Lack.Gas, Lack.Gas, "Water")]
    [InlineData(1d, 0.5, 3, 0, Lack.Room, Lack.Meals, "Room")]
    [InlineData(null, null, 3, 1e-6, Lack.Room, null, "Room", "Water")]
    [InlineData(2e-6, 1d, 0.4 - 1e-6, 2e-6, null, null, "Room", "Water")]
    public void ReportsTheFirstShortageAndOnlyReadsTheBottlesWhenNeeded(
        double? gas, double? meals, double water, double room, Lack? melt, Lack? cook, params string[] reads)
    {
        var camp = new TentCamp("camp", [3], gas, meals, false);
        var start = new TentStart([camp], []);
        var world = new TentWorld();
        var flasks = new Flasks(water, room);
        var tents = new Tents(Camping.Numbers, new MountainClock(60), world, flasks, world, start);
        tents.Load(Tents.StartState(start));
        tents.Advance(new Moment(0, 0, [Camping.GoIn("anna")], SeededRandom.FromSeed(1)));
        var before = tents.Save().GetRawText();

        for (var read = 0; read < 2; read++)
        {
            flasks.Reads.Clear();
            var lacks = tents.Tent("anna")!.Lacks;
            Assert.Equal(melt, lacks[Chore.Melt]);
            Assert.Equal(cook, lacks[Chore.Cook]);
            Assert.Equal(reads, flasks.Reads);
            Assert.Equal(before, tents.Save().GetRawText());
        }
    }

    [Fact]
    public void MeltsALitreOfSnowIntoTheBottlesInItsMinutesAndBaseCampsGasNeverRunsOut()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna")]);

        Camping.Play(expedition, 6, [Camping.Doing("anna", Chore.Melt)]);
        Assert.Equal(Chore.Melt, tents.Tent("anna")!.Chore);
        Assert.Null(tents.Tent("anna")!.Gas);
        Expect.Close(0.5, tents.Tent("anna")!.Progress, 2);
        Assert.Equal(1, world.Water("anna"));

        Camping.Play(expedition, 6);
        Assert.Null(tents.Tent("anna")!.Chore);
        Assert.Equal(2, world.Water("anna"));
    }

    [Fact]
    public void BurnsCamp1sGasAsItMeltsAndGoesOutWhenTheGasDoes()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Places["anna"] = 103;
        world.Bottles["anna"] = 0;
        expedition.Advance([Camping.GoIn("anna")]);

        Camping.Play(expedition, 12, [Camping.Doing("anna", Chore.Melt)]);
        Expect.Close(60, tents.Tent("anna")!.Gas!.Value, 6);
        Assert.Equal(1, world.Water("anna"));

        Camping.Play(expedition, 12, [Camping.Doing("anna", Chore.Melt)]);
        Camping.Play(expedition, 12, [Camping.Doing("anna", Chore.Melt)]);
        // 20 g were left: half a litre's worth, and the pot isn't melted through.
        Assert.Null(tents.Tent("anna")!.Chore);
        Assert.Equal(0, tents.Tent("anna")!.Gas);
        Assert.Equal(2, world.Water("anna"));
        Assert.Equal(Lack.Gas, tents.Tent("anna")!.Lacks[Chore.Melt]);
    }

    [Fact]
    public void MeltsNothingIntoFullBottles()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Bottles["anna"] = 3;
        expedition.Advance([Camping.GoIn("anna")]);

        expedition.Advance([Camping.Doing("anna", Chore.Melt)]);

        Assert.Null(tents.Tent("anna")!.Chore);
        Assert.Equal(Lack.Room, tents.Tent("anna")!.Lacks[Chore.Melt]);
    }

    [Fact]
    public void CooksAMealWithTheBottlesWaterAndTheCampsGasAndItsEatenWhenItsDone()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Places["anna"] = 103;
        expedition.Advance([Camping.GoIn("anna")]);

        Camping.Play(expedition, 15, [Camping.Doing("anna", Chore.Cook)]);

        Assert.Equal(600, world.Eaten["anna"]);
        Expect.Close(0.6, world.Water("anna"), 6);
        Assert.Null(tents.Tent("anna")!.Chore);
        Assert.Equal(1, tents.Tent("anna")!.Meals);
        Expect.Close(90, tents.Tent("anna")!.Gas!.Value, 6);
    }

    [Fact]
    public void RepeatedCookCommandsSpendSuppliesOnceAndKeepProgress()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Places["anna"] = 103;
        expedition.Advance([Camping.GoIn("anna")]);

        var cook = Camping.Doing("anna", Chore.Cook);
        expedition.Advance([cook, cook]);

        Assert.Equal(1, tents.Tent("anna")!.Meals);
        Expect.Close(0.6, world.Water("anna"), 6);
        Assert.Equal(Chore.Cook, tents.Tent("anna")!.Chore);

        Camping.Play(expedition, 6);
        var progress = tents.Tent("anna")!.Progress;
        expedition.Advance([cook]);

        Assert.True(tents.Tent("anna")!.Progress > progress);
        Assert.Equal(1, tents.Tent("anna")!.Meals);
        Expect.Close(0.6, world.Water("anna"), 6);

        Camping.Play(expedition, 9);
        Assert.Equal(600, world.Eaten["anna"]);
        Assert.Null(tents.Tent("anna")!.Chore);
        Expect.Close(90, tents.Tent("anna")!.Gas!.Value, 6);
    }

    [Fact]
    public void CooksNothingWithoutAMealTheWaterForItOrGas()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Places["anna"] = 103;
        world.Bottles["anna"] = 0.2;
        expedition.Advance([Camping.GoIn("anna")]);

        Assert.Equal(Lack.Water, tents.Tent("anna")!.Lacks[Chore.Cook]);
        expedition.Advance([Camping.Doing("anna", Chore.Cook)]);
        Assert.Null(tents.Tent("anna")!.Chore);
        Assert.Equal(2, tents.Tent("anna")!.Meals);
    }

    [Fact]
    public void StopsAChoreWhenAskedAndOneBegunTakesThePlaceOfTheOneInHand()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna")]);

        Camping.Play(expedition, 3, [Camping.Doing("anna", Chore.Melt)]);
        expedition.Advance([Camping.Doing("anna", Chore.Guitar)]);
        Assert.Equal(Chore.Guitar, tents.Tent("anna")!.Chore);
        Assert.Equal(0, tents.Tent("anna")!.Progress);

        expedition.Advance([Camping.Doing("anna", Chore.Stop)]);
        Assert.Null(tents.Tent("anna")!.Chore);
        Assert.Equal(1, world.Water("anna"));
    }

    [Fact]
    public void HasAGuitarAtBaseCampAlone()
    {
        var (expedition, tents, world, _) = Camping.Camp();
        world.Places["anna"] = 103;
        expedition.Advance([Camping.GoIn("anna"), Camping.GoIn("boris")]);

        Assert.False(tents.Tent("anna")!.Guitar);
        Assert.Equal(Lack.Guitar, tents.Tent("anna")!.Lacks[Chore.Guitar]);
        Assert.True(tents.Tent("boris")!.Guitar);
        Assert.Null(tents.Tent("boris")!.Lacks[Chore.Guitar]);
    }
}

public class TentsSleepTests
{
    [Fact]
    public void SkipsTheNightOnceEveryPlayerSleepsToTheAlarmAndTheSherpaSleepsItToo()
    {
        var (expedition, tents, world, clock) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna"), Camping.GoIn("boris")]);

        expedition.Advance([Camping.Doing("anna", Chore.Sleep)]);
        Assert.Equal(Chore.Sleep, tents.Tent("anna")!.Chore);
        Assert.Equal("22:00", MountainClock.Text(clock.TimeOfDay));

        expedition.Advance([Camping.Doing("boris", Chore.Sleep)]);

        Assert.Equal("02:00", MountainClock.Text(clock.TimeOfDay));
        Assert.Null(tents.Tent("anna")!.Chore);
        Assert.Null(tents.Tent("boris")!.Chore);
        Assert.Equal(clock.Elapsed, tents.Tent("anna")!.Slept!.To);
        Assert.True(world.Slept["anna"] > 0);
        Assert.Equal(1, world.Slept["pemba"]);
    }

    [Fact]
    public void SkipsANapsHourAndWakesTheOneWhoseSleepIsShorterFirst()
    {
        var (expedition, tents, _, clock) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna"), Camping.GoIn("boris")]);

        expedition.Advance([Camping.Doing("anna", Chore.Sleep), Camping.Doing("boris", Chore.Nap)]);

        Assert.Equal("23:00", MountainClock.Text(clock.TimeOfDay));
        Assert.Null(tents.Tent("boris")!.Chore);
        Assert.Equal(Chore.Sleep, tents.Tent("anna")!.Chore);
    }

    [Fact]
    public void SleepsThroughTheMountainsOwnTimeWhileAnotherPlayerIsAwake()
    {
        var (expedition, tents, world, clock) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna")]);

        Camping.Play(expedition, 30, [Camping.Doing("anna", Chore.Nap)]);

        Assert.Equal("22:30", MountainClock.Text(clock.TimeOfDay));
        Expect.Close(0.5, tents.Tent("anna")!.Progress, 2);
        Assert.Equal(30 * SimulationClock.StepsPerSecond, world.Slept["anna"]);
        Assert.False(world.Slept.ContainsKey("pemba"));
    }

    [Fact]
    public void WakesASleeperWhosAskedToStop()
    {
        var (expedition, tents, _, clock) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna")]);
        Camping.Play(expedition, 10, [Camping.Doing("anna", Chore.Sleep)]);

        expedition.Advance([Camping.Doing("anna", Chore.Stop)]);

        Assert.Null(tents.Tent("anna")!.Chore);
        Expect.Close(clock.Elapsed, tents.Tent("anna")!.Slept!.To, 6);
    }
}

public class TentsSavesTests
{
    [Fact]
    public void RefusesASavedOccupantOfAMissingCampBeforeChangingTheTents()
    {
        var (expedition, tents, _, _) = Camping.Camp();
        expedition.Advance([Camping.GoIn("anna")]);

        var before = tents.Save();
        var invalid = JsonNode.Parse(before.GetRawText())!;
        invalid["inside"]!.AsArray()[0]!["camp"] = "missing-camp";

        Assert.Throws<ArgumentException>(() => tents.Load(JsonState.Parse(invalid.ToJsonString())));
        Assert.Equal(before.GetRawText(), tents.Save().GetRawText());
        Assert.Equal("base-camp", tents.Tent("anna")!.Camp);
    }

    [Fact]
    public void GoesOnFromASaveAsItWasWhosInsideTheChoreHalfDoneTheGasLeft()
    {
        var first = Camping.Camp();
        first.World.Places["anna"] = 103;
        first.Expedition.Advance([Camping.GoIn("anna")]);
        Camping.Play(first.Expedition, 6, [Camping.Doing("anna", Chore.Melt)]);

        var second = Camping.Camp("22:00", first.Expedition.Save());
        second.World.Places["anna"] = 103;
        Camping.Play(second.Expedition, 6);

        Assert.Null(second.Tents.Tent("anna")!.Chore);
        Expect.Close(60, second.Tents.Tent("anna")!.Gas!.Value, 6);
        Assert.Equal(2, second.World.Water("anna"));
        Assert.Contains("anna", second.World.Sheltered);
    }

    [Fact]
    public void PitchesTheCampsAfreshUnderASaveFromBeforeThereWereTentsToGoInto()
    {
        var (expedition, _, _, _) = Camping.Camp();
        var save = expedition.Save();
        var before = save with
        {
            Rules = new Dictionary<string, JsonElement> { [MountainClock.RuleName] = save.Rules[MountainClock.RuleName] },
        };

        var (resumed, tents, _, _) = Camping.Camp("22:00", before);
        resumed.Advance([Camping.GoIn("anna")]);

        Assert.Equal("base-camp", tents.Tent("anna")!.Camp);
        Assert.Null(tents.Tent("anna")!.Gas);
    }

    /// <summary>Not one of today's tests: the steps of Recorded/tents.json, as today's rule played
    /// them, give the same saves, bottles, meals and sleep, to the last digit.</summary>
    [Fact]
    public void WritesItsSavesAsTodaysGameDoes()
    {
        var today = Today.Recorded("tents.json");
        var (expedition, _, world, clock) = Camping.Camp();
        world.Places["anna"] = 103;
        world.Bottles["anna"] = 0.5;
        var saves = new List<JsonElement>();
        void Keep() => saves.Add(expedition.Save().Rules[Tents.RuleName]);

        expedition.Advance([Camping.GoIn("anna"), Camping.GoIn("boris")]);
        Keep();
        Camping.Play(expedition, 7, [Camping.Doing("anna", Chore.Melt)]);
        Keep();
        expedition.Advance([Camping.Doing("anna", Chore.Cook)]);
        Keep();
        Camping.Play(expedition, 20);
        Keep();
        expedition.Advance([Camping.Doing("boris", Chore.Nap), Camping.Doing("anna", Chore.Sleep)]);
        Keep();
        expedition.Advance([Camping.GoOut("boris"), Camping.Doing("anna", Chore.Melt)]);
        Keep();

        Today.Same(today.GetProperty("start"), expedition.Scenario.Start[Tents.RuleName]);
        var recorded = Today.Saves(today);
        Assert.Equal(recorded.Count, saves.Count);
        for (var step = 0; step < saves.Count; step += 1)
        {
            Today.Same(recorded[step], saves[step], $"saves[{step}]");
        }
        foreach (var (id, litres) in today.GetProperty("bottles").EnumerateObject().Select(field => (field.Name, field.Value.GetDouble())))
        {
            Assert.Equal(litres, world.Water(id));
        }
        Assert.Equal(today.GetProperty("eaten").GetProperty("anna").GetDouble(), world.Eaten["anna"]);
        Assert.Equal(
            today.GetProperty("slept").EnumerateObject().Select(field => (field.Name, field.Value.GetInt32())).Order(),
            world.Slept.Select(pair => (pair.Key, pair.Value)).Order());
        Assert.Equal(today.GetProperty("elapsed").GetDouble(), clock.Elapsed);
    }

    [Fact]
    public void RefusesACampWhoseTentsDoorsOrStockMakeNoSense()
    {
        var gas = Camping.Pitched with { Camps = [new TentCamp("c", [1], -5, 1, false)] };

        Expect.Throws<ArgumentException>(() => Tents.StartState(gas));
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The body and the slope under the packs: what Anna carries, drank and ate, where she is
/// and what's on her harness.</summary>
internal sealed class PackWorld : IShoulders, IHarness
{
    public double At { get; set; } = 2;

    public bool Falling { get; set; }

    public double Load { get; private set; }

    public double Drunk { get; private set; }

    public double Eaten { get; private set; }

    public HarnessGear Gear { get; private set; } = new(false, 0, false, false);

    public KitsUsed Used { get; set; } = new(0, 0);

    public void Carry(string id, double kilograms) => Load = kilograms;

    public void Drink(string id, double litres) => Drunk += litres;

    public void Eat(string id, double kcal) => Eaten += kcal;

    public double Along(string id) => At;

    public HarnessClimber Climber(string id) => new(Falling, false);

    public void Equip(string id, HarnessGear gear) => Gear = gear;

    public KitsUsed KitsSpent(string id) => Used;
}

public class PacksTests
{
    /// <summary>A jumar of 200 g, a tool of half a kilogram, a litre of water a kilogram, a bar 100 g
    /// and a bottle 4 kg; a drink is half a litre, and a bar 250 kcal.</summary>
    private static readonly PackNumbers Numbers = new(
        Weights: Counts(jumar: 0.2, iceTool: 0.5, water: 1, food: 0.1, oxygen: 4, firstAid: 0.4, rescueKit: 1.2),
        Most: Counts(jumar: 1, iceTool: 1, water: 3, food: 6, oxygen: 3, firstAid: 1, rescueKit: 1),
        Sip: 0.5,
        Bar: 250);

    /// <summary>Bottles of 120 L at 300 bar, none carried but what the pack holds, and a regulator up
    /// to 8 L/min.</summary>
    internal static readonly OxygenNumbers Oxygen = new(BottleLitres: 120, BottlePressure: 300, Bottles: 0, MaximumFlow: 8);

    private static readonly IReadOnlyDictionary<PackItem, double> Packed = Counts(jumar: 1, iceTool: 0, water: 2, food: 2, oxygen: 0, firstAid: 0, rescueKit: 0);
    private static readonly IReadOnlyDictionary<PackItem, double> Nothing = Counts(jumar: 0, iceTool: 0, water: 0, food: 0, oxygen: 0, firstAid: 0, rescueKit: 0);
    private static readonly IReadOnlyDictionary<PackItem, double> WithKits = With(With(Packed, PackItem.FirstAid, 1), PackItem.RescueKit, 1);

    private static IReadOnlyDictionary<PackItem, double> Counts(
        double jumar, double iceTool, double water, double food, double oxygen, double firstAid, double rescueKit) =>
        new Dictionary<PackItem, double>
        {
            [PackItem.Jumar] = jumar,
            [PackItem.IceTool] = iceTool,
            [PackItem.Water] = water,
            [PackItem.Food] = food,
            [PackItem.Oxygen] = oxygen,
            [PackItem.FirstAid] = firstAid,
            [PackItem.RescueKit] = rescueKit,
        };

    /// <summary><paramref name="counts"/> with <paramref name="count"/> of <paramref name="item"/>.</summary>
    private static IReadOnlyDictionary<PackItem, double> With(IReadOnlyDictionary<PackItem, double> counts, PackItem item, double count) =>
        new Dictionary<PackItem, double>(counts) { [item] = count };

    /// <summary>Anna with 8 kg besides her pack, at Base Camp, from 0 to 8 m along, whose stores
    /// never run out; Camp 1 is from 100 to 110 m, with its water alone, melted from the snow.</summary>
    private static (Expedition Expedition, Packs Packs, PackWorld World, OxygenSystem Oxygen) Climb(IReadOnlyDictionary<PackItem, double>? items = null)
    {
        items ??= Packed;
        var clock = new MountainClock(60);
        var oxygen = new OxygenSystem(Oxygen, clock);
        var world = new PackWorld();
        var packs = new Packs(Numbers, world, world, oxygen);
        var scenario = new Scenario(1, ["anna"], new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-05-20", "00:00")),
            [OxygenSystem.RuleName] = OxygenSystem.StartState(["anna"], items[PackItem.Oxygen]),
            [Packs.RuleName] = Packs.StartState(
                new PackStart(
                    [new PackOf("anna", 8, items)],
                    [
                        new CampStore(
                            "base-camp",
                            0,
                            8,
                            Nothing,
                            [PackItem.Jumar, PackItem.IceTool, PackItem.Water, PackItem.Food, PackItem.Oxygen, PackItem.FirstAid, PackItem.RescueKit]),
                        new CampStore("camp-1", 100, 110, Nothing, [PackItem.Water]),
                    ]),
                Numbers),
        });
        return (Expedition.Start(scenario, [clock, packs, oxygen]), packs, world, oxygen);
    }

    /// <summary>The expedition's save, through JSON and back, as a resumed climb reads it.</summary>
    private static ExpeditionSave ThroughJson(Expedition expedition) =>
        JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(expedition.Save()), JsonState.Options)!;

    private static GameAction Pack(PackItem item, PackMove change) => new PackChange("anna", item, change);

    private static GameAction Use(Provision item) => new UseItem("anna", item);

    [Fact]
    public void PutsThePacksWeightOnTheClimbersShouldersWithWhatTheyCarryBesidesAndItsGearOnTheirHarness()
    {
        var (expedition, packs, world, _) = Climb();
        expedition.Advance();

        var pack = packs.Pack("anna");
        Expect.SameJson(Packed, pack.Items);
        Assert.Equal("base-camp", pack.Camp);
        Expect.Close(2.4, pack.Weight, 9);
        Expect.Close(10.4, world.Load, 9);
        Assert.True(world.Gear.Jumar);
        Assert.Equal(1, world.Gear.Tools);
    }

    [Fact]
    public void TakesFromACampsStoreAndLeavesThereOneAtATimeUpToTheMostAClimberCarries()
    {
        var (expedition, packs, world, _) = Climb();
        expedition.Advance([Pack(PackItem.IceTool, PackMove.Take), Pack(PackItem.IceTool, PackMove.Take), Pack(PackItem.Jumar, PackMove.Leave)]);
        expedition.Advance([Pack(PackItem.Water, PackMove.Take), Pack(PackItem.Water, PackMove.Take)]);

        var items = packs.Pack("anna").Items;
        Assert.Equal(0, items[PackItem.Jumar]);
        Assert.Equal(1, items[PackItem.IceTool]);
        Assert.Equal(3, items[PackItem.Water]);
        Assert.False(world.Gear.Jumar);
        Assert.Equal(2, world.Gear.Tools);
        Expect.Close(8 + 0.5 + 3 + 0.2, world.Load, 9);
    }

    [Theory]
    [InlineData(PackItem.FirstAid)]
    [InlineData(PackItem.RescueKit)]
    public void CannotReturnAnAlreadySpentKitToACamp(PackItem item)
    {
        var (expedition, packs, world, _) = Climb(WithKits);
        world.At = 103;
        expedition.Advance();
        var stock = packs.Pack("anna").Stock![item];
        world.Used = item == PackItem.FirstAid ? new KitsUsed(1, 0) : new KitsUsed(0, 1);

        expedition.Advance([Pack(item, PackMove.Leave)]);

        Assert.Equal(stock, packs.Pack("anna").Stock![item]);
        Assert.Equal(0, packs.Pack("anna").Items[item]);
    }

    [Theory]
    [InlineData(PackItem.FirstAid)]
    [InlineData(PackItem.RescueKit)]
    public void CanReplaceASpentKitOnTheFirstStepAfterUse(PackItem item)
    {
        var (expedition, packs, world, _) = Climb(WithKits);
        expedition.Advance();
        world.Used = item == PackItem.FirstAid ? new KitsUsed(1, 0) : new KitsUsed(0, 1);

        expedition.Advance([Pack(item, PackMove.Take)]);

        Assert.Equal(1, packs.Pack("anna").Items[item]);
        Assert.True(item == PackItem.FirstAid ? world.Gear.FirstAid : world.Gear.RescueKit);
        expedition.Advance();
        Assert.Equal(1, packs.Pack("anna").Items[item]);
    }

    [Fact]
    public void PacksNothingAwayFromACampNorInAFall()
    {
        var (expedition, packs, world, _) = Climb();
        world.At = 50;
        expedition.Advance([Pack(PackItem.IceTool, PackMove.Take), Pack(PackItem.Water, PackMove.Leave)]);
        var onTheRoute = packs.Pack("anna");
        world.At = 2;
        world.Falling = true;
        expedition.Advance([Pack(PackItem.IceTool, PackMove.Take)]);

        Expect.SameJson(Packed, onTheRoute.Items);
        Assert.Null(onTheRoute.Camp);
        Assert.Null(onTheRoute.Stock);
        Expect.SameJson(Packed, packs.Pack("anna").Items);
    }

    [Fact]
    public void KeepsWhatsLeftAtACampThereForWhoeverComesBackForItItsEndlessStoresNeverRunOut()
    {
        var (expedition, packs, world, _) = Climb(With(Packed, PackItem.IceTool, 1));
        world.At = 105;
        expedition.Advance([Pack(PackItem.IceTool, PackMove.Leave), Pack(PackItem.Food, PackMove.Leave), Pack(PackItem.Water, PackMove.Take)]);
        var cached = packs.Pack("anna");
        expedition.Advance([Pack(PackItem.IceTool, PackMove.Take), Pack(PackItem.IceTool, PackMove.Take), Pack(PackItem.Jumar, PackMove.Take)]);

        Assert.Equal(0, cached.Items[PackItem.IceTool]);
        Assert.Equal(1, cached.Items[PackItem.Food]);
        Assert.Equal(3, cached.Items[PackItem.Water]);
        Expect.SameJson<IReadOnlyDictionary<PackItem, double?>?>(
            new Dictionary<PackItem, double?>
            {
                [PackItem.Jumar] = 0,
                [PackItem.IceTool] = 1,
                [PackItem.Water] = null,
                [PackItem.Food] = 1,
                [PackItem.Oxygen] = 0,
                [PackItem.FirstAid] = 0,
                [PackItem.RescueKit] = 0,
            },
            cached.Stock);
        var now = packs.Pack("anna");
        Assert.Equal(1, now.Items[PackItem.IceTool]);
        Assert.Equal(1, now.Items[PackItem.Jumar]);
        Assert.Equal(0, now.Stock![PackItem.IceTool]);
    }

    [Fact]
    public void DrinksTheWaterHalfALitreAtATimeAndEatsTheFoodABarAtATimeAnywhereAndThePackGetsLighter()
    {
        var (expedition, packs, world, _) = Climb();
        world.At = 50;
        expedition.Advance([Use(Provision.Water), Use(Provision.Food)]);
        var after = packs.Pack("anna");
        for (var drink = 0; drink < 5; drink += 1)
        {
            expedition.Advance([Use(Provision.Water), Use(Provision.Food)]);
        }

        Assert.Equal(1.5, after.Items[PackItem.Water]);
        Assert.Equal(1, after.Items[PackItem.Food]);
        Expect.Close(0.2 + 1.5 + 0.1, after.Weight, 9);
        Assert.Equal(0, packs.Pack("anna").Items[PackItem.Water]);
        Assert.Equal(0, packs.Pack("anna").Items[PackItem.Food]);
        Assert.Equal(2, world.Drunk);
        Assert.Equal(500, world.Eaten);
    }

    [Fact]
    public void CountsTheBottlesOfOxygenAsTheOxygenSystemDoesAndWeighsThem()
    {
        var (expedition, packs, world, oxygen) = Climb();
        expedition.Advance([Pack(PackItem.Oxygen, PackMove.Take), Pack(PackItem.Oxygen, PackMove.Take)]);
        var taken = oxygen.Climber("anna");
        expedition.Advance([Pack(PackItem.Oxygen, PackMove.Leave)]);

        Assert.Equal(2, taken.Bottles);
        Assert.Equal(300, taken.Pressure);
        Assert.Equal(1, packs.Pack("anna").Items[PackItem.Oxygen]);
        Expect.Close(8 + 2.4 + 4, world.Load, 9);
        Assert.Equal(1, oxygen.Climber("anna").Bottles);
        Assert.Equal(300, oxygen.Climber("anna").Pressure);
    }

    [Fact]
    public void ResumesWithThePacksAndTheCampsStoresAsTheyWere()
    {
        var (expedition, packs, world, _) = Climb();
        world.At = 105;
        expedition.Advance([Pack(PackItem.Food, PackMove.Leave), Use(Provision.Water)]);
        var saved = ThroughJson(expedition);
        var clock = new MountainClock(60);
        var oxygen = new OxygenSystem(Oxygen, clock);
        var again = new PackWorld { At = 105 };
        var resumed = new Packs(Numbers, again, again, oxygen);
        Expedition.Resume(saved, [clock, resumed, oxygen]).Advance();

        Expect.SameJson(packs.Pack("anna"), resumed.Pack("anna"));
        Assert.Equal(world.Load, again.Load);
    }

    [Fact]
    public void HandsTheHarnessTheKitsARescueTakesAndWeighsThem()
    {
        var (expedition, _, world, _) = Climb(WithKits);
        expedition.Advance();

        Assert.True(world.Gear.FirstAid);
        Assert.True(world.Gear.RescueKit);
        Expect.Close(8 + 2.4 + 0.4 + 1.2, world.Load, 9);
    }

    [Fact]
    public void TakesAKitARescueHasUsedUpOutOfThePackOnceAndKeepsCountThroughASave()
    {
        var (expedition, packs, world, _) = Climb(WithKits);
        expedition.Advance();
        world.Used = new KitsUsed(1, 0);
        expedition.Advance();
        expedition.Advance();
        var saved = ThroughJson(expedition);
        var clock = new MountainClock(60);
        var oxygen = new OxygenSystem(Oxygen, clock);
        var again = new PackWorld { Used = new KitsUsed(1, 0) };
        var resumed = new Packs(Numbers, again, again, oxygen);
        Expedition.Resume(saved, [clock, resumed, oxygen]).Advance();

        Assert.Equal(0, packs.Pack("anna").Items[PackItem.FirstAid]);
        Assert.Equal(1, packs.Pack("anna").Items[PackItem.RescueKit]);
        Assert.False(world.Gear.FirstAid);
        Assert.True(world.Gear.RescueKit);
        Expect.Close(8 + 2.4 + 1.2, world.Load, 9);
        Assert.Equal(0, resumed.Pack("anna").Items[PackItem.FirstAid]);
        Assert.Equal(1, resumed.Pack("anna").Items[PackItem.RescueKit]);
        Assert.False(again.Gear.FirstAid);
        Assert.True(again.Gear.RescueKit);
    }

    [Fact]
    public void GivesAPackSavedBeforeTheKitsNoneOfThem()
    {
        var (expedition, _, _, _) = Climb();
        var saved = ThroughJson(expedition);
        var kept = JsonNode.Parse(saved.Rules[Packs.RuleName].GetRawText())!;
        var anna = kept["climbers"]![0]!["items"]!.AsObject();
        anna.Remove("first-aid");
        anna.Remove("rescue-kit");
        var before = saved with { Rules = new Dictionary<string, JsonElement>(saved.Rules) { [Packs.RuleName] = JsonState.Parse(kept.ToJsonString()) } };
        var clock = new MountainClock(60);
        var oxygen = new OxygenSystem(Oxygen, clock);
        var world = new PackWorld();
        var resumed = new Packs(Numbers, world, world, oxygen);
        Expedition.Resume(before, [clock, resumed, oxygen]).Advance();

        Assert.DoesNotContain("first-aid", anna.Select(field => field.Key));
        var items = resumed.Pack("anna").Items;
        Assert.Equal(0, items[PackItem.FirstAid]);
        Assert.Equal(0, items[PackItem.RescueKit]);
        Assert.Equal(2, items[PackItem.Water]);
        Expect.Close(8 + 2.4, world.Load, 9);
    }

    [Fact]
    public void FillsMissingCampStockInAnOlderSaveWithoutChangingTheRest()
    {
        var (expedition, _, _, _) = Climb(WithKits);
        var saved = ThroughJson(expedition);
        var kept = JsonNode.Parse(saved.Rules[Packs.RuleName].GetRawText())!;
        var stock = kept["camps"]![1]!["stock"]!.AsObject();
        Assert.True(stock.Remove("first-aid"));
        Assert.True(stock.Remove("rescue-kit"));
        stock["food"] = 3;
        var before = saved with { Rules = new Dictionary<string, JsonElement>(saved.Rules) { [Packs.RuleName] = JsonState.Parse(kept.ToJsonString()) } };
        var clock = new MountainClock(60);
        var oxygen = new OxygenSystem(Oxygen, clock);
        var world = new PackWorld { At = 105 };
        var resumed = new Packs(Numbers, world, world, oxygen);
        var climb = Expedition.Resume(before, [clock, resumed, oxygen]);

        var camp = resumed.Pack("anna").Stock!;
        Assert.Equal(0d, camp[PackItem.FirstAid]);
        Assert.Equal(0d, camp[PackItem.RescueKit]);
        Assert.Equal(3d, camp[PackItem.Food]);
        Assert.Null(camp[PackItem.Water]);

        climb.Advance([Pack(PackItem.FirstAid, PackMove.Leave), Pack(PackItem.Food, PackMove.Take)]);
        camp = resumed.Pack("anna").Stock!;
        Assert.Equal(1d, camp[PackItem.FirstAid]);
        Assert.Equal(2d, camp[PackItem.Food]);
        Assert.Equal(0d, resumed.Pack("anna").Items[PackItem.FirstAid]);
    }

    [Fact]
    public void RefusesAPackOfMoreThanAClimberCarries()
    {
        Expect.Throws<ArgumentException>(
            () => Packs.StartState(new PackStart([new PackOf("anna", 8, With(Packed, PackItem.Water, 4))], []), Numbers),
            "can't pack 4 of water");
    }

    /// <summary>Not one of today's tests: the steps of Recorded/packs.json, which today's rule
    /// played with the real oxygen, give the same saves, loads and pack, to the last digit.</summary>
    [Fact]
    public void WritesItsSavesAsTodaysGameDoesAndPutsTheSameLoadOnTheShoulders()
    {
        var today = Today.Recorded("packs.json");
        var (expedition, packs, world, _) = Climb(WithKits);
        var saves = new List<JsonElement>();
        var loads = new List<double>();
        void Keep()
        {
            saves.Add(expedition.Save().Rules[Packs.RuleName]);
            loads.Add(world.Load);
        }

        expedition.Advance();
        Keep();
        world.At = 105;
        expedition.Advance(
        [
            Pack(PackItem.Food, PackMove.Leave),
            Pack(PackItem.Water, PackMove.Take),
            Use(Provision.Water),
            Use(Provision.Food),
            Pack(PackItem.FirstAid, PackMove.Leave),
        ]);
        Keep();
        world.Used = new KitsUsed(1, 0);
        expedition.Advance([Use(Provision.Water), Use(Provision.Water)]);
        Keep();
        world.At = 2;
        expedition.Advance(
        [
            Pack(PackItem.IceTool, PackMove.Take),
            Pack(PackItem.Oxygen, PackMove.Take),
            Pack(PackItem.Oxygen, PackMove.Take),
            Pack(PackItem.Jumar, PackMove.Leave),
            Pack(PackItem.Water, PackMove.Take),
        ]);
        Keep();
        packs.Pour("anna", -0.3);
        expedition.Advance([Use(Provision.Water), Pack(PackItem.Oxygen, PackMove.Leave), Pack(PackItem.Food, PackMove.Take), Pack(PackItem.Food, PackMove.Take)]);
        Keep();

        Today.Same(today.GetProperty("start"), expedition.Scenario.Start[Packs.RuleName]);
        var recorded = Today.Saves(today);
        Assert.Equal(recorded.Count, saves.Count);
        for (var step = 0; step < saves.Count; step += 1)
        {
            Today.Same(recorded[step], saves[step], $"saves[{step}]");
        }
        Assert.Equal([.. today.GetProperty("loads").EnumerateArray().Select(load => load.GetDouble())], loads);
        Expect.SameJson(JsonState.To<PackView>(today.GetProperty("view")), packs.Pack("anna"));
    }

    [Fact]
    public void HasItsBottlesFilledByTheTentsStoveAsFarAsTheyHoldAndPouredFromForAMeal()
    {
        var (expedition, packs, _, _) = Climb();

        Assert.Equal(2, packs.Water("anna"));
        Assert.Equal(1, packs.Room("anna"));

        packs.Pour("anna", 2.5);
        Assert.Equal(3, packs.Water("anna"));
        Assert.Equal(0, packs.Room("anna"));

        packs.Pour("anna", -0.4);
        expedition.Advance();
        Expect.Close(2.6, packs.Pack("anna").Items[PackItem.Water], 9);

        packs.Pour("anna", -5);
        Assert.Equal(0, packs.Water("anna"));
    }
}

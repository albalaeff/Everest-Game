using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What <c>pack.story.test.ts</c>'s stories share: a climb of the Icefall with the player's
/// pack, and their body as its save keeps it.</summary>
internal static class Packed
{
    public const string Player = "player";

    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>A climb of the Icefall with the player's <paramref name="pack"/>, or the route's, a step
    /// in.</summary>
    public static (Expedition Expedition, ExpeditionRules Rules) Climb(IReadOnlyDictionary<PackItem, double>? pack = null)
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(7, null, null, false, pack);
        var expedition = Expedition.Start(scenario, rules.All);
        expedition.Advance();
        return (expedition, rules);
    }

    /// <summary>The player's body as its save keeps it: what they carry, and the water they're short
    /// of.</summary>
    public static (double Load, double Water) Body(ExpeditionRules rules)
    {
        var mine = rules.Body.Save().GetProperty("climbers").EnumerateArray()
            .FirstOrDefault(climber => climber.GetProperty("id").GetString() == Player);
        if (mine.ValueKind == System.Text.Json.JsonValueKind.Undefined)
        {
            throw new ArgumentException("The player has no body");
        }
        return (mine.GetProperty("load").GetDouble(), mine.GetProperty("water").GetDouble());
    }

    public static GameAction Take(PackItem item) => new PackChange(Player, item, PackMove.Take);
}

/// <summary>
/// The pack on the Icefall, as <c>pack.story.test.ts</c> says: the pack a climber chooses at Base Camp
/// is what they have on the route: its weight on their shoulders, its jumar and its tools on their
/// harness, its bottles their oxygen.
/// </summary>
public class ThePackOnTheIcefallTests
{
    private const string Player = Packed.Player;

    [Fact]
    public void SetsThePlayerOffWithTheRoutesPackTheJumarWaterFoodAndAFirstAidKitTheIceAxeAloneNoOxygen10KgInAll()
    {
        var (_, rules) = Packed.Climb();

        var pack = rules.Packs.Pack(Player);
        Expect.SameJson<IReadOnlyDictionary<PackItem, double>>(
            new Dictionary<PackItem, double>
            {
                [PackItem.Jumar] = 1,
                [PackItem.IceTool] = 0,
                [PackItem.Water] = 2,
                [PackItem.Food] = 2,
                [PackItem.Oxygen] = 0,
                [PackItem.FirstAid] = 1,
                [PackItem.RescueKit] = 0,
            },
            pack.Items);
        Assert.Equal("base-camp", pack.Camp);
        Expect.Close(10, Packed.Body(rules).Load, 6);
        Assert.Equal(new Gear(true, 1, true, false), rules.Physics.Climber(Player).Gear);
        var oxygen = rules.Oxygen.Climber(Player);
        Assert.Equal(0, oxygen.Bottles);
        Assert.Equal(0, oxygen.Pressure);
    }

    [Fact]
    public void PutsThePackTheyChoseOnThemASecondToolIsASecondPickABottleIs4KgAndNoJumarClimbsNoRope()
    {
        var (_, rules) = Packed.Climb(new Dictionary<PackItem, double>
        {
            [PackItem.Jumar] = 0,
            [PackItem.IceTool] = 1,
            [PackItem.Water] = 1,
            [PackItem.Food] = 0,
            [PackItem.Oxygen] = 1,
            [PackItem.FirstAid] = 0,
            [PackItem.RescueKit] = 0,
        });

        var gear = rules.Physics.Climber(Player).Gear;
        Assert.False(gear.Jumar);
        Assert.Equal(2, gear.Tools);
        var oxygen = rules.Oxygen.Climber(Player);
        Assert.Equal(1, oxygen.Bottles);
        Assert.Equal(300, oxygen.Pressure);
        Assert.True(Packed.Body(rules).Load > 12);
    }

    [Fact]
    public void RepacksAtBaseCampFromStoresThatDontRunOutAndAHeavierPackShortensTheStride()
    {
        var (expedition, rules) = Packed.Climb();
        var (lightExpedition, lightRules) = Packed.Climb();
        lightExpedition.Advance();
        lightExpedition.Advance();

        var original = rules.Physics.Climber(Player);
        expedition.Advance([Packed.Take(PackItem.IceTool), Packed.Take(PackItem.Oxygen), Packed.Take(PackItem.Oxygen), Packed.Take(PackItem.Water)]);
        expedition.Advance();

        Assert.Equal(1, original.Gear.Tools);
        var items = rules.Packs.Pack(Player).Items;
        Assert.Equal(1, items[PackItem.IceTool]);
        Assert.Equal(2, items[PackItem.Oxygen]);
        Assert.Equal(3, items[PackItem.Water]);
        Assert.Equal(2, rules.Physics.Climber(Player).Gear.Tools);
        Expect.Close(10 + 0.55 + 2 * 3.695 + 1, Packed.Body(rules).Load, 6);

        // Compare the stride received by slope physics after the same number of simulation steps.
        static double Stride(ExpeditionRules climb) => climb.Physics.Save().GetProperty("climbers")
            .EnumerateArray().Single(climber => climber.GetProperty("id").GetString() == Player)
            .GetProperty("stride").GetDouble();

        var lightStride = Stride(lightRules);
        var heavyStride = Stride(rules);
        Assert.True(heavyStride > 0 && heavyStride < lightStride,
            $"Expected a positive but shorter stride with the heavier pack: {lightStride} -> {heavyStride}.");
    }

    [Fact]
    public void SlakesAThirstWithADrinkFromThePack()
    {
        var mountain = new Mountain(Packed.Knowledge);
        var rules = mountain.Rules();
        // The water bottles unchecked: a litre short from the start.
        var scenario = mountain.Scenario(7, null, new Kit(Crampons: true, Lamp: true, Water: false));
        var expedition = Expedition.Start(scenario, rules.All);
        expedition.Advance();
        var @short = Packed.Body(rules).Water;
        expedition.Advance([new UseItem(Player, Provision.Water)]);
        expedition.Advance();

        Expect.Close(1, @short, 2);
        Expect.Close(0.5, Packed.Body(rules).Water, 2);
        Assert.Equal(1.5, rules.Packs.Pack(Player).Items[PackItem.Water]);
    }
}

using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What <c>tent.story.test.ts</c>'s stories share: a climb of the Icefall alone, the player and
/// Pemba, the player's moves at the tent, and the bodies as their save keeps them.</summary>
internal static class Camping
{
    public const string Player = "player";
    public const string Sherpa = "pemba";

    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>A climb of the Icefall alone, the player and Pemba, a step in.</summary>
    public static (Expedition Expedition, ExpeditionRules Rules) Climb()
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(7, null, null, false, null, true);
        var expedition = Expedition.Start(scenario, rules.All);
        expedition.Advance();
        return (expedition, rules);
    }

    public static GameAction Walk(Direction direction) => new Walk(Player, direction);

    public static GameAction Tent(Going go) => new TentDoorway(Player, go);

    public static GameAction Chore(Chore what) => new TentChore(Player, what);

    /// <summary>Plays the mountain's <paramref name="mountain"/> minutes, and a step over.</summary>
    public static void Minutes(Expedition expedition, ExpeditionRules rules, double mountain)
    {
        var steps = Math.Ceiling(mountain * 60 / rules.Clock.SecondsAStep) + 1;
        for (var step = 0; step < steps; step += 1)
        {
            expedition.Advance();
        }
    }

    /// <summary>A body as its save keeps it.</summary>
    public static (double Awake, double Food, double Water) Body(ExpeditionRules rules, string climber)
    {
        var found = rules.Body.Save().GetProperty("climbers").EnumerateArray()
            .FirstOrDefault(body => body.GetProperty("id").GetString() == climber);
        if (found.ValueKind == System.Text.Json.JsonValueKind.Undefined)
        {
            throw new ArgumentException($"{climber} has no body");
        }
        return (found.GetProperty("awake").GetDouble(), found.GetProperty("food").GetDouble(), found.GetProperty("water").GetDouble());
    }

    /// <summary>Walks the player back from where they set off to the nearest tent's door, and in.</summary>
    public static void IntoTheTent(Expedition expedition, ExpeditionRules rules)
    {
        expedition.Advance([Walk(Direction.Left)]);
        for (var step = 0; rules.Tents.Door(Player) is null; step += 1)
        {
            if (step > 10 * SimulationClock.StepsPerSecond)
            {
                throw new ArgumentException("No tent's door within ten seconds' walk of the start");
            }
            expedition.Advance();
        }
        expedition.Advance([Walk(Direction.Stop), Tent(Going.In)]);
    }
}

/// <summary>
/// A night in a tent at Base Camp, as a player lives it (#258), as <c>tent.story.test.ts</c> says: in at
/// the door, snow melted into the bottles, a meal cooked and eaten, the night slept through to the alarm,
/// and out again.
/// </summary>
public class ATentOnTheIcefallTests
{
    private const string Player = Camping.Player;
    private const string Sherpa = Camping.Sherpa;

    [Fact]
    public void TakesThePlayerInAtBaseCampsNearestDoorWhereNoKeyMovesThemAndLetsThemOutToWalkOn()
    {
        var (expedition, rules) = Camping.Climb();

        Camping.IntoTheTent(expedition, rules);
        var inside = rules.Physics.Climber(Player);
        expedition.Advance([new Walk(Player, Direction.Right)]);
        Camping.Minutes(expedition, rules, 1);

        var tent = rules.Tents.Tent(Player);
        Assert.NotNull(tent);
        Assert.Equal("base-camp", tent.Camp);
        Assert.Equal(1, tent.Tent);
        Assert.True(tent.Guitar);
        Assert.True(inside.Sheltered);
        Assert.Equal(inside.X, rules.Physics.Climber(Player).X);

        expedition.Advance([Camping.Tent(Going.Out)]);
        expedition.Advance([new Walk(Player, Direction.Right)]);
        Camping.Minutes(expedition, rules, 1);

        Assert.Null(rules.Tents.Tent(Player));
        Assert.True(rules.Physics.Climber(Player).X > inside.X + 1);
    }

    [Fact]
    public void MeltsALitreIntoTheBottlesInTwelveMinutesThenCooksAMealThatFillsTheBody()
    {
        var (expedition, rules) = Camping.Climb();
        Camping.IntoTheTent(expedition, rules);
        Camping.Minutes(expedition, rules, 12 * 60);
        var hungry = Camping.Body(rules, Player).Food;

        expedition.Advance([Camping.Chore(Chore.Melt)]);
        Camping.Minutes(expedition, rules, 6);
        Assert.Equal(Chore.Melt, rules.Tents.Tent(Player)?.Chore);
        Camping.Minutes(expedition, rules, 6);

        Assert.Null(rules.Tents.Tent(Player)?.Chore);
        Assert.Equal(3, rules.Packs.Pack(Player).Items[PackItem.Water]);

        expedition.Advance([Camping.Chore(Chore.Cook)]);
        Camping.Minutes(expedition, rules, 15);

        Expect.Close(3 - 0.414, rules.Packs.Pack(Player).Items[PackItem.Water], 9);
        Assert.True(hungry > 600);
        Assert.True(Camping.Body(rules, Player).Food < hungry - 500);
    }

    [Fact]
    public void SleepsTheNightThroughToTheAlarmAtOnceAloneAndWakesRestedPembaToo()
    {
        var (expedition, rules) = Camping.Climb();
        Camping.IntoTheTent(expedition, rules);
        // Up since two, it's nine in the evening: five hours to the alarm.
        Camping.Minutes(expedition, rules, 18 * 60);
        var before = (Player: Camping.Body(rules, Player).Awake, Pemba: Camping.Body(rules, Sherpa).Awake);
        Assert.Contains(Symptom.Sleepy, rules.Body.Climber(Player).Symptoms);

        expedition.Advance([Camping.Chore(Chore.Sleep)]);
        expedition.Advance();

        Assert.Equal("02:00", MountainClock.Text(rules.Clock.TimeOfDay));
        var tent = rules.Tents.Tent(Player);
        Assert.NotNull(tent);
        Assert.Null(tent.Chore);
        Assert.NotNull(tent.Slept);
        Assert.True(before.Player > 18);
        Expect.Close(before.Player - 5 * 3, Camping.Body(rules, Player).Awake, 1);
        Assert.True(Camping.Body(rules, Sherpa).Awake < before.Pemba);
        Assert.DoesNotContain(Symptom.Sleepy, rules.Body.Climber(Player).Symptoms);
    }

    [Fact]
    public void HasNoWaterForTheTakingAtCamp1AndMeltsItOnWhatGasWasCarriedUp()
    {
        var (expedition, rules) = Camping.Climb();
        var mountain = new Mountain(Camping.Knowledge);
        var camp = mountain.Route.Tents.Camps.Count > 1 ? mountain.Route.Tents.Camps[1] : null;
        var door = camp is null || camp.Doors.Count == 0 ? (double?)null : camp.Doors[0];
        rules.Physics.Stand(Player, door ?? 0, false);
        expedition.Advance([new UseItem(Player, Provision.Water)]);
        expedition.Advance([new PackChange(Player, PackItem.Water, PackMove.Take)]);

        var pack = rules.Packs.Pack(Player);
        Assert.Equal("camp-1", pack.Camp);
        Assert.NotNull(pack.Stock);
        Assert.Equal(0, pack.Stock[PackItem.Water]);
        Assert.Equal(1.5, pack.Items[PackItem.Water]);

        expedition.Advance([Camping.Tent(Going.In), Camping.Chore(Chore.Melt)]);
        Camping.Minutes(expedition, rules, 12);

        Assert.Equal(2.5, rules.Packs.Pack(Player).Items[PackItem.Water]);
        var tent = rules.Tents.Tent(Player);
        Assert.NotNull(tent);
        Expect.Close(454 - 38, tent.Gas ?? double.NaN, 6);
        Assert.Equal("camp-1", tent.Camp);
        Assert.Equal(6, tent.Meals);
        Assert.False(tent.Guitar);
    }
}

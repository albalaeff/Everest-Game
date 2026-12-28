using Everest.Content;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

public sealed class ClimbChoicesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"everest-choices-{Guid.NewGuid():N}");

    private static ClimbChoices Choices() => new(
        new ClimberAnswers(52, "female", 168, 61, "hard-hour", "alpine", ["hape-hace"], []),
        new Dictionary<PackItem, double>
        {
            [PackItem.Jumar] = 1,
            [PackItem.IceTool] = 1,
            [PackItem.Water] = 2,
            [PackItem.Food] = 3,
            [PackItem.Oxygen] = 0,
            [PackItem.FirstAid] = 1,
            [PackItem.RescueKit] = 0,
        },
        new Everest.Physics.Kit(Crampons: true, Lamp: true, Water: false));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void AClimbThroughCanReplayTheSameScenarioWithoutChangingNormalPlay()
    {
        var mountain = new Mountain(TestIcefall.Knowledge);
        var first = Options.Parse(["--climb-through", "--seed=4294967295"]);
        var retry = Options.Parse(["--seed=4294967295", "--climb-through", "--quality=medium"]);
        Assert.Equal(uint.MaxValue, first.Seed);
        Assert.Equal(JsonState.Text(ClimbChoices.StandIn(mountain, first.Seed!.Value)),
            JsonState.Text(ClimbChoices.StandIn(mountain, retry.Seed!.Value)));
        Assert.Equal(0u, Options.Parse(["--climb-through", "--seed=0"]).Seed);
        Assert.Null(Options.Parse(["--climb-through"]).Seed);
        Assert.Null(Options.Parse([]).Seed);
        Assert.Throws<ArgumentException>(() => Options.Parse(["--seed=451"]));
        Assert.Throws<ArgumentException>(() => Options.Parse(["--allow-skip"]));
        Assert.Throws<FormatException>(() => Options.Parse(["--climb-through", "--seed=1.5"]));
        Assert.Throws<OverflowException>(() => Options.Parse(["--climb-through", "--seed=4294967296"]));
    }

    [Fact]
    public void TheChoicesKeptAreTheChoicesReadBack()
    {
        var choices = Choices();
        choices.Store(_folder);
        var read = ClimbChoices.Load(_folder);
        Assert.NotNull(read);
        Assert.Equal(choices.Answers.Age, read.Answers.Age);
        Assert.Equal(choices.Answers.Sex, read.Answers.Sex);
        Assert.Equal(choices.Answers.Experience, read.Answers.Experience);
        Assert.Equal(choices.Answers.Illness, read.Answers.Illness);
        Assert.Empty(read.Answers.Conditions);
        Assert.Equal(choices.Pack.OrderBy(item => item.Key), read.Pack.OrderBy(item => item.Key));
        Assert.Equal(choices.Kit, read.Kit);
    }

    [Fact]
    public void StartOverKeepsTheSavedPackWhenNewItemsWereAdded()
    {
        var mountain = new Mountain(TestIcefall.Knowledge);
        var choices = Choices();
        var older = new Dictionary<PackItem, double>(choices.Pack);
        older.Remove(PackItem.Oxygen);
        older.Remove(PackItem.RescueKit);
        (choices with { Pack = older }).Store(_folder);

        var kept = ClimbChoices.Load(_folder);
        Assert.NotNull(kept);
        var expected = mountain.Scenario(7, choices.Answers, choices.Kit, training: true, choices.Pack, alone: true);
        Assert.Equal(JsonState.Text(expected), JsonState.Text(kept.Make(mountain, 7)));
    }

    [Fact]
    public void StartOverUsesTheStandInWhenSavedAnswersNoLongerMatchTheQuestionnaire()
    {
        const int seed = 7;
        var mountain = new Mountain(TestIcefall.Knowledge);
        var choices = Choices();
        (choices with { Answers = choices.Answers with { Experience = "withdrawn-experience" } }).Store(_folder);
        var path = Path.Combine(_folder, ClimbChoices.FileName);
        var saved = File.ReadAllText(path);

        var stored = ClimbChoices.Load(_folder);
        var restarted = stored?.Make(mountain, seed) ?? ClimbChoices.StandIn(mountain, seed);

        Assert.Equal(JsonState.Text(ClimbChoices.StandIn(mountain, seed)), JsonState.Text(restarted));
        Assert.Equal(saved, File.ReadAllText(path));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void StartOverKeepsTheClimberAndBoundsOutdatedPackAmounts(int direction)
    {
        const int seed = 7;
        var mountain = new Mountain(TestIcefall.Knowledge);
        var choices = Choices();
        var most = mountain.Route.PackNumbers.Most[PackItem.Water];
        var older = new Dictionary<PackItem, double>(choices.Pack)
        {
            [PackItem.Water] = direction < 0 ? -1 : most + 1,
        };
        (choices with { Pack = older }).Store(_folder);
        var path = Path.Combine(_folder, ClimbChoices.FileName);
        var saved = File.ReadAllText(path);
        var kept = ClimbChoices.Load(_folder);
        Assert.NotNull(kept);
        var bounded = new Dictionary<PackItem, double>(choices.Pack)
        {
            [PackItem.Water] = direction < 0 ? 0 : most,
        };
        var expected = mountain.Scenario(seed, choices.Answers, choices.Kit, training: true, bounded, alone: true);

        Assert.Equal(JsonState.Text(expected), JsonState.Text(kept.Make(mountain, seed)));
        Assert.Equal(saved, File.ReadAllText(path));
    }

    [Fact]
    public void NoFolderNoFileOrABrokenFileIsNoChoices()
    {
        Assert.Null(ClimbChoices.Load(null));
        Assert.Null(ClimbChoices.Load(_folder));
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, ClimbChoices.FileName), "{ not json");
        Assert.Null(ClimbChoices.Load(_folder));
        Choices().Store(null);
    }

    [Fact]
    public void TheClimbTheyMakeIsAloneWithPembaWithTheirClimberPackAndKit()
    {
        var mountain = new Mountain(TestIcefall.Knowledge);
        var choices = Choices();
        var scenario = choices.Make(mountain, 7);
        var standIn = ClimbChoices.StandIn(mountain, 7);
        Assert.Equal(7, scenario.Seed);
        Assert.Equal(standIn.Npcs, scenario.Npcs);
        Assert.NotEqual(JsonState.Text(standIn), JsonState.Text(scenario));
        // The same choices and seed make the same climb, as a climb started over after the game was
        // opened again does.
        Assert.Equal(JsonState.Text(scenario), JsonState.Text(ClimbChoices.Load(StoreAndRead(choices))!.Make(mountain, 7)));
        // Both start an expedition on the mountain's rules.
        var rules = mountain.Rules();
        Assert.NotNull(Expedition.Start(scenario, rules.All));
    }

    private string StoreAndRead(ClimbChoices choices)
    {
        choices.Store(_folder);
        return _folder;
    }
}

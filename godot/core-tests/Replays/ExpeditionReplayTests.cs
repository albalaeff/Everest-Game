using Everest.Content;
using Everest.Simulation;
using Xunit;

namespace Everest.Replays.Tests;

/// <summary>The same seed, the same expedition (#399): every climb today's game recorded plays out on
/// the mountain's C# rules to the same state, step for step, from its scenario and from its
/// checkpoint.</summary>
public class ExpeditionReplayTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>The recorded climbs: every replay but the clock's own, which runs the clock alone.</summary>
    private static IReadOnlyList<string> ClimbNames => [.. Replay.Names.Where(name => name != "clock")];

    public static TheoryData<string> Climbs => [.. ClimbNames];

    private static IReadOnlyList<IRule> Rules() => new Mountain(Knowledge).Rules().All;

    [Fact]
    public void RecordsEveryClimbOnTheMountainsRules()
    {
        Assert.Equal(["base-camp-day", "icefall-down", "icefall-up", "icefall-up-storm-night"], ClimbNames);
        foreach (var name in ClimbNames)
        {
            Assert.Equal(Rules().Select(rule => rule.Name), Replay.Read(name).RuleNames);
        }
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void PlaysEachClimbAsTodaysGameDidStepForStep(string name)
    {
        Assert.Null(Replay.Read(name).Divergence(Rules()));
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void GoesOnFromEachClimbsCheckpointAsTodaysGameDid(string name)
    {
        Assert.Null(Replay.Read(name).Divergence(Rules(), fromCheckpoint: true));
    }
}

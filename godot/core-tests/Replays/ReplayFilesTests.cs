using System.Text.Json;
using Everest.Simulation;
using Xunit;

namespace Everest.Replays.Tests;

/// <summary>The replays today's game recorded (#399) read here as it wrote them: their scenarios,
/// what their players did, and their states, which digest here as they did there.</summary>
public class ReplayFilesTests
{
    public static TheoryData<string> Names => [.. Replay.Names];

    [Fact]
    public void HasTheReplaysTodaysGameRecorded()
    {
        Assert.Equal(["base-camp-day", "clock", "icefall-down", "icefall-up", "icefall-up-storm-night"], Replay.Names);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void HasADigestForEveryStepAndEachRulesEveryFiftySteps(string name)
    {
        var replay = Replay.Read(name);

        Assert.Equal(replay.Steps * 8, replay.Digests.Length);
        Assert.Equal(replay.RuleNames, replay.RuleDigests.Keys);
        Assert.All(replay.RuleDigests.Values, digests => Assert.Equal(replay.Steps / Replay.RulesEvery * 8, digests.Length));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void DigestsItsCheckpointHereAsTodaysGameDidItsState(string name)
    {
        var replay = Replay.Read(name);
        var checkpoint = replay.Checkpoint;

        Assert.Equal(replay.DigestAfter(checkpoint.Step), Replay.StateDigest(checkpoint.Random, checkpoint.Rules));
        if (checkpoint.Step % Replay.RulesEvery == 0)
        {
            Assert.All(replay.RuleNames, rule => Assert.Equal(replay.RuleDigestAfter(rule, checkpoint.Step), ReplayDigest.Of(checkpoint.Rules[rule])));
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void ReadsItsScenarioAndWhatItsPlayersDidAsTheyWereWritten(string name)
    {
        var file = JsonState.Parse(File.ReadAllText(Path.Combine(Replay.Folder, $"{name}.json")));
        var replay = Replay.Read(name);

        Assert.True(JsonElement.DeepEquals(file.GetProperty("scenario"), JsonState.From(replay.Scenario)));
        Assert.True(JsonElement.DeepEquals(file.GetProperty("actions"), JsonState.From(replay.Actions)));
        Assert.All(replay.Actions, logged => Assert.InRange(logged.Step, 0, replay.Steps - 1));
    }
}

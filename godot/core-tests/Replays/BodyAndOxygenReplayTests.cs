using Everest.Content;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Replays.Tests;

/// <summary>The body and the oxygen (#410) in the whole climbs today's game recorded: the states it
/// saved of them load here and save again as they were, and the oxygen plays alone as it did in a
/// climb where it hears from nothing but the clock.</summary>
public class BodyAndOxygenReplayTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    private static readonly BodyFacts Facts = new(Knowledge);

    /// <summary>The climbs that ran the body and the oxygen: every replay but the clock's.</summary>
    private static readonly IReadOnlyList<string> ClimbNames =
        [.. Replay.Names.Where(name => Replay.Read(name).RuleNames.Contains(Body.RuleName))];

    public static TheoryData<string> Climbs => [.. ClimbNames];

    [Fact]
    public void HasClimbsThatRanTheBodyAndTheOxygen()
    {
        Assert.Equal(["base-camp-day", "icefall-down", "icefall-up", "icefall-up-storm-night"], ClimbNames);
        Assert.All(ClimbNames, name => Assert.Contains(OxygenSystem.RuleName, Replay.Read(name).RuleNames));
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void LoadsTheBodyOfACheckpointAndSavesItAsTodaysGameDid(string name)
    {
        var state = Replay.Read(name).Checkpoint.Rules[Body.RuleName];
        var body = new Body(Facts.Numbers, Clock(), new Still(), cold: new TestCold().In());

        body.Load(state);

        Assert.Equal(ReplayDigest.Of(state), ReplayDigest.Of(body.Save()));
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void LoadsTheOxygenOfACheckpointAndSavesItAsTodaysGameDid(string name)
    {
        var state = Replay.Read(name).Checkpoint.Rules[OxygenSystem.RuleName];
        var oxygen = new OxygenSystem(Facts.OxygenNumbers(), Clock());

        oxygen.Load(state);

        Assert.Equal(ReplayDigest.Of(state), ReplayDigest.Of(oxygen.Save()));
    }

    /// <summary>The Icefall's climbs: the day at Base Camp takes a bottle from the camp's store and
    /// sleeps a night away, which the packs and the tents tell the oxygen and the clock.</summary>
    [Theory]
    [InlineData("icefall-up")]
    [InlineData("icefall-up-storm-night")]
    [InlineData("icefall-down")]
    public void PlaysTheOxygenAloneAsItWentInAWholeClimbOfTheIcefall(string name)
    {
        var clock = Clock();

        Assert.Null(Replay.Read(name).RuleDivergence([clock, new OxygenSystem(Facts.OxygenNumbers(), clock)]));
    }

    private static MountainClock Clock() => new(Knowledge.Number("time.compression"));

    /// <summary>Legs a body loaded and saved asks nothing of.</summary>
    private sealed class Still : ILegs
    {
        public Whereabouts Climber(string id) => throw new InvalidOperationException("A body loaded and saved asks nothing of its legs");

        public void Stride(string id, double share) => throw new InvalidOperationException("A body loaded and saved asks nothing of its legs");

        public void Sureness(string id, double share) => throw new InvalidOperationException("A body loaded and saved asks nothing of its legs");
    }
}

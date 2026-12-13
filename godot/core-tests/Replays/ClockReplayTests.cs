using Everest.Content;
using Everest.Simulation;
using Xunit;

namespace Everest.Replays.Tests;

/// <summary>The replays' own check: the mountain's clock alone plays as today's did, step for step,
/// from its scenario and from its checkpoint.</summary>
public class ClockReplayTests
{
    private static readonly Replay Clock = Replay.Read("clock");

    private static IReadOnlyList<IRule> Rules() =>
        [new MountainClock(new KnowledgeBase(KnowledgeFiles.All).Number("time.compression"))];

    [Fact]
    public void PlaysTheClockAsTodaysGameDidStepForStep()
    {
        Assert.Null(Clock.Divergence(Rules()));
    }

    [Fact]
    public void GoesOnFromItsCheckpointAsTodaysGameDid()
    {
        Assert.Null(Clock.Divergence(Rules(), fromCheckpoint: true));
    }

    [Fact]
    public void SaysWhatWentItsOwnWayWhenARuleDoesNotPlayAsRecorded()
    {
        var divergence = Clock.Divergence([new Hurried(new MountainClock(72))]);

        Assert.Equal("The state after 1 steps isn't the one recorded: after 50 steps, mountain-clock differ", divergence);
    }

    /// <summary>A rule of no state but its name.</summary>
    private sealed class Named(string name) : IRule
    {
        public string Name => name;

        public void Load(System.Text.Json.JsonElement state)
        {
        }

        public System.Text.Json.JsonElement Save() => JsonState.Parse("{}");

        public void Advance(Moment moment)
        {
        }
    }

    /// <summary>A clock that counts two steps for each one played.</summary>
    private sealed class Hurried(MountainClock clock) : IRule
    {
        public string Name => clock.Name;

        public void Load(System.Text.Json.JsonElement state) => clock.Load(state);

        public System.Text.Json.JsonElement Save() => clock.Save();

        public void Advance(Moment moment)
        {
            clock.Advance();
            clock.Advance();
        }
    }

    [Fact]
    public void PlaysTheClockAloneAsItWentInAWholeClimbOfTheIcefall()
    {
        var climb = Replay.Read("icefall-up");

        Assert.Null(climb.RuleDivergence(Rules()));
        Assert.Equal("After 50 steps, mountain-clock differ", climb.RuleDivergence([new Hurried(new MountainClock(72))]));
        Assert.Equal("icefall-up ran no weather-vane", climb.RuleDivergence([new Named("weather-vane")]));
    }

    [Fact]
    public void SaysTheRulesAreNotTheRecordedOnes()
    {
        Assert.StartsWith("The rules are ", Clock.Divergence([]));
    }
}

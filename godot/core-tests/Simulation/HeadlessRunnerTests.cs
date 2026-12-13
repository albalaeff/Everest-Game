using System.Diagnostics;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

public class HeadlessRunnerTests
{
    private static readonly GameAction WalkUp = new Walk("anna", Direction.Up);

    private static readonly ActionLog WalkingUp = new([new(0, [WalkUp])]);

    /// <summary>A scripted strategy, as the balance runner's (#47) will be: it reads the state and acts.</summary>
    private sealed class TurnsBackHalfway(TestSlope slope) : IActionSource
    {
        public IReadOnlyList<GameAction> ActionsAt(int step)
        {
            if (step == 0)
            {
                return [WalkUp];
            }
            var climber = slope.Climber("anna");
            return climber.Walking == Direction.Up && climber.Metres >= 50 ? [new Walk("anna", Direction.Down)] : [];
        }
    }

    [Fact]
    public void PlaysUntilTheExpeditionIsOver()
    {
        var slope = new TestSlope();
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"], TestSlope.Calm), [slope]);

        var played = new HeadlessRunner(expedition, WalkingUp).Play(1_000_000, () => slope.EveryoneDone);

        Assert.Equal(100, slope.Climber("anna").Metres);
        Assert.Equal(expedition.Step, played);
        Assert.True(played < 1_000_000);
    }

    [Fact]
    public void StopsAtItsLimitWhenTheExpeditionGoesOn()
    {
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"], TestSlope.Calm), [new TestSlope()]);

        Assert.Equal(10, new HeadlessRunner(expedition, WalkingUp).Play(10));
        Assert.Equal(10, expedition.Step);
    }

    [Fact]
    public void PlaysAStrategyThatReadsTheStateAsItGoes()
    {
        var slope = new TestSlope();
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"], TestSlope.Calm), [slope]);

        new HeadlessRunner(expedition, new TurnsBackHalfway(slope)).Play(10_000, () => expedition.Step > 0 && slope.Climber("anna").Walking == Direction.Stop);

        Assert.Equal(0, slope.Climber("anna").Metres);
        Assert.True(expedition.Seconds > 90);
    }

    [Fact]
    public void PlaysSixHoursOfAnExpeditionOverAHundredTimesFasterThanRealTime()
    {
        const int sixHours = 6 * 3600;
        var conditions = TestSlope.Calm with { Top = sixHours * 2 };
        var expedition = Expedition.Start(TestSlope.Scenario(1, ["anna"], conditions), [new TestSlope()]);
        var watch = Stopwatch.StartNew();

        new HeadlessRunner(expedition, WalkingUp).Play(sixHours * SimulationClock.StepsPerSecond);

        Assert.Equal(sixHours, expedition.Seconds);
        Assert.True(watch.Elapsed.TotalSeconds < sixHours / 100.0);
    }

    [Fact]
    public void PlaysAThousandExpeditionsEachItsOwn()
    {
        var endings = new HashSet<string>();

        for (var seed = 0; seed < 1000; seed += 1)
        {
            var slope = new TestSlope();
            var expedition = Expedition.Start(TestSlope.Scenario(seed, ["anna"]), [slope]);
            var clippedOn = new ActionLog([new(0, [new Clip("anna", Cowstail.First), WalkUp])]);

            new HeadlessRunner(expedition, clippedOn).Play(10_000, () => slope.EveryoneDone);

            endings.Add(string.Join(",", slope.Climber("anna").Slips));
        }

        Assert.Equal(1000, endings.Count);
    }
}

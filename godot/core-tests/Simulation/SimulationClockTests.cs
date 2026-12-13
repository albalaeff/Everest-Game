using Everest.Simulation;
using Xunit;

namespace Everest.Simulation.Tests;

public class SimulationClockTests
{
    [Fact]
    public void StartsAtNoughtAndCountsEachStep()
    {
        var clock = new SimulationClock();
        Assert.Equal(0, clock.Step);

        clock.Tick();
        clock.Tick();

        Assert.Equal(2, clock.Step);
    }

    [Fact]
    public void Takes20StepsToASecondFarTooShortToNotice()
    {
        var clock = new SimulationClock();

        for (var step = 0; step < 20; step += 1)
        {
            clock.Tick();
        }

        Assert.Equal(1, clock.Seconds);
        Assert.Equal(1, SimulationClock.StepsPerSecond * SimulationClock.StepSeconds);
    }

    [Fact]
    public void DoesNotDriftOverAWholeExpeditionItCountsStepsAndDoesNotAddUpFractions()
    {
        const int tenHours = 10 * 3600;
        var clock = new SimulationClock(tenHours * SimulationClock.StepsPerSecond);

        Assert.Equal(tenHours, clock.Seconds);
    }

    [Fact]
    public void GoesOnFromASavedCount()
    {
        var clock = new SimulationClock(1234);

        clock.Tick();

        Assert.Equal(1235, clock.Step);
    }
}

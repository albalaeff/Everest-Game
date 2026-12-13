using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>How fast a climber's steps tire them, as <c>pace-effort.test.ts</c> says.</summary>
public class PaceEffortTests
{
    private static readonly IReadOnlyDictionary<Gait, PaceNumbers> Paces = new Dictionary<Gait, PaceNumbers>
    {
        [Gait.RestStep] = new(Speed: 0.5, Effort: 0.5, Footing: 1.5),
        [Gait.Steady] = new(Speed: 1, Effort: 1, Footing: 1),
        [Gait.Faster] = new(Speed: 2, Effort: 4, Footing: 0.5),
    };

    private static readonly PaceEffort Effort = new(Paces);

    [Fact]
    public void TiresAClimberAtEachPacesEffortWhenTheirStepsTakeAllOfItsPower()
    {
        Assert.Equal(0.5, Effort.At(Paces[Gait.RestStep], 1));
        Assert.Equal(1, Effort.At(Paces[Gait.Steady], 1));
        Assert.Equal(4, Effort.At(Paces[Gait.Faster], 1));
    }

    [Fact]
    public void TiresThemAsThePaceWhoseSpeedTheirStepsShareOfThePowerMakesAndNotAtAllOnNone()
    {
        Assert.Equal(1, Effort.At(Paces[Gait.Faster], 0.5));
        Assert.Equal(2.5, Effort.At(Paces[Gait.Faster], 0.75));
        Assert.Equal(0.25, Effort.At(Paces[Gait.Steady], 0.25));
        Assert.Equal(0, Effort.At(Paces[Gait.Steady], 0));
    }

    [Fact]
    public void RefusesAPaceWithNoSpeedOrNoEffort()
    {
        Expect.Throws<ArgumentException>(
            () => new PaceEffort(new Dictionary<Gait, PaceNumbers>(Paces) { [Gait.RestStep] = new(Speed: 0, Effort: 0.5, Footing: 1) }));
        Expect.Throws<ArgumentException>(
            () => new PaceEffort(new Dictionary<Gait, PaceNumbers>(Paces) { [Gait.RestStep] = new(Speed: 0.5, Effort: 0, Footing: 1) }));
    }
}

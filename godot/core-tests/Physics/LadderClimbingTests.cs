using Xunit;

namespace Everest.Physics.Tests;

/// <summary>Along a ladder: the power up it and across, the footing down it.</summary>
public class LadderClimbingTests
{
    /// <summary>Up a wall at 0.3 m/s, across at 0.6 and down a wall at 0.27, its footing's; a metre
    /// down a wall costs 0.64 of a metre up it.</summary>
    private static readonly LadderClimbing Ladders = new([new(-90, 0.27), new(0, 0.6), new(90, 0.3)], 0.64);

    private static readonly Steepness Up = Steepness.OfDegrees(90);
    private static readonly Steepness Across = Steepness.OfDegrees(0);
    private static readonly Steepness Down = Steepness.OfDegrees(-90);

    [Fact]
    public void ClimbsAWallAndCrossesACrevasseAtTheSpeedBySteepnessTimesTheStrideOnAllItsPower()
    {
        Assert.Equal(new WalkingStep(0.3, 1), Ladders.Step(Up, 1));
        Assert.Equal(new WalkingStep(0.15, 1), Ladders.Step(Up, 0.5));
        Assert.Equal(new WalkingStep(0.3, 1), Ladders.Step(Across, 0.5));
    }

    [Fact]
    public void ComesDownAWallFreshNoFasterThanTheFootingGoesOnAShareOfThePower()
    {
        var step = Ladders.Step(Down, 1);

        // The stride buys 0.3 / 0.64 down, more than the footing lets them go.
        Assert.Equal(0.27, step.Speed);
        Expect.Close(0.27 * 0.64 / 0.3, step.Exertion, 10);
        Assert.True(step.Speed < Ladders.Step(Up, 1).Speed);
    }

    [Fact]
    public void ComesDownAWallHighUpAsFastAsTheStridesPowerPaysForOnceItRunsShort()
    {
        var step = Ladders.Step(Down, 0.4);

        Expect.Close(0.4 * 0.3 / 0.64, step.Speed, 10);
        Assert.Equal(1, step.Exertion);
        // Still faster than up the same ladder on the same stride: a metre down costs less.
        Assert.True(step.Speed > Ladders.Step(Up, 0.4).Speed);
    }

    [Fact]
    public void ComesDownAGentlerLadderAtTheSpeedBetweenOnACostBetweenACrossingsAndAWalls()
    {
        var gentle = Steepness.OfDegrees(-30);
        var step = Ladders.Step(gentle, 1);

        Expect.Close(0.6 + (0.27 - 0.6) * gentle.Sine * -1, step.Speed, 10);
        Assert.True(step.Exertion < 1);
        Assert.True(step.Exertion > Ladders.Step(Down, 1).Exertion);
    }

    [Fact]
    public void StandsStillOnNoStride()
    {
        Assert.Equal(new WalkingStep(0, 1), Ladders.Step(Down, 0));
    }

    [Fact]
    public void NeedsAMetreDownToCostSomethingAndNoMoreThanAMetreUp()
    {
        Assert.Throws<ArgumentException>(() => new LadderClimbing([new(0, 0.5)], 0));
        Assert.Throws<ArgumentException>(() => new LadderClimbing([new(0, 0.5)], 1.2));
    }
}

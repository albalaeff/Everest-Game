using Xunit;

namespace Everest.Physics.Tests;

public class WalkingTests
{
    /// <summary>Costs 1 on the level, 4 up a gradient of 1 (45°) and 2 down it.</summary>
    private static readonly GradientPoint[] Costs = [new(-1, 2), new(0, 1), new(1, 4)];

    /// <summary>Walked up to 60°, on a power of 2 and no faster than 1 m/s.</summary>
    private static readonly Walking Walking = new(Costs, 60, 2, 1);

    private static readonly Steepness Up45 = Steepness.OfGradient(1);
    private static readonly Steepness Level = Steepness.OfGradient(0);

    /// <summary>Metres of height a second.</summary>
    private static double Climbing(Steepness steepness) => Math.Abs(Walking.Step(steepness, 1).Speed * steepness.Sine);

    [Fact]
    public void GoesAsFastAsThePowerPaysForWhereTheCostIsHighOnAllOfIt()
    {
        Assert.Equal(new WalkingStep(0.5, 1), Walking.Step(Up45, 1));
        Assert.Equal(new WalkingStep(0.25, 1), Walking.Step(Up45, 0.5));
    }

    [Fact]
    public void GoesNoFasterThanTheFastestWalkWhereThePowerWouldPayForMoreOnAShareOfIt()
    {
        Assert.Equal(new WalkingStep(1, 0.5), Walking.Step(Level, 1));
        Assert.Equal(new WalkingStep(1, 1), Walking.Step(Level, 0.5));
        Assert.Equal(new WalkingStep(0.5, 1), Walking.Step(Level, 0.25));
    }

    [Fact]
    public void CostsEachMetreOfHeightWhatItDoesOnTheSteepestGradientMeasuredPastIt()
    {
        static Steepness Degrees(double angle) => Steepness.OfDegrees(angle);

        Expect.Close(Climbing(Up45), Climbing(Degrees(60)), 12);
        Expect.Close(Climbing(Up45), Climbing(Degrees(52)), 12);
        Expect.Close(Climbing(Steepness.OfGradient(-1)), Climbing(Degrees(-60)), 12);
        Assert.Equal(1, Walking.Step(Degrees(60), 1).Exertion);
    }

    [Fact]
    public void StopsAtTheSteepestGroundWalkedUpAndDown()
    {
        Assert.False(Walking.SteeperUp(Steepness.OfDegrees(60)));
        Assert.True(Walking.SteeperUp(Steepness.OfDegrees(61)));
        Assert.False(Walking.SteeperDown(Steepness.OfDegrees(-60)));
        Assert.True(Walking.SteeperDown(Steepness.OfDegrees(-61)));
        Assert.False(Walking.SteeperDown(Steepness.OfDegrees(61)));
    }

    [Fact]
    public void RefusesACostNotMeasuredBothWaysMeasuredPastTheSteepestWalkedAndNoPower()
    {
        GradientPoint[] both = [new(-1, 2), new(1, 4)];
        GradientPoint[] upOnly = [new(0, 1), new(1, 4)];
        GradientPoint[] pastSteepest = [new(-1, 2), new(2, 5)];
        static Action Made(GradientPoint[] points, double power = 2, double fastest = 1) => () => _ = new Walking(points, 60, power, fastest);

        Made(both)();
        Assert.Throws<ArgumentException>(Made(upOnly));
        Assert.Throws<ArgumentException>(Made(pastSteepest));
        Assert.Throws<ArgumentException>(Made(both, 0));
        Assert.Throws<ArgumentException>(Made(both, 2, 0));
    }

    [Fact]
    public void PaysAShareOfTheClimbsExtraCostUpASlopeAsEasedAndTheLevelsAndTheDescentsAsMeasured()
    {
        // Up 45° a metre costs 4, the level's 1 and 3 more: a third of the 3 makes it 2.
        var eased = new Walking(Costs, 60, 2, 1, 1.0 / 3);
        var down = Steepness.OfGradient(-1);

        Expect.Close(1, eased.Step(Up45, 1).Speed, 12);
        Expect.Close(2 * Walking.Step(Up45, 0.5).Speed, eased.Step(Up45, 0.5).Speed, 12);
        Assert.Equal(1, eased.Step(Up45, 0.5).Exertion);
        Assert.Equal(Walking.Step(Level, 1), eased.Step(Level, 1));
        Assert.Equal(Walking.Step(down, 1), eased.Step(down, 1));
    }

    [Fact]
    public void NeverWalksASlopeUpFasterThanTheLevelHoweverMuchItEasesTheClimb()
    {
        var eased = new Walking(Costs, 60, 0.5, 1, 0.2);
        var flat = eased.Step(Level, 1).Speed;
        var before = flat;

        for (var degrees = 1; degrees <= 60; degrees++)
        {
            var speed = eased.Step(Steepness.OfDegrees(degrees), 1).Speed;
            Assert.True(speed <= before);
            before = speed;
        }
        Assert.True(eased.Step(Steepness.OfDegrees(1), 1).Speed > flat * 0.95);
    }

    [Fact]
    public void RefusesAShareOfTheClimbsCostOfNoughtOrMoreThanAllOfIt()
    {
        static Action Made(double share) => () => _ = new Walking(Costs, 60, 2, 1, share);

        Made(1)();
        Assert.Throws<ArgumentException>(Made(0));
        Assert.Throws<ArgumentException>(Made(1.5));
    }
}

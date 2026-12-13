using Everest.Simulation;
using Xunit;

namespace Everest.Physics.Tests;

public class SteepnessTests
{
    [Fact]
    public void WorksOutTheSineOfAnAngleInDegreesWithTheCoresOwnMaths()
    {
        Assert.Equal(0, Steepness.OfDegrees(0).Sine);
        Expect.Close(0.5, Steepness.OfDegrees(30).Sine, 12);
        Expect.Close(Math.Sqrt(0.5), Steepness.OfDegrees(45).Sine, 12);
        Expect.Close(Math.Sqrt(3) / 2, Steepness.OfDegrees(60).Sine, 12);
        Expect.Close(1, Steepness.OfDegrees(90).Sine, 12);
        Expect.Close(-0.5, Steepness.OfDegrees(-30).Sine, 12);
    }

    [Fact]
    public void RefusesAnAnglePastTheVertical()
    {
        Assert.Throws<ArgumentException>(() => Steepness.OfDegrees(91));
        Assert.Throws<ArgumentException>(() => Steepness.OfDegrees(-91));
    }

    [Fact]
    public void MeasuresAWayOverTheGroundUpIsPositiveDownNegative()
    {
        Expect.Close(0.8, Steepness.OfWay(3, 4).Sine, 12);
        Expect.Close(-0.8, Steepness.OfWay(-3, -4).Sine, 12);
        Assert.Equal(0, Steepness.OfWay(5, 0).Sine);
        Assert.Equal(-1, Steepness.OfWay(0, -2).Sine);
    }

    [Fact]
    public void ReadsAGradientTheRiseOverTheRunAsTheSourcesGiveIt1Is45Degrees()
    {
        Expect.Close(Math.Sqrt(0.5), Steepness.OfGradient(1).Sine, 12);
        Expect.Close(0.6, Steepness.OfGradient(0.75).Sine, 12);
        Expect.Close(-0.6, Steepness.OfGradient(-0.75).Sine, 12);
        Assert.Equal(0, Steepness.OfGradient(0).Sine);
    }
}

public class SteepnessCurveTests
{
    private static readonly SteepnessCurve Curve = new([new(-30, 2), new(0, 1), new(30, 0)]);

    [Fact]
    public void GivesTheValueAtEachOfItsPoints()
    {
        Expect.Close(2, Curve.At(Steepness.OfDegrees(-30)), 12);
        Assert.Equal(1, Curve.At(Steepness.OfDegrees(0)));
        Expect.Close(0, Curve.At(Steepness.OfDegrees(30)), 12);
    }

    [Fact]
    public void GoesStraightBetweenItsPointsByTheSine()
    {
        Expect.Close(1 - 1 / Math.Sqrt(17) / 0.5, Curve.At(Steepness.OfWay(4, 1)), 12);
    }

    [Fact]
    public void HoldsItsEndValuesPastItsEndsAndSaysWhereTheyAre()
    {
        Expect.Close(0, Curve.At(Steepness.OfDegrees(80)), 12);
        Expect.Close(2, Curve.At(Steepness.OfDegrees(-80)), 12);
        Assert.True(Curve.SteeperUp(Steepness.OfDegrees(31)));
        Assert.False(Curve.SteeperUp(Steepness.OfDegrees(29)));
        Assert.True(Curve.SteeperDown(Steepness.OfDegrees(-31)));
        Assert.False(Curve.SteeperDown(Steepness.OfDegrees(-29)));
    }

    [Fact]
    public void RefusesPointsOutOfOrderAndNoPointsAtAll()
    {
        Assert.Throws<ArgumentException>(() => new SteepnessCurve([new(10, 1), new(0, 1)]));
        Assert.Throws<ArgumentException>(() => new SteepnessCurve([]));
    }
}

public class SteepnessPointTests
{
    [Fact]
    public void WritesAPointAsTodaysGameDoesItsAngleOrGradientThenItsValue()
    {
        SteepnessPoint[] byAngle = [new(-30, 0.5), new(0, 1)];
        GradientPoint[] byGradient = [new(-0.25, 2), new(1, 4)];

        Assert.Equal("[[-30,0.5],[0,1]]", JsonState.Text(byAngle));
        Assert.Equal("[[-0.25,2],[1,4]]", JsonState.Text(byGradient));
        Assert.Equal(byAngle, JsonState.To<SteepnessPoint[]>(JsonState.Parse("[[-30,0.5],[0,1]]")));
        Assert.Equal(byGradient, JsonState.To<GradientPoint[]>(JsonState.Parse("[[-0.25,2],[1,4]]")));
    }
}

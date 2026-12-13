using Everest.Simulation;
using Xunit;

namespace Everest.Simulation.Tests;

public class CurveTests
{
    private static readonly Curve Line = new([new(0, 98), new(5000, 80), new(8000, 60)]);

    [Fact]
    public void JoinsItsPointsByStraightLines()
    {
        Assert.Equal(98, Line.At(0));
        Assert.Equal(89, Line.At(2500));
        Assert.Equal(80, Line.At(5000));
        Assert.Equal(70, Line.At(6500));
    }

    [Fact]
    public void KeepsItsEndValuesPastItsEnds()
    {
        Assert.Equal(98, Line.At(-100));
        Assert.Equal(60, Line.At(9000));
    }

    [Fact]
    public void SaysWhereItBeginsAndEnds()
    {
        Assert.Equal(0, Line.Start);
        Assert.Equal(8000, Line.End);
    }

    [Fact]
    public void IsOneValueEverywhereWithASinglePoint()
    {
        var flat = new Curve([new(45, 2)]);

        Assert.Equal([2.0, 2.0, 2.0], [flat.At(-90), flat.At(45), flat.At(90)]);
    }

    [Fact]
    public void RefusesNoPointsAndPointsOutOfOrder()
    {
        Assert.Throws<ArgumentException>(() => new Curve([]));
        Assert.Throws<ArgumentException>(() => new Curve([new(5000, 80), new(0, 98)]));
        Assert.Throws<ArgumentException>(() => new Curve([new(0, 98), new(0, 80)]));
    }

    [Fact]
    public void ItsPointsAreWrittenAsTodaysGameWritesThemAtAndValue()
    {
        Assert.Equal("[[0,98],[5000,80.5]]", JsonState.Text<CurvePoint[]>([new(0, 98), new(5000, 80.5)]));
        Assert.Equal(new CurvePoint(1.5, -2), JsonState.To<CurvePoint>(JsonState.Parse("[1.5,-2]")));
    }
}

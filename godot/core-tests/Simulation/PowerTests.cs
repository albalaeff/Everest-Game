using Everest.Simulation;
using Xunit;

namespace Everest.Simulation.Tests;

public class PowerTests
{
    [Fact]
    public void RaisesToTheWindChillsPointSixteenWithinAFewPartsInAHundredThousand()
    {
        var power = new Power(0.16);
        foreach (var wind in new[] { 1, 4.8, 10, 30, 60, 100, 150 })
        {
            // The reference only checks the roots: the core never uses Math.Pow itself.
            var exact = Math.Pow(wind, 0.16);
            Assert.True(Math.Abs(power.Of(wind) - exact) / exact < 1e-4);
        }
    }

    [Fact]
    public void RaisesToAHalfAsASquareRootToNoughtAsOneAndToOneAsTheNumber()
    {
        Expect.Close(9, new Power(0.5).Of(81), 3);
        Assert.Equal(1, new Power(0).Of(42));
        Assert.Equal(42, new Power(1).Of(42));
        Assert.Equal(0, new Power(0.16).Of(0));
    }

    [Fact]
    public void GivesTheSameDigitsHoweverOftenItsAsked()
    {
        var power = new Power(0.16);
        Assert.Equal(new Power(0.16).Of(37.5), power.Of(37.5));
    }

    [Fact]
    public void RefusesAPowerPastOneAndANumberUnderNought()
    {
        Assert.Throws<ArgumentException>(() => new Power(1.5));
        Assert.Throws<ArgumentException>(() => new Power(-0.1));
        Assert.Throws<ArgumentException>(() => new Power(0.16).Of(-1));
    }
}

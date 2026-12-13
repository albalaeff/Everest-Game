using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The valley the glacier comes down: today's `valley.test.ts`, and today's numbers.</summary>
public class ValleyTests
{
    /// <summary>The valley round a route like the Icefall's: Crampon Point 20 m up it, the Cwm's lip at
    /// 220 m and its end at 280 m.</summary>
    private readonly Valley _valley = new(20, 220, 280, 311);

    [Fact]
    public void ItSqueezesTheIcefallAsTheRealOneIs()
    {
        var foot = _valley.Half(20);
        var lip = _valley.Half(220);
        Assert.Equal(500.0 / 800, lip / foot, 1);
        for (var upValley = 20; upValley < 220; upValley += 10)
        {
            Assert.True(_valley.Half(upValley + 10) <= _valley.Half(upValley));
        }
    }

    [Fact]
    public void ItOpensAgainIntoTheCwmAndWiderBelowBaseCamp()
    {
        Assert.True(_valley.Half(320) > _valley.Half(220) + 20);
        Assert.True(_valley.Half(-150) > _valley.Half(20) + 30);
    }

    [Fact]
    public void ItTurnsAwayToTheRightBelowTheIcefall()
    {
        Assert.True(_valley.Axis(-400) > _valley.Axis(20) + 150);
        // The further down, the further right; above Crampon Point it doesn't turn at all.
        Assert.True(_valley.Axis(-800) - _valley.Axis(-400) > 200);
        Assert.True(Math.Abs(_valley.Axis(120) - _valley.Axis(20)) < 25);
        // The route sets off from left of the ice's middle, and is on the ice all the way.
        for (var upValley = 0; upValley <= 280; upValley += 20)
        {
            Assert.True(_valley.Outside(0, upValley) < -30);
        }
        Assert.True(_valley.Across(0, 0) < 0);
    }

    [Fact]
    public void ItHasNoSidesOnTheIceAMoatAtItsEdgeAndAWallBehindIt()
    {
        foreach (var upValley in new double[] { -100, 20, 120, 220, 300 })
        {
            var middle = _valley.Axis(upValley);
            var half = _valley.Half(upValley);
            Assert.Equal(0, _valley.Sides(middle, upValley));
            Assert.Equal(0, _valley.Sides(middle + half * 0.5, upValley));
            foreach (var way in new[] { 1, -1 })
            {
                Assert.True(_valley.Sides(middle + way * (half - 1), upValley) < -1);
                var near = _valley.Sides(middle + way * (half + 80), upValley);
                var far = _valley.Sides(middle + way * (half + 500), upValley);
                Assert.True(near > 15);
                Assert.True(far > near + 150);
            }
        }
    }

    [Fact]
    public void ItStandsNuptseOnTheRightHigherThanTheWestShoulder()
    {
        double Highest(int way)
        {
            var top = 0.0;
            for (var upValley = 0; upValley <= 280; upValley += 20)
            {
                var edge = _valley.Axis(upValley) + way * _valley.Half(upValley);
                for (var outward = 400; outward <= 2400; outward += 100)
                {
                    top = Math.Max(top, _valley.Sides(edge + way * outward, upValley));
                }
            }
            return top;
        }
        Assert.True(Highest(1) > Highest(-1));
        Assert.True(Highest(-1) > 700);
    }

    [Fact]
    public void ItClosesTheCwmsHeadWithLhotseAndTheViewBackWithPumori()
    {
        Assert.Equal(0, _valley.Sides(_valley.Axis(2800), 2800));
        Assert.True(_valley.Sides(_valley.Axis(4600), 4600) > 900);
        Assert.True(_valley.Sides(120, -2100) > 900);
    }

    [Fact]
    public void ItIsTheSameValleyEachTimeItsBuilt()
    {
        var again = new Valley(20, 220, 280, 311);
        foreach (var (x, upValley) in new[] { (400.0, 100.0), (-300.0, 250.0), (900.0, -700.0) })
        {
            Assert.Equal(_valley.Sides(x, upValley), again.Sides(x, upValley));
        }
    }

    [Fact]
    public void ItIsTodaysValleyRoundTheIcefall()
    {
        var recorded = Recorded.Json.GetProperty("valley");
        var valley = new Valley(
            recorded.GetProperty("foot").GetDouble(),
            recorded.GetProperty("lip").GetDouble(),
            recorded.GetProperty("span").GetDouble(),
            recorded.GetProperty("seed").GetDouble());
        foreach (var point in recorded.GetProperty("points").EnumerateArray())
        {
            var (x, upValley) = (point[0].GetDouble(), point[1].GetDouble());
            var what = $"({x}, {upValley})";
            Recorded.Same(point[2], valley.Axis(upValley), $"{what}: the ice's middle");
            Recorded.Same(point[3], valley.Half(upValley), $"{what}: its half-width");
            Recorded.Same(point[4], valley.Across(x, upValley), $"{what}: across it");
            Recorded.Same(point[5], valley.Outside(x, upValley), $"{what}: outside it");
            Recorded.Same(point[6], valley.Sides(x, upValley), $"{what}: the sides' height");
        }
    }

    [Fact]
    public void ItStandsWallsGivenItOnTheSameMoat()
    {
        var walls = new FlatWalls(300);
        var valley = new Valley(20, 220, 280, 311, walls);
        var middle = valley.Axis(120);
        var half = valley.Half(120);
        // On the ice, far from its edge: neither walls nor moat.
        Assert.Equal(300, valley.Sides(middle, 120));
        Assert.Equal(_valley.Sides(middle + half - 1, 120), valley.Sides(middle + half - 1, 120) - 300, 9);
        Assert.Equal(300 + (_valley.Sides(middle + half + 3, 120) - MadeUp(middle + half + 3, 120)), valley.Sides(middle + half + 3, 120), 9);
    }

    /// <summary>Today's walls alone at a point off the ice, without the moat under them.</summary>
    private double MadeUp(double x, double upValley)
    {
        var moat = new Valley(20, 220, 280, 311, new FlatWalls(0)).Sides(x, upValley);
        return _valley.Sides(x, upValley) - moat;
    }

    private sealed class FlatWalls(double height) : IValleyWalls
    {
        public double Height(double x, double upValley) => height;
    }
}

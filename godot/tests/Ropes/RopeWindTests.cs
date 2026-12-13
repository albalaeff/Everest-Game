using Everest.Core.Ropes;
using Xunit;

namespace Everest.Tests.Ropes;

/// <summary>The wind's strength on a fixed line, from the wind's speed.</summary>
public class RopeWindTests
{
    [Fact]
    public void A_calm_does_not_push_and_a_strong_breeze_pushes_fully()
    {
        Assert.Equal(0, RopeWind.Strength(0));
        Assert.Equal(0, RopeWind.Strength(-4));
        // A light air of 10 km/h is a third of the full push's strength, a ninth of its push.
        Assert.InRange(RopeWind.Strength(10), 0.3, 0.36);
        Assert.Equal(1, RopeWind.Strength(32));
        Assert.Equal(1, RopeWind.Strength(120));
    }

    [Fact]
    public void The_push_goes_with_the_speed_squared()
    {
        var push = (double kmh) => RopeWind.Strength(kmh) * RopeWind.Strength(kmh);
        Assert.Equal(4 * push(6), push(12), 12);
    }
}

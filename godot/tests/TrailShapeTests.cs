using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class TrailShapeTests
{
    private readonly TrailShape _trail = new(281);

    [Fact]
    public void TheTrailLiesStraightAtTheCampsAndWindsBetweenThem()
    {
        Assert.Equal(0, _trail.Aside(0), 9);
        Assert.Equal(0, _trail.Aside(281), 9);
        Assert.True(Math.Abs(_trail.Aside(120)) > 1);
    }

    [Fact]
    public void ThePrintMapFollowsTheTrailAndComesBackToTheWorld()
    {
        var (u, v) = _trail.ToMap(_trail.Aside(73) + 0.4, -73);
        Assert.Equal(0.4, u, 9);
        Assert.Equal(73, v, 9);
        var (x, z) = _trail.FromMap(u, v);
        Assert.Equal(_trail.Aside(73) + 0.4, x, 9);
        Assert.Equal(-73, z, 9);
    }

    [Fact]
    public void ItsDriftIsHowFastItGoesRight()
    {
        var expected = (_trail.Aside(100.001) - _trail.Aside(99.999)) / 0.002;
        Assert.Equal(expected, _trail.Drift(100), 3);
    }
}

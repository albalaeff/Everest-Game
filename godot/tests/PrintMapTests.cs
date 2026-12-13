using Everest.Core;
using Everest.Core.Level;
using Xunit;

namespace Everest.Tests;

public class PrintMapTests
{
    private static PrintMap Map() => new(new Trail(281), 0, 40);

    [Fact]
    public void ItCoversTheTrailInLayersAndIsUntroddenAtFirst()
    {
        var map = Map();
        Assert.Equal(8, map.Count);
        Assert.Equal(0, map.DepthAt(0, 12));
        Assert.Equal(0, map.DepthAt(PrintMap.Reach + 1, 12));
        Assert.Empty(map.TakeChanged());
    }

    [Fact]
    public void ABootLeavesAPrintWhereItCameDownAndNowhereElse()
    {
        var map = Map();
        var trail = map.Trail;
        var (x, z) = trail.FromMap(0.1, 12);
        Assert.True(map.Press(x, z, 0, left: false, depth: 0.04, slumped: 0));
        Assert.InRange(map.DepthAtWorld(x, z + 0.1), 0.03, 0.045);
        Assert.Equal(0, map.DepthAtWorld(x + 0.2, z));
        Assert.Equal(0, map.DepthAtWorld(x, z - 0.3));
        Assert.Equal([2], map.TakeChanged());
        Assert.Empty(map.TakeChanged());
    }

    [Fact]
    public void AStepIntoAPrintGoesDeeperThanTheFirst()
    {
        var map = Map();
        var (x, z) = map.Trail.FromMap(0, 20);
        map.Press(x, z, 0.1, left: true, depth: 0.03, slumped: 0.5);
        var first = map.DepthAtWorld(x, z + 0.1);
        map.Press(x, z, 0.1, left: true, depth: 0.03, slumped: 0.5);
        Assert.True(map.DepthAtWorld(x, z + 0.1) > first + 0.012);
    }

    [Fact]
    public void APrintAcrossTwoLayersIsPressedIntoBoth()
    {
        var map = Map();
        var (x, z) = map.Trail.FromMap(0, PrintMap.LayerLength * 2);
        map.Press(x, z, 0, left: false, depth: 0.04, slumped: 0);
        Assert.Equal([1, 2], map.TakeChanged());
    }

    [Fact]
    public void TheLaneIsDeepestDownItsMiddle()
    {
        var map = Map();
        map.Lane(0, 40, 0.8, _ => 0.02, _ => 0);
        Assert.InRange(map.DepthAt(0, 10), 0.019, 0.021);
        Assert.True(map.DepthAt(0.3, 10) < 0.01);
        Assert.Equal(0, map.DepthAt(1.0, 10));
    }

    [Fact]
    public void ClearedEveryPrintIsSmoothedAwayAndItsLayersDrawnAgain()
    {
        var map = Map();
        var (x, z) = map.Trail.FromMap(0.1, 12);
        map.Press(x, z, 0, left: false, depth: 0.04, slumped: 0);
        map.Lane(30, 35, 0.9, _ => 0.02, _ => 0);
        map.TakeChanged();
        map.Clear();
        Assert.Equal(0, map.DepthAtWorld(x, z + 0.1));
        Assert.Equal(0, map.DepthAt(0, 32));
        Assert.Equal([2, 5, 6], map.TakeChanged());
        map.Clear();
        Assert.Empty(map.TakeChanged());
    }
}

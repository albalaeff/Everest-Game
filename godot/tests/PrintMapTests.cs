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

    [Fact]
    public void OffTheTrailsOwnMapABootLeavesItsPrintOnAPatchOfItsOwn()
    {
        // Walking anywhere on the glacier (#338): 5 m to the right of the trail's centre, and 40 m to
        // its left, the prints are kept on patches a layer's size, one for each that a boot pressed.
        var map = Map();
        var (x, z) = map.Trail.FromMap(5, 12);
        Assert.True(map.Press(x, z, 0, left: false, depth: 0.04, slumped: 0));
        var (farX, farZ) = map.Trail.FromMap(-40, 30);
        Assert.True(map.Press(farX, farZ, 0, left: true, depth: 0.04, slumped: 0));

        Assert.InRange(map.DepthAtWorld(x, z + 0.1), 0.03, 0.045);
        Assert.InRange(map.DepthAtWorld(farX, farZ + 0.1), 0.03, 0.045);
        Assert.Equal(0, map.DepthAtWorld(x + 0.2, z));
        Assert.Empty(map.TakeChanged());
        Assert.Equal([0, 1], map.TakeChangedPatches());
        Assert.True(map.TakeIndexChanged());
        Assert.Equal(1, map.PatchAt(1, 2));
        Assert.Equal(2, map.PatchAt(-8, 5));
        Assert.Equal(0, map.PatchAt(2, 2));
        Assert.Empty(map.TakeChangedPatches());
        Assert.False(map.TakeIndexChanged());
    }

    [Fact]
    public void PastTheValleysWallsThereIsNoSnowToPress()
    {
        var map = Map();
        var (x, z) = map.Trail.FromMap(PrintMap.Columns * 2 * PrintMap.Reach + PrintMap.Reach + 1, 12);
        Assert.False(map.Press(x, z, 0, left: false, depth: 0.04, slumped: 0));
        Assert.Empty(map.TakeChangedPatches());
        Assert.True(PrintMap.Columns * 2 * PrintMap.Reach + PrintMap.Reach >= 150, $"{PrintMap.Columns}");
    }

    [Fact]
    public void WithEveryPatchPressedTheOneLeastLatelyPressedGivesWayToANewOne()
    {
        var map = Map();
        var first = map.Trail.FromMap(5, 2);
        map.Press(first.X, first.Z, 0, left: false, depth: 0.04, slumped: 0);
        for (var patch = 1; patch < PrintMap.Patches; patch++)
        {
            var (x, z) = map.Trail.FromMap(5 + 5.12 * (patch % 20), 2 + 5.12 * (patch / 20));
            map.Press(x, z, 0, left: false, depth: 0.04, slumped: 0);
        }
        // The first pressed again: the second is now the least lately pressed.
        map.Press(first.X, first.Z, 0, left: false, depth: 0.04, slumped: 0);
        map.TakeChangedPatches();
        var second = map.Trail.FromMap(5 + 5.12, 2);
        Assert.True(map.DepthAtWorld(second.X, second.Z + 0.1) > 0);

        var (newX, newZ) = map.Trail.FromMap(-20, 30);
        map.Press(newX, newZ, 0, left: false, depth: 0.04, slumped: 0);

        Assert.Equal(0, map.DepthAtWorld(second.X, second.Z + 0.1));
        Assert.True(map.DepthAtWorld(first.X, first.Z + 0.1) > 0);
        Assert.True(map.DepthAtWorld(newX, newZ + 0.1) > 0);
        Assert.Equal([1], map.TakeChangedPatches());
        Assert.Equal(2, map.PatchAt(-4, 5));
        Assert.Equal(0, map.PatchAt(2, 0));
    }

    [Fact]
    public void ClearedThePatchesOffTheTrailAreGivenUpToo()
    {
        var map = Map();
        var (x, z) = map.Trail.FromMap(5, 12);
        map.Press(x, z, 0, left: false, depth: 0.04, slumped: 0);
        map.TakeIndexChanged();

        map.Clear();

        Assert.Equal(0, map.DepthAtWorld(x, z + 0.1));
        Assert.Equal(0, map.PatchAt(1, 2));
        Assert.True(map.TakeIndexChanged());
    }
}

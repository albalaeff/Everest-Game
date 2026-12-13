using System;
using System.Linq;
using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class TopSurfaceTests
{
    /// <summary>A level ground 60 m square at height 0, and on it a tower 4 m square and 6 m high,
    /// its top from x 10 to 14 and z −14 to −10.</summary>
    private static TopSurface Tower()
    {
        var surface = new TopSurface(-30, -30, 30, 30);
        AddQuad(surface, (-30, 0, -30), (30, 0, -30), (30, 0, 30), (-30, 0, 30));
        AddQuad(surface, (10, 6, -14), (14, 6, -14), (14, 6, -10), (10, 6, -10));
        // Its walls, upright, which a top surface takes nothing from.
        AddQuad(surface, (10, 0, -10), (14, 0, -10), (14, 6, -10), (10, 6, -10));
        return surface;
    }

    private static void AddQuad(TopSurface surface, params (float X, float Y, float Z)[] corners)
    {
        var points = corners.SelectMany(corner => new[] { corner.X, corner.Y, corner.Z }).ToArray();
        surface.AddTriangles(points, [0, 1, 2, 0, 2, 3]);
    }

    [Fact]
    public void ItKeepsTheHighestSurfaceOverEachCell()
    {
        var surface = Tower();
        Assert.Equal(0, surface.HeightAt(0, 0), 3);
        Assert.Equal(6, surface.HeightAt(12, -12), 3);
        Assert.Equal(0, surface.HeightAt(12, -5), 3);
        // Between two cells' centres, the height between theirs.
        Assert.InRange(surface.HeightAt(14, -12), 0.5, 5.5);
    }

    [Fact]
    public void ACellNoTriangleCoversLiesFarBelowEverything()
    {
        var surface = new TopSurface(0, 0, 10, 10);
        AddQuad(surface, (0, 2, 0), (4, 2, 0), (4, 2, 4), (0, 2, 4));
        Assert.Equal(2, surface.HeightAt(2, 2), 3);
        Assert.True(surface.HeightAt(8, 8) < -1000);
        Assert.True(surface.HeightAt(-50, 3) < -1000);
    }

    [Fact]
    public void ATowersLipIsWhereItsTopDropsAwayDownwind()
    {
        var surface = Tower();
        // The wind up the valley, towards −z: the tower's top drops away at its far edge, z −14.
        var lips = surface.Lips(0, -1, drop: 2, within: 2, spacing: 1.5);
        Assert.NotEmpty(lips);
        Assert.All(lips, lip =>
        {
            Assert.InRange(lip.X, 10, 14);
            Assert.InRange(lip.Z, -14.6, -13);
            Assert.Equal(6, lip.Y, 1);
        });
        // The other way, its near edge.
        var back = surface.Lips(0, 1, drop: 2, within: 2, spacing: 1.5);
        Assert.All(back, lip => Assert.InRange(lip.Z, -11, -9.4));
        // Spread out: none nearer another than the spacing.
        foreach (var lip in lips)
        {
            Assert.All(lips.Where(other => other != lip), other => Assert.True(Math.Sqrt((lip.X - other.X) * (lip.X - other.X) + (lip.Z - other.Z) * (lip.Z - other.Z)) >= 1.5 - 1e-9));
        }
    }

    [Fact]
    public void TheSummitsAreTheHighestTopsApart()
    {
        var surface = new TopSurface(-100, -100, 100, 100, cell: 5);
        // Two peaks, one higher, each a pyramid of four faces, and a ridge's lower shoulder by the
        // higher one.
        foreach (var (x, z, height) in new[] { (-50f, 0f, 300f), (50f, 20f, 200f), (-30f, 10f, 250f) })
        {
            var points = new[] { x, height, z, x - 40, 0, z - 40, x + 40, 0, z - 40, x + 40, 0, z + 40, x - 40, 0, z + 40 };
            surface.AddTriangles(points, [0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1]);
        }
        var summits = surface.Summits(2, spacing: 60);
        Assert.Equal(2, summits.Count);
        Assert.InRange(summits[0].X, -55, -45);
        Assert.InRange(summits[0].Y, 270, 300);
        Assert.InRange(summits[1].X, 45, 55);
        Assert.InRange(summits[1].Z, 15, 25);
    }

    [Fact]
    public void OnlyTheSummitsSeenFromTheEyeStreamPlumesThere()
    {
        var surface = new TopSurface(-100, -100, 100, 100, cell: 5);
        // A high peak at x 60, a nearer, lower one at x 30 hiding it from the eye at x −90, and a
        // low one off to the side.
        foreach (var (x, z, height) in new[] { (60f, 0f, 300f), (30f, 0f, 280f), (-50f, 60f, 150f) })
        {
            var points = new[] { x, height, z, x - 40, 0, z - 40, x + 40, 0, z - 40, x + 40, 0, z + 40, x - 40, 0, z + 40 };
            surface.AddTriangles(points, [0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1]);
        }
        var everywhere = surface.Summits(2, spacing: 60);
        Assert.InRange(everywhere[0].X, 55, 65);
        var seen = surface.Summits(2, spacing: 60, seenFrom: (-90, 5, 0));
        Assert.Equal(2, seen.Count);
        Assert.InRange(seen[0].X, 25, 35);
        Assert.InRange(seen[1].X, -55, -45);
        Assert.InRange(seen[1].Z, 55, 65);
    }

    [Fact]
    public void TheTowersShadeFallsAwayFromTheSun()
    {
        var surface = Tower();
        // A low sun from +z, 30° up: the tower's shade reaches 6 / tan 30° ≈ 10.4 m behind it, to −z.
        var towards = (X: 0.0, Y: Math.Sin(Math.PI / 6), Z: Math.Cos(Math.PI / 6));
        var shade = surface.Shade(towards, cell: 1, reach: 40);
        Assert.True(shade.HeightAt(12, -16) > 4, "just behind the tower, its shade is over 4 m deep");
        Assert.InRange(shade.HeightAt(12, -22), 1.0, 1.8);
        Assert.True(shade.HeightAt(12, -27) < 0, "13 m behind, the ground is in the sun again");
        Assert.True(shade.HeightAt(0, 0) < 0, "in the open, nothing shades the sun");
        Assert.True(shade.HeightAt(12, -5) < 0, "on the sun's side of the tower, nothing");
        Assert.True(shade.HeightAt(12, -12) < 6, "the tower's top is in the sun");
        // Under the sun, every point is lit.
        var overhead = surface.Shade((0, 1, 0), cell: 1, reach: 40);
        Assert.True(overhead.HeightAt(12, -16) < -1000);
    }
}

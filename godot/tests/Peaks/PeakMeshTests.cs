using System.Diagnostics;
using Everest.Core;
using Everest.Core.Peaks;
using Everest.Tests.Level;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Peaks;

public class PeakMeshTests(ITestOutputHelper output)
{
    private static readonly Lazy<IReadOnlyList<PeakMesh.Chunk>> Chunks = new(() => PeakMesh.Build(Mountains.Fit, Mountains.Walled));

    [Fact]
    public void ItsStepsGrowFromTheFinePartOutToTheMapsEdge()
    {
        var xs = PeakMesh.Steps(PeakMesh.FineAcross, PeakMesh.Across);
        Assert.Equal(PeakMesh.Across.From, xs[0]);
        Assert.Equal(PeakMesh.Across.To, xs[^1]);
        var steps = xs.Zip(xs.Skip(1), (a, b) => b - a).ToArray();
        Assert.All(steps, step => Assert.InRange(step, 0.01, PeakMesh.Coarse + 1e-9));
        Assert.Contains(PeakMesh.FineAcross.From, xs);
        Assert.Contains(PeakMesh.FineAcross.To, xs);
        var fine = xs.Zip(xs.Skip(1)).Where(pair => pair.First >= PeakMesh.FineAcross.From && pair.Second <= PeakMesh.FineAcross.To);
        Assert.All(fine, pair => Assert.Equal(PeakMesh.Fine, pair.Second - pair.First, 6));
    }

    [Fact]
    public void ItsChunksAreWholeAndEachLevelIsCoarserThanTheLast()
    {
        var watch = Stopwatch.StartNew();
        var chunks = Chunks.Value;
        output.WriteLine($"{chunks.Count} chunks, {chunks.Sum(c => c.Count)} points, {chunks.Sum(c => c.Triangles[0].Length / 3)} triangles at the finest, {chunks.Sum(c => c.Triangles[^1].Length / 3)} at the coarsest, in {watch.ElapsedMilliseconds} ms");
        Assert.InRange(chunks.Count, 20, 200);
        foreach (var chunk in chunks)
        {
            Assert.All(chunk.Points, value => Assert.True(float.IsFinite(value)));
            Assert.All(chunk.Normals, value => Assert.True(float.IsFinite(value)));
            Assert.Equal(PeakMesh.Levels, chunk.Triangles.Length);
            for (var level = 0; level < chunk.Triangles.Length; level++)
            {
                var triangles = chunk.Triangles[level];
                Assert.Equal(0, triangles.Length % 3);
                Assert.All(triangles, index => Assert.InRange(index, 0, chunk.Count - 1));
                if (level > 0)
                {
                    Assert.True(triangles.Length <= chunk.Triangles[level - 1].Length);
                    Assert.True(chunk.Errors[level] > chunk.Errors[level - 1]);
                }
            }
        }
    }

    [Fact]
    public void ItFacesUpAndSinksUnderTheGameGround()
    {
        foreach (var chunk in Chunks.Value)
        {
            var triangles = chunk.Triangles[0];
            for (var t = 0; t < triangles.Length; t += 3)
            {
                var (a, b, c) = (triangles[t], triangles[t + 1], triangles[t + 2]);
                // Godot's front faces wind clockwise as seen from in front: the ground's from above.
                var (ax, az) = (chunk.Points[a * 3], chunk.Points[a * 3 + 2]);
                var (bx, bz) = (chunk.Points[b * 3], chunk.Points[b * 3 + 2]);
                var (cx, cz) = (chunk.Points[c * 3], chunk.Points[c * 3 + 2]);
                var turn = (bx - ax) * (cz - az) - (bz - az) * (cx - ax);
                // A skirt's triangle stands on its edge; the ground's turn one way.
                Assert.True(turn >= -1e-3, $"a triangle facing down at {ax}, {az}");
            }
            for (var p = 0; p < chunk.Count; p++)
            {
                var (x, y, z) = (chunk.Points[p * 3], chunk.Points[p * 3 + 1], chunk.Points[p * 3 + 2]);
                var ground = Mountains.Glacier(-z) + Mountains.Walled.Sides(x, -z);
                var skirt = p >= chunk.Skirt;
                if (Mountains.Fit.OutsideGround(x, -z) < -30 && Mountains.Fit.OutsideIce(x, -z) < 0)
                {
                    // Over the ice it's out of sight under the game's ground,
                    Assert.True(y < ground - 30, $"the walls' mesh stands out of the ice at {x}, {-z}");
                }
                else if (Mountains.Fit.OutsideGround(x, -z) < 0 && Mountains.Fit.OutsideIce(x, -z) > 9 && !skirt)
                {
                    // and over the walls a hair over it.
                    Assert.InRange(y - ground, 1.5, 2.5);
                }
            }
        }
    }
    [Fact]
    public void GodotsLevelsOfDetailLeaveFewTrianglesInViewFromEveryPlace()
    {
        // Godot's choice (RendererSceneCull): the coarsest level whose error, over the distance to
        // the chunk's box, stays under the threshold's pixels across the screen. 4 pixels of the
        // laptop's 1920, the camera's 70 degrees high on 16:9 (2 tan(fovx / 2) = 2.489).
        const double threshold = 4.0 / 1920 * 2.489;
        const double budget = 100_000;
        var chunks = Chunks.Value;
        var boxes = chunks.Select(Box).ToArray();
        var terrain = TodaysIcefall.Place.Terrain;
        foreach (var place in Places.All)
        {
            var spot = Mountains.Trail.Place(terrain.Point(place.Along));
            var (x, y, z) = (spot.X, spot.Y + 1.6, spot.Z);
            var (lookX, lookZ) = (-Math.Sin(place.Yaw), -Math.Cos(place.Yaw));
            var inView = 0;
            for (var c = 0; c < chunks.Count; c++)
            {
                var (low, high) = boxes[c];
                var (midX, midZ) = ((low.X + high.X) / 2 - x, (low.Z + high.Z) / 2 - z);
                var distance = Math.Sqrt(Square(Outside(x, low.X, high.X)) + Square(Outside(y, low.Y, high.Y)) + Square(Outside(z, low.Z, high.Z)));
                // In view, or near enough: the box's middle within 70 degrees of the look.
                if (distance > 0 && (midX * lookX + midZ * lookZ) / Math.Sqrt(midX * midX + midZ * midZ) < Math.Cos(70 * Math.PI / 180))
                {
                    continue;
                }
                var level = 0;
                while (level + 1 < PeakMesh.Levels && chunks[c].Triangles[level + 1].Length > 0
                    && chunks[c].Errors[level + 1] * PeakMesh.LodBias < threshold * distance)
                {
                    level++;
                }
                inView += chunks[c].Triangles[level].Length / 3;
            }
            output.WriteLine($"{place.Name,-20} {inView,7} triangles in view");
            Assert.True(inView < budget, $"{inView} of the peaks' triangles in view at {place.Name}");
        }
    }

    private static ((double X, double Y, double Z) Low, (double X, double Y, double Z) High) Box(PeakMesh.Chunk chunk)
    {
        var (low, high) = ((X: double.MaxValue, Y: double.MaxValue, Z: double.MaxValue), (X: double.MinValue, Y: double.MinValue, Z: double.MinValue));
        for (var p = 0; p < chunk.Count; p++)
        {
            var (x, y, z) = (chunk.Points[p * 3], chunk.Points[p * 3 + 1], chunk.Points[p * 3 + 2]);
            low = (Math.Min(low.X, x), Math.Min(low.Y, y), Math.Min(low.Z, z));
            high = (Math.Max(high.X, x), Math.Max(high.Y, y), Math.Max(high.Z, z));
        }
        return (low, high);
    }

    private static double Outside(double value, double low, double high) => Math.Max(0, Math.Max(low - value, value - high));

    private static double Square(double value) => value * value;
}

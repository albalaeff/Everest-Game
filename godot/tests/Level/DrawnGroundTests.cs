using Everest.Core.Level;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>The ground as it's drawn (<see cref="DrawnGround"/>): today's `glacier-ground.test.ts`,
/// against every triangle the ground's meshes hand the graphics card.</summary>
public class DrawnGroundTests
{
    private static readonly Icefall Place = TodaysIcefall.Place;

    /// <summary>Every triangle the ground's pieces draw, its three corners in the world, in turn.</summary>
    private static readonly double[] Corners = [.. Place.Ground.Pieces.SelectMany(piece =>
        piece.Indices().SelectMany(corner => new double[]
        {
            piece.Sheet.Positions[3 * corner], piece.Sheet.Positions[3 * corner + 1], piece.Sheet.Positions[3 * corner + 2],
        }))];

    /// <summary>The top of the triangles drawn over a point, looked for through all of them: −∞ if
    /// none is.</summary>
    private static double DrawnTop(double x, double z)
    {
        var top = double.NegativeInfinity;
        for (var at = 0; at < Corners.Length; at += 9)
        {
            var (ax, az, bx, bz, cx, cz) = (Corners[at], Corners[at + 2], Corners[at + 3], Corners[at + 5], Corners[at + 6], Corners[at + 8]);
            if ((x < ax && x < bx && x < cx) || (x > ax && x > bx && x > cx)
                || (z < az && z < bz && z < cz) || (z > az && z > bz && z > cz))
            {
                continue;
            }
            var area = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
            if (Math.Abs(area) < 1e-9)
            {
                continue;
            }
            var u = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / area;
            var v = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / area;
            var w = 1 - u - v;
            if (u >= -1e-7 && v >= -1e-7 && w >= -1e-7)
            {
                top = Math.Max(top, u * Corners[at + 1] + v * Corners[at + 4] + w * Corners[at + 7]);
            }
        }
        return top;
    }

    [Fact]
    public void ItIsAsHighAsTheTrianglesItsMeshesDrawOverAPointWhereverItIs()
    {
        // Today's own scatter of points, its doubles rounded as JavaScript rounds them.
        var seed = 12345.0;
        double Random()
        {
            seed = (seed * 1103515245 + 12345) % 2147483648;
            return seed / 2147483648;
        }
        var end = Place.Terrain.Points[^1].X;
        // Beside the Block's wall, where the shape's own height was 2.5 m under the drawn ice.
        var points = new List<(double X, double Z)>();
        foreach (var side in new[] { 3, 3.5, 4 })
        {
            points.Add((Place.Trail.Aside(32.75) + side, -32.75));
        }
        for (var count = 0; count < 160; count++)
        {
            var up = -20 + Random() * (end + 40);
            var side = (Random() - 0.5) * 2 * (Random() < 0.7 ? 14 : 160);
            points.Add((Place.Trail.Aside(Math.Min(Math.Max(up, 0), end)) + side, -up));
        }
        var over = 0;
        foreach (var (x, z) in points)
        {
            var top = DrawnTop(x, z);
            var height = Place.Ground.Drawn.HeightAt(x, z);
            if (double.IsFinite(top))
            {
                over++;
                Assert.Equal(top, height, 5e-7);
            }
            else
            {
                Assert.Equal(double.NegativeInfinity, height);
            }
        }
        Assert.True(over > 150);
    }

    [Fact]
    public void ItsPiecesCoverEverySheetRowByRowWithNoGapAndNoOverlap()
    {
        foreach (var sheet in Place.Ground.Drawn.Sheets)
        {
            var pieces = Place.Ground.Pieces.Where(piece => piece.Sheet == sheet).ToList();
            Assert.Equal(0, pieces[0].From);
            Assert.Equal(sheet.Rows - 1, pieces[^1].To);
            for (var at = 1; at < pieces.Count; at++)
            {
                Assert.Equal(pieces[at - 1].To, pieces[at].From);
            }
        }
        Assert.Equal(Place.Ground.Pieces.Sum(piece => piece.Triangles), Place.Ground.Triangles);
    }
}

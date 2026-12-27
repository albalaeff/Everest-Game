using System.Text.Json;
using Everest.Core.Level;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Level;

/// <summary>The Icefall's place gives today's numbers (<c>level.json</c>): the glacier's shape, the
/// camps' pitches, the towers and their shapes, the ground's sheets and the ground as drawn.</summary>
public class IcefallTodayTests(ITestOutputHelper output)
{
    private static Icefall Place => TodaysIcefall.Place;

    private static JsonElement Json => Recorded.Json;

    [Fact]
    public void ItIsBuiltInAFewSeconds()
    {
        output.WriteLine($"built in {TodaysIcefall.Took.TotalMilliseconds:F0} ms");
        // The other tests run beside it, and one hosted machine is nearly twice as slow as the next: 36 s has been seen there.
        Assert.True(TodaysIcefall.Took < TimeSpan.FromSeconds(60));
    }

    [Fact]
    public void ItHangsTheGroundOnTodaysRows()
    {
        var shape = Json.GetProperty("shape");
        Assert.Equal(shape.GetProperty("span").GetDouble(), Place.Terrain.Points[^1].X);
        Assert.Equal(shape.GetProperty("length").GetDouble(), Place.Terrain.Length, 9);
        Assert.Equal(shape.GetProperty("rows").GetInt32(), Place.Shape.Rows.Count);
        foreach (var sample in shape.GetProperty("sampled").EnumerateArray())
        {
            var row = Place.Shape.Rows[sample[0].GetInt32()];
            var what = $"row {sample[0]}";
            Recorded.Same(sample[1], row.Along, $"{what}: along");
            Recorded.Same(sample[2], row.X, $"{what}: x");
            Recorded.Same(sample[3], row.Y, $"{what}: y");
            Assert.Equal(sample[4].GetInt32() == 1, row.Steep);
            Recorded.Same(sample[5], row.Wall, $"{what}: wall");
            Recorded.Same(sample[6], row.Relief, $"{what}: relief");
            Assert.Equal(sample[7].GetInt32(), row.Feature);
        }
    }

    [Fact]
    public void ItCarriesTheLineAcrossTheTrailAsToday()
    {
        var shape = Json.GetProperty("shape");
        var sides = shape.GetProperty("sides").EnumerateArray().Select(side => side.GetDouble()).ToArray();
        foreach (var sample in shape.GetProperty("across").EnumerateArray())
        {
            var row = Place.Shape.Rows[sample[0].GetInt32()];
            var today = sample[1];
            for (var at = 0; at < sides.Length; at++)
            {
                var point = Place.Shape.Across(row, sides[at]);
                var what = $"row {sample[0]}, {sides[at]} m aside";
                Recorded.Same(today[at][0], point.X, $"{what}: x");
                Recorded.Same(today[at][1], point.Y, $"{what}: y");
                Recorded.Same(today[at][2], point.Z, $"{what}: z");
                Recorded.Same(today[at][3], point.Depth, $"{what}: depth");
                Recorded.Same(today[at][4], Place.Shape.Kind(row, sides[at]), $"{what}: kind");
            }
        }
    }

    [Fact]
    public void ItIsTodaysGlacierOffTheTrail()
    {
        var shape = Place.Shape;
        foreach (var sample in Json.GetProperty("shape").GetProperty("points").EnumerateArray())
        {
            var (x, z) = (sample[0].GetDouble(), sample[1].GetDouble());
            var upValley = -z;
            var what = $"({x}, {z})";
            var floor = shape.Floor(x, z);
            Recorded.Same(sample[2], floor.Y, $"{what}: the floor");
            Recorded.Same(sample[3], floor.Depth, $"{what}: its depth");
            Recorded.Same(sample[4], shape.HeightAt(x, z), $"{what}: the height");
            Assert.True(sample[5].GetInt32() == 1 == shape.Crevassed(x, z, 0), $"{what}: crevassed");
            Assert.True(sample[6].GetInt32() == 1 == shape.Crevassed(x, z, 3), $"{what}: crevassed within 3 m");
            Assert.True(sample[7].GetInt32() == 1 == shape.Crossed(x, z, 1), $"{what}: crossed");
            Assert.True(sample[8].GetInt32() == 1 == shape.Open(x, z, 2), $"{what}: open");
            var slab = shape.SlabAt(x, z);
            Recorded.Same(sample[9], slab.Below, $"{what}: the slab below");
            Recorded.Same(sample[10], slab.Above, $"{what}: and above");
            Recorded.Same(sample[11], shape.Rubble(upValley, x), $"{what}: rubble");
            Recorded.Same(sample[12], shape.Bare(upValley, x), $"{what}: bare");
            Recorded.Same(sample[13], shape.Towers(upValley), $"{what}: towers");
            Recorded.Same(sample[14], shape.SurfaceAt(upValley), $"{what}: surface");
            Recorded.Same(sample[15], shape.BaseAt(upValley), $"{what}: base");
            Recorded.Same(sample[16], shape.Beyond(x, z), $"{what}: beyond");
        }
    }

    [Fact]
    public void ItPitchesTodaysTents()
    {
        var pitch = Json.GetProperty("pitch");
        void SameSpot(JsonElement today, Spot here, string what)
        {
            Recorded.Same(today[0], here.X, $"{what} x");
            Recorded.Same(today[1], here.Y, $"{what} y");
            Recorded.Same(today[2], here.Z, $"{what} z");
        }
        var tents = pitch.GetProperty("tents");
        Assert.Equal(tents.GetArrayLength(), Place.Pitch.Tents.Count);
        for (var at = 0; at < Place.Pitch.Tents.Count; at++)
        {
            var (today, here) = (tents[at], Place.Pitch.Tents[at]);
            Assert.Equal(today[0].GetString(), here.Camp);
            Assert.Equal(today[1].GetInt32(), here.Index);
            Assert.Equal(today[2].GetDouble(), here.Door);
            SameSpot(today[3], here.Trail, $"tent {at}'s trail");
            SameSpot(today[4], here.At, $"tent {at}");
            Recorded.Same(today[5], here.Heading, $"tent {at}'s heading");
            Assert.Equal(today[6].GetInt32() == 1, here.Rubble);
        }
        var dome = pitch.GetProperty("bigDome");
        Assert.NotNull(Place.Pitch.Dome);
        SameSpot(dome[0], Place.Pitch.Dome!.At, "the dome");
        Recorded.Same(dome[1], Place.Pitch.Dome.Heading, "the dome's heading");
        var far = pitch.GetProperty("far");
        Assert.Equal(far.GetArrayLength(), Place.Pitch.Far.Count);
        for (var at = 0; at < Place.Pitch.Far.Count; at++)
        {
            var (today, here) = (far[at], Place.Pitch.Far[at]);
            SameSpot(today[0], here.At, $"far tent {at}");
            Recorded.Same(today[1], here.Heading, $"far tent {at}'s heading");
            Assert.Equal(today[2].GetInt32(), here.Colour);
            Assert.Equal(today[3].GetInt32() == 1, here.Lit);
            Assert.Equal(today[4].GetInt32() == 1, here.Big);
        }
        var pads = pitch.GetProperty("pads");
        Assert.Equal(pads.GetArrayLength(), Place.Pitch.Pads.Count);
        for (var at = 0; at < Place.Pitch.Pads.Count; at++)
        {
            var (today, here) = (pads[at], Place.Pitch.Pads[at]);
            Recorded.Same(today[0], here.X, $"pad {at} x");
            Recorded.Same(today[1], here.Z, $"pad {at} z");
            Recorded.Same(today[2], here.Heading, $"pad {at} heading");
            Recorded.Same(today[3], here.Long, $"pad {at} long");
            Recorded.Same(today[4], here.Wide, $"pad {at} wide");
            Recorded.Same(today[5], here.Y, $"pad {at} y");
        }
    }

    [Fact]
    public void ItStandsTodaysTowers()
    {
        var seracs = Json.GetProperty("seracs");
        var all = seracs.GetProperty("all");
        Assert.Equal(all.GetArrayLength(), Place.Seracs.Count);
        for (var at = 0; at < Place.Seracs.Count; at++)
        {
            var (today, here) = (all[at], Place.Seracs[at]);
            var what = $"tower {at}";
            Recorded.Same(today[0], here.X, $"{what} x");
            Recorded.Same(today[1], here.Y, $"{what} y");
            Recorded.Same(today[2], here.Z, $"{what} z");
            Recorded.Same(today[3], here.Width, $"{what} width");
            Recorded.Same(today[4], here.Height, $"{what} height");
            Recorded.Same(today[5], here.Depth, $"{what} depth");
            Recorded.Same(today[6], here.Turn, $"{what} turn");
            Recorded.Same(today[7], here.Lean, $"{what} lean");
            Assert.Equal(today[8].GetInt32(), here.Shape);
            Assert.Equal(today[9].GetInt32() == 1, here.Near);
        }
        var matrices = seracs.GetProperty("matrices");
        for (var at = 0; at < matrices.GetArrayLength(); at++)
        {
            var matrix = Place.Seracs[at].Matrix();
            for (var item = 0; item < 12; item++)
            {
                Recorded.Same(matrices[at][item].GetDouble(), matrix[item], $"tower {at}'s matrix [{item}]", 1e-8);
            }
        }
    }

    [Theory]
    [InlineData("fine")]
    [InlineData("coarse")]
    public void ItCutsTodaysShapesOfIce(string detail)
    {
        var shapes = SeracField.Shapes(Icefall.Seed, detail == "fine" ? SeracField.Fine : SeracField.Coarse);
        var recorded = Json.GetProperty("seracs").GetProperty(detail);
        for (var at = 0; at < SeracField.ShapeCount; at++)
        {
            var (today, here) = (recorded[at], shapes[at]);
            var what = $"{detail} shape {at}";
            Assert.Equal(today.GetProperty("points").GetInt32(), here.Points);
            Assert.Equal(today.GetProperty("triangles").GetInt32(), here.Triangles);
            var corners = today.GetProperty("corners").EnumerateArray().Select(corner => corner.GetInt32()).ToArray();
            Assert.Equal(corners, here.Indices.Take(corners.Length).ToArray());
            var weighed = 0.0;
            for (var corner = 0; corner < here.Indices.Length; corner++)
            {
                weighed += here.Indices[corner] * (corner % 13 + 1);
            }
            Assert.Equal(today.GetProperty("weighed").GetDouble(), weighed);
            foreach (var point in today.GetProperty("every").EnumerateArray())
            {
                var index = point[0].GetInt32();
                for (var item = 0; item < 3; item++)
                {
                    Recorded.Same(point[1 + item], here.Positions[3 * index + item], $"{what} point {index} [{item}]");
                    Recorded.Same(point[4 + item], here.Normals[3 * index + item], $"{what} normal {index} [{item}]");
                }
                Recorded.Same(point[7], here.Open[index], $"{what} sky {index}");
            }
        }
    }

    [Fact]
    public void ItKeepsTheSkyOffTheGroundRoundTheTowersAsToday()
    {
        var sky = new SkyShare(Place.Seracs);
        foreach (var sample in Json.GetProperty("seracs").GetProperty("under").EnumerateArray())
        {
            Recorded.Same(sample[2], sky.Under(sample[0].GetDouble(), sample[1].GetDouble()), $"the sky at ({sample[0]}, {sample[1]})");
        }
    }

    [Fact]
    public void ItCutsTodaysSheets()
    {
        var sheets = Json.GetProperty("sheets");
        var drawn = Place.Ground.Drawn;
        var sky = new SkyShare(Place.Seracs);
        Assert.Equal(sheets.GetArrayLength(), drawn.Sheets.Count);
        for (var at = 0; at < drawn.Sheets.Count; at++)
        {
            var (today, sheet) = (sheets[at], drawn.Sheets[at]);
            Assert.Equal(today.GetProperty("rows").GetInt32(), sheet.Rows);
            Assert.Equal(today.GetProperty("columns").GetInt32(), sheet.Columns);
            var normals = GlacierGround.Normals(sheet);
            var open = sky.Over(sheet.Positions, sheet.Rows, sheet.Columns);
            foreach (var point in today.GetProperty("every").EnumerateArray())
            {
                var index = point[0].GetInt32();
                var what = $"sheet {at} point {index}";
                Recorded.Same(point[1], sheet.Positions[3 * index], $"{what} x", 1e-6);
                Recorded.Same(point[2], sheet.Positions[3 * index + 1], $"{what} y", 1e-6);
                Recorded.Same(point[3], sheet.Positions[3 * index + 2], $"{what} z", 1e-6);
                Recorded.Same(point[4], sheet.Depths[index], $"{what} depth", 1e-6);
                Recorded.Same(point[5], sheet.Kinds[index], $"{what} kind", 1e-6);
                Recorded.Same(point[6], sheet.Stones[index], $"{what} stone", 1e-6);
                Recorded.Same(point[7], sheet.Sides[index], $"{what} side", 1e-6);
                Recorded.Same(point[8], sheet.Sunk[index], $"{what} sunk", 1e-6);
                Recorded.Same(point[9], normals[3 * index], $"{what} normal x", 1e-6);
                Recorded.Same(point[10], normals[3 * index + 1], $"{what} normal y", 1e-6);
                Recorded.Same(point[11], normals[3 * index + 2], $"{what} normal z", 1e-6);
                Recorded.Same(point[12], open[index], $"{what} sky", 1e-6);
            }
            var sums = today.GetProperty("sums");
            float[][] all = [sheet.Positions, sheet.Depths, sheet.Kinds, sheet.Stones, sheet.Sides, sheet.Sunk, normals, open];
            string[] names = ["positions", "depths", "kinds", "stones", "sides", "sunk", "normals", "sky"];
            for (var item = 0; item < all.Length; item++)
            {
                // Summed with weights, and checked against the sum's size: a sum of numbers either side of
                // nought keeps no more of each than its last few figures.
                var (total, size) = (0.0, 0.0);
                for (var index = 0; index < all[item].Length; index++)
                {
                    total += (double)all[item][index] * (index % 7 + 1);
                    size += Math.Abs((double)all[item][index]) * (index % 7 + 1);
                }
                var summed = sums[item].GetDouble();
                Assert.True(
                    Math.Abs(summed - total) <= 1e-8 * size + 1e-9,
                    $"sheet {at}'s {names[item]}, summed: today {summed:R}, here {total:R}, of {size:R}");
            }
        }
    }

    [Fact]
    public void ItDrawsTheGroundAtTodaysHeights()
    {
        foreach (var sample in Json.GetProperty("drawn").EnumerateArray())
        {
            var height = Place.Ground.Drawn.HeightAt(sample[0].GetDouble(), sample[1].GetDouble());
            var what = $"drawn at ({sample[0]}, {sample[1]})";
            // JSON writes no infinity: off every sheet, today's −∞ is written null.
            if (sample[2].ValueKind == JsonValueKind.Null)
            {
                Assert.True(double.IsNegativeInfinity(height), $"{what}: here {height}");
                continue;
            }
            Recorded.Same(sample[2], height, what, 1e-7);
        }
        var sides = Json.GetProperty("groundSides").EnumerateArray().Select(side => side.GetDouble()).ToArray();
        Assert.Equal(sides.Length, GlacierGround.Sides().Count);
        for (var at = 0; at < sides.Length; at++)
        {
            Recorded.Same(sides[at], GlacierGround.Sides()[at], $"corridor column {at}");
        }
    }
}

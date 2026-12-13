using System.Diagnostics;
using System.Text.Json;
using Everest.Core.Climbers;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Climbers;

public class ClimberBodyTests(ITestOutputHelper output)
{
    /// <summary>A geometry's counts, sums and box as today's game recorded them: the same, to
    /// <paramref name="share"/> of each (a sculpt's points can fall a hair differently either side of
    /// a cell's edge, with the two engines' own sines and roots).</summary>
    private static void Same(JsonElement expected, Geometry actual, double share, string what, bool exactCounts = false)
    {
        var points = expected.GetProperty("points").GetInt32();
        var triangles = expected.GetProperty("triangles").GetInt32();
        if (exactCounts)
        {
            Assert.Equal(points, actual.Count);
            Assert.Equal(triangles, actual.Triangles);
        }
        else
        {
            Today.Near(points, actual.Count, Math.Max(2, points * share), $"{what}: points");
            Today.Near(triangles, actual.Triangles, Math.Max(4, triangles * share), $"{what}: triangles");
        }
        Today.Near(Today.V(expected.GetProperty("min")), actual.Bounds().Min, 0.002, $"{what}: lowest corner");
        Today.Near(Today.V(expected.GetProperty("max")), actual.Bounds().Max, 0.002, $"{what}: highest corner");
        foreach (var name in actual.Names)
        {
            Assert.True(expected.TryGetProperty(name, out var sums), $"{what}: today's has no {name}");
            var channel = actual[name];
            Assert.Equal(sums.GetArrayLength(), channel.Size);
            for (var item = 0; item < channel.Size; item++)
            {
                var total = 0.0;
                for (var point = 0; point < channel.Count; point++)
                {
                    total += channel[point, item];
                }
                var today = sums[item].GetDouble();
                // A sum of the bones' numbers or the stuffs' moves by whole numbers where one point
                // goes to another bone: weigh it against the points.
                Today.Near(today, total, Math.Max(Math.Abs(today) * share, share * channel.Count * 0.5 + 1e-3), $"{what}: {name}[{item}]");
            }
        }
        Assert.Equal(expected.EnumerateObject().Count(property => property.Name is not ("points" or "triangles" or "min" or "max" or "role")), actual.Names.Count);
    }

    [Fact]
    public void TheGearReadsAsToday()
    {
        foreach (var piece in GearModels.Pieces)
        {
            var parts = Today.Gear.Piece(piece);
            var recorded = Today.Json.GetProperty("gear").GetProperty(piece);
            Assert.Equal(recorded.GetArrayLength(), parts.Count);
            for (var part = 0; part < parts.Count; part++)
            {
                Assert.Equal(recorded[part].GetProperty("role").GetString(), parts[part].Role);
                Same(recorded[part], parts[part].Geometry, 1e-6, $"{piece}'s {parts[part].Role}", exactCounts: true);
            }
        }
    }

    [Fact]
    public void TheGarmentsAndHeadsReadAsToday()
    {
        Same(Today.Json.GetProperty("garments"), GarmentModels.Parse(Today.Bytes("garments/garments.bin")), 1e-6, "garments", exactCounts: true);
        foreach (var name in new[] { HeadModel.Pemba, HeadModel.Climber })
        {
            Same(Today.Json.GetProperty("heads").GetProperty(name), HeadModel.Parse(Today.Bytes($"heads/{name}.bin")), 1e-5, name, exactCounts: true);
        }
    }

    [Fact]
    public void ASmallSculptMeshesPointForPoint()
    {
        var small = new Sculpt();
        small
            .Part("arm", 0.02)
            .Ball(new V3(0, 0.1, 0), 0.05, new Look(0xc8321f, Kind.Nylon), 0)
            .Cone(new V3(0, 0.1, 0), new V3(0.02, -0.12, 0.01), 0.045, 0.035, new Look(0xc8321f, Kind.Nylon), [(0, 0.6), (1, 0.4)]);
        small.Part("cuff", 0.01).Cylinder(new V3(0.02, -0.1, 0.01), new V3(0.022, -0.15, 0.012), 0.04, 0.038, 0.006, new Look(0x23242a, Kind.Softshell), 1);
        small.Part("strap").Band("arm", 0.004, [new Slab(new V3(0, 0.02, 0), new V3(0, 1, 0), 0.012)], new Look(0x16171c, Kind.Webbing), 0);
        small.Join("arm", "cuff", new V3(0.02, -0.11, 0.01), 0.05, 0.02);
        var mesh = small.Mesh(0.01).Geometry;
        var recorded = Today.Json.GetProperty("small");
        Same(recorded.GetProperty("sums"), mesh, 1e-4, "the small sculpt", exactCounts: true);
        var position = mesh[Geometry.Position];
        foreach (var point in recorded.GetProperty("points").EnumerateArray())
        {
            var index = point[0].GetInt32();
            Today.Near(new V3(point[1].GetDouble(), point[2].GetDouble(), point[3].GetDouble()), position.Vector(index), 1e-6, $"point {index}");
        }
    }

    [Fact]
    public void TheFiguresAreSculptedAsToday()
    {
        HeadFit Fit(string name) => HeadModel.Fits[name == "sherpa" ? HeadModel.Pemba : HeadModel.Climber];
        Outfit OutfitOf(string name) => name.StartsWith("sherpa", StringComparison.Ordinal) ? ClimberBody.Sherpa : ClimberBody.Player;
        foreach (var body in Today.Json.GetProperty("bodies").EnumerateArray())
        {
            var name = body.GetProperty("name").GetString()!;
            var detail = body.GetProperty("detail").GetString() == "near" ? Detail.Near : Detail.Far;
            var own = body.GetProperty("own").GetBoolean();
            var clock = Stopwatch.StartNew();
            var built = name.EndsWith("-sculpted", StringComparison.Ordinal)
                ? new ClimberBody(OutfitOf(name)).Build(detail)
                : new ClimberBody(OutfitOf(name), Fit(name), Today.Gear, true).Build(detail, own);
            output.WriteLine($"{name} {detail}{(own ? " own" : "")}: {built.Triangles} triangles in {clock.ElapsedMilliseconds} ms (today {(body.TryGetProperty("milliseconds", out var ms) ? ms.GetInt32() : 0)} ms)");
            Today.Near(body.GetProperty("triangles").GetInt32(), built.Triangles, body.GetProperty("triangles").GetInt32() * 0.002 + 4, $"{name} {detail}: triangles");
            Same(body.GetProperty("body"), built.Body, 0.004, $"{name} {detail}");
            if (body.TryGetProperty("head", out var head) && head.ValueKind != JsonValueKind.Null)
            {
                Same(head, built.Head!, 0.004, $"{name}'s own head");
            }
            if (body.TryGetProperty("axe", out var axe) && axe.ValueKind != JsonValueKind.Null)
            {
                Same(axe, built.Axe!, 1e-4, $"{name}'s axe", exactCounts: true);
            }
        }
    }
}

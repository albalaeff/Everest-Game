using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Kit;

/// <summary>What today's 3D game makes of the route's kit (<c>kit.json</c>, recorded by
/// <c>godot/tools/rope-fixtures.ts</c>): the anchors, the ladders and the hardware, for the port to
/// be checked against.</summary>
internal static class KitRecorded
{
    private static readonly Lazy<JsonElement> File = new(() =>
        JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine(Here(), "kit.json"))).RootElement);

    public static JsonElement Json => File.Value;

    public static V3 V(JsonElement element) => new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble());

    /// <summary>A geometry the same as today's: as many points, the same triangles, each channel
    /// within <paramref name="within"/> (places in metres, normals and colours as they are).</summary>
    public static void Same(JsonElement expected, Geometry actual, string what, double within = 2e-7)
    {
        if (expected.TryGetProperty("indexSum", out _))
        {
            Sums(expected, actual, what, within);
            return;
        }
        foreach (var channel in expected.EnumerateObject())
        {
            if (channel.Name == "index")
            {
                if (channel.Value.ValueKind == JsonValueKind.Null)
                {
                    Assert.Null(actual.Index);
                }
                else
                {
                    Assert.Equal(channel.Value.EnumerateArray().Select(index => index.GetInt32()), actual.Index!);
                }
                continue;
            }
            var data = actual[channel.Name].Data;
            Assert.True(channel.Value.GetArrayLength() == data.Length, $"{what} {channel.Name}: today {channel.Value.GetArrayLength()} numbers, here {data.Length}");
            var tolerance = channel.Name == "normal" ? Math.Max(within * 20, 1e-5) : within;
            var index = 0;
            foreach (var value in channel.Value.EnumerateArray())
            {
                var off = Math.Abs(value.GetDouble() - data[index]);
                Assert.True(off <= tolerance, $"{what} {channel.Name}[{index}]: today {value.GetDouble():R}, here {data[index]:R}");
                index += 1;
            }
        }
        Assert.Equal(expected.EnumerateObject().Count(), actual.Names.Count + (expected.TryGetProperty("index", out _) ? 1 : 0));
    }

    /// <summary>A geometry today's only by its sums: as many points and indices, each channel's
    /// numbers adding up the same, the triangles' indices weighted by place the same; and, where
    /// today's kept every so many points whole, those within <paramref name="within"/>.</summary>
    private static void Sums(JsonElement expected, Geometry actual, string what, double within)
    {
        var points = expected.GetProperty("points").GetInt32();
        Assert.Equal(points, actual.Count);
        Assert.Equal(expected.GetProperty("indices").GetInt32(), actual.Index?.Length ?? 0);
        var indexSum = 0L;
        for (var at = 0; actual.Index is not null && at < actual.Index.Length; at += 1)
        {
            indexSum += (long)actual.Index[at] * (at % 7 + 1);
        }
        Assert.Equal(expected.GetProperty("indexSum").GetInt64(), indexSum);
        foreach (var channel in expected.EnumerateObject().Where(channel => channel.Name is not ("points" or "indices" or "indexSum" or "sample")))
        {
            var data = actual[channel.Name].Data;
            var size = channel.Value.GetArrayLength();
            Assert.Equal(points * size, data.Length);
            var tolerance = points * (channel.Name == "normal" ? Math.Max(within * 20, 1e-5) : within * 5);
            for (var item = 0; item < size; item += 1)
            {
                var sum = 0.0;
                for (var at = item; at < data.Length; at += size)
                {
                    sum += data[at];
                }
                var today = channel.Value[item].GetDouble();
                Assert.True(Math.Abs(today - sum) <= tolerance, $"{what} {channel.Name}[{item}] sum: today {today:R}, here {sum:R}");
            }
        }
        if (!expected.TryGetProperty("sample", out var sample))
        {
            return;
        }
        var every = sample.GetProperty("every").GetInt32();
        foreach (var channel in sample.EnumerateObject().Where(channel => channel.Name != "every"))
        {
            var data = actual[channel.Name].Data;
            var size = data.Length / points;
            var tolerance = channel.Name == "normal" ? Math.Max(within * 20, 1e-5) : within;
            var index = 0;
            for (var point = 0; point < points; point += every)
            {
                for (var item = 0; item < size; item += 1)
                {
                    var today = channel.Value[index].GetDouble();
                    var here = data[point * size + item];
                    Assert.True(Math.Abs(today - here) <= tolerance, $"{what} {channel.Name} point {point}[{item}]: today {today:R}, here {here:R}");
                    index += 1;
                }
            }
            Assert.Equal(channel.Value.GetArrayLength(), index);
        }
    }

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

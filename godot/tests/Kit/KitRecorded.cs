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

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

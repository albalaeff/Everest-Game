using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Content;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Camps;

/// <summary>What today's 3D game makes of its camps (<c>camps.json</c>, recorded by
/// <c>godot/tools/camp-fixtures.ts</c>), and the comparisons the tests make with it.</summary>
internal static class Recorded
{
    private static readonly Lazy<JsonElement> File_ = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Here(), "camps.json"))).RootElement);

    public static JsonElement Json => File_.Value;

    /// <summary>The knowledge base's tents, as the game reads them.</summary>
    public static readonly TentSizes Sizes = new TentFacts(new KnowledgeBase(KnowledgeFiles.All)).Sizes;

    public static readonly TentForm Form = new(Sizes);

    public static readonly TentCloth Cloth = new(Form);

    /// <summary>The ground the fixtures stand their tents on: a slope with swells in it.</summary>
    public static double Ground(double x, double z) => 0.3 * Math.Sin(0.7 * x) + 0.2 * Math.Cos(0.5 * z) + 0.05 * x - 0.02 * z;

    public static V3 V(JsonElement element) => new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble());

    /// <summary>Within <paramref name="within"/> of a number today's game gave, kept to nine figures.</summary>
    public static void Near(double expected, double actual, double within, string what) =>
        Assert.True(Math.Abs(expected - actual) <= within + 5e-9 * Math.Abs(expected), $"{what}: today {expected}, here {actual}");

    public static void Near(V3 expected, V3 actual, double within, string what) =>
        Assert.True(expected.DistanceTo(actual) <= within + 5e-9 * expected.Length, $"{what}: today {expected}, here {actual}");

    public static void Near(JsonElement expected, V3 actual, double within, string what) => Near(V(expected), actual, within, what);

    /// <summary>A three.js matrix's sixteen numbers, column by column, as an affine.</summary>
    public static void Near(JsonElement expected, Affine actual, double within, string what)
    {
        double[] mine =
        [
            actual.Ax.X, actual.Ax.Y, actual.Ax.Z, 0,
            actual.Ay.X, actual.Ay.Y, actual.Ay.Z, 0,
            actual.Az.X, actual.Az.Y, actual.Az.Z, 0,
            actual.Origin.X, actual.Origin.Y, actual.Origin.Z, 1,
        ];
        for (var index = 0; index < 16; index++)
        {
            Near(expected[index].GetDouble(), mine[index], within, $"{what}[{index}]");
        }
    }

    /// <summary>A mesh the same as today's: as many points and triangles, the same corners, each
    /// channel's sums within <paramref name="within"/> a point, and its recorded points within
    /// <paramref name="within"/>.</summary>
    public static void Same(JsonElement expected, Geometry actual, string what, double within = 2e-6)
    {
        Assert.True(expected.GetProperty("count").GetInt32() == actual.Count, $"{what}: today {expected.GetProperty("count")} points, here {actual.Count}");
        Assert.True(expected.GetProperty("triangles").GetInt32() == actual.Triangles, $"{what}: today {expected.GetProperty("triangles")} triangles, here {actual.Triangles}");
        var index = expected.GetProperty("index");
        if (index.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(actual.Index);
        }
        else
        {
            Assert.True(actual.Index is not null, $"{what}: today indexed, here not");
            Assert.True(index.GetString() == Fnv(actual.Index!), $"{what}: the triangles' corners differ from today's");
        }
        foreach (var channel in expected.GetProperty("channels").EnumerateObject())
        {
            Assert.True(actual.Has(channel.Name), $"{what}: no {channel.Name} here");
            var mine = actual[channel.Name];
            var size = channel.Value.GetProperty("size").GetInt32();
            Assert.Equal(size, mine.Size);
            var sums = channel.Value.GetProperty("sum");
            var abs = channel.Value.GetProperty("abs");
            for (var part = 0; part < size; part++)
            {
                double sum = 0, absolute = 0;
                for (var point = 0; point < mine.Count; point++)
                {
                    sum += mine[point, part];
                    absolute += Math.Abs(mine[point, part]);
                }
                var slack = within * mine.Count + 1e-6 * Math.Abs(sums[part].GetDouble());
                Near(sums[part].GetDouble(), sum, slack, $"{what}: {channel.Name}[{part}]'s sum");
                Near(abs[part].GetDouble(), absolute, within * mine.Count + 1e-6 * Math.Abs(abs[part].GetDouble()), $"{what}: {channel.Name}[{part}]'s sum of sizes");
            }
            foreach (var picked in channel.Value.GetProperty("points").EnumerateArray())
            {
                var point = picked[0].GetInt32();
                for (var part = 0; part < size; part++)
                {
                    Near(picked[part + 1].GetDouble(), mine[point, part], within + 1e-6 * Math.Abs(picked[part + 1].GetDouble()), $"{what}: {channel.Name}[{part}] of point {point}");
                }
            }
        }
    }

    /// <summary>A 32-bit FNV-1a of whole numbers, as the fixtures tool hashes them.</summary>
    public static string Fnv(IEnumerable<int> values)
    {
        var hash = 0x811c9dc5u;
        foreach (var value in values)
        {
            var bits = (uint)value;
            for (var b = 0; b < 4; b++)
            {
                hash ^= bits & 0xff;
                hash *= 0x01000193u;
                bits >>= 8;
            }
        }
        return hash.ToString("x8");
    }

    public static string Fnv(IEnumerable<byte> values) => Fnv(values.Select(value => (int)value));

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Core.Climbers;
using Everest.Physics;
using Xunit;

namespace Everest.Tests.Ropes;

/// <summary>What today's 3D game makes of its ropes (<c>ropes.json</c>, recorded by
/// <c>godot/tools/rope-fixtures.ts</c>), for the port to be checked against.</summary>
internal static class Recorded
{
    private static readonly Lazy<JsonElement> File = new(() =>
        JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine(Here(), "ropes.json"))).RootElement);

    public static JsonElement Json => File.Value;

    public static V3 V(JsonElement element) => new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble());

    public static double[] Doubles(JsonElement element) => [.. element.EnumerateArray().Select(value => value.GetDouble())];

    public static IReadOnlyList<Pair> Line(JsonElement element) =>
        [.. element.EnumerateArray().Select(pair => new Pair(pair[0].GetDouble(), pair[1].GetDouble()))];

    /// <summary>Two 32-bit points the same, each within <paramref name="within"/> metres.</summary>
    public static double Worst(JsonElement expected, float[] actual)
    {
        Assert.Equal(expected.GetArrayLength(), actual.Length);
        var worst = 0.0;
        var index = 0;
        foreach (var value in expected.EnumerateArray())
        {
            worst = Math.Max(worst, Math.Abs(value.GetDouble() - actual[index]));
            index += 1;
        }
        return worst;
    }

    /// <summary>How many of two lists of 32-bit numbers differ: today's are written to nine
    /// digits, which is enough to give back each one exactly.</summary>
    public static int Differing(JsonElement expected, float[] actual)
    {
        Assert.Equal(expected.GetArrayLength(), actual.Length);
        var differing = 0;
        var index = 0;
        foreach (var value in expected.EnumerateArray())
        {
            differing += (float)value.GetDouble() == actual[index] ? 0 : 1;
            index += 1;
        }
        return differing;
    }

    /// <summary>Numbers worked out in 64 bits the same as today's, which are written to nine digits.</summary>
    public static void NineDigits(JsonElement expected, double[] actual, string what)
    {
        Assert.Equal(expected.GetArrayLength(), actual.Length);
        var index = 0;
        foreach (var value in expected.EnumerateArray())
        {
            var today = value.GetDouble();
            Assert.True(Math.Abs(today - actual[index]) <= Math.Abs(today) * 6e-9, $"{what}[{index}]: today {today:R}, here {actual[index]:R}");
            index += 1;
        }
    }

    public static void Near(double expected, double actual, double within, string what) =>
        Assert.True(Math.Abs(expected - actual) <= within, $"{what}: today {expected:R}, here {actual:R}");

    public static void Near(V3 expected, V3 actual, double within, string what) =>
        Assert.True(expected.DistanceTo(actual) <= within, $"{what}: today {expected}, here {actual}");

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

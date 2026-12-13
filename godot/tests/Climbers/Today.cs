using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

/// <summary>What today's 3D game makes of its climbers (<c>climbers.json</c>, recorded by
/// <c>godot/tools/climber-fixtures.ts</c>), and the climbers' files, for the port to be checked
/// against.</summary>
internal static class Today
{
    private static readonly Lazy<JsonElement> Recorded = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Here(), "climbers.json"))).RootElement);

    public static JsonElement Json => Recorded.Value;

    /// <summary>The Godot project's folder.</summary>
    public static string Project => Path.GetFullPath(Path.Combine(Here(), "..", ".."));

    /// <summary>A file of the climbers' (<c>godot/climbers/...</c>).</summary>
    public static byte[] Bytes(string path) => File.ReadAllBytes(Path.Combine(Project, "climbers", path));

    private static readonly Lazy<GearModels> Kit = new(() =>
        GearModels.Together([GearModels.Parse(Bytes("gear/gear.bin")), GearModels.Parse(Bytes("gear/pack.bin"))]));

    /// <summary>The real gear, both its files.</summary>
    public static GearModels Gear => Kit.Value;

    public static V3 V(JsonElement element) => new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble());

    public static Quat Q(JsonElement element) =>
        new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble(), element[3].GetDouble());

    public static double? Number(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetDouble();

    public static void Near(V3 expected, V3 actual, double within, string what)
    {
        Assert.True(expected.DistanceTo(actual) <= within, $"{what}: today {expected}, here {actual}");
    }

    public static void Near(double expected, double actual, double within, string what)
    {
        Assert.True(Math.Abs(expected - actual) <= within, $"{what}: today {expected}, here {actual}");
    }

    /// <summary>Two turns the same, either sign of the quaternion.</summary>
    public static void Near(Quat expected, Quat actual, double within, string what)
    {
        var dot = Math.Abs(expected.Dot(actual));
        Assert.True(1 - dot <= within, $"{what}: today {expected}, here {actual}");
    }

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

using System.Runtime.CompilerServices;
using System.Text.Json;
using Xunit;

namespace Everest.Tests.Level;

/// <summary>What today's 3D game makes of the Icefall's place (<c>level.json</c>, recorded by
/// <c>godot/tools/level-fixtures.ts</c>), for the port to be checked against.</summary>
internal static class Recorded
{
    private static readonly Lazy<JsonElement> Fixtures = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Here(), "level.json"))).RootElement);

    public static JsonElement Json => Fixtures.Value;

    /// <summary>A number today's game recorded to twelve figures, and this port's, the same to within a
    /// few billionths of it, or of a millimetre where it's near nought.</summary>
    public static void Same(JsonElement today, double here, string what, double within = 1e-9) =>
        Same(today.GetDouble(), here, what, within);

    public static void Same(double today, double here, string what, double within = 1e-9)
    {
        var allowed = Math.Max(Math.Abs(today) * within, within * 1e-3);
        Assert.True(Math.Abs(today - here) <= allowed, $"{what}: today {today:R}, here {here:R}");
    }

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}

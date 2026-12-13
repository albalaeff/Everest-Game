using System.Text.Json;
using Everest.Core.Level;
using Everest.Core.Peaks;

namespace Everest.Tests.Peaks;

/// <summary>The real mountains fitted round the game's glacier as the game fits them, read once for
/// all the tests: the survey in godot/terrain/, the valley's plan and the trail as the level lays
/// them, and the glacier's surface from the route's heights in godot/level/route.json.</summary>
internal static class Mountains
{
    /// <summary>The Icefall's foot, its lip and the route's end, in metres up the valley (the route's
    /// parts: the moraine ends at 20, the Western Cwm starts at 220.5).</summary>
    public const double Foot = 20;
    public const double Lip = 220.5;
    public const double Span = 281.25;

    public static Survey Survey { get; } = Survey.Read(Repository.Text("godot/terrain/survey.json"), Repository.Bytes("godot/terrain/survey.bin"));

    public static Valley Plan { get; } = new(Foot, Lip, Span, 451);

    public static Trail Trail { get; } = new(Span);

    public static GlacierProfile Glacier { get; } = Profile();

    public static PeakFit Fit { get; } = new(Survey, Plan, Trail, Lip, Span, Glacier.At);

    /// <summary>The valley with these walls, as the ground's meshes are cut from it.</summary>
    public static Valley Walled { get; } = new(Foot, Lip, Span, 451, Fit);

    /// <summary>Where the trail is across the valley, <paramref name="upValley"/> metres up it.</summary>
    public static double TrailX(double upValley) => Trail.Aside(upValley);

    private static GlacierProfile Profile()
    {
        using var route = JsonDocument.Parse(Repository.Text("godot/level/route.json"));
        var points = route.RootElement.GetProperty("points").EnumerateArray()
            .Select(point => (Up: -point[3].GetDouble(), Height: point[2].GetDouble()))
            .ToArray();
        return new GlacierProfile(points, PeakFit.Before, PeakFit.After);
    }
}

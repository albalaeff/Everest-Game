using Everest.Content;
using Everest.Core.Level;
using Everest.Core.Peaks;
using Everest.Tests.Level;

namespace Everest.Tests.Peaks;

/// <summary>The real mountains fitted round the game's glacier as the game fits them, read once for
/// all the tests: the survey in godot/terrain/, and the glacier's shape, its valley's plan and the
/// trail as the level lays them out (<see cref="TodaysIcefall"/>).</summary>
internal static class Mountains
{
    /// <summary>The Icefall's foot, its lip and the route's end, in metres up the valley (the route's
    /// parts: the moraine ends at 20, the Western Cwm starts at 220.5).</summary>
    public const double Foot = 20;
    public const double Lip = 220.5;
    public const double Span = 281.25;

    public static Survey Survey { get; } = Survey.Read(Repository.Text("godot/terrain/survey.json"), Repository.Bytes("godot/terrain/survey.bin"));

    public static GlacierShape Shape => TodaysIcefall.Place.Shape;

    /// <summary>The valley's plan, its walls today's made-up ones.</summary>
    public static Valley Plan => Shape.Valley;

    public static Trail Trail => TodaysIcefall.Place.Trail;

    /// <summary>The glacier's own surface up the valley, the walls' heights count from near the ice.</summary>
    public static double Glacier(double upValley) => Shape.BaseAt(upValley);

    private static readonly Lazy<PeakFit> Fitted = new(() => new PeakFit(Survey, Plan, Trail, Lip, Span, Glacier));

    public static PeakFit Fit => Fitted.Value;

    /// <summary>The valley with these walls, as the ground's meshes are cut from it.</summary>
    public static Valley Walled { get; } = Plan.With(Fit);

    /// <summary>Where the route ends, as the level has it.</summary>
    public static double TodaysSpan() => TodaysIcefall.Place.Terrain.Points[^1].X;

    /// <summary>Where each of the route's parts starts and ends up the valley, as the level has them.</summary>
    public static Dictionary<string, (double From, double To)> Parts()
    {
        var terrain = TodaysIcefall.Place.Terrain;
        return new Mountain(new KnowledgeBase(KnowledgeFiles.All)).Route.Parts
            .ToDictionary(part => part.Id, part => (terrain.Point(part.From).X, terrain.Point(part.To).X));
    }

    /// <summary>Where the trail is across the valley, <paramref name="upValley"/> metres up it.</summary>
    public static double TrailX(double upValley) => Trail.Aside(upValley);
}

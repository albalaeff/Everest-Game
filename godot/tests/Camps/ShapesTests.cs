using Everest.Core.Camps;
using Everest.Core.Climbers;
using Xunit;
using static Everest.Tests.Camps.Recorded;

namespace Everest.Tests.Camps;

/// <summary>The simple shapes the camps are built of (#454): three.js's tube on a centripetal
/// Catmull-Rom curve and its lathe, as today's game makes them, point for point.</summary>
public class ShapesTests
{
    private static System.Text.Json.JsonElement Made => Json.GetProperty("shapes");

    [Fact]
    public void Makes_a_tube_along_a_curve_as_three_js_does()
    {
        var helix = Enumerable.Range(0, 9).Select(at => new V3(Math.Cos(at * 0.7) * 0.3, at * 0.11, Math.Sin(at * 0.7) * 0.3)).ToArray();
        Same(Made.GetProperty("tube"), TentCloth.Tube(helix, 0.02, 27), "helix");
        Same(Made.GetProperty("bent"), TentCloth.Tube([new V3(0, 0, 0), new V3(0.4, 0.3, -0.2), new V3(0.5, -0.1, -0.9)], 0.003, 6), "bent");
    }

    [Fact]
    public void Makes_a_padded_limb_as_todays_solid_does()
    {
        var limb = new CampSolid()
            .Limb(0xb1281f, 1.06, 0.25, 0.19, 9, new Placing(new V3(0.3, 0.17, -3.4), new V3(1, 1, 0.5), new V3(-Math.PI / 2, 0, 0)))
            .Build();
        Same(Made.GetProperty("limb"), limb, "limb");
    }

    [Fact]
    public void Measures_a_curve_by_its_length()
    {
        var curve = new CatmullRom([new V3(0, 0, 0), new V3(1, 0, 0), new V3(2, 0, 0)]);
        Near(new V3(0.5, 0, 0), curve.PointAt(0.25), 1e-9, "a quarter of a straight line");
        Near(new V3(2, 0, 0), curve.PointAt(1), 1e-12, "its end");
        Near(new V3(1, 0, 0), curve.TangentAt(0.7), 1e-6, "its way");
    }
}

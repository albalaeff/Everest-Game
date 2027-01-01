using System.Numerics;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class ShechenPlotTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(.82f, .57f)]
    [InlineData(-.3f, -.95f)]
    public void Final_lane_has_a_set_back_annex_and_a_house_facing_the_turn(float x, float z)
    {
        var gate = new Vector2(-146, -237);
        var along = Vector2.Normalize(new(x, z));
        var bend = gate + along * 24.53f;
        var plots = ShechenPlots.Bend(gate, bend);
        var opposite = Assert.Single(plots, p => p.Kind == Neighbour.Balcony);
        var facing = new Vector2(MathF.Sin(opposite.Site.Yaw), MathF.Cos(opposite.Site.Yaw));
        Assert.InRange(Vector2.Dot(facing, along), -1.00001f, -.999f);
        Assert.Contains(plots, p => p.Kind == Neighbour.Annex);
        Assert.Contains(plots, p => p.Kind == Neighbour.GuestHouse);
        foreach (var plot in plots)
        {
            for (int i = 0; i <= 100; i++)
            {
                var p = Vector2.Lerp(gate, bend, i * .01f);
                // Room for the paving, coping, eaves and planted setbacks.
                Assert.True(Lots.Outside(plot.Site, p.X, p.Y) >= 3.2f, plot.Kind.ToString());
            }
            foreach (var other in plots.Where(other => other.Kind != plot.Kind))
                Assert.True(Lots.Gap(plot.Site, other.Site) > 1.4f);
        }
    }
}

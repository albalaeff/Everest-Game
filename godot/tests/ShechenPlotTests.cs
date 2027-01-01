using System.Numerics;
using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class ShechenPlotTests
{
    [Fact]
    public void Built_fronts_leave_the_approach_and_the_two_gates_open()
    {
        var plots = ShechenPlan.Buildings;
        var path = ShechenPlan.Approach;
        Assert.Equal(18, plots.Length);
        for (int i=0;i<plots.Length;i++)
        {
            var (kind, lot) = plots[i];
            foreach (var other in plots.Skip(i+1))
                Assert.True(Lots.Gap(lot,other.Site) > 1.2f,
                    $"{kind} at {lot} to {other.Kind} at {other.Site} gap {Lots.Gap(lot,other.Site):F2}");
            foreach (var (start,end) in path.Zip(path.Skip(1)))
                for (int k=0;k<=80;k++)
                {
                    var p = Vector2.Lerp(start,end,k/80f);
                    Assert.True(Lots.Outside(lot,p.X,p.Y) > 2.4f, $"{kind} obstructs {p}");
                }
            var world = lot with { X = lot.X + Everest.Kathmandu.Streets.Stupa.X,
                Z = lot.Z + Everest.Kathmandu.Streets.Stupa.Z };
            foreach (var road in Everest.Kathmandu.Streets.Roads)
            {
                var c = (road.A+road.B)/2;
                var strip = new Lot(c.X,c.Z,road.Width/2+2.5f,road.Length/2+2.5f,
                    MathF.Atan2(road.Dir.X,road.Dir.Z),0);
                Assert.True(Lots.Gap(strip,world) > 1, $"{kind} too near the kerb");
            }
        }
    }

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

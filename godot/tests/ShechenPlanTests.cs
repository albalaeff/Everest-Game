using System.Numerics;
using Everest.Core.Kathmandu;
using Everest.Kathmandu;
using Xunit;
using static Everest.Core.Kathmandu.ShechenPlan;

namespace Everest.Tests;

public class ShechenPlanTests
{
    [Theory]
    [InlineData(-11, 8)]
    [InlineData(11, 1)]
    public void Shechen_directions_stay_on_the_ring_road_at_its_inner_edge(int x, int corner)
    {
        // Both starts are on the road but closer to the stupa than the north exit.
        var start = Streets.Stupa + Streets.P(x, 87);
        var bend = Streets.BoudhaRing[corner];
        var north = Streets.Stupa - Streets.P(0, BoudhaPlan.Kora);
        foreach (var route in new[] { Streets.Guide(start, Streets.ShechenGate), Streets.Guide(Streets.ShechenGate, start) })
        {
            Assert.Contains(bend, route);
            Assert.DoesNotContain(north, route);
        }
    }

    [Fact]
    public void The_map_leads_to_the_street_gate_by_the_north_lane_in_both_directions()
    {
        var turn = At(0, StreetGate);
        var gate = Streets.Stupa + Streets.P(turn.X, turn.Y);
        var marker = Assert.Single(Streets.Places, p => p.Name == "Shechen Monastery");
        Assert.Equal(gate, marker.Point);
        Assert.Equal(marker, Streets.Places[18]);
        var lane = Approach.TakeWhile(p => p != turn)
            .Select(p => Streets.Stupa + Streets.P(p.X, p.Y)).Append(gate).ToArray();
        Assert.DoesNotContain(Streets.Roads, road => road.Distance(gate) < 1);
        var north = Streets.Stupa + Streets.P(0, -BoudhaPlan.Kora);
        var junction = lane[0].Lerp(Streets.BoudhaRing[4], .5f);
        foreach (var start in new[] { Streets.Car, north, Streets.Places[4].Point, junction })
        {
            var outward = Streets.Guide(start, gate).Distinct().ToArray();
            Assert.Equal(lane, outward.TakeLast(lane.Length));
            Assert.Equal(lane.Reverse(), Streets.Guide(gate, start).Distinct().Take(lane.Length));
            if (start == north || start == junction) Assert.Equal(lane, outward.Skip(1));
            if (start == Streets.Car) Assert.DoesNotContain(north, outward);
            if (start == Streets.Places[4].Point) Assert.Contains(north, outward);
            foreach (var (a, b) in outward.Zip(outward.Skip(1)))
            {
                var nearest = new Street(a, b, 0).Nearest(Streets.Stupa);
                Assert.True(nearest.DistanceTo(Streets.Stupa) > BoudhaPlan.Wall);
            }
        }
        var mid = lane[7].Lerp(lane[8], .5f);
        Assert.Equal(lane.Skip(8), Streets.Guide(mid, gate).Where(p => p.DistanceTo(mid) > .01f).Distinct());
    }

    [Fact]
    public void The_north_lane_turns_west_before_the_final_approach()
    {
        Assert.Equal(new Vector2(0, -BoudhaPlan.LaneEnd), Approach[0]);
        Assert.Contains(Approach, p => p.X < -140);
        Assert.True(Gateway.X < -130 && Gateway.Y < -250);
        Assert.InRange(Vector2.Distance(Door, Gateway), 38, 40);
        Assert.InRange(Outward.X, -.46f, -.41f);
        Assert.InRange(Outward.Y, .88f, .91f);
        foreach (var p in Approach.TakeLast(3))
            Assert.InRange(MathF.Abs(Local(p).X), 0, .5f);
        Assert.True(Vector2.Distance(Door, Approach[0]) > 230);
        Assert.True(Approach.Zip(Approach.Skip(1)).All(pair => Vector2.Distance(pair.First, pair.Second) > 3));
    }

    [Fact]
    public void Channels_drain_both_edges_but_leave_the_wet_court_and_street_alone()
    {
        foreach (int s in new[] { -1, 1 })
        {
            Assert.Equal(0f, Retention(At(s*14.9f, 20)));
            Assert.InRange(Retention(At(s*14.12f, 20)), .499f, .501f);
            Assert.Equal(1f, Retention(At(s*14.9f, 36)));
        }
        Assert.Equal(1f, Retention(At(0,20)));
        Assert.Equal(1f, Retention(Vector2.Zero));
    }

    [Fact]
    public void Doors_stairs_and_restricted_areas_share_one_rotated_plan()
    {
        foreach (var z in new float[] { -20, 0, Porch, Foot, 30, 39, 55 })
            foreach (var x in new float[] { -12, 0, 12 })
            {
                Assert.InRange(Vector2.Distance(new(x, z), Local(At(x, z))), 0, .0001f);
                Assert.True(At(x,z).Y + Streets.Stupa.Z > -732);
            }
        Assert.InRange(Rise, .13f, .18f);
        Assert.Equal(Deck, Steps * Rise, 4);
        Assert.Equal(1f, Enclosure(At(0, -6)));
        Assert.Equal(0f, Enclosure(At(0, 7)));
        Assert.Equal(0f, Enclosure(At(15, -6)));
        Assert.True(Enclosure(At(0, -1)) > Enclosure(At(0, 1)));
        Assert.True(Protected(At(0,-17)));
        Assert.True(Protected(At(9,-2)));
        Assert.False(Protected(At(0,18)));
        Assert.False(Protected(Vector2.Zero));
        Assert.Equal(Court, WalkLevel(At(11,6)), 4);
        Assert.Equal(0, WalkLevel(At(6.6f,47)), 4);
        Assert.Equal(Court + Deck, WalkLevel(At(10,3)), 4);
    }
}

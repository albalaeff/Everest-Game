using System.Numerics;
using Everest.Core.Kathmandu;
using Everest.Kathmandu;
using Xunit;
using static Everest.Core.Kathmandu.ShechenPlan;

namespace Everest.Tests;

public class ShechenPlanTests
{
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

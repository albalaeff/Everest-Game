using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Xunit;
using static Everest.Core.Kathmandu.BoudhaPlan;
using static Everest.Core.Kathmandu.BoudhaSquare;

namespace Everest.Tests;

/// <summary>What stands in the square of Boudhanath, and where people stop at it: nobody is sent into the way of the others.</summary>
public class BoudhaSquareTests
{
    private static float Out(float x, float z) => MathF.Sqrt(x * x + z * z);

    private static IEnumerable<(Place Place, float X, float Z)> Everyone() =>
        Places.SelectMany(p => Enumerable.Range(0, p.Room).Select(i => (p, p.Spot(i).X, p.Spot(i).Z)));

    [Fact]
    public void Nobody_stops_on_the_path_or_in_a_lane()
    {
        foreach (var (place, x, z) in Everyone())
        {
            float r = Out(x, z);
            Assert.True(r < KoraIn - .4f || r > KoraOut + .4f, $"{place} is on the path walked round");
            Assert.False(r > KoraIn && OnLane(x, z, -.4f), $"{place} is in a lane");
        }
    }

    [Fact]
    public void Those_who_stop_stand_on_the_square_by_the_wall_or_inside_the_way_in()
    {
        foreach (var (place, x, z) in Everyone())
        {
            bool outside = FromWall(x, z) > .4f && Out(x, z) < (place.Kind == PlaceKind.Wheels ? Fronts + 1.2f : Fronts - .3f);
            bool inside = FromWall(x, z) < -Thick - .4f && !OnPlinth(Plinths[0], x, z) && z < 0;
            Assert.True(outside || inside, $"{place} is in a wall");
        }
    }

    [Fact]
    public void There_is_room_for_all_of_them_at_once()
    {
        var all = Everyone().ToArray();
        for (int i = 0; i < all.Length; i++)
            for (int j = 0; j < i; j++)
                Assert.True(Out(all[i].X - all[j].X, all[i].Z - all[j].Z) > .6f, $"{all[i].Place} and {all[j].Place} are in each other's way");
    }

    [Fact]
    public void They_stand_within_reach_of_what_they_look_at()
    {
        foreach (var p in Places.Where(p => p.Kind != PlaceKind.Bench)) Assert.InRange(Out(p.LookX - p.X, p.LookZ - p.Z), .6f, 2);
        // From a bench one looks at the stupa.
        foreach (var p in Places.Where(p => p.Kind == PlaceKind.Bench)) Assert.Equal((0, 0), (p.LookX, p.LookZ));
        foreach (var kind in Enum.GetValues<PlaceKind>()) Assert.Contains(Places, p => p.Kind == kind);
    }

    [Fact]
    public void The_square_has_busy_stretches_and_quiet_ones()
    {
        // Where the tables and lamps are, by house of the ring. A quiet stretch is one of four houses or more without any.
        var busy = Statues.Concat(Goods.Select(g => g.At)).Concat(Racks).Append(LampHut).Append(WheelRoom).Order().ToArray();
        var gaps = busy.Select((at, i) => (i + 1 < busy.Length ? busy[i + 1] : busy[0] + Houses) - at).ToArray();
        Assert.InRange(gaps.Count(g => g > 4), 2, 5);
        Assert.InRange(gaps.Count(g => g < 1.5f), 6, busy.Length);
    }
}

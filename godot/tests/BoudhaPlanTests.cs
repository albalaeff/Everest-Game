using System;
using System.Linq;
using Everest.Core.Kathmandu;
using Xunit;
using static Everest.Core.Kathmandu.BoudhaPlan;

namespace Everest.Tests;

/// <summary>The ground plan of the Boudhanath Stupa: its parts fit into one another and leave the way round it clear.</summary>
public class BoudhaPlanTests
{
    private static (float X, float Z) At(float bearing, float radius) => (MathF.Sin(bearing) * radius, MathF.Cos(bearing) * radius);

    [Fact]
    public void The_wall_is_a_closed_polygon_with_a_side_to_each_quarter_of_the_sky()
    {
        Assert.Equal(0, Sides % 4);
        Assert.Equal(BoudhaPlan.Half, Wall * MathF.Tan(MathF.PI / Sides), 4);
        for (int side = 0; side < Sides; side++)
        {
            float a = side * MathF.Tau / Sides;
            var (x, z) = At(a, Wall);
            Assert.Equal(0, FromWall(x, z), 3);
            var corner = At(a + MathF.PI / Sides, MathF.Sqrt(Wall * Wall + BoudhaPlan.Half * BoudhaPlan.Half));
            Assert.Equal(0, FromWall(corner.X, corner.Z), 3);
        }
        Assert.True(FromWall(0, 0) < -40 && FromWall(0, 60) > 12);
    }

    [Fact]
    public void Its_niches_hold_hundreds_of_wheels_that_never_touch()
    {
        // 147 niches are counted on the real wall.
        Assert.InRange(Enumerable.Range(0, Sides).Sum(side => Wheels(side).Length), 600, 700);
        for (int side = 0; side < Sides; side++)
        {
            var x = Wheels(side);
            for (int i = 0; i < x.Length; i++)
            {
                Assert.InRange(MathF.Abs(x[i]), side == North ? Gate + WheelRadius : 0, BoudhaPlan.Half - WheelRadius);
                if (i > 0) Assert.True(x[i] - x[i - 1] > 2 * WheelRadius + .02f);
            }
        }
    }

    [Fact]
    public void Each_plinth_stands_on_the_one_below_and_the_dome_on_the_last()
    {
        for (float a = 0; a < MathF.Tau; a += .01f)
            for (int i = 1; i < Plinths.Length; i++)
                for (float r = 0; r < 45; r += .5f)
                {
                    var (x, z) = At(a, r);
                    if (OnPlinth(Plinths[i], x, z)) Assert.True(OnPlinth(Plinths[i - 1], x, z));
                }
        for (float a = 0; a < MathF.Tau; a += .01f)
        {
            var (x, z) = At(a, DomeRadius);
            Assert.True(OnPlinth(Plinths[^1], x, z));
        }
        // The lowest stairs come down before the wheel wall does.
        float run = MathF.Round(Plinths[0].Top / .175f) * Stairs[0].Tread;
        Assert.True(Plinths[0].Out + run < Wall - Thick - .5f);
        Assert.True(Plinths[^1].Top < DomeFoot && DomeFoot < HarmikaFoot && HarmikaFoot < Spire && Spire < Parasol && Parasol < Finial);
    }

    [Fact]
    public void The_way_round_is_clear_of_lamps_houses_and_monasteries()
    {
        float corner = Wall / MathF.Cos(MathF.PI / Sides);
        Assert.True(corner + .5f < KoraIn && KoraIn < Kora && Kora < KoraOut && KoraOut < BoudhaSquare.RackOut - .5f && BoudhaSquare.RackOut < Fronts);
        foreach (float slot in BoudhaSquare.Racks)
        {
            var (x, z) = At(slot * BoudhaSquare.House, BoudhaSquare.RackOut);
            Assert.True(MathF.Min(MathF.Abs(x), MathF.Abs(z)) > Lane + 1.2f, "A rack of lamps stands in a lane");
        }
        foreach (float slot in Gompas)
            for (float half = -1; half <= 1; half += .25f)
            {
                var (x, z) = At((slot + half) * MathF.Tau / Houses, Fronts + 1);
                Assert.False(OnLane(x, z), "A monastery stands in a lane");
            }
        foreach (var (x, z) in new[] { (0f, 1f), (0f, -1f), (1f, 0f), (-1f, 0f) })
            for (float r = Fronts; r < LaneEnd; r++) Assert.True(OnSquare(x * r, z * r));
    }

    [Fact]
    public void Walkers_keep_the_stupa_on_their_right()
    {
        float bearing = 0;
        for (int i = 0; i < 200; i++)
        {
            float next = Onward(bearing, 1, Kora);
            var (x, z) = At(bearing, Kora);
            var (u, w) = At(next, Kora);
            // With x east and z south, what lies to the right of (dx, dz) is (-dz, dx).
            Assert.True(-(w - z) * -x + (u - x) * -z > 0);
            bearing = next;
        }
        Assert.Equal(-200 / Kora, bearing, 3);
    }
}

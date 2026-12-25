using System;
using System.Linq;
using System.Numerics;
using Everest.Core.Swayambhu;
using Xunit;

namespace Everest.Tests.Swayambhu;

public class HillPlanTests
{
    [Fact]
    public void The_stair_has_365_steps_and_ends_on_the_platform()
    {
        Assert.Equal(HillPlan.Steps, HillPlan.Flights.Sum(f => f.Steps));
        Assert.Equal(0, HillPlan.Level(HillPlan.Length), 3);
        Assert.InRange(HillPlan.Foot, -64, -60);
        Assert.InRange(HillPlan.Flights[^1].To, HillPlan.Length - .02f, HillPlan.Length + .02f);
    }

    [Fact]
    public void Every_flight_climbs_and_leaves_room_to_stand_before_the_next()
    {
        for (int i = 0; i < HillPlan.Flights.Count; i++)
        {
            var f = HillPlan.Flights[i];
            Assert.InRange(f.Tread, .26f, .45f);
            Assert.InRange(f.Rise, .14f, .2f);
            if (i > 0) Assert.True(f.From - HillPlan.Flights[i - 1].To > 2, $"the landing before flight {i} is {f.From - HillPlan.Flights[i - 1].To:F2} m");
        }
    }

    [Fact]
    public void The_upper_stair_is_the_steep_one()
    {
        float Slope(HillPlan.Flight f) => f.Rise / f.Tread;
        Assert.True(Slope(HillPlan.Flights[^1]) > 1.6f * Slope(HillPlan.Flights[0]));
    }

    [Fact]
    public void Levels_never_go_down_on_the_way_up()
    {
        float last = float.NegativeInfinity;
        for (float s = 0; s <= HillPlan.Length; s += .05f)
        {
            float y = HillPlan.Level(s);
            Assert.True(y >= last - 1e-4f);
            Assert.True(MathF.Abs(y - HillPlan.Ramp(s)) < .2f);
            last = y;
        }
    }

    [Fact]
    public void The_earth_stays_under_the_stair_and_the_platform()
    {
        for (float s = 0; s < HillPlan.Length - 1; s += .5f)
            foreach (float off in new[] { -2.6f, 0, 2.6f })
            {
                var p = HillPlan.OnStair(s, off);
                Assert.True(HillPlan.Ground(new(p.X, p.Z)) < p.Y - .05f, $"earth over the stair at {s:F1} m, {off} m off");
            }
        for (float x = -50; x < 40; x += 3)
            for (float z = -90; z < 30; z += 3)
                if (HillPlan.Outside(HillPlan.Platform, new(x, z)) < 0) Assert.True(HillPlan.Ground(new(x, z)) < -1);
    }

    [Fact]
    public void The_stair_knows_its_own_places()
    {
        foreach (float s in new[] { 3f, 40, 111, 150, 190, 240 })
            foreach (float off in new[] { -2f, 1.5f })
            {
                var p = HillPlan.OnStair(s, off);
                var (along, beside) = HillPlan.Beside(new(p.X, p.Z));
                Assert.InRange(along, s - .3f, s + .3f);
                Assert.InRange(beside, off - .1f, off + .1f);
            }
    }

    [Fact]
    public void The_stupa_and_its_walk_fit_on_the_platform()
    {
        for (float a = 0; a < MathF.Tau; a += .1f)
            Assert.True(HillPlan.Outside(HillPlan.Platform, HillPlan.Stupa + new Vector2(MathF.Cos(a), MathF.Sin(a)) * HillPlan.KoraOuter) < 0);
    }
}

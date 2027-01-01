using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class GuruPlanTests
{
    [Fact]
    public void Flights_have_level_returns_and_fit_the_existing_house()
    {
        var flights = GuruPlan.Flights;
        Assert.Equal(6, flights.Length);
        float floor = GuruPlan.Porch;
        for (int i = 0; i < flights.Length; i++)
        {
            var f = flights[i];
            Assert.Equal(floor, f.Base, 4);
            Assert.InRange(f.Going, .28f, .34f);
            Assert.InRange(f.Rise, .15f, .19f);
            Assert.InRange(f.Width, 1.4f, 1.85f);
            floor = f.Top;
            if (i == 2) Assert.Equal(GuruPlan.Balcony, floor, 4);
        }
        Assert.Equal(GuruPlan.RoofY, floor, 4);
        Assert.InRange(BoudhaPlan.Deep - GuruPlan.Rear - .22f, 1.4f, 1.8f);
        Assert.InRange(GuruPlan.Front - .24f, 1.6f, 2f);
        Assert.InRange(GuruPlan.Cap + .125f - floor, .95f, 1.16f);
        Assert.Equal(GuruPlan.RoofY - GuruPlan.Balcony, GuruPlan.Balcony - GuruPlan.Porch, 4);
    }

    [Fact]
    public void Adjacent_flights_leave_room_for_both_shoulders_and_the_rail()
    {
        var flight = GuruPlan.Flights[0];
        var back = GuruPlan.Flights[2];
        Assert.True(flight.X - flight.Width / 2 >= GuruPlan.Divider);
        Assert.True(back.X + back.Width / 2 <= GuruPlan.HalfWidth - .16f);
        Assert.InRange(back.X - flight.X - flight.Width, .07f, .18f);
        Assert.Equal(GuruPlan.Rear, GuruPlan.Front + flight.Going * flight.Count, 4);
        Assert.Equal(GuruPlan.Rear, -back.Z, 4);
        Assert.Equal(11.36f, GuruPlan.Cap, 4);
        Assert.InRange(GuruPlan.Balcony - GuruPlan.Porch - .32f, 2.3f, 5f);
    }
}

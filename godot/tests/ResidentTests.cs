using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class ResidentTests
{
    [Theory]
    [InlineData((int)Trade.Runner)]
    [InlineData((int)Trade.Passenger)]
    [InlineData((int)Trade.Visitor)]
    [InlineData((int)Trade.Neighbour)]
    [InlineData((int)Trade.Guide)]
    public void LocalStopsDoNotReplayAnAppointment(int job)
    {
        var day = new CityDay();
        var person = new Resident(17, (Trade)job);
        Assert.True(person.Plan(day));
        Assert.False(person.BetweenVisits);
        person.Finish(day, true);
        int paid = person.Money;
        for (int i = 0; i < 80; i++)
        {
            day.Advance(5);
            Assert.False(person.Plan(day));
            Assert.True(person.BetweenVisits);
            person.Finish(day, true);
        }
        Assert.Equal(1, person.Visits);
        Assert.Equal(paid, person.Money);
        day.SkipHours(13);
        Assert.True(person.Plan(day));
        person.Finish(day, true);
        Assert.False(person.BetweenVisits);
    }

    [Fact]
    public void PostsTransactionsCircuitsAndFailedTripsKeepTheirOwnRules()
    {
        var day = new CityDay();
        foreach (var job in new[] { Trade.Clerk, Trade.Keeper, Trade.Vendor, Trade.Pilgrim, Trade.Buyer, Trade.Supplier })
        {
            var person = new Resident(6, job);
            person.Plan(day);
            person.Finish(day, true, OpenStall(day));
            Assert.False(person.BetweenVisits);
        }
        var blocked = new Resident(4, Trade.Runner);
        blocked.Plan(day);
        blocked.Finish(day, false);
        Assert.False(blocked.BetweenVisits);
    }

    [Fact]
    public void PilgrimsWalkRoundMostOfTheDayAndSleepAtNight()
    {
        for (int id = 0; id < 40; id++)
        {
            var day = new CityDay();
            day.SkipHours(24 - day.Minute / 60);
            var person = new Resident(id, Trade.Pilgrim);
            int walking = 0;
            for (int i = 0; i < 24 * 12; i++)
            {
                person.Plan(day);
                if (person.Goal == Errand.Circuit) walking++;
                if (day.Minute is < 240 or > 1320) Assert.Equal(Errand.Home, person.Goal);
                day.Advance(25); // five minutes
            }
            Assert.InRange(walking / 12f, 9, 16);
        }
    }

    private static Resident OpenStall(CityDay day)
    {
        var seller = new Resident(8, Trade.Vendor);
        seller.Plan(day);
        seller.Finish(day, true);
        return seller;
    }

    [Fact]
    public void TheRosterHasStableLivesAndOrderedDays()
    {
        foreach (var job in Enum.GetValues<Trade>())
        {
            var person = new Resident(37, job);
            Assert.Equal(person.Name, new Resident(37, job).Name);
            Assert.NotEmpty(person.Family);
            Assert.InRange(person.Age, 18, 75);
            Assert.InRange(person.Day.Length, 6, 10);
            Assert.Equal(0, person.Day[0].Start);
            for (int i = 1; i < person.Day.Length; i++)
                Assert.InRange(person.Day[i].Start, person.Day[i - 1].Start + 1, 1439);
        }
    }

    [Fact]
    public void APlanSurvivesInterruptionsAndPaysOnlyOnceAfterArrival()
    {
        var day = new CityDay();
        var courier = new Resident(9, Trade.Supplier);
        int start = courier.Money;
        Assert.True(courier.Plan(day));
        Assert.Equal(Errand.Deliver, courier.Goal);
        Assert.False(courier.Plan(day));
        Assert.Equal(start, courier.Money);
        Assert.Equal(8, day.Stock);
        courier.Finish(day, false);
        Assert.Equal(start, courier.Money);
        Assert.Equal(8, day.Stock);
        day.Advance(30);
        Assert.True(courier.Plan(day));
        var seller = OpenStall(day);
        int cash = seller.Money;
        courier.Finish(day, true, seller);
        courier.Finish(day, true, seller);
        Assert.Equal(cash + start, seller.Money + courier.Money);
        Assert.Equal(9, day.Stock);
        Assert.True(courier.Money > start);
        Assert.False(courier.Plan(day));
    }

    [Fact]
    public void ACustomerNeedsACounterpartyAndPaysTheQuotedPrice()
    {
        var day = new CityDay();
        var buyer = new Resident(7, Trade.Buyer);
        int purse = buyer.Money;
        Assert.True(buyer.Plan(day));
        Assert.Equal(Errand.Buy, buyer.Goal);
        buyer.Finish(day, true); // Arrived but nobody is selling.
        Assert.Equal(purse, buyer.Money);
        day.Advance(30);
        Assert.True(buyer.Plan(day));
        int price = day.Price;
        var seller = OpenStall(day);
        int cash = seller.Money;
        buyer.Finish(day, true, seller);
        Assert.Equal(cash + price, seller.Money);
        Assert.Equal(purse - price, buyer.Money);
        Assert.Equal(7, day.Stock);
        Assert.False(buyer.Plan(day));
    }

    [Fact]
    public void OffscreenTimeBuildsNeedsAndAnActualMealReducesHunger()
    {
        var day = new CityDay();
        var person = new Resident(18, Trade.Guide);
        person.Plan(day);
        person.Finish(day, true);
        int hunger = person.Hunger;
        day.Advance(300 * 5);
        Assert.True(person.Plan(day));
        Assert.True(person.Hunger > hunger);
        Assert.Equal(Errand.Eat, person.Goal);
        person.Finish(day, true);
        Assert.True(person.Hunger < hunger);
    }

    [Fact]
    public void MissingTheShiftDoesNotOpenTheStall()
    {
        var day = new CityDay();
        var seller = new Resident(8, Trade.Vendor);
        var buyer = new Resident(7, Trade.Buyer);
        int purse = buyer.Money;
        seller.Plan(day);
        seller.Finish(day, false);
        buyer.Plan(day);
        buyer.Finish(day, true, seller);
        Assert.False(seller.ReadyToSell);
        Assert.Equal(0, buyer.Visits);
        Assert.Equal(8, day.Stock);
        Assert.Equal(purse, buyer.Money);
    }

    [Fact]
    public void ABlockedVisitCanExpireWithoutTurningIntoASale()
    {
        var day = new CityDay();
        var person = new Resident(12, Trade.Buyer);
        person.Plan(day);
        day.Advance(14 * 60 * 5);
        Assert.True(person.Plan(day));
        Assert.Equal(Errand.Home, person.Goal);
        Assert.Equal(8, day.Stock);
    }
}

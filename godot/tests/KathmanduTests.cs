using Everest.Core.Kathmandu;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests;

public class KathmanduTests
{
    [Fact]
    public void CityCanBeSelectedExplicitlyWithoutChangingTheNormalLaunch()
    {
        Assert.False(Everest.Core.Options.Parse([]).Kathmandu);
        Assert.True(Everest.Core.Options.Parse(["--kathmandu", "--quality=medium"]).Kathmandu);
        Assert.False(Everest.Core.Options.Parse(["--kathmandu"]).Swayambhu);
        Assert.True(Everest.Core.Options.Parse(["--swayambhu"]).Swayambhu);
        Assert.Throws<ArgumentException>(() => Everest.Core.Options.Parse(["--kathmandu=other"]));
    }

    [Fact]
    public void ClearingImmigrationUnlocksPurchasesAndSavingKeepsTheReceipt()
    {
        var trip = new Arrival();
        Assert.False(trip.Buy(0));
        Assert.False(trip.Buy(-1));
        trip.Clear();
        Assert.True(trip.Buy(0));
        Assert.False(trip.Buy(0));
        var loaded = Arrival.Read(trip.Write());
        Assert.True(loaded.Cleared);
        Assert.Equal(Arrival.Budget - Arrival.Stock[0].Price, loaded.Cash);
        Assert.True(loaded.Has(0));
        Assert.False(loaded.Buy(0));
        Assert.Equal(1, loaded.Packed(PackItem.IceTool, 0));
        Assert.Equal(2, loaded.Packed(PackItem.IceTool, 2));
        Assert.Equal(0, loaded.Packed(PackItem.Oxygen, 0));
    }

    [Fact]
    public void CheckoutPreservesProgressWhenSavePathIsUnreadableAndAllowsRetry()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
        try
        {
            var trip = Arrival.Read("KTM2:1");
            Assert.True(trip.Save(folder));
            string blocked = Path.Combine(folder, "not-a-save-folder");
            File.WriteAllText(blocked, "occupied");
            int cash = trip.Cash;

            Assert.Equal(Arrival.PurchaseResult.SaveFailed, trip.BuyAndSave(3, blocked));
            Assert.True(trip.Cleared && trip.Stowed && trip.Has(0));
            Assert.False(trip.Has(3));
            Assert.Equal(cash, trip.Cash);
            Assert.Equal("KTM2:1", Arrival.Load(folder).Write());

            Assert.Equal(Arrival.PurchaseResult.Saved, trip.BuyAndSave(3, folder));
            Assert.True(trip.Has(3));
            Assert.Equal(cash - Arrival.Stock[3].Price, trip.Cash);
            Assert.Equal(trip.Write(), Arrival.Load(folder).Write());
            Assert.Equal(Arrival.PurchaseResult.Unavailable, trip.BuyAndSave(3, blocked));
            Assert.Equal(cash - Arrival.Stock[3].Price, trip.Cash);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void OldClearanceKeepsReceiptsAndStillHasOneBagToLoad()
    {
        var fresh = new Arrival();
        Assert.False(fresh.Stow());
        Assert.Empty(fresh.Write());
        var trip = Arrival.Read("KTM1:1");
        Assert.True(trip.Cleared && trip.Has(0));
        Assert.False(trip.Stowed);
        Assert.True(trip.Stow());
        Assert.False(trip.Stow());
        var again = Arrival.Read(trip.Write());
        Assert.True(again.Cleared && again.Stowed && again.Has(0));
        Assert.Equal(trip.Cash, again.Cash);
        Assert.True(again.Buy(3));
        Assert.True(Arrival.Read(again.Write()).Stowed);
        Assert.False(Arrival.Read("KTM2:32").Cleared);
        Assert.False(Arrival.Read("KTM2:7").Stowed);
    }

    [Fact]
    public void AShortWalletCannotBuyAnythingElseOrBecomeNegative()
    {
        var trip = new Arrival();
        trip.Clear();
        for (int i = 0; i < Arrival.Stock.Length; i++)
        {
            var before = trip.Cash;
            Assert.Equal(before >= Arrival.Stock[i].Price, trip.Buy(i));
            Assert.True(trip.Cash >= 0);
        }
        Assert.Contains(Enumerable.Range(0, Arrival.Stock.Length), i => !trip.Has(i));
        Assert.False(Arrival.Read("bad").Cleared);
    }

    [Fact]
    public void TyreForcesOpposeSlipAndShareOneGripLimit()
    {
        var dry = Tyre.Forces(4000, 10, 4, 6000, 0, 1);
        var dust = Tyre.Forces(4000, 10, 4, 6000, 0, .55);
        Assert.True(dry.Across < 0 && dry.Along > 0);
        Assert.InRange(Math.Sqrt(dry.Across * dry.Across + dry.Along * dry.Along), 3999, 4001);
        Assert.True(Math.Abs(dust.Across) < Math.Abs(dry.Across));
        Assert.Equal((0d, 0d), Tyre.Forces(0, 10, 4, 6000, 0, 1));
        Assert.True(Tyre.Forces(4000, -6, 0, 0, 1, 1).Along > 0);
        Assert.Equal((0d, 0d), Tyre.Forces(4000, 0, 0, 0, 1, 1));
    }
}

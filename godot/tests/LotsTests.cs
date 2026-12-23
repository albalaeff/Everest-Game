using Everest.Core.Kathmandu;
using Xunit;

namespace Everest.Tests;

public class LotsTests
{
    [Fact]
    public void TheGapBetweenTwoHousesIsMeasuredWallToWall()
    {
        var house = new Lot(0, 0, 4, 5, 0, 1);
        Assert.Equal(3, Lots.Gap(house, new(11, 0, 4, 5, 0, 2)), 4);
        Assert.Equal(2, Lots.Gap(house, new(0, 12, 4, 5, 0, 2)), 4);
        // Turned a quarter, its depth lies along the other's front.
        Assert.Equal(2, Lots.Gap(house, new(11, 0, 4, 5, MathF.PI / 2, 2)), 4);
        Assert.True(Lots.Gap(house, new(6, 6, 4, 5, .6f, 2)) < 0);
        Assert.Equal(Lots.Gap(house, new(9, 12, 3, 4, .4f, 2)), Lots.Gap(new(9, 12, 3, 4, .4f, 2), house), 4);
    }

    [Fact]
    public void OneBlockStandsWallToWallAndAnotherKeepsAnAlley()
    {
        var lots = new Lots();
        lots.Add(new(0, 0, 4, 5, 0, 1));
        var beside = new Lot(8.05f, 0, 4, 5, 0, 1);
        Assert.True(lots.Free(beside, 2.4f));
        Assert.False(lots.Free(beside with { X = 7 }, 2.4f));
        Assert.False(lots.Free(beside with { Block = 2 }, 2.4f));
        Assert.True(lots.Free(beside with { X = 10.5f, Block = 2 }, 2.4f));
    }

    [Fact]
    public void HousesInTheNextCellStillCount()
    {
        var lots = new Lots();
        lots.Add(new(25, -1, 5, 6, 0, 1));
        Assert.False(lots.Free(new(34, 1, 5, 6, .3f, 2), 2));
        Assert.True(lots.Free(new(48, 1, 5, 6, .3f, 2), 2));
    }

    [Fact]
    public void ATreeIsMeasuredFromTheNearestWall()
    {
        var house = new Lot(10, 10, 4, 5, MathF.PI / 2, 1);
        Assert.Equal(0, Lots.Outside(house, 12, 8));
        Assert.Equal(1, Lots.Outside(house, 16, 10), 4);
        Assert.Equal(5, Lots.Outside(house, 18, 18), 4);
    }
}

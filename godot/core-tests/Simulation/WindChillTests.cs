using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The wind chill a weather meter works out, as <c>wind-chill.test.ts</c> says.</summary>
public class WindChillTests
{
    /// <summary>Canada's and the United States' index, a meter that takes the wind in its hand for
    /// two thirds of the wind 10 m up, and Canada's bands of the risk of frostbite.</summary>
    private static readonly WindChillNumbers Numbers = new(
        Constant: 13.12,
        Air: 0.6215,
        Wind: 11.37,
        AirInWind: 0.3965,
        Power: 0.16,
        Warmest: 10,
        Calmest: 4.8,
        Factor: 1.5,
        Risks: new Dictionary<FrostbiteRisk, RiskBand>
        {
            [FrostbiteRisk.Moderate] = new(-10, null),
            [FrostbiteRisk.High] = new(-28, new FreezeMinutes(10, 30)),
            [FrostbiteRisk.VeryHigh] = new(-40, new FreezeMinutes(5, 10)),
            [FrostbiteRisk.Severe] = new(-48, new FreezeMinutes(2, 5)),
            [FrostbiteRisk.Extreme] = new(-55, new FreezeMinutes(2, 2)),
        });

    private static readonly WindChill Index = new(Numbers);

    [Fact]
    public void IsCanadasIndexForTheWind10MUpTheWindInTheMetersHandByItsFactor()
    {
        // Canada's table: −10 °C in a 20 km/h wind feels like −18, and −20 °C in 30 km/h like −33.
        Expect.Close(-17.86, Index.Of(-10, 20 / 1.5).Chill, 2);
        Expect.Close(-32.57, Index.Of(-20, 20).Chill, 2);
        Expect.Close(-13.52, Index.Of(-10, 4).Chill, 2);
    }

    [Fact]
    public void IsTheAirItselfWhereTheIndexDoesNotHoldInACalmOrInAirOver10C()
    {
        Assert.Equal(-10, Index.Of(-10, 3).Chill);
        Assert.Equal(12, Index.Of(12, 40).Chill);
        Assert.Equal(new ChillReading(-10, FrostbiteRisk.Moderate, null), Index.Of(-10, 0));
    }

    [Fact]
    public void NamesTheRiskOfFrostbiteByCanadasBandsOfItsWholeDegrees()
    {
        double[] airs = [5, -9.4, -9.6, -27.4, -27.6, -39, -40, -47, -48, -54, -55, -70];
        FrostbiteRisk[] risks =
        [
            FrostbiteRisk.Low,
            FrostbiteRisk.Low,
            FrostbiteRisk.Moderate,
            FrostbiteRisk.Moderate,
            FrostbiteRisk.High,
            FrostbiteRisk.High,
            FrostbiteRisk.VeryHigh,
            FrostbiteRisk.VeryHigh,
            FrostbiteRisk.Severe,
            FrostbiteRisk.Severe,
            FrostbiteRisk.Extreme,
            FrostbiteRisk.Extreme,
        ];

        Assert.Equal(risks, airs.Select(air => Index.Of(air, 0).Risk));
    }

    [Fact]
    public void SaysHowSoonBareSkinCanFreezeWhereCanadaGivesATime()
    {
        Assert.Equal(new FreezeMinutes(10, 30), Index.Of(-30, 0).Freezes);
        Assert.Equal(new FreezeMinutes(2, 2), Index.Of(-60, 0).Freezes);
        Assert.Null(Index.Of(-20, 0).Freezes);
        Assert.Null(Index.Of(0, 0).Freezes);
    }

    [Fact]
    public void RefusesBandsThatDoNotGetColderAsTheRiskRises()
    {
        var risks = new Dictionary<FrostbiteRisk, RiskBand>(Numbers.Risks)
        {
            [FrostbiteRisk.High] = new(-8, new FreezeMinutes(10, 30)),
        };

        Expect.Throws<ArgumentException>(() => new WindChill(Numbers with { Risks = risks }));
    }

    [Fact]
    public void ListsTheRisksFromTheLeastAsTheJsonNamesThem()
    {
        Assert.Equal(
            "[\"low\",\"moderate\",\"high\",\"very-high\",\"severe\",\"extreme\"]",
            JsonState.Text(WindChill.FrostbiteRisks));
    }
}

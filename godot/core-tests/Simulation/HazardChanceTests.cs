using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The <c>HazardChance</c> tests of <c>objective-hazards.test.ts</c>, with its numbers:
/// the rule's own tests come with the rule.</summary>
public class HazardChanceTests
{
    private const double Hour = 3600;

    /// <summary>The test's own numbers, not the game's, which are the knowledge base's
    /// <c>hazards.*</c>. Nobody a hazard catches dies, and nothing falls from above.</summary>
    internal static readonly HazardSettings Settings = new(
        new Dictionary<HazardKind, HazardOdds>
        {
            [HazardKind.Serac] = new(Rate: 72, Warmth: 5, Snow: 1, Wind: 1, Warning: 5, Fall: 0, Deadly: 0, DeadlyClipped: 0),
            [HazardKind.Avalanche] = new(Rate: 72, Warmth: 2, Snow: 4, Wind: 2, Warning: 10, Fall: 0, Deadly: 0, DeadlyClipped: 0),
            [HazardKind.Crevasse] = new(Rate: 72, Warmth: 3, Snow: 2, Wind: 1, Warning: 0, Fall: 0, Deadly: 0, DeadlyClipped: 0),
            [HazardKind.Cornice] = new(Rate: 72, Warmth: 2, Snow: 3, Wind: 4, Warning: 0, Fall: 0, Deadly: 0, DeadlyClipped: 0),
        },
        new WarmthHours(From: 6, Peak: 14, Until: 20),
        new SunShares(Cloud: 0.5, Snow: 0),
        new HazardTraining(Crack: 5));

    private readonly HazardChance _chance = new(Settings);

    [Fact]
    public void IsTheKindsRateInTheColdOfTheNightBeforeTheSunWarmsTheIceAndAfter()
    {
        Assert.Equal(72, _chance.PerHour(HazardKind.Serac, 4 * Hour, HazardWeather.Clear));
        Assert.Equal(72, _chance.PerHour(HazardKind.Serac, 6 * Hour, HazardWeather.Clear));
        Assert.Equal(72, _chance.PerHour(HazardKind.Serac, 21 * Hour, HazardWeather.Clear));
    }

    [Fact]
    public void RisesWithTheDaysWarmthToTheKindsWarmthAtTheWarmestHourAndFallsBack()
    {
        Assert.Equal(72 * 5, _chance.PerHour(HazardKind.Serac, 14 * Hour, HazardWeather.Clear));
        Assert.Equal(72 * 3, _chance.PerHour(HazardKind.Serac, 10 * Hour, HazardWeather.Clear));
        Assert.Equal(72 * 3, _chance.PerHour(HazardKind.Serac, 17 * Hour, HazardWeather.Clear));
        Assert.Equal(72 * 2, _chance.PerHour(HazardKind.Avalanche, 14 * Hour, HazardWeather.Clear));
    }

    [Fact]
    public void WarmsTheIceLessUnderCloudAndNotAtAllInFallingSnow()
    {
        Assert.Equal(72 * 3, _chance.PerHour(HazardKind.Serac, 14 * Hour, HazardWeather.Cloud));
        Assert.Equal(72, _chance.PerHour(HazardKind.Serac, 14 * Hour, HazardWeather.Snow));
    }

    [Fact]
    public void IsRaisedBySnowAndByWindEachKindByItsOwn()
    {
        Assert.Equal(72 * 4, _chance.PerHour(HazardKind.Avalanche, 4 * Hour, HazardWeather.Snow));
        Assert.Equal(72, _chance.PerHour(HazardKind.Serac, 4 * Hour, HazardWeather.Snow));
        Assert.Equal(72 * 4, _chance.PerHour(HazardKind.Cornice, 4 * Hour, HazardWeather.Wind));
        Assert.Equal(72 * 2 * 4, _chance.PerHour(HazardKind.Cornice, 14 * Hour, HazardWeather.Wind));
    }

    [Fact]
    public void SaysHowWarmTheSunHasMadeTheIceByTheHourAndTheWeather()
    {
        Assert.Equal(0, _chance.WarmthAt(4 * Hour, HazardWeather.Clear));
        Assert.Equal(0.5, _chance.WarmthAt(10 * Hour, HazardWeather.Clear));
        Assert.Equal(1, _chance.WarmthAt(14 * Hour, HazardWeather.Clear));
        Assert.Equal(0.5, _chance.WarmthAt(14 * Hour, HazardWeather.Cloud));
        Assert.Equal(0, _chance.WarmthAt(14 * Hour, HazardWeather.Snow));
    }

    [Fact]
    public void RefusesADayWhoseWarmthDoesNotRiseToItsPeakAndFallAfterIt()
    {
        var warmth = new WarmthHours(From: 14, Peak: 10, Until: 20);
        Expect.Throws<ArgumentException>(() => new HazardChance(Settings with { Warmth = warmth }), "can't rise from 14 h to 10 h");
    }

    [Fact]
    public void KnowsTheFiveWeathersByTheirNamesAndNothingElse()
    {
        Assert.All(new[] { "clear", "cloud", "snow", "wind", "storm" }, weather => Assert.True(HazardChance.Knows(weather)));
        Assert.False(HazardChance.Knows("fog"));
        Assert.False(HazardChance.Knows("Clear"));
    }

    [Fact]
    public void CountsTheStepsOfAWarningACrackAndAFall()
    {
        var falling = Settings with
        {
            Kinds = new Dictionary<HazardKind, HazardOdds>(Settings.Kinds)
            {
                [HazardKind.Serac] = Settings.Kinds[HazardKind.Serac] with { Fall = 1.5 },
            },
        };
        var chance = new HazardChance(falling);

        Assert.Equal(10, chance.WarningSteps(HazardKind.Serac, 0.5));
        Assert.Equal(0, chance.WarningSteps(HazardKind.Crevasse, 0.5));
        Assert.Equal(4, chance.CrackSteps(1.5));
        Assert.Equal(30, chance.FallSteps(HazardKind.Serac));
        Assert.Equal(0, chance.FallSteps(HazardKind.Avalanche));
    }
}

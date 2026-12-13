using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What <c>weather.story.test.ts</c>'s stories share: a climb on the Icefall in a weather drawn
/// or held, and the hours played on it.</summary>
internal static class Weathered
{
    public const double Hour = 60 * 60;
    public const double Day = 24 * Hour;

    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>A climb from <paramref name="seed"/> on the Icefall, its weather drawn or held, alone with
    /// Pemba, nobody staged to train on.</summary>
    public static (Mountain Mountain, ExpeditionRules Rules, Expedition Expedition) ClimbOn(double seed, ClimbWeather weather)
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(seed, null, null, false, null, true, weather);
        var expedition = Expedition.Start(scenario, rules.All);
        return (mountain, rules, expedition);
    }

    /// <summary>Plays <paramref name="hours"/> of the mountain's time, nobody moving.</summary>
    public static void Wait(Expedition expedition, ExpeditionRules rules, double hours)
    {
        var steps = Math.Ceiling(hours * Hour / rules.Clock.SecondsAStep);
        for (var step = 0; step < steps; step += 1)
        {
            expedition.Advance();
        }
    }
}

/// <summary>The weather on the Icefall (#272), as <c>weather.story.test.ts</c> says.</summary>
public class TheWeatherOnTheIcefallTests
{
    private const double Hour = Weathered.Hour;
    private const double Day = Weathered.Day;

    [Fact]
    public void IsDrawnFromTheClimbsSeedTheSameSeedTheSameDaysMorningsMostlyClear()
    {
        static IReadOnlyList<HazardWeather> Skies(double seed)
        {
            var (_, rules, _) = Weathered.ClimbOn(seed, ClimbWeather.Drawn);
            return [.. Enumerable.Range(0, 10).Select(day => rules.Weather.At(day * Day + 7 * Hour))];
        }
        Assert.Equal(Skies(5), Skies(5));
        var clear = 0;
        var mornings = 0;
        var afternoons = 0;
        for (var seed = 1; seed <= 60; seed += 1)
        {
            var (_, rules, _) = Weathered.ClimbOn(seed, ClimbWeather.Drawn);
            for (var day = 0; day < 10; day += 1)
            {
                var morning = rules.Weather.At(day * Day + 7 * Hour);
                var afternoon = rules.Weather.At(day * Day + 16 * Hour);
                clear += morning == HazardWeather.Clear ? 1 : 0;
                mornings += morning is HazardWeather.Snow or HazardWeather.Storm ? 1 : 0;
                afternoons += afternoon is HazardWeather.Snow or HazardWeather.Storm ? 1 : 0;
            }
        }
        // A spring day in the Khumbu: driest in the morning, snowing more in the afternoon.
        Assert.True(clear / 600.0 > 0.5);
        Assert.True(afternoons > 2 * mornings);
    }

    [Fact]
    public void OpensEveryNewClimbClearAllItsFirstDaySoThePlayerSeesTheMountain()
    {
        for (var seed = 1; seed <= 60; seed += 1)
        {
            var (_, rules, expedition) = Weathered.ClimbOn(seed, ClimbWeather.Drawn);
            expedition.Advance();
            Assert.Equal(HazardWeather.Clear, rules.Weather.Now);
            Assert.Equal(HazardWeather.Clear, rules.Hazards.Weather);
            for (var hour = 0; hour < 24; hour += 1)
            {
                Assert.Equal(new SkyTurn(HazardWeather.Clear, HazardWeather.Clear, 1), rules.Weather.TurnAt(hour * Hour));
            }
        }
    }

    [Fact]
    public void IsWhatTheHazardsAndTheJoltsFeelEachStepAStormAndAll()
    {
        var (_, rules, expedition) = Weathered.ClimbOn(9, ClimbWeather.Storm);
        expedition.Advance();
        Assert.Equal([HazardWeather.Storm, HazardWeather.Storm], [rules.Hazards.Weather, rules.Jolts.Weather]);
        // In the cold of the night, a storm brings avalanches at its snow's and its wind's odds at once.
        var settings = new Mountain(Weathered.Knowledge).HazardSettings();
        var odds = settings.Kinds[HazardKind.Avalanche];
        var night = new HazardChance(settings).PerHour(HazardKind.Avalanche, 3 * Hour, HazardWeather.Storm);
        Expect.Close(odds.Rate * odds.Snow * odds.Wind, night, 9);
        var gust = rules.Jolts.PerHour(JoltKind.Gust, 3 * Hour, HazardWeather.Storm);
        Assert.True(gust > rules.Jolts.PerHour(JoltKind.Gust, 3 * Hour, HazardWeather.Snow));
    }

    [Fact]
    public void ChillsAClimberWhoStandsInAStormWhileOneWhoWaitsOutAClearNightDoesnt()
    {
        var stormy = Weathered.ClimbOn(3, ClimbWeather.Storm);
        Weathered.Wait(stormy.Expedition, stormy.Rules, 3);
        var player = stormy.Rules.Body.Climber(Section.Player);
        Assert.Contains(Symptom.Cold, player.Symptoms);
        var core = stormy.Rules.Body.Chilled(Section.Player)?.Core ?? 37;
        Assert.True(core < 37);
        Assert.True(core > 35);

        var clear = Weathered.ClimbOn(3, ClimbWeather.Clear);
        Weathered.Wait(clear.Expedition, clear.Rules, 3);
        Assert.DoesNotContain(Symptom.Cold, clear.Rules.Body.Climber(Section.Player).Symptoms);
        Assert.Equal(37, clear.Rules.Body.Chilled(Section.Player)?.Core);
    }

    [Fact]
    public void IsForecastByBaseCampBetterThanByTheGeneralModelFromTheSameDays()
    {
        IReadOnlyList<HazardWeather> order = [HazardWeather.Clear, HazardWeather.Cloud, HazardWeather.Wind, HazardWeather.Snow, HazardWeather.Storm];
        var baseCamp = 0;
        var general = 0;
        for (var seed = 1; seed <= 40; seed += 1)
        {
            var (mountain, rules, _) = Weathered.ClimbOn(seed, ClimbWeather.Drawn);
            const double issued = 6 * Hour;
            int Right(Forecaster forecaster) =>
                mountain
                    .Forecast(forecaster, rules.Weather, seed)
                    .Issued(issued, 5400)
                    .SelectMany(day => day.Periods)
                    .Count(period =>
                    {
                        var worst = 0;
                        for (var hour = 0; hour < 6; hour += 1)
                        {
                            var truly = rules.Weather.At(period.From + hour * Hour + Hour / 2);
                            worst = Math.Max(worst, IndexOf(order, truly));
                        }
                        return period.Sky == order[worst];
                    });
            baseCamp += Right(Forecaster.BaseCamp);
            general += Right(Forecaster.General);
        }
        Assert.True(baseCamp > general);
        Assert.Equal(20, SimulationClock.StepsPerSecond);
    }

    private static int IndexOf(IReadOnlyList<HazardWeather> list, HazardWeather weather)
    {
        for (var index = 0; index < list.Count; index += 1)
        {
            if (list[index] == weather)
            {
                return index;
            }
        }
        return -1;
    }
}

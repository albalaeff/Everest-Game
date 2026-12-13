using System.Text.Json;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The weather (#272), as <c>weather.test.ts</c> says.</summary>
public class WeatherTests
{
    private const double Hour = 60 * 60;
    private const double Day = 24 * Hour;

    /// <summary>Bad days four in ten, in spells; a clear spring morning, snow from the afternoon on a
    /// bad day; the sky turning over 40 minutes. Made up, to show the rule.</summary>
    internal static readonly WeatherNumbers Numbers = new(
        Bad: new BadDayChances(AfterGood: 0.3, AfterBad: 0.6),
        Windy: 0.25,
        Stormy: 0.3,
        Hours: new WeatherHours(
            Cloud: new(Min: 9, Max: 12),
            Snow: new(Min: 12, Max: 15),
            Clearing: new(Min: 19, Max: 22),
            Wind: new(Min: 7, Max: 10),
            Calm: new(Min: 17, Max: 20),
            Storm: new(Min: 2, Max: 6),
            Easing: new(Min: 18, Max: 22)),
        Turn: 40 * 60);

    internal static readonly AirTemperature Air = new(new AirNumbers(
        Days: new Dictionary<HazardWeather, AirDay>
        {
            [HazardWeather.Clear] = new(Min: -10, Max: 2),
            [HazardWeather.Cloud] = new(Min: -7, Max: -2),
            [HazardWeather.Snow] = new(Min: -6, Max: -3),
            [HazardWeather.Wind] = new(Min: -13, Max: -6),
            [HazardWeather.Storm] = new(Min: -13, Max: -8),
        },
        Coldest: 6,
        Warmest: 13,
        Lapse: 6,
        Station: 5000));

    internal static readonly Wind Winds = new(
        new WindNumbers(
            Still: 4,
            Thermal: 10,
            Snow: 20,
            Strong: 45,
            Storm: 60,
            Gust: 70,
            Scale: new WindScale(Breeze: 6, Fresh: 29, Strong: 50, Gale: 62)),
        new DayWarmth(new WarmthHours(From: 6, Peak: 14, Until: 20), new SunShares(Cloud: 0.3, Snow: 0)));

    /// <summary>The weather of a climb from <paramref name="seed"/>, its clock at midnight on 20
    /// April, holding <paramref name="held"/> if given.</summary>
    internal static (Weather Weather, MountainClock Clock, Expedition Climb) WeatherOf(double seed, HazardWeather? held = null)
    {
        var clock = new MountainClock(60);
        var weather = new Weather(Numbers, clock, Air, Winds);
        var climb = Expedition.Start(
            new Scenario(
                seed,
                [],
                new Dictionary<string, JsonElement>
                {
                    [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", "00:00")),
                    [Weather.RuleName] = Weather.StartState(new WeatherStart(seed, held)),
                }),
            [clock, weather]);
        return (weather, clock, climb);
    }

    private static bool Bad(DrawnDay day) => day.Kind is DayKind.Unsettled or DayKind.Stormy;

    /// <summary>The first day of <paramref name="kind"/> some seed draws, and the weather that drew
    /// it.</summary>
    internal static (Weather Weather, int Day) FirstDay(DayKind kind)
    {
        for (var seed = 1; seed < 200; seed += 1)
        {
            var (weather, _, _) = WeatherOf(seed);
            for (var day = 0; day < 20; day += 1)
            {
                if (weather.DayOf(day).Kind == kind)
                {
                    return (weather, day);
                }
            }
        }
        throw new InvalidOperationException($"No seed draws a {kind} day");
    }

    [Fact]
    public void DrawsTheSameDaysFromTheSameSeedAndOtherDaysFromAnother()
    {
        static DayKind[] Kinds(double seed) => [.. Enumerable.Range(0, 40).Select(day => WeatherOf(seed).Weather.DayOf(day).Kind)];

        Assert.Equal(Kinds(7), Kinds(7));
        Assert.NotEqual(Kinds(7), Kinds(8));
    }

    [Fact]
    public void StartsEveryClimbOnAFineDayClearFromMidnightToMidnightWhateverTheSeed()
    {
        var badLater = 0;
        for (var seed = 1; seed <= 100; seed += 1)
        {
            var (weather, _, _) = WeatherOf(seed);
            Expect.SameJson(new DrawnDay(DayKind.Fine, [new Spell(0, HazardWeather.Clear)]), weather.DayOf(0));
            for (var hour = 0; hour < 24; hour += 1)
            {
                Assert.Equal(HazardWeather.Clear, weather.At(hour * Hour));
                Assert.Equal(new SkyTurn(HazardWeather.Clear, HazardWeather.Clear, 1), weather.TurnAt(hour * Hour));
            }
            badLater += new[] { 1, 2, 3 }.Any(day => Bad(weather.DayOf(day))) ? 1 : 0;
        }
        // The bad weather comes later, as it would have.
        Assert.True(badLater > 30, $"{badLater} climbs of 100 had a bad day in their next three");
    }

    [Fact]
    public void BringsBadDaysAboutFourInTenInSpellsThatLast()
    {
        var (weather, _, _) = WeatherOf(11);
        var days = Enumerable.Range(0, 4000).Select(day => weather.DayOf(day)).ToList();
        var bads = days.Count(Bad);
        var pairs = Enumerable.Range(1, days.Count - 1).Count(index => Bad(days[index]) && Bad(days[index - 1]));

        // 0.3 / (1 − 0.6 + 0.3) of the days are bad, and a bad day follows a bad one six times in ten.
        Expect.Close(0.3 / 0.7, (double)bads / days.Count, 1);
        Expect.Close(0.6, (double)pairs / days.Take(days.Count - 1).Count(Bad), 1);
    }

    [Fact]
    public void GoesAsASpringDayInTheKhumbuClearMorningsSnowFromTheAfternoon()
    {
        var (weather, day) = FirstDay(DayKind.Unsettled);
        var spells = weather.DayOf(day).Spells;
        double HourOf(int spell) => (spells[spell].From - day * Day) / Hour;

        Assert.Equal(
            [HazardWeather.Clear, HazardWeather.Cloud, HazardWeather.Snow, HazardWeather.Cloud],
            spells.Select(spell => spell.Weather));
        Assert.Equal(0, HourOf(0));
        Assert.InRange(HourOf(1), 9, 12);
        Assert.NotEqual(12, HourOf(1));
        Assert.InRange(HourOf(2), 12, 15);
        Assert.NotEqual(15, HourOf(2));
        Assert.InRange(HourOf(3), 19, 22);
        Assert.NotEqual(22, HourOf(3));
        Assert.Equal(HazardWeather.Clear, weather.At(day * Day + 6 * Hour));
        Assert.Equal(HazardWeather.Snow, weather.At(day * Day + 16 * Hour));
    }

    [Fact]
    public void HasWindyDaysAndStormyDaysOfSnowInAGale()
    {
        var windy = FirstDay(DayKind.Windy);
        Assert.Equal(
            [HazardWeather.Clear, HazardWeather.Wind, HazardWeather.Clear],
            windy.Weather.DayOf(windy.Day).Spells.Select(spell => spell.Weather));
        var stormy = FirstDay(DayKind.Stormy);
        Assert.Equal(
            [HazardWeather.Cloud, HazardWeather.Storm, HazardWeather.Snow],
            stormy.Weather.DayOf(stormy.Day).Spells.Select(spell => spell.Weather));
        Assert.Equal(HazardWeather.Storm, stormy.Weather.At(stormy.Day * Day + 12 * Hour));
    }

    [Fact]
    public void TurnsTheSkyOverItsTurnTheWeatherOfTheHourChangingHalfway()
    {
        var (weather, day) = FirstDay(DayKind.Unsettled);
        var snow = weather.DayOf(day).Spells[2].From;
        var half = Numbers.Turn / 2;

        Assert.Equal(new SkyTurn(HazardWeather.Cloud, HazardWeather.Cloud, 1), weather.TurnAt(snow - half - 60));
        Assert.Equal(new SkyTurn(HazardWeather.Cloud, HazardWeather.Snow, 0.25), weather.TurnAt(snow - half / 2));
        Assert.Equal(HazardWeather.Cloud, weather.At(snow - 1));
        Assert.Equal(HazardWeather.Snow, weather.At(snow));
        Expect.Close(0.75, weather.TurnAt(snow + half / 2).Share, 9);
        Assert.Equal(new SkyTurn(HazardWeather.Snow, HazardWeather.Snow, 1), weather.TurnAt(snow + half + 60));
    }

    [Fact]
    public void TurnsTheAirAndTheWindWithTheSkyBetweenTheTwoWeathers()
    {
        var (weather, day) = FirstDay(DayKind.Unsettled);
        var snow = weather.DayOf(day).Spells[2].From;
        var timeOfDay = snow - day * Day;
        var halfway = (Air.At(timeOfDay, HazardWeather.Cloud, 5500) + Air.At(timeOfDay, HazardWeather.Snow, 5500)) / 2;
        var winds = (Winds.Steady(timeOfDay, HazardWeather.Cloud) + Winds.Steady(timeOfDay, HazardWeather.Snow)) / 2;

        Expect.Close(halfway, weather.Air(snow, 5500), 9);
        Expect.Close(winds, weather.Wind(snow), 9);
    }

    [Fact]
    public void ReadsTheWeatherOfTheHourOffTheMountainsClockAndTheKindOfDayItIs()
    {
        var (weather, clock, climb) = WeatherOf(21);
        clock.Skip(2 * Day + 16 * Hour);
        climb.Advance([]);

        Expect.Close(2 * Day + 16 * Hour + clock.SecondsAStep, weather.Seconds, 6);
        Assert.Equal(weather.At(weather.Seconds), weather.Now);
        Assert.Equal(weather.TurnAt(weather.Seconds), weather.Turn);
        Assert.Equal(weather.DayOf(2).Kind, weather.Today);
        Assert.Equal(weather.Air(weather.Seconds, 5500), weather.AirNow(5500));
        Assert.Equal(weather.Wind(weather.Seconds), weather.WindNow());
    }

    [Fact]
    public void HoldsAWeatherAllClimbLongWhenAScenarioOrTheGodModeSaysSoAndLetsItGo()
    {
        var (weather, clock, climb) = WeatherOf(3, HazardWeather.Storm);
        clock.Skip(5 * Day + 3 * Hour);
        climb.Advance([]);

        Assert.Equal(HazardWeather.Storm, weather.Now);
        Assert.Equal(new SkyTurn(HazardWeather.Storm, HazardWeather.Storm, 1), weather.Turn);
        Assert.Equal(HazardWeather.Storm, weather.Held);
        Assert.Null(weather.Today);
        weather.Hold(null);
        Assert.Null(weather.Held);
        Assert.Equal(weather.At(weather.Seconds), weather.Now);
        Assert.Equal(weather.DayOf(5).Kind, weather.Today);
    }

    [Fact]
    public void KeepsItsSeedAndWhatItHoldsInASaveAndASaveFromBeforeItHoldsClear()
    {
        var (weather, _, _) = WeatherOf(5);

        Expect.SameJson(JsonState.Parse("""{ "seed": 5, "held": null }"""), weather.Save());
        weather.Hold(HazardWeather.Snow);
        Expect.SameJson(JsonState.Parse("""{ "seed": 5, "held": "snow" }"""), weather.Save());
        Expect.SameJson(JsonState.Parse("""{ "seed": 0, "held": "clear" }"""), weather.Missing());
    }

    [Fact]
    public void RefusesChancesThatAreNotSharesHoursPastADayAndAWeatherItDoesNotKnow()
    {
        var clock = new MountainClock(60);
        var wrong = Numbers with { Bad = new BadDayChances(AfterGood: 1.2, AfterBad: 0.6) };
        Expect.Throws<ArgumentException>(() => new Weather(wrong, clock, Air, Winds));
        var late = Numbers with { Hours = Numbers.Hours with { Snow = new HourRange(Min: 12, Max: 25) } };
        Expect.Throws<ArgumentException>(() => new Weather(late, clock, Air, Winds));
        // A weather it doesn't know: in C#, one cast from a number HazardWeather has no name for.
        Expect.Throws<ArgumentException>(() => Weather.StartState(new WeatherStart(1, (HazardWeather)99)));
    }

    // The same numbers as today's game (#399): what weather.ts gives for seed 7 with the test's
    // numbers, recorded from it to the last digit. Not in weather.test.ts.

    /// <summary>The first eight days seed 7 draws: every spell's second as today's game draws
    /// it.</summary>
    private static readonly DrawnDay[] SeedSeven =
    [
        new(DayKind.Fine, [new(0, HazardWeather.Clear)]),
        new(DayKind.Fine, [new(86400, HazardWeather.Clear), new(130957.6049300842, HazardWeather.Cloud), new(156149.1893249564, HazardWeather.Clear)]),
        new(DayKind.Fine, [new(172800, HazardWeather.Clear), new(224601.7672165297, HazardWeather.Cloud), new(247943.7275310047, HazardWeather.Clear)]),
        new(DayKind.Fine, [new(259200, HazardWeather.Clear), new(309938.8229367323, HazardWeather.Cloud), new(328417.181687057, HazardWeather.Clear)]),
        new(DayKind.Fine, [new(345600, HazardWeather.Clear), new(392328.53201776743, HazardWeather.Cloud), new(422517.5881644711, HazardWeather.Clear)]),
        new(DayKind.Windy, [new(432000, HazardWeather.Clear), new(463084.4508625567, HazardWeather.Wind), new(493849.9633700587, HazardWeather.Clear)]),
        new(DayKind.Unsettled, [new(518400, HazardWeather.Clear), new(557064.5756187849, HazardWeather.Cloud), new(566959.5445490442, HazardWeather.Snow), new(589050.1554046758, HazardWeather.Cloud)]),
        new(DayKind.Stormy, [new(604800, HazardWeather.Cloud), new(621652.8351467103, HazardWeather.Storm), new(674899.9210953712, HazardWeather.Snow)]),
    ];

    [Fact]
    public void DrawsTheDaysTodaysGameDrawsFromASeedToTheLastDigit()
    {
        var (weather, _, _) = WeatherOf(7);

        for (var day = 0; day < SeedSeven.Length; day += 1)
        {
            Assert.Equal(SeedSeven[day].Kind, weather.DayOf(day).Kind);
            Assert.Equal(SeedSeven[day].Spells, weather.DayOf(day).Spells);
        }
    }

    [Fact]
    public void TurnsTheSkyTheAirAndTheWindAsTodaysGameDoesToTheLastDigit()
    {
        // Seconds in the turns round seed 7's first six changes, how the sky has turned there, and
        // the air 5,520.5 m up and the wind, as today's game gives them.
        (double Seconds, SkyTurn Turn, double Air, double Wind)[] turns =
        [
            (129857.1049300842, new SkyTurn(HazardWeather.Clear, HazardWeather.Cloud, 0.04145833333333333), -1.4948932768132717, 11.369025531513559),
            (155448.9393249564, new SkyTurn(HazardWeather.Cloud, HazardWeather.Clear, 0.20822916666666666), -8.131871734079093, 4.609012053757433),
            (224598.0172165297, new SkyTurn(HazardWeather.Clear, HazardWeather.Cloud, 0.4984375), -4.450110964300025, 10.089529966632),
            (247943.7275310047, new SkyTurn(HazardWeather.Cloud, HazardWeather.Clear, 0.5), -9.173075706797253, 4),
            (310272.1229367323, new SkyTurn(HazardWeather.Clear, HazardWeather.Cloud, 0.6388749999999952), -4.692798295176363, 9.355865204681091),
            (329617.08168705704, new SkyTurn(HazardWeather.Cloud, HazardWeather.Clear, 0.999958333333343), -8.5975596792594, 4.732811178005637),
        ];
        var (weather, _, _) = WeatherOf(7);

        Assert.All(turns, turn =>
        {
            Assert.Equal(turn.Turn, weather.TurnAt(turn.Seconds));
            Assert.Equal(turn.Air, weather.Air(turn.Seconds, 5520.5));
            Assert.Equal(turn.Wind, weather.Wind(turn.Seconds));
        });
    }
}

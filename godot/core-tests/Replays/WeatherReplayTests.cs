using Everest.Content;
using Everest.Simulation;
using Xunit;

namespace Everest.Replays.Tests;

/// <summary>The weather (#409) plays as it went in today's game in every recorded climb that ran
/// it: the clock and the weather alone, from the climb's scenario, their states held to the
/// recorded ones every 50 steps, and the weather of the hour the one the hazards and the jolts
/// kept at its checkpoint.</summary>
public class WeatherReplayTests
{
    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>The climb whose night is slept through in a tent: the tents skip the clock (#258),
    /// so the clock and the weather alone can't play it on from there, and the whole expedition
    /// will.</summary>
    private const string SleptThrough = "base-camp-day";

    /// <summary>Every recorded climb that ran the weather.</summary>
    private static IReadOnlyList<string> RanTheWeather => [.. Replay.Names.Where(name => Replay.Read(name).RuleNames.Contains(Weather.RuleName))];

    public static TheoryData<string> Climbs => [.. RanTheWeather];

    /// <summary>The climbs that ran the weather and nothing but the clock moved the clock in.</summary>
    public static TheoryData<string> Awake => [.. RanTheWeather.Where(name => name != SleptThrough)];

    [Fact]
    public void HasClimbsThatRanTheWeatherAStormHeldThroughANightAmongThem()
    {
        Assert.Contains("icefall-up", RanTheWeather);
        Assert.Contains("icefall-up-storm-night", RanTheWeather);
        Assert.Contains(SleptThrough, RanTheWeather);
    }

    [Theory]
    [MemberData(nameof(Awake))]
    public void PlaysTheWeatherAloneAsItWentInTheRecordedClimb(string name)
    {
        var (clock, weather) = Rules();

        Assert.Null(Replay.Read(name).RuleDivergence([clock, weather]));
    }

    [Fact]
    public void PlaysTheWeatherAloneUntilATentSleepsThroughTheNightWhichMovesOnlyTheClock()
    {
        var (clock, weather) = Rules();

        Assert.EndsWith("steps, mountain-clock differ", Replay.Read(SleptThrough).RuleDivergence([clock, weather]));
    }

    [Theory]
    [MemberData(nameof(Climbs))]
    public void SaysTheWeatherTheHazardsAndTheJoltsKeptAtTheCheckpoint(string name)
    {
        var replay = Replay.Read(name);
        var (clock, weather) = Rules();
        var climb = Expedition.Start(replay.Scenario, [clock, weather]);
        while (climb.Step < replay.Checkpoint.Step)
        {
            climb.Advance();
        }

        Assert.Equal(KeptBy(replay, "objective-hazards"), weather.Now);
        Assert.Equal(KeptBy(replay, "jolts"), weather.Now);
    }

    /// <summary>The weather of the hour <paramref name="rule"/> kept in its state at the replay's
    /// checkpoint, as it read it from today's weather.</summary>
    private static HazardWeather KeptBy(Replay replay, string rule) =>
        JsonState.To<HazardWeather>(replay.Checkpoint.Rules[rule].GetProperty("weather"));

    /// <summary>The clock and the weather as today's game builds them (<c>Mountain.rules</c>), with
    /// the knowledge base's numbers as <c>Mountain.weatherNumbers</c>, <c>airSettings</c>,
    /// <c>windSpeeds</c> and <c>dayWarmth</c> read them, until the content's port brings those to
    /// C#.</summary>
    private static (MountainClock Clock, Weather Weather) Rules()
    {
        double Number(string id) => Knowledge.Number(id);
        HourRange Hours(string part)
        {
            var (min, max) = Knowledge.Range($"weather.{part}-hour");
            return new HourRange(min, max);
        }
        AirDay Air(string weather)
        {
            var (min, max) = Knowledge.Range($"weather.icefall-air-{weather}");
            return new AirDay(min, max);
        }
        double Force(string name) => Knowledge.Range($"weather.beaufort-{name}").Min;

        var clock = new MountainClock(Number("time.compression"));
        var numbers = new WeatherNumbers(
            Bad: new BadDayChances(AfterGood: Number("weather.bad-day-after-good"), AfterBad: Number("weather.bad-day-after-bad")),
            Windy: Number("weather.windy-days"),
            Stormy: Number("weather.stormy-days"),
            Hours: new WeatherHours(
                Cloud: Hours("cloud"),
                Snow: Hours("snow"),
                Clearing: Hours("clearing"),
                Wind: Hours("wind"),
                Calm: Hours("calm"),
                Storm: Hours("storm"),
                Easing: Hours("easing")),
            Turn: Number("weather.turn-minutes") * 60);
        var air = new AirNumbers(
            Days: new Dictionary<HazardWeather, AirDay>
            {
                [HazardWeather.Clear] = Air("clear"),
                [HazardWeather.Cloud] = Air("cloud"),
                [HazardWeather.Snow] = Air("snow"),
                [HazardWeather.Wind] = Air("wind"),
                [HazardWeather.Storm] = Air("storm"),
            },
            Coldest: Number("weather.icefall-coldest-hour"),
            Warmest: Number("weather.icefall-warmest-hour"),
            Lapse: Number("weather.premonsoon-lapse-rate"),
            Station: Number("weather.base-camp-station-altitude"));
        var wind = new WindNumbers(
            Still: Number("weather.icefall-wind-still"),
            Thermal: Number("weather.icefall-wind-thermal"),
            Snow: Number("weather.icefall-wind-snow"),
            Strong: Number("weather.icefall-wind-strong"),
            Storm: Number("weather.icefall-wind-storm"),
            Gust: Number("weather.icefall-gust"),
            Scale: new WindScale(Breeze: Force("light-breeze"), Fresh: Force("fresh-breeze"), Strong: Force("near-gale"), Gale: Force("gale")));
        var warmth = new DayWarmth(
            new WarmthHours(From: Number("hazards.warmth-from"), Peak: Number("hazards.warmth-peak"), Until: Number("hazards.warmth-until")),
            new SunShares(Cloud: Number("hazards.sun-under-cloud"), Snow: Number("hazards.sun-in-snow")));
        return (clock, new Weather(numbers, clock, new AirTemperature(air), new Wind(wind, warmth)));
    }
}

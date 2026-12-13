using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>Who forecasts (#272): Base Camp's forecaster, a meteorologist who weighs several models
/// and says how sure they are (weather.everest-forecast-models), or the general model a satellite
/// messenger fetches, one global model with no word on how sure it is
/// (gear.messenger-weather).</summary>
public enum Forecaster
{
    BaseCamp,
    General,
}

/// <summary>How sure Base Camp's forecaster is of a day
/// (weather.everest-forecast-confidence).</summary>
public enum Confidence
{
    High,
    Medium,
    Low,
}

/// <summary>How good a forecaster is, from the knowledge base (weather.*-forecast-*).</summary>
/// <param name="Right">The chance it calls the sky right today, tomorrow and the day after.</param>
/// <param name="Storms">The chance it calls a storm a storm, when it calls the sky right
/// otherwise.</param>
/// <param name="Air">How far off its air is, in °C, for each day further ahead.</param>
/// <param name="Wind">How far off its wind is, as a share, for each day further ahead.</param>
public sealed record ForecastNumbers(IReadOnlyList<double> Right, double Storms, double Air, double Wind);

/// <summary>Six hours of a forecast.</summary>
/// <param name="From">From when, in the mountain's seconds since the first day's midnight.</param>
/// <param name="Day">How many days after the day it was issued.</param>
/// <param name="Sky">The sky it says.</param>
/// <param name="Air">The air, in °C, at the altitude it was asked for, in the middle of the six
/// hours.</param>
/// <param name="Wind">The strongest steady wind, in km/h.</param>
public sealed record ForecastPeriod(double From, int Day, HazardWeather Sky, double Air, double Wind);

/// <summary>A day of a forecast: how many days after its issue, its six hours from midnight
/// (today's from the issue's on), and, Base Camp's, how sure the forecaster is of it.</summary>
public sealed record ForecastDay(
    int Day,
    IReadOnlyList<ForecastPeriod> Periods,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Confidence? Confidence);

/// <summary>
/// A forecast of the weather (#272): the truth, as the weather will be, with errors that grow the
/// further ahead it looks (weather.forecast-by-days, weather.forecast-precipitation-harder): the
/// sky called as another weather near it, the air off by degrees and the wind by a share. It's
/// issued every six hours, as forecasters send theirs (weather.forecast-issued), so it says the
/// same however often it's asked within them: its errors are drawn from the seed and the six hours
/// it was issued in, by a chance of its own, and draw nothing from the expedition's. It covers the
/// day it's issued on and the two after, in six hours each, as a satellite messenger's basic
/// forecast does (gear.messenger-weather).
/// </summary>
public sealed class Forecast
{
    public const int Days = 3;
    private const double SixHours = 6 * 60 * 60;
    private const double Day = 24 * 60 * 60;
    private const int PeriodsADay = 4;

    /// <summary>The forecasters' own chances, apart from each other's and the expedition's.</summary>
    private static readonly Dictionary<Forecaster, int> Chance = new()
    {
        [Forecaster.BaseCamp] = 0xbc0f,
        [Forecaster.General] = 0x6f5a,
    };

    /// <summary>The weathers from the mildest to the worst: a period says the worst in its six
    /// hours.</summary>
    private static readonly HazardWeather[] Worse =
    [
        HazardWeather.Clear,
        HazardWeather.Cloud,
        HazardWeather.Wind,
        HazardWeather.Snow,
        HazardWeather.Storm,
    ];

    /// <summary>What each weather is mistaken for, when it is.</summary>
    private static readonly Dictionary<HazardWeather, HazardWeather[]> Mistaken = new()
    {
        [HazardWeather.Clear] = [HazardWeather.Cloud, HazardWeather.Wind],
        [HazardWeather.Cloud] = [HazardWeather.Clear, HazardWeather.Snow],
        [HazardWeather.Snow] = [HazardWeather.Cloud, HazardWeather.Storm],
        [HazardWeather.Wind] = [HazardWeather.Clear, HazardWeather.Storm],
        [HazardWeather.Storm] = [HazardWeather.Snow, HazardWeather.Wind],
    };

    private readonly Forecaster _forecaster;
    private readonly ForecastNumbers _numbers;
    private readonly IWeatherTruth _truth;
    private readonly double _seed;

    public Forecast(Forecaster forecaster, ForecastNumbers numbers, IWeatherTruth truth, double seed)
    {
        double[] shares = [.. numbers.Right, numbers.Storms];
        if (!(shares.All(share => share >= 0 && share <= 1) && numbers.Air >= 0 && numbers.Wind >= 0))
        {
            throw new ArgumentException("A forecast's chances are shares, and its errors from nought up");
        }
        _forecaster = forecaster;
        _numbers = numbers;
        _truth = truth;
        _seed = seed;
    }

    /// <summary>The forecast as issued for the six hours <paramref name="seconds"/>, since the first
    /// day's midnight, falls in, for the place <paramref name="altitude"/> metres up: today's from
    /// then, and the two days after.</summary>
    public IReadOnlyList<ForecastDay> Issued(double seconds, double altitude)
    {
        var issue = Math.Floor(Math.Max(0, seconds) / SixHours);
        var first = Math.Floor(issue / PeriodsADay);
        List<ForecastDay> days = [];
        for (var ahead = 0; ahead < Days; ahead += 1)
        {
            List<ForecastPeriod> periods = [];
            for (var quarter = 0; quarter < PeriodsADay; quarter += 1)
            {
                var period = (first + ahead) * PeriodsADay + quarter;
                if (period >= issue)
                {
                    periods.Add(Period(issue, period, ahead, altitude));
                }
            }
            days.Add(new ForecastDay(ahead, periods, ConfidenceOf(ahead, periods)));
        }
        return days;
    }

    /// <summary>The day <paramref name="seconds"/> falls on, from the first: a period's
    /// <c>From</c> is in it.</summary>
    public static double DayOf(double seconds) => Math.Floor(seconds / Day);

    /// <summary>The six hours <paramref name="period"/> (counted from the first day's midnight),
    /// forecast at <paramref name="issue"/>.</summary>
    private ForecastPeriod Period(double issue, double period, int ahead, double altitude)
    {
        var random = SeededRandom.FromSeed(
            unchecked((JsMath.ToInt32(_seed) ^ Chance[_forecaster]) * (int)0x9e3779b1)
            ^ unchecked(JsMath.ToInt32(issue + 1) * (int)0x85ebca77)
            ^ unchecked(JsMath.ToInt32(period + 1) * (int)0xc2b2ae3d));
        var from = period * SixHours;
        var truly = Worst(from);
        var right = _numbers.Right;
        var calledRight = random.Chance(ahead < right.Count ? right[ahead] : right.Count > 0 ? right[right.Count - 1] : 0);
        var stormCaught = random.Chance(_numbers.Storms);
        var mistaken = Mistaken[truly];
        var pick = (int)random.Between(0, mistaken.Length - 1);
        var other = pick < mistaken.Length ? mistaken[pick] : truly;
        var sky = calledRight && (truly != HazardWeather.Storm || stormCaught) ? truly : other;
        double off = ahead + 1;
        var middle = from + SixHours / 2;
        var airOff = (random.Fraction() * 2 - 1) * _numbers.Air * off;
        var windOff = 1 + (random.Fraction() * 2 - 1) * _numbers.Wind * off;
        return new ForecastPeriod(
            from,
            ahead,
            sky,
            _truth.Air(middle, altitude) + airOff,
            Math.Max(0, Strongest(from) * windOff));
    }

    /// <summary>The worst weather in the six hours from <paramref name="from"/>, each
    /// hour's.</summary>
    private HazardWeather Worst(double from)
    {
        var worst = 0;
        for (var hour = 0; hour < 6; hour += 1)
        {
            var weather = _truth.At(from + hour * 3600 + 1800);
            worst = Math.Max(worst, Array.IndexOf(Worse, weather));
        }
        return worst < Worse.Length ? Worse[worst] : HazardWeather.Clear;
    }

    /// <summary>The strongest steady wind in the six hours from <paramref name="from"/>, each
    /// hour's.</summary>
    private double Strongest(double from)
    {
        double strongest = 0;
        for (var hour = 0; hour < 6; hour += 1)
        {
            strongest = Math.Max(strongest, _truth.Wind(from + hour * 3600 + 1800));
        }
        return strongest;
    }

    /// <summary>How sure Base Camp's forecaster is of a day: less the further ahead, and less again
    /// of a day it calls snow or a storm, which forecasts get wrong more often
    /// (weather.forecast-precipitation-harder). The general model says nothing of it. TypeScript's
    /// <c>confidence()</c>, renamed: a method called <c>Confidence</c> would hide the type it gives
    /// back inside this class.</summary>
    private Confidence? ConfidenceOf(int ahead, IReadOnlyList<ForecastPeriod> periods)
    {
        if (_forecaster == Forecaster.General)
        {
            return null;
        }
        Confidence[] levels = [Confidence.High, Confidence.Medium, Confidence.Low];
        var falling = periods.Any(period => period.Sky is HazardWeather.Snow or HazardWeather.Storm) ? 1 : 0;
        return levels[Math.Min(levels.Length - 1, ahead + falling)];
    }
}

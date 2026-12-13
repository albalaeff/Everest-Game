namespace Everest.Simulation;

/// <summary>The coldest and the warmest the air gets in a day, in °C.</summary>
public sealed record AirDay(double Min, double Max);

/// <summary>The air's numbers, from the knowledge base (#260): a day's coldest and warmest at Base
/// Camp's weather station in each weather (weather.icefall-air-*), the hours of the day they come
/// at (weather.icefall-coldest-hour, -warmest-hour), how many degrees colder it is a kilometre
/// higher (weather.premonsoon-lapse-rate), and the station's altitude, in metres
/// (weather.base-camp-station-altitude).</summary>
/// <param name="Days">Each weather's day: every weather has one.</param>
public sealed record AirNumbers(
    IReadOnlyDictionary<HazardWeather, AirDay> Days,
    double Coldest,
    double Warmest,
    double Lapse,
    double Station);

/// <summary>
/// The air's temperature on the mountain (#260), as a thermometer reads it in the shade: coldest
/// as the sun comes up and warmest at midday, a day's range by its weather, and colder the higher
/// it is. Its day is the Base Camp weather station's: the air warms fast in the morning's sun and
/// cools fast through the late afternoon, then slowly through the night
/// (weather.base-camp-daily-cycle). So it rises from the coldest along a curve that flattens
/// towards the warmest, and falls from there along one that flattens towards the next sunrise.
/// The weather meter reads it, Base Camp's station, and the body feels it (#272): four operations
/// only, as the simulation core's maths are.
/// </summary>
public sealed class AirTemperature
{
    private const double SecondsAnHour = 3600;
    private const double HoursADay = 24;
    private const double MetresAKilometre = 1000;

    private readonly AirNumbers _numbers;

    public AirTemperature(AirNumbers numbers)
    {
        var (coldest, warmest, lapse) = (numbers.Coldest, numbers.Warmest, numbers.Lapse);
        var day = HoursADay;
        var ordered = numbers.Days.Values.All(range => range.Min <= range.Max);
        if (!(ordered && 0 <= coldest && coldest < warmest && warmest < day && lapse >= 0))
        {
            throw new ArgumentException("The air has to warm from its coldest hour to its warmest within a day");
        }
        _numbers = numbers;
    }

    /// <summary>The air's temperature, in °C, <paramref name="altitude"/> metres up,
    /// <paramref name="timeOfDay"/> seconds after midnight, in <paramref name="weather"/>.</summary>
    public double At(double timeOfDay, HazardWeather weather, double altitude)
    {
        var (min, max) = _numbers.Days[weather];
        var higher = (altitude - _numbers.Station) / MetresAKilometre;
        return min + (max - min) * Warmed(timeOfDay) - _numbers.Lapse * higher;
    }

    /// <summary>What Base Camp's weather station reads, <paramref name="timeOfDay"/> seconds after
    /// midnight in <paramref name="weather"/>.</summary>
    public double Station(double timeOfDay, HazardWeather weather) => At(timeOfDay, weather, _numbers.Station);

    /// <summary>How far the air has warmed at <paramref name="timeOfDay"/>, from 0 at the day's
    /// coldest to 1 at its warmest: the morning's rise slows as it nears the top, and the fall after
    /// it slows towards sunrise.</summary>
    private double Warmed(double timeOfDay)
    {
        var (coldest, warmest) = (_numbers.Coldest, _numbers.Warmest);
        var day = HoursADay;
        var hour = (((timeOfDay / SecondsAnHour) % day) + day) % day;
        var rising = warmest - coldest;
        if (hour >= coldest && hour < warmest)
        {
            var leftToRise = 1 - (hour - coldest) / rising;
            return 1 - leftToRise * leftToRise;
        }
        var leftToFall = 1 - ((hour - warmest + day) % day) / (day - rising);
        return leftToFall * leftToFall;
    }
}

using System;

namespace Everest.Core;

/// <summary>
/// The wind round the eye in the Icefall (#407), until the core's own weather comes over (#399):
/// its speed as today's game works it out (`Wind.steady`, `DayWarmth`), the weather's own and what
/// the sun's warmth adds by day, gusting in the slow waves today's 2D picture gusts in (`Gust`);
/// the way it blows; and how much snow it lifts off the ground and how high.
///
/// The way: the valley's day wind blows up it (weather.khumbu-valley-winds), and so do the jet
/// stream's westerlies on a day of strong wind or a storm, since the Icefall climbs east to the
/// Western Cwm (weather.icefall-wind-direction); the still of a clear night drains weakly down it.
/// As the sun warms the ice in the morning the wind turns through a cross wind over the ladders
/// (route.icefall-wind) until the day's wind is up, and back at dusk. The world's −z is up the
/// valley, and its x across it.
/// </summary>
public sealed class IcefallWind
{
    private const double KilometresAnHour = 3.6;

    /// <summary>How far the gusts swing round the steady wind, a share of it, by weather: today's
    /// 2D picture's (`Gust.SWING` over `Gust.MEAN`).</summary>
    private static double Gustiness(WeatherKind weather) => weather switch
    {
        WeatherKind.Clear => 0.08 / 0.12,
        WeatherKind.Cloud => 0.10 / 0.18,
        WeatherKind.Snow => 0.18 / 0.30,
        WeatherKind.Wind => 0.35 / 0.62,
        _ => 0.30 / 0.78,
    };

    /// <summary>How far, in radians, the gusts swing the wind's way to either side.</summary>
    private const double Wander = 0.3;

    /// <summary>The highest the blowing snow rides in a storm: over the eyes, which the WMO puts at
    /// 1.8 m (weather.blowing-snow-height), as a share of that.</summary>
    private const double HighestDrift = 1.4;

    /// <summary>The drifting snow at its lowest, just over the threshold: the grains hopping along
    /// the snow, in metres.</summary>
    private const double LowestDrift = 0.1;

    private readonly double _still;
    private readonly double _thermal;
    private readonly double _snow;
    private readonly double _strong;
    private readonly double _storm;
    private readonly double _gust;
    private readonly double _from;
    private readonly double _peak;
    private readonly double _until;
    private readonly double _sunUnderCloud;
    private readonly double _sunInSnow;
    private readonly double _breeze;
    private readonly double _meter;
    private readonly Knowledge.Span _dry;
    private readonly Knowledge.Span _wet;
    private readonly double _eyes;
    private readonly double _summitDay;
    private readonly double _jetStream;

    public IcefallWind(Knowledge knowledge)
    {
        _still = knowledge.Number("weather.icefall-wind-still");
        _thermal = knowledge.Number("weather.icefall-wind-thermal");
        _snow = knowledge.Number("weather.icefall-wind-snow");
        _strong = knowledge.Number("weather.icefall-wind-strong");
        _storm = knowledge.Number("weather.icefall-wind-storm");
        _gust = knowledge.Number("weather.icefall-gust");
        _from = knowledge.Number("hazards.warmth-from");
        _peak = knowledge.Number("hazards.warmth-peak");
        _until = knowledge.Number("hazards.warmth-until");
        _sunUnderCloud = knowledge.Number("hazards.sun-under-cloud");
        _sunInSnow = knowledge.Number("hazards.sun-in-snow");
        _breeze = knowledge.Range("weather.beaufort-light-breeze").Min;
        _meter = knowledge.Number("gear.wind-meter-chill-factor");
        _dry = knowledge.Range("weather.snow-drift-threshold-dry");
        _wet = knowledge.Range("weather.snow-drift-threshold-wet");
        _eyes = knowledge.Number("weather.blowing-snow-height");
        _summitDay = knowledge.Number("weather.safe-summit-wind");
        _jetStream = knowledge.Number("weather.jet-stream-wind");
        if (!(_from < _peak && _peak < _until && _still >= 0 && _thermal >= 0 && _gust > 0 && _meter > 0 && _dry.Min > 0 && _wet.Min > 0 && _summitDay > 0 && _jetStream > 0))
        {
            throw new ArgumentException("The wind's numbers have to rise through the day and its thresholds be over nothing");
        }
    }

    /// <summary>The lowest wind a climber feels on the face, in km/h: under it, the air is calm.</summary>
    public double Breeze => _breeze;

    /// <summary>The steady wind a pocket meter reads in the Icefall at <paramref name="hour"/> in
    /// <paramref name="weather"/>, in km/h: today's `Wind.steady`.</summary>
    public double Steady(double hour, WeatherKind weather)
    {
        var weathers = weather switch
        {
            WeatherKind.Snow => _snow,
            WeatherKind.Wind => _strong,
            WeatherKind.Storm => _storm,
            _ => _still,
        };
        return weathers + _thermal * Warmth(hour, weather);
    }

    /// <summary>The sun's warmth on the ice, 0 in the night to 1 at a clear day's warmest hour:
    /// today's `DayWarmth.at`.</summary>
    public double Warmth(double hour, WeatherKind weather)
    {
        var h = ((hour % 24) + 24) % 24;
        var ofTheDay = h <= _from || h >= _until ? 0 : h < _peak ? (h - _from) / (_peak - _from) : (_until - h) / (_until - _peak);
        var sun = weather switch
        {
            WeatherKind.Cloud => _sunUnderCloud,
            WeatherKind.Snow or WeatherKind.Storm => _sunInSnow,
            _ => 1,
        };
        return ofTheDay * sun;
    }

    /// <summary>The wind at a moment, <paramref name="seconds"/> into the picture, in km/h: the
    /// steady wind gusting and lulling, never past the gust that takes a climber off balance
    /// (weather.icefall-gust) unless the steady wind is past it already.</summary>
    public double At(double hour, WeatherKind weather, double seconds)
    {
        var steady = Steady(hour, weather);
        var speed = steady * (1 + Gustiness(weather) * Wave(seconds));
        return Math.Clamp(speed, 0, Math.Max(_gust, steady));
    }

    /// <summary>Which way the wind blows at a moment: a unit vector in the world's (x, z).</summary>
    public (double X, double Z) Towards(double hour, WeatherKind weather, double seconds)
    {
        // From down the valley (0) through a cross wind (π/2) to up it (π).
        var turned = weather is WeatherKind.Clear or WeatherKind.Cloud
            ? Math.PI * Smooth(Math.Clamp(_thermal * Warmth(hour, weather) / Math.Max(_still, 1e-9), 0, 1))
            : Math.PI;
        var angle = turned + Wander * Wave(seconds * 0.7 + 40);
        return (-Math.Sin(angle), Math.Cos(angle));
    }

    /// <summary>How much of the snow on the ground a wind of <paramref name="speed"/> km/h at the
    /// meter lifts, 0 to 1: none under the threshold, all the loose snow at twice it. The threshold
    /// is the wind 10 m up that sets snow moving (Li and Pomeroy 1997; the meter reads two thirds of
    /// it, gear.wind-meter-chill-factor): new snow, falling or just fallen, goes at dry snow's
    /// lowest; a day of strong wind's old dry snow at dry snow's middle; and a clear or cloudy
    /// spring day's snow, crusted by the sun, at wet snow's middle.</summary>
    public double Lift(double speed, WeatherKind weather)
    {
        var threshold = Threshold(weather);
        return Math.Clamp((speed / KilometresAnHour * _meter - threshold) / threshold, 0, 1);
    }

    /// <summary>How hard a wind of <paramref name="speed"/> km/h drives the snow it lifts, 0 just at
    /// the threshold to 1 at four times it, where the blowing snow is over the eyes.</summary>
    public double Strength(double speed, WeatherKind weather)
    {
        var threshold = Threshold(weather);
        return Math.Clamp((speed / KilometresAnHour * _meter - threshold) / (3 * threshold), 0, 1);
    }

    /// <summary>How high over the ground the snow a wind of <paramref name="speed"/> km/h lifts
    /// rides, in metres: the grains hopping along the snow just over the threshold, a metre or so in
    /// a strong wind, and over the eyes in a storm; nothing under the threshold.</summary>
    public double DriftHeight(double speed, WeatherKind weather) =>
        Lift(speed, weather) <= 0 ? 0 : LowestDrift + (HighestDrift * _eyes - LowestDrift) * Math.Pow(Strength(speed, weather), 1.5);

    /// <summary>The wind over the summits round the Western Cwm, in km/h: the jet stream's on a day
    /// of strong wind or a storm (weather.jet-stream-wind), a summit day's on any other
    /// (weather.safe-summit-wind).</summary>
    public double OverTheSummits(WeatherKind weather) => weather is WeatherKind.Wind or WeatherKind.Storm ? _jetStream : _summitDay;

    /// <summary>How hard the summits stream their plumes of snow (weather.jet-stream-plumes), 0 to
    /// 1: fully in the jet stream; on a calmer day by the square of its wind's share of the jet
    /// stream's, since the snow a wind carries grows faster than the wind; and none while it snows,
    /// with the summits in the cloud.</summary>
    public double Plumes(WeatherKind weather)
    {
        if (weather == WeatherKind.Snow)
        {
            return 0;
        }
        var share = Math.Min(OverTheSummits(weather) / _jetStream, 1);
        return share * share;
    }

    private double Threshold(WeatherKind weather) => weather switch
    {
        WeatherKind.Snow or WeatherKind.Storm => _dry.Min,
        WeatherKind.Wind => (_dry.Min + _dry.Max) / 2,
        _ => (_wet.Min + _wet.Max) / 2,
    };

    /// <summary>Today's 2D gusts' waves (`Gust.at`): −1 to 1 over the seconds, in three slow
    /// sines.</summary>
    private static double Wave(double seconds) =>
        0.5 * Math.Sin(0.23 * seconds) + 0.33 * Math.Sin(0.61 * seconds + 1.3) + 0.17 * Math.Sin(1.7 * seconds + 0.4);

    private static double Smooth(double share) => share * share * (3 - 2 * share);
}

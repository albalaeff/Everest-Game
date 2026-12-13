using System;
using Everest.Content;
using Everest.Simulation;

namespace Everest.Core;

/// <summary>
/// The wind round the eye in the Icefall (#407): its steady speed the core's <see cref="Wind"/>
/// (#409), the weather's own and what the sun's warmth adds by day, gusting in the slow waves
/// today's 2D picture gusts in (`Gust`); the way it blows; and how much snow it lifts off the
/// ground and how high.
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
    private static double Gustiness(HazardWeather weather) => weather switch
    {
        HazardWeather.Clear => 0.08 / 0.12,
        HazardWeather.Cloud => 0.10 / 0.18,
        HazardWeather.Snow => 0.18 / 0.30,
        HazardWeather.Wind => 0.35 / 0.62,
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
    private readonly Wind _wind;
    private readonly DayWarmth _warmth;
    private readonly double _breeze;
    private readonly double _meter;
    private readonly KnowledgeRange _dry;
    private readonly KnowledgeRange _wet;
    private readonly double _eyes;
    private readonly double _summitDay;
    private readonly double _jetStream;

    public IcefallWind(KnowledgeBase knowledge)
    {
        _still = knowledge.Number("weather.icefall-wind-still");
        _thermal = knowledge.Number("weather.icefall-wind-thermal");
        _warmth = new DayWarmth(
            new WarmthHours(knowledge.Number("hazards.warmth-from"), knowledge.Number("hazards.warmth-peak"), knowledge.Number("hazards.warmth-until")),
            new SunShares(knowledge.Number("hazards.sun-under-cloud"), knowledge.Number("hazards.sun-in-snow")));
        _breeze = knowledge.Range("weather.beaufort-light-breeze").Min;
        _wind = new Wind(
            new WindNumbers(
                Still: _still,
                Thermal: _thermal,
                Snow: knowledge.Number("weather.icefall-wind-snow"),
                Strong: knowledge.Number("weather.icefall-wind-strong"),
                Storm: knowledge.Number("weather.icefall-wind-storm"),
                Gust: knowledge.Number("weather.icefall-gust"),
                Scale: new WindScale(
                    Breeze: _breeze,
                    Fresh: knowledge.Range("weather.beaufort-fresh-breeze").Min,
                    Strong: knowledge.Range("weather.beaufort-near-gale").Min,
                    Gale: knowledge.Range("weather.beaufort-gale").Min)),
            _warmth);
        _meter = knowledge.Number("gear.wind-meter-chill-factor");
        _dry = knowledge.Range("weather.snow-drift-threshold-dry");
        _wet = knowledge.Range("weather.snow-drift-threshold-wet");
        _eyes = knowledge.Number("weather.blowing-snow-height");
        _summitDay = knowledge.Number("weather.safe-summit-wind");
        _jetStream = knowledge.Number("weather.jet-stream-wind");
        if (!(_meter > 0 && _dry.Min > 0 && _wet.Min > 0 && _summitDay > 0 && _jetStream > 0))
        {
            throw new ArgumentException("The wind's numbers can't be under nothing, nor its thresholds nothing");
        }
    }

    /// <summary>The lowest wind a climber feels on the face, in km/h: under it, the air is calm.</summary>
    public double Breeze => _breeze;

    /// <summary>The steady wind a pocket meter reads in the Icefall at <paramref name="hour"/> in
    /// <paramref name="weather"/>, in km/h: the core's <see cref="Wind.Steady"/>.</summary>
    public double Steady(double hour, HazardWeather weather) => _wind.Steady(SecondsOf(hour), weather);

    /// <summary>The sun's warmth on the ice, 0 in the night to 1 at a clear day's warmest hour:
    /// the core's <see cref="DayWarmth"/>, at <paramref name="hour"/> of the day.</summary>
    public double Warmth(double hour, HazardWeather weather) => _warmth.At(SecondsOf(hour), weather);

    private static double SecondsOf(double hour) => (((hour % 24) + 24) % 24) * 3600;

    /// <summary>The wind at a moment, <paramref name="seconds"/> into the picture, in km/h: the
    /// steady wind gusting and lulling, never past the gust that takes a climber off balance
    /// (weather.icefall-gust) unless the steady wind is past it already.</summary>
    public double At(double hour, HazardWeather weather, double seconds)
    {
        var steady = Steady(hour, weather);
        var speed = steady * (1 + Gustiness(weather) * Wave(seconds));
        return Math.Clamp(speed, 0, _wind.Gust(SecondsOf(hour), weather));
    }

    /// <summary>Which way the wind blows at a moment: a unit vector in the world's (x, z).</summary>
    public (double X, double Z) Towards(double hour, HazardWeather weather, double seconds)
    {
        // From down the valley (0) through a cross wind (π/2) to up it (π).
        var turned = weather is HazardWeather.Clear or HazardWeather.Cloud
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
    public double Lift(double speed, HazardWeather weather)
    {
        var threshold = Threshold(weather);
        return Math.Clamp((speed / KilometresAnHour * _meter - threshold) / threshold, 0, 1);
    }

    /// <summary>How hard a wind of <paramref name="speed"/> km/h drives the snow it lifts, 0 just at
    /// the threshold to 1 at four times it, where the blowing snow is over the eyes.</summary>
    public double Strength(double speed, HazardWeather weather)
    {
        var threshold = Threshold(weather);
        return Math.Clamp((speed / KilometresAnHour * _meter - threshold) / (3 * threshold), 0, 1);
    }

    /// <summary>How high over the ground the snow a wind of <paramref name="speed"/> km/h lifts
    /// rides, in metres: the grains hopping along the snow just over the threshold, a metre or so in
    /// a strong wind, and over the eyes in a storm; nothing under the threshold.</summary>
    public double DriftHeight(double speed, HazardWeather weather) =>
        Lift(speed, weather) <= 0 ? 0 : LowestDrift + (HighestDrift * _eyes - LowestDrift) * Math.Pow(Strength(speed, weather), 1.5);

    /// <summary>The wind over the summits round the Western Cwm, in km/h: the jet stream's on a day
    /// of strong wind or a storm (weather.jet-stream-wind), a summit day's on any other
    /// (weather.safe-summit-wind).</summary>
    public double OverTheSummits(HazardWeather weather) => weather is HazardWeather.Wind or HazardWeather.Storm ? _jetStream : _summitDay;

    /// <summary>How hard the summits stream their plumes of snow (weather.jet-stream-plumes), 0 to
    /// 1: fully in the jet stream; on a calmer day by the square of its wind's share of the jet
    /// stream's, since the snow a wind carries grows faster than the wind; and none while it snows,
    /// with the summits in the cloud.</summary>
    public double Plumes(HazardWeather weather)
    {
        if (weather == HazardWeather.Snow)
        {
            return 0;
        }
        var share = Math.Min(OverTheSummits(weather) / _jetStream, 1);
        return share * share;
    }

    private double Threshold(HazardWeather weather) => weather switch
    {
        HazardWeather.Snow or HazardWeather.Storm => _dry.Min,
        HazardWeather.Wind => (_dry.Min + _dry.Max) / 2,
        _ => (_wet.Min + _wet.Max) / 2,
    };

    /// <summary>Today's 2D gusts' waves (`Gust.at`): −1 to 1 over the seconds, in three slow
    /// sines.</summary>
    private static double Wave(double seconds) =>
        0.5 * Math.Sin(0.23 * seconds) + 0.33 * Math.Sin(0.61 * seconds + 1.3) + 0.17 * Math.Sin(1.7 * seconds + 0.4);

    private static double Smooth(double share) => share * share * (3 - 2 * share);
}

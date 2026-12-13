using System;
using System.Linq;
using Everest.Content;
using Everest.Simulation;

namespace Everest.Core;

/// <summary>
/// The air's temperature at Base Camp's weather station (#407), as today's game works it out
/// (`AirTemperature.station`) until the core's own comes over (#399): a day's coldest at sunrise
/// and warmest at midday by the weather (weather.icefall-air-*), rising fast through the morning
/// and falling slowly through the night. The snow reads it for the ice crystals that glitter in the
/// cold of a clear, calm morning.
/// </summary>
public sealed class IcefallAir
{
    private const double Day = 24;

    private readonly double _coldest;
    private readonly double _warmest;
    private readonly KnowledgeRange[] _days;

    public IcefallAir(KnowledgeBase knowledge)
    {
        _coldest = knowledge.Number("weather.icefall-coldest-hour");
        _warmest = knowledge.Number("weather.icefall-warmest-hour");
        _days = [.. Enum.GetValues<HazardWeather>().Select(weather => knowledge.Range($"weather.icefall-air-{weather.ToString().ToLowerInvariant()}"))];
        if (!(_coldest >= 0 && _coldest < _warmest && _warmest < Day))
        {
            throw new ArgumentException("The air has to warm from its coldest hour to its warmest within a day");
        }
    }

    /// <summary>The air at the station, in °C, at <paramref name="hour"/> in <paramref name="weather"/>.</summary>
    public double At(double hour, HazardWeather weather)
    {
        var day = _days[(int)weather];
        return day.Min + (day.Max - day.Min) * Warmed(hour);
    }

    /// <summary>How far the air has warmed, 0 at the day's coldest to 1 at its warmest: the
    /// morning's rise slows as it nears the top, and the fall after it slows towards sunrise.</summary>
    private double Warmed(double hour)
    {
        var h = ((hour % Day) + Day) % Day;
        var rising = _warmest - _coldest;
        if (h >= _coldest && h < _warmest)
        {
            var rest = 1 - (h - _coldest) / rising;
            return 1 - rest * rest;
        }
        var left = 1 - ((h - _warmest + Day) % Day) / (Day - rising);
        return left * left;
    }
}

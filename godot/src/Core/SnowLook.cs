using System;
using Everest.Content;
using Everest.Simulation;

namespace Everest.Core;

/// <summary>
/// What the snow in the air is like in a weather (#407): how much of it falls, what falls and how
/// fast, and the ice crystals glittering in a clear, calm, cold morning.
///
/// The spring's snow in the Khumbu comes as graupel from the afternoon's convective showers
/// (weather.premonsoon-graupel): white pellets 1 to 5 mm across (weather.graupel-size), falling 0.8
/// to 2.4 m/s (weather.graupel-fall-speed). A storm's snow comes as flakes, up to 14 mm across
/// (weather.snowflake-size) and slower (weather.snowflake-fall-speed). Cloud lets a few flakes
/// down; a day of strong wind has a clear sky and drops none. Diamond dust, crystals a tenth of a
/// millimetre across that show only where they flash, falls from a clear sky in calm air under
/// about −10 °C (weather.diamond-dust-air).
/// </summary>
public sealed record SnowLook(
    HazardWeather Weather,
    double Falling,
    (double Min, double Max) Size,
    (double Min, double Max) Fall,
    double Crystals)
{
    /// <summary>The crystals' size across, in metres (weather.diamond-dust-size), and how fast they
    /// fall, slowest to fastest, in m/s (weather.diamond-dust-fall-speed): so slowly that they seem
    /// to hang in the air.</summary>
    public double CrystalSize { get; init; }

    public (double Min, double Max) CrystalFall { get; init; }

    /// <summary>The share of a full snowfall's flakes that falls from cloud: a few, drifting.</summary>
    private const double Flurries = 0.12;

    /// <summary>How many degrees under the crystals' air they're all there, and as many over it
    /// they're all gone.</summary>
    private const double CrystalDegrees = 1;

    public static SnowLook Of(HazardWeather weather, double hour, IcefallAir air, IcefallWind wind, KnowledgeBase knowledge)
    {
        var flakes = weather == HazardWeather.Storm;
        var size = knowledge.Range(flakes ? "weather.snowflake-size" : "weather.graupel-size");
        var fall = knowledge.Range(flakes ? "weather.snowflake-fall-speed" : "weather.graupel-fall-speed");
        var falling = weather switch
        {
            HazardWeather.Snow or HazardWeather.Storm => 1,
            HazardWeather.Cloud => Flurries,
            _ => 0.0,
        };
        var crystals = 0.0;
        if (weather == HazardWeather.Clear && wind.Steady(hour, weather) < wind.Breeze)
        {
            var under = knowledge.Number("weather.diamond-dust-air") - air.At(hour, weather);
            crystals = Math.Clamp(0.5 + under / (2 * CrystalDegrees), 0, 1);
        }
        var crystalFall = knowledge.Range("weather.diamond-dust-fall-speed");
        return new SnowLook(weather, falling, (size.Min / 1000, size.Max / 1000), (fall.Min, fall.Max), crystals)
        {
            CrystalSize = knowledge.Number("weather.diamond-dust-size") / 1000,
            CrystalFall = (crystalFall.Min, crystalFall.Max),
        };
    }

    /// <summary>The look <paramref name="share"/> of the way from this one to <paramref name="to"/>,
    /// as the sky turns from one weather to the next: the amounts between the two, and the kind of
    /// snow the next weather's once it's halfway there.</summary>
    public SnowLook Toward(SnowLook to, double share)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(share, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(share, 1);
        var next = share >= 0.5 ? to : this;
        return next with
        {
            Falling = Falling + (to.Falling - Falling) * share,
            Crystals = Crystals + (to.Crystals - Crystals) * share,
        };
    }
}

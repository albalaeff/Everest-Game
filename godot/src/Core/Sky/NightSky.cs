using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>A planet in the sky: its way in the world, its V magnitude and its colour.</summary>
public sealed record Wanderer(string Name, V3 Way, double Magnitude, V3 Colour);

/// <summary>The Moon in the sky: its way in the world, its width's half in radians, how much of it is
/// lit, how bright it is (V), and the way the Sun lights it from.</summary>
public sealed record MoonView(V3 Way, double Radius, double Lit, double Magnitude, V3 Sunward);

/// <summary>The sky at a moment: the turn from the world's ways to the stars' (ICRS), the Sun's way,
/// the Moon, and the planets.</summary>
public sealed record SkyView(Turn WorldToStars, V3 Sun, MoonView Moon, IReadOnlyList<Wanderer> Planets)
{
    /// <summary>The way in the world to a star whose way in ICRS is <paramref name="star"/>.</summary>
    public V3 Seen(V3 star) => WorldToStars.Back.Of(star);
}

/// <summary>
/// The real sky over the Khumbu Icefall at a moment of the mountain's clock (#525): the stars
/// turned by the Earth's precession to the date and by its turning to the hour, over Base Camp's
/// latitude and longitude, in the world's own directions (<see cref="SkyCompass"/>); the Sun, the
/// Moon (from where the climber stands on the Earth, which moves it by up to a degree) and the
/// planets where they are that night.
/// </summary>
public static class NightSky
{
    /// <summary>Where the sky is seen from: the map's origin by Base Camp (godot/terrain/survey.json),
    /// degrees north and east, and its height in metres.</summary>
    public const double Latitude = 28.0;
    public const double Longitude = 86.86;
    public const double Height = 5400;

    /// <summary>The planets' colours, by their B−V (the Astronomical Almanac's).</summary>
    private static readonly Dictionary<string, double> PlanetColours = new()
    {
        ["mercury"] = 0.93,
        ["venus"] = 0.82,
        ["mars"] = 1.36,
        ["jupiter"] = 0.83,
        ["saturn"] = 1.04,
        ["uranus"] = 0.56,
    };

    private static readonly Dictionary<string, V3> Colours = PlanetColours.ToDictionary(pair => pair.Key, pair => StarLight.Colour(pair.Value));

    private const double Degree = Math.PI / 180;
    private const double MoonRadius = 1737.4;
    private const double EarthRadius = 6378.14;

    /// <summary>The sky at <paramref name="hours"/> past midnight in Nepal on <paramref name="date"/>.</summary>
    public static SkyView At(DateOnly date, double hours)
    {
        var day = SkyClock.JulianDay(date, hours);
        var sidereal = Earth.SiderealTime(day) + Longitude;
        var overhead = Earth.Overhead(sidereal, Latitude);
        var precession = Earth.Precession(day);
        var world = SkyCompass.Frame;
        var worldToStars = world.Then(overhead.Back).Then(precession.Back);
        // A way in the equator of date, in the world.
        V3 Seen(V3 way) => world.Back.Of(overhead.Of(way));

        var sun = SolarSystem.Sun(day);
        var moon = SolarSystem.Moon(day);
        var from = Observer(sidereal);
        var moonFrom = moon.Way * moon.Distance - from;
        var sunward = (sun.Way * sun.Distance - moon.Way * moon.Distance).Normalized();
        var phase = SolarSystem.PhaseAngle(sun, moon.Way, moon.Distance);
        var moonView = new MoonView(
            Seen(moonFrom.Normalized()),
            Math.Asin(MoonRadius / moonFrom.Length),
            SolarSystem.Lit(phase),
            moon.Magnitude,
            Seen(sunward));
        var planets = SolarSystem.Planets
            .Select(name =>
            {
                var planet = SolarSystem.Planet(name, day);
                return new Wanderer(name, Seen(planet.Way), planet.Magnitude, Colours[name]);
            })
            .ToArray();
        return new SkyView(worldToStars, Seen(sun.Way), moonView, planets);
    }

    /// <summary>Where Base Camp is, from the Earth's centre, in the equator of date, in kilometres
    /// (Meeus, Astronomical Algorithms, chapter 11).</summary>
    private static V3 Observer(double sidereal)
    {
        var latitude = Latitude * Degree;
        var u = Math.Atan(0.99664719 * Math.Tan(latitude));
        var high = Height / (EarthRadius * 1000);
        var across = Math.Cos(u) + high * Math.Cos(latitude);
        var up = 0.99664719 * Math.Sin(u) + high * Math.Sin(latitude);
        var (sin, cos) = Math.SinCos(sidereal * Degree);
        return new V3(across * cos, across * sin, up) * EarthRadius;
    }
}

using System;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>
/// The Earth under the stars (#525): how far it has turned (sidereal time), how its axis has
/// moved since J2000 (precession), and the sky over a place on it. The stars' catalogue is in ICRS
/// (J2000's equator and equinox); the sky over Everest is turned from it by the precession to the
/// date, then by the Earth's turning to the hour, then by the place's latitude.
///
/// Nutation and aberration, under a hundredth of a degree, and the air's refraction near the horizon
/// (a quarter of a degree at the horizon at 5,400 m, where the peaks stand anyway) are left out.
/// </summary>
public static class Earth
{
    private const double Degree = Math.PI / 180;
    private const double Arcsecond = Degree / 3600;

    /// <summary>Greenwich mean sidereal time at <paramref name="julianDay"/> (universal time), in
    /// degrees from 0 to 360: the IAU 1982 expression.</summary>
    public static double SiderealTime(double julianDay)
    {
        var days = julianDay - SkyClock.J2000;
        var t = days / SkyClock.Century;
        var degrees = 280.46061837 + 360.98564736629 * days + 0.000387933 * t * t - t * t * t / 38710000;
        return ((degrees % 360) + 360) % 360;
    }

    /// <summary>The turn from J2000's equator and equinox (ICRS) to the mean equator and equinox of
    /// <paramref name="julianDay"/>: the IAU 1976 precession (Lieske et al. 1977).</summary>
    public static Turn Precession(double julianDay)
    {
        var t = SkyClock.Centuries(julianDay);
        var zeta = (2306.2181 * t + 0.30188 * t * t + 0.017998 * t * t * t) * Arcsecond;
        var z = (2306.2181 * t + 1.09468 * t * t + 0.018203 * t * t * t) * Arcsecond;
        var theta = (2004.3109 * t - 0.42665 * t * t - 0.041833 * t * t * t) * Arcsecond;
        return Turn.R3(-zeta).Then(Turn.R2(theta)).Then(Turn.R3(-z));
    }

    /// <summary>The mean obliquity of the ecliptic at <paramref name="julianDay"/>, in radians.</summary>
    public static double Obliquity(double julianDay)
    {
        var t = SkyClock.Centuries(julianDay);
        return (23.439291 - 0.0130042 * t) * Degree;
    }

    /// <summary>The turn from the equator and equinox of date to the sky over a place at
    /// <paramref name="latitude"/> (degrees north) where the local sidereal time is
    /// <paramref name="localSidereal"/> degrees: its axes east, north and up.</summary>
    public static Turn Overhead(double localSidereal, double latitude)
    {
        // Turned by the sidereal time, a body's parts are (cos δ cos H, −cos δ sin H, sin δ), H its
        // hour angle: x toward the meridian on the equator, y east of it, z the pole.
        var (sin, cos) = Math.SinCos(latitude * Degree);
        var hours = Turn.R3(localSidereal * Degree);
        var east = hours.Y;
        var north = hours.Z * cos - hours.X * sin;
        var up = hours.Z * sin + hours.X * cos;
        return new Turn(east, north, up);
    }

    /// <summary>The way to a body on the celestial sphere: right ascension and declination in degrees.</summary>
    public static V3 Way(double rightAscension, double declination)
    {
        var (sinA, cosA) = Math.SinCos(rightAscension * Degree);
        var (sinD, cosD) = Math.SinCos(declination * Degree);
        return new V3(cosD * cosA, cosD * sinA, sinD);
    }
}

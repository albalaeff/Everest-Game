using System;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>A body of the solar system as the Earth's centre sees it: its way in the equator and
/// equinox of date, how far it is, in kilometres, and how bright, in V magnitudes.</summary>
public readonly record struct Body(V3 Way, double Distance, double Magnitude);

/// <summary>
/// The Sun, the Moon and the planets a climber can see (#525), worked out from their mean
/// orbits as Paul Schlyter's "How to compute planetary positions" gives them, with the largest
/// perturbations of the Moon, Jupiter, Saturn and Uranus: to a minute of arc or two from 1900 to
/// 2100, the Moon to four, an eighth of its width. Their brightness by their distances and phases,
/// Saturn's by its rings' tilt too. All in the ecliptic and equinox of date, turned to the equator of date.
/// </summary>
public static class SolarSystem
{
    private const double Degree = Math.PI / 180;
    private const double AstronomicalUnit = 149_597_870.7;
    private const double EarthRadius = 6378.14;

    /// <summary>The planets bright enough to see, by name: Mercury to Saturn, and Uranus at the edge
    /// of seeing under the darkest sky.</summary>
    public static readonly string[] Planets = ["mercury", "venus", "mars", "jupiter", "saturn", "uranus"];

    private sealed record Orbit(double Node, double NodeRate, double Tilt, double TiltRate, double Perihelion, double PerihelionRate, double Size, double SizeRate, double Eccentricity, double EccentricityRate, double Anomaly, double AnomalyRate)
    {
        public (double Node, double Tilt, double Perihelion, double Size, double Eccentricity, double Anomaly) At(double day) =>
            (Node + NodeRate * day, Tilt + TiltRate * day, Perihelion + PerihelionRate * day, Size + SizeRate * day, Eccentricity + EccentricityRate * day, Anomaly + AnomalyRate * day);
    }

    private static readonly Orbit Mercury = new(48.3313, 3.24587E-5, 7.0047, 5.00E-8, 29.1241, 1.01444E-5, 0.387098, 0, 0.205635, 5.59E-10, 168.6562, 4.0923344368);
    private static readonly Orbit Venus = new(76.6799, 2.46590E-5, 3.3946, 2.75E-8, 54.8910, 1.38374E-5, 0.723330, 0, 0.006773, -1.302E-9, 48.0052, 1.6021302244);
    private static readonly Orbit Mars = new(49.5574, 2.11081E-5, 1.8497, -1.78E-8, 286.5016, 2.92961E-5, 1.523688, 0, 0.093405, 2.516E-9, 18.6021, 0.5240207766);
    private static readonly Orbit Jupiter = new(100.4542, 2.76854E-5, 1.3030, -1.557E-7, 273.8777, 1.64505E-5, 5.20256, 0, 0.048498, 4.469E-9, 19.8950, 0.0830853001);
    private static readonly Orbit Saturn = new(113.6634, 2.38980E-5, 2.4886, -1.081E-7, 339.3939, 2.97661E-5, 9.55475, 0, 0.055546, -9.499E-9, 316.9670, 0.0334442282);
    private static readonly Orbit Uranus = new(74.0005, 1.3978E-5, 0.7733, 1.9E-8, 96.6612, 3.0565E-5, 19.18171, -1.55E-8, 0.047318, 7.45E-9, 142.5905, 0.011725806);

    /// <summary>Days from Schlyter's day 0, 1999 December 31 at 0:00 universal time.</summary>
    private static double Day(double julianDay) => julianDay - 2451543.5;

    /// <summary>The Sun, from the Earth's centre.</summary>
    public static Body Sun(double julianDay)
    {
        var (longitude, distance) = SunAt(Day(julianDay));
        var way = Equatorial(Ecliptic(longitude, 0), julianDay);
        return new Body(way, distance * AstronomicalUnit, -26.74);
    }

    /// <summary>The Moon, from the Earth's centre: its way, its distance, and its brightness by its phase.</summary>
    public static Body Moon(double julianDay)
    {
        var day = Day(julianDay);
        var node = Wrap(125.1228 - 0.0529538083 * day);
        var tilt = 5.1454;
        var perigee = Wrap(318.0634 + 0.1643573223 * day);
        var size = 60.2666;
        var eccentricity = 0.054900;
        var anomaly = Wrap(115.3654 + 13.0649929509 * day);
        var (x, y, z) = InSpace(node, tilt, perigee, size, eccentricity, anomaly);
        var longitude = Math.Atan2(y, x) / Degree;
        var latitude = Math.Atan2(z, Math.Sqrt(x * x + y * y)) / Degree;
        var distance = Math.Sqrt(x * x + y * y + z * z);

        // The largest perturbations, by the Sun's and the Moon's mean anomalies, the Moon's mean
        // elongation and its argument of latitude.
        var sunAnomaly = Wrap(356.0470 + 0.9856002585 * day);
        var sunLongitude = Wrap(sunAnomaly + 282.9404 + 4.70935E-5 * day);
        var moonLongitude = Wrap(anomaly + perigee + node);
        var elongation = (moonLongitude - sunLongitude) * Degree;
        var argument = (moonLongitude - node) * Degree;
        var (ms, mm) = (sunAnomaly * Degree, anomaly * Degree);
        longitude += -1.274 * Math.Sin(mm - 2 * elongation)
            + 0.658 * Math.Sin(2 * elongation)
            - 0.186 * Math.Sin(ms)
            - 0.059 * Math.Sin(2 * mm - 2 * elongation)
            - 0.057 * Math.Sin(mm - 2 * elongation + ms)
            + 0.053 * Math.Sin(mm + 2 * elongation)
            + 0.046 * Math.Sin(2 * elongation - ms)
            + 0.041 * Math.Sin(mm - ms)
            - 0.035 * Math.Sin(elongation)
            - 0.031 * Math.Sin(mm + ms)
            - 0.015 * Math.Sin(2 * argument - 2 * elongation)
            + 0.011 * Math.Sin(mm - 4 * elongation);
        latitude += -0.173 * Math.Sin(argument - 2 * elongation)
            - 0.055 * Math.Sin(mm - argument - 2 * elongation)
            - 0.046 * Math.Sin(mm + argument - 2 * elongation)
            + 0.033 * Math.Sin(argument + 2 * elongation)
            + 0.017 * Math.Sin(2 * mm + argument);
        distance += -0.58 * Math.Cos(mm - 2 * elongation) - 0.46 * Math.Cos(2 * elongation);

        var way = Equatorial(Ecliptic(longitude, latitude), julianDay);
        var kilometres = distance * EarthRadius;
        var phase = PhaseAngle(Sun(julianDay), way, kilometres);
        var degrees = phase / Degree;
        // Its brightness by its phase angle (Allen's Astrophysical Quantities).
        var magnitude = -12.73 + 0.026 * degrees + 4E-9 * Math.Pow(degrees, 4);
        return new Body(way, kilometres, magnitude);
    }

    /// <summary>The angle at the Moon between the Sun and the Earth, in radians: 0 when it's full.</summary>
    public static double PhaseAngle(Body sun, V3 moonWay, double moonDistance)
    {
        var elongation = sun.Way.AngleTo(moonWay);
        return Math.Atan2(sun.Distance * Math.Sin(elongation), moonDistance - sun.Distance * Math.Cos(elongation));
    }

    /// <summary>How much of the Moon's face is lit, 0 new to 1 full.</summary>
    public static double Lit(double phaseAngle) => (1 + Math.Cos(phaseAngle)) / 2;

    /// <summary>A planet, from the Earth's centre, by name (<see cref="Planets"/>).</summary>
    public static Body Planet(string name, double julianDay)
    {
        var day = Day(julianDay);
        var orbit = name switch
        {
            "mercury" => Mercury,
            "venus" => Venus,
            "mars" => Mars,
            "jupiter" => Jupiter,
            "saturn" => Saturn,
            "uranus" => Uranus,
            _ => throw new ArgumentException($"No planet is called {name}", nameof(name)),
        };
        var e = orbit.At(day);
        var (x, y, z) = InSpace(e.Node, e.Tilt, e.Perihelion, e.Size, e.Eccentricity, e.Anomaly);
        var r = Math.Sqrt(x * x + y * y + z * z);
        var longitude = Math.Atan2(y, x) / Degree;
        var latitude = Math.Atan2(z, Math.Sqrt(x * x + y * y)) / Degree;

        // Jupiter's and Saturn's pull on each other, and theirs on Uranus.
        var mj = Jupiter.At(day).Anomaly * Degree;
        var msat = Saturn.At(day).Anomaly * Degree;
        var mu = Uranus.At(day).Anomaly * Degree;
        if (name == "jupiter")
        {
            longitude += -0.332 * Math.Sin(2 * mj - 5 * msat - 67.6 * Degree)
                - 0.056 * Math.Sin(2 * mj - 2 * msat + 21 * Degree)
                + 0.042 * Math.Sin(3 * mj - 5 * msat + 21 * Degree)
                - 0.036 * Math.Sin(mj - 2 * msat)
                + 0.022 * Math.Cos(mj - msat)
                + 0.023 * Math.Sin(2 * mj - 3 * msat + 52 * Degree)
                - 0.016 * Math.Sin(mj - 5 * msat - 69 * Degree);
        }
        else if (name == "saturn")
        {
            longitude += 0.812 * Math.Sin(2 * mj - 5 * msat - 67.6 * Degree)
                - 0.229 * Math.Cos(2 * mj - 4 * msat - 2 * Degree)
                + 0.119 * Math.Sin(mj - 2 * msat - 3 * Degree)
                + 0.046 * Math.Sin(2 * mj - 6 * msat - 69 * Degree)
                + 0.014 * Math.Sin(mj - 3 * msat + 32 * Degree);
            latitude += -0.020 * Math.Cos(2 * mj - 4 * msat - 2 * Degree)
                + 0.018 * Math.Sin(2 * mj - 6 * msat - 49 * Degree);
        }
        else if (name == "uranus")
        {
            longitude += 0.040 * Math.Sin(msat - 2 * mu + 6 * Degree)
                + 0.035 * Math.Sin(msat - 3 * mu + 33 * Degree)
                - 0.015 * Math.Sin(mj - mu + 20 * Degree);
        }
        var heliocentric = Ecliptic(longitude, latitude) * r;

        // From the Earth: the planet less where the Earth is, the Sun's way turned round.
        var (sunLongitude, sunDistance) = SunAt(day);
        var sun = Ecliptic(sunLongitude, 0) * sunDistance;
        var seen = heliocentric + sun;
        var distance = seen.Length;
        var phase = Math.Acos(Math.Clamp((r * r + distance * distance - sunDistance * sunDistance) / (2 * r * distance), -1, 1)) / Degree;
        var near = 5 * Math.Log10(r * distance);
        // Their brightness by their phase angles, as the Astronomical Almanac works it out (Mallama
        // and Hilton 2018), Saturn's with its rings' tilt.
        var magnitude = near + name switch
        {
            "mercury" => -0.613 + phase * (6.328E-2 + phase * (-1.6336E-3 + phase * (3.3644E-5 + phase * (-3.4265E-7 + phase * (1.6893E-9 - 3.0334E-12 * phase))))),
            "venus" => -4.384 + phase * (-1.044E-3 + phase * (3.687E-4 + phase * (-2.814E-6 + 8.938E-9 * phase))),
            "mars" => -1.601 + phase * (2.267E-2 - 1.302E-4 * phase),
            "jupiter" => -9.395 + phase * (-3.7E-4 + 6.16E-4 * phase),
            "saturn" => Saturnian(seen, day, phase),
            _ => -7.110 + phase * (6.587E-3 + 1.045E-4 * phase),
        };
        return new Body(Equatorial(seen.Normalized(), julianDay), distance * AstronomicalUnit, magnitude);
    }

    /// <summary>Saturn's brightness at a unit distance, its globe and its rings by how far the rings
    /// are tilted toward the Earth.</summary>
    private static double Saturnian(V3 seen, double day, double phase)
    {
        var longitude = Math.Atan2(seen.Y, seen.X);
        var latitude = Math.Atan2(seen.Z, Math.Sqrt(seen.X * seen.X + seen.Y * seen.Y));
        var tilt = 28.06 * Degree;
        var node = (169.51 + 3.82E-5 * day) * Degree;
        var rings = Math.Abs(Math.Asin(Math.Sin(latitude) * Math.Cos(tilt) - Math.Cos(latitude) * Math.Sin(tilt) * Math.Sin(longitude - node)));
        return -8.914 - 1.825 * Math.Sin(rings) + 0.026 * phase - 0.378 * Math.Sin(rings) * Math.Exp(-2.25 * phase);
    }

    /// <summary>The Sun's ecliptic longitude in degrees and its distance in astronomical units.</summary>
    private static (double Longitude, double Distance) SunAt(double day)
    {
        var perihelion = 282.9404 + 4.70935E-5 * day;
        var eccentricity = 0.016709 - 1.151E-9 * day;
        var anomaly = Wrap(356.0470 + 0.9856002585 * day);
        var eccentric = Eccentric(anomaly * Degree, eccentricity);
        var x = Math.Cos(eccentric) - eccentricity;
        var y = Math.Sqrt(1 - eccentricity * eccentricity) * Math.Sin(eccentric);
        return (Math.Atan2(y, x) / Degree + perihelion, Math.Sqrt(x * x + y * y));
    }

    /// <summary>Where a body on an orbit is, in the ecliptic of date, in the orbit's units.</summary>
    private static (double X, double Y, double Z) InSpace(double node, double tilt, double perihelion, double size, double eccentricity, double anomaly)
    {
        var eccentric = Eccentric(Wrap(anomaly) * Degree, eccentricity);
        var xv = size * (Math.Cos(eccentric) - eccentricity);
        var yv = size * Math.Sqrt(1 - eccentricity * eccentricity) * Math.Sin(eccentric);
        var v = Math.Atan2(yv, xv);
        var r = Math.Sqrt(xv * xv + yv * yv);
        var (n, i, along) = (node * Degree, tilt * Degree, v + perihelion * Degree);
        return (
            r * (Math.Cos(n) * Math.Cos(along) - Math.Sin(n) * Math.Sin(along) * Math.Cos(i)),
            r * (Math.Sin(n) * Math.Cos(along) + Math.Cos(n) * Math.Sin(along) * Math.Cos(i)),
            r * Math.Sin(along) * Math.Sin(i));
    }

    /// <summary>Kepler's equation for the eccentric anomaly, by Newton's method.</summary>
    private static double Eccentric(double anomaly, double eccentricity)
    {
        var e = anomaly + eccentricity * Math.Sin(anomaly) * (1 + eccentricity * Math.Cos(anomaly));
        for (var step = 0; step < 8; step++)
        {
            e -= (e - eccentricity * Math.Sin(e) - anomaly) / (1 - eccentricity * Math.Cos(e));
        }
        return e;
    }

    private static V3 Ecliptic(double longitude, double latitude)
    {
        var (sinL, cosL) = Math.SinCos(longitude * Degree);
        var (sinB, cosB) = Math.SinCos(latitude * Degree);
        return new V3(cosB * cosL, cosB * sinL, sinB);
    }

    /// <summary>A way in the ecliptic of date, in the equator of date.</summary>
    private static V3 Equatorial(V3 ecliptic, double julianDay) => Turn.R1(-Earth.Obliquity(julianDay)).Of(ecliptic);

    private static double Wrap(double degrees) => ((degrees % 360) + 360) % 360;
}

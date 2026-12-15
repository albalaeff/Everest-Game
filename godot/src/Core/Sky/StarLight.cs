using System;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>
/// How bright the sky's points of light are drawn, and in what colour (#525). The sky's own
/// light at night, the game's zenith at midnight, is a dark high site's: <see cref="NightSky"/> V
/// magnitudes a square arcsecond. A star's light, and the Milky Way's, are drawn in the same
/// measure, so a star of V 6 against that sky is what it is to the eye there, and the faintest that
/// show are near the naked eye's limit. Through twilight the sky the game draws is far darker than the
/// real one, so stars fade by the sun's height as they do in a real twilight, the brightest last
/// (<see cref="Faintest"/>), and the air dims and reddens them near the horizon
/// (<see cref="Through"/>).
/// </summary>
public static class StarLight
{
    /// <summary>The sky's brightness at the zenith on a moonless night at a dark site high up, V
    /// magnitudes a square arcsecond: airglow, zodiacal light and the faint stars together, about
    /// 21.9 at the best observatories' sites, which are lower than Everest's 5,400 m.</summary>
    public const double NightSky = 21.9;

    /// <summary>How much the air dims a star overhead, V magnitudes for red, green and blue: at
    /// 5,400 m half the air of sea level is below, so about half its Rayleigh scattering and less
    /// haze than any observatory (Mauna Kea's V is 0.11).</summary>
    public static readonly V3 Extinction = new(0.06, 0.10, 0.17);

    private const double Arcsecond = Math.PI / (180 * 3600);

    /// <summary>The light a star of V 0 sends to the eye, in the game's radiance times steradians, when
    /// the night's zenith is drawn at <paramref name="zenith"/> (its luminance).</summary>
    public static double ZeroMagnitude(double zenith) => zenith * Math.Pow(10, 0.4 * NightSky) * Arcsecond * Arcsecond;

    /// <summary>The radiance, in the game's measure, of a sky <paramref name="magnitudes"/> V a square
    /// arcsecond bright, when the night's zenith is <paramref name="zenith"/>.</summary>
    public static double Radiance(double magnitudes, double zenith) => zenith * Math.Pow(10, -0.4 * (magnitudes - NightSky));

    /// <summary>The faintest star the eye picks out with the sun <paramref name="sunHeight"/> degrees
    /// above the horizon (below it when negative), in V magnitudes: the first stars at the end of
    /// civil twilight, the constellations at the end of nautical, at astronomical twilight's end
    /// magnitude 7, the naked eye's limit on a dark, clear night high up; Venus alone with the sun a
    /// little up. Stars fade out over the last <see cref="Fade"/> magnitudes before it.</summary>
    public static double Faintest(double sunHeight)
    {
        ReadOnlySpan<(double Height, double Magnitude)> points =
        [
            (-18, 7.0), (-15, 6.2), (-12, 5.2), (-9, 4.0), (-6, 2.3), (-4, 1.0), (-2, -0.5), (0, -2.2), (5, -4.0), (10, -6.0),
        ];
        return Along(points, sunHeight);
    }

    /// <summary>How many magnitudes brighter than <see cref="Faintest"/> a star shows in full: fainter,
    /// it fades out, as the eye loses it.</summary>
    public const double Fade = 0.8;

    /// <summary>The sky's brightness overhead with the sun <paramref name="sunHeight"/> degrees above
    /// the horizon, V magnitudes a square arcsecond: the night's at astronomical twilight's end; through
    /// twilight as Patat and others (2006) measured it at Paranal; by day a high site's deep blue.</summary>
    public static double SkyBrightness(double sunHeight)
    {
        ReadOnlySpan<(double Height, double Magnitude)> points =
        [
            (-18, NightSky), (-15, 20.0), (-12, 18.0), (-9, 15.0), (-6, 12.0), (-3, 9.5), (0, 7.5), (5, 6.0), (15, 5.0), (90, 4.5),
        ];
        return Along(points, sunHeight);
    }

    /// <summary>The Moon's lit face, V magnitudes a square arcsecond: its light, <paramref name="magnitude"/>,
    /// spread over the part of its disc, <paramref name="radius"/> radians across, that's lit,
    /// <paramref name="lit"/> of it. The full Moon's is about 3.4; a thin crescent's far fainter, lit
    /// from the side.</summary>
    public static double MoonFace(double magnitude, double radius, double lit)
    {
        var area = Math.PI * Math.Pow(radius / Arcsecond, 2) * Math.Max(lit, 0.002);
        return magnitude + 2.5 * Math.Log10(area);
    }

    /// <summary>How bright the Moon's lit face is, as a radiance of the game's, against a sky whose
    /// zenith is drawn at <paramref name="zenith"/> (its luminance) and is really <paramref name="sky"/>
    /// V magnitudes a square arcsecond: as much brighter than the sky as it really is. By day that's
    /// a pale disc a few times the blue's; at night millions of times the sky's, which the sky
    /// shader draws no brighter than <see cref="MoonAtMost"/> a pixel.</summary>
    public static double MoonRadiance(double face, double sky, double zenith) => zenith * Math.Pow(10, 0.4 * (sky - face));

    /// <summary>The brightest a pixel of the Moon is drawn: past white at the night's exposure, so it
    /// glows a little round its edge, as the eye sees the Moon glow at night; its face at night, and
    /// a thin crescent's pixels, which it may fill only partly.</summary>
    public const double MoonAtMost = 3.0;

    /// <summary>How bright the Earth's light makes the Moon's dark part (earthshine) beside its lit
    /// face at night, as the eye sees it: an ashen disc, brightest round new moon.</summary>
    public const double Earthshine = 0.003;

    private static double Along(ReadOnlySpan<(double Height, double Magnitude)> points, double height)
    {
        if (height <= points[0].Height)
        {
            return points[0].Magnitude;
        }
        for (var i = 1; i < points.Length; i++)
        {
            if (height <= points[i].Height)
            {
                var (a, b) = (points[i - 1], points[i]);
                return a.Magnitude + (b.Magnitude - a.Magnitude) * (height - a.Height) / (b.Height - a.Height);
            }
        }
        return points[^1].Magnitude;
    }

    /// <summary>How much air a star <paramref name="height"/> degrees up shines through, in air masses
    /// overhead (Kasten and Young 1989).</summary>
    public static double AirMass(double height)
    {
        var h = Math.Max(height, -1);
        return 1 / (Math.Sin(h * Math.PI / 180) + 0.50572 * Math.Pow(h + 6.07995, -1.6364));
    }

    /// <summary>How much of a star's red, green and blue light comes through the air from
    /// <paramref name="height"/> degrees up.</summary>
    public static V3 Through(double height)
    {
        var mass = AirMass(height);
        return new V3(Math.Pow(10, -0.4 * Extinction.X * mass), Math.Pow(10, -0.4 * Extinction.Y * mass), Math.Pow(10, -0.4 * Extinction.Z * mass));
    }

    /// <summary>A star's colour by its B−V, in linear sRGB of luminance 1: its temperature by
    /// Ballesteros (2012), the colour of a black body that hot, seen by an eye adapted to daylight's
    /// white (D65).</summary>
    public static V3 Colour(double bv)
    {
        var b = Math.Clamp(bv, -0.4, 2.0);
        var temperature = 4600 * (1 / (0.92 * b + 1.7) + 1 / (0.92 * b + 0.62));
        return BlackBody(temperature);
    }

    /// <summary>A star's colour, <paramref name="colour"/>, as the eye sees it at night when it's
    /// <paramref name="magnitude"/> bright: only the brightest show their colours fully, Antares and
    /// Arcturus orange, Rigel and Vega blue-white; by the third magnitude it's faint, and the faint
    /// stars look white, too dim for the eye's colour vision.</summary>
    public static V3 AsSeen(V3 colour, double magnitude)
    {
        var share = Math.Clamp(1 - (magnitude - 1) * 0.2125, 0.15, 1);
        return new V3(1, 1, 1) + (colour - new V3(1, 1, 1)) * share;
    }

    /// <summary>The colour of a black body at <paramref name="kelvin"/>, linear sRGB of luminance 1.</summary>
    public static V3 BlackBody(double kelvin)
    {
        double x = 0, y = 0, z = 0;
        for (var nm = 380.0; nm <= 780; nm += 5)
        {
            var metres = nm * 1e-9;
            var planck = 1 / (Math.Pow(metres, 5) * (Math.Exp(0.014387769 / (metres * kelvin)) - 1));
            var (cx, cy, cz) = Matching(nm);
            x += planck * cx;
            y += planck * cy;
            z += planck * cz;
        }
        var rgb = new V3(
            3.2404542 * x - 1.5371385 * y - 0.4985314 * z,
            -0.9692660 * x + 1.8760108 * y + 0.0415560 * z,
            0.0556434 * x - 0.2040259 * y + 1.0572252 * z);
        // Out of sRGB's gamut a little, for the reddest and the bluest: brought in toward white.
        var lowest = Math.Min(rgb.X, Math.Min(rgb.Y, rgb.Z));
        if (lowest < 0)
        {
            rgb -= new V3(lowest, lowest, lowest);
        }
        var luminance = 0.2126 * rgb.X + 0.7152 * rgb.Y + 0.0722 * rgb.Z;
        return rgb / luminance;
    }

    /// <summary>The CIE 1931 colour matching functions, as Wyman, Sloan and Shirley (2013) fit them.</summary>
    private static (double X, double Y, double Z) Matching(double nm)
    {
        static double G(double x, double mean, double below, double above)
        {
            var t = (x - mean) / (x < mean ? below : above);
            return Math.Exp(-0.5 * t * t);
        }
        return (
            1.056 * G(nm, 599.8, 37.9, 31.0) + 0.362 * G(nm, 442.0, 16.0, 26.7) - 0.065 * G(nm, 501.1, 20.4, 26.2),
            0.821 * G(nm, 568.8, 46.9, 40.5) + 0.286 * G(nm, 530.9, 16.3, 31.1),
            1.217 * G(nm, 437.0, 11.8, 36.0) + 0.681 * G(nm, 459.0, 26.0, 13.8));
    }
}

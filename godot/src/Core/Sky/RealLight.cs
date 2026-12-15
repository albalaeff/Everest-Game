using System;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>
/// The day's light by the real sun and the night's by the real Moon (#527). Today's light table
/// (`level/light.json`) has a sun of its own, rising up the valley at 06:00 and 78° high at noon,
/// and a fixed moonlight every night. Its colours, its sky's and its exposure by the sun's height
/// stay; they're read where the table's sun is as high as the real one, on the same side of noon,
/// and the light comes from where the real sun is: rising at 05:33 in the east-north-east on 20
/// April, due south and 74° up at noon. At night the light is the real Moon's, as bright as its
/// phase and height make it: none on a moonless night, the table's on a full Moon's; and the
/// eyes open wider in the dark, as far as <see cref="DarkAdapted"/>.
/// </summary>
public static class RealLight
{
    /// <summary>How far the night's exposure opens on a moonless night, at most: the eyes' dark
    /// adaptation, which the table's moonlit nights leave a little short.</summary>
    public const double DarkAdapted = 2;

    /// <summary>The full Moon's V magnitude, at which its light is the table's moonlight.</summary>
    public const double FullMoon = -12.7;

    /// <summary>The sun's height at which the table's light turns from its moonlight to the sun's,
    /// in degrees: between its rows at −5.3° and 0°.</summary>
    public const double SunTakesOver = -2.65;

    /// <summary>How many magnitudes the full Moon high up takes off the faintest stars the eye sees,
    /// its light filling the sky: from 7 to about 4.5. A quarter Moon's takes off less than one.</summary>
    public const double MoonDims = 2.5;

    /// <summary>The table's light under the real sky <paramref name="view"/>.</summary>
    public static LightTable.Hour Of(LightTable table, SkyView view)
    {
        var height = SkyCompass.Height(view.Sun);
        var morning = view.Sun.Dot(SkyCompass.East) >= 0;
        var hour = table.At(TableHour(table, height, morning));
        var sun = view.Sun.Normalized();
        if (height >= SunTakesOver)
        {
            return hour with { Sun = Array(sun), LightDirection = Array(sun) };
        }

        var moon = view.Moon;
        var share = MoonShare(moon.Magnitude, SkyCompass.Height(moon.Way));
        var light = Scaled(hour.LightColor, share);
        // The eyes open as far as the light's gone, up to DarkAdapted.
        var lit = Luminance(hour.LightColor) + Luminance(hour.Sky);
        var now = Luminance(light) + Luminance(hour.Sky);
        var opened = now > 0 ? Math.Clamp(lit / now, 1, DarkAdapted) : DarkAdapted;
        return hour with
        {
            Sun = Array(sun),
            LightDirection = Array(moon.Way.Normalized()),
            LightColor = light,
            Exposure = hour.Exposure * opened,
        };
    }

    /// <summary>How much of the table's moonlight the Moon gives, <paramref name="magnitude"/>
    /// bright and <paramref name="height"/> degrees up: the full Moon high all of it; a quarter Moon
    /// about a third, the eye making more of a little light than there is (the square root of its
    /// light's share); a thin crescent a few hundredths; nothing once it's set.</summary>
    public static double MoonShare(double magnitude, double height)
    {
        var light = Math.Pow(10, -0.4 * (magnitude - FullMoon));
        var up = Math.Clamp((height + 0.5) / 5, 0, 1);
        return Math.Min(1, Math.Sqrt(light)) * up * up * (3 - 2 * up);
    }

    /// <summary>True when <paramref name="light"/> is the Moon's, not the sun's.</summary>
    public static bool ByMoon(LightTable.Hour light) => SunHeight(light) < SunTakesOver;

    /// <summary>The hour at which the table's sun is <paramref name="height"/> degrees up, in the
    /// morning or in the evening.</summary>
    public static double TableHour(LightTable table, double height, bool morning)
    {
        // The table's sun climbs from midnight to noon and sinks after it.
        var (low, high) = morning ? (0.0, 12.0) : (24.0, 12.0);
        for (var step = 0; step < 40; step++)
        {
            var middle = (low + high) / 2;
            if (SunHeight(table.At(middle)) < height)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return (low + high) / 2;
    }

    /// <summary>How high the table's sun is at <paramref name="hour"/>, in degrees.</summary>
    public static double SunHeight(LightTable.Hour hour) => SkyCompass.Height(new V3(hour.Sun[0], hour.Sun[1], hour.Sun[2]));

    private static double[] Array(V3 way) => [way.X, way.Y, way.Z];

    private static double[] Scaled(double[] rgb, double share) => [rgb[0] * share, rgb[1] * share, rgb[2] * share];

    private static double Luminance(double[] rgb) => 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2];
}

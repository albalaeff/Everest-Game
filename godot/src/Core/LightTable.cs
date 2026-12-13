using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Everest.Core;

/// <summary>
/// The light by the hour on a clear day, as today's game lights its scene (`SceneLight`,
/// exported to `level/light.json` every quarter hour): where the sun is, the light that casts the
/// shadows (the moon's at night) and its colour, the sky's light and the snow's thrown back, the
/// sky's colour overhead and at the horizon, and the haze's. Read between the two
/// nearest quarters, so the sun moves by the mountain's clock as smoothly as it does in the game.
/// </summary>
public sealed class LightTable
{
    public sealed record Hour(
        double Time,
        double[] Sun,
        double[] LightDirection,
        double[] LightColor,
        double[] Sky,
        double[] Bounce,
        double[] Zenith,
        double[] Horizon,
        double[] Fog,
        double FogDensity,
        double Exposure,
        double Stars,
        double Disc);

    private readonly Hour[] _hours;

    public LightTable(IEnumerable<Hour> hours)
    {
        _hours = [.. hours.OrderBy(hour => hour.Time)];
        if (_hours.Length < 2)
        {
            throw new ArgumentException("A light table needs two hours at least.", nameof(hours));
        }
    }

    public static LightTable Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        static double[] Vector(JsonElement element) => [.. element.EnumerateArray().Select(value => value.GetDouble())];
        var hours = document.RootElement.GetProperty("hours").EnumerateArray().Select(hour => new Hour(
            hour.GetProperty("hour").GetDouble(),
            Vector(hour.GetProperty("sun")),
            Vector(hour.GetProperty("lightDir")),
            Vector(hour.GetProperty("lightColor")),
            Vector(hour.GetProperty("sky")),
            Vector(hour.GetProperty("bounce")),
            Vector(hour.GetProperty("zenith")),
            Vector(hour.GetProperty("horizon")),
            Vector(hour.GetProperty("fog")),
            hour.GetProperty("fogDensity").GetDouble(),
            hour.GetProperty("exposure").GetDouble(),
            hour.GetProperty("stars").GetDouble(),
            hour.GetProperty("disc").GetDouble()));
        return new LightTable(hours);
    }

    /// <summary>The light at <paramref name="time"/> hours past midnight, any day.</summary>
    public Hour At(double time)
    {
        var first = _hours[0].Time;
        var span = _hours[^1].Time - first;
        var t = first + (((time - first) % span) + span) % span;
        var after = Array.FindIndex(_hours, hour => hour.Time >= t);
        if (after <= 0)
        {
            return _hours[0];
        }
        var (a, b) = (_hours[after - 1], _hours[after]);
        var share = (t - a.Time) / (b.Time - a.Time);
        return new Hour(
            t,
            Direction(a.Sun, b.Sun, share),
            Direction(a.LightDirection, b.LightDirection, share),
            Mix(a.LightColor, b.LightColor, share),
            Mix(a.Sky, b.Sky, share),
            Mix(a.Bounce, b.Bounce, share),
            Mix(a.Zenith, b.Zenith, share),
            Mix(a.Horizon, b.Horizon, share),
            Mix(a.Fog, b.Fog, share),
            a.FogDensity + (b.FogDensity - a.FogDensity) * share,
            a.Exposure + (b.Exposure - a.Exposure) * share,
            a.Stars + (b.Stars - a.Stars) * share,
            a.Disc + (b.Disc - a.Disc) * share);
    }

    /// <summary>Hours past midnight from "HH:MM", or a number of hours.</summary>
    public static double ParseTime(string text)
    {
        var parts = text.Split(':');
        return parts.Length == 2
            ? int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture) + int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) / 60.0
            : double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static double[] Mix(double[] a, double[] b, double share) =>
        [.. a.Zip(b, (x, y) => x + (y - x) * share)];

    private static double[] Direction(double[] a, double[] b, double share)
    {
        var mixed = Mix(a, b, share);
        var length = Math.Sqrt(mixed.Sum(value => value * value));
        return length <= 1e-9 ? b : [.. mixed.Select(value => value / length)];
    }
}

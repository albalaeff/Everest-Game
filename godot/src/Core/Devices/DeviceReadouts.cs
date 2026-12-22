using System;
using System.Globalization;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>
/// The devices' readings as their screens write them (#486, today's <c>Readings</c>): the clock as
/// 24-hour time, a thermometer in degrees Celsius with a true minus sign, an altitude and a distance
/// in the language's numbers, an activity's time, and a segment screen's figures.
/// </summary>
public static class DeviceReadouts
{
    /// <summary>The minus sign, U+2212, as a reading prints it: a hyphen is a dash's height and width.</summary>
    public const string Minus = "−";

    private const double SecondsADay = 24 * 60 * 60;
    private const double MetresAKilometre = 1000;

    /// <summary>The clock's reading of <paramref name="seconds"/> since midnight.</summary>
    public static string Clock(double seconds) => MountainClock.Text(seconds);

    /// <summary>A time of day within the day: an arrival past midnight is the next day's hour.</summary>
    public static double Day(double seconds) => (seconds % SecondsADay + SecondsADay) % SecondsADay;

    /// <summary>A thermometer's reading of <paramref name="celsius"/>, to <paramref name="places"/>
    /// decimal places, with a true minus sign: a reading that rounds to nought has none.</summary>
    public static string Temperature(Language language, double celsius, int places = 0) => $"{Figures(language, celsius, places)} °C";

    /// <summary>A reading to <paramref name="places"/> decimal places with a true minus and the
    /// language's decimal mark, and no minus for a nought: a segment screen's figures too.</summary>
    public static string Figures(Language language, double value, int places)
    {
        var scale = Math.Pow(10, places);
        var rounded = Round(value * scale) / scale;
        var digits = Math.Abs(rounded).ToString("F" + places, CultureInfo.InvariantCulture);
        if (language.Write(0.5).Contains(','))
        {
            digits = digits.Replace('.', ',');
        }
        return $"{(rounded < 0 ? Minus : "")}{digits}";
    }

    /// <summary>The altimeter's reading of <paramref name="metres"/>, whole, with the thousands marked.</summary>
    public static string Altitude(Texts texts, double metres) => texts.Say("gps.metres", ("metres", Readouts.Altitude(texts.Language, metres)));

    /// <summary>A distance along the route: whole metres under a kilometre, and kilometres to a tenth
    /// from there.</summary>
    public static string Distance(Texts texts, double metres) => metres < MetresAKilometre
        ? texts.Say("gps.metres", ("metres", (int)Round(metres)))
        : texts.Say("gps.kilometres", ("kilometres", Round(metres / (MetresAKilometre / 10)) / 10));

    /// <summary>A number to the nearest whole one, a half up, as the screens round (JavaScript's
    /// <c>Math.round</c>): C#'s own rounds a half to the even one.</summary>
    public static double Round(double value) => Math.Floor(value + 0.5);

    /// <summary><paramref name="seconds"/> as whole hours and the minutes over.</summary>
    public static (int Hours, int Minutes) Duration(double seconds)
    {
        var hours = (int)Math.Floor(seconds / 3600);
        return (hours, (int)Math.Floor((seconds - hours * 3600) / 60));
    }

    /// <summary>An activity's time, <c>h:mm:ss</c>.</summary>
    public static string Timer(double seconds)
    {
        var whole = (long)Math.Max(0, Math.Floor(seconds));
        return string.Create(CultureInfo.InvariantCulture, $"{whole / 3600}:{whole % 3600 / 60:00}:{whole % 60:00}");
    }
}

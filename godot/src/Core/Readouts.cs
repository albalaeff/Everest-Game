using System;

namespace Everest.Core;

/// <summary>
/// The numbers the climb's own screen shows (#406), written as a climber reads them: the mountain's
/// clock to the minute, as a watch shows it, the altitude to the metre, as the language writes a
/// number, and a while as hours and minutes.
/// </summary>
public static class Readouts
{
    /// <summary>The clock at <paramref name="hour"/>, "06:24": the minute it is, not the one it nears.</summary>
    public static string Clock(double hour)
    {
        var minutes = (int)Math.Floor((hour % 24 + 24) % 24 * 60 + 1e-6) % (24 * 60);
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    /// <summary>An altitude to the metre, as <paramref name="language"/> writes it: 5,412 or 5 412.</summary>
    public static string Altitude(Language language, double metres) => language.Write(Math.Round(metres));

    /// <summary>A while of <paramref name="hours"/> as whole hours and minutes, to the nearest minute.</summary>
    public static (int Hours, int Minutes) Span(double hours)
    {
        var minutes = (int)Math.Round(Math.Max(0, hours) * 60);
        return (minutes / 60, minutes % 60);
    }

    /// <summary>A share of a whole as a whole percentage, 0 to 100.</summary>
    public static int Percent(double share) => (int)Math.Round(Math.Clamp(share, 0, 1) * 100);
}

using System;

namespace Everest.Core.Sky;

/// <summary>
/// The moment the sky is seen at, from the mountain's clock (#525): its date and hour are
/// Nepal's, five hours and three quarters ahead of universal time, and astronomy counts in Julian
/// days of universal time from the start of the year 4713 BC.
/// </summary>
public static class SkyClock
{
    /// <summary>How far Nepal's clocks are ahead of universal time, in hours.</summary>
    public const double Nepal = 5.75;

    /// <summary>The Julian day of 2000 January 1, 12:00, the epoch J2000.</summary>
    public const double J2000 = 2451545.0;

    /// <summary>Days in a Julian century.</summary>
    public const double Century = 36525.0;

    /// <summary>The Julian day of <paramref name="hours"/> past midnight in Nepal on <paramref name="date"/>,
    /// any number of hours, past 24 or below 0 too.</summary>
    public static double JulianDay(DateOnly date, double hours)
    {
        var midnight = new DateTime(date.Year, date.Month, date.Day, 0, 0, 0, DateTimeKind.Utc);
        var days = (midnight - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
        return J2000 + days + (hours - Nepal) / 24;
    }

    /// <summary>Julian centuries since J2000.</summary>
    public static double Centuries(double julianDay) => (julianDay - J2000) / Century;
}

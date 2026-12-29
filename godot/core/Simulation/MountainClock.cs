using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Everest.Simulation;

/// <summary>When an expedition's mountain time begins: a date, <c>YYYY-MM-DD</c>, and a time of
/// day, <c>HH:MM</c>.</summary>
public sealed record ClockStart(string Date, string Time);

/// <summary>
/// The mountain's time, as a rule of the core (docs/conventions/simulation-core.md → Real time): it
/// runs <c>compression</c> times faster than play, the knowledge base's <c>time.compression</c>,
/// and jumps over what camp skips, a night or a rest day. One clock serves the whole expedition, in
/// co-op too. It counts steps and never adds up fractions, so a long expedition doesn't drift.
/// </summary>
public sealed partial class MountainClock : IRule
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "mountain-clock";
    public const double SecondsADay = 24 * 60 * 60;

    private readonly double _compression;
    private ClockStart? _began;
    /// <summary>Seconds from the start day's midnight to the start time.</summary>
    private double _intoTheDay;
    private int _steps;
    private double _skipped;

    /// <summary><paramref name="compression"/> is how many times faster than play the mountain's time runs.</summary>
    public MountainClock(double compression)
    {
        if (!(compression > 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The mountain's time can't run {compression} times play's"));
        }
        _compression = compression;
    }

    public string Name => RuleName;

    /// <summary>A scenario's start state: the clock at its date and time, nothing played, nothing skipped.</summary>
    public static JsonElement StartState(ClockStart start) => JsonState.From(new ClockSave(start.Date, start.Time, 0, 0));

    /// <summary>A time of day, <paramref name="seconds"/> since midnight, written <c>HH:MM</c>: the
    /// form a start's time takes, and the clock's reading on the screen.</summary>
    public static string Text(double seconds)
    {
        var inTheDay = seconds - Math.Floor(seconds / SecondsADay) * SecondsADay;
        var hours = Math.Floor(inTheDay / 3600);
        var minutes = Math.Floor((inTheDay - hours * 3600) / 60);
        return string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{minutes:00}");
    }

    /// <summary>The date and time the expedition began at.</summary>
    public ClockStart Start => _began ?? throw new InvalidOperationException("The mountain clock hasn't started: load a state first");

    /// <summary>The mountain's seconds since the start: the play at the ratio, and the skips.</summary>
    public double Elapsed => _steps * _compression / SimulationClock.StepsPerSecond + _skipped;

    /// <summary>The mountain's seconds the expedition has lived through at the ratio, what camp
    /// skipped aside: a section took this long, whatever night was slept away before it (#258).</summary>
    public double Played => Elapsed - _skipped;

    /// <summary>The mountain's seconds a step of play takes, at the ratio: what camp skips aside.</summary>
    public double SecondsAStep => _compression * SimulationClock.StepSeconds;

    /// <summary>Days since the start date: 0 on it, 1 the next day.</summary>
    public double Day => Math.Floor(SinceMidnight / SecondsADay);

    /// <summary>Seconds since that day's midnight.</summary>
    public double TimeOfDay => SinceMidnight - Day * SecondsADay;

    /// <summary>Jumps the mountain's time forward, inside a step: the night or the rest day camp skips.</summary>
    public void Skip(double seconds)
    {
        if (!(seconds >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The mountain's time can't skip {seconds} seconds: it never runs back"));
        }
        _skipped += seconds;
    }

    public void Load(JsonElement state)
    {
        var save = JsonState.To<ClockSave>(state);
        if (save.Steps < 0 || !double.IsFinite(save.Skipped) || save.Skipped < 0)
        {
            throw new ArgumentException("Saved mountain clock counters must be non-negative and finite", nameof(state));
        }

        var intoTheDay = SecondsOf(save.Time);
        var began = new ClockStart(DateOf(save.Date), save.Time);
        _intoTheDay = intoTheDay;
        _began = began;
        _steps = save.Steps;
        _skipped = save.Skipped;
    }

    public JsonElement Save()
    {
        var (date, time) = Start;
        return JsonState.From(new ClockSave(date, time, _steps, _skipped));
    }

    /// <summary>Counts a step: the clock needs nothing else of it.</summary>
    public void Advance() => _steps += 1;

    void IRule.Advance(Moment moment) => Advance();

    private double SinceMidnight => _intoTheDay + Elapsed;

    private static string DateOf(string date)
    {
        var parts = DatePattern().Match(date);
        if (parts.Success)
        {
            var year = int.Parse(parts.Groups[1].Value, CultureInfo.InvariantCulture);
            var month = int.Parse(parts.Groups[2].Value, CultureInfo.InvariantCulture);
            var day = int.Parse(parts.Groups[3].Value, CultureInfo.InvariantCulture);
            var leap = year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);
            var days = month switch
            {
                2 => leap ? 29 : 28,
                4 or 6 or 9 or 11 => 30,
                _ => 31,
            };
            if (year > 0 && month is >= 1 and <= 12 && day >= 1 && day <= days)
            {
                return date;
            }
        }
        throw new ArgumentException($"{date} isn't a date of the form YYYY-MM-DD");
    }

    /// <summary>The seconds since midnight of a time of day, <c>HH:MM</c>: a start's, or the god mode's (#245).</summary>
    public static double SecondsOf(string time)
    {
        var parts = TimePattern().Match(time);
        if (!parts.Success)
        {
            throw new ArgumentException($"{time} isn't a time of day of the form HH:MM");
        }
        var hours = int.Parse(parts.Groups[1].Value, CultureInfo.InvariantCulture);
        var minutes = int.Parse(parts.Groups[2].Value, CultureInfo.InvariantCulture);
        if (hours > 23 || minutes > 59)
        {
            throw new ArgumentException($"{time} isn't a time of day of the form HH:MM");
        }
        return hours * 3600 + minutes * 60;
    }

    /// <summary>The clock's whole state, as saves keep it: its start, the steps played and the seconds skipped.</summary>
    private sealed record ClockSave(string Date, string Time, int Steps, double Skipped);

    [GeneratedRegex(@"^([0-9]{4})-([0-9]{2})-([0-9]{2})\z")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"^([0-9]{2}):([0-9]{2})\z")]
    private static partial Regex TimePattern();
}

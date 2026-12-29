using System;
using System.Collections.Generic;

namespace Everest.Core.Devices;

/// <summary>The watch's pages, in the order its up and down buttons turn them.</summary>
public enum WatchPage
{
    Altitude,
    Map,
    Arrival,
    Time,
}

/// <summary>The last fix the watch took: its reading, and the altitude, the place on the slope and how
/// far along the ground it was taken at.</summary>
public sealed record LastFix(GpsFix Reading, double Altitude, double X, double Y, double Along);

/// <summary>A stretch of the route the watch's activity recorded, as shares of the ground.</summary>
public sealed class TrackStretch(double from)
{
    public double From { get; private set; } = from;

    public double To { get; private set; } = from;

    /// <summary>Extends this recorded interval in either direction without losing covered ground.</summary>
    internal void Include(double along)
    {
        From = Math.Min(From, along);
        To = Math.Max(To, along);
    }
}

/// <summary>
/// The GPS watch's pages and its activity (#486, today's <c>WatchFace</c>, #284), as an outdoor watch
/// is worn and read: its round screen shows a page at a time, and its five buttons work as the real
/// one's (gear.watch-buttons). Up and down turn the pages: the altitude with the rate of climb and
/// what's still to climb; the route's profile with the track and the dot, the distance done and what's
/// left to Camp 1; the arrival there at the pace so far, against the sun; the time of day with the
/// activity's time and the sun's hour. Back goes to the first page, and start pauses the activity and
/// starts it again: paused, the watch records no time, no distance and no track, as a real one
/// doesn't. It takes a fix where it sees the sky, twice a second on the wrist and every frame while
/// it's looked at: the last one is what it shows under the ice.
/// </summary>
public sealed class WatchPages
{
    /// <summary>The seconds between two fixes on the wrist.</summary>
    public const double FixSeconds = 0.5;

    private readonly List<TrackStretch> _recorded = [new(0)];
    private double _nextFix;
    private bool _hasCurrentFix;
    private bool _trackNeedsFix;
    private double? _distanceBeforeFreshFix;
    private (double Seconds, double Metres) _skipped;
    private (double Elapsed, double Done, double Along)? _pausedAt;

    public WatchPage Page { get; private set; } = WatchPage.Altitude;

    /// <summary>The last fix it took, none before the first.</summary>
    public LastFix? Fix { get; private set; }

    public bool Paused => _pausedAt is not null;

    /// <summary>The stretches of the route the activity recorded, the last still growing while it runs.</summary>
    public IReadOnlyList<TrackStretch> Recorded => _recorded;

    /// <summary>The watch takes a fix where it sees the sky: twice a second on the wrist, and every
    /// frame while it's <paramref name="looked"/> at.</summary>
    public void Locate(double seconds, bool looked, Func<LastFix> reading)
    {
        _nextFix -= seconds;
        if (_nextFix > 0 && !looked)
        {
            return;
        }
        _nextFix = FixSeconds;
        var fix = reading();
        _hasCurrentFix = fix.Reading.Fix;
        if (_hasCurrentFix)
        {
            Fix = fix;
            if (!Paused && _distanceBeforeFreshFix is { } before)
            {
                _skipped.Metres += fix.Reading.Done - before;
                _distanceBeforeFreshFix = null;
            }
        }
    }

    /// <summary>What a press of cap <paramref name="name"/> does, at the activity's
    /// <paramref name="elapsed"/> seconds, on a route whose ground is <paramref name="ground"/> long.</summary>
    public void Press(string name, double elapsed, double ground)
    {
        if (name is "up" or "down")
        {
            var count = Enum.GetValues<WatchPage>().Length;
            Page = (WatchPage)((((int)Page + (name == "down" ? 1 : -1)) % count + count) % count);
        }
        else if (name == "back")
        {
            Page = WatchPage.Altitude;
        }
        else if (name == "start")
        {
            PauseOrGo(elapsed, ground);
        }
    }

    /// <summary>The distance the activity recorded: all of the route's but what was walked while it
    /// was paused, and nothing more while it is.</summary>
    public double Done(GpsFix fix) =>
        Math.Max(0, (_pausedAt?.Done ?? _distanceBeforeFreshFix ?? fix.Done) - _skipped.Metres);

    /// <summary>The activity's seconds: the climb's since it set off, but for the pauses.</summary>
    public double Timer(double elapsed) => Math.Max(0, (_pausedAt?.Elapsed ?? elapsed) - _skipped.Seconds);

    /// <summary>Records <paramref name="along"/>, a share of the ground, while the activity runs.</summary>
    public void Track(double along)
    {
        if (Paused || (_trackNeedsFix && !_hasCurrentFix))
        {
            return;
        }

        if (_trackNeedsFix)
        {
            _recorded.Add(new TrackStretch(along));
            _trackNeedsFix = false;
            return;
        }
        _recorded[^1].Include(along);
    }

    /// <summary>Start: pauses the activity, or starts it again where the climber is now.</summary>
    private void PauseOrGo(double elapsed, double ground)
    {
        var along = Fix is null ? 0 : Math.Clamp(Fix.Along / ground, 0, 1);
        var done = Fix?.Reading.Done ?? 0;
        if (_pausedAt is not { } paused)
        {
            _pausedAt = (elapsed, _distanceBeforeFreshFix ?? done, along);
            return;
        }
        _skipped.Seconds += Math.Max(0, elapsed - paused.Elapsed);
        // A retained display fix can be on the other side of a paused gap.
        _trackNeedsFix = !_hasCurrentFix;
        if (_trackNeedsFix)
        {
            _distanceBeforeFreshFix = paused.Done;
        }
        else
        {
            // Exclude route movement in either direction while the activity was paused.
            _skipped.Metres += done - paused.Done;
            _distanceBeforeFreshFix = null;
            _recorded.Add(new TrackStretch(along));
        }
        _pausedAt = null;
    }
}

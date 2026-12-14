using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Everest.Core.Devices;
using Godot;

namespace Everest.Devices;

/// <summary>
/// The GPS watch's round screen (#486, today's <c>WatchFace</c>, #284), as an outdoor watch is read: the
/// part of the route it's on along its top, a page at a time under it (<see cref="WatchPages"/>), the
/// page's dot at the bottom. The altitude, big, with the rate of climb and what's still to climb; the
/// route's profile with the track it recorded and the dot, the distance done and what's left to Camp 1;
/// the arrival there at the pace so far, against the sun; the time of day with the activity's time and
/// the sun's hour. ▲ and ▼ turn the pages, BACK goes to the first, START pauses the activity, LIGHT
/// lights it. With no sky it keeps its last fix, and says so.
/// </summary>
internal sealed class WatchFace : DeviceFace
{
    private static readonly Color Rim = new("#b1baab"), Mid = new("#c5cdbf"), Middle = new("#e3e9de"), Ink = new("#0d1b22");
    private static readonly Color LitRim = new("#c4d7e6"), LitMid = new("#dbeaf5"), LitMiddle = new("#f4fbff");
    private static readonly Color Late = new("#b3261e"), Early = new("#1d6b3a");

    /// <summary>The map's box on the glass, in millimetres.</summary>
    private const double MapLeft = 6, MapRight = 27, MapTop = 10.6, MapBottom = 19;

    private WatchPages _pages = new();
    private Shown _shown = new("", "", "", "", "", "", "", "", "", false, null, [], 0, false, false);

    public WatchFace(DeviceModel model, Node3D root, double pixelsAMillimetre)
        : base(model, root, pixelsAMillimetre)
    {
    }

    /// <summary>A new climb: a new activity, on the new climb's route.</summary>
    public void Forget()
    {
        _pages = new WatchPages();
        _profile = null;
        _dot = null;
    }

    public override void Press(string name, CapPress press, DeviceFrame frame)
    {
        if (press == CapPress.Down)
        {
            _pages.Press(name, frame.Readings.Elapsed, frame.Readings.Ground);
        }
    }

    protected override void Read(DeviceFrame frame)
    {
        var (readings, texts) = (frame.Readings, frame.Texts);
        _pages.Locate(frame.Seconds, frame.InHand, () => readings.Fix);
        var fix = _pages.Fix;
        if (fix is not null)
        {
            _pages.Track(Math.Clamp(fix.Along / readings.Ground, 0, 1));
        }
        if (!frame.InHand)
        {
            return;
        }
        var seen = readings.Gps.Fix;
        var none = texts.Say("gps.none");
        var camp = texts.Say("camp.camp-1");
        var reading = fix?.Reading;
        var where = fix is null || !seen ? texts.Say("gps.no-fix") : texts.Say("gps.where", ("part", texts.Say($"part.{reading!.Part}")));
        var (verdict, late) = Verdict(readings, texts, reading);
        _shown = new Shown(
            where,
            fix is null ? none : DeviceReadouts.Altitude(texts, fix.Altitude),
            reading?.Rate is { } rate ? texts.Say("gps.rate-value", ("rate", (int)DeviceReadouts.Round(rate))) : none,
            reading is null ? none : texts.Say("gps.metres", ("metres", (int)DeviceReadouts.Round(reading.ToClimb))),
            reading is null ? none : DeviceReadouts.Distance(texts, _pages.Done(reading)),
            reading is null ? none : DeviceReadouts.Distance(texts, reading.Left),
            reading?.Arrival is { } arrival ? DeviceReadouts.Clock(DeviceReadouts.Day(arrival)) : none,
            DeviceReadouts.Timer(_pages.Timer(readings.Elapsed)),
            readings.SunNow.State == SunState.Cold ? DeviceReadouts.Clock(readings.Sun.Sunrise) : texts.Say("gps.sun-on"),
            seen && fix is not null,
            verdict,
            [texts.Say("gps.altitude"), texts.Say("gps.rate"), texts.Say("gps.to-climb"), texts.Say("gps.done"), texts.Say("gps.left", ("camp", camp)),
                texts.Say("gps.arrival", ("camp", camp)), texts.Say("gps.time"), texts.Say("gps.timer"), texts.Say("gps.sun"), texts.Say("gps.paused")],
            readings.TimeOfDay,
            late,
            fix is not null);
        _profile ??= Map(readings.Profile);
        _dot = fix is null ? null : OnMap(fix.X, fix.Y);
    }

    /// <summary>When the sun comes onto the ice, and whether the pace so far gets the climber to the top
    /// before it: what they race through the Icefall (route.icefall-lessons).</summary>
    private static (string? Words, bool Late) Verdict(DeviceReadings readings, Texts texts, GpsFix? fix)
    {
        if (fix?.Arrival is not { } arrival || readings.SunNow.State != SunState.Cold)
        {
            return (null, false);
        }
        var now = readings.TimeOfDay;
        var until = DeviceReadouts.Day(readings.Sun.Sunrise - now);
        var after = arrival - (now + until);
        var (hours, minutes) = DeviceReadouts.Duration(Math.Abs(after));
        return (texts.Say(after > 0 ? "gps.late" : "gps.early", ("hours", hours), ("minutes", minutes.ToString("00", System.Globalization.CultureInfo.InvariantCulture))), after > 0);
    }

    private List<Vector2>? _profile;
    private (double West, double East, double Low, double High) _box;
    private Vector2? _dot;

    /// <summary>The route's ground on the map: it fills the box, foot to top.</summary>
    private List<Vector2> Map(IReadOnlyList<(double X, double Y)> profile)
    {
        var xs = profile.Select(point => point.X).ToList();
        var ys = profile.Select(point => point.Y).ToList();
        _box = (xs.Min(), xs.Max(), ys.Min(), ys.Max());
        return [.. profile.Select(point => OnMap(point.X, point.Y))];
    }

    private Vector2 OnMap(double x, double y)
    {
        var (west, east, low, high) = _box;
        var across = east - west is > 0 and var wide ? wide : 1;
        var up = high - low is > 0 and var tall ? tall : 1;
        return P(MapLeft + (x - west) / across * (MapRight - MapLeft), MapBottom - (y - low) / up * (MapBottom - MapTop));
    }

    protected override void Paint(Control canvas)
    {
        var lit = Lit;
        var middle = canvas.Size / 2;
        var radius = canvas.Size.X / 2;
        // The round glass, lighter towards the middle, a little above it.
        const int Rings = 14;
        for (var ring = 0; ring < Rings; ring++)
        {
            var share = ring / (float)(Rings - 1);
            var colour = share < 0.5f
                ? (lit ? LitRim : Rim).Lerp(lit ? LitMid : Mid, share * 2)
                : (lit ? LitMid : Mid).Lerp(lit ? LitMiddle : Middle, share * 2 - 1);
            canvas.DrawCircle(middle - new Vector2(0, P(2) * share), radius * (1 - share * 0.62f), colour, true, -1, true);
        }
        var shown = _shown;
        var ink = Ink;
        var dim = shown.Seen ? ink : new Color(ink, 0.3f);
        var labels = shown.Labels;
        if (labels.Count == 0)
        {
            return;
        }
        Words(canvas, _pages.Paused ? labels[9] : shown.Where, Face(_pages.Paused ? 800 : 600), 2.1, 7, 7.6, 19, ink, HorizontalAlignment.Center);
        switch (_pages.Page)
        {
            case WatchPage.Altitude:
                Big(canvas, labels[0], shown.Altitude, dim);
                Pair(canvas, labels[1], shown.Rate, labels[2], shown.ToClimb, dim);
                break;
            case WatchPage.Map:
                DrawMap(canvas, dim);
                Pair(canvas, labels[3], shown.Done, labels[4], shown.Left, dim);
                break;
            case WatchPage.Arrival:
                Big(canvas, labels[5], shown.Arrival, dim);
                if (shown.Verdict is { } verdict)
                {
                    Words(canvas, verdict, Face(700), 1.9, 5.5, 23.6, 22, shown.Seen ? (shown.Late ? Late : Early) : dim, HorizontalAlignment.Center);
                }
                break;
            case WatchPage.Time:
                Big(canvas, labels[6], DeviceReadouts.Clock(shown.TimeOfDay), ink);
                Pair(canvas, labels[7], shown.Timer, labels[8], shown.Sun, ink);
                break;
        }
        // The page's dot among the four.
        for (var page = 0; page < 4; page++)
        {
            var at = P(16.5 + (page - 1.5) * 1.6, 29.6);
            if (page == (int)_pages.Page)
            {
                canvas.DrawCircle(at, P(0.45), ink, true, -1, true);
            }
            else
            {
                canvas.DrawCircle(at, P(0.42), ink, false, P(0.16), true);
            }
        }
        // The glass's sheen, from the top left.
        canvas.DrawCircle(middle - new Vector2(P(4), P(5)), radius * 0.62f, new Color(1, 1, 1, 0.08f), true, -1, true);
    }

    private void Big(Control canvas, string label, string value, Color ink)
    {
        Words(canvas, label, Face(500), 1.9, 6, 12.2, 21, ink, HorizontalAlignment.Center);
        Words(canvas, value, Face(700), 5.6, 4.5, 18.8, 24, ink, HorizontalAlignment.Center);
    }

    /// <summary>Two readings side by side under the page's big one, each with its label.</summary>
    private void Pair(Control canvas, string firstLabel, string first, string secondLabel, string second, Color ink)
    {
        canvas.DrawLine(P(16.5, 21), P(16.5, 26.6), new Color(ink, 0.35f), P(0.14));
        Words(canvas, firstLabel, Face(500), 1.45, 5.5, 22.6, 10.4, ink, HorizontalAlignment.Center);
        Words(canvas, first, Face(700), 2.3, 5.5, 25.6, 10.4, ink, HorizontalAlignment.Center);
        Words(canvas, secondLabel, Face(500), 1.45, 17.1, 22.6, 10.4, ink, HorizontalAlignment.Center);
        Words(canvas, second, Face(700), 2.3, 17.1, 25.6, 10.4, ink, HorizontalAlignment.Center);
    }

    /// <summary>The route's profile, faint, the track the activity recorded over it, and the dot.</summary>
    private void DrawMap(Control canvas, Color ink)
    {
        if (_profile is not { Count: > 1 } profile)
        {
            return;
        }
        canvas.DrawPolyline([.. profile], new Color(ink, 0.3f), P(0.3), true);
        var total = 0.0;
        var lengths = new double[profile.Count];
        for (var at = 1; at < profile.Count; at++)
        {
            total += profile[at].DistanceTo(profile[at - 1]);
            lengths[at] = total;
        }
        foreach (var stretch in _pages.Recorded)
        {
            var line = Part(profile, lengths, stretch.From * total, stretch.To * total);
            if (line.Count > 1)
            {
                canvas.DrawPolyline([.. line], ink, P(0.62), true);
            }
        }
        if (_dot is { } dot)
        {
            canvas.DrawCircle(dot, P(0.85), ink, true, -1, true);
            canvas.DrawCircle(dot, P(0.4), Lit ? LitMiddle : Middle, true, -1, true);
        }
    }

    /// <summary>The stretch of the drawn line between two lengths along it: the track's shares are of
    /// the line drawn, as today's dashes are.</summary>
    private static List<Vector2> Part(List<Vector2> line, double[] lengths, double from, double to)
    {
        var part = new List<Vector2>();
        if (to <= from)
        {
            return part;
        }
        Vector2 At(double length)
        {
            var index = Array.FindIndex(lengths, each => each >= length);
            if (index <= 0)
            {
                return index == 0 ? line[0] : line[^1];
            }
            var span = lengths[index] - lengths[index - 1];
            return line[index - 1].Lerp(line[index], (float)(span > 0 ? (length - lengths[index - 1]) / span : 0));
        }
        part.Add(At(from));
        for (var at = 0; at < line.Count; at++)
        {
            if (lengths[at] > from && lengths[at] < to)
            {
                part.Add(line[at]);
            }
        }
        part.Add(At(to));
        return part;
    }

    /// <summary>The page's words, read from the climb as the watch is out.</summary>
    private sealed record Shown(
        string Where,
        string Altitude,
        string Rate,
        string ToClimb,
        string Done,
        string Left,
        string Arrival,
        string Timer,
        string Sun,
        bool Seen,
        string? Verdict,
        IReadOnlyList<string> Labels,
        double TimeOfDay,
        bool Late,
        bool Fixed);
}

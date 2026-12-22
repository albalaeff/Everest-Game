using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core;

/// <summary>
/// What a climb through (#400's gate: <c>Timing/ClimbThrough</c>) took, frame by frame, gathered by
/// where along the route the climber was, so many metres a row: each row's frames, the graphics
/// card's time of them and the game's own nodes', the frames the screen showed twice because the
/// next wasn't ready (dropped: a frame longer than one and a half of the screen's refreshes), and
/// the mountain's hour as the row began. The frames longer than <see cref="HitchAt"/> are kept with
/// where and when they came, the worst first, as hitches to look into.
/// </summary>
public sealed class ClimbThroughLog
{
    /// <summary>A frame this long, milliseconds, is a hitch the eye sees: three refreshes at 60 Hz.</summary>
    public const double HitchAt = 50;

    /// <summary>The most hitches kept, the worst.</summary>
    public const int Hitches = 20;

    private readonly double _segment;
    private readonly Dictionary<long, Gathered> _rows = [];
    private readonly Gathered _whole = new(0, "");
    private readonly List<Hitch> _hitches = [];

    /// <param name="segment">The metres along the route each row covers.</param>
    /// <param name="refresh">How many times a second the screen shows a new frame.</param>
    public ClimbThroughLog(double segment, double refresh)
    {
        _segment = Math.Max(1, segment);
        Period = 1000 / (refresh > 0 ? refresh : 60);
    }

    /// <summary>How long the screen shows a frame, milliseconds.</summary>
    public double Period { get; }

    /// <summary>A row of the table: the metres it covers and the frames timed there.</summary>
    public sealed record Row(double From, double To, string Hour, double Seconds, FrameStats Frames, FrameStats Gpu, FrameStats Process, int Dropped)
    {
        /// <summary>The frames shown a second, on average.</summary>
        public double Fps => Seconds > 0 ? Frames.Count / Seconds : 0;

        /// <summary>The share of the frames dropped.</summary>
        public double DroppedShare => Frames.Count > 0 ? (double)Dropped / Frames.Count : 0;
    }

    /// <summary>A frame of <paramref name="Milliseconds"/>, <paramref name="At"/> seconds into the climb,
    /// <paramref name="Along"/> metres along.</summary>
    public sealed record Hitch(double Along, double At, double Milliseconds);

    /// <summary>A frame timed: it lasted <paramref name="milliseconds"/>, the graphics card took
    /// <paramref name="gpu"/> of it (0 where it isn't known) and the game's nodes
    /// <paramref name="process"/>, with the climber <paramref name="along"/> metres along at
    /// <paramref name="hour"/>, <paramref name="at"/> seconds into the climb.</summary>
    public void Add(double along, double at, double milliseconds, double gpu, double process, string hour)
    {
        var key = (long)Math.Floor(Math.Max(0, along) / _segment);
        if (!_rows.TryGetValue(key, out var row))
        {
            _rows[key] = row = new Gathered(key * _segment, hour);
        }
        row.Add(milliseconds, gpu, process, Period);
        _whole.Add(milliseconds, gpu, process, Period);
        if (milliseconds > HitchAt)
        {
            _hitches.Add(new Hitch(along, at, milliseconds));
            if (_hitches.Count > Hitches)
            {
                _hitches.Remove(_hitches.MinBy(hitch => hitch.Milliseconds)!);
            }
        }
    }

    /// <summary>The rows, nearest Base Camp first.</summary>
    public IReadOnlyList<Row> Rows => [.. _rows.OrderBy(row => row.Key).Select(row => row.Value.Row(_segment))];

    /// <summary>The whole climb as one row.</summary>
    public Row Whole
    {
        get
        {
            var whole = _whole.Row(0);
            if (_rows.Count == 0)
            {
                return whole;
            }
            // The bounds only need the segment keys, without rebuilding each row's frame statistics.
            return whole with { From = _rows.Keys.Min() * _segment, To = _rows.Keys.Max() * _segment + _segment };
        }
    }

    /// <summary>The frames longer than <see cref="HitchAt"/>, the worst first.</summary>
    public IReadOnlyList<Hitch> Worst => [.. _hitches.OrderByDescending(hitch => hitch.Milliseconds)];

    private sealed class Gathered(double from, string hour)
    {
        private readonly List<double> _frames = [];
        private readonly List<double> _gpu = [];
        private readonly List<double> _process = [];
        private double _seconds;
        private int _dropped;

        public void Add(double milliseconds, double gpu, double process, double period)
        {
            _frames.Add(milliseconds);
            if (gpu > 0)
            {
                _gpu.Add(gpu);
            }
            _process.Add(process);
            _seconds += milliseconds / 1000;
            if (milliseconds > 1.5 * period)
            {
                _dropped++;
            }
        }

        public Row Row(double segment) =>
            new(from, from + segment, hour, _seconds, new FrameStats(_frames), new FrameStats(_gpu), new FrameStats(_process), _dropped);
    }
}

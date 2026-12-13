using System;
using System.Collections.Generic;
using System.Globalization;

namespace Everest.Core;

/// <summary>
/// What the test is run with, from the command line after `--`: `--benchmark` times the frames at
/// the benchmark's places and quits; `--hour=10:30` sets the mountain's clock; `--along=52` puts
/// the climber that far along the route; `--scale=0.75` draws the 3D at that share of the window's
/// size and scales it up (FSR with Forward+, plainly with Mobile); `--out=DIR` is where the
/// benchmark writes its results; `--places` limits it to some places; `--label` names the run in
/// its results; `--settle` and `--measure` are the seconds each place settles and is timed for,
/// `--frames` the fewest frames of each; `--windowed` runs in a window (`--resolution` sets its
/// size); `--no-screenshots` takes no pictures; `--no-views` puts the eyes on the route rather than
/// where today's game had them.
/// </summary>
public sealed class Options
{
    public bool Benchmark { get; private init; }
    public double Hour { get; private init; } = 10.0;
    public double Along { get; private init; } = 10.0;
    public double Scale { get; private init; } = 0.75;
    public string Out { get; private init; } = "results";
    public string Label { get; private init; } = "";
    public IReadOnlyList<string> Places { get; private init; } = [];
    public double Settle { get; private init; } = 2.0;
    public double Measure { get; private init; } = 4.0;
    public bool Screenshots { get; private init; } = true;
    public bool Fullscreen { get; private init; } = true;
    /// <summary>The fewest frames a place settles for, and is timed for, however slow they are.</summary>
    public int Frames { get; private init; } = 4;
    /// <summary>False to put the eyes where the route says, not where today's game had them.</summary>
    public bool Views { get; private init; } = true;

    public static Options Parse(IEnumerable<string> arguments)
    {
        var options = new Options();
        foreach (var argument in arguments)
        {
            var (name, value) = Split(argument);
            options = name switch
            {
                "benchmark" => options.With(benchmark: true),
                "hour" => options.With(hour: LightTable.ParseTime(value)),
                "along" => options.With(along: Number(value)),
                "scale" => options.With(scale: Math.Clamp(Number(value), 0.25, 2.0)),
                "out" => options.With(output: value),
                "label" => options.With(label: value),
                "places" => options.With(places: value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
                "settle" => options.With(settle: Number(value)),
                "measure" => options.With(measure: Number(value)),
                "no-screenshots" => options.With(screenshots: false),
                "windowed" => options.With(fullscreen: false),
                "frames" => options.With(frames: Math.Max(1, (int)Number(value))),
                "no-views" => options.With(views: false),
                _ => throw new ArgumentException($"Unknown option --{name}"),
            };
        }
        return options;
    }

    private Options With(
        bool? benchmark = null,
        double? hour = null,
        double? along = null,
        double? scale = null,
        string? output = null,
        string? label = null,
        IReadOnlyList<string>? places = null,
        double? settle = null,
        double? measure = null,
        bool? screenshots = null,
        bool? fullscreen = null,
        int? frames = null,
        bool? views = null) => new()
        {
            Benchmark = benchmark ?? Benchmark,
            Hour = hour ?? Hour,
            Along = along ?? Along,
            Scale = scale ?? Scale,
            Out = output ?? Out,
            Label = label ?? Label,
            Places = places ?? Places,
            Settle = settle ?? Settle,
            Measure = measure ?? Measure,
            Screenshots = screenshots ?? Screenshots,
            Fullscreen = fullscreen ?? Fullscreen,
            Frames = frames ?? Frames,
            Views = views ?? Views,
        };

    private static (string Name, string Value) Split(string argument)
    {
        var text = argument.TrimStart('-');
        var equals = text.IndexOf('=');
        return equals < 0 ? (text, "") : (text[..equals], text[(equals + 1)..]);
    }

    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);
}

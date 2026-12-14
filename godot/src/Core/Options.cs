using System;
using System.Collections.Generic;
using System.Globalization;

namespace Everest.Core;

/// <summary>
/// What the test is run with, from the command line after `--`: `--benchmark` times the frames at
/// the benchmark's places and quits; `--hour=10:30` sets the climb's clock on to that hour;
/// `--along=52` puts the climber that far along the route (both the god mode's, #451: without them
/// the climb goes on where it was saved, or sets off from Base Camp at the sources' hour); `--scale=0.75` draws the 3D at that share of the window's
/// size and scales it up (FSR with Forward+, plainly with Mobile), and `--quality=low` (high,
/// medium or low) sets the picture as the settings' qualities do; `--out=DIR` is where the
/// benchmark writes its results; `--places` limits it to some places; `--label` names the run in
/// its results; `--settle` and `--measure` are the seconds each place settles and is timed for,
/// `--frames` the fewest frames of each; `--windowed` runs in a window (`--resolution` sets its
/// size); `--no-screenshots` takes no pictures; `--no-views` puts the eyes on the route rather than
/// where today's game had them; `--manual` leaves the climb's technique to the player (the ropes, the
/// jumar, the ice tools) rather than the body's careful footwork. <see cref="Core.Graphics"/> lists the
/// settings of the picture.
/// </summary>
public sealed record Options
{
    public bool Benchmark { get; private init; }
    public double? Hour { get; private init; }
    public double? Along { get; private init; }
    /// <summary>The share of the window's size the 3D is drawn at (<see cref="Core.Graphics.Scale"/>).</summary>
    public double Scale => Graphics.Scale;
    public string Out { get; private init; } = "results";
    public string Label { get; private init; } = "";
    public IReadOnlyList<string> Places { get; private init; } = [];
    public double Settle { get; private init; } = 2.0;
    public double Measure { get; private init; } = 4.0;
    /// <summary>Seconds the benchmark first spends at each place, untimed, so the game's work just
    /// after loading (the snow's top baked, the camps and peaks made, the shaders' first pipelines)
    /// is done before any place is timed; 0 for none (the cloud's pictures).</summary>
    public double Warmup { get; private init; } = 1.0;
    public bool Screenshots { get; private init; } = true;
    public bool Fullscreen { get; private init; } = true;
    /// <summary>The fewest frames a place settles for, and is timed for, however slow they are.</summary>
    public int Frames { get; private init; } = 4;
    /// <summary>False to put the eyes where the route says, not where today's game had them.</summary>
    public bool Views { get; private init; } = true;
    /// <summary>False when the player climbs on their own technique, not the body's footwork.</summary>
    public bool Assisted { get; private init; } = true;
    /// <summary>How the picture is drawn.</summary>
    public Graphics Graphics { get; private init; } = new();

    public static Options Parse(IEnumerable<string> arguments) => Parse(arguments, new Graphics());

    /// <summary>The options, the picture's settings starting from <paramref name="graphics"/> (the
    /// player's own, from the settings) and changed by any the command line gives.</summary>
    public static Options Parse(IEnumerable<string> arguments, Graphics graphics)
    {
        var options = new Options { Graphics = graphics };
        foreach (var argument in arguments)
        {
            var (name, value) = Split(argument);
            options = name switch
            {
                "benchmark" => options with { Benchmark = true },
                "hour" => options with { Hour = LightTable.ParseTime(value) },
                "along" => options with { Along = Number(value) },
                "out" => options with { Out = value },
                "label" => options with { Label = value },
                "places" => options with { Places = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) },
                "settle" => options with { Settle = Number(value) },
                "measure" => options with { Measure = Number(value) },
                "warmup" => options with { Warmup = Math.Max(0, Number(value)) },
                "no-screenshots" => options with { Screenshots = false },
                "windowed" => options with { Fullscreen = false },
                "frames" => options with { Frames = Math.Max(1, (int)Number(value)) },
                "no-views" => options with { Views = false },
                "manual" => options with { Assisted = false },
                _ => options with { Graphics = options.Graphics.With(name, value) ?? throw new ArgumentException($"Unknown option --{name}") },
            };
        }
        return options;
    }

    private static (string Name, string Value) Split(string argument)
    {
        var text = argument.TrimStart('-');
        var equals = text.IndexOf('=');
        return equals < 0 ? (text, "") : (text[..equals], text[(equals + 1)..]);
    }

    private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);
}

using System;
using System.Collections.Generic;
using System.Globalization;
using static Everest.Core.OptionValue;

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
/// jumar, the ice tools) rather than the body's careful footwork. `--climb-through` has the body climb
/// from Base Camp to Camp 1 by itself, as the game plays, and times every frame of it (#400's gate:
/// <c>Timing/ClimbThrough</c>): `--to` is how far along it stops, `--segment` the metres each row of
/// its table covers, `--pictures` the seconds between its pictures (0 for none), `--minutes` the most
/// it runs, and `--time-scale` runs the game's clock that many times faster, for a quick look in
/// the cloud. `--seed` replays a climb through's scenario. `--allow-skip` permits diagnostic
/// skips and disqualifies the run. <see cref="Core.Graphics"/> lists the settings of the picture.
/// </summary>
public sealed record Options
{
    public bool Benchmark { get; private init; }
    /// <summary>Open the city on the first visit to the location menu.</summary>
    public bool Kathmandu { get; private init; }
    /// <summary>Straight to the Monkey Temple.</summary>
    public bool Swayambhu { get; private init; }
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
    /// <summary>The body climbs from Base Camp to Camp 1 by itself, every frame timed.</summary>
    public bool ClimbThrough { get; private init; }
    public uint? Seed { get; private init; }
    public bool AllowSkip { get; private init; }
    /// <summary>How far along the ground the climb through stops, metres; none, at Camp 1.</summary>
    public double? To { get; private init; }
    /// <summary>The metres of the climb each row of the climb through's table covers.</summary>
    public double Segment { get; private init; } = 25;
    /// <summary>Seconds between the climb through's pictures; 0 for none.</summary>
    public double Pictures { get; private init; } = 30;
    /// <summary>The most minutes the climb through runs before it writes what it has and quits.</summary>
    public double Minutes { get; private init; } = 90;
    /// <summary>How many times faster than real time the game's clock runs (Godot's time scale): 1 as
    /// it's played and timed, more for a quick look where the frames aren't the point.</summary>
    public double TimeScale { get; private init; } = 1;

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
                "kathmandu" when value.Length == 0 => options with { Kathmandu = true },
                "swayambhu" when value.Length == 0 => options with { Swayambhu = true },
                "hour" => options with { Hour = StartHour(value) },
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
                "climb-through" => options with { ClimbThrough = true },
                "seed" => options with { Seed = uint.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture) },
                "allow-skip" when value.Length == 0 => options with { AllowSkip = true },
                "to" => options with { To = Number(value) },
                "segment" => options with { Segment = Math.Max(1, Number(value)) },
                "pictures" => options with { Pictures = Math.Max(0, Number(value)) },
                "minutes" => options with { Minutes = RunMinutes(value) },
                "time-scale" => options with { TimeScale = Math.Clamp(Number(value), 0.1, 100) },
                _ => options with { Graphics = options.Graphics.With(name, value) ?? throw new ArgumentException($"Unknown option --{name}") },
            };
        }
        if ((options.Seed is not null || options.AllowSkip) && (!options.ClimbThrough || options.Benchmark))
        {
            throw new ArgumentException("--seed and --allow-skip require a climb through");
        }
        return options;
    }

    private static (string Name, string Value) Split(string argument)
    {
        var text = argument.TrimStart('-');
        var equals = text.IndexOf('=');
        return equals < 0 ? (text, "") : (text[..equals], text[(equals + 1)..]);
    }

    private static double StartHour(string value)
    {
        var hour = LightTable.ParseTime(value);
        // Main passes seconds to the mountain clock.
        return double.IsFinite(hour * 3600) ? hour : throw new FormatException("Expected a finite number of seconds for --hour");
    }

    private static double RunMinutes(string value)
    {
        var minutes = Math.Max(0.1, Number(value));
        // ClimbThrough compares elapsed seconds against this limit.
        return double.IsFinite(minutes * 60) ? minutes : throw new FormatException("--minutes overflows in seconds");
    }
}

internal static class OptionValue
{
    public static double Number(string value)
    {
        var number = double.Parse(value, CultureInfo.InvariantCulture);
        return double.IsFinite(number) ? number : throw new FormatException("Expected a finite number");
    }
}

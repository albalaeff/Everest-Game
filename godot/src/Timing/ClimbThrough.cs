using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Simulation;
using Everest.Walking;
using Godot;

namespace Everest.Timing;

/// <summary>
/// The climb through (#400's gate: "a climb from Base Camp to Camp 1 plays in the Windows build at
/// 60 fps on the laptop"): a fresh climb, nothing saved, that the body climbs by itself as the game
/// plays it, its player holding W and looking up the route, letting the body climb each face the
/// coach asks about, holding F where the way is barred and stopping if still stuck
/// (<see cref="StuckWatch"/>). Every frame is timed as it's shown, vsync and all, as a player
/// sees it: so many metres a row, the frames a second, those dropped, the graphics card's time and
/// the game's nodes' (<see cref="ClimbThroughLog"/>); now and then a picture. At Camp 1 it writes
/// the results, a JSON file and a table, beside the benchmark's, and quits.
/// </summary>
public sealed partial class ClimbThrough : Node
{
    /// <summary>Seconds at the start left untimed: the game's work just after loading.</summary>
    private const double Warmup = 5;

    /// <summary>How fast the player turns their look up the route, radians a second, and where they
    /// tip it: a little down, at the way ahead.</summary>
    private const double TurnRate = 2.5;
    private const double Tip = -0.12;

    /// <summary>Metres ahead of the climber the look's way is read at, round the trail's bends.</summary>
    private const double LookAhead = 3;

    /// <summary>Metres a skip puts the climber further along than where they stuck.</summary>
    private const double SkipMetres = 8;

    /// <summary>Metres short of Camp 1 the climb through ends: Pemba stops where the camp begins, and
    /// the body a rope team's spacing behind him.</summary>
    private const double EndShort = 4;

    /// <summary>Frames left untimed after a picture is read back, or the climber moved on.</summary>
    private const int AfterPicture = 3;
    private const int AfterSkip = 30;

    /// <summary>The pictures' width, pixels.</summary>
    private const int PictureWidth = 960;

    private Options _options = null!;
    private Climb _climb = null!;
    private Walker _walker = null!;
    private Route _route = null!;
    private WalkHud? _hud;
    private ClimbThroughLog _log = null!;
    private StuckWatch _stuck = null!;
    private readonly List<string> _events = [];
    private readonly List<Task> _saving = [];
    private string _out = "";
    private ulong _start;
    private ulong _last;
    private ulong _processStart;
    private int _untimed;
    private double _nextPicture;
    private double _nextReport;
    private bool _hauling;
    private int _sheets;
    private bool _done;
    private string _startHour = "";
    private double _startAlong;
    private double _end;

    internal StartupTrace? Startup { private get; set; }

    public void Build(Options options, Climb climb, Walker walker, Route route)
    {
        _options = options;
        _stuck = new StuckWatch(options);
        _climb = climb;
        _walker = walker;
        _route = route;
        _out = Benchmark.OutFolder(options.Out);
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        // Last of the frame's nodes, so the time since the frame's processing began is theirs.
        ProcessPriority = int.MaxValue;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        GetTree().ProcessFrame += () => _processStart = Time.GetTicksUsec();
        Engine.TimeScale = _options.TimeScale;
        _climb.Immortal = _options.AllowSkip;
        var refresh = DisplayServer.ScreenGetRefreshRate();
        _log = new ClimbThroughLog(_options.Segment, refresh > 0 ? refresh : 60);
        _hud = GetNodeOrNull<WalkHud>("../Hud");
        _start = _last = Time.GetTicksUsec();
        Startup?.Mark($"through.clock origin_us={_start}");
        _nextPicture = Warmup;
        _startHour = Hour();
        _startAlong = _climb.Along;
        _end = _options.To ?? _climb.Mountain.Route.Destination.From - EndShort;
        GD.Print($"Climb through: from {_startAlong:F1} m at {_startHour} to {_end:F1} m, vsync {DisplayServer.WindowGetVsyncMode()} at {_log.Period:F2} ms a refresh, time scale {_options.TimeScale}");
    }

    public override void _Process(double delta)
    {
        if (_done)
        {
            return;
        }
        var now = Time.GetTicksUsec();
        var milliseconds = (now - _last) / 1000.0;
        if (Startup is not null && _last == _start)
        {
            Startup.Mark($"through.first_process sample_us={now}");
        }
        _last = now;
        var seconds = (now - _start) / 1e6;
        var along = _climb.Along;
        if (seconds >= Warmup && _untimed == 0)
        {
            var gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid());
            var process = _processStart > 0 && now >= _processStart ? (now - _processStart) / 1000.0 : 0;
            _log.Add(along, seconds, milliseconds, gpu, process, Hour());
            if (Startup is { } trace)
            {
                trace.Mark(FormattableString.Invariant($"through.first_counted sample_us={now} interval_ms={milliseconds:F3}"));
                Startup = null;
            }
        }
        _untimed = Math.Max(0, _untimed - 1);

        // A terminal frame must never trigger a skip, even if the watchdog is due now too.
        if (_climb.Physics.Climber(_climb.Player).Dead && !_options.AllowSkip)
        {
            Finish(seconds, along, "dead");
            return;
        }
        if (along >= _end || seconds >= _options.Minutes * 60)
        {
            Finish(seconds, along, along >= _end ? "target" : "timeout");
            return;
        }
        var move = _stuck.Frame(delta, along);
        if (move == StuckMove.Stop)
        {
            Note(seconds, $"still stuck at {along:F1} m ({State()}): stopping");
            Finish(seconds, along, "no-progress");
            return;
        }
        KeepPlaying(seconds);
        Drive(delta, along, seconds, move);
        Picture(seconds, along);
        Report(seconds, along);
    }

    /// <summary>Nothing between the player and the climb: a sheet the coach opened closed, so the
    /// body climbs the face; the game unpaused.</summary>
    private void KeepPlaying(double seconds)
    {
        if (_hud?.Hud.Open is { } sheet)
        {
            _sheets++;
            Note(seconds, $"closed the {sheet.GetType().Name} sheet: the body climbs on");
            _hud.Hud.Close();
        }
        if (GetTree().Paused)
        {
            Note(seconds, "unpaused the game");
            GetTree().Paused = false;
        }
    }

    /// <summary>The player's hands on the keys: W held, the look turned up the route, F held or the
    /// climber moved on where they've stuck.</summary>
    private void Drive(double delta, double along, double seconds, StuckMove move)
    {
        _climb.Driven = (1, 0);
        var x = _climb.Physics.Climber(_climb.Player).X;
        var ahead = Math.Min(x + LookAhead, _climb.Physics.Terrain.Points[^1].X);
        var off = Math.IEEERemainder(_climb.Trail.Heading(ahead) - _climb.Look.AimYaw, Math.Tau);
        var turn = TurnRate * delta;
        _climb.Look.Turn(Math.Clamp(off, -turn, turn), Math.Clamp(Tip - _climb.Look.AimPitch, -turn, turn));

        if (move == StuckMove.Haul && !_hauling)
        {
            Note(seconds, $"stuck at {along:F1} m ({State()}): holding F");
        }
        // Press is idempotent and restores a hold released on focus loss.
        _hauling = move == StuckMove.Haul;
        _climb.DriveHaul(_hauling);
        if (move == StuckMove.Skip)
        {
            var to = along + SkipMetres;
            Note(seconds, $"still stuck at {along:F1} m ({State()}): moved on to {to:F1} m");
            _walker.Teleport(_route.DistanceAt(to));
            _untimed = AfterSkip;
        }
    }

    /// <summary>A picture every so often, read back from the graphics card (the frames after it left
    /// untimed) and saved smaller, as a JPEG, off the main thread.</summary>
    private void Picture(double seconds, double along)
    {
        if (!_options.Screenshots || _options.Pictures <= 0 || seconds < _nextPicture)
        {
            return;
        }
        _nextPicture = seconds + _options.Pictures;
        var image = GetViewport().GetTexture().GetImage();
        _untimed = Math.Max(_untimed, AfterPicture);
        var path = System.IO.Path.Combine(_out, string.Create(CultureInfo.InvariantCulture, $"{Prefix()}climb-{along:000.0}m.jpg"));
        _saving.Add(Task.Run(() =>
        {
            var height = Math.Max(1, image.GetHeight() * PictureWidth / Math.Max(1, image.GetWidth()));
            image.Resize(PictureWidth, height, Image.Interpolation.Bilinear);
            var error = image.SaveJpg(path, 0.85f);
            if (error != Error.Ok)
            {
                throw new System.IO.IOException($"Could not save {path} ({error})");
            }
        }));
    }

    /// <summary>A line in the log every half minute, to follow the climb as it goes.</summary>
    private void Report(double seconds, double along)
    {
        if (seconds < _nextReport)
        {
            return;
        }
        _nextReport = seconds + 30;
        var whole = _log.Whole;
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"Climb through: {along:F1} m at {Hour()}, {seconds / 60:F1} min, {whole.Fps:F1} fps, {whole.DroppedShare:P1} dropped, GPU {whole.Gpu.Median:F2} ms"));
    }

    private void Note(double seconds, string what)
    {
        var line = string.Create(CultureInfo.InvariantCulture, $"{seconds / 60:F1} min: {what}");
        _events.Add(line);
        GD.Print($"Climb through: {line}");
    }

    private string Hour() => MountainClock.Text(_climb.Rules.Clock.TimeOfDay);

    /// <summary>How the climber stands where they stuck, and where Pemba is, to look into after.</summary>
    private string State()
    {
        var view = _climb.Physics.Climber(_climb.Player);
        var parts = new List<string> { string.Create(CultureInfo.InvariantCulture, $"x {view.X:F1}, side {view.Side:F1}"), $"walking {view.Walking}" };
        if (view.Ladder is { } ladder)
        {
            parts.Add($"on ladder {ladder} ({_climb.Physics.LadderCondition(ladder)})");
        }
        if (view.Hanging)
        {
            parts.Add("hanging");
        }
        if (view.Falling)
        {
            parts.Add("falling");
        }
        if (view.HeldBack is { } held)
        {
            parts.Add($"held back: {held}");
        }
        if (_climb.Sherpa is { } sherpa)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"Pemba at {_climb.AlongOf(sherpa):F1} m"));
        }
        return string.Join(", ", parts);
    }

    private void Finish(double seconds, double along, string reason)
    {
        _done = true;
        _climb.Driven = null;
        _climb.DriveHaul(false);
        Engine.TimeScale = 1;
        var size = GetViewport().GetVisibleRect().Size;
        var whole = _log.Whole;
        var reached = along >= _end;
        var headless = DisplayServer.GetName() == "headless";
        var (outcome, routeEligible) = _stuck.Result(reason == "target", whole.Frames.Count > 0, headless);
        var summary = new Dictionary<string, object>
        {
            ["label"] = _options.Label,
            ["adapter"] = RenderingServer.GetVideoAdapterName(),
            ["renderer"] = RenderingServer.GetCurrentRenderingMethod(),
            ["window"] = $"{size.X}x{size.Y}",
            ["scale"] = _options.Scale,
            ["settings"] = _options.Graphics.Differences(new Graphics()),
            ["vsync"] = DisplayServer.WindowGetVsyncMode().ToString(),
            ["refreshMs"] = Round(_log.Period),
            ["timeScale"] = _options.TimeScale,
            ["godot"] = Engine.GetVersionInfo()["string"].AsString(),
            ["from"] = Round(_startAlong),
            ["to"] = Round(along),
            ["reached"] = reached,
            ["seed"] = _climb.Expedition.Scenario.Seed,
            ["outcome"] = outcome,
            ["headless"] = headless,
            ["routeEligible"] = routeEligible,
            ["gateEligible"] = routeEligible,
            ["gateEligibilityScope"] = "route-only",
            ["gateChecksPending"] = new[] { "targetHardware", "resolution", "graphicsSettings", "performanceThresholds" },
            ["stopReason"] = reason,
            ["skips"] = _stuck.Skips,
            ["minutes"] = Round(seconds / 60),
            ["hours"] = $"{_startHour}-{Hour()}",
            ["whole"] = Row(whole),
            ["rows"] = _log.Rows.Select(Row).ToList(),
            ["hitches"] = _log.Worst.Select(hitch => new Dictionary<string, object>
            {
                ["along"] = Round(hitch.Along),
                ["minute"] = Round(hitch.At / 60),
                ["ms"] = Round(hitch.Milliseconds),
            }).ToList(),
            ["events"] = _events,
        };
        var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
        System.IO.File.WriteAllText(System.IO.Path.Combine(_out, $"{Prefix()}climb.json"), json);
        var table = Table(summary, whole, reached, seconds, along);
        System.IO.File.WriteAllText(System.IO.Path.Combine(_out, $"{Prefix()}climb.txt"), table);
        GD.Print(table);
        // Preserve both timing reports even if an optional picture stalls or fails.
        try
        {
            Task.WaitAll([.. _saving]);
        }
        catch (AggregateException error)
        {
            GD.PushError($"Climb through: screenshot save failed after writing the timing reports. {error.Flatten().Message}");
            GetTree().Quit(1);
            return;
        }
        GetTree().Quit();
    }

    private string Table(Dictionary<string, object> summary, ClimbThroughLog.Row whole, bool reached, double seconds, double along)
    {
        var text = new StringBuilder();
        var invariant = CultureInfo.InvariantCulture;
        text.AppendLine(invariant, $"Everest climb through {_options.Label}: {summary["adapter"]}, {summary["renderer"]}, {summary["window"]} at {_options.Scale:P0}, {(summary["settings"] is string { Length: > 0 } settings ? settings : "the usual settings")}, vsync {summary["vsync"]} ({_log.Period:F2} ms a refresh)");
        text.AppendLine(invariant, $"{(reached ? "Reached" : "Stopped at")} {along:F1} m from {_startAlong:F1} m in {seconds / 60:F1} minutes, {summary["hours"]} on the mountain{(_options.TimeScale != 1 ? $", the clock {_options.TimeScale}x" : "")}");
        text.AppendLine(invariant, $"Seed {summary["seed"]}, {summary["outcome"]} ({summary["stopReason"]}), skips {summary["skips"]}, route eligible {summary["routeEligible"]}");
        text.AppendLine("The performance gate is unverified. Check target hardware, resolution, graphics settings and frame-time thresholds separately.");
        text.AppendLine(invariant, $"Whole climb: {whole.Fps:F1} fps, {whole.DroppedShare:P1} of frames dropped, frame median {whole.Frames.Median:F2} ms (p99 {whole.Frames.P99:F2}), GPU median {whole.Gpu.Median:F2} ms (p99 {whole.Gpu.P99:F2}), nodes {whole.Process.Median:F2} ms");
        text.AppendLine();
        text.AppendLine("metres     hour    min    fps  median    p99   worst  dropped    GPU  GPU p99  nodes");
        foreach (var row in _log.Rows)
        {
            text.AppendLine(invariant,
                $"{$"{row.From:F0}-{row.To:F0}",-9} {row.Hour,6} {row.Seconds / 60,5:F1} {row.Fps,6:F1} {row.Frames.Median,7:F2} {row.Frames.P99,6:F2} {row.Frames.Worst,7:F1} {row.DroppedShare,8:P1} {row.Gpu.Median,6:F2} {row.Gpu.P99,8:F2} {row.Process.Median,6:F2}");
        }
        if (_log.Worst.Count > 0)
        {
            text.AppendLine();
            text.AppendLine(invariant, $"Frames over {ClimbThroughLog.HitchAt:F0} ms, the worst first:");
            text.AppendLine(string.Join(", ", _log.Worst.Select(hitch => string.Create(invariant, $"{hitch.Milliseconds:F0} ms at {hitch.Along:F1} m ({hitch.At / 60:F1} min)"))));
        }
        if (_events.Count > 0)
        {
            text.AppendLine();
            text.AppendLine(invariant, $"What the player did ({_sheets} coach sheets closed):");
            foreach (var line in _events)
            {
                text.AppendLine(invariant, $"  {line}");
            }
        }
        return text.ToString();
    }

    private static Dictionary<string, object> Row(ClimbThroughLog.Row row) => new()
    {
        ["from"] = Round(row.From),
        ["to"] = Round(row.To),
        ["hour"] = row.Hour,
        ["minutes"] = Round(row.Seconds / 60),
        ["frames"] = row.Frames.Count,
        ["fps"] = Round(row.Fps),
        ["median"] = Round(row.Frames.Median),
        ["p99"] = Round(row.Frames.P99),
        ["worst"] = Round(row.Frames.Worst),
        ["dropped"] = row.Dropped,
        ["droppedShare"] = Math.Round(row.DroppedShare, 4),
        ["gpuMedian"] = Round(row.Gpu.Median),
        ["gpuP99"] = Round(row.Gpu.P99),
        ["processMedian"] = Round(row.Process.Median),
    };

    private string Prefix() => _options.Label.Length == 0 ? "" : $"{_options.Label}-";

    private static double Round(double value) => Math.Round(value, 2);
}

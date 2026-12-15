using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using Everest.Core;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest.Timing;

/// <summary>
/// The built-in benchmark (#393): at each of the benchmark's places, the clock set to its hour and
/// the eyes where today's game had them (`level/views.json`) or turned as the place says, it lets
/// the picture settle, then times every frame for a few seconds, on the processor and on the
/// graphics card, with vsync off so the times are the frames' own; then it takes a picture, and
/// at the end writes the results, a JSON file and a table, and quits. Run with Godot's own
/// `--gpu-profile`, it also times each of the graphics card's passes (the sun's shadows, the
/// scene, the glow...), the slowest of them in the table (#398).
/// </summary>
public sealed partial class Benchmark : Node
{
    private Options _options = null!;
    private Route _route = null!;
    private Walker _walker = null!;
    private Daylight _daylight = null!;
    private IReadOnlyList<Places.Place> _places = [];
    private Dictionary<string, (Vector3 Position, Quaternion Rotation, float Fov)> _views = [];
    /// <summary>How many frames a new place is drawn before it's timed: Godot works the sky's radiance
    /// out over 8 frames (incremental, `sky_reflections/roughness_layers`), and a picture taken sooner
    /// had the last place's sky lighting this one, the night's on a day's ice. Daylight now has it
    /// made anew in the next frame after a jump in the hour; these frames leave the frame that does
    /// it out of the timing.</summary>
    private const int SkySettles = 12;

    private readonly List<double> _frames = [];
    private readonly List<double> _gpu = [];
    private readonly List<double> _cpu = [];
    /// <summary>The game's own nodes' time each frame, in milliseconds: from the frame's first
    /// `_Process` to this node's, which goes last.</summary>
    private readonly List<double> _process = [];
    private ulong _processStart;
    private readonly List<Dictionary<string, object>> _results = [];
    /// <summary>Each pass of the graphics card's frame, the milliseconds it took in each frame timed.</summary>
    private readonly Dictionary<string, List<double>> _passes = [];
    private ulong _passesFrame;
    private int _index = -1;
    /// <summary>Whether this is the first, untimed lap of the places (<see cref="Options.Warmup"/>).</summary>
    private bool _warming;
    private bool _measuring;
    private double _elapsed;
    private int _count;
    private ulong _last;
    private long _drawCalls;
    private long _primitives;
    private string _out = "";

    public void Build(Options options, Route route, Walker walker, Daylight daylight)
    {
        _options = options;
        _route = route;
        _walker = walker;
        _daylight = daylight;
        _places = options.Places.Count == 0 ? Places.All : [.. Places.All.Where(place => options.Places.Contains(place.Name))];
        _views = options.Views ? Views() : [];
        _out = OutFolder(options.Out);
    }

    public override void _Ready()
    {
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        // Last of the frame's nodes, so the time since the frame's processing began is theirs.
        ProcessPriority = int.MaxValue;
        GetTree().ProcessFrame += () => _processStart = Time.GetTicksUsec();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        _walker.Still = true;
        _warming = _options.Warmup > 0 && _places.Count > 0;
        Next();
    }

    public override void _Process(double delta)
    {
        var now = Time.GetTicksUsec();
        var frame = _last == 0 ? 0 : (now - _last) / 1000.0;
        _last = now;
        _elapsed += frame / 1000.0;
        _count++;
        if (_warming)
        {
            // Two frames draw what's there with every pipeline it needs; the seconds let the work
            // that follows the load end.
            if (_elapsed >= _options.Warmup && _count >= 2)
            {
                Next();
            }
            return;
        }
        if (!_measuring)
        {
            if (_elapsed >= _options.Settle && _count >= Math.Max(_options.Frames, SkySettles))
            {
                _measuring = true;
                (_elapsed, _count) = (0, 0);
                _frames.Clear();
                _gpu.Clear();
                _cpu.Clear();
                _process.Clear();
                _passes.Clear();
            }
            return;
        }
        TimePasses();
        var viewport = GetViewport().GetViewportRid();
        _frames.Add(frame);
        _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
        _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport) + RenderingServer.GetFrameSetupTimeCpu());
        _process.Add(_processStart == 0 ? 0 : (now - _processStart) / 1000.0);
        _drawCalls = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
        _primitives = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        if (_elapsed >= _options.Measure && _count >= _options.Frames)
        {
            Finish();
            Next();
        }
    }

    private void Next()
    {
        _index++;
        if (_index >= _places.Count && _warming)
        {
            (_warming, _index) = (false, 0);
            GD.Print("Benchmark: warmed up, now timing each place");
        }
        if (_index >= _places.Count)
        {
            Write();
            GetTree().Quit();
            return;
        }
        var place = _places[_index];
        _daylight.SetHour(place.Hour);
        _walker.Lamp.Visible = _daylight.Dark;
        _walker.Yaw = place.Yaw;
        _walker.Pitch = place.Pitch;
        _walker.Teleport(_route.DistanceAt(place.Along));
        if (_views.TryGetValue(place.Name, out var view))
        {
            _walker.Hold(view.Position, view.Rotation, view.Fov);
        }
        (_measuring, _elapsed, _count) = (false, 0, 0);
        GD.Print($"Benchmark: {place.Title}{(_warming ? " (warming up)" : "")}");
    }

    /// <summary>The passes of the latest frame the graphics card has timed, as Godot's own
    /// `--gpu-profile` adds them up: each from its timestamp to the next, those that only open
    /// or close a group left out.</summary>
    private void TimePasses()
    {
        var device = RenderingServer.GetRenderingDevice();
        if (device is null)
        {
            return;
        }
        var count = device.GetCapturedTimestampsCount();
        var frame = device.GetCapturedTimestampsFrame();
        if (count < 2 || frame == _passesFrame)
        {
            return;
        }
        _passesFrame = frame;
        for (uint i = 0; i + 1 < count; i++)
        {
            var name = device.GetCapturedTimestampName(i);
            if (name.Length == 0 || name[0] is '<' or '>')
            {
                continue;
            }
            // A viewport's own marks carry its id: the same pass in every run.
            name = name.StartsWith("vp_", StringComparison.Ordinal) ? name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_') : name;
            var milliseconds = (device.GetCapturedTimestampGpuTime(i + 1) - device.GetCapturedTimestampGpuTime(i)) / 1e6;
            if (!_passes.TryGetValue(name, out var times))
            {
                _passes[name] = times = [];
            }
            times.Add(milliseconds);
        }
    }

    private void Finish()
    {
        var place = _places[_index];
        var stats = new FrameStats(_frames);
        var gpu = new FrameStats(_gpu);
        var cpu = new FrameStats(_cpu);
        var process = new FrameStats(_process);
        var shot = "";
        if (_options.Screenshots)
        {
            shot = $"{Prefix()}{place.Name}.png";
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_out, shot));
        }
        _results.Add(new Dictionary<string, object>
        {
            ["name"] = place.Name,
            ["title"] = place.Title,
            ["frames"] = stats.Count,
            ["fps"] = Round(stats.Mean > 0 ? 1000 / stats.Mean : 0),
            ["median"] = Round(stats.Median),
            ["p95"] = Round(stats.P95),
            ["p99"] = Round(stats.P99),
            ["worst"] = Round(stats.Worst),
            ["overBudget"] = Round(stats.Count == 0 ? 0 : (double)stats.OverBudget / stats.Count),
            ["late"] = Round(stats.Count == 0 ? 0 : (double)stats.Late / stats.Count),
            ["gpuMedian"] = Round(gpu.Median),
            ["gpuP95"] = Round(gpu.P95),
            ["cpuMedian"] = Round(cpu.Median),
            ["processMedian"] = Round(process.Median),
            ["drawCalls"] = _drawCalls,
            ["primitives"] = _primitives,
            ["passes"] = _passes.ToDictionary(pass => pass.Key, pass => Round(new FrameStats(pass.Value).Median)),
            ["screenshot"] = shot,
        });
        GD.Print($"  {place.Name}: median {stats.Median:F2} ms, p99 {stats.P99:F2}, GPU {gpu.Median:F2}, nodes {process.Median:F2}, late {stats.Late} of {stats.Count}");
    }

    private void Write()
    {
        var size = GetViewport().GetVisibleRect().Size;
        var summary = new Dictionary<string, object>
        {
            ["label"] = _options.Label,
            ["adapter"] = RenderingServer.GetVideoAdapterName(),
            ["vendor"] = RenderingServer.GetVideoAdapterVendor(),
            ["renderer"] = RenderingServer.GetCurrentRenderingMethod(),
            ["window"] = $"{size.X}x{size.Y}",
            ["scale"] = _options.Scale,
            ["settings"] = _options.Graphics.Differences(new Graphics()),
            ["graphics"] = _options.Graphics,
            ["godot"] = Engine.GetVersionInfo()["string"].AsString(),
            ["places"] = _results,
        };
        var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
        System.IO.File.WriteAllText(System.IO.Path.Combine(_out, $"{Prefix()}results.json"), json);
        var table = new StringBuilder();
        table.AppendLine(CultureInfo.InvariantCulture, $"Everest Godot test {summary["label"]}: {summary["adapter"]}, {summary["renderer"]}, {summary["window"]} at {_options.Scale:P0}, {(summary["settings"] is string { Length: > 0 } settings ? settings : "the usual settings")}");
        table.AppendLine("place                 fps   median   p99    worst  >13ms  late   GPU");
        foreach (var result in _results)
        {
            table.AppendLine(CultureInfo.InvariantCulture,
                $"{result["name"],-20} {result["fps"],5} {result["median"],7} {result["p99"],6} {result["worst"],7} {result["overBudget"],5:P0} {result["late"],5:P0} {result["gpuMedian"],6}");
        }
        if (_results.Any(result => ((Dictionary<string, double>)result["passes"]).Count > 2))
        {
            table.AppendLine();
            table.AppendLine("The graphics card's slowest passes, median ms:");
            foreach (var result in _results)
            {
                var passes = ((Dictionary<string, double>)result["passes"]).OrderByDescending(pass => pass.Value).Take(5);
                table.AppendLine(CultureInfo.InvariantCulture, $"{result["name"],-20} {string.Join(", ", passes.Select(pass => $"{pass.Key} {pass.Value}"))}");
            }
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(_out, $"{Prefix()}results.txt"), table.ToString());
        GD.Print(table.ToString());
    }

    private string Prefix() => _options.Label.Length == 0 ? "" : $"{_options.Label}-";

    private static double Round(double value) => Math.Round(value, 2);

    /// <summary>Where the results go: a relative folder sits beside the game, or the project in the editor.</summary>
    internal static string OutFolder(string folder)
    {
        var root = OS.HasFeature("editor") || !OS.HasFeature("template")
            ? ProjectSettings.GlobalizePath("res://")
            : OS.GetExecutablePath().GetBaseDir();
        var path = System.IO.Path.IsPathRooted(folder) ? folder : System.IO.Path.Combine(root, folder);
        System.IO.Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Where today's game had the eyes at each place, if it was asked (`level/views.json`).</summary>
    private static Dictionary<string, (Vector3, Quaternion, float)> Views()
    {
        var views = new Dictionary<string, (Vector3, Quaternion, float)>();
        const string file = "res://level/views.json";
        if (!FileAccess.FileExists(file))
        {
            return views;
        }
        using var document = JsonDocument.Parse(FileAccess.GetFileAsString(file));
        foreach (var view in document.RootElement.GetProperty("views").EnumerateObject())
        {
            var p = view.Value.GetProperty("position");
            var q = view.Value.GetProperty("rotation");
            views[view.Name] = (
                new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle()),
                new Quaternion(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle()),
                view.Value.GetProperty("fov").GetSingle());
        }
        return views;
    }
}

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
/// at the end writes the results, a JSON file and a table, and quits.
/// </summary>
public sealed partial class Benchmark : Node
{
    private Options _options = null!;
    private Route _route = null!;
    private Walker _walker = null!;
    private Daylight _daylight = null!;
    private IReadOnlyList<Places.Place> _places = [];
    private Dictionary<string, (Vector3 Position, Quaternion Rotation, float Fov)> _views = [];
    /// <summary>How many frames the sky's light takes to follow a new hour: Godot works the sky's
    /// radiance out over 8 frames (incremental, `sky_reflections/roughness_layers`), and a picture
    /// taken sooner has the last place's sky lighting this one, the night's on a day's ice.</summary>
    private const int SkySettles = 12;

    private readonly List<double> _frames = [];
    private readonly List<double> _gpu = [];
    private readonly List<double> _cpu = [];
    private readonly List<Dictionary<string, object>> _results = [];
    private int _index = -1;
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
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        _walker.Still = true;
        Next();
    }

    public override void _Process(double delta)
    {
        var now = Time.GetTicksUsec();
        var frame = _last == 0 ? 0 : (now - _last) / 1000.0;
        _last = now;
        _elapsed += frame / 1000.0;
        _count++;
        if (!_measuring)
        {
            if (_elapsed >= _options.Settle && _count >= Math.Max(_options.Frames, SkySettles))
            {
                _measuring = true;
                (_elapsed, _count) = (0, 0);
                _frames.Clear();
                _gpu.Clear();
                _cpu.Clear();
            }
            return;
        }
        var viewport = GetViewport().GetViewportRid();
        _frames.Add(frame);
        _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
        _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport) + RenderingServer.GetFrameSetupTimeCpu());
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
        GD.Print($"Benchmark: {place.Title}");
    }

    private void Finish()
    {
        var place = _places[_index];
        var stats = new FrameStats(_frames);
        var gpu = new FrameStats(_gpu);
        var cpu = new FrameStats(_cpu);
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
            ["drawCalls"] = _drawCalls,
            ["primitives"] = _primitives,
            ["screenshot"] = shot,
        });
        GD.Print($"  {place.Name}: median {stats.Median:F2} ms, p99 {stats.P99:F2}, GPU {gpu.Median:F2}, late {stats.Late} of {stats.Count}");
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
            ["godot"] = Engine.GetVersionInfo()["string"].AsString(),
            ["places"] = _results,
        };
        var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
        System.IO.File.WriteAllText(System.IO.Path.Combine(_out, $"{Prefix()}results.json"), json);
        var table = new StringBuilder();
        table.AppendLine(CultureInfo.InvariantCulture, $"Everest Godot test {summary["label"]}: {summary["adapter"]}, {summary["renderer"]}, {summary["window"]} at {_options.Scale:P0}");
        table.AppendLine("place                 fps   median   p99    worst  >13ms  late   GPU");
        foreach (var result in _results)
        {
            table.AppendLine(CultureInfo.InvariantCulture,
                $"{result["name"],-20} {result["fps"],5} {result["median"],7} {result["p99"],6} {result["worst"],7} {result["overBudget"],5:P0} {result["late"],5:P0} {result["gpuMedian"],6}");
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(_out, $"{Prefix()}results.txt"), table.ToString());
        GD.Print(table.ToString());
    }

    private string Prefix() => _options.Label.Length == 0 ? "" : $"{_options.Label}-";

    private static double Round(double value) => Math.Round(value, 2);

    /// <summary>Where the results go: a relative folder sits beside the game, or the project in the editor.</summary>
    private static string OutFolder(string folder)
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

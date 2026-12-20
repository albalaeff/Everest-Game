using System;
using System.Diagnostics;
using Godot;

namespace Everest.Timing;

/// <summary>
/// Optional #400 markers in the engine log. The first Main and at most two menu departures per
/// process. Only observe the frame signals briefly, even if a window never draws.
/// </summary>
internal sealed class StartupTrace(SceneTree tree)
{
    private static bool _opened;
    private readonly bool _headless = DisplayServer.GetName() == "headless";
    private int _lines;
    private int _window;
    private string _scope = "launch";
    private ulong? _last;
    private bool _watching;
    private int _processes;
    private int _pre;
    private int _post;

    internal static StartupTrace? Open(Main main)
    {
        if (_opened || OS.GetEnvironment("EVEREST_STARTUP_TRACE") != "1")
        {
            return null;
        }
        _opened = true;
        var trace = new StartupTrace(main.GetTree());
        main.TreeExiting += trace.Stop;
        trace.Mark($"main.enter pid={OS.GetProcessId()} counter_hz={Stopwatch.Frequency} " +
            "process_start=unavailable driver_submit=unavailable native_present=unavailable");
        // Subscribe before children's _Ready callbacks can register their own post-draw work.
        trace.WatchFrames();
        return trace;
    }

    internal void Mark(string phase)
    {
        if (_lines >= 48)
        {
            return;
        }
        var now = Time.GetTicksUsec();
        var counter = Stopwatch.GetTimestamp();
        var gap = now - (_last ?? now);
        _last = now;
        _lines++;
        GD.Print(FormattableString.Invariant(
            $"EverestStartup window={_window} scope={_scope} engine_us={now} gap_us={gap} counter={counter} frame={Engine.GetProcessFrames()} phase={phase}"));
    }

    internal StartupTrace? Transition(string scope)
    {
        if (_window >= 2)
        {
            return null;
        }
        Stop();
        _window++;
        _scope = scope;
        _last = null; // Don't charge time spent choosing a pack or waiting in menus to setup.
        Mark("curtain.close");
        return this;
    }

    internal void WatchFrames()
    {
        _watching = true;
        _processes = _pre = _post = 0;
        tree.ProcessFrame += Process;
        if (_headless)
        {
            Mark("draw.unavailable reason=headless");
        }
        RenderingServer.FramePreDraw += PreDraw;
        RenderingServer.FramePostDraw += PostDraw;
    }

    private void Process()
    {
        Mark($"process.{++_processes}");
        if (_processes == 3)
        {
            if (!_headless && _post == 0)
            {
                Mark("draw.unavailable reason=no_complete_pair");
            }
            Stop();
        }
    }

    // These bracket Godot's viewport updates. Neither signal is a native present or a GPU fence.
    private void PreDraw()
    {
        if (_pre < 2)
        {
            Mark($"frame_pre_draw.{++_pre}");
        }
    }

    private void PostDraw()
    {
        if (_post < _pre)
        {
            Mark($"frame_post_draw.{++_post}");
        }
    }

    private void Stop()
    {
        if (!_watching)
        {
            return;
        }
        _watching = false;
        tree.ProcessFrame -= Process;
        RenderingServer.FramePreDraw -= PreDraw;
        RenderingServer.FramePostDraw -= PostDraw;
    }
}

using System;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>One readout for the whole game, including the two scenes without the climb's menus.</summary>
public sealed partial class FpsCounter : CanvasLayer
{
    private readonly Label _reading = new()
    {
        Name = "Reading",
        MouseFilter = Control.MouseFilterEnum.Ignore,
        HorizontalAlignment = HorizontalAlignment.Right,
        GrowHorizontal = Control.GrowDirection.Begin,
    };
    private readonly Timer _refresh = new() { Name = "Refresh", WaitTime = 0.25, IgnoreTimeScale = true };
    private int _last = -1;
    private bool _capturing;
    private Settings _settings = null!;

    // Start at the game's menu, after its benchmark guard. Stay beside the current scene
    // through visits to Kathmandu and Swayambhu, then share the returning menu's settings.
    internal static FpsCounter Attach(SceneTree tree, Settings settings)
    {
        if (tree.Root.GetNodeOrNull<FpsCounter>("FrameRate") is { } existing)
        {
            existing._settings = settings;
            existing.Display(settings.ShowFps);
            return existing;
        }
        var counter = new FpsCounter { Name = "FrameRate", _settings = settings };
        tree.Root.CallDeferred(Node.MethodName.AddChild, counter);
        return counter;
    }

    public override void _Ready()
    {
        Layer = 20;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_reading);
        HudVisibility.Follow(this, ShowReading);
        AddChild(_refresh);
        _refresh.Timeout += Refresh;
        _reading.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _reading.AddThemeFontOverride("font", GameTheme.Face(GameTheme.Inter, 600, 0, tabular: true));
        _reading.AddThemeColorOverride("font_color", Palette.Snow.Paint());
        Fit();
        GetViewport().SizeChanged += Fit;

        Display(_settings.ShowFps);
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    public override void _Input(InputEvent input)
    {
        if (input is InputEventKey { Keycode: Key.F3, Pressed: true, Echo: false,
            AltPressed: false, CtrlPressed: false, MetaPressed: false, ShiftPressed: false })
        {
            GetViewport().SetInputAsHandled();
            SetEnabled(!_settings.ShowFps);
        }
    }

    // Hide the label itself while the climb is being copied. F3 can still switch the layer
    // and save the new preference in that same frame without painting it into the background.
    internal void SetCapturing(bool capturing)
    {
        _capturing = capturing;
        ShowReading(HudVisibility.Shown);
    }

    private void ShowReading(bool shown) => _reading.Visible = shown && !_capturing;

    internal void SetEnabled(bool enabled)
    {
        _settings.ShowFps = enabled;
        Display(enabled);
    }

    private void Display(bool enabled)
    {
        Visible = enabled;
        if (enabled)
        {
            Refresh();
            _refresh.Start();
        }
        else
        {
            _refresh.Stop();
        }
    }

    private void Refresh()
    {
        int fps = (int)Math.Round(Engine.GetFramesPerSecond());
        if (fps == _last) return;
        _last = fps;
        _reading.Text = fps > 0 ? $"{fps} FPS" : "– FPS";
    }

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        var scale = InterfaceScale.Of(size.X, size.Y);
        int Px(int value) => (int)Math.Round(value * scale);
        _reading.AddThemeFontSizeOverride("font_size", Math.Max(12, Px(19)));
        // Keep above the driving and temple panels even with the minimum font at 960 × 540.
        bool compact = scale < 0.65;
        _reading.AddThemeStyleboxOverride("normal", GameTheme.Glass(Palette.Plate, Palette.Hairline,
            Px(5), Px(9), compact ? 0 : Px(2), 1));
        _reading.OffsetLeft = _reading.OffsetRight = -Px(16);
        _reading.OffsetTop = _reading.OffsetBottom = compact ? 1 : Px(4);
    }
}

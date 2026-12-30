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
    private Settings _settings = null!;

    public override void _Ready()
    {
        Layer = 20;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_reading);
        AddChild(_refresh);
        _refresh.Timeout += Refresh;
        _reading.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _reading.AddThemeFontOverride("font", GameTheme.Face(GameTheme.Inter, 600, 0, tabular: true));
        _reading.AddThemeColorOverride("font_color", Palette.Snow.Paint());
        Fit();
        GetViewport().SizeChanged += Fit;

        // Keep unattended measurements free of the player's HUD.
        if (Array.Exists(OS.GetCmdlineUserArgs(), arg => arg is "--benchmark" or "--climb-through"))
        {
            Hide();
            SetProcessInput(false);
            return;
        }
        Bind(Settings.Load());
    }

    // Use the menu's current copy of settings.cfg so changing language or quality also keeps F3.
    internal void Bind(Settings settings)
    {
        _settings = settings;
        Display(settings.ShowFps);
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

using System;
using System.Globalization;
using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The screens put up without hands (#406), for pictures of them where nobody can press a key (the
/// cloud, CI), from `EVEREST_SCREENS`, parts split by semicolons: `open=` menu, settings, graphics, pause,
/// pause-settings or climb, or the climb's screen with what it shows made up (`InterfaceSamples`):
/// hud, hud-rope, pack, body, god, tent, tent-cooking, tent-lacking or tent-asleep; or in-tent, the
/// climb itself into Base Camp's first tent at `hour=` (#487); the debrief over the climb held
/// (`DebriefSamples`, #488): debrief, debrief-clean, debrief-died or debrief-evacuated, or a place's
/// banner over it: banner or banner-camp; `language=` en or ru, for this game only; `hour=` the menu's hour and
/// `time=` the seconds into its drift, held there; `chosen=` the line chosen, by its key; `gamepad`
/// for the gamepad's hints; `frames=` how many frames are drawn first (12; the sky settles over 8);
/// `shot=` where the picture is written, as a PNG; `backdrop=` a picture to draw the screens over in
/// place of the mountain, which is then not drawn, so a check of the screens alone takes seconds;
/// `bare` for the mountain without the screens or the climb's screen. Then the game quits.
/// </summary>
public sealed partial class ScreensCheck : Node
{
    private Screens _screens = null!;
    private int _frame;

    private ScreensCheck()
    {
    }

    public string Open { get; private set; } = "menu";

    public Language? Language { get; private set; }

    public double? Hour { get; private set; }

    public double? Time { get; private set; }

    public string? Chosen { get; private set; }

    public bool Gamepad { get; private set; }

    public int Frames { get; private set; } = 12;

    public string? Shot { get; private set; }

    public string? Backdrop { get; private set; }

    public bool Bare { get; private set; }

    /// <summary>The check `EVEREST_SCREENS` asks for, or null if it asks for none.</summary>
    public static ScreensCheck? FromEnvironment()
    {
        var text = OS.GetEnvironment("EVEREST_SCREENS");
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var check = new ScreensCheck { Name = "ScreensCheck" };
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var equals = part.IndexOf('=');
            var (name, value) = equals < 0 ? (part, "") : (part[..equals], part[(equals + 1)..]);
            switch (name)
            {
                case "open":
                    check.Open = value;
                    break;
                case "language":
                    check.Language = Core.Language.Of(value);
                    break;
                case "hour":
                    check.Hour = LightTable.ParseTime(value);
                    break;
                case "time":
                    check.Time = double.Parse(value, CultureInfo.InvariantCulture);
                    break;
                case "chosen":
                    check.Chosen = value;
                    break;
                case "gamepad":
                    check.Gamepad = true;
                    break;
                case "frames":
                    check.Frames = Math.Max(1, int.Parse(value, CultureInfo.InvariantCulture));
                    break;
                case "shot":
                    check.Shot = value;
                    break;
                case "backdrop":
                    check.Backdrop = value;
                    break;
                case "bare":
                    check.Bare = true;
                    break;
                default:
                    throw new ArgumentException($"EVEREST_SCREENS has no part {name}");
            }
        }
        return check;
    }

    /// <summary>Puts the screens as asked, and the picture's taken once the frames are drawn.</summary>
    public void Run(Screens screens)
    {
        _screens = screens;
        ProcessMode = ProcessModeEnum.Always;
        screens.AddChild(this);
        if (Backdrop is not null)
        {
            screens.Backdrop(ImageTexture.CreateFromImage(Image.LoadFromFile(Backdrop)));
        }
        screens.Stage(Open);
        if (Bare)
        {
            screens.Bare();
        }
        if (Gamepad)
        {
            screens.UseGamepad();
        }
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_frame == 3 && Chosen is not null)
        {
            _screens.ChooseLine(Chosen);
        }
        if (_frame < Frames)
        {
            return;
        }
        if (Shot is not null)
        {
            var error = GetViewport().GetTexture().GetImage().SavePng(Shot);
            GD.Print($"Everest screens check: {Open} written to {Shot} ({error})");
        }
        GetTree().Quit();
    }
}

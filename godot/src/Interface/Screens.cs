using System;
using System.Collections.Generic;
using System.Runtime;
using Everest.Climbing;
using Everest.Content;
using Everest.Core;
using Everest.Core.BaseCamp;
using Everest.Core.Climb;
using CheckedKit = Everest.Physics.Kit;
using Everest.Simulation;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The game's screens over the mountain (#406, docs/design/godot-interface.md): the main menu when
/// the game starts, over the Icefall at dawn; the climb; the pause, over the climb's last
/// picture held still, when Esc or the gamepad's Start is pressed (or the game loses the screen);
/// the settings from either. Screens stand one over another and Esc goes back down them. The night
/// closes between the menu and the climb and opens again, so the view never jumps. The game is
/// paused while a screen is up; the screens themselves run on. Nothing of it is drawn in the
/// benchmark, which times the climb alone.
/// </summary>
public sealed partial class Screens : CanvasLayer
{
    private Control _root = null!;
    private FrozenFrame _frozen = null!;
    private Control _veil = null!;
    private Shade _shade = null!;
    private Control _stand = null!;
    private HintBar _hints = null!;
    private Curtain _curtain = null!;
    private MenuView _view = null!;
    private readonly List<Screen> _stack = [];
    internal FpsCounter Counter { get; private set; } = null!;
    private Settings _settings = null!;
    private Daylight _daylight = null!;
    private Walker _walker = null!;
    private Climb? _climb;
    private Debriefing? _debriefing;
    private Node? _snow;
    private CanvasLayer? _hud;
    private ScreensCheck? _check;
    private double _scale;
    private double _climbHour;
    private bool _started;
    private bool _busy = true;
    private bool _gamepad;
    private bool _mouseWasCaptured;

    // A scene that owns its own pause menu supplies the live picture and the way back.
    private sealed record SettingsOverlay(Action<Graphics> Draw, Action Close);
    private SettingsOverlay? _overlay;

    internal static void OpenSettings(Node parent, Graphics graphics, Action<Graphics> draw, Action close) =>
        parent.AddChild(new Screens { Name = "Settings", Graphics = graphics, _overlay = new(draw, close) });

    /// <summary>What the screens say, in the language chosen.</summary>
    public Words Words { get; private set; } = null!;

    /// <summary>How the picture is drawn: the player's choice in the settings, or the command line's.</summary>
    public Graphics Graphics { get; private set; } = new();

    /// <summary>True while the game fills the screen.</summary>
    public bool Fullscreen => DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;

    public override void _Ready()
    {
        // No menu over the benchmark, nor the climb through, which plays by itself.
        if (_overlay is null && Options.Parse(OS.GetCmdlineUserArgs()) is { Benchmark: true } or { ClimbThrough: true })
        {
            QueueFree();
            return;
        }
        // Only allocate the menu controls and camera when they will enter the tree.
        _root = new() { Name = "Root", MouseFilter = Control.MouseFilterEnum.Ignore };
        _veil = new() { Name = "Veil", MouseFilter = Control.MouseFilterEnum.Ignore };
        _shade = new() { Name = "Shade" };
        _stand = new() { Name = "Stand", MouseFilter = Control.MouseFilterEnum.Ignore };
        _hints = new() { Name = "Hints" };

        // Godot 4.8's default UI actions include the directional buttons and stick,
        // but not A/B. Extend only accept and cancel, keeping the existing keys.
        static void Bind(string action, JoyButton button)
        {
            var input = new InputEventJoypadButton { Device = -1, ButtonIndex = button };
            if (!InputMap.ActionHasEvent(action, input)) InputMap.ActionAddEvent(action, input);
        }
        Bind("ui_accept", JoyButton.A);
        Bind("ui_cancel", JoyButton.B);
        Layer = 10;
        ProcessMode = ProcessModeEnum.Always;
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _settings = Settings.Load();
        Counter = FpsCounter.Attach(GetTree(), _settings);
        if (_overlay is null)
        {
            _view = new() { Name = "MenuView" };
            AddChild(_view);
            _frozen = new() { Name = "Frozen" };
            _root.AddChild(_frozen);
            Graphics = Options.Parse(OS.GetCmdlineUserArgs(), _settings.Graphics).Graphics;
            _check = ScreensCheck.FromEnvironment();
        }
        _veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_veil);
        _veil.AddChild(_shade);
        _stand.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _veil.AddChild(_stand);
        _veil.AddChild(_hints);
        Words = Words.In(_check?.Language ?? _settings.Language ?? Language.OfLocale(OS.GetLocale()));
        Fit();
        GetViewport().SizeChanged += Fit;
        if (_overlay is not null)
        {
            _busy = false;
            Push(new SettingsScreen());
            return;
        }
        _curtain = new() { Name = "Curtain" };
        _root.AddChild(_curtain);
        _veil.Visible = false;
        Callable.From(Start).CallDeferred();
    }

    public override void _ExitTree()
    {
        // Benchmark and climb-through runs skip the controls and their resize subscription.
        if (_root is not null) GetViewport().SizeChanged -= Fit;
    }

    public override void _Input(InputEvent input)
    {
        Notice(input);
        if (_busy)
        {
            if (input is not InputEventMouseMotion)
            {
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (_stack.Count == 0)
        {
            if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start })
            {
                GetViewport().SetInputAsHandled();
                // Esc closes a sheet open over the climb first, and pauses the climb once none is, or
                // the one open lasts (the tent's).
                if ((_hud as WalkHud)?.Hud is { Open: { Lasting: false } } climb && input is InputEventKey)
                {
                    climb.Close();
                }
                else
                {
                    Pause();
                }
            }
            return;
        }
        if (input.IsActionPressed("ui_cancel") && !input.IsEcho()
            || input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start } && _stack[^1] is PauseScreen)
        {
            GetViewport().SetInputAsHandled();
            _stack[^1].Back();
            return;
        }
        // A key or a button with nothing chosen (the mouse left it so) chooses the screen's line again.
        if (GetViewport().GuiGetFocusOwner() is null && IsMove(input))
        {
            GetViewport().SetInputAsHandled();
            _stack[^1].Choose();
        }
    }

    public override void _Notification(int what)
    {
        // The game left for another window: the climb waits on the pause.
        if (what == NotificationApplicationFocusOut && _started && _stack.Count == 0 && !_busy && _check is null)
        {
            Pause();
        }
    }

    /// <summary>Puts <paramref name="screen"/> up over the one up now.</summary>
    public void Push(Screen screen)
    {
        if (_stack.Count > 0)
        {
            _stack[^1].Remember();
            _stack[^1].Visible = false;
        }
        _stack.Add(screen);
        _stand.AddChild(screen);
        screen.Open(this);
        Hint();
    }

    /// <summary>Go back one screen, or return to the pause menu that opened Settings.</summary>
    public void Pop()
    {
        if (_stack.Count <= 1)
        {
            if (_overlay is not null && !_busy)
            {
                _busy = true;
                QueueFree();
                _overlay.Close();
            }
            return;
        }
        var top = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        _stand.RemoveChild(top);
        top.QueueFree();
        var under = _stack[^1];
        under.Visible = true;
        under.Enter();
        under.Choose();
        Hint();
    }

    /// <summary>From the main menu to the climb, behind the night.</summary>
    public void Climb() => IntoClimb(null);

    internal static bool FromCity { get; set; }

    /// <summary>The menu's line to stand on when coming back from the city or from the temple.</summary>
    internal static string BackTo { get; set; } = "climb";

    /// <summary>First thing in a new place: lets go of the last one for good. Otherwise its pictures and figures are still
    /// being let go on another thread while this place asks for the same ones, and the engine loses count of who holds them.</summary>
    internal static void Sweep()
    {
        // What a thing held can itself only go once the thing is gone.
        for (int i = 0; i < 4; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    /// <summary>Ends the game with everything put away first: the place goes, then what it held. When the engine ends while
    /// another thread is still letting things go, it reports them as lost, and now and then falls over.</summary>
    internal static void Leave(SceneTree tree, int code = 0) => Callable.From(() =>
    {
        // Nor may anything be let go on that other thread while the place itself goes: both would reach for the same handles.
        Sweep();
        bool still = GC.TryStartNoGCRegion(16 << 20);
        GC.WaitForPendingFinalizers();
        tree.UnloadCurrentScene();
        if (still && GCSettings.LatencyMode == GCLatencyMode.NoGCRegion) GC.EndNoGCRegion();
        Sweep();
        tree.Quit(code);
    }).CallDeferred();

    private static bool _openedCity;

    public void Kathmandu() => Visit("res://scenes/kathmandu.tscn", "KATHMANDU    /    NEPAL");

    /// <summary>To the Monkey Temple (#701).</summary>
    public void Swayambhu() => Visit("res://scenes/swayambhu.tscn", "SWAYAMBHU    /    KATHMANDU VALLEY");

    private async void Visit(string scene, string name)
    {
        if (_busy) return;
        _busy = true;
        _openedCity = true;
        await ToSignal(_curtain.Close(0.35), Tween.SignalName.Finished);
        var loading = new Label
        {
            Text = name,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AddChild(loading);
        loading.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Callable.From(() =>
        {
            var tree = GetTree();
            if (tree.ChangeSceneToFile(scene) == Error.Ok)
                tree.Paused = false;
            else
            {
                loading.QueueFree();
                _curtain.Open(0.35);
                _busy = false;
            }
        }).CallDeferred();
    }

    /// <summary>Whether setting off from Base Camp will replace an existing climb.</summary>
    internal bool ReplacesClimb => _climb?.Underway == true;

    /// <summary>Choose a climber and a pack before setting off.</summary>
    public void NewClimb()
    {
        if (_climb is null)
        {
            Climb();
            return;
        }
        var flow = new BaseCampFlow(_climb.Mountain, new KnowledgeBase(KnowledgeFiles.All), ClimbChoices.Load(Main.Saves));
        var supplies = Core.Kathmandu.Arrival.Load(Main.Saves);
        foreach (var item in Core.BaseCamp.PackChoice.Items)
            flow.Pack.Set(item, supplies.Packed(item, flow.Pack.Counts[item]));
        Push(new ClimberScreen(flow));
    }

    /// <summary>From Base Camp to a new climb, behind the night: the climber the player
    /// said they are, with the pack they chose and prepared kit (#489).</summary>
    public void Begin(ClimberAnswers answers, IReadOnlyDictionary<PackItem, double> pack, CheckedKit kit) => IntoClimb(() =>
    {
        if (_climb?.Begin(answers, pack, kit) != true)
        {
            if (_stack[^1] is BaseCampPackScreen screen)
            {
                screen.SaveFailed();
            }
            return false;
        }
        // The new climb's hour, as the climb has lit the sky for it.
        _climbHour = _daylight.Hour;
        return true;
    });

    /// <summary>From the menus to the climb. Only a new climb has choices to save behind the curtain.</summary>
    private async void IntoClimb(Func<bool>? begin)
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        var trace = (GetParent() as Main)?.Startup?.Transition(begin is not null ? "new_game" : _started ? "return" : "continue");
        await ToSignal(_curtain.Close(0.5), Tween.SignalName.Finished);
        trace?.Mark("climb.setup.begin");
        if (begin?.Invoke() == false)
        {
            await ToSignal(_curtain.Open(0.5), Tween.SignalName.Finished);
            _busy = false;
            return;
        }
        Clear();
        _veil.Visible = false;
        _daylight.SetHour(_climbHour);
        _walker.Lamp.Visible = _daylight.Dark;
        _walker.Camera.MakeCurrent();
        SetHud(true);
        LiveSnow(false);
        _started = true;
        GetTree().Paused = false;
        trace?.Mark("climb.setup.end");
        trace?.WatchFrames();
        await ToSignal(_curtain.Open(0.8), Tween.SignalName.Finished);
        _busy = false;
    }

    /// <summary>From the pause back to the climb: the held picture fades into the moving one.</summary>
    public async void Resume()
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        var fade = _veil.CreateTween();
        fade.SetPauseMode(Tween.TweenPauseMode.Process);
        fade.TweenProperty(_veil, "modulate:a", 0f, 0.16).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        await ToSignal(fade, Tween.SignalName.Finished);
        Clear();
        _veil.Visible = false;
        _veil.Modulate = Colors.White;
        GetViewport().Disable3D = false;
        SetHud(true);
        GetTree().Paused = false;
        if (_mouseWasCaptured)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
        await ToSignal(_frozen.Thaw(0.24), Tween.SignalName.Finished);
        _busy = false;
    }

    /// <summary>From the pause to the main menu, behind the night; the climb waits where it was.</summary>
    public async void ToMainMenu()
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        await ToSignal(_curtain.Close(0.45), Tween.SignalName.Finished);
        Clear();
        _frozen.Drop();
        GetViewport().Disable3D = false;
        OpenMainMenu(0.9);
    }

    /// <summary>Leaves the game, behind the night.</summary>
    public async void Quit()
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        await ToSignal(_curtain.Close(0.35), Tween.SignalName.Finished);
        Leave(GetTree());
    }

    /// <summary>Speaks <paramref name="language"/> from now on, and in the games to come.</summary>
    public void SetLanguage(Language language)
    {
        _settings.Language = language;
        Words = Words.In(language);
        (_hud as WalkHud)?.Speak(Words);
        _debriefing?.Speak(Words);
        // Built anew once the row that changed it is done with the key.
        Callable.From(() =>
        {
            foreach (var screen in _stack)
            {
                screen.Rebuild();
            }
            Hint();
        }).CallDeferred();
    }

    /// <summary>Draws the picture as <paramref name="graphics"/> says from now on, and in the games to come.</summary>
    public void SetGraphics(Graphics graphics)
    {
        Graphics = graphics;
        _settings.Graphics = graphics;
        if (_overlay is not null) _overlay.Draw(graphics);
        else Picture.Draw(GetViewport(), _daylight, graphics);
    }

    /// <summary>Fills the screen, or runs in a window, from now on, and in the games to come.</summary>
    public void SetFullscreen(bool fullscreen)
    {
        _settings.Fullscreen = fullscreen;
        if (fullscreen)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.ExclusiveFullscreen);
        }
        else
        {
            Windowed();
        }
    }

    /// <summary>The game in a window four fifths of the screen's free space, in its middle.</summary>
    private static void Windowed()
    {
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        var free = DisplayServer.ScreenGetUsableRect();
        var size = (Vector2I)((Vector2)free.Size * 0.8f);
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(free.Position + (free.Size - size) / 2);
    }

    /// <summary>Once the mountain is built: the main menu, the night opening on it.</summary>
    private void Start()
    {
        var main = GetParent();
        _daylight = main.GetNode<Daylight>("Daylight");
        _walker = main.GetNode<Walker>("Walker");
        _hud = main.GetNodeOrNull<CanvasLayer>("Hud");
        _climb = main.GetNodeOrNull<Climb>("Climb");
        (_hud as WalkHud)?.Speak(Words);
        _snow = main.GetNodeOrNull<Node>("Snowfall");
        _climbHour = _daylight.Hour;
        _view.Build(Route.Parse(FileAccess.GetFileAsString("res://level/route.json")));
        // The player's choice of window, unless the game was started in one to be tried.
        if (_settings.Fullscreen == false && !Array.Exists(OS.GetCmdlineUserArgs(), argument => argument == "--windowed"))
        {
            Windowed();
        }
        if (_check is not null)
        {
            _check.Run(this);
            return;
        }
        // The climb's end and its places, once a climb runs (#488).
        if (_climb is { Running: true })
        {
            _debriefing = new Debriefing { Name = "Debriefing" };
            AddChild(_debriefing);
            _debriefing.Build(_climb, this, _hud as WalkHud);
        }
        OpenMainMenu(1.6);
    }

    /// <summary>The main menu over the mountain at the menu's hour, the night opening on it over
    /// <paramref name="seconds"/>.</summary>
    private async void OpenMainMenu(double seconds)
    {
        _busy = true;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        SetHud(false);
        _climbHour = _started ? _daylight.Hour : _climbHour;
        _walker.Lamp.Visible = false;
        _daylight.SetHour(_check?.Hour ?? MenuView.Hour);
        _view.Look(_check?.Time ?? 0);
        LiveSnow(true);
        _veil.Visible = true;
        _veil.Modulate = Colors.White;
        Push(new MainMenu { Started = _started || _climb?.Underway == true });
        bool returned = FromCity;
        if (FromCity)
        {
            _stack[^1].Choose(BackTo);
            (FromCity, BackTo) = (false, "climb");
        }
        await ToSignal(_curtain.Open(seconds), Tween.SignalName.Finished);
        _busy = false;
        if (!_openedCity && !returned && Options.Parse(OS.GetCmdlineUserArgs()) is var asked && (asked.Kathmandu || asked.Swayambhu))
        {
            if (asked.Swayambhu) Swayambhu();
            else Kathmandu();
            return;
        }
        if (OS.IsDebugBuild() && OS.GetEnvironment("EVEREST_KTM_MENU") == "1"
            && OS.GetEnvironment("EVEREST_KTM_CHECK") is { Length: > 0 } folder)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var frame = GetViewport().GetTexture().GetImage();
            frame.SavePng(System.IO.Path.Combine(folder, returned ? "return.png" : "menu.png"));
            if (returned) GetTree().Quit();
            else Kathmandu();
        }
    }

    /// <summary>From the climb to the pause: the climb's last picture held still under the menu.</summary>
    private void Pause() => Hold(new PauseScreen());

    /// <summary>The climb's end (#488): its debrief over its last picture held still, if the climb is
    /// on the screen to end; false while it isn't (a screen is up, or the night is passing).</summary>
    public bool Debrief(DebriefView view)
    {
        if (_busy || _stack.Count > 0)
        {
            return false;
        }
        (_hud as WalkHud)?.Hud.Close();
        Hold(new DebriefScreen(view));
        return true;
    }

    /// <summary>From the debrief to a new climb at Base Camp, behind the night (#488).</summary>
    public async void StartOver()
    {
        if (_busy || _climb is null)
        {
            return;
        }
        _busy = true;
        await ToSignal(_curtain.Close(0.5), Tween.SignalName.Finished);
        Clear();
        _frozen.Drop();
        _veil.Visible = false;
        GetViewport().Disable3D = false;
        _climb.StartOver();
        _walker.Lamp.Visible = _daylight.Dark;
        _walker.Camera.MakeCurrent();
        SetHud(true);
        GetTree().Paused = false;
        if (_mouseWasCaptured)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
        await ToSignal(_curtain.Open(0.8), Tween.SignalName.Finished);
        _busy = false;
    }

    /// <summary>From the climb to <paramref name="screen"/>: the climb's last picture held still under it.</summary>
    private async void Hold(Screen screen)
    {
        _busy = true;
        _mouseWasCaptured = Input.MouseMode == Input.MouseModeEnum.Captured;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GetTree().Paused = true;
        SetHud(false);
        Counter.SetCapturing(true);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        _frozen.Freeze(GetViewport().GetTexture().GetImage(), 0.3);
        Counter.SetCapturing(false);
        GetViewport().Disable3D = true;
        _veil.Visible = true;
        _veil.Modulate = Colors.White;
        Push(screen);
        _busy = false;
    }

    /// <summary>The snow in the air goes on falling and blowing behind the main menu, though the
    /// climb is paused, and the cloud drifting over (#450).</summary>
    private void LiveSnow(bool menu)
    {
        _daylight.ProcessMode = menu ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
        if (_snow is null)
        {
            return;
        }
        _snow.ProcessMode = menu ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
    }

    /// <summary>Takes every screen down.</summary>
    private void Clear()
    {
        foreach (var screen in _stack)
        {
            _stand.RemoveChild(screen);
            screen.QueueFree();
        }
        _stack.Clear();
    }

    /// <summary>The climb's words on the screen, the walk's and the weather's, shown or hidden.</summary>
    private void SetHud(bool visible)
    {
        if (_hud is not null)
        {
            _hud.Visible = visible;
        }
        // The snow's own words were the test's; the climb's screen has taken their place.
        if (_snow?.GetNodeOrNull<CanvasLayer>("SnowHud") is { } weather)
        {
            weather.Visible = false;
        }
    }

    internal void Hint()
    {
        if (_stack.Count > 0)
        {
            var screen = _stack[^1];
            _hints.Tell(screen.Hints(), _gamepad, screen is BaseCampScreen ? screen.Back : null);
        }
    }

    /// <summary>Draws the screens for the window's size: the theme at its scale, the hints at its foot.</summary>
    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        var scale = InterfaceScale.Of(size.X, size.Y);
        if (Math.Abs(scale - _scale) > 1e-9)
        {
            _scale = scale;
            _root.Theme = GameTheme.Build(scale);
            // The pack's header icons and spacers take their sizes when built. Refit them
            // with the rows so Set off and its save warning stay above the Back hint.
            foreach (var screen in _stack)
            {
                if (screen is BaseCampPackScreen)
                {
                    screen.Rebuild();
                }
            }
        }
        var bottom = _root.Theme!.GetConstant("hints_bottom", GameTheme.Screen);
        var left = _root.Theme.GetConstant("left", GameTheme.Screen);
        _hints.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _hints.GrowVertical = Control.GrowDirection.Begin;
        _hints.OffsetLeft = left;
        _hints.OffsetRight = left;
        _hints.OffsetBottom = -bottom;
        _hints.OffsetTop = -bottom;
    }

    /// <summary>Hints for the keys or the gamepad, whichever the player touched last.</summary>
    private void Notice(InputEvent input)
    {
        var gamepad = input switch
        {
            InputEventJoypadButton => true,
            InputEventJoypadMotion motion => Math.Abs(motion.AxisValue) > 0.5f || _gamepad,
            InputEventKey or InputEventMouseButton => false,
            InputEventMouseMotion motion => motion.Relative.Length() < 3 && _gamepad,
            _ => _gamepad,
        };
        if (gamepad != _gamepad)
        {
            _gamepad = gamepad;
            Hint();
        }
    }

    private static bool IsMove(InputEvent input) =>
        input.IsActionPressed("ui_up") || input.IsActionPressed("ui_down") || input.IsActionPressed("ui_left")
        || input.IsActionPressed("ui_right") || input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_focus_next");

    /// <summary>For <see cref="ScreensCheck"/>: the mountain alone, with no screen and no climb's screen over it.</summary>
    internal void Bare()
    {
        Visible = false;
        if (_hud is not null)
        {
            _hud.Visible = false;
        }
    }

    /// <summary>For <see cref="ScreensCheck"/>: puts the screens as a check asks, at once.</summary>
    internal void Stage(string open)
    {
        _busy = true;
        _curtain.Visible = false;
        switch (open)
        {
            case "pause":
            case "pause-settings":
                _started = true;
                _daylight.SetHour(_climbHour);
                _walker.Lamp.Visible = _daylight.Dark;
                _walker.Camera.MakeCurrent();
                GetTree().Paused = true;
                SetHud(false);
                // An Action, not a Func<Task>: Godot can't hand a Task back as a Variant.
                Callable.From(() => HoldClimb(open == "pause-settings")).CallDeferred();
                break;
            case "debrief":
            case "debrief-died":
            case "debrief-evacuated":
            case "debrief-clean":
                _started = true;
                _daylight.SetHour(_climbHour);
                _walker.Lamp.Visible = _daylight.Dark;
                _walker.Camera.MakeCurrent();
                GetTree().Paused = true;
                SetHud(false);
                Callable.From(() => HoldDebrief(DebriefSamples.View(open, _climb))).CallDeferred();
                break;
            case "banner":
            case "banner-camp":
                _daylight.SetHour(_climbHour);
                _walker.Camera.MakeCurrent();
                SetHud(true);
                _started = true;
                if (_hud is WalkHud banner)
                {
                    banner.ShowKeys(false);
                    var shown = new PlaceBanner { Name = "PlaceBanner" };
                    banner.AddChild(shown);
                    shown.Speak(Words);
                    shown.Show(DebriefSamples.Place(open, _climb), held: true);
                }
                break;
            case "climb":
            case "hud":
            case "hud-rope":
            case "pack":
            case "body":
            case "tent":
            case "tent-cooking":
            case "tent-lacking":
            case "tent-asleep":
            case "god":
                _daylight.SetHour(_climbHour);
                _walker.Camera.MakeCurrent();
                SetHud(true);
                _started = true;
                if (_hud is WalkHud walk)
                {
                    InterfaceSamples.Stage(open, walk, Words);
                }
                break;
            case "in-tent":
                // The climb itself into Base Camp's first tent, at the check's hour, if it asks for one:
                // the camps carry the eyes in, and the tent's sheet opens by itself once they're sat. A
                // climb still waiting behind Base Camp's screens (#489) is begun with the stand-in's
                // choices first (saved, as every in-tent picture's climb is).
                _daylight.SetHour(_climbHour);
                _walker.Camera.MakeCurrent();
                SetHud(true);
                _started = true;
                if (GetParent().GetNodeOrNull<Climbing.Climb>("Climb") is { Running: true } climb)
                {
                    if (!climb.Underway)
                    {
                        climb.StartOver();
                    }
                    climb.God.Teleport(climb.Mountain.Route.Tents.Camps[0].Doors[0]);
                    if (_check?.Hour is { } hour)
                    {
                        climb.God.Hour(Simulation.MountainClock.Text(hour * 3600));
                    }
                    climb.Send(new Simulation.TentDoorway(climb.Player, Simulation.Going.In));
                }
                break;
            case "climber":
            case "base-pack":
                MenuBehind();
                Push(new MainMenu());
                BaseCampSamples.Stage(open, this, _climb);
                break;
            default:
                GetTree().Paused = true;
                SetHud(false);
                _walker.Lamp.Visible = false;
                _daylight.SetHour(_check?.Hour ?? MenuView.Hour);
                _view.Still = _check?.Time is not null;
                _view.Look(_check?.Time ?? 0);
                LiveSnow(true);
                _veil.Visible = true;
                Push(new MainMenu());
                if (open is "settings" or "graphics")
                {
                    Push(new SettingsScreen());
                }
                if (open == "graphics")
                {
                    Push(new GraphicsScreen());
                }
                break;
        }
    }

    /// <summary>For <see cref="Stage"/>: the mountain at the menu's hour behind the screens, as the
    /// main menu has it.</summary>
    private void MenuBehind()
    {
        GetTree().Paused = true;
        SetHud(false);
        _walker.Lamp.Visible = false;
        _daylight.SetHour(_check?.Hour ?? MenuView.Hour);
        _view.Still = _check?.Time is not null;
        _view.Look(_check?.Time ?? 0);
        LiveSnow(true);
        _veil.Visible = true;
    }

    /// <summary>For <see cref="Stage"/>: the climb drawn for a while first, so the sky has settled
    /// in the held picture, then the pause over it.</summary>
    private async void HoldClimb(bool settings)
    {
        for (var frame = 0; frame < 10; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        _frozen.Freeze(GetViewport().GetTexture().GetImage(), 0.01);
        GetViewport().Disable3D = true;
        _veil.Visible = true;
        Push(new PauseScreen());
        if (settings)
        {
            Push(new SettingsScreen());
        }
    }

    /// <summary>For <see cref="Stage"/>: the climb drawn for a while first, then the debrief over its
    /// picture held (#488).</summary>
    private async void HoldDebrief(DebriefView view)
    {
        for (var frame = 0; frame < 10; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        _frozen.Freeze(GetViewport().GetTexture().GetImage(), 0.01);
        GetViewport().Disable3D = true;
        _veil.Visible = true;
        Push(new DebriefScreen(view));
    }

    /// <summary>For <see cref="ScreensCheck"/>: draws <paramref name="picture"/> in place of the mountain.</summary>
    internal void Backdrop(Texture2D picture)
    {
        var backdrop = new TextureRect
        {
            Name = "Backdrop",
            Texture = picture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        // Under everything, the climb's screen too, as the mountain would be.
        var under = new CanvasLayer { Name = "Under", Layer = -1 };
        AddChild(under);
        under.AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        GetViewport().Disable3D = true;
    }

    /// <summary>For <see cref="ScreensCheck"/>: hints for a gamepad.</summary>
    internal void UseGamepad()
    {
        _gamepad = true;
        Hint();
    }

    /// <summary>For <see cref="ScreensCheck"/>: chooses the line called <paramref name="key"/>.</summary>
    internal void ChooseLine(string key)
    {
        if (_stack.Count > 0)
        {
            _stack[^1].Choose(key);
        }
    }
}

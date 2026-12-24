using System;
using Everest.Core.Swayambhu;
using Everest.Core.Swayambhu.Monkeys;
using Everest.Interface;
using Godot;

namespace Everest.Swayambhu;

/// <summary>The keys, and the pages that stop the game: the notebook, the pause, and what the troop is like.</summary>
public partial class Temple
{
    internal enum Page { Play, Notebook, Pause, Troop }
    internal Page Panel { get; private set; }
    internal int Selection { get; set; }
    private Tuning _tuning = new();
    private bool _leaving;
    internal Tuning Tuning => _tuning;
    /// <summary>Whether the monkeys' paths are still being worked out.</summary>
    internal bool Digging => _troop is null;

    internal static readonly (string Name, double Hour)[] Hours = [("Sunrise", 6.8), ("Morning", 9), ("Afternoon", 15.2), ("Sunset", 16.9), ("Night", 19.6)];
    internal static readonly string[] Pauses = ["Back to the temple", "Notebook", "Wait until", "The troop", "To the foot of the stair", "To the stupa", "Leave Swayambhu"];
    internal static readonly string[] Traits = ["How many monkeys", "Aggression", "Boldness", "Greed", "Playfulness", "They steal", "They trade", "As they are at the temple"];
    internal int Wait { get; private set; } = 3;
    internal int Rows => Panel switch { Page.Notebook => Album.Subjects.Count, Page.Pause => Pauses.Length, Page.Troop => Traits.Length, _ => 0 };

    internal void Open(Page next)
    {
        // Leaving the pause or the troop's page keeps what was set there.
        if (Panel == Page.Troop) Keep();
        Selection = next == Page.Pause && Panel == Page.Troop ? 3 : 0;
        Panel = next;
        GetTree().Paused = next != Page.Play;
        Input.MouseMode = next == Page.Play ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
        _sound.Pause(next != Page.Play);
        _hud.QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) Input.MouseMode = Input.MouseModeEnum.Visible;
        else if (what == NotificationApplicationFocusOut && Panel == Page.Play && !_leaving && !_checking && _sound is not null) Open(Page.Pause);
    }

    private static Wish Keys()
    {
        static bool Down(Key key) => Input.IsPhysicalKeyPressed(key);
        static float Axis(Key plus, Key minus) => (Down(plus) ? 1 : 0) - (Down(minus) ? 1 : 0);
        return new()
        {
            Ahead = Axis(Key.W, Key.S) + Axis(Key.Up, Key.Down), Side = Axis(Key.D, Key.A), Turn = Axis(Key.Left, Key.Right), Run = Down(Key.Shift), Crouch = Down(Key.Ctrl),
            Offer = Down(Key.F), Aim = Input.IsMouseButtonPressed(MouseButton.Right), Touch = Down(Key.E)
        };
    }

    internal void Handle(InputEvent input)
    {
        if (_leaving) return;
        if (Panel != Page.Play) { Leaf(input); return; }
        if (input is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            // The longer the lens, the slower it turns.
            float slow = _camera.Fov / 71;
            _yaw -= motion.Relative.X * .0026f * slow;
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * .0023f * slow, -1.47f, 1.35f);
        }
        if (input is InputEventMouseButton { Pressed: true } click)
            switch (click.ButtonIndex)
            {
                case MouseButton.Left when _aiming > .6f: Snap(); break;
                case MouseButton.Left when _aiming == 0: Throw(); break;
                case MouseButton.WheelUp when _aiming > 0: _zoom = Mathf.Max(9, _zoom / 1.15f); break;
                case MouseButton.WheelDown when _aiming > 0: _zoom = Mathf.Min(56, _zoom * 1.15f); break;
                case MouseButton.WheelUp or MouseButton.WheelDown:
                    int way = click.ButtonIndex == MouseButton.WheelUp ? -1 : 1, food = _satchel.Chosen;
                    if (_satchel.Turn(way) && Hand is not null)
                    {
                        // The one in the hand goes back first: it is of the kind before.
                        int next = _satchel.Chosen;
                        _satchel.Choose(food);
                        PutAway();
                        _satchel.Choose(next);
                        TakeFood();
                    }
                    break;
            }
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode)
        {
            case Key.Escape: Open(Page.Pause); break;
            case Key.J: Open(Page.Notebook); break;
            case Key.E: Offer(true); break;
            case Key.Q: Clap(); break;
            case Key.G: if (Hand is null) TakeFood(); else PutAway(); break;
            case Key.F8: _day.SkipHours(1); break;
            case >= Key.Key1 and <= Key.Key5 and var number: Choose((int)(number - Key.Key1)); break;
        }
    }

    private void Leaf(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true } key) return;
        var code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        if (code == Key.Escape || code == Key.J && Panel == Page.Notebook) { if (!key.Echo) Open(Panel == Page.Troop ? Page.Pause : Page.Play); return; }
        if (code is Key.Up or Key.W) Selection = (Selection + Rows - 1) % Rows;
        else if (code is Key.Down or Key.S) Selection = (Selection + 1) % Rows;
        else if (code is Key.Left or Key.A) Alter(-1);
        else if (code is Key.Right or Key.D) Alter(1);
        else if (code is Key.Enter or Key.KpEnter or Key.E && !key.Echo) Choose();
        _hud.QueueRedraw();
    }

    /// <summary>Turns the chosen row's value one way or the other.</summary>
    internal void Alter(int way)
    {
        if (Panel == Page.Pause && Selection == 2) Wait = (Wait + way + Hours.Length) % Hours.Length;
        if (Panel != Page.Troop) return;
        float Next(float v) => Mathf.Clamp(Mathf.Round(v * 10 + way) / 10, 0, 1);
        _tuning = Selection switch
        {
            0 => (_tuning with { Count = _tuning.Count / 2 * 2 + 2 * way }).Sane(),
            1 => _tuning with { Aggression = Next(_tuning.Aggression) },
            2 => _tuning with { Boldness = Next(_tuning.Boldness) },
            3 => _tuning with { Greed = Next(_tuning.Greed) },
            4 => _tuning with { Playfulness = Next(_tuning.Playfulness) },
            5 => _tuning with { Thefts = !_tuning.Thefts },
            6 => _tuning with { Barter = !_tuning.Barter },
            _ => _tuning
        };
    }

    /// <summary>Does what the chosen row says.</summary>
    internal void Choose()
    {
        if (Panel == Page.Troop) { if (Selection == 7) _tuning = new(); else Alter(1); return; }
        if (Panel != Page.Pause) return;
        switch (Selection)
        {
            case 0: Open(Page.Play); break;
            case 1: Open(Page.Notebook); break;
            case 2:
                _day.Advance((float)((Hours[Wait].Hour - _day.LocalHour + 24) % 24 * 300));
                Open(Page.Play);
                break;
            case 3: Open(Page.Troop); break;
            case 4: ToFoot(); Open(Page.Play); break;
            case 5: ToPlaza(); Open(Page.Play); break;
            default: Leave(); break;
        }
    }

    /// <summary>Whether the visitor came on foot from the city and goes back there.</summary>
    private static bool Afoot => Kathmandu.City.AtTemple;

    // Back to the street if the visitor came from it, else to the menu.
    private void Leave()
    {
        _leaving = true;
        bool menu = !Afoot;
        if (menu) (Screens.FromCity, Screens.BackTo) = (true, "swayambhu");
        var tree = GetTree();
        tree.Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (tree.ChangeSceneToFile(menu ? "res://scenes/main.tscn" : "res://scenes/kathmandu.tscn") == Error.Ok) return;
        _leaving = false;
        if (menu) (Screens.FromCity, Screens.BackTo) = (false, "climb");
        Open(Page.Play);
        Say("The way back is closed just now.");
    }
}

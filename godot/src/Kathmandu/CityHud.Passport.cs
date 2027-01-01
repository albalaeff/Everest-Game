using Godot;
using static Everest.Kathmandu.City;

namespace Everest.Kathmandu;

public partial class CityHud
{
    private const string PassportScene = "res://src/Kathmandu/Passport/scene.tscn";
    private Control? _passport;
    private double _passportTime;
    private int _passportVisit;
    private bool _restoreWorld;
    private bool _cancelPassport;
    internal bool PresentingPassport => _passport is not null;

    // The existing menu keeps the city paused. Its Always canvas and this
    // isolated presentation keep processing, including the escape hatch.
    private bool PassportInput(InputEvent input)
    {
        if (_passport is not null)
        {
            if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
                _cancelPassport = true;
            return true;
        }
        if (Game.Panel != Page.Passport ||
            input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.E or Key.Enter or Key.KpEnter })
            return false;
        StartPassport();
        return true;
    }

    private void StartPassport()
    {
        var node = GD.Load<PackedScene>(PassportScene)?.Instantiate();
        if (node is not Control scene)
        {
            node?.Free();
            PassportUnavailable();
            return;
        }
        _passport = scene;
        _passportTime = 0;
        var done = Callable.From<bool>(ok => FinishPassport(scene, ok));
        if (!scene.HasSignal("finished") ||
            scene.Connect("finished", done, (uint)ConnectFlags.OneShot) != Error.Ok)
        {
            FinishPassport(scene, false);
            return;
        }
        // This lane has a private performance sequence. No trip or city RNG.
        scene.SetMeta("passport_visit", _passportVisit++);
        scene.ProcessMode = ProcessModeEnum.Always;
        // A Node2D parent provides no Control anchor rect. DrawSetTransform
        // scales HUD draws alone, so size the child in actual viewport units.
        scene.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        scene.Position = Vector2.Zero;
        scene.Size = GetViewportRect().Size;
        QueueRedraw();
        // The cutaway has its own World3D. Avoid rendering the entire city
        // behind it during the exchange. Restore on every exit path.
        _restoreWorld = !GetViewport().Disable3D;
        GetViewport().Disable3D = true;
        AddChild(scene);
    }

    private void FinishPassport(Control scene, bool completed)
    {
        if (!ReferenceEquals(_passport, scene) || _cancelPassport) return;
        // Reject an early completion even if a malformed scene signals success.
        bool valid = completed && _passportTime >= 12.65 && IsInstanceValid(scene) && scene.IsInsideTree() &&
            !scene.IsQueuedForDeletion() && GetTree().Paused;
        DropPassport();
        if (Game.Panel != Page.Passport) return;
        if (!valid || Game.Trip.Cleared)
        {
            PassportUnavailable();
            return;
        }
        // City.Select performs the only save, handles failure, and releases
        // the barrier only on success. Its failure notice must survive.
        Game.Select();
        if (Game.Trip.Cleared)
            Game.Notice = "Passport returned. Walk through lane 03 to your gold 4×4.";
    }

    private void PassportUnavailable()
    {
        Game.Open(Page.Play);
        Game.Notice = "The passport check could not be completed. Try again.";
        Game.Toast = 3.5f;
    }

    private void DropPassport()
    {
        var scene = _passport;
        _passport = null;
        _cancelPassport = false;
        if (_restoreWorld) GetViewport().Disable3D = false;
        _restoreWorld = false;
        if (scene is not null && IsInstanceValid(scene) && !scene.IsQueuedForDeletion())
            scene.QueueFree();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_accent > 0)
        {
            _accent = Mathf.MoveToward(_accent, 0, (float)delta / .15f);
            QueueRedraw();
        }
        if (Game.Panel == Page.Passport) Game.ParkForPassport((float)delta);
        if (_passport is not { } scene) return;
        // Escape can arrive mid-physics. Resume in idle so moving bodies
        // flush their previous queries before the next physics step.
        if (_cancelPassport)
        {
            DropPassport();
            if (Game.Panel == Page.Passport) Game.Open(Page.Play);
            return;
        }
        _passportTime += delta;
        if (_passportTime > 20 || Game.Panel != Page.Passport || !GetTree().Paused ||
            !IsInstanceValid(scene) || !scene.IsInsideTree() || scene.IsQueuedForDeletion())
        {
            FinishPassport(scene, false);
            return;
        }
        var size = GetViewportRect().Size;
        if (scene.Size != size) scene.Size = size;
    }

    public override void _Notification(int what)
    {
        if (_passport is null || what != NotificationApplicationFocusOut) return;
        DropPassport();
        Game.Open(Page.Pause);
    }

    public override void _ExitTree()
    {
        if (_passport is null) return;
        _passport = null;
        _cancelPassport = false;
        if (_restoreWorld) GetViewport().Disable3D = false;
        _restoreWorld = false;
        // Do not recapture the pointer while the city is being torn down.
        if (Game.Panel == Page.Passport) GetTree().Paused = false;
    }
}

using Everest.Core;
using Godot;
using Shot = Everest.Core.MenuDrift.Shot;

namespace Everest.Interface;

/// <summary>
/// The mountain behind the main menu (#406): the Icefall from above Base Camp at dawn, as the
/// climbers set off, the eyes drifting slowly from one spot to another and back
/// (<see cref="MenuDrift"/>), the way up the Icefall to the right of the menu's words. Its camera is the view while the main menu is up;
/// the walker's eyes take over again when the climb goes on. It moves while the game is paused for
/// the menu.
/// </summary>
public sealed partial class MenuView : Node3D
{
    /// <summary>The menu's hour on the mountain's clock, 06:24: the Icefall still in the blue shade,
    /// the first sun gold on the ridges and the peaks up the valley.</summary>
    public const double Hour = 6.4;

    /// <summary>How long the drift takes one way, in seconds.</summary>
    public const double Seconds = 50;

    private readonly Camera3D _camera = new() { Fov = 50, Near = 0.1f, Far = 40000 };
    private MenuDrift _drift = new(default, default, Seconds);
    private double _time;

    /// <summary>True while the view is the menu's.</summary>
    public bool Looking => _camera.Current;

    /// <summary>True to hold the eyes where they are, for a picture.</summary>
    public bool Still { get; set; }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_camera);
    }

    /// <summary>Sets the drift out from where the route leaves Base Camp.</summary>
    public void Build(Route route)
    {
        var camp = route.At(0);
        var up = route.At(170);
        System.Numerics.Vector3 At(Route.Point point, double x, double y, double z) =>
            new((float)(point.X + x), (float)(point.Y + y), (float)(point.Z + z));
        _drift = new MenuDrift(
            new Shot(At(camp, 9, 7.5, 27), At(up, -38, 12, -40)),
            new Shot(At(camp, 7, 8, 27.5), At(up, -35, 12, -40)),
            Seconds);
    }

    /// <summary>Makes the menu's camera the view, <paramref name="time"/> seconds into its drift.</summary>
    public void Look(double time = 0)
    {
        _time = time;
        _camera.MakeCurrent();
        Place();
    }

    public override void _Process(double delta)
    {
        if (!_camera.Current || Still)
        {
            return;
        }
        _time += delta;
        Place();
    }

    private void Place()
    {
        var shot = _drift.At(_time);
        _camera.LookAtFromPosition(new Vector3(shot.Eyes.X, shot.Eyes.Y, shot.Eyes.Z), new Vector3(shot.Target.X, shot.Target.Y, shot.Target.Z), Vector3.Up);
    }
}

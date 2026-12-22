using Godot;

namespace Everest.Kathmandu;

public partial class ExpeditionCar
{
    private static readonly StringName ObserveContact = "observe";
    private RefCounted? _scuffs;
    private bool _relocated = true;
    private MeshInstance3D _damageSkin = null!, _damageBumper = null!;

    public override void _Ready()
    {
        // City adds the car before Build creates the shell. Bind the shell at the first step.
        var script = GD.Load<GDScript>("res://src/Kathmandu/ContactScuffs.gd");
        if (script == null || !script.CanInstantiate()) return;
        _scuffs = script.New().As<RefCounted>();
        MaxContactsReported = 32;
    }

    public override void _Notification(int what)
    {
        // Godot suppresses this during rigid-body sync. Explicit placement (including
        // Recover) still sends it, even with physics interpolation disabled.
        if (what == NotificationTransformChanged) _relocated = true;
    }

    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        if (IsInstanceValid(_damageSkin) && IsInstanceValid(_damageBumper))
            _scuffs?.Call(ObserveContact, this, state, _damageSkin, _damageBumper, Driving, _relocated);
        _relocated = false;
    }
}

using Everest.Interface;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>The way from the city to the Monkey Temple and back. The hill in the city is the one seen from the streets;
/// climbing its stair begins the level in src/Swayambhu.</summary>
public partial class City
{
    /// <summary>The visitor is out at the temple and comes back to the foot of its stair, not to the airport.</summary>
    internal static bool AtTemple { get; set; }

    // A few steps before the stair, on the side of the road.
    private static readonly Vector3 HillFoot = P(-668.2f, -154.5f);

    private string HillAction(bool use)
    {
        if (Driving || Loading || AtDoor || !Trip.Stowed || Player.DistanceTo(HillFoot with { Y = Player.Y }) > 5.5f) return "";
        if (!use) return "E   Climb to Swayambhu, the Monkey Temple";
        (_changing, AtTemple) = (true, true);
        if (GetTree().ChangeSceneToFile("res://scenes/swayambhu.tscn") == Error.Ok) return "";
        (_changing, AtTemple) = (false, false);
        Say("The stair is closed just now.");
        return "";
    }

    // Back from the hill, with the stair behind.
    private void FromTemple()
    {
        AtTemple = false;
        if (!Trip.Stowed) return;
        _feet.Position = HillFoot + Vector3.Right * 1.5f + Vector3.Up * (_valley.Grade.Height(HillFoot) + .05f);
        _feet.Velocity = Vector3.Zero;
        _feet.ResetPhysicsInterpolation();
        (_yaw, _pitch) = (-Mathf.Pi / 2, 0);
    }
}

using System.IO;
using System.Threading.Tasks;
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

    private static bool _climbed;

    // EVEREST_KTM_HILL: a folder for two pictures. Goes up to the temple by the stair and, with an EVEREST_TEMPLE_DO that
    // leaves by the road, comes back.
    private async void CheckHill()
    {
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Picture(string name)
        {
            if (DisplayServer.GetName() == "headless") return;
            for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            image.SaveJpg(Path.Combine(OS.GetEnvironment("EVEREST_KTM_HILL"), name + ".jpg"), .93f);
        }
        if (_climbed)
        {
            await Frames(40);
            bool there = Player.DistanceTo(HillFoot with { Y = Player.Y }) < 3 && Mathf.Abs(Player.Y - _valley.Grade.Height(Player)) < .3f && !AtTemple;
            GD.Print($"KTM HILL back at {Player} '{Prompt}'");
            await Picture("back");
            GD.Print(there ? "KTM HILL COMPLETE" : "KTM HILL FAILED");
            Screens.Leave(GetTree(), there ? 0 : 1);
            return;
        }
        _climbed = true;
        Trip.Clear();
        Trip.Stow();
        Trip.Save(SaveFolder);
        var from = HillFoot + Vector3.Right * 7;
        _feet.Position = from + Vector3.Up * (_valley.Grade.Height(from) + .1f);
        (_yaw, _pitch) = (Mathf.Pi / 2, .06f);
        await Frames(90);
        await Picture("foot");
        for (int i = 0; i < 600 && HillAction(false) == ""; i++) { _feet.Position += Vector3.Left * .02f; await Frames(1); }
        GD.Print($"KTM HILL at {Player} '{HillAction(false)}'");
        if (HillAction(false) == "") GetTree().Quit(1);
        else HillAction(true);
    }
}

using System.Linq;
using Everest.Climbing;
using Everest.Climbers;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Walking;
using Godot;

namespace Everest;

public partial class CarryWindowProbe : Node
{
    // Moraine ground, outside Base Camp and below the first wall ladder.
    private const double StagedAlong = 16;

    private Climb _climb = null!;
    private Walker _walker = null!;

    public override void _Ready()
    {
        _climb = GetNode<Climb>("../Climb");
        _walker = GetNode<Walker>("../Walker");
    }

    public double Begin()
    {
        if (!_climb.Underway || _climb.Sherpa is null ||
            GetNodeOrNull<Figure>("../Climbers/Pemba") is null)
        {
            return -1;
        }
        var along = _climb.God.Teleport(StagedAlong);
        _climb.God.Injure();
        return along;
    }

    public Godot.Collections.Dictionary Sample()
    {
        var sherpa = _climb.Sherpa!;
        var player = _climb.Physics.Climber(_climb.Player);
        var carrier = _climb.Physics.Climber(sherpa);
        var pemba = GetNode<Figure>("../Climbers/Pemba");
        var camera = _walker.Camera.GlobalPosition;
        var chest = pemba.Pose.OnBone(ClimberRig.Chest, 0, 0, 0);
        var eye = new V3(camera.X, camera.Y, camera.Z);
        var depthBehindChest = (eye - chest).Dot(pemba.Pose.Root.Az);
        var visible = pemba.FindChildren("*", nameof(MeshInstance3D), true, false)
            .OfType<MeshInstance3D>()
            .Any(part => part.IsVisibleInTree() &&
                part.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);

        return new Godot.Collections.Dictionary
        {
            ["carried"] = player.CarriedBy == sherpa && carrier.Carrying == _climb.Player,
            ["down"] = player.Down,
            ["along"] = _climb.Physics.Along(sherpa),
            ["eye"] = camera,
            ["behind"] = depthBehindChest,
            ["height"] = eye.Y - pemba.Pose.Root.Origin.Y,
            ["carrier_visible"] = visible,
            ["yaw"] = _climb.Look.Yaw,
            ["aim_yaw"] = _climb.Look.AimYaw,
            ["carrier_chest"] = new Vector3((float)chest.X, (float)chest.Y, (float)chest.Z),
        };
    }
}

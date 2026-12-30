using System;
using System.Linq;
using System.Reflection;
using Everest.Climbing;
using Everest.Core.Climb;
using Everest.Climbers;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Physics;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest;

public partial class TreatmentWindowProbe : Node, IFigureHook
{
    private const double Seed = 2421537226;
    private static readonly MethodInfo? Restart = typeof(Climb).GetMethod("Restart", BindingFlags.Instance | BindingFlags.NonPublic);

    private Climb _climb = null!;
    private Walker _walker = null!;
    private Level _level = null!;
    private FigureFrame? _own;

    public int Order => int.MaxValue;

    public override void _Ready()
    {
        _climb = GetNode<Climb>("../Climb");
        _walker = GetNode<Walker>("../Walker");
        _level = GetNode<Level>("../Level");
        AddToGroup(IFigureHook.Group);
    }

    public void Posing(FigureFrame frame) { }

    public void Posed(FigureFrame frame)
    {
        if (frame.Who == FigureOf.Own)
        {
            _own = frame;
        }
    }

    public bool ReadyForRescue() =>
        _own is not null && GetNodeOrNull<Figure>("../Climbers/Pemba") is not null;

    public double Begin()
    {
        if (!_climb.Underway || _climb.Sherpa is null || !ReadyForRescue())
        {
            return -1;
        }
        if (Restart is null || ClimbChoices.Load(Main.Saves) is not { } choices)
        {
            return -1;
        }
        Restart.Invoke(_climb, [choices.Make(_climb.Mountain, Seed)]);
        if (_climb.Expedition.Scenario.Seed != Seed)
        {
            return -1;
        }
        // The same ordinary moraine setting used for the separately verified pickup.
        var along = _climb.God.Teleport(16);
        _climb.God.Calm();
        _climb.God.Hour("08:00");
        _climb.God.Injure();
        GD.Print($"AID STAGE seed={_climb.Expedition.Scenario.Seed} along={along:F3}");
        return along;
    }

    public Godot.Collections.Dictionary Sample()
    {
        var player = _climb.Physics.Climber(_climb.Player);
        var helper = _climb.Physics.Climber(_climb.Sherpa!);
        var injury = player.Injuries.SingleOrDefault(i => i.Part == InjuryPart.Leg && i.Kind == InjuryKind.Fracture);
        var pemba = GetNode<Figure>("../Climbers/Pemba");
        var pose = _own!.Pose;
        var camera = _walker.Camera;
        var eye = camera.GlobalPosition;
        var ground = _level.Icefall.Ground.Drawn;
        var pelvis = pemba.Pose.OnBone(ClimberRig.Pelvis, 0, 0, 0);
        var chest = pemba.Pose.OnBone(ClimberRig.Chest, 0, 0, 0);
        var leg = pose.OnBone(ClimberRig.ShinL, 0, 0, 0);
        var otherLeg = pose.OnBone(ClimberRig.ShinR, 0, 0, 0);
        var leftHand = pemba.Pose.Hand(0);
        var rightHand = pemba.Pose.Hand(1);
        var handDistance = Math.Min(Math.Min((leftHand - leg).Length, (rightHand - leg).Length),
            Math.Min((leftHand - otherLeg).Length, (rightHand - otherLeg).Length));
        var visible = pemba.FindChildren("*", nameof(MeshInstance3D), true, false)
            .OfType<MeshInstance3D>()
            .Any(part => part.IsVisibleInTree() &&
                part.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);

        return new Godot.Collections.Dictionary
        {
            ["down"] = player.Down && !player.Dead,
            ["carried"] = player.CarriedBy is not null,
            ["fracture"] = injury is not null,
            ["splinted"] = injury?.Splinted == true,
            ["treating"] = helper.Helping is { Kind: RescueKind.Aid } helping && helping.Whom == _climb.Player,
            ["progress"] = _climb.Physics.AidDue(_climb.Player) is { What: AidKind.Splint, Part: InjuryPart.Leg } due ? due.Progress : 0,
            ["helper_visible"] = visible,
            ["terrain_visible"] = _level.IsVisibleInTree(),
            ["helper_hip"] = pelvis.Y - ground.HeightAt(pelvis.X, pelvis.Z),
            ["helper_hand_to_knee"] = handDistance,
            ["chest"] = new Vector3((float)chest.X, (float)chest.Y, (float)chest.Z),
            ["leg"] = new Vector3((float)leg.X, (float)leg.Y, (float)leg.Z),
            ["eye_clearance"] = eye.Y - ground.HeightAt(eye.X, eye.Z),
            ["eye_delta"] = _own.Eyes is { } placed ? eye.DistanceTo(new Vector3((float)placed.X, (float)placed.Y, (float)placed.Z)) : -1,
            ["step"] = _climb.Expedition.Step,
        };
    }
}

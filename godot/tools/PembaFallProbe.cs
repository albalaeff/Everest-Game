using System;
using Everest.Climbing;
using Everest.Core.Climbers;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Ropework;
using Godot;

// Only in a CheckPembaFall build. Observe the final pose after the device and rung hooks.
public partial class PembaFallProbe : Node, IFigureHook
{
    private const string Wall = "block";
    private enum Phase { Climb, Slip, Rise, Hurt, Killed }

    private Climb _climb = null!;
    private FigureFrame? _frame;
    private Phase _phase;
    private bool _bothOnLine;
    private int _falling;
    private int _fullGrips;
    private double _airborne;
    private int _down;
    private int _dead;
    private double _rising;

    public int Order => int.MaxValue;

    public override void _Ready()
    {
        _climb = GetNode<Climb>("../Climb");
        AddToGroup(IFigureHook.Group);
    }

    public void Posing(FigureFrame frame) { }

    public void Posed(FigureFrame frame)
    {
        if (frame.Who == FigureOf.Pemba)
        {
            _frame = frame;
        }
    }

    public string Check()
    {
        var frame = _frame;
        _frame = null;
        if (frame?.Climber is not { } id || GetNodeOrNull<RopeGear>("../Ropework/Pemba") is not { } gear)
        {
            return _phase == Phase.Climb ? "" : "Lost Pemba's pose or rope gear";
        }
        var physics = _climb.Physics;
        var view = physics.Climber(id);
        var at = physics.Along(id);
        if (_climb.Immortal || physics.LadderCondition(Wall) != LadderCondition.Whole)
        {
            return "Expected an intact block ladder and a mortal climb";
        }
        if (view.Falling || view.Down || view.Dead)
        {
            // RopeGear.Fall supplies the hanging pose and gaze. A standing wrist or
            // rung grip must not survive the slip, even within reach of the first rung.
            var canReach = view.Hanging && !view.Dead && !view.Down && _airborne + frame.Seconds > ClimberFall.Reacts;
            if (frame.Mode != GaitMode.Hanging || frame.Look is null || frame.Grips.Left != frame.Grips.Right
                || (!canReach && frame.Grips.Left != 0))
            {
                return $"Standing pose during {_phase} at {at:F3} m";
            }
        }

        switch (_phase)
        {
            case Phase.Climb:
                if (view.Ladder != Wall || view.First != Wall || view.Second != Wall)
                {
                    _bothOnLine = false;
                    break;
                }
                // See both devices riding the line before the slip. At the slower pace the
                // jumar is sliding in his hand at 34.25 m. Waiting for the next release puts
                // him above the midpoint, where the fall can take him to the upper lip.
                var anchors = gear.Ropes.Anchors();
                _bothOnLine |= anchors is [not null, not null];
                if (at >= 34.5)
                {
                    return "Missed the lower half of the block ladder for the remount check";
                }
                if (at > 34.25 && _bothOnLine && anchors[0] is not null
                    && view.FirstAt is not null && view.SecondAt is not null
                    && (anchors[1] is not null || (gear.Ropes.Places.Jumar == DeviceAt.Held
                        && gear.Hands.Holds.Right is { } held && frame.Stance.Wrists.Right.At == held.At)))
                {
                    GD.Print($"Slipping at {at:F3} m with both devices on {Wall}");
                    physics.Upset(id, _climb.Expedition.Step);
                    _phase = Phase.Slip;
                }
                break;
            case Phase.Slip:
                if (view.Falling)
                {
                    if (!view.Hanging || view.First != Wall || view.Second != Wall)
                    {
                        return "Pemba lost the fixed line";
                    }
                    _falling++;
                    _airborne += frame.Seconds;
                    if (frame.Grips.Left == 1 && gear.Hands.Holds is { Left: { } left, Right: { } right })
                    {
                        if (frame.Stance.Wrists.Left.At.DistanceTo(left.At) > 1e-6
                            || frame.Stance.Wrists.Right.At.DistanceTo(right.At) > 1e-6)
                        {
                            return "Rungs displaced a full rope grip during the fall";
                        }
                        _fullGrips++;
                    }
                    break;
                }
                if (_fullGrips == 0 || view.Down || view.Dead || frame.Pose.Root.Ay.Y >= 0.99)
                {
                    return "Expected to hang, grab the rope and start rising from the fallen pose";
                }
                _phase = Phase.Rise;
                break;
            case Phase.Rise:
                _rising += frame.Seconds;
                if (_rising < ClimberFall.Rising)
                {
                    break;
                }
                if (view.Ladder != Wall || frame.Mode != GaitMode.Upright || frame.Pose.Root.Ay.Y < 0.99
                    || gear.Hands.Holds is not { Left: null, Right: { } jumar } || frame.Stance.Wrists.Right.At != jumar.At)
                {
                    return "Expected a natural remount with the right hand on the jumar and left free for a rung";
                }
                GD.Print($"PASS Pemba recovered on {Wall}, {_falling} hanging frames, {_fullGrips} full grips");
                // Only after recovery, stage the two non-standing states at the approach.
                _climb.God.Teleport(32.85, id);
                physics.Injure(id, InjuryPart.Leg, InjuryKind.Fracture, _climb.Expedition.Step);
                _phase = Phase.Hurt;
                break;
            case Phase.Hurt:
                if (!view.Down || Math.Abs(at - 32.85) > 0.01)
                {
                    return "Expected Down at the foot of the ladder";
                }
                if (++_down == 45)
                {
                    physics.Kill(id, _climb.Expedition.Step);
                    _phase = Phase.Killed;
                }
                break;
            case Phase.Killed:
                if (!view.Dead)
                {
                    return "Expected Dead after the lethal knock";
                }
                if (++_dead == 120)
                {
                    if (view.Falling)
                    {
                        return "Did not see Dead at rest";
                    }
                    GD.Print($"PASS Pemba retained the fall pose for {_down} Down and {_dead} Dead frames");
                    return "pass";
                }
                break;
        }
        return "";
    }
}

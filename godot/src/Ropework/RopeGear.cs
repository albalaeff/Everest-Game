using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Climbers;
using Everest.Climbing;
using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Ropes;
using Everest.Core.Ropework;
using Everest.Kit;
using Everest.Physics;
using Godot;

namespace Everest.Ropework;

/// <summary>
/// One climber's rope work drawn (#455, today's <c>ClimberRopes</c> in Godot): their two cowstails
/// from the belay loop, the screwgate carabiner on the left's and the jumar on the right's, and the
/// figure of eight on the jumar's when they lower on it; each device on the rope where the climb has
/// it, in the hand that works it, or racked at the harness; and, on the player's, the scanned glove
/// closed round a device in their hand. Off their feet, their body falls as its own physics has it
/// (<see cref="ClimberFall"/>), caught by these cowstails, and gets up again; the player's eyes go
/// with its head. Posed through the climbers' figure hook (<see cref="Ropework"/>), stepped with the
/// fixed lines (<see cref="Kit.Kit.Between"/>), drawn after them.
/// </summary>
internal sealed partial class RopeGear : Node3D
{
    private readonly MeshInstance3D[] _strands = new MeshInstance3D[2];
    private readonly StrandMesh[] _strandMeshes = new StrandMesh[2];
    private readonly Node3D?[] _gloves = new Node3D?[2];
    private readonly DeviceSteps _steps = new();
    private MeshInstance3D _carabiner = null!;
    private MeshInstance3D _gate = null!;
    private MeshInstance3D _jumar = null!;
    private MeshInstance3D _eight = null!;
    private FigureBody? _body;
    private RouteKit? _kit;
    /// <summary>Up a ladder against a wall, each hand on its rung for the fist to close round it
    /// once posed: none for a hand the rope work has, or off a ladder.</summary>
    private Pair<V3?> _onRungs;
    /// <summary>The player's last hold on the block ladder, then only the wrist
    /// displacement for the upright-to-walk blend.</summary>
    private KitBar? _lastRung;
    private (Stance Stance, Pair<double> Grips)? _beforeRelease;
    private Pair<Hold> _raised;
    private Pair<V3> _wristOffset;
    private double _ontoBank = OnRoute.Changing;
    private ClimberView? _view;
    private int _way = 1;
    private bool _drawn;
    /// <summary>The climber's own falls, and where the physics has them between the core's steps.</summary>
    private readonly ClimberFall _fall = new();
    private readonly DeviceSteps _spotSteps = new();
    private readonly List<KitBar> _bars = [];
    private IFallGround? _ground;
    private Pair<Hold>? _freeHangingWrists;
    private Climb? _climb;

    /// <summary>Whose rope work this is.</summary>
    public FigureOf Who { get; private set; }

    public ClimberRopes Ropes { get; private set; } = null!;

    /// <summary>Whether the hands worked the rope since the last frame was drawn: its sounds are new.</summary>
    public bool Reached { get; set; }

    /// <summary>What the hands did with the rope this frame, and how far the body bent for it.</summary>
    public RopeHands Hands { get; private set; }

    /// <summary>The meshes made: <paramref name="ropes"/>' cowstails as the fixed lines are drawn, its
    /// devices in the kit's steel, and, with <paramref name="gloves"/>, the player's gloves on them.</summary>
    public void Build(FigureOf who, ClimberRopes ropes, RouteKit kit, Material metal, Material rope, RopeGloves? gloves, GloveLook? look)
    {
        _kit = kit;
        Who = who;
        Ropes = ropes;
        for (var side = 0; side < 2; side++)
        {
            _strandMeshes[side] = StrandMesh.Moving(ropes.Strands[side]);
            _strands[side] = Part($"cowstail-{side}", _strandMeshes[side].Mesh, rope);
        }
        var (body, gate) = RopeHardware.CarabinerParts();
        _carabiner = Part("carabiner", KitMesh.Of(body.Build()), metal);
        _gate = Part("gate", KitMesh.Of(gate.Build()), metal);
        _jumar = Part("jumar", KitMesh.Of(RopeHardware.Jumar().Build()), metal);
        _eight = Part("eight", KitMesh.Of(RopeHardware.FigureEight().Build()), metal);
        if (gloves is not null && look is not null)
        {
            // The carabiner in the left hand, the jumar in the right, as today's.
            _gloves[0] = Glove("glove-left", gloves.Glove(RopeGrip.Carabiner, 0), look);
            _gloves[1] = Glove("glove-right", gloves.Glove(RopeGrip.Jumar, 1), look);
        }
        Visible = false;
    }

    /// <summary>Before the figure is posed: the body turned towards a rope a hand goes for, the
    /// hands' jobs with the rope this frame, and where they go for it, folded into the frame's stance
    /// and grips; or, off their feet, the body where its fall has it, and getting up from it after.
    /// With no climb (<paramref name="running"/> false, as under the benchmark), nothing is clipped:
    /// the devices hang racked at the harness. <paramref name="fallGround"/> is what a body falls on,
    /// once the level is laid.</summary>
    public void Posing(FigureFrame frame, Climb climb, bool running, IFallGround? fallGround)
    {
        // The fall solver starts from the previous skeleton. Keep the drawn release
        // out of that starting pose and out of the next frame's rope work.
        if (_beforeRelease is { } before)
        {
            frame.Pose.Again(before.Stance, before.Grips);
            _beforeRelease = null;
        }
        _lastRung = null;
        _freeHangingWrists = null;
        var physics = climb.Physics;
        var view = running && frame.Climber is { } id ? physics.Climber(id) : Racked(physics.Climber(climb.Player));
        _view = view;
        var dismount = frame.Who == FigureOf.Own && running && climb.Assisted && !_fall.Down &&
            !view.Falling && !view.Dead && !view.Down && !view.Hanging && !view.Lowering &&
            !view.Hauled && view.CarriedBy is null && !view.OnIce && climb.Passing?.Body is null &&
            view.Walking is not (Simulation.Direction.Down or Simulation.Direction.DownLeft or Simulation.Direction.DownRight);
        if (!dismount || frame.Mode != GaitMode.Ground || view.Ladder is not (null or "block"))
        {
            _ontoBank = OnRoute.Changing;
        }
        _climb = climb;
        _ground = fallGround;
        // Through a tent's door the body crawls: its rope work is put away, as in a tent.
        var shown = !(frame.Who == FigureOf.Own && running && climb.Passing?.Body is not null);
        Ropes.Show(shown);
        if (!shown)
        {
            return;
        }
        _body ??= new FigureBody(frame.Pose);
        var devices = running
            ? _steps.At(climb.Solo.Step, climb.Solo.Progress, new Pair<Point?>(view.SecondAt, view.FirstAt))
            : default;
        // Where the physics has their feet in the world, between its steps as they're drawn: at their
        // side of the trail's middle (#338), a falling body as high as the fall has it, across the
        // glacier too off the trail, and one on the ground on it as it's drawn.
        V3? spot = null;
        var spotNow = new Pair<Point?>(new Point(view.X, view.Y), new Point(view.Side, 0));
        if (running && _spotSteps.At(climb.Solo.Step, climb.Solo.Progress, spotNow) is { Left: { } point } drawn)
        {
            var side = drawn.Right?.X ?? view.Side;
            var place = view.Falling ? climb.Trail.Place(point, side) : climb.StandsOver(point, side);
            spot = new V3(place.X, place.Y, place.Z);
        }
        if (spot is { } there && fallGround is not null && frame.Climber is { } who && ClimberFall.Fallen(view))
        {
            Fall(frame, view, who, there, fallGround, devices);
            return;
        }
        if (spot is { } stood)
        {
            _fall.Stood(stood, ClimberFall.ModeOf(view, view.Ladder is { } ladder ? physics.Ladder(ladder) : null));
        }
        var root = frame.Pose.Root;
        var turn = Ropes.Turn;
        if (turn != 0)
        {
            frame.Pose.PlaceTurned(root.Origin, Quat.FromAxisAngle(new V3(0, 1, 0), turn) * Quat.FromRotation(root));
            frame.Turn += turn;
        }
        if (_fall.Down)
        {
            // Getting up: the root brought from where the body lay.
            var up = _fall.BringUp(frame.Pose.Root, frame.Seconds);
            frame.Pose.PlaceTurned(up.Origin, Quat.FromRotation(up));
        }
        root = frame.Pose.Root;
        _way = frame.Who == FigureOf.Pemba
            ? (view.Facing < 0 ? -1 : 1)
            : RopeFrames.Way(_way, RopeFrames.Heading(root), climb.Trail.Heading(view.X));
        var ground = frame.Mode == GaitMode.Ground;
        // Up a ladder against a wall, the hands and the feet on its rungs; but a hand the rope work
        // needs, as the right sliding the jumar, goes from its rung to the rope, and back.
        var rungs = frame.Mode == GaitMode.Upright && running ? Rungs(physics, view, frame.Pose.Root) : null;
        // Off the ground, a hand the rope work needs comes from where it was, on a rung.
        var free = rungs is { } on
            ? new Pair<V3?>(OnRungs.Wrist(on.Hands.Left), OnRungs.Wrist(on.Hands.Right))
            : ground
                ? default
                : new Pair<V3?>(frame.Stance.Wrists.Left.At, frame.Stance.Wrists.Right.At);
        var hands = Hands = Ropes.Reach(view, _body, frame.Seconds, _way, free, devices, ground);
        Reached = true;
        var pemba = frame.Who == FigureOf.Pemba && running && !_fall.Down && !view.Hanging && !view.Hauled && view.CarriedBy is null;
        var stance = pemba
            ? PembaMotion.AtRope(frame.Stance, hands, frame.Mode, turn, rungs is not null)
            : RopeFrames.Held(frame.Stance, hands, ground);
        if (pemba && !view.OnIce && view.Ladder is null && Math.Abs(view.Side) <= Footpath.Aside &&
            frame.Mode is GaitMode.Ground or GaitMode.Upright && _kit is { } kit)
        {
            stance = PembaMotion.Approach(stance, root, kit, physics, view.Facing);
        }
        _onRungs = default;
        if (rungs is { } holds)
        {
            _onRungs = new Pair<V3?>(
                hands.Holds.Left is null ? holds.Hands.Left : null,
                hands.Holds.Right is null ? holds.Hands.Right : null);
            // Only the last rung is shared by both stationary hand cycles.
            if (dismount && _onRungs != default && view.Ladder == "block" &&
                holds.Limbs.LeftHand == holds.Limbs.RightHand && holds.Limbs.LeftHand.Moving == 0 &&
                _kit?.Ladders.FirstOrDefault(ladder => ladder.Id == view.Ladder) is { Condition: LadderCondition.Whole } block)
            {
                _lastRung = block.Bars[^1];
                _raised = frame.Stance.Wrists;
            }
            stance = OnRungs.On(stance, holds, _onRungs);
            if (pemba)
            {
                stance = PembaMotion.ReachRungs(stance);
            }
        }
        frame.Stance = _fall.Risen(stance);
        frame.Grips = new Pair<double>(Math.Max(frame.Grips.Left, hands.Grips.Left), Math.Max(frame.Grips.Right, hands.Grips.Right));
    }

    /// <summary>A fallen frame: the body where its fall has it, caught by the cowstails, the figure
    /// placed and posed from it, the hands going for the rope once it hangs on it; the hooks after
    /// this one told it hangs.</summary>
    private void Fall(FigureFrame frame, ClimberView view, string id, V3 spot, IFallGround ground, Pair<Point?> devices)
    {
        Ropes.Show(true);
        var scene = new FallScene(view, id, frame.Seconds, spot, Ropes.Anchors(), Bars, ground);
        var (pose, grab) = _fall.Fall(scene, frame.Pose);
        frame.Pose.PlaceTurned(pose.Root.Origin, Quat.FromRotation(pose.Root));
        frame.Mode = GaitMode.Hanging;
        var hands = Hands = Ropes.Reach(view, _body!, frame.Seconds, _way, default, devices, false);
        Reached = true;
        _onRungs = default;
        frame.Stance = pose.Stance with
        {
            Wrists = new Pair<Hold>(
                ClimberFall.ReachFor(pose.Stance.Wrists.Left, hands.Holds.Left, grab),
                ClimberFall.ReachFor(pose.Stance.Wrists.Right, hands.Holds.Right, grab)),
        };
        if (frame.Who == FigureOf.Own && grab > 0 && view is
            { Falling: true, Hanging: true, Dead: false, Down: false, Hauled: false } &&
            !(view.Moving && view.Walking == Simulation.Direction.Up))
        {
            _freeHangingWrists = pose.Stance.Wrists;
        }
        frame.Grips = new Pair<double>(grab, grab);
        frame.Look = pose.Look;
    }

    /// <summary>The ladders' rails and rungs near a point, which a falling body doesn't go through.</summary>
    private IReadOnlyList<KitBar> Bars(V3 near, double reach) =>
        _kit is null ? [] : _kit.Bars(near, reach, _bars);

    /// <summary>Once the figure is posed: each device in the hand that holds it, and the player's own
    /// glove hidden where theirs is drawn on a device.</summary>
    public void Posed(FigureFrame frame)
    {
        if (!Ropes.Shown || _view is null || _body is null)
        {
            return;
        }
        if (_onRungs.Left is not null || _onRungs.Right is not null)
        {
            // The fists closed round the rungs they hold, before a device goes in a hand.
            frame.Stance = OnRungs.Grip(frame.Pose, frame.Stance, _onRungs, frame.Grips);
        }
        if (_freeHangingWrists is { } free && _ground is { } fallGround)
        {
            // The rope targets are applied after the fall solver. Check the resulting IK against
            // the same local ice surface the first-person view uses, before placing gloves and gear.
            fallGround.Around(frame.Pose.OnBone(ClimberRig.Pelvis, 0, 0, 0));
            var jobs = Ropes.Jobs;
            if (jobs.Left == HandJob.Above && Hands.Holds.Left is not null)
            {
                LimitHangingReach(frame, fallGround, 0, free.Left);
            }
            if (jobs.Right == HandJob.Above && Hands.Holds.Right is not null)
            {
                LimitHangingReach(frame, fallGround, 1, free.Right);
            }
        }
        Ropes.Hold(_view, _body);
        for (var side = 0; side < 2; side++)
        {
            if (_gloves[side] is not null && Ropes.Gloved(side))
            {
                frame.Pose.HideHand(side, true);
            }
        }
        if (frame.Who == FigureOf.Own && _view.CarriedBy is null && _fall.Down && _climb is { } climb && _ground is { } ground)
        {
            // Down, the eyes on the head as the body carries it, turned on the neck where they look,
            // and a look past the neck's reach carried round with the head, as today's scene faces it.
            var look = climb.Look;
            var (yaw, pitch) = FallEyes.Kept(frame.Pose, look.Yaw, look.Pitch);
            if (yaw != look.Yaw || pitch != look.Pitch)
            {
                look.Face(yaw, pitch);
            }
            var eyes = FallEyes.Of(frame.Pose, look.Yaw, look.Pitch, ground, _view, climb.Assisted ? null : _kit);
            frame.Eyes = _kit is { } kit
                ? FallEyes.OverRail(eyes, _fall.Body.Point(FallingBody.At.Head), look.Pitch, _view, kit)
                : eyes;
        }
        Dismount(frame);
        _drawn = true;
    }

    /// <summary>Reduce only a reach into the ice. Check the posed wrist and elbow because the
    /// shoulder and arm constraints can move them away from the requested hand position.</summary>
    private static void LimitHangingReach(FigureFrame frame, IFallGround ground, int side, Hold free)
    {
        var pose = frame.Pose;
        var stance = frame.Stance;
        var reaching = stance.Wrists[side];
        double Clearance()
        {
            double At(int index)
            {
                var point = FallingBody.Points[index];
                var joint = pose.OnBone(point.Bone, point.At.X, point.At.Y, point.At.Z);
                return ground.Depth(joint, out _) - point.Radius;
            }
            return Math.Min(At(FallingBody.At.Wrists[side]), At(FallingBody.At.Elbows[side]));
        }
        var best = Clearance();
        if (best >= 0)
        {
            return;
        }

        Stance AtShare(double share)
        {
            var elbow = (free.Elbow, reaching.Elbow) switch
            {
                ({ } from, { } to) => from.Lerp(to, share),
                _ => share > 0.5 ? reaching.Elbow : free.Elbow,
            };
            var wrist = new Hold(free.At.Lerp(reaching.At, share), elbow);
            return stance with { Wrists = side == 0 ? new(wrist, stance.Wrists.Right) : new(stance.Wrists.Left, wrist) };
        }
        var safe = 1.0;
        var blocked = 1.0;
        const double interval = 0.25;
        for (var share = 1 - interval; share >= 0; share -= interval)
        {
            pose.Again(AtShare(share), frame.Grips);
            var clearance = Clearance();
            if (clearance > best)
            {
                best = clearance;
                safe = share;
            }
            if (clearance >= 0)
            {
                safe = share;
                for (var pass = 0; pass < 4; pass++)
                {
                    var middle = (safe + blocked) * 0.5;
                    pose.Again(AtShare(middle), frame.Grips);
                    if (Clearance() >= 0)
                    {
                        safe = middle;
                    }
                    else
                    {
                        blocked = middle;
                    }
                }
                break;
            }
            blocked = share;
        }
        frame.Stance = safe == 1 ? stance : AtShare(safe);
        pose.Again(frame.Stance, frame.Grips);
    }

    /// <summary>After the rope has taken its hands, release only the remaining rung grips.</summary>
    private void Dismount(FigureFrame frame)
    {
        if (_lastRung is { } bar)
        {
            _beforeRelease = (frame.Stance, frame.Grips);
            OnRungs.Dismount(frame, bar, ref _onRungs);
            if (frame.Grips == default)
            {
                // OnRoute blends from the raised gait wrists. Replace only their
                // contribution to that blend with the position after letting go.
                var wrists = frame.Stance.Wrists;
                _wristOffset = new(wrists.Left.At - _raised.Left.At, wrists.Right.At - _raised.Right.At);
                _ontoBank = 0;
            }
        }
        else if (_ontoBank < OnRoute.Changing)
        {
            _ontoBank += frame.Seconds;
            if (_ontoBank < OnRoute.Changing && Hands.Holds == default && frame.Grips == default)
            {
                _beforeRelease = (frame.Stance, frame.Grips);
                var t = _ontoBank / OnRoute.Changing;
                Hold Hand(int side) => frame.Stance.Wrists[side].At + _wristOffset[side] * (1 - t * t * (3 - 2 * t));
                frame.Stance = frame.Stance with { Wrists = new(Hand(0), Hand(1)) };
                frame.Pose.Again(frame.Stance, frame.Grips);
            }
        }
    }

    /// <summary>The hands and feet of a climber up a ladder against a wall on its rungs, in the
    /// figure's frame <paramref name="root"/>, the feet as far up it as the figure stands: none off one.</summary>
    private RungHolds? Rungs(SlopePhysics physics, ClimberView view, Affine root)
    {
        if (_kit is null || view.Ladder is not { } ladder || view.OnIce)
        {
            return null;
        }
        var points = physics.Ladder(ladder);
        if (points.Count < 2)
        {
            return null;
        }
        var (from, to) = (points[0], points[^1]);
        var foot = _kit.OnLadder(from, to, 0);
        var rise = _kit.OnLadder(from, to, 1).Y - foot.Y;
        if (Math.Abs(rise) < 1e-6)
        {
            return null;
        }
        return OnRungs.Of(_kit, from, to, (root.Origin.Y - foot.Y) / rise, root);
    }

    /// <summary>After the ropes' steps: the cowstails and the devices where the ropes left them,
    /// shown as <paramref name="seen"/> says (not inside a body the eyes are in).</summary>
    public void Draw(bool seen)
    {
        Visible = seen && Ropes.Shown && _drawn;
        if (!Visible)
        {
            return;
        }
        Ropes.Draw();
        for (var side = 0; side < 2; side++)
        {
            _strands[side].CustomAabb = _strandMeshes[side].Write(Ropes.Strands[side]);
        }
        _carabiner.Transform = KitMesh.Transform(Ropes.CarabinerPlace);
        _gate.Transform = KitMesh.Transform(Ropes.GatePlace);
        _jumar.Transform = KitMesh.Transform(Ropes.JumarPlace);
        _eight.Visible = Ropes.Eight;
        if (Ropes.Eight)
        {
            _eight.Transform = KitMesh.Transform(Ropes.EightPlace);
        }
        for (var side = 0; side < 2; side++)
        {
            if (_gloves[side] is not { } glove)
            {
                continue;
            }
            glove.Visible = Ropes.Gloved(side);
            if (glove.Visible)
            {
                glove.Transform = KitMesh.Transform(Ropes.GlovePlace(side));
            }
        }
    }

    /// <summary>Where the climber was last drawn: the root of the figure.</summary>
    public Affine? Root => _body?.Root;

    /// <summary>A climber with nothing clipped and nothing in hand, as under the benchmark.</summary>
    private static ClimberView Racked(ClimberView view) => view with
    {
        First = null,
        Second = null,
        FirstAt = null,
        SecondAt = null,
        Clipping = null,
        JumarHeld = false,
        Lowering = false,
        Hanging = false,
        Falling = false,
        Hauling = false,
        HaulHeld = false,
        Ladder = null,
        HeldBack = null,
        Dead = false,
        Down = false,
        OnIce = false,
        CarriedBy = null,
        Carrying = null,
    };

    private MeshInstance3D Part(string name, Mesh mesh, Material material)
    {
        // Steel a few centimetres long and a 10 mm rope are under a texel of the sun's shadow map:
        // their shadows would only flicker.
        var part = new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(part);
        return part;
    }

    private Node3D Glove(string name, ToolGlove worn, GloveLook look)
    {
        var hand = new Node3D { Name = name, Visible = false };
        AddChild(hand);
        hand.AddChild(new MeshInstance3D { Mesh = FigureMeshes.Glove(worn.Glove), MaterialOverride = look.Glove, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        hand.AddChild(new MeshInstance3D { Mesh = FigureMeshes.Unbent(worn.Cuff), MaterialOverride = look.Cuff, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return hand;
    }
}

/// <summary>The player's glove on a device as their own gloves look (<see cref="OwnGloves"/>): the
/// scanned glove's pictures, and the suit's cloth for its cuff.</summary>
internal sealed record GloveLook(Material Glove, Material Cuff);

using System;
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
/// closed round a device in their hand. Posed through the climbers' figure hook
/// (<see cref="Ropework"/>), stepped with the fixed lines (<see cref="Kit.Kit.Between"/>), drawn
/// after them.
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
    private ClimberView? _view;
    private int _way = 1;
    private bool _drawn;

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
    /// and grips. With no climb (<paramref name="running"/> false, as under the benchmark), nothing
    /// is clipped: the devices hang racked at the harness.</summary>
    public void Posing(FigureFrame frame, Climb climb, bool running)
    {
        var physics = climb.Physics;
        var view = running && frame.Climber is { } id ? physics.Climber(id) : Racked(physics.Climber(climb.Player));
        _view = view;
        // Through a tent's door the body crawls: its rope work is put away, as in a tent.
        var shown = !(frame.Who == FigureOf.Own && running && climb.Passing?.Body is not null);
        Ropes.Show(shown);
        if (!shown)
        {
            return;
        }
        _body ??= new FigureBody(frame.Pose);
        var root = frame.Pose.Root;
        var turn = Ropes.Turn;
        if (turn != 0)
        {
            frame.Pose.PlaceTurned(root.Origin, Quat.FromAxisAngle(new V3(0, 1, 0), turn) * Quat.FromRotation(root));
            frame.Turn += turn;
        }
        _way = frame.Who == FigureOf.Pemba
            ? (view.Facing < 0 ? -1 : 1)
            : RopeFrames.Way(_way, RopeFrames.Heading(root), climb.Trail.Heading(view.X));
        var devices = running
            ? _steps.At(climb.Solo.Step, climb.Solo.Progress, new Pair<Point?>(view.SecondAt, view.FirstAt))
            : default;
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
        var stance = RopeFrames.Held(frame.Stance, hands, ground);
        _onRungs = default;
        if (rungs is { } holds)
        {
            _onRungs = new Pair<V3?>(
                hands.Holds.Left is null ? holds.Hands.Left : null,
                hands.Holds.Right is null ? holds.Hands.Right : null);
            stance = OnRungs.On(stance, holds, _onRungs);
        }
        frame.Stance = stance;
        frame.Grips = new Pair<double>(Math.Max(frame.Grips.Left, hands.Grips.Left), Math.Max(frame.Grips.Right, hands.Grips.Right));
    }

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
        Ropes.Hold(_view, _body);
        for (var side = 0; side < 2; side++)
        {
            if (_gloves[side] is not null && Ropes.Gloved(side))
            {
                frame.Pose.HideHand(side, true);
            }
        }
        _drawn = true;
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

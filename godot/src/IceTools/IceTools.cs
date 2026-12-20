using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Everest.Climbers;
using Everest.Climbing;
using Everest.Core.Climb;
using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Everest.Core.Level;
using Everest.Core.Sound;
using Everest.Physics;
using Everest.Simulation;
using Everest.Sound;
using Everest.Walking;
using Everest.World;
using Godot;
using PhysicsPoint = Everest.Physics.Point;

namespace Everest.IceTools;

/// <summary>
/// The ice tools on the climb (#456, today's <c>ClimberTools</c> and <c>IceStrikes</c> drawn): the
/// ice axe and, with a second tool, the technical tool, in the climbers' hands as the core has their
/// picks (<see cref="ClimberTools"/>), drawn off the pack at a face of ice, swung into each pick,
/// levered out of it for the next, and strapped on again a while after; each figure's hands on them
/// and its body standing up on its front points for them (<see cref="ToolStance"/>), as one of the
/// figures' hooks (<see cref="IFigureHook"/>, after the rope work's). The player's own hands are the
/// scanned glove closed round each shaft (<see cref="ToolHands"/>). Each pick that strikes the ice
/// leaves its crater, or breaks off a plate where it bites poorly, knocks chips and powder off
/// (<see cref="IceScars"/>, <see cref="IceMarks"/>), is heard, and jolts the player's eyes if it's
/// theirs (<see cref="StrikeKick"/>). A click swings where the player looks (<see cref="IceAiming"/>,
/// the climb's <c>ToolAim</c>).
/// </summary>
public sealed partial class IceTools : Node3D, IFigureHook
{
    /// <summary>The render layer the player's own body is drawn on alone (the climbers' own, layer
    /// 20): lit by the sun's shadow, not the headlamp's.</summary>
    private const uint OwnLayer = 1u << 19;

    /// <summary>How far into the ice the way into it is looked for past a pick, metres (today's <c>INTO</c>).</summary>
    private const double Into = 0.1;

    private Climb? _climb;
    private Walker? _walker;
    private Climbers.Climbers? _climbers;
    private Level? _level;
    private ClimbSound? _sound;
    private Task<(Geometry Axe, ToolHands AxeHands, ToolHands ToolHands)>? _making;
    private Mesh _toolMesh = null!;
    private Material? _toolLook;
    private Made? _made;
    private readonly Dictionary<FigureOf, ToolSet> _sets = [];
    private IceScars? _scars;
    private DrawnIce? _ice;
    private IceMarks? _marks;
    private readonly StrikeKick _kick = new();
    private (Terrain Terrain, IceAiming Aiming)? _aiming;
    /// <summary>Where the player's own figure was placed last, for the side a pick is aimed to.</summary>
    private Affine? _ownRoot;

    /// <summary>How far after the rope work the tools pose the figures, and before the devices.</summary>
    public int Order => 10;

    /// <summary>What the tools are drawn with, made once: the axe's and the technical tool's meshes in
    /// their own frames, the technical tool's material, and the scanned glove closed round each shaft.</summary>
    private sealed record Made(ArrayMesh Axe, Mesh Tool, Material? ToolLook, ToolHands AxeHands, ToolHands ToolHands);

    public override void _Ready()
    {
        // After the climbers have put the camera on the body's eyes: the strike's jolt goes on that.
        ProcessPriority = 30;
        if (Daylight.Look("climbers", 1f) <= 0)
        {
            SetProcess(false);
            return;
        }
        AddToGroup(IFigureHook.Group);
        var gear = GearModels.Parse(FileAccess.GetFileAsBytes("res://climbers/gear/gear.bin"));
        var scene = GD.Load<PackedScene>("res://climbers/gear/ice-tool.glb").Instantiate();
        var found = scene.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false);
        var model = found.Count > 0 ? (MeshInstance3D)found[0] : null;
        var toolMesh = model?.Mesh ?? new BoxMesh { Size = new Vector3(0.02f, 0.48f, 0.02f) };
        var toolLook = model?.GetActiveMaterial(0);
        var toolGeometry = model is null ? null : GeometryOf(toolMesh);
        scene.Free();
        var hand = FileAccess.GetFileAsBytes("res://climbers/hands/hand.glb");
        _toolMesh = toolMesh;
        _toolLook = toolLook;
        _making = Task.Run(() =>
        {
            var axe = ToolModels.Axe(gear);
            var scan = HandScan.Read(hand);
            var axeGrip = ClimberTools.AxeShape.Grip;
            var toolGrip = ClimberTools.ToolShape.Grip;
            var axeHands = new ToolHands(scan, axeGrip, ToolModels.ShaftOf(axe, axeGrip));
            var toolHands = new ToolHands(scan, toolGrip, toolGeometry is null ? ToolModels.Plain : ToolModels.ShaftOf(toolGeometry, toolGrip));
            return (axe, axeHands, toolHands);
        });
        _marks = new IceMarks { Name = "Marks" };
        AddChild(_marks);
        _marks.Build();
    }

    public override void _Process(double delta)
    {
        if (!Found())
        {
            return;
        }
        var seconds = Math.Min(delta, 0.1);
        if (_scars is not null)
        {
            _scars.Update(seconds);
            foreach (var fall in _scars.Fallen)
            {
                // A plate shattering where it lands: the crash of brittle ice.
                _sound?.Struck(StrikeKind.Poor, fall.Own, Vector(fall.At));
            }
            _marks!.Draw(_scars);
        }
        Coach(seconds);
        Jolt(seconds);
    }

    /// <summary>The climb's nodes, the level's ground and the tools' meshes, once they're all there.</summary>
    private bool Found()
    {
        if (_climb is null)
        {
            _climb = GetNodeOrNull<Climb>("../Climb");
            _walker = GetNodeOrNull<Walker>("../Walker");
            _climbers = GetNodeOrNull<Climbers.Climbers>("../Climbers");
            _sound = GetNodeOrNull<ClimbSound>("../Sound");
            if (_climb is not null)
            {
                _climb.ToolAim = Aim;
            }
        }
        if (_scars is null && GetNodeOrNull<Level>("../Level") is { Icefall: { } icefall } level)
        {
            _level = level;
            var drawn = icefall.Ground.Drawn;
            _ice = new DrawnIce(drawn.HeightAt);
            _scars = new IceScars(_ice);
        }
        if (_made is null && _making is { IsCompleted: true } making)
        {
            if (making.IsFaulted)
            {
                GD.PushError($"The ice tools weren't made: {making.Exception?.GetBaseException().Message}");
                _making = null;
                return false;
            }
            var (axe, axeHands, toolHands) = making.Result;
            _made = new Made(FigureMeshes.Body(axe), _toolMesh, _toolLook, axeHands, toolHands);
        }
        return _climb is not null && _walker is not null && _made is not null && _scars is not null;
    }

    public void Posing(FigureFrame frame)
    {
        if (!Found() || _climb is not { Running: true } climb || frame.Climber is not { } id || SetOf(frame.Who) is not { } set)
        {
            if (_sets.TryGetValue(frame.Who, out var idle))
            {
                idle.Active = false;
            }
            return;
        }
        var physics = climb.Physics;
        var view = physics.Climber(id);
        set.Active = true;
        if (view.Sheltered || (frame.Who == FigureOf.Own && climb.Passing?.Body is not null))
        {
            // In a tent, or through its door: the tools are on the pack where it's leant.
            set.Tools.Stowed();
            set.Stowed = true;
            return;
        }
        set.Stowed = false;
        var root = frame.Pose.Root;
        var tools = new ToolsFrame(PicksOf(climb, root, view), view.PickPoor, (int)Math.Round(view.Gear.Tools), ReadyForIce(climb, id, view));
        var holds = set.Tools.Update(frame.Seconds, tools, root);
        if (frame.Who == FigureOf.Own && frame.Mode == GaitMode.Ice && !climb.ByHand &&
            view.Walking == Direction.Up && view.Clipping is null)
        {
            frame.Receiving = set.Tools.Receiving();
        }
        frame.Stance = set.Stance.Held(frame.Stance, holds, frame.Mode, set.Tools.Swinging, frame.Seconds);
        frame.Grips = new Pair<double>(holds.Left is null ? frame.Grips.Left : 1, holds.Right is null ? frame.Grips.Right : 1);
    }

    public void Posed(FigureFrame frame)
    {
        if (!_sets.TryGetValue(frame.Who, out var set))
        {
            return;
        }
        var own = frame.Who == FigureOf.Own;
        var figure = _climbers?.GetNodeOrNull<Figure>(own ? "Own" : "Pemba");
        if (!set.Active || set.Stowed)
        {
            set.Points.Kicked(GaitMode.Ground, 0);
            set.Show(false, false);
            figure?.AxeOnPack(true);
            return;
        }
        var root = frame.Pose.Root;
        var drawn = set.Tools.Place(new FigureBody(frame.Pose), out var hidden);
        set.Place(root, drawn);
        for (var side = 0; side < 2; side++)
        {
            if (hidden[side])
            {
                frame.Pose.HideHand(side, true);
            }
        }
        figure?.AxeOnPack(!set.Tools.AxeOut);
        if (own)
        {
            _ownRoot = root;
        }
        foreach (var strike in set.Tools.Strikes)
        {
            if (strike.Struck)
            {
                _scars!.Struck(strike.Blade, strike.Poor, own);
                if (own)
                {
                    _kick.Strike(strike.Poor);
                }
            }
            else
            {
                _scars!.Pulled(strike.Blade);
            }
            var kind = !strike.Struck ? StrikeKind.Pull : strike.Poor ? StrikeKind.Poor : StrikeKind.Strike;
            _sound?.Struck(kind, own, Vector(strike.Blade.Point));
        }
        // Up a face, each boot's front points leave their slots where it's kicked in.
        foreach (var foot in set.Points.Kicked(frame.Mode, frame.Stance.Phase))
        {
            var (sole, heading) = FrontPoints.Boot(frame.Pose, foot);
            _scars!.KickedIn(sole, heading);
        }
    }

    /// <summary>A figure's tools, made the first time they're wanted: the player's with the scanned
    /// glove on each shaft, on the player's own layer.</summary>
    private ToolSet? SetOf(FigureOf who)
    {
        if (_sets.TryGetValue(who, out var set))
        {
            return set;
        }
        if (_made is not { } made || _climbers?.Kit is not { } kit)
        {
            return null;
        }
        set = new ToolSet(who == FigureOf.Own, made, kit) { Name = who == FigureOf.Own ? "Own" : "Pemba" };
        AddChild(set);
        _sets[who] = set;
        return set;
    }

    /// <summary>A climber's picks in the ice, the one they hang from first: each where it is in the
    /// physics' plane, and in their figure's own frame, with the way across the ice there to their
    /// right and the way into it, into a face or down into the ground over its lip.</summary>
    private static List<ToolPick> PicksOf(Climb climb, Affine root, ClimberView view)
    {
        var picks = new List<ToolPick>();
        if (!view.OnIce)
        {
            return picks;
        }
        var terrain = climb.Physics.Terrain;
        var trail = climb.Trail;
        var unturned = root.Inverse();
        for (var index = 0; index < view.Picks.Count; index++)
        {
            var plane = view.Picks[index];
            var hand = index < view.PickHands.Count ? view.PickHands[index] : Hand.Right;
            var at = unturned.Point(Place(trail, plane));
            var across = unturned.TurnedWay(new V3(1, 0, 0)).Normalized();
            if (across.X < 0)
            {
                across = -across;
            }
            var way = ClimberTools.IntoIce(terrain.Height, plane);
            var deeper = unturned.Point(Place(trail, new PhysicsPoint(plane.X + way.X * Into, plane.Y + way.Y * Into)));
            picks.Add(new ToolPick(plane, at, across, (deeper - at).Normalized(), hand));
        }
        return picks;
    }

    /// <summary>Whether a climber's tools are wanted out of the pack: on the ice, or on their feet at the
    /// foot or the lip of a face of ice with no ladder, to climb it.</summary>
    private static bool ReadyForIce(Climb climb, string id, ClimberView view)
    {
        if (view.OnIce)
        {
            return true;
        }
        if (view.Falling || view.Lowering || view.Ladder is not null || view.Dead || view.Down)
        {
            return false;
        }
        return climb.Physics.IceWall(id) is IceWallEnd.Foot or IceWallEnd.Lip;
    }

    /// <summary>Where a click of <paramref name="hand"/>'s swings, from the player's own eyes where they
    /// look (the climb's <c>ToolAim</c>): the next pick of that hand's goes in as far to the side as
    /// they looked.</summary>
    private Aimed? Aim(Hand? hand)
    {
        if (_climb is not { Running: true } climb || AimFrom(climb) is not { } from)
        {
            return null;
        }
        var swing = from.Aiming.Aim(hand, from.Eyes, climb.Look.Yaw, climb.Look.Pitch, from.Way, out var pick);
        if (pick is { } picked && hand is { } swung && _sets.TryGetValue(FigureOf.Own, out var own) && _ownRoot is { } root)
        {
            var right = root.TurnedWay(new V3(1, 0, 0)).X < 0 ? -1 : 1;
            own.Tools.AimFor(swung, IceAiming.Rightward(climb.Trail, picked.World, right));
        }
        return swing;
    }

    /// <summary>What a swing is aimed from now: the aiming over the climb's ground, the player's eyes in
    /// the world, and the way the body faces along the route (1 up it): up the face it's on or at, else
    /// the way it looks.</summary>
    private (IceAiming Aiming, V3 Eyes, int Way)? AimFrom(Climb climb)
    {
        if (_walker is null)
        {
            return null;
        }
        var terrain = climb.Physics.Terrain;
        if (_aiming is not { } aiming || !ReferenceEquals(aiming.Terrain, terrain))
        {
            aiming = (terrain, new IceAiming(climb.Physics, climb.Player));
            _aiming = aiming;
        }
        var eye = _walker.Camera.GlobalPosition;
        var physics = climb.Physics;
        var view = physics.Climber(climb.Player);
        var face = physics.Face(physics.Along(climb.Player));
        var way = face is not null && (view.OnIce || physics.IceWall(climb.Player) == IceWallEnd.Foot)
            ? (face.Top >= face.Foot ? 1 : -1)
            : Math.Cos(climb.Look.Yaw - climb.Trail.Heading(view.X)) >= 0 ? 1 : -1;
        return (aiming.Aiming, new V3(eye.X, eye.Y, eye.Z), way);
    }

    /// <summary>The player's eyes jolted by a pick of their own striking the ice: nodded towards it and
    /// back, tipped a little, and thrown a centimetre or so at it, over a few tenths of a second. The
    /// walker puts the eyes where they go afresh each frame, so the jolt goes on top of that.</summary>
    private void Jolt(double seconds)
    {
        _kick.Advance(seconds);
        if (!_kick.Jolting || _climb is not { Running: true } || _walker is not { Still: false } walker)
        {
            return;
        }
        var camera = walker.Camera;
        var turned = camera.GlobalBasis.GetEuler(Godot.EulerOrder.Yxz);
        var basis = Basis.FromEuler(new Vector3(turned.X + (float)_kick.Pitch, turned.Y, turned.Z + (float)_kick.Roll), Godot.EulerOrder.Yxz);
        camera.GlobalTransform = new Transform3D(basis, camera.GlobalPosition - basis.Z * (float)_kick.Pushed);
    }

    private static V3 Place(Trail trail, PhysicsPoint point)
    {
        var spot = trail.Place(point);
        return new V3(spot.X, spot.Y, spot.Z);
    }

    /// <summary>A mesh's places and corners as the core's geometry, to measure it.</summary>
    private static Geometry GeometryOf(Mesh mesh)
    {
        var arrays = mesh.SurfaceGetArrays(0);
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var places = new float[vertices.Length * 3];
        for (var point = 0; point < vertices.Length; point++)
        {
            places[3 * point] = vertices[point].X;
            places[3 * point + 1] = vertices[point].Y;
            places[3 * point + 2] = vertices[point].Z;
        }
        var corners = arrays[(int)Mesh.ArrayType.Index];
        return new Geometry { Index = corners.VariantType == Variant.Type.Nil ? null : corners.AsInt32Array() }.Set(Geometry.Position, places, 3);
    }

    private static Vector3 Vector(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    /// <summary>
    /// A climber's two tools as they're drawn: each a node in its own frame (the spike's point at its
    /// origin, the shaft up, the pick out along +x) with its mesh, and on the player's, the scanned
    /// glove closed round its shaft in either hand, the one holding it shown.
    /// </summary>
    private sealed partial class ToolSet : Node3D
    {
        private readonly Node3D[] _tools = new Node3D[2];
        private readonly Node3D?[,] _gloves = new Node3D?[2, 2];

        public ToolSet(bool own, Made made, ClimberKit kit)
        {
            Tools = new ClimberTools(own, own ? Grips(made.AxeHands) : null, own ? Grips(made.ToolHands) : null);
            // The axe in the figures' own look, its one bone left still: drawn where the tool is.
            var steel = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/figure.gdshader") };
            steel.SetShaderParameter("fabric", kit.Fabric);
            steel.SetShaderParameter("cloth", kit.Cloth);
            steel.SetShaderParameter("bones", Still());
            var glove = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/glove.gdshader") };
            glove.SetShaderParameter("colour", kit.GloveColour);
            glove.SetShaderParameter("relief", kit.GloveRelief);
            glove.SetShaderParameter("roughness", (float)kit.Hand.Roughness);
            var cuff = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/figure.gdshader") };
            cuff.SetShaderParameter("fabric", kit.Fabric);
            cuff.SetShaderParameter("cloth", kit.Cloth);
            cuff.SetShaderParameter("bones", Still());
            for (var index = 0; index < 2; index++)
            {
                var tool = new Node3D { Name = index == 0 ? "Axe" : "Tool", Visible = false };
                AddChild(tool);
                var mesh = new MeshInstance3D
                {
                    Mesh = index == 0 ? made.Axe : made.Tool,
                    MaterialOverride = index == 0 ? steel : made.ToolLook,
                    CustomAabb = new Aabb(new Vector3(-0.3f, -0.1f, -0.1f), new Vector3(0.6f, 0.7f, 0.2f)),
                };
                if (own)
                {
                    mesh.Layers = OwnLayer;
                }
                tool.AddChild(mesh);
                _tools[index] = tool;
                if (!own)
                {
                    continue;
                }
                var hands = index == 0 ? made.AxeHands : made.ToolHands;
                for (var side = 0; side < 2; side++)
                {
                    var worn = hands.Gloves[side];
                    var held = new Node3D { Name = side == 0 ? "Left" : "Right", Visible = false };
                    tool.AddChild(held);
                    foreach (var (part, look) in new (Mesh, Material)[] { (FigureMeshes.Glove(worn.Glove), glove), (FigureMeshes.Unbent(worn.Cuff), cuff) })
                    {
                        held.AddChild(new MeshInstance3D
                        {
                            Mesh = part,
                            MaterialOverride = look,
                            Layers = OwnLayer,
                            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                        });
                    }
                    _gloves[index, side] = held;
                }
            }
        }

        public ClimberTools Tools { get; }

        public ToolStance Stance { get; } = new();

        /// <summary>The boots' front points, kicked in up a face.</summary>
        public FrontPoints Points { get; } = new();

        /// <summary>Whether the climb has the figure's climber this frame, and whether their tools are
        /// on the pack in a tent.</summary>
        public bool Active { get; set; }

        public bool Stowed { get; set; }

        /// <summary>Each tool where it's drawn in the world, the figure placed by <paramref name="root"/>,
        /// with the glove on it in the hand that holds it.</summary>
        public void Place(Affine root, Pair<ToolDrawn> drawn)
        {
            for (var index = 0; index < 2; index++)
            {
                var tool = drawn[index];
                _tools[index].Visible = tool.Shown;
                for (var side = 0; side < 2; side++)
                {
                    if (_gloves[index, side] is { } glove)
                    {
                        glove.Visible = tool.Shown && side == tool.Side;
                    }
                }
                if (!tool.Shown)
                {
                    continue;
                }
                var placed = root * Affine.Compose(tool.At, tool.Turn, V3.One);
                _tools[index].GlobalTransform = new Transform3D(new Basis(Vector(placed.Ax), Vector(placed.Ay), Vector(placed.Az)), Vector(placed.Origin));
            }
        }

        /// <summary>Both tools shown or not.</summary>
        public void Show(bool axe, bool tool)
        {
            _tools[0].Visible = axe;
            _tools[1].Visible = tool;
        }

        private static GloveGrip[] Grips(ToolHands hands) =>
            [new GloveGrip(hands.Gloves[0].Wrist, hands.Gloves[0].Forearm), new GloveGrip(hands.Gloves[1].Wrist, hands.Gloves[1].Forearm)];

        /// <summary>The figures' bones with the first left where it is: a rigid piece drawn in place.</summary>
        private static Vector4[] Still()
        {
            var still = new Vector4[ClimberRig.Count * 3];
            still[0] = new Vector4(1, 0, 0, 0);
            still[1] = new Vector4(0, 1, 0, 0);
            still[2] = new Vector4(0, 0, 1, 0);
            return still;
        }
    }
}

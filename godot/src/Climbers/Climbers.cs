using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Agents;
using Everest.Climbing;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Walking;
using Everest.World;
using Godot;

namespace Everest.Climbers;

/// <summary>
/// The climbers on the route (#403): Pemba where the climb's core has him (#451), or, where no climb
/// runs (the benchmark), ahead of the player at his own pace, walking in the prints he leaves
/// (<see cref="Leading"/>, <see cref="Core.Climbers.Walking"/>), over the ladders and up the faces
/// of ice (<see cref="OnRoute"/>); and the player's own body under their eyes, its arms, its boots
/// and its hands in their scanned gloves there when they look down (<see cref="OwnGloves"/>), its
/// eyes where the camera is; through a tent's door, kneeling, crawling and sitting as the way in and
/// out has it (#454). A hand closes as it holds a ladder or a face of ice. Walking, the camera rides on the body's
/// eyes, a little of their bob with them; when the benchmark holds the eyes still, the body hangs
/// from them. <c>EVEREST_LOOK="climbers=0"</c> leaves them out, to see what they cost.
/// </summary>
public sealed partial class Climbers : Node3D
{
    /// <summary>How far off a figure is drawn fine, metres (today's <c>FAR_OFF</c>).</summary>
    private const double FarOff = 16;

    /// <summary>How far ahead of the neck the eyes are on a trunk leaned flat, metres: crawling.</summary>
    private const double HeadReach = 0.2;

    /// <summary>How quickly the camera follows the body's eyes, a second: some of a step's bob
    /// reaches the eyes, not all of it.</summary>
    private const double Follows = 8;

    /// <summary>How far the player's head turns from their body before the body turns after it,
    /// standing, and how far round a walking body turns at most, radians.</summary>
    private const double HeadAlone = 0.6;
    private const double WalkingTurn = 0.45;

    /// <summary>How near the player's eyes come to the line up Pemba's middle, from his boots to his
    /// head, before he's drawn only into the shadow, and how far they go again before he's seen,
    /// metres: the climb's core walks the player and him along one line, so it can have one walk
    /// through the other.</summary>
    private const float Inside = 0.5f;
    private const float Clear = 0.65f;

    // The carried climber looks from above Pemba’s pack, with clearance behind its shell.
    private const double CarryEyeRise = 0.28;
    private const double CarryEyeBack = 0.76;

    /// <summary>Where Pemba stands holding a ladder's line for the player crossing it (the core's
    /// <see cref="SherpaDoing.Holding"/>): this far to the side of the line, metres, out of their way,
    /// and this far back from the ladder's end; how long he takes to step there and back, seconds.</summary>
    private const double HoldAside = 0.8;
    private const double HoldBack = 0.6;
    private const double HoldSteps = 0.8;

    /// <summary>His hands on the line, in his own frame (x to his right, y up, z behind him): the
    /// left out in front of him, the right at his hip, as a belayer holds a rope.</summary>
    private static readonly V3 LineAhead = new(-0.1, 1.02, -0.4);
    private static readonly V3 LineAtHip = new(0.17, 0.93, -0.14);

    /// <summary>The render layer the player's own body is drawn on alone (layer 20): seen and lit
    /// as everything is, and casting the sun's shadow, but not the headlamp's. The lamp is on their
    /// own head, above their eyes, inside the helmet that's drawn only into the shadows: it would
    /// throw the helmet's and the body's shadow ahead of them down the trail.</summary>
    private const uint OwnLayer = 1u << 19;

    private Route _route = null!;
    private Core.Climbers.Walking _pembaSteps = null!;
    private Core.Climbers.Walking _ownSteps = null!;
    private Leading _leading = null!;
    private OnRoute _pembaOn = null!;
    private OnRoute _ownOn = null!;
    /// <summary>Each one's walk wherever they go on the glacier, the route's or a track of their own off
    /// the trail's middle (free movement, #338).</summary>
    private Footpath _pembaPath = null!;
    private Footpath _ownPath = null!;
    /// <summary>How far to the right of the trail's middle the core had Pemba after the step before the
    /// last one and after the last: he's drawn between them.</summary>
    private double _sherpaSideFrom;
    private double _sherpaSideTo;
    private ClimberKit _kit = null!;
    private Task<(Built Near, Built Far, Built Own, Built OwnCaster, OwnHands Hands)>? _sculpting;
    private Face? _pembaFace;
    private Figure? _pemba;
    private Figure? _own;
    private OwnGloves? _gloves;
    private Walker? _walker;
    private Climb? _climb;
    /// <summary>The core's step Pemba was last read at, and how far along the route he was after the
    /// step before it and after it: he's drawn between them.</summary>
    private int _sherpaStep = -1;
    private double _sherpaFrom;
    private double _sherpaTo;
    private bool _pembaSeen = true;
    /// <summary>How far he has gone to stand holding a ladder's line, 0 to 1, and where that is.</summary>
    private double _holding;
    private LineHold _hold;
    private readonly Dictionary<string, (double From, double To)> _ladderEnds = [];
    private double _pressed;
    private double _playerWas = double.NaN;
    private double _playerPace;
    private double _pembaPace;
    private readonly PembaMotion _pembaMotion = new();
    private IceBrace _brace = null!;
    private Level? _level;
    private double _ownTurn;
    private double _aidShare;
    private int _aidLeg;
    private Vector3 _eyesOff;
    private (V3 Start, double Seconds)? _carryPickup;
    private Vector3 _cameraLeft = new(float.NaN, float.NaN, float.NaN);
    /// <summary>The nodes that change the figures as they're posed (<see cref="IFigureHook"/>: the rope
    /// work, the ice tools, the devices), in the order they're asked, and how many there were when found.</summary>
    private List<IFigureHook> _hooks = [];
    private int _hooksFound = -1;

    /// <summary>What the figures are made from, for the nodes that draw what they hold (the ice tools'
    /// gloves, #456): none until it's loaded, or with the climbers left out.</summary>
    internal ClimberKit? Kit => _kit;

    /// <summary>The player's own walk, the route's or their track off the trail's middle (#338), for the
    /// walker to press their prints where it puts their boots: none with the climbers left out.</summary>
    public Footpath? OwnPath => IsProcessing() ? _ownPath : null;

    /// <summary>The last simulation step, before the visual offset for holding a line.
    /// The sound follows his progress on ladders and ice even when the player waits.</summary>
    internal Core.Sound.PembaFooting? PembaStep { get; private set; }

    public override void _Ready()
    {
        // After the walker has put the camera where it goes this frame.
        ProcessPriority = 10;
        if (Daylight.Look("climbers", 1f) <= 0)
        {
            SetProcess(false);
            return;
        }
        _route = Route.Parse(FileAccess.GetFileAsString("res://level/route.json"));
        _pembaSteps = new Core.Climbers.Walking(_route, Footfalls.Gait.Pemba);
        _ownSteps = new Core.Climbers.Walking(_route, Footfalls.Gait.Player);
        _leading = new Leading(_pembaSteps, _route.Length);
        _pembaOn = new OnRoute(_route, _pembaSteps);
        _ownOn = new OnRoute(_route, _ownSteps);
        _pembaPath = new Footpath(_route, _pembaOn, Footfalls.Gait.Pemba, 0.03, Stands);
        _ownPath = new Footpath(_route, _ownOn, Footfalls.Gait.Player, 0.03, Stands);
        var started = Time.GetTicksMsec();
        _kit = ClimberKit.Load();
        var head = ClimberKit.Head(HeadModel.Pemba);
        // Weeks in the sun and the wind at altitude: a Sherpa's face is dark and weathered.
        _pembaFace = new Face(FigureMeshes.Head(head.Geometry), head.Skin, head.Relief, head.Oil, new Vector3(0.8f, 0.64f, 0.52f));
        var kit = _kit;
        var fit = head.Fit;
        _sculpting = Task.Run(async () =>
        {
            var hands = kit.OwnHands();
            var (near, far) = await kit.Sculpted(ClimberBody.Sherpa, fit, own: false);
            var (own, caster) = await kit.Sculpted(ClimberBody.Player, null, own: true);
            return (near, far, own, caster, await hands);
        });
        GD.Print($"Everest Godot test: the climbers' kit loaded in {Time.GetTicksMsec() - started} ms");
    }

    public override void _Process(double delta)
    {
        if (_walker is null && GetNodeOrNull<Walker>("../Walker") is { } walker)
        {
            _walker = walker;
            walker.Lamp.ShadowCasterMask &= ~OwnLayer;
            _climb = GetNodeOrNull<Climb>("../Climb");
        }
        if (_walker is null || !Made())
        {
            return;
        }
        FindHooks();
        var seconds = Math.Min(delta, 0.1);
        var player = _walker.Distance;
        _pressed = Math.Max(_pressed, Math.Min(player + Walker.PembaAhead, _route.Length));
        ShowPemba(player, seconds);
        ShowOwn(player, seconds);
        ShowPembaVisibility();
        _walker.Landings(_ownPath, _pembaPath, _leading.Distance);
    }

    /// <summary>The figures, once they're sculpted.</summary>
    private bool Made()
    {
        if (_pemba is not null)
        {
            return true;
        }
        if (_sculpting is not { IsCompleted: true } sculpting)
        {
            return false;
        }
        if (sculpting.IsFaulted)
        {
            GD.PushError($"The climbers weren't made: {sculpting.Exception?.GetBaseException().Message}");
            SetProcess(false);
            return false;
        }
        var (near, far, own, caster, hands) = sculpting.Result;
        _pemba = new Figure { Name = "Pemba" };
        AddChild(_pemba);
        _pemba.Build(_kit, ClimberBody.Sherpa, near, far, _pembaFace);
        _own = new Figure { Name = "Own" };
        AddChild(_own);
        _own.Build(_kit, ClimberBody.Player, own, null, null, caster);
        _gloves = new OwnGloves { Name = "Gloves" };
        _own.AddChild(_gloves);
        _gloves.Build(_kit, hands);
        _brace = new IceBrace(hands);
        foreach (var part in _own.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false))
        {
            ((MeshInstance3D)part).Layers = OwnLayer;
        }
        GD.Print($"Everest Godot test: Pemba {_pemba.Triangles} triangles near, the player's own body {_own.Triangles}, each of their gloves {hands.Each}");
        return true;
    }

    /// <summary>Pemba where the climb's core has him; with no climb, where his pace has him, a little
    /// short of the place ahead of the player.</summary>
    private void ShowPemba(double player, double seconds)
    {
        PembaStep = null;
        var holds = false;
        var recover = false;
        var fallen = false;
        var aid = (double?)null;
        var resetAid = true;
        var side = 0.0;
        var onLine = false;
        if (_climb is { Running: true, Sherpa: { } sherpa } climb)
        {
            var drawn = SherpaDrawn(climb, sherpa);
            var view = climb.Physics.Climber(sherpa);
            side = SherpaSide(climb);
            onLine = view.Ladder is not null || view.Falling || view.Hanging || view.OnIce || view.Lowering;
            fallen = ClimberFall.Fallen(view);
            recover = view.Falling || view.Down || view.Hanging || view.Hauled || view.CarriedBy is not null;
            resetAid = recover || onLine || view.Dead || view.Carrying is not null;
            if (!resetAid && view.Helping is { Kind: RescueKind.Aid } helping && helping.Whom == climb.Player &&
                climb.Physics.Climber(climb.Player) is { Down: true, Dead: false, Hanging: false, Hauled: false, OnLine: null, CarriedBy: null } &&
                climb.Physics.AidDue(climb.Player) is { What: AidKind.Splint, Part: InjuryPart.Leg } splint)
            {
                aid = splint.Progress;
            }
            if (climb.Rules.Sherpa.View is { Doing: SherpaDoing.Holding, Ladder: { } ladder })
            {
                holds = true;
                _hold = HoldAt(climb, ladder, sherpa);
            }
            _holding = Math.Clamp(_holding + (holds ? 1 : -1) * seconds / HoldSteps, 0, 1);
            _leading.Follow(drawn + (_hold.At - drawn) * Smooth(_holding), player, seconds);
            if (climb.Underway && !recover && !view.Dead && !view.Lowering)
            {
                PembaStep = new(_sherpaTo, view.Ladder, _leading.Pace, view.OnIce);
            }
        }
        else
        {
            _holding = 0;
            _leading.Next(player, Walker.PembaAhead, _pressed, seconds);
        }
        var share = Smooth(_holding);
        // Holding, he faces the ladder, turned round to his right if he crossed it up the route.
        var turn = _leading.Turn * (1 - share) + (_hold.Way > 0 ? -Math.PI : 0) * share;
        // Across the glacier where the core has him (#338): off the trail's middle he walks a track of
        // his own, at the pace he goes on it.
        var walked = _pembaPath.Walked;
        _pembaPath.Follow(_leading.Distance, _route.At(_leading.Distance).Along, side, onLine, seconds);
        var (pace, settled) = (_leading.Pace, _leading.Settled);
        if (_pembaPath.Off)
        {
            var going = seconds > 0 && !_pembaPath.Jumped ? (_pembaPath.Walked - walked) / seconds : 0;
            _pembaPace += (Math.Min(going / Walker.Pace, 1) - _pembaPace) * Math.Min(seconds * 6, 1);
            pace = _pembaPace < 0.02 ? 0 : _pembaPace;
            settled = 1 - Smooth(pace / 0.3);
        }
        else
        {
            _pembaPace = pace;
        }
        var pose = _pemba!.Pose;
        var leaving = _pembaPath.Mode == GaitMode.Upright && _pembaOn.ModeAt(_leading.Distance) == GaitMode.Ground;
        var back = leaving && Math.Cos(_pembaPath.Heading - _pembaPath.LineHeading) < 0;
        var reset = _pembaPath.Jumped || recover || _climb is not { Running: true };
        turn = _pembaMotion.Turn(turn, back, holds && _hold.Way > 0, seconds, reset);
        var (root, stance) = _pembaPath.Pose(pace, turn, settled, seconds);
        var walking = !reset && !_pembaPath.Off && _pembaPath.Mode == GaitMode.Ground;
        var steppingAside = walking && share > 0 && _hold.Way > 0;
        var beforeStep = steppingAside ? stance : null;
        if (steppingAside)
        {
            // How far along the trail the step aside goes, before the hold blend.
            var stride = (_hold.At - _leading.Distance) / Math.Max(1 - share, 1e-6);
            stance = _pembaMotion.StepAside(stance, turn, _holding, HoldAside, Math.Clamp(stride, -HoldBack, HoldBack));
        }
        else if (walking && share == 0)
        {
            stance = PembaMotion.Settle(stance, _pembaSteps, _leading.Distance, turn, settled);
        }
        var grips = Grips(_pembaPath.Mode);
        var look = _leading.Look;
        stance = _pembaMotion.LeaveRungs(stance, pose.Rig, leaving, seconds, reset || _pembaPath.Mode != GaitMode.Ground);
        if (share > 0)
        {
            // A step to the side of the line, out of the player's way, the line in his hands, and his
            // eyes on them coming across, or up to him.
            root = root with { Origin = root.Origin + _pembaSteps.Root(_leading.Distance).Ax * (HoldAside * share) };
            if (steppingAside && share < 1)
            {
                _level ??= GetNodeOrNull<Level>("../Level");
                if (_level?.Icefall is { } level)
                {
                    stance = PembaMotion.ClearStep(stance, root, _holding, level.Ground.Drawn);
                }
            }
            stance = stance with
            {
                Wrists = new Pair<Hold>(
                    new Hold(stance.Wrists.Left.At.Lerp(LineAhead, share), share < 0.5 ? stance.Wrists.Left.Elbow : null),
                    new Hold(stance.Wrists.Right.At.Lerp(LineAtHip, share), share < 0.5 ? stance.Wrists.Right.Elbow : null)),
            };
            grips = new Pair<double>(Math.Max(grips.Left, share), Math.Max(grips.Right, share));
            var watch = new Gaze(0, _hold.Wall ? -0.75 : -0.3);
            look = new Gaze(look.Yaw + (watch.Yaw - look.Yaw) * share, look.Pitch + (watch.Pitch - look.Pitch) * share);
        }
        (root, stance, look) = TreatmentPose(root, stance, look, aid, seconds, resetAid);
        look = _pembaMotion.Look(look, seconds, reset);
        _pembaMotion.BeforeFall(pose, fallen, _pembaPath.Jumped || !fallen && !walking);
        pose.PlaceTurned(root.Origin, Quat.FromRotation(root));
        var frame = new FigureFrame(FigureOf.Pemba, _climb is { Running: true } ? _climb.Sherpa : null, seconds, _pembaPath.Mode, pose, stance, grips);
        FigureHooks.Posing(_hooks, frame);
        _pembaMotion.AfterStep(frame, stance, beforeStep);
        pose.Pose(frame.Stance, seconds, grips: frame.Grips, look: frame.Look ?? look);
        FigureHooks.Posed(_hooks, frame);
        _pemba.Draw();
    }

    /// <summary>Pemba braces his boots and bends over the casualty's leg while the rescue rules
    /// apply the splint. Foot placement, aid progress and the lift remain owned by their usual systems.</summary>
    private (Affine Root, Stance Stance, Gaze Look) TreatmentPose(
        Affine root, Stance stance, Gaze look, double? progress, double seconds, bool reset)
    {
        if (reset || _own is not { } casualty)
        {
            _aidShare = 0;
            return (root, stance, look);
        }

        var elapsed = seconds / 0.32;
        var starting = _aidShare <= 0;
        _aidShare = Math.Clamp(_aidShare + (progress is null ? -elapsed : elapsed), 0, 1);
        if (_aidShare <= 0)
        {
            return (root, stance, look);
        }

        var pose = casualty.Pose;
        V3 Knee(int side) => pose.OnBone(side == 0 ? ClimberRig.ShinL : ClimberRig.ShinR, 0, 0, 0);
        if (starting)
        {
            _aidLeg = (Knee(0) - root.Origin).LengthSquared <= (Knee(1) - root.Origin).LengthSquared ? 0 : 1;
        }
        var knee = Knee(_aidLeg);
        var ankle = pose.OnBone(_aidLeg == 0 ? ClimberRig.FootL : ClimberRig.FootR, 0, 0, 0);
        var share = Smooth(_aidShare);
        var toward = knee - root.Origin;
        toward = new V3(toward.X, 0, toward.Z);
        var forward = -root.Az;
        var angle = Math.Atan2(forward.Cross(toward).Y, forward.Dot(toward));
        var turned = Quat.FromAxisAngle(V3.Up, angle * share) * Quat.FromRotation(root);
        var braced = Affine.Compose(root.Origin, turned, V3.One);
        var local = braced.Inverse();
        var leg = local.Point(knee);
        V3 Boot(V3 foot) => local.Point(root.Point(foot));
        Hold Hand(int side)
        {
            var along = side == 0 ? 0.18 : 0.58 + 0.09 * Math.Sin((progress ?? 1) * Math.PI * 2);
            var target = local.Point(knee.Lerp(ankle, along) + V3.Up * 0.085);
            var free = stance.Wrists[side];
            return free with { At = free.At.Lerp(target, share) };
        }

        var hips = new V3(Math.Clamp(leg.X * 0.18, -0.11, 0.11), 0.50, Math.Clamp(leg.Z * 0.18, -0.18, 0.08));
        return (braced, stance with
        {
            Hips = stance.Hips.Lerp(hips, share),
            Lean = stance.Lean + (1.05 - stance.Lean) * share,
            Ankles = new Pair<V3>(Boot(stance.Ankles.Left), Boot(stance.Ankles.Right)),
            Wrists = new Pair<Hold>(Hand(0), Hand(1)),
        }, new Gaze(look.Yaw * (1 - share), look.Pitch + (-0.75 - look.Pitch) * share, look.Roll));
    }

    private void ShowPembaVisibility()
    {
        // Use the eyes that will draw this frame, including a fall or a carry.
        var pemba = _pemba!;
        var root = pemba.Pose.Root;
        var camera = _walker!.Camera.GlobalPosition;
        var at = new Vector3((float)root.Origin.X, (float)root.Origin.Y, (float)root.Origin.Z);
        pemba.Detail(at.DistanceTo(camera) < FarOff);
        // The line up his middle: under or over him on a ladder, the eyes are well clear of him.
        var up = new Vector3((float)root.Ay.X, (float)root.Ay.Y, (float)root.Ay.Z);
        var boots = at + up * 0.15f;
        var middle = boots + up * Math.Clamp((camera - boots).Dot(up), 0, 1.55f);
        _pembaSeen = camera.DistanceTo(middle) > (_pembaSeen ? Inside : Clear);
        pemba.Seen(_pembaSeen);
    }

    /// <summary>Where Pemba stands to hold <paramref name="ladder"/>'s line: a step back from the end
    /// he crossed it to, how far along the route; which way he crossed it, up the route or down; and
    /// whether it's a ladder up a wall, where he looks down it.</summary>
    private LineHold HoldAt(Climb climb, string ladder, string sherpa)
    {
        if (!_ladderEnds.TryGetValue(ladder, out var ends))
        {
            // Where along the ground its ends are, as the rope team reads them.
            var along = climb.Physics.Ladder(ladder).Select(point => climb.Physics.Terrain.Nearest(point).Along).ToList();
            ends = (along.Min(), along.Max());
            _ladderEnds[ladder] = ends;
        }
        var (from, to) = ends;
        var way = climb.Physics.Along(sherpa) >= (from + to) / 2 ? 1 : -1;
        var end = _route.DistanceAt(way > 0 ? to : from);
        var wall = _pembaOn.ModeAt(_route.DistanceAt((from + to) / 2)) == GaitMode.Upright;
        return new LineHold(Math.Clamp(end + way * HoldBack, 0, _route.Length), way, wall);
    }

    /// <summary>The player's own body: walking under their eyes, turned after their look, or hung
    /// from the eyes where the benchmark holds them.</summary>
    private void ShowOwn(double player, double seconds)
    {
        var walker = _walker!;
        var camera = walker.Camera;
        var pose = _own!.Pose;
        // Where they stand across the glacier, as the climb draws them between its steps (#338): off the
        // trail's middle they walk a track of their own.
        var drawn = _climb is { Running: true } climbing ? climbing.Drawn : default;
        var onLine = _climb is { Running: true } && _climb.Footing.OnLine;
        _ownPath.Follow(player, _climb is { Running: true } ? drawn.Along : _route.At(player).Along, drawn.Side, onLine, seconds);
        // How fast they go, smoothed over a few frames, as a share of a walk: how far they walked,
        // along the route or across the glacier.
        var walked = _ownPath.Walked;
        var moved = double.IsNaN(_playerWas) || seconds <= 0 ? 0 : Math.Abs(walked - _playerWas) / seconds;
        var jumped = !double.IsNaN(_playerWas) && _ownPath.Jumped;
        _playerWas = walked;
        _playerPace += (Math.Min(jumped ? 0 : moved / Walker.Pace, 1) - _playerPace) * Math.Min(seconds * 6, 1);
        var pace = _playerPace < 0.02 ? 0 : _playerPace;
        var settled = 1 - Smooth(pace / 0.3);
        // The look, the world's way, from the camera.
        var ahead = -camera.GlobalBasis.Z;
        var lookYaw = Math.Atan2(-ahead.X, -ahead.Z);
        var lookPitch = Math.Asin(Math.Clamp(ahead.Y, -1, 1));
        var line = _ownPath.LineHeading;
        var wanted = Wrap(lookYaw - line);
        if (walker.Still || jumped)
        {
            // Hung from the eyes the benchmark holds: facing the way they look.
            _ownTurn = wanted;
        }
        else
        {
            // The body turns after the head once it has turned far, and less while walking.
            var head = Wrap(wanted - _ownTurn);
            var alone = HeadAlone + (1 - settled) * 0.5;
            if (Math.Abs(head) > alone)
            {
                _ownTurn += (head - Math.Sign(head) * alone) * Math.Min(seconds * 4, 1);
            }
            var most = WalkingTurn + settled * Math.PI;
            _ownTurn = Math.Clamp(Wrap(_ownTurn), -most, most);
        }
        var (root, stance) = _ownPath.Pose(pace, _ownTurn, settled, seconds);
        var heading = _ownPath.Heading;
        var grips = Grips(_ownPath.Mode);
        var running = _climb is { Running: true } climb ? climb : null;
        var through = running?.Passing?.Body;
        if (through is not null)
        {
            // Through a tent's door (#454): where the way in or out carries the body, kneeling,
            // crawling and sitting as it poses it, the hands open on the groundsheet; the eyes go with
            // it, and the body faces the way it does once the way ends.
            pose.Place(through.At.X, through.At.Y, through.At.Z, through.Heading);
            stance = through.Stance;
            heading = through.Heading;
            grips = default;
            _ownTurn = Wrap(heading - line);
        }
        else
        {
            pose.PlaceTurned(root.Origin, Quat.FromRotation(root));
        }
        if (running is not null)
        {
            // The way into a tent starts from the way the body faces.
            running.BodyHeading = heading;
        }
        var gaze = new Gaze(Wrap(lookYaw - heading), lookPitch);
        var frame = new FigureFrame(FigureOf.Own, running?.Player, seconds, _ownPath.Mode, pose, stance, grips);
        if (frame.Mode == GaitMode.Ice || _brace.Active)
        {
            // Before the rope and tool hooks, so either can take the hand as usual.
            var view = running?.Physics.Climber(running.Player);
            var upright = !walker.Still && through is null && view is
            {
                Ladder: null, Falling: false, Down: false, Dead: false, Hanging: false, Lowering: false, Sheltered: false,
                Walking: not (Simulation.Direction.Down or Simulation.Direction.DownLeft or Simulation.Direction.DownRight),
            };
            if (upright && running is not null && frame.Mode == GaitMode.Ice && pose.Root.Az.Z > 0.5 &&
                view is { OnIce: true, Gear.Tools: 1, PickHands.Count: 1 } &&
                running.Physics.Face(running.Physics.Along(running.Player)) is { } face && face.Top > face.Foot)
            {
                var lip = running.Physics.Terrain.Point(face.Top);
                _level ??= GetNodeOrNull<Level>("../Level");
                _brace.Reach(frame, view.PickHands[0] == Simulation.Hand.Right ? 0 : 1, lip.Y, _level?.Icefall, face);
            }
            else
            {
                _brace.Leave(frame, upright && view is { OnIce: false });
            }
        }
        FigureHooks.Posing(_hooks, frame);
        // The head turned from the body as far as the look is, less what a hook turned the body.
        var headYaw = Math.Clamp(Wrap(gaze.Yaw - frame.Turn), -1.1, 1.1);
        var headPitch = Math.Clamp(gaze.Pitch, -1.25, 0.6);
        var packGround = !walker.Still && !jumped && !onLine && through is null && frame.Eyes is null
            && !_brace.Active && frame.Mode == GaitMode.Ground && _ownPath.Off;
        var packLean = OwnPackLean(running, packGround, pose.Root.Ax.X, pace, seconds);
        if (packLean != 0)
        {
            frame.Stance = frame.Stance with { PackLean = packLean };
        }
        stance = frame.Stance;
        grips = frame.Grips;
        pose.Pose(stance, seconds, grips: grips, look: frame.Look ?? new Gaze(headYaw, headPitch));
        if (!walker.Still)
        {
            _brace.Touch(frame);
            // Before the eyes: a hook may pose the figure again (its hands on a ladder's rungs).
            FigureHooks.Posed(_hooks, frame);
        }
        // The doorway leads the look while crawling. Once seated, a free look needs the same
        // clearance over the shoulder as outside, including as the camera follows into the exit.
        var carriedEyes = !walker.Still && through is null && running is not null
            ? CarriedEyes(running, camera, seconds)
            : null;
        if (carriedEyes is null)
        {
            _carryPickup = null;
        }
        var eyes = carriedEyes ?? frame.Eyes ?? (walker.Still || running?.Passing?.Look is not null
            ? pose.Eyes(headYaw, headPitch)
            : pose.FirstPersonEyes(headYaw, headPitch));
        if (through is not null && frame.Eyes is null)
        {
            // On hands and knees the head reaches out ahead of the neck along the trunk, as the rig's
            // eyes, over the neck, don't: there, looking down, they'd look into the collar.
            eyes += new V3(-Math.Sin(heading), 0, -Math.Cos(heading)) * (HeadReach * Math.Sin(Math.Clamp(stance.Lean, 0, Math.PI / 2)));
        }
        var eyesAt = new Vector3((float)eyes.X, (float)eyes.Y, (float)eyes.Z);
        walker.CarriedEye = carriedEyes is not null ? eyesAt : null;
        if (walker.Still)
        {
            // The body under the eyes where they're held, and then what the hooks do to it there.
            var off = camera.GlobalPosition - eyesAt;
            var placed = pose.Root;
            pose.PlaceTurned(placed.Origin + new V3(off.X, off.Y, off.Z), Quat.FromRotation(placed));
            _eyesOff = Vector3.Zero;
            FigureHooks.Posed(_hooks, frame);
        }
        else if (frame.Eyes is not null || carriedEyes is not null)
        {
            // A fall or carry sets the eyes directly so smoothing cannot drag them through a body.
            camera.GlobalPosition = eyesAt;
            _cameraLeft = eyesAt;
            _eyesOff = Vector3.Zero;
        }
        else
        {
            // The eyes on the body's, some of its bob with them: from where the walker put them this
            // frame, or, if it didn't, from where it last did.
            var placed = camera.GlobalPosition.IsEqualApprox(_cameraLeft) ? _cameraLeft - _eyesOff : camera.GlobalPosition;
            var off = eyesAt - placed;
            _eyesOff = jumped || _eyesOff == Vector3.Zero ? off : _eyesOff.Lerp(off, (float)Math.Min(seconds * Follows, 1));
            camera.GlobalPosition = placed + _eyesOff;
            _cameraLeft = camera.GlobalPosition;
        }
        // The gloves in the figure's hands' places, before its bones are drawn with them hidden.
        _gloves!.Place(pose, frame.Mode == GaitMode.Upright ? frame.Grips : grips);
        _own.Draw();
    }

    private V3? CarriedEyes(Climb climb, Camera3D camera, double seconds)
    {
        if (climb.Sherpa is not { } sherpa || climb.Physics.Climber(climb.Player).CarriedBy != sherpa ||
            climb.Physics.Climber(sherpa).Carrying != climb.Player)
        {
            return null;
        }
        var carrier = _pemba!.Pose;
        var root = carrier.Root;
        var chest = carrier.OnBone(ClimberRig.Chest, 0, 0, 0);
        var settled = carrier.OnBone(ClimberRig.Chest, 0, CarryEyeRise, 0) + root.Az * CarryEyeBack;
        if (_carryPickup is null)
        {
            // Follow Pemba from the last drawn eye height instead of starting a standing recovery.
            var previous = float.IsFinite(_cameraLeft.X) ? _cameraLeft : camera.GlobalPosition;
            var off = new V3(previous.X, previous.Y, previous.Z) - chest;
            _carryPickup = (new V3(off.Dot(root.Ax), off.Dot(root.Ay), off.Dot(root.Az)), 0);
        }
        var (start, elapsed) = _carryPickup.Value;
        var from = chest + root.Ax * start.X + root.Ay * start.Y + root.Az * start.Z;
        var eyes = from.Lerp(settled, Smooth(elapsed / ClimberFall.Rising));
        if (elapsed < ClimberFall.Rising)
        {
            // Stay behind the pack and outside the shadow-only silhouette during the lift.
            var rear = Math.Max(CarryEyeBack - (eyes - chest).Dot(root.Az), Clear + camera.Near - (eyes - root.Origin).Dot(root.Az));
            eyes += root.Az * Math.Max(0, rear);
            _carryPickup = (start, Math.Min(elapsed + seconds, ClimberFall.Rising));
        }
        _level ??= GetNodeOrNull<Level>("../Level");
        if (_level?.Icefall is { } level)
        {
            var terrain = level.Ground.Drawn.HeightAt(eyes.X, eyes.Z);
            if (double.IsFinite(terrain))
            {
                eyes = new V3(eyes.X, Math.Max(eyes.Y, terrain + FallEyes.OffTheGround), eyes.Z);
            }
        }
        return eyes;
    }

    /// <summary>The figure hooks (<see cref="IFigureHook"/>), looked for again when their group changes.</summary>
    private void FindHooks()
    {
        var group = GetTree().GetNodesInGroup(IFigureHook.Group);
        if (group.Count == _hooksFound)
        {
            return;
        }
        _hooksFound = group.Count;
        _hooks = FigureHooks.Ordered(group.OfType<IFigureHook>());
    }

    /// <summary>How far along the route the core has Pemba, between its last two steps as the
    /// player is drawn (<see cref="Climb.Drawn"/>): straight to the last where a frame took more
    /// than one.</summary>
    private double SherpaDrawn(Climb climb, string sherpa)
    {
        var step = climb.Solo.Step;
        if (step != _sherpaStep)
        {
            var now = _route.DistanceAt(climb.AlongOf(sherpa));
            var side = climb.Physics.Climber(sherpa).Side;
            // Step zero has no preceding sample. Interpolating from the default zero
            // would send him across the whole route on the first two render frames.
            var next = _sherpaStep >= 0 && step == _sherpaStep + 1;
            _sherpaFrom = next ? _sherpaTo : now;
            _sherpaTo = now;
            _sherpaSideFrom = next ? _sherpaSideTo : side;
            _sherpaSideTo = side;
            _sherpaStep = step;
        }
        return _sherpaFrom + (_sherpaTo - _sherpaFrom) * climb.Solo.Progress;
    }

    /// <summary>Where Pemba holds a ladder's line from: how far along the route, which way he crossed
    /// it, and whether it's up a wall.</summary>
    private readonly record struct LineHold(double At, int Way, bool Wall);

    /// <summary>How hard each hand grips: round a ladder's rungs or rails, or a tool in the ice,
    /// fully; walking, not at all.</summary>
    private static Pair<double> Grips(GaitMode mode) => mode is GaitMode.Ground ? default : new Pair<double>(1, 1);

    /// <summary>Where a climber so far along the ground and so far to the right of the trail's middle
    /// stands in the world, as the climb has the glacier's ground (#338); beside the route's line, as
    /// high as it is, with no climb.</summary>
    private V3 Stands(double along, double side)
    {
        if (_climb is { } climb)
        {
            var spot = climb.Stands(along, side);
            return new V3(spot.X, spot.Y, spot.Z);
        }
        var at = _route.At(_route.DistanceAt(along));
        return new V3(at.X + side, at.Y, at.Z);
    }

    /// <summary>How far to the right of the trail's middle the core has Pemba, between its last two
    /// steps as the player is drawn.</summary>
    private double SherpaSide(Climb climb) => _sherpaSideFrom + (_sherpaSideTo - _sherpaSideFrom) * climb.Solo.Progress;

    private static double Smooth(double share)
    {
        var x = Math.Clamp(share, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static double Wrap(double angle) => Math.Atan2(Math.Sin(angle), Math.Cos(angle));
}

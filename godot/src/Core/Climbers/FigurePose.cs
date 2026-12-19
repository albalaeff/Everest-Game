using System;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>
/// A climber's figure as it moves (#403, today's <c>ClimberFigure</c> without its meshes): where it
/// stands and which way it faces, and its skeleton posed each frame from a <see cref="Stance"/>.
/// Beyond the stance a body breathes, faster as it walks; shifts its weight from foot to foot
/// standing still; its pack lags each bob of the hips and settles; a head turns to look at someone
/// near. <see cref="Skin"/> gives each bone's bend from the rest pose, for the meshes the figure is
/// drawn with: a hand hidden while another is drawn in its place shrinks into its wrist.
/// </summary>
public sealed class FigurePose
{
    /// <summary>How small a hand of the figure's own is drawn while another is drawn in its place.</summary>
    public const double Hidden = 1e-3;

    /// <summary>How far round a head turns to look at someone, at the most, in radians.</summary>
    public const double Glance = 1.5;

    /// <summary>Where a rung goes through a closed hand, in metres in the hand's frame: out from its
    /// middle to the palm's side, and down from the wrist to the fingers' first joints.</summary>
    public const double FistPalm = 0.038;
    public const double FistDown = 0.104;

    /// <summary>How long a breath takes standing and walking at altitude, in seconds.</summary>
    private const double BreathStill = 3.4;
    private const double BreathWalking = 1.7;

    /// <summary>The pack's spring on the back: how stiff, how damped, and how far it sags at the most.</summary>
    private const double PackStiff = 150;
    private const double PackDamped = 12;
    private const double PackMost = 0.025;

    /// <summary>How far a standing body shifts its weight, in metres, and how slowly, in seconds.</summary>
    private const double ShiftFar = 0.014;
    private const double ShiftSeconds = 6.5;

    private readonly ClimberRig _rig = new();
    private readonly V3[] _restPlaces;
    private readonly Quat[] _restTurns;
    private readonly bool[] _hidden = new bool[2];
    private readonly bool[] _swapped = new bool[2];
    private double _breathing;
    private double _clock;
    private double _packAt = double.NaN;
    private double _packSpeed;
    private Gaze? _gaze;

    public FigurePose()
    {
        var rest = ClimberRig.Rest();
        _restPlaces = rest.Places.ToArray();
        _restTurns = rest.Turns.ToArray();
        // Until it's first posed, the figure stands as at rest.
        _rig.Pose(ClimberRig.RestStance);
    }

    /// <summary>Where the figure stands in the world and how it's turned: its own frame's place.</summary>
    public Affine Root { get; private set; } = Affine.Identity;

    /// <summary>The skeleton as last posed, in the figure's own frame.</summary>
    public ClimberRig Rig => _rig;

    /// <summary>Stands the figure at a point of the world, facing <paramref name="heading"/> about the
    /// vertical (0 looks down −z), lying down by <paramref name="lying"/>, from 0 on its feet to 1
    /// flat on its back.</summary>
    public void Place(double x, double y, double z, double heading, double lying = 0) =>
        Root = Affine.Compose(new V3(x, y + 0.22 * lying, z), Quat.FromEuler(-lying * 1.45, heading, 0, EulerOrder.Yxz), V3.One);

    /// <summary>Stands the figure with its root at <paramref name="at"/>, turned <paramref name="turn"/>.</summary>
    public void PlaceTurned(V3 at, Quat turn) => Root = Affine.Compose(at, turn, V3.One);

    /// <summary>
    /// The body in a stance, <paramref name="seconds"/> after the last: looking at
    /// <paramref name="lookAt"/> in the world if it's given and in sight, each hand gripping as hard
    /// as <paramref name="grips"/> says, 0 to 1; or, with no point to look at, the head turned as
    /// <paramref name="look"/> says, if it does. Call after <see cref="Place"/>.
    /// </summary>
    public void Pose(Stance stance, double seconds = 0, V3? lookAt = null, Pair<double> grips = default, Gaze? look = null)
    {
        var time = Math.Min(Math.Max(seconds, 0), 0.1);
        _clock += time;
        var pace = stance.Pace;
        _breathing = (_breathing + time / (BreathStill + (BreathWalking - BreathStill) * pace)) % 1;
        var breath = Math.Sin(2 * Math.PI * _breathing);
        var still = Math.Max(1 - pace / 0.3, 0);
        var hips = still > 0
            ? stance.Hips with { X = stance.Hips.X + ShiftFar * still * Math.Sin(2 * Math.PI * _clock / ShiftSeconds) }
            : stance.Hips;
        // The pack follows the hips up and down on a spring: it lags and settles.
        if (!double.IsFinite(_packAt) || Math.Abs(hips.Y - _packAt) > 0.3)
        {
            _packAt = hips.Y;
            _packSpeed = 0;
        }
        else
        {
            _packSpeed += (PackStiff * (hips.Y - _packAt) - PackDamped * _packSpeed) * time;
            _packAt += _packSpeed * time;
        }
        var sag = Math.Min(Math.Max(hips.Y - _packAt, -PackMost), PackMost);
        var gaze = lookAt is { } point ? LookAt(point) : look;
        _gaze = gaze;
        _rig.Pose(stance with { Hips = hips }, new Bearing(breath, gaze, sag, grips));
    }

    /// <summary>Posed again in <paramref name="stance"/> at the same moment, looking where it last
    /// looked: a hook's change once it was posed (#455: the fists closed round a ladder's rungs).</summary>
    public void Again(Stance stance, Pair<double> grips) => Pose(stance, 0, null, grips, _gaze);

    /// <summary>Where the eyes are in the world, for a head turned <paramref name="yaw"/> from the body
    /// and tipped <paramref name="pitch"/>. Call after <see cref="Pose"/>.</summary>
    public V3 Eyes(double yaw, double pitch) => Root.Point(_rig.Eyes(yaw, pitch));

    /// <summary>For the local camera, nod over the chest even when looking to the side. Turning
    /// the entire neck-to-eye offset sideways on a deep nod puts the eyes in the raised sleeve.
    /// Only the face's forward reach swings sideways. The view direction is independent.</summary>
    public V3 FirstPersonEyes(double yaw, double pitch)
    {
        if (pitch >= 0)
        {
            return Eyes(yaw, pitch);
        }
        var reach = new V3(0, ClimberRig.EyesUp, -ClimberRig.EyesForward);
        var offset = reach.Rotated(Quat.FromEuler(pitch, yaw, 0, EulerOrder.Xyz));
        return Root.Point(_rig.Places[ClimberRig.Neck] + offset);
    }

    /// <summary>Where a hand grips, in the world: 0 the left, 1 the right.</summary>
    public V3 Hand(int side) => Root.Point(_rig.From(HandBone(side), 0, -0.085, 0));

    /// <summary>Where a rung a hand holds goes through it, in the figure's own frame.</summary>
    public V3 Fist(int side) => side == 0
        ? _rig.From(ClimberRig.HandL, FistPalm, -FistDown, 0)
        : _rig.From(ClimberRig.HandR, -FistPalm, -FistDown, 0);

    /// <summary>A point given in a bone's own frame, in the world.</summary>
    public V3 OnBone(int bone, double x, double y, double z) => Root.Point(_rig.From(bone, x, y, z));

    /// <summary>A hand's frame in the figure's own: its wrist, the fingers down its −y and the palm
    /// towards the body's middle along x as it hangs. 0 the left, 1 the right.</summary>
    public Affine HandFrame(int side) => Affine.Compose(_rig.Places[HandBone(side)], _rig.Turns[HandBone(side)], V3.One);

    /// <summary>A hand of the figure's own hidden, shrunk into its wrist, while another is drawn in
    /// its place (a glove on a tool or a device), or shown again.</summary>
    public void HideHand(int side, bool hidden) => _hidden[side] = hidden;

    /// <summary>Whether a hand of the figure's own is hidden for a glove on a tool or a device.</summary>
    public bool HandHidden(int side) => _hidden[side];

    /// <summary>A hand of the figure's own hidden for the player's own glove drawn in its place, or
    /// shown again; apart from <see cref="HideHand"/>'s.</summary>
    public void SwapHand(int side, bool swapped) => _swapped[side] = swapped;

    /// <summary>How big a bone is drawn: a hand hidden for another, all but nothing.</summary>
    public double Size(int bone) =>
        (bone == ClimberRig.HandL && (_hidden[0] || _swapped[0])) || (bone == ClimberRig.HandR && (_hidden[1] || _swapped[1]))
            ? Hidden
            : 1;

    /// <summary>How a bone bends a point of the figure's rest pose to where it is now, in the
    /// figure's own frame: the bone's place and turn now after undoing its rest's.</summary>
    public Affine Skin(int bone) => Skin(bone, whole: false);

    private Affine Skin(int bone, bool whole)
    {
        var turn = _rig.Turns[bone] * _restTurns[bone].Inverse();
        var size = whole ? 1 : Size(bone);
        var bent = Affine.Compose(V3.Zero, turn, new V3(size, size, size));
        return bent with { Origin = _rig.Places[bone] - bent.Point(_restPlaces[bone]) };
    }

    /// <summary>Every bone's <see cref="Skin"/>, three rows of four numbers each (the bend, then the
    /// shift), bone after bone: what the figure's shaders bend its meshes with. <paramref name="whole"/>:
    /// no hand shrunk for another drawn in its place, for a coarse figure that only casts the
    /// shadow, the gloves casting none of their own.</summary>
    public void Skin(Span<float> into, bool whole = false)
    {
        for (var bone = 0; bone < ClimberRig.Count; bone++)
        {
            var skin = Skin(bone, whole);
            var at = bone * 12;
            for (var row = 0; row < 3; row++)
            {
                into[at + row * 4] = (float)skin.Ax[row];
                into[at + row * 4 + 1] = (float)skin.Ay[row];
                into[at + row * 4 + 2] = (float)skin.Az[row];
                into[at + row * 4 + 3] = (float)skin.Origin[row];
            }
        }
    }

    private static int HandBone(int side) => side == 0 ? ClimberRig.HandL : ClimberRig.HandR;

    /// <summary>Where the head turns to look at a point of the world, about the vertical and up, or
    /// nowhere if it's behind.</summary>
    private Gaze? LookAt(V3 at)
    {
        var local = Root.Inverse().Point(at);
        var head = _rig.Places[ClimberRig.Head];
        var dx = local.X - head.X;
        var dy = local.Y - head.Y - 0.1;
        var dz = local.Z - head.Z;
        var yaw = Math.Atan2(-dx, -dz);
        return Math.Abs(yaw) > Glance ? null : new Gaze(yaw, Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz)));
    }
}

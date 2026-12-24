using System;
using System.Collections.Generic;
using System.Linq;

namespace Everest.Core.Climbers;

/// <summary>
/// A body along the route's line (#403): where it stands and how, frame by frame. On the ground it
/// walks on its prints (<see cref="Walking"/>); on a ladder it steps from rung to rung as today's
/// game has it (<see cref="ClimberGait"/>): across one laid over a crevasse, or up one stood against
/// a wall, facing it and stood back off it; up a face of ice with no ladder, on its front points,
/// its hands up on the face. Going from one to the other, the body goes over a moment
/// from how it was to how it is, not in a frame; put somewhere new, it's there at once.
/// </summary>
public sealed class OnRoute
{
    /// <summary>How far a body stands back off a ladder up a wall, metres (today's
    /// <c>OFF_THE_LADDER</c>).</summary>
    public const double OffTheLadder = 0.26;

    /// <summary>How far a body stands back off a face of ice, metres (today's <c>OFF_THE_WALL</c>).</summary>
    public const double OffTheWall = 0.34;

    /// <summary>How long a steep stretch with no ladder is, at the least, to be a face of ice
    /// climbed on the front points, metres: shorter, it's a step up.</summary>
    private const double Face = 1;

    /// <summary>How steep a ladder is, at the least, to be climbed facing it (the sine of its
    /// climb, from its foot to its top): steeper than it's long, as today's game has it.</summary>
    public static readonly double Wall = Math.Sqrt(0.5);

    /// <summary>How long a body takes to go from walking to a ladder's steps, or back, seconds.</summary>
    internal const double Changing = 0.35;

    /// <summary>How far a body can go in a frame before it's taken to have been put there, metres.</summary>
    private const double Jump = 1.5;

    private const string BigCrevasse = "big-crevasse";

    private readonly Route _route;
    private readonly Walking _walking;
    private readonly ClimberGait _gait = new();
    /// <summary>Each ladder's climb, the sine of its slope from its first point to its last.</summary>
    private readonly Dictionary<string, double> _ladders = [];
    /// <summary>The big crossing's two banks, in metres walked along the line.</summary>
    private readonly (double From, double To)? _bigCrevasse;
    /// <summary>The faces of ice along the line, from where to where, and up (1) or down (−1).</summary>
    private readonly List<(double From, double To, double Way)> _faces = [];
    private double _last = double.NaN;
    private (V3 Place, Quat Turn, Stance Stance)? _from;
    private (V3 Place, Quat Turn, Stance Stance) _drawn;
    private double _since;

    public OnRoute(Route route, Walking walking)
    {
        _route = route;
        _walking = walking;
        foreach (var name in route.Points.Select(point => point.Ladder).OfType<string>().Distinct())
        {
            var (first, last) = (route.Points.First(point => point.Ladder == name), route.Points.Last(point => point.Ladder == name));
            var (run, rise) = (Math.Sqrt(Square(last.X - first.X) + Square(last.Z - first.Z)), last.Y - first.Y);
            _ladders[name] = run * run + rise * rise < 1e-12 ? 0 : rise / Math.Sqrt(run * run + rise * rise);
            if (name == BigCrevasse && Math.Abs(_ladders[name]) <= Wall)
            {
                _bigCrevasse = (route.DistanceAt(first.Along), route.DistanceAt(last.Along));
            }
        }
        const double step = 0.05;
        var from = double.NaN;
        for (var distance = 0.0; distance <= route.Length + step; distance += step)
        {
            var steep = distance <= route.Length && route.At(distance).Ladder is null && Math.Abs(route.Steepness(distance)) > Wall;
            if (steep && double.IsNaN(from))
            {
                from = distance;
            }
            else if (!steep && !double.IsNaN(from))
            {
                if (distance - from >= Face)
                {
                    _faces.Add((from, distance, Math.Sign(route.At(distance).Y - route.At(from).Y)));
                }
                from = double.NaN;
            }
        }
    }

    private static double Square(double value) => value * value;

    /// <summary>How the body moves now.</summary>
    public GaitMode Mode { get; private set; } = GaitMode.Ground;

    /// <summary>The body's walk on the ground along the line.</summary>
    public Walking Walking => _walking;

    /// <summary>The way the body faces, a yaw (0 up the valley, −z).</summary>
    public double Heading { get; private set; }

    /// <summary>How a body moves <paramref name="distance"/> metres along: walking, or on a ladder
    /// across or up.</summary>
    public GaitMode ModeAt(double distance)
    {
        if (_route.At(distance).Ladder is not { } ladder)
        {
            return _faces.Any(face => distance >= face.From && distance < face.To) ? GaitMode.Ice : GaitMode.Ground;
        }
        return Math.Abs(_ladders.GetValueOrDefault(ladder)) > Wall ? GaitMode.Upright : GaitMode.Across;
    }

    /// <summary>
    /// The body <paramref name="seconds"/> after the last frame, <paramref name="distance"/> metres
    /// along, walking at <paramref name="pace"/> (0 standing to 1 in full stride), turned
    /// <paramref name="turn"/> from the line's way (on the ground only), and standing with its boots
    /// side by side as much as <paramref name="settled"/> says (0 on its prints, 1 settled): where it
    /// stands, and how, in that frame.
    /// </summary>
    public (Affine Root, Stance Stance) Next(double distance, double pace, double turn, double settled, double seconds)
    {
        var mode = ModeAt(distance);
        var jumped = double.IsNaN(_last) || Math.Abs(distance - _last) > Jump;
        var metres = jumped ? 0 : distance - _last;
        _last = distance;
        (V3 Place, Quat Turn, Stance Stance) now;
        if (mode == GaitMode.Ground)
        {
            var root = _walking.Root(distance, turn);
            var stance = _walking.At(distance, pace, turn, settled);
            if (_bigCrevasse is { } banks)
            {
                // Ease into the crossing over eight metres of snow on either bank, going either way.
                var away = Math.Max(banks.From - distance, distance - banks.To);
                var near = Math.Clamp(1 - away / 8, 0, 1);
                if (near > 0)
                {
                    stance = Brace(stance, distance, near * near * (3 - 2 * near), across: false);
                }
            }
            now = (root.Origin, Quat.FromRotation(root), stance);
            Heading = _walking.Heading(distance) + turn;
        }
        else
        {
            // Up a wall or down it, a body faces the wall, and stands back off it; its steps go up the
            // rungs or down them.
            var at = _route.At(distance);
            var down = mode switch
            {
                GaitMode.Upright => _ladders.GetValueOrDefault(at.Ladder!) < 0,
                GaitMode.Ice => _faces.First(face => distance >= face.From && distance < face.To).Way < 0,
                _ => false,
            };
            var facing = at.Heading + (down ? Math.PI : 0);
            var back = mode switch
            {
                GaitMode.Upright => OffTheLadder,
                GaitMode.Ice => OffTheWall,
                _ => 0,
            };
            var place = new V3(at.X + Math.Sin(facing) * back, at.Y, at.Z + Math.Cos(facing) * back);
            var stance = _gait.Next(new GaitFrame(down ? -metres : metres, Math.Max(seconds, 1e-4), mode, _ => 0, Standing: 1));
            if (mode == GaitMode.Across && at.Ladder == BigCrevasse)
            {
                stance = Brace(stance, distance, 1, across: true);
            }
            now = (place, Quat.FromEuler(0, facing, 0, EulerOrder.Yxz), stance);
            Heading = facing;
        }
        if (jumped)
        {
            _from = null;
        }
        else if (mode != Mode)
        {
            _from = _drawn;
            _since = 0;
        }
        Mode = mode;
        if (_from is { } from)
        {
            _since += Math.Max(seconds, 0);
            var share = Math.Min(_since / Changing, 1);
            var eased = share * share * (3 - 2 * share);
            now = (from.Place.Lerp(now.Place, eased), from.Turn.Slerp(now.Turn, eased), Between(from.Stance, now.Stance, eased));
            if (share >= 1)
            {
                _from = null;
            }
        }
        _drawn = now;
        return (Affine.Compose(now.Place, now.Turn, V3.One), now.Stance);
    }

    /// <summary>Settle under the pack and carry the weight over the supporting boot. On the snow
    /// follow the walk's sway; on level rungs the lifted boot tells us which one bears the load.
    /// Only the free arms on the banks open out. The boots and ladder holds stay where they were.</summary>
    private Stance Brace(Stance stance, double distance, double near, bool across)
    {
        var brace = near * (0.65 + 0.35 * stance.Pace);
        var drop = 0.035 * brace;
        // Jumar reach depends on the posed harness. Keep the player's normal hip height
        // for two steps either side of the far lip and ease the extra crouch over the next two.
        if (_walking.Gait == Footfalls.Gait.Player && _bigCrevasse is { } banks)
        {
            var clear = Math.Clamp(Math.Abs(distance - banks.To) / (2 * _walking.Gait.Step) - 1, 0, 1);
            drop *= clear * clear * (3 - 2 * clear);
        }
        var shift = across
            ? 0.3 * (stance.Ankles.Left.Y - stance.Ankles.Right.Y)
            : 0.5 * (stance.Hips.X - _walking.Gait.Aside);
        Hold Arm(Hold hand, double side) =>
            hand with { At = hand.At.Lerp(new V3(side * 0.36, stance.Hips.Y, -0.14), 0.6 * brace) };
        return stance with
        {
            Hips = stance.Hips + new V3(shift * near, -drop, 0),
            Lean = stance.Lean + 0.085 * brace,
            Twist = stance.Twist * (1 - 0.5 * brace),
            Wrists = across ? stance.Wrists : new Pair<Hold>(Arm(stance.Wrists.Left, -1), Arm(stance.Wrists.Right, 1)),
        };
    }

    /// <summary>A stance <paramref name="share"/> of the way from one to another.</summary>
    public static Stance Between(Stance from, Stance to, double share)
    {
        double Mix(double a, double b) => a + (b - a) * share;
        Pair<V3> Points(Pair<V3> a, Pair<V3> b) => new(a.Left.Lerp(b.Left, share), a.Right.Lerp(b.Right, share));
        Hold Held(Hold a, Hold b) => new(a.At.Lerp(b.At, share), share < 0.5 ? a.Elbow : b.Elbow, share < 0.5 ? a.Share : b.Share);
        var splay = from.Splay is { } a && to.Splay is { } b
            ? new Pair<double>(Mix(a.Left, b.Left), Mix(a.Right, b.Right))
            : share < 0.5 ? from.Splay : to.Splay;
        return new Stance(
            from.Hips.Lerp(to.Hips, share),
            Mix(from.Lean, to.Lean),
            Mix(from.Twist, to.Twist),
            Points(from.Ankles, to.Ankles),
            new Pair<double>(Mix(from.Toes.Left, to.Toes.Left), Mix(from.Toes.Right, to.Toes.Right)),
            new Pair<Hold>(Held(from.Wrists.Left, to.Wrists.Left), Held(from.Wrists.Right, to.Wrists.Right)),
            share < 0.5 ? from.Phase : to.Phase,
            Mix(from.Pace, to.Pace),
            share < 0.5 ? from.Knees : to.Knees,
            splay);
    }
}

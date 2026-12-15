using System;
using System.Collections.Generic;

namespace Everest.Core.Climbers;

/// <summary>
/// A climber's walk wherever they go on the glacier (free movement, #338). On the route's line it's
/// the route's own (<see cref="OnRoute"/>: its prints, its ladders and its faces). Stepped off the
/// trail's middle, it's a track of their own: the route's line as far as they left it, then every
/// spot they walked through on the glacier's ground as it's drawn, and a little way on the way they're
/// going, walked by a <see cref="Walking"/> of its own on prints of its own; so their boots step where
/// they go, across the glacier as along it, up and down its ground. The track's first stretch is the
/// route's line itself, measured as the route measures it, so the prints it puts the boots on there
/// are the route's own and the body steps off the line without a shuffle. Back on the trail's middle
/// they keep to their track until they stand still, or come to a ladder, a face or the rope, where
/// the route's walk takes them again, the body going over a moment from the one to the other.
/// Pure: the climbers' node asks it each frame.
/// </summary>
public sealed class Footpath
{
    /// <summary>How far from the trail's middle a climber is off it, metres.</summary>
    public const double Aside = 0.02;

    /// <summary>How far apart the spots kept of a track are, metres.</summary>
    private const double Spacing = 0.1;

    /// <summary>How much of the route's line behind them a track begins with, metres, and how many of its
    /// spots it keeps before it lets the oldest go.</summary>
    private const double Behind = 30;
    private const int Kept = 600;
    private const int KeptAfter = 400;

    /// <summary>How far on the way they're going the track is laid ahead of them, metres, in steps this
    /// long: as far as the boot that swings and the way the body heads look ahead.</summary>
    private const double Lead = 1.6;
    private const double LeadStep = 0.2;

    /// <summary>How far along the route either way a ladder or a face takes them back onto its walk.</summary>
    private const double Near = 1;

    /// <summary>How long they stand still on the trail's middle before they're back on the route's walk.</summary>
    private const double Still = 0.3;

    /// <summary>How long the body takes to go from one walk to the other, seconds (as <see cref="OnRoute"/>'s).</summary>
    private const double Changing = 0.35;

    /// <summary>How far in a frame a climber goes before they're taken to have been put there, metres.</summary>
    private const double Jump = 1.5;

    /// <summary>How quickly the way they're going is followed, a second.</summary>
    private const double Follows = 8;

    private readonly Route _route;
    private readonly OnRoute _onRoute;
    private readonly Footfalls.Gait _gait;
    private readonly double _sink;
    private readonly Func<double, double, V3> _stands;
    private readonly double[] _routeDistance;

    /// <summary>The spots kept of their track, and how far along it each is: the route's own measure
    /// on the stretch that's the route's line.</summary>
    private readonly List<Route.Point> _kept = [];
    private readonly List<double> _keptAt = [];
    private V3? _last;
    private double _lastAlong;
    private double _lastSide;
    private double _goingAlong;
    private double _goingSide;
    private double _still;
    private double _distance;
    private bool _onLine;
    private bool _switched;
    private Walking? _walking;
    private (V3 Place, Quat Turn, Stance Stance)? _from;
    private (V3 Place, Quat Turn, Stance Stance) _drawn;
    private double _since;

    /// <param name="route">The route's line.</param>
    /// <param name="onRoute">The body's walk along it.</param>
    /// <param name="gait">Whose prints, off it.</param>
    /// <param name="sink">How far the soles sink into the snow, metres.</param>
    /// <param name="stands">Where a climber so far along the ground and so far to the right of the
    /// trail's middle stands in the world, on its ground as it's drawn (the climb's <c>Stands</c>).</param>
    public Footpath(Route route, OnRoute onRoute, Footfalls.Gait gait, double sink, Func<double, double, V3> stands)
    {
        _route = route;
        _onRoute = onRoute;
        _gait = gait;
        _sink = sink;
        _stands = stands;
        var points = route.Points;
        _routeDistance = new double[points.Count];
        for (var at = 1; at < points.Count; at++)
        {
            var (a, b) = (points[at - 1], points[at]);
            _routeDistance[at] = _routeDistance[at - 1] + Math.Sqrt(Square(b.X - a.X) + Square(b.Y - a.Y) + Square(b.Z - a.Z));
        }
    }

    /// <summary>Whether they walk a track of their own, off the route's line.</summary>
    public bool Off => Track is not null;

    /// <summary>Their track off the route's line, as laid this frame, the way on ahead of them too; none on it.</summary>
    public Route? Track { get; private set; }

    /// <summary>How far along their track they are, metres; nought on the route's line.</summary>
    public double OnTrack { get; private set; }

    /// <summary>How far they've walked, metres, wherever they went: what their pace is reckoned from.</summary>
    public double Walked { get; private set; }

    /// <summary>Whether they were put somewhere this frame, not walked there.</summary>
    public bool Jumped { get; private set; }

    /// <summary>The way the line they walk heads where they are, a yaw (0 up the valley, −z): the
    /// route's, or their track's, which goes the way they go.</summary>
    public double LineHeading => _walking is { } walking ? walking.Heading(OnTrack) : _onRoute.Walking.Heading(_distance);

    /// <summary>How the body moves now.</summary>
    public GaitMode Mode { get; private set; } = GaitMode.Ground;

    /// <summary>The way the body faces, a yaw.</summary>
    public double Heading { get; private set; }

    /// <summary>
    /// Where the climber is this frame: <paramref name="distance"/> metres along the route's line,
    /// <paramref name="along"/> metres along the ground and <paramref name="side"/> metres to the right
    /// of the trail's middle, held on the route's line (<paramref name="onLine"/>: on a ladder, a face,
    /// the rope or in the air) or not.
    /// </summary>
    public void Follow(double distance, double along, double side, bool onLine, double seconds)
    {
        var spot = Math.Abs(side) > Aside ? _stands(along, side) : Line(distance);
        var jumped = _last is not { } last || spot.DistanceTo(last) > Jump;
        var moved = jumped ? 0 : spot.DistanceTo(_last!.Value);
        Walked += moved;
        Jumped = jumped;
        if (jumped || seconds <= 0)
        {
            _goingAlong = 0;
            _goingSide = 0;
        }
        else
        {
            var follow = Math.Min(seconds * Follows, 1);
            _goingAlong += ((along - _lastAlong) / seconds - _goingAlong) * follow;
            _goingSide += ((side - _lastSide) / seconds - _goingSide) * follow;
        }
        _still = moved > 1e-4 ? 0 : _still + Math.Max(seconds, 0);
        (_last, _lastAlong, _lastSide, _distance, _onLine) = (spot, along, side, distance, onLine);
        var off = Off;
        if (off && (jumped || onLine || (Math.Abs(side) <= Aside && (_still >= Still || NearALine(distance)))))
        {
            Leave();
        }
        if (!Off && !onLine && Math.Abs(side) > Aside)
        {
            Enter(distance);
        }
        if (_kept.Count > 0)
        {
            Lay(spot, along, side);
        }
        _switched = !jumped && off != Off;
    }

    /// <summary>
    /// The body this frame, where <see cref="Follow"/> put it: walking at <paramref name="pace"/> (0
    /// standing to 1 in full stride), turned <paramref name="turn"/> from the way its line heads (on the
    /// ground only), and standing with its boots side by side as much as <paramref name="settled"/> says.
    /// </summary>
    public (Affine Root, Stance Stance) Pose(double pace, double turn, double settled, double seconds)
    {
        (V3 Place, Quat Turn, Stance Stance) now;
        if (_walking is { } walking)
        {
            var root = walking.Root(OnTrack, turn);
            now = (root.Origin, Quat.FromRotation(root), walking.At(OnTrack, pace, turn, settled));
            Heading = walking.Heading(OnTrack) + turn;
            Mode = GaitMode.Ground;
        }
        else
        {
            var (root, stance) = _onRoute.Next(_distance, pace, turn, settled, seconds);
            now = (root.Origin, Quat.FromRotation(root), stance);
            Heading = _onRoute.Heading;
            Mode = _onRoute.Mode;
        }
        if (Jumped)
        {
            _from = null;
        }
        else if (_switched)
        {
            _from = _drawn;
            _since = 0;
        }
        if (_from is { } from)
        {
            _since += Math.Max(seconds, 0);
            var share = Math.Min(_since / Changing, 1);
            var eased = share * share * (3 - 2 * share);
            now = (from.Place.Lerp(now.Place, eased), from.Turn.Slerp(now.Turn, eased), OnRoute.Between(from.Stance, now.Stance, eased));
            if (share >= 1)
            {
                _from = null;
            }
        }
        _drawn = now;
        return (Affine.Compose(now.Place, now.Turn, V3.One), now.Stance);
    }

    /// <summary>The steps they've taken on their track from <paramref name="from"/> to
    /// <paramref name="to"/> metres along it, for the snow to keep.</summary>
    public IEnumerable<Footfalls.Footfall> Steps(double from, double to) =>
        Track is { } track ? Footfalls.Walk(track, from, to, _gait) : [];

    /// <summary>Onto a track of their own, from <paramref name="distance"/> metres along the route's line:
    /// the line's own points as far as there, measured as the route measures them, so the prints on it
    /// are the route's own.</summary>
    private void Enter(double distance)
    {
        _kept.Clear();
        _keptAt.Clear();
        var points = _route.Points;
        var first = Array.FindIndex(_routeDistance, at => at >= distance - Behind);
        for (var at = Math.Max(first, 0); at < points.Count && _routeDistance[at] < distance; at++)
        {
            Keep(points[at], _routeDistance[at]);
        }
        Keep(_route.At(distance), Math.Max(distance, 0));
        Begin();
    }

    /// <summary>Back on the route's walk.</summary>
    private void Leave()
    {
        _kept.Clear();
        _keptAt.Clear();
        Track = null;
        _walking = null;
        OnTrack = 0;
    }

    /// <summary>The track to the spot they stand at, kept every so often, and laid on ahead of them the
    /// way they're going.</summary>
    private void Lay(V3 spot, double along, double side)
    {
        var last = _kept[^1];
        var gone = Distance(last, spot);
        if (gone >= Spacing)
        {
            Keep(Point(along, spot, Yaw(last, spot)), _keptAt[^1] + gone);
            gone = 0;
            if (_kept.Count > Kept)
            {
                _kept.RemoveRange(0, _kept.Count - KeptAfter);
                _keptAt.RemoveRange(0, _keptAt.Count - KeptAfter);
                Begin();
            }
        }
        var points = new List<Route.Point>(_kept.Count + 12);
        points.AddRange(_kept);
        var tail = _kept[^1];
        if (gone > 1e-6)
        {
            tail = Point(along, spot, Yaw(tail, spot));
            points.Add(tail);
        }
        // On ahead the way they're going, as far as a step looks, on the ground as it's drawn.
        var speed = Math.Sqrt(_goingAlong * _goingAlong + _goingSide * _goingSide);
        if (speed > 0.05)
        {
            var (perAlong, perSide) = (_goingAlong / speed, _goingSide / speed);
            for (var ahead = LeadStep; ahead <= Lead + 1e-9; ahead += LeadStep)
            {
                var next = _stands(along + perAlong * ahead, side + perSide * ahead);
                if (Distance(tail, next) > 1e-6)
                {
                    tail = Point(along + perAlong * ahead, next, Yaw(tail, next));
                    points.Add(tail);
                }
            }
        }
        if (points.Count < 2)
        {
            // Stood on the route's very start, going nowhere: a point a hair behind it, so the track has a way.
            var only = points[0];
            points.Insert(0, only with { X = only.X + Math.Sin(only.Heading) * 0.01, Z = only.Z + Math.Cos(only.Heading) * 0.01 });
        }
        Track = new Route(points);
        _walking = new Walking(Track, _gait, _sink);
        OnTrack = _keptAt[^1] + gone;
    }

    private void Keep(Route.Point point, double at)
    {
        _kept.Add(point);
        _keptAt.Add(at);
    }

    /// <summary>A point straight back from the first one kept, as far back as that one is along the
    /// track: so the track measures every point kept as far along as it was, its prints where they were.</summary>
    private void Begin()
    {
        var first = _kept[0];
        var back = _keptAt[0];
        if (back <= 1e-9)
        {
            // The route's very start: the track measures from there as it does.
            return;
        }
        var start = first with { X = first.X + Math.Sin(first.Heading) * back, Z = first.Z + Math.Cos(first.Heading) * back, Ladder = null };
        _kept.Insert(0, start);
        _keptAt.Insert(0, _keptAt[0] - back);
    }

    /// <summary>Whether a ladder or a face is near along the route's line, where its walk is theirs.</summary>
    private bool NearALine(double distance) =>
        _onRoute.ModeAt(distance - Near) != GaitMode.Ground
        || _onRoute.ModeAt(distance) != GaitMode.Ground
        || _onRoute.ModeAt(distance + Near) != GaitMode.Ground;

    private V3 Line(double distance)
    {
        var at = _route.At(distance);
        return new V3(at.X, at.Y, at.Z);
    }

    private static Route.Point Point(double along, V3 at, double heading) => new(along, at.X, at.Y, at.Z, heading, null);

    /// <summary>The way from one point to another, a yaw (0 up the valley, −z, growing to the left).</summary>
    private static double Yaw(Route.Point from, V3 to)
    {
        var (x, z) = (to.X - from.X, to.Z - from.Z);
        return x * x + z * z < 1e-12 ? from.Heading : Math.Atan2(-x, -z);
    }

    private static double Distance(Route.Point from, V3 to) => Math.Sqrt(Square(to.X - from.X) + Square(to.Y - from.Y) + Square(to.Z - from.Z));

    private static double Square(double value) => value * value;
}

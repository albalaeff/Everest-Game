using System.Text.Json.Serialization;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Agents;

/// <summary>Which way along the route a climber goes: up it, toward the camp at its top, or down it.</summary>
public enum RouteWay { Up, Down }

/// <summary>A climber's footwork as plain data, for an agent's save: where its moves are up to.</summary>
/// <param name="Way">The way it was last asked to go, or none: it stands.</param>
/// <param name="Face">The foot of the last face of ice with no ladder it went up or down.</param>
public sealed record FootworkSave(
    bool Started,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] RouteWay? Way,
    RouteWay IceWay,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? FeetBefore,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? PickedAt,
    int IceReclip,
    int AtLip,
    Gait Pace,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Direction? BeforeSlip,
    Direction Walking,
    int Reclipping,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? FreedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] double? Face);

/// <summary>
/// A climber's footwork on a section, as a careful climber's (#212): what they do each step to go
/// up the route or down it, or to stand. Walking up and right, or down and left, the jumar's slide
/// held, clipped to the fixed ropes with both cowstails wherever one is within reach, the
/// cowstails moved across one at a time where a rope ends at the next one's anchor, each on before
/// the other comes off, however long the clip takes (#197), and both off where a rope ends and
/// nothing follows. At a ladder down a wall ahead it walks down and right
/// onto it, and on the way down, up and left at its foot; off its other end, it walks flat. At a
/// face of ice with no ladder ahead, it climbs it on its tools, a pick at a time, each swung in
/// solid ice short of full stretch, the last over the lip; at the lip of one, it steps down onto
/// its front points and climbs down it, a pick lower each time, or lowers itself down the rope
/// that runs down it. On blue ice and on a ladder across a crevasse it takes the rest step, where
/// a slip is likeliest (#208), unless it's told not to; hanging on its rope after a slip, it climbs
/// back up, and goes on its way. Asked to stand, it stops on its feet and stays clipped; a new way
/// takes over once it's on its feet on the ground, off any ladder, ice or rope down a step.
/// The Sherpa's agent moves on it, and the tests' walkers too.
/// </summary>
/// <param name="careful">Whether it takes the rest step on the ice and the crossings, or keeps its
/// steady pace.</param>
public sealed class Footwork(SlopePhysics physics, string climber, bool careful = true, FootworkSave? save = null)
{
    /// <summary>How high over its feet it swings a pick, going up, most wanted first: as high as it bites
    /// well, short of full stretch, and lower, a little at a time, where the ice there is brittle.
    /// Going down, as low as it goes, a little over the shoulder.</summary>
    private static readonly double[] PicksUp = [.. Enumerable.Range(0, 11).Select(lower => 1.95 - lower * 0.05)];
    private const double PickDown = 1.45;

    /// <summary>How far past a face's lip it plants its last pick, along the ground, and how far below the
    /// lip it points its front points to step down.</summary>
    private const double OverLip = 0.3;
    private const double StepDown = 1;

    /// <summary>A re-clip, an action a step: the second cowstail off the old rope and onto the new, then the
    /// first.</summary>
    private static readonly (bool Clip, Cowstail Cowstail)[] Reclip =
    [
        (false, Cowstail.Second),
        (true, Cowstail.Second),
        (false, Cowstail.First),
        (true, Cowstail.First),
    ];

    /// <summary>How near two heights or lengths are to be the same, and how near a face's end the climber
    /// stands to be at it: the physics' lip.</summary>
    private const double Exact = 1e-9;
    private const double AtFace = 0.6;

    /// <summary>How far past where it unclipped the climber goes before it clips again: the old rope's
    /// anchor is still within reach there.</summary>
    private const double FreeMetres = 1;

    /// <summary>How near a ladder's end it stands, each way, to change its cowstails over there to the rope
    /// within reach before it steps on, in metres: a cowstail's reach of the rope's anchor (#228).</summary>
    private const double AtALadder = 0.8;

    /// <summary>Where a climber stands still: nothing held but the jumar.</summary>
    public static readonly FootworkSave Standing = new(
        Started: false,
        Way: null,
        IceWay: RouteWay.Up,
        FeetBefore: null,
        PickedAt: null,
        IceReclip: 0,
        AtLip: 0,
        Pace: Gait.Steady,
        BeforeSlip: null,
        Walking: Direction.Stop,
        Reclipping: 0,
        FreedAt: null,
        Face: null);

    private bool _started = (save ?? Standing).Started;
    private RouteWay? _way = (save ?? Standing).Way;

    /// <summary>On the ice: which way it climbs the face it's on, and how high its feet were a step ago, to
    /// see when they've stopped under the pick.</summary>
    private RouteWay _iceWay = (save ?? Standing).IceWay;
    private double? _feetBefore = (save ?? Standing).FeetBefore;

    /// <summary>How high its feet were when it last swung a pick in, and which action of a re-clip on the ice
    /// comes next: none, or 1 to 4.</summary>
    private double? _pickedAt = (save ?? Standing).PickedAt;
    private int _iceReclip = (save ?? Standing).IceReclip;

    /// <summary>How many steps it has stood at the lip of a face it goes down: the first, its key down;
    /// then a re-clip onto the rope down it; then its front points, if no rope takes it down.</summary>
    private int _atLip = (save ?? Standing).AtLip;

    /// <summary>The pace it goes at; the key it held before it slipped, until it's back on its feet.</summary>
    private Gait _pace = (save ?? Standing).Pace;
    private Direction? _beforeSlip = (save ?? Standing).BeforeSlip;

    /// <summary>The key the climber holds.</summary>
    private Direction _walking = (save ?? Standing).Walking;

    /// <summary>Which action of the re-clip comes next while the ropes hold the climber: none, or 1 to 4.</summary>
    private int _reclipping = (save ?? Standing).Reclipping;

    /// <summary>Where the climber took both cowstails off, until it's a metre on.</summary>
    private double? _freedAt = (save ?? Standing).FreedAt;
    private double? _lastFace = (save ?? Standing).Face;

    public string Climber { get; } = climber;

    /// <summary>The foot of the last face of ice with no ladder it went up or down, or none yet.</summary>
    public double? Face => _lastFace;

    /// <summary>The way it goes now, or none while it stands.</summary>
    public RouteWay? Going => _way;

    public FootworkSave Save() => new(
        _started,
        _way,
        _iceWay,
        _feetBefore,
        _pickedAt,
        _iceReclip,
        _atLip,
        _pace,
        _beforeSlip,
        _walking,
        _reclipping,
        _freedAt,
        _lastFace);

    /// <summary>What the climber does this step to go <paramref name="way"/> along the route, or to stand
    /// where it is. On a ladder, on the ice, lowering down a step or in a fall, it goes on as it was
    /// going: a new way takes over once it's on its feet on the ground.</summary>
    public IReadOnlyList<GameAction> Actions(RouteWay? way)
    {
        var view = physics.Climber(Climber);
        var along = physics.Along(Climber);
        Turn(way, view);
        if (!_started)
        {
            _started = true;
            var jumar = new Jumar(Climber, true);
            if (_way is not { } setOff)
            {
                return [jumar];
            }
            _walking = WayOf(setOff);
            return [jumar, new Walk(Climber, _walking)];
        }
        if (view.Dead || view.Clipping is not null)
        {
            // Its hands at a clip (#197), it waits for the carabiner to go on before the next action:
            // never both cowstails off.
            return [];
        }
        if (view.Falling)
        {
            if (view.Hanging && view.First is not null && view.Second is not null && view.First != view.Second)
            {
                // Hanging from two ropes, caught at a changeover, the one anchored the other way holds it
                // back: the second comes off, and it climbs the jumar's (#197).
                return [new Unclip(Climber, Cowstail.Second)];
            }
            // Hanging on the rope, it climbs back up; sliding, it waits.
            const Direction up = Direction.Up;
            if (view.Hanging && _walking != up)
            {
                _beforeSlip ??= _walking;
                _walking = up;
                return [new Walk(Climber, up)];
            }
            return [];
        }
        if (_beforeSlip is { } before)
        {
            // Back on its feet, on the ground or a ladder's rung: on the way it was going.
            _walking = before;
            _beforeSlip = null;
            return [new Walk(Climber, _walking)];
        }
        if (_way is not { } going)
        {
            return Stand(view, along);
        }
        if (OnTools(view, along, going) is { } onTools)
        {
            return onTools;
        }
        var pace = CarefulPace(view, along);
        if (pace != _pace)
        {
            _pace = pace;
            return [new Pace(Climber, pace)];
        }
        if (_reclipping == 0 && AtANewRope(view))
        {
            return ChangeOver(view, along);
        }
        var direction = DirectionFor(view, going);
        if (direction != _walking && _reclipping == 0)
        {
            _walking = direction;
            return [new Walk(Climber, direction)];
        }
        var held = !view.Moving && view.Walking != Direction.Stop;
        if (held || _reclipping > 0)
        {
            return ReclipAt(held, along);
        }
        return ClipLoose(view, along);
    }

    /// <summary>Holds a key of the agent's own choosing, off the route: down a rescue line, back up it, or
    /// let go beside a casualty (#241). Its walk, if that isn't the key held already; the route's
    /// footwork takes over from it at the next <see cref="Actions"/>.</summary>
    public IReadOnlyList<GameAction> Hold(Direction direction)
    {
        _started = true;
        _reclipping = 0;
        _freedAt = null;
        if (direction == _walking)
        {
            return [];
        }
        _walking = direction;
        return [new Walk(Climber, direction)];
    }

    /// <summary>Where a careful climber swings the next pick into <paramref name="face"/>, going up it,
    /// their feet <paramref name="feet"/> high: as high as it bites well, short of the brittle ice, or
    /// over the lip once that's within reach. The coach's arrow points there too (#233).</summary>
    public static Point PickUp(SlopePhysics physics, FaceEnds face, double feet)
    {
        var lip = physics.Terrain.Point(face.Top);
        var highest = PicksUp[0];
        if (feet + highest >= lip.Y - Exact)
        {
            var beyond = face.Top + (face.Top > face.Foot ? 1 : -1) * OverLip;
            return physics.Terrain.Point(beyond);
        }
        foreach (var rise in PicksUp)
        {
            var point = OnFace(physics, face, feet + rise);
            if (!BrittleAt(physics, point))
            {
                return point;
            }
        }
        return OnFace(physics, face, feet + highest);
    }

    /// <summary>The key that walks <paramref name="way"/> along the route.</summary>
    private static Direction WayOf(RouteWay way) => way == RouteWay.Up ? Direction.UpRight : Direction.DownLeft;

    /// <summary>The way's key for a ladder down a wall, which the way's own key doesn't climb: down it on the
    /// way up, up it on the way down.</summary>
    private static Direction DownAWall(RouteWay way) => way == RouteWay.Up ? Direction.DownRight : Direction.UpLeft;

    /// <summary>The way's key off the end of a ladder down a wall it has climbed: flat, as the way's own
    /// key, slanting, climbs an upright ladder from either end.</summary>
    private static Direction OffAWall(RouteWay way) => way == RouteWay.Up ? Direction.Right : Direction.Left;

    /// <summary>Takes up a new way, or standing, once the climber is on their feet on the ground: what was
    /// half done of the old one is dropped.</summary>
    private void Turn(RouteWay? way, ClimberView view)
    {
        if (way == _way)
        {
            return;
        }
        var busy = view.Falling || view.Ladder is not null || view.OnIce || view.Lowering || _beforeSlip is not null;
        if (busy)
        {
            return;
        }
        _way = way;
        _reclipping = 0;
        _iceReclip = 0;
        _atLip = 0;
        _pickedAt = null;
        _feetBefore = null;
        _freedAt = null;
    }

    /// <summary>Standing: the key let go, then both cowstails on a rope within reach.</summary>
    private IReadOnlyList<GameAction> Stand(ClimberView view, double along)
    {
        if (_walking != Direction.Stop)
        {
            _walking = Direction.Stop;
            return [new Walk(Climber, Direction.Stop)];
        }
        return ClipLoose(view, along);
    }

    /// <summary>Whether it stands on the ground at a ladder's end, clipped to a rope, with another rope within
    /// reach there:
    /// the one along the ladder, anchored at its lip, which a cowstail on the rope it came on can't
    /// reach once it's out on the rungs, where a rope across a crevasse hangs down into it (#228).</summary>
    private bool AtANewRope(ClimberView view)
    {
        var within = physics.RopeWithin(Climber);
        if (view.Ladder is not null || within is null || (view.First is null && view.Second is null))
        {
            return false;
        }
        if (view.First == within && view.Second == within)
        {
            return false;
        }
        bool Near(Point end) => Math.Abs(end.X - view.X) <= AtALadder && Math.Abs(end.Y - view.Y) <= AtALadder;
        return physics.Ladders.Any(id => physics.Ladder(id).Any(Near));
    }

    /// <summary>At a ladder's end, onto the rope within reach before it steps on (#228): it stops, then takes
    /// one cowstail off the old rope and clips it to the new, then the other, never both off at once.</summary>
    private IReadOnlyList<GameAction> ChangeOver(ClimberView view, double along)
    {
        if (_walking != Direction.Stop)
        {
            _walking = Direction.Stop;
            return [new Walk(Climber, Direction.Stop)];
        }
        var within = physics.RopeWithin(Climber);
        if (view.First is not null && view.Second is not null)
        {
            var off = view.Second != within ? Cowstail.Second : Cowstail.First;
            return [new Unclip(Climber, off)];
        }
        return ClipLoose(view, along);
    }

    /// <summary>Each cowstail that's off clipped to the rope within reach, once it's a metre past where it
    /// took both off.</summary>
    private IReadOnlyList<GameAction> ClipLoose(ClimberView view, double along)
    {
        if (_freedAt is { } freed && Math.Abs(along - freed) < FreeMetres)
        {
            return [];
        }
        _freedAt = null;
        var loose = new List<GameAction>();
        if (view.First is null)
        {
            loose.Add(new Clip(Climber, Cowstail.First));
        }
        if (view.Second is null)
        {
            loose.Add(new Clip(Climber, Cowstail.Second));
        }
        return loose;
    }

    /// <summary>On a face of ice with no ladder, or at one its way goes up or down: what it does there. On
    /// the ice, its key up or down the face, and the next pick once its feet stop under the last;
    /// lowering down one on its rope, both cowstails on that rope; at the foot of one ahead, the
    /// first pick; at the lip of one ahead, the way down it (<see cref="AtALip"/>). Elsewhere: none.</summary>
    private IReadOnlyList<GameAction>? OnTools(ClimberView view, double along, RouteWay way)
    {
        if (view.OnIce)
        {
            var iceKey = _iceWay == RouteWay.Up ? Direction.Up : Direction.Down;
            if (_walking != iceKey)
            {
                _walking = iceKey;
                return [new Walk(Climber, iceKey)];
            }
            if (_iceReclip > 0)
            {
                return ReclipOnIce();
            }
            var stopped = _feetBefore is { } feet && Math.Abs(view.Y - feet) < 1e-6;
            _feetBefore = view.Y;
            var face = physics.Face(along);
            if (!stopped || face is null)
            {
                return [];
            }
            if (_pickedAt is { } picked && Math.Abs(view.Y - picked) < 1e-6)
            {
                // A new pick and still no higher: the rope it came up on holds it, past its anchor.
                _pickedAt = null;
                return ReclipOnIce();
            }
            _pickedAt = view.Y;
            return [Pick(face, view.Y, _iceWay)];
        }
        _pickedAt = null;
        _iceReclip = 0;
        if (view.Lowering)
        {
            // Down the rope that runs down the face, to its foot, the first cowstail onto it too.
            _atLip = 0;
            if (view.First is null)
            {
                return [new Clip(Climber, Cowstail.First)];
            }
            if (view.Second is not null && view.First != view.Second)
            {
                return [new Unclip(Climber, Cowstail.First)];
            }
            return [];
        }
        _feetBefore = null;
        var at = physics.IceWall(Climber);
        var ahead = physics.Face(along);
        if (at is null || ahead is null || !Ahead(ahead, along, way))
        {
            return null;
        }
        _lastFace = ahead.Foot;
        if (at == IceWallEnd.Foot)
        {
            _iceWay = RouteWay.Up;
            return [Pick(ahead, view.Y, RouteWay.Up)];
        }
        _iceWay = RouteWay.Down;
        return AtALip(ahead);
    }

    /// <summary>At the lip of a face it goes down, one action a step until it's on its way down: its key
    /// down, which lowers it down the face on the rope that runs down it, if it's on that rope; if
    /// it's still on the rope it came on, its cowstails onto the rope down the face, the second
    /// first, and a step to let the key take it down; and if no rope does, its front points kicked
    /// in below the lip, to climb down on its tools.</summary>
    private IReadOnlyList<GameAction> AtALip(FaceEnds face)
    {
        _atLip += 1;
        switch (_atLip)
        {
            case 1:
                _walking = Direction.Down;
                return [new Walk(Climber, Direction.Down)];
            case 2:
                return [new Unclip(Climber, Cowstail.Second)];
            case 3:
                return [new Clip(Climber, Cowstail.Second)];
            case 4:
                return [new Unclip(Climber, Cowstail.First)];
            case 5:
                return [new Clip(Climber, Cowstail.First)];
            case 6:
                return [];
            default:
                {
                    _atLip = 0;
                    var lip = physics.Terrain.Point(face.Top);
                    var below = OnFace(physics, face, lip.Y - StepDown);
                    return [new Tool(Climber, ToolKind.Crampons, below.X, below.Y)];
                }
        }
    }

    /// <summary>On the ice, held by the rope it came up on past its anchor: the second cowstail onto the
    /// rope up the face, then the first, one action a step.</summary>
    private IReadOnlyList<GameAction> ReclipOnIce()
    {
        _iceReclip = (_iceReclip % 4) + 1;
        var (clip, cowstail) = Reclip[_iceReclip - 1];
        if (_iceReclip == 4)
        {
            _iceReclip = 0;
        }
        return [clip ? new Clip(Climber, cowstail) : new Unclip(Climber, cowstail)];
    }

    /// <summary>Whether a face lies ahead on the climber's way from <paramref name="along"/>, its near end
    /// within a lip's reach and its far end further on, not behind it.</summary>
    private static bool Ahead(FaceEnds face, double along, RouteWay way)
    {
        var sign = way == RouteWay.Up ? 1 : -1;
        var (foot, top) = ((face.Foot - along) * sign, (face.Top - along) * sign);
        var (near, far) = foot <= top ? (foot, top) : (top, foot);
        return near >= -AtFace && far > Exact;
    }

    /// <summary>The next pick on <paramref name="face"/> for feet <paramref name="feet"/> high, climbing it
    /// <paramref name="way"/>: going up, where a careful climber's goes (<see cref="PickUp"/>); going
    /// down, a little over the shoulder.</summary>
    private GameAction Pick(FaceEnds face, double feet, RouteWay way)
    {
        var point = way == RouteWay.Down ? OnFace(physics, face, feet + PickDown) : PickUp(physics, face, feet);
        return new Tool(Climber, ToolKind.IceAxe, point.X, point.Y);
    }

    /// <summary>Whether the ice at a point of a face is brittle.</summary>
    private static bool BrittleAt(SlopePhysics physics, Point point)
    {
        var along = physics.Terrain.Nearest(point).Along;
        return physics.Brittle.Any(stretch => along >= stretch.From && along <= stretch.To);
    }

    /// <summary>The point of <paramref name="face"/> at <paramref name="height"/>, found along the ground
    /// between its foot and its top.</summary>
    private static Point OnFace(SlopePhysics physics, FaceEnds face, double height)
    {
        var terrain = physics.Terrain;
        var (low, high) = (face.Foot, face.Top);
        for (var round = 0; round < 60; round += 1)
        {
            var middle = (low + high) / 2;
            if (terrain.Point(middle).Y < height)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return terrain.Point((low + high) / 2);
    }

    /// <summary>The rest step on blue ice and on or onto a ladder across a crevasse, the steady pace
    /// elsewhere.</summary>
    private Gait CarefulPace(ClimberView view, double along)
    {
        var onIce = physics.Ice.Any(stretch => along >= stretch.From - 1 && along <= stretch.To + 1);
        bool Crosses(string id)
        {
            var ends = physics.Ladder(id);
            return ends.Count >= 2 && Math.Abs(ends[1].Y - ends[0].Y) < Math.Abs(ends[1].X - ends[0].X);
        }
        var onACrossing =
            (view.Ladder is { } ladder && Crosses(ladder)) ||
            physics.Ladders.Any(id =>
            {
                var ends = physics.Ladder(id);
                bool Near(int end) => end < ends.Count && Math.Abs(ends[end].X - view.X) < 1;
                return Crosses(id) && (Near(0) || Near(1));
            });
        return careful && (onIce || onACrossing) ? Gait.RestStep : Gait.Steady;
    }

    /// <summary>The key for where the climber stands: on a ladder, the one it got on with; at the end of a
    /// ladder down a wall, the one that climbs it where its way goes onto it (the top ahead, or the
    /// foot behind), and the flat one where its way comes off it; anywhere else, its way's.</summary>
    private Direction DirectionFor(ClimberView view, RouteWay way)
    {
        if (view.Ladder is not null)
        {
            return _walking;
        }
        foreach (var id in physics.Ladders)
        {
            var ends = physics.Ladder(id);
            if (ends.Count < 2 || ends[0].Y <= ends[1].Y)
            {
                continue;
            }
            var (top, foot) = (ends[0], ends[1]);
            var (onto, off) = way == RouteWay.Up ? (top, foot) : (foot, top);
            if (onto.X == view.X && onto.Y == view.Y)
            {
                return DownAWall(way);
            }
            if (off.X == view.X && off.Y == view.Y)
            {
                return OffAWall(way);
            }
        }
        return WayOf(way);
    }

    /// <summary>The ropes hold the climber: the second cowstail onto the next rope, then the first across,
    /// one action a step; still held after that, both come off, and it walks on free.</summary>
    private IReadOnlyList<GameAction> ReclipAt(bool held, double along)
    {
        if (!held)
        {
            _reclipping = 0;
            return [];
        }
        _reclipping += 1;
        switch (_reclipping)
        {
            case 1:
                return [new Unclip(Climber, Cowstail.Second)];
            case 2:
                return [new Clip(Climber, Cowstail.Second)];
            case 3:
                return [new Unclip(Climber, Cowstail.First)];
            case 4:
                return [new Clip(Climber, Cowstail.First)];
            default:
                _reclipping = 0;
                _freedAt = along;
                return [new Unclip(Climber, Cowstail.First), new Unclip(Climber, Cowstail.Second)];
        }
    }
}

using System.Globalization;
using Everest.Simulation;

namespace Everest.Physics;

/// <summary>
/// The ground with its ropes and ladders, and how everything on them moves in a step: the climbers
/// walk, the falling bodies move in sub-steps of Verlet integration, held by their ropes and the
/// ground, then the ropes move in one, pulled after their climbers. Its settings are in
/// SlopeSettings.cs, and a stretch of the ground by its ends (TypeScript's <c>AlongStretch</c>) is
/// <see cref="Stretch"/>.
/// </summary>
public sealed class Slope
{
    /// <summary>Sub-steps of a step for a falling body, and the constraints' rounds in each: the
    /// engine's numbers, not the mountain's. Short sub-steps keep a fast body from passing through a
    /// wall. A rope holds its climber by its length alone (<see cref="Rope"/>), so it can move in
    /// whole steps.</summary>
    public const int Substeps = 10;
    public const int Iterations = 4;

    /// <summary>Slower than this, in metres a second, a body on the ground lies still, and so does a
    /// rope nobody is clipped to, which then waits for someone to move it: the engine's number too.</summary>
    public const double RestSpeed = 0.01;

    /// <summary>How near a face of ice's foot or lip a ladder's end stands, along the ground, to be
    /// the way up or down it there, in metres: the engine's number too.</summary>
    public const double ByALadder = 1.5;

    /// <summary>How many climbers it takes to haul a fallen ladder back up by its ropes, and the most
    /// whose strides count (#228): a ladder's weight, two pairs of hands.</summary>
    public const int Hands = 2;

    /// <summary>Half the trodden trail's width across the glacier, in metres (free movement, #338):
    /// the route's line is its middle, and its ladders, its faces of ice, the ropes down them, the
    /// rescue lines and the tents' doors are all on it. Further to a side a climber is off the trail.
    /// The engine's number, and the 3D picture's trail is as wide.</summary>
    public const double Trail = 1.2;

    /// <summary>How far to the right of the trail's middle the fixed ropes run, in metres, beside the
    /// boots' track, as the 3D picture lays them: a climber clipped to one stays within a cowstail's
    /// reach of it. The engine's number.</summary>
    public const double RopeSide = 0.55;

    /// <summary>How far across the valley a climber goes, either way, in metres: its walls rise past
    /// it (free movement, #338). The engine's number.</summary>
    public const double Valley = 150;

    /// <summary>How far ahead along the ground a step on the glacier's own ground off the trail is
    /// judged, in metres (free movement, #338): by the slope physics, which stops a climber there, and
    /// by the player's game, which slides a push along it across instead, alike.</summary>
    public const double GlacierAhead = 0.6;

    /// <summary>A stride across the glacier's own ground, in metres (free movement, #338): the glacier
    /// judges a walk across it a stride at a time, from marks a stride apart from the trail's middle,
    /// and the slope physics its steepness across over the same strides.</summary>
    public const double GlacierStride = 0.2;

    /// <summary>How near each other two ropes' distances from a climber are for the ropes to be as
    /// near, in metres: at an anchor they share, where both are at the climber's feet. The engine's
    /// number.</summary>
    private const double AsNear = 1e-9;

    /// <summary>The stretches of the ground that are bare blue ice, not snow.</summary>
    private readonly IReadOnlyList<Stretch> _ice;

    /// <summary>The stretches of its faces whose ice is brittle: a pick swung into it bites poorly.</summary>
    private readonly IReadOnlyList<Stretch> _brittle;

    /// <summary>Whether each rope's first anchor is the one further back along the ground, once
    /// asked: the anchors stay where they're laid.</summary>
    private readonly Dictionary<Rope, bool> _upTheRoute = [];

    /// <summary>The ground of <paramref name="terrain"/>, its <paramref name="ropes"/> and
    /// <paramref name="ladders"/> in the layout's order; the stretches of it that are bare blue
    /// <paramref name="ice"/>, of its faces whose ice is <paramref name="brittle"/>, and that are
    /// <paramref name="stones"/>, with no snow or ice on them, the moraine's (#357); and how soft its
    /// snow is now (#357): frozen hard, unless the mountain softens it.</summary>
    public Slope(
        SlopeSettings settings,
        Terrain terrain,
        SectionAltitude altitude,
        OrderedDictionary<string, Rope> ropes,
        OrderedDictionary<string, Ladder> ladders,
        IReadOnlyList<Stretch>? ice = null,
        IReadOnlyList<Stretch>? brittle = null,
        IReadOnlyList<Stretch>? stones = null,
        ISoftness? softness = null)
    {
        Settings = settings;
        Terrain = terrain;
        Ropes = ropes;
        Ladders = ladders;
        _ice = ice ?? [];
        _brittle = brittle ?? [];
        Scale = new SectionScale(terrain, altitude);
        Snowpack = new Snowpack(settings.Snowpack, softness ?? Snowpack.Frozen, [.. _ice, .. stones ?? []]);
        Walking = new Walking(settings.WalkingCost, settings.Steepest, settings.WalkingPower, settings.FastestWalk, settings.UphillCostShare);
        SlipChance = new SteepnessCurve(settings.SlipChance);
        LadderClimbing = new LadderClimbing(settings.LadderSpeed, settings.LadderDownCost);
        LadderSlipChance = new SteepnessCurve(settings.LadderSlipChance);
        var anchors = ropes.Values.SelectMany(rope =>
        {
            var shape = rope.Shape;
            return shape.Count == 0
                ? []
                : new[] { terrain.Nearest(shape[0]).Along, terrain.Nearest(shape[^1]).Along };
        });
        var ends = ladders.Values.SelectMany(ladder => ladder.Ends);
        Faces = new Faces(terrain, Walking, [.. anchors, .. ends]);
    }

    public SlopeSettings Settings { get; }

    public Terrain Terrain { get; }

    internal Func<string, TravelPace?>? Travel { get; set; }

    /// <summary>The glacier's ground off the trail's middle, once the game has handed it in (#338);
    /// none on a mountain of the line alone.</summary>
    public IGlacier? Glacier { get; set; }

    public OrderedDictionary<string, Rope> Ropes { get; }

    public OrderedDictionary<string, Ladder> Ladders { get; }

    public Walking Walking { get; }

    public SteepnessCurve SlipChance { get; }

    public LadderClimbing LadderClimbing { get; }

    public SteepnessCurve LadderSlipChance { get; }

    public double SubstepSeconds { get; } = SimulationClock.StepSeconds / Substeps;

    /// <summary>The section's scale, which reads the altimeter.</summary>
    public SectionScale Scale { get; }

    /// <summary>The ground's faces, too steep to walk, and its dead ends.</summary>
    public Faces Faces { get; }

    /// <summary>The snow on it, which a boot sinks into and a walker goes slower through off the
    /// trail (#357).</summary>
    public Snowpack Snowpack { get; }

    /// <summary>The rescue lines thrown on it, built or half built, in the order they were begun (#241).</summary>
    public OrderedDictionary<string, RescueLine> Lines { get; } = [];

    /// <summary>The face a pick swung at <paramref name="along"/> the ground bites, and whether it's
    /// planted over the face's lip, on the ground at its top: none where the ground there is no
    /// face's.</summary>
    public (Face Face, bool Over)? FaceFor(double along)
    {
        var on = Faces.At(along);
        if (on is not null)
        {
            return (on, false);
        }
        var under = Faces.Below(along, Settings.IceClimb.OverLip);
        return under is null ? null : (under, true);
    }

    /// <summary>Whether the ice at <paramref name="along"/> is brittle.</summary>
    public bool OnBrittle(double along) => _brittle.Any(stretch => along >= stretch.From && along <= stretch.To);

    public Rope Rope(string id) =>
        Ropes.TryGetValue(id, out var rope) ? rope : throw new ArgumentException($"There's no rope {id} on the slope");

    public Ladder Ladder(string id) =>
        Ladders.TryGetValue(id, out var ladder) ? ladder : throw new ArgumentException($"There's no ladder {id} on the slope");

    /// <summary>The ladder a climber standing at <paramref name="along"/> steps onto, walking
    /// <paramref name="direction"/>: one with an end there that the direction goes along it from.</summary>
    public Ladder? LadderFrom(double along, Direction direction)
    {
        foreach (var ladder in Ladders.Values)
        {
            var way = ladder.Way(direction);
            if (way != 0 && ladder.Into(along) == way)
            {
                // A broken one isn't there to step onto until it's lashed back (#209).
                return ladder.Condition == LadderCondition.Broken ? null : ladder;
            }
        }
        return null;
    }

    /// <summary>
    /// Where a rescuer anchors a line over a climber who lies at <paramref name="along"/>, where the
    /// route doesn't reach, <paramref name="way"/> along the ground from them (#241): the edge of the
    /// ground the route reaches that way, or the end of the ladder that crosses over it, since nobody
    /// stands under a ladder; and only an edge above them, since a rope goes down to a casualty. None
    /// from ground the route reaches, or where there's no such edge that way.
    /// </summary>
    public double? AnchorSpot(double along, int way)
    {
        if (Faces.WayOut(along, way) is not { } spot)
        {
            return null;
        }
        foreach (var ladder in Ladders.Values)
        {
            var ends = ladder.Ends;
            if (ends.Count >= 2 && spot > ends[0] && spot < ends[1])
            {
                spot = way > 0 ? ends[1] : ends[0];
            }
        }
        return Terrain.Point(spot).Y > Terrain.Point(along).Y ? spot : null;
    }

    /// <summary>A new rescue line from an anchor at <paramref name="top"/> down to
    /// <paramref name="foot"/>, <paramref name="by"/>'s, its anchor still to build.</summary>
    public RescueLine ThrowLine(double top, double foot, string by)
    {
        static string Named(int number) => string.Create(CultureInfo.InvariantCulture, $"rescue-{number}");
        var number = Lines.Count + 1;
        while (Lines.ContainsKey(Named(number)))
        {
            number += 1;
        }
        var line = new RescueLine(Named(number), top, foot, by);
        Lines[line.Id] = line;
        return line;
    }

    /// <summary>Whether the ground at <paramref name="along"/> is bare blue ice.</summary>
    public bool OnIce(double along) => _ice.Any(stretch => along >= stretch.From && along <= stretch.To);

    /// <summary>How hard the ground at <paramref name="point"/> holds what slides on it: snow's
    /// friction, or ice's.</summary>
    public double FrictionAt(Point point) =>
        _ice.Count > 0 && OnIce(Terrain.Nearest(point).Along) ? Settings.Footing.IceFriction : Settings.Friction;

    /// <summary>Whether the ground <paramref name="way"/> from <paramref name="along"/> is under a
    /// ladder, which walking crosses on instead.</summary>
    public bool UnderLadder(double along, int way) => Ladders.Values.Any(ladder => ladder.Into(along) == way);

    /// <summary>Whether one of its fixed ropes runs down a face of ice, to lower oneself down it on.</summary>
    public bool RopeDown(Face face) => Ropes.Values.Any(rope => rope.RunsDown(face, Settings.Cowstail));

    /// <summary>Whether a ladder's end is within <paramref name="reach"/> metres along the ground of
    /// <paramref name="along"/>.</summary>
    public bool LadderEndBy(double along, double reach) =>
        Ladders.Values.Any(ladder => ladder.Ends.Any(end => Math.Abs(end - along) <= reach));

    /// <summary>Whether the ground at <paramref name="along"/> is under a ladder, between its ends:
    /// nobody stands there.</summary>
    public bool UnderALadder(double along) => Ladders.Values.Any(ladder =>
    {
        var ends = ladder.Ends;
        return ends.Count >= 2 && along > ends[0] && along < ends[1];
    });

    /// <summary>Where a step <paramref name="way"/> from <paramref name="along"/> stops: at the next
    /// corner of the ground or end of a ladder.</summary>
    public double StopAhead(double along, int way)
    {
        var stop = Terrain.CornerAhead(along, way);
        foreach (var ladder in Ladders.Values)
        {
            foreach (var end in ladder.Ends)
            {
                var nearer = way > 0 ? end > along && end < stop : end < along && end > stop;
                if (nearer)
                {
                    stop = end;
                }
            }
        }
        return stop;
    }

    /// <summary>The rope nearest a climber within a cowstail's reach, if any, and where on it: what a
    /// clip takes. Of ropes as near as each other, at the anchor one ends at and the next begins at,
    /// the one with the most of it lying the way the climber faces, <paramref name="facing"/> (#305):
    /// the rope that goes on, whichever was laid first.</summary>
    public RopeInReach? RopeWithin(Point climber, int facing = 1)
    {
        (Rope Rope, double Slide, double Distance, double Ahead)? found = null;
        foreach (var rope in Ropes.Values)
        {
            var (slide, distance) = rope.Nearest(climber);
            if (distance > Settings.Cowstail)
            {
                continue;
            }
            var ahead = GoesOn(rope, facing) ? rope.Length - slide : slide;
            var nearer = found is null || distance < found.Value.Distance - AsNear;
            var further = found is not null && distance > found.Value.Distance + AsNear;
            if (nearer || (!further && ahead > (found?.Ahead ?? 0)))
            {
                found = (rope, slide, distance, ahead);
            }
        }
        return found is { } near ? new RopeInReach(near.Rope, near.Slide) : null;
    }

    /// <summary>One step for every climber on it, in the scenario's order. A rope that lay still and
    /// nobody is clipped to waits, so the ropes of a whole section cost nothing until used. The
    /// ladders' bounce dies away after the climbers' steps set it going; one that has creaked long
    /// enough breaks, and its climbers fall (#209), and one broken comes back up while two haul it
    /// from its lips (#228). A climber holding the haul by someone hanging hauls them up instead of
    /// stepping, and so does one hauling a fallen ladder; one holding it at a ladder's end with
    /// nobody to haul holds its rope taut, and steadies it (#212).</summary>
    public void Advance(IReadOnlyList<Climber> climbers, Moment moment)
    {
        var (gravity, friction, footing, ladderBreak) = (Settings.Gravity, Settings.Friction, Settings.Footing, Settings.LadderBreak);
        var clipped = climbers.SelectMany(climber => climber.Ropes).ToHashSet();
        Rope[] ropes = [.. Ropes.Values.Where(rope => clipped.Contains(rope) || !rope.Resting)];
        var hauling = HaulsOf(climbers);
        var (raisers, raised) = Raising(climbers, hauling);
        var hauls = hauling with { By = climber => hauling.By(climber) || raisers.Contains(climber) };
        Steady(climbers, hauls);
        // Whoever holds the haul by a casualty, their hands free, works for them (#241): with
        // nobody hurt, stranded or carried, there's no such work to look for.
        var rescues = climbers.Any(climber => climber.NeedsHelp(this))
            ? new RescueWork(this, climbers, climber => hauls.By(climber))
            : null;
        double?[] before = [.. climbers.Select(climber => climber.OnTheGround)];
        Ladder?[] onRungs = [.. climbers.Select(climber => climber.OnRungs?.Ladder)];
        foreach (var climber in climbers)
        {
            climber.Walk(this, moment, hauls, rescues);
            climber.BeginStep();
        }
        rescues?.CarryOut();
        Pass(climbers, before, moment);
        Overload(climbers, onRungs, moment);
        foreach (var ladder in Ladders.Values)
        {
            ladder.Settle(SimulationClock.StepSeconds, footing.Bounce.Damp);
            if (ladder.Snap(moment.Step, Steps(ladderBreak.Creak)))
            {
                foreach (var climber in climbers)
                {
                    climber.OffBroken(ladder, this, moment.Step);
                }
            }
            ladder.Raise(raised.TryGetValue(ladder, out var share) ? share : 0);
        }
        for (var substep = 0; substep < Substeps; substep += 1)
        {
            foreach (var climber in climbers)
            {
                climber.Integrate(this);
            }
            for (var round = 0; round < Iterations; round += 1)
            {
                foreach (var climber in climbers)
                {
                    climber.HoldOn(this);
                    climber.Land(this);
                }
            }
            foreach (var climber in climbers)
            {
                climber.Note(this);
            }
        }
        // What the step's hardest landings did to those who fell (#241).
        foreach (var climber in climbers)
        {
            climber.Judge(this, moment);
        }
        foreach (var rope in ropes)
        {
            rope.Integrate(gravity, SimulationClock.StepSeconds);
        }
        for (var round = 0; round < Iterations; round += 1)
        {
            foreach (var climber in climbers)
            {
                climber.PullRopes(this);
            }
            foreach (var rope in ropes)
            {
                rope.Relax();
                rope.Land(Terrain, friction);
            }
        }
        foreach (var rope in ropes)
        {
            rope.Rest(RestSpeed * SimulationClock.StepSeconds);
        }
        foreach (var climber in climbers)
        {
            climber.Slide(this);
            climber.Settle(this);
        }
        foreach (var climber in climbers)
        {
            climber.Bring(this);
        }
    }

    /// <summary>The steps in <paramref name="seconds"/> of play.</summary>
    private static int Steps(double seconds) => (int)Math.Ceiling(seconds / SimulationClock.StepSeconds);

    /// <summary>Who hauls whom this step (#209): each climber holding the haul hauls the one hanging
    /// whom they can haul from nearest, within the haul's reach of their way up or, off a ladder that
    /// stands, of its end (<see cref="Climber.HaulPoints"/>, #239); each one hauled comes up at the
    /// haul's speed times each hauler's stride, at the lip their first hauler pulls them to.
    /// TypeScript's <c>hauls</c>.</summary>
    private Hauls HaulsOf(IReadOnlyList<Climber> climbers)
    {
        var (reach, speed) = (Settings.Haul.Reach, Settings.Haul.Speed);
        var hauled = new Dictionary<Climber, double>();
        var haulers = new Dictionary<Climber, IReadOnlyList<string>>();
        var lips = new Dictionary<Climber, double?>();
        var hauling = new HashSet<Climber>();
        foreach (var hauler in climbers)
        {
            if (hauler.Hauler(this) is not { } at)
            {
                continue;
            }
            (Climber Climber, double Away, double? Lip)? nearest = null;
            foreach (var other in climbers)
            {
                foreach (var (point, lip) in other == hauler ? [] : other.HaulPoints(this))
                {
                    var x = point.X - at.X;
                    var y = point.Y - at.Y;
                    var away = Math.Sqrt(x * x + y * y);
                    if (away <= reach && away < (nearest?.Away ?? double.PositiveInfinity))
                    {
                        nearest = (other, away, lip);
                    }
                }
            }
            if (nearest is { } near)
            {
                hauling.Add(hauler);
                var before = hauled.TryGetValue(near.Climber, out var sum) ? sum : 0;
                hauled[near.Climber] = before + speed * hauler.HaulStride;
                haulers[near.Climber] = [.. haulers.TryGetValue(near.Climber, out var who) ? who : [], hauler.Id];
                lips.TryAdd(near.Climber, near.Lip);
            }
        }
        return new Hauls(
            climber => hauled.TryGetValue(climber, out var of) ? of : 0,
            climber => haulers.TryGetValue(climber, out var who) ? who : [],
            climber => lips.TryGetValue(climber, out var to) ? to : null,
            hauling.Contains);
    }

    /// <summary>Who sets a fallen ladder back this step (#228): two or more who can haul, holding the
    /// haul within its reach of either of its ends and hauling nobody, haul it back up together, each
    /// at their stride's share of two whole strides' pace; one alone can't lift it.</summary>
    private (HashSet<Climber> Raisers, Dictionary<Ladder, double> Raised) Raising(IReadOnlyList<Climber> climbers, Hauls hauls)
    {
        var (haul, ladderBreak) = (Settings.Haul, Settings.LadderBreak);
        var raisers = new HashSet<Climber>();
        var raised = new Dictionary<Ladder, double>();
        foreach (var ladder in Ladders.Values)
        {
            if (ladder.Condition != LadderCondition.Broken)
            {
                continue;
            }
            Climber[] at = [.. climbers.Where(climber =>
            {
                var point = hauls.By(climber) ? null : climber.Hauler(this);
                return point is { } stands && ladder.Shape.Any(end => Within(end, stands, haul.Reach));
            })];
            if (at.Length < Hands)
            {
                continue;
            }
            foreach (var climber in at)
            {
                raisers.Add(climber);
            }
            var strides = at.Aggregate(0.0, (sum, climber) => sum + climber.HaulStride);
            var pace = Math.Min(strides, Hands) / Hands;
            raised[ladder] = pace * SimulationClock.StepSeconds / ladderBreak.Reset;
        }
        return (raisers, raised);
    }

    /// <summary>Each ladder held from one of its ends by a climber holding the haul with nobody to
    /// haul, at its end within the haul's reach, bounces at <c>Footing.Bounce.Held</c> of what the
    /// steps on it set going this step; every other at all of it (#212): its rope held taut, the
    /// ladder sways less.</summary>
    private void Steady(IReadOnlyList<Climber> climbers, Hauls hauls)
    {
        var (haul, footing) = (Settings.Haul, Settings.Footing);
        Point[] holders = [.. climbers
            .Select(climber => hauls.By(climber) ? null : climber.Hauler(this))
            .OfType<Point>()];
        foreach (var ladder in Ladders.Values)
        {
            var held = holders.Any(at => ladder.Shape.Any(end => Within(end, at, haul.Reach)));
            ladder.Steady(held ? footing.Bounce.Held : 1);
        }
    }

    /// <summary>Whether <paramref name="end"/> is within <paramref name="reach"/> of
    /// <paramref name="at"/>.</summary>
    private static bool Within(Point end, Point at, double reach)
    {
        var x = end.X - at.X;
        var y = end.Y - at.Y;
        return Math.Sqrt(x * x + y * y) <= reach;
    }

    /// <summary>Whether a rope runs from its first anchor to its second the way
    /// <paramref name="facing"/> points along the ground.</summary>
    private bool GoesOn(Rope rope, int facing)
    {
        if (!_upTheRoute.TryGetValue(rope, out var upTheRoute))
        {
            var shape = rope.Shape;
            upTheRoute = shape.Count == 0 || Terrain.Nearest(shape[0]).Along <= Terrain.Nearest(shape[^1]).Along;
            _upTheRoute[rope] = upTheRoute;
        }
        return upTheRoute == facing > 0;
    }

    /// <summary>Each climber passed on the ground this step by another on a rope they share, within
    /// the passing's reach (#197): the one passed, who moved the less, keeps their feet at the
    /// passing's chance of a jolt, or slips. They were where <paramref name="before"/> says, in the
    /// climbers' order.</summary>
    private void Pass(IReadOnlyList<Climber> climbers, IReadOnlyList<double?> before, Moment moment)
    {
        var (near, slip) = (Settings.Footing.Passing.Near, Settings.Footing.Passing.Slip);
        if (!(slip > 0))
        {
            return;
        }
        // A set in the order they came, as TypeScript's.
        var passed = new List<Climber>();
        for (var i = 0; i < climbers.Count; i += 1)
        {
            var one = climbers[i];
            for (var j = 0; j < climbers.Count; j += 1)
            {
                var other = climbers[j];
                var (was, wasOther) = (before[i], before[j]);
                var (now, nowOther) = (one.OnTheGround, other.OnTheGround);
                if (j <= i || was is not { } a || wasOther is not { } b || now is not { } c || nowOther is not { } d)
                {
                    continue;
                }
                var crossed = JsMath.Sign(a - b) * JsMath.Sign(c - d) < 0;
                var close = Math.Min(Math.Abs(a - b), Math.Abs(c - d)) <= near;
                var shared = one.Ropes.Any(rope => other.Ropes.Contains(rope));
                if (crossed && close && shared)
                {
                    var climber = Math.Abs(c - a) < Math.Abs(d - b) ? one : other;
                    if (!passed.Contains(climber))
                    {
                        passed.Add(climber);
                    }
                }
            }
        }
        foreach (var climber in passed)
        {
            var chance = slip * climber.Unsteadiness(this);
            if (chance > 0 && moment.Random.Chance(Math.Min(1, chance)))
            {
                climber.Upset(this, moment.Step);
            }
        }
    }

    /// <summary>Each climber who stepped onto a ladder across a crevasse this step, with someone on
    /// it already, or stepping onto it with them (#256): at the overload's chance it slides off its
    /// lip, the end they stepped on from; it creaks first, and falls as a staged one does. They were
    /// on the ladders <paramref name="before"/> says, in the climbers' order. Nobody stepping onto
    /// someone else's ladder, nothing is drawn.</summary>
    private void Overload(IReadOnlyList<Climber> climbers, IReadOnlyList<Ladder?> before, Moment moment)
    {
        var overload = Settings.LadderBreak.Overload;
        if (!(overload > 0))
        {
            return;
        }
        for (var index = 0; index < climbers.Count; index += 1)
        {
            var climber = climbers[index];
            var on = climber.OnRungs;
            if (on is null || before[index] == on.Ladder || !on.Ladder.Slidable)
            {
                continue;
            }
            var shared = climbers.Where((other, at) => other != climber && (before[at] ?? other.OnRungs?.Ladder) == on.Ladder).Any();
            if (shared && moment.Random.Chance(Math.Min(1, overload)))
            {
                on.Ladder.SlideOff(moment.Step, on.Rung <= on.Ladder.Length / 2 ? LadderEnd.Start : LadderEnd.Finish);
            }
        }
    }
}

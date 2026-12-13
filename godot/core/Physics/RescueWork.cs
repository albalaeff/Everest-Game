using Everest.Simulation;

namespace Everest.Physics;

/// <summary>
/// A step's rescue work (#241): what each climber who holds the haul, on their feet with their arms
/// whole, does for a casualty where they stand, as a rescuer does it, the most pressing first. With
/// a casualty on their back, standing still: they set them down, the haul let go since it lifted
/// them and held anew; nor does the hold that set them down lift them again. At a rescue line's
/// anchor, on the trail, with a casualty at its foot who can be moved: they haul them up it. By a
/// casualty who's due first aid, within reach along the ground and across the glacier (#338), with
/// a first-aid kit: the tourniquet on what bleeds, then the splint, then the wrap on a sprain. By a
/// casualty who can't walk and can be moved, on ground the route reaches, as near: they lift them
/// onto their back. At the edge over a climber who lies where the route doesn't reach, on the trail,
/// with a rescue kit: they build the anchor and throw the rope down. One rescuer does one thing a
/// step, and whoever hauls a climber who hangs on a fixed rope does that first.
/// </summary>
public sealed class RescueWork : IRescueTasks
{
    /// <summary>How near a spot along the ground a rescuer stands to anchor a line there, in metres:
    /// the engine's number, a lip's.</summary>
    private const double AtALip = 0.6;

    private static readonly int[] Ways = [-1, 1];

    private readonly Slope _slope;
    private readonly IReadOnlyList<Climber> _climbers;
    private readonly OrderedDictionary<Climber, RescueTask> _tasks = [];

    /// <summary>The work of <paramref name="climbers"/> on <paramref name="slope"/> this step: those
    /// whose hands are <paramref name="taken"/> already, hauling a partner who hangs, do none.</summary>
    public RescueWork(Slope slope, IReadOnlyList<Climber> climbers, Func<Climber, bool> taken)
    {
        _slope = slope;
        _climbers = climbers;
        foreach (var rescuer in climbers)
        {
            var at = taken(rescuer) ? null : rescuer.Helper(slope);
            var task = at is { } point ? TaskOf(rescuer, point) : null;
            if (task is not null)
            {
                _tasks[rescuer] = task;
            }
        }
    }

    public RescueTask? Of(Climber climber) => _tasks.TryGetValue(climber, out var task) ? task : null;

    /// <summary>The step's work, done: the first aid given, the lift a step on, the anchor a step
    /// nearer built, the casualty a step higher up the line; a kit used up where its job is done; and
    /// a lift nobody went on with, let go.</summary>
    public void CarryOut()
    {
        var held = new HashSet<Climber>();
        foreach (var (rescuer, task) in _tasks)
        {
            if (task.Kind is RescueKind.Lift or RescueKind.SetDown)
            {
                held.Add(task.Casualty);
            }
            var progress = Work(rescuer, task);
            rescuer.Helped(new Helping(task.Kind, task.Casualty.Id, progress));
        }
        foreach (var climber in _climbers)
        {
            if (!held.Contains(climber))
            {
                climber.LetGo();
            }
        }
    }

    /// <summary>A rescuer's step of work at their task, at their stride's share of its pace. How far
    /// that piece of the work has come, 0 to 1.</summary>
    private double Work(Climber rescuer, RescueTask task)
    {
        var rescue = _slope.Settings.Rescue;
        var casualty = task.Casualty;
        var given = SimulationClock.StepSeconds * rescuer.HaulStride;
        if (task.Kind == RescueKind.Aid)
        {
            if (casualty.Treated(given, rescue.Aid))
            {
                rescuer.SpendFirstAid();
            }
            return casualty.AidDue(rescue.Aid)?.Progress ?? 1;
        }
        if (task.Kind is RescueKind.Lift or RescueKind.SetDown)
        {
            var done = casualty.Lifted(rescuer.Id, given, rescue.Lift);
            var progress = casualty.LiftProgress(rescue.Lift);
            if (done && task.Kind == RescueKind.Lift)
            {
                rescuer.Shoulder(casualty);
            }
            else if (done)
            {
                rescuer.SetDown(_slope);
            }
            if (done)
            {
                rescuer.SpendHold();
            }
            return progress;
        }
        var line = task.Line ?? throw new InvalidOperationException($"The {task.Kind} has no rescue line");
        if (task.Kind == RescueKind.Anchor)
        {
            if (line.Build(rescue.Anchor > 0 ? given / rescue.Anchor : 1))
            {
                rescuer.SpendRescueKit();
            }
            return line.Progress;
        }
        casualty.HauledUp(line, rescue.Haul * given);
        var whole = Math.Abs(line.Top - line.Foot);
        var left = Math.Abs(line.Top - casualty.AlongNow(_slope));
        return whole > 0 ? 1 - Math.Min(1, left / whole) : 1;
    }

    /// <summary>What a rescuer who stands <paramref name="at"/> does this step, or nothing.</summary>
    private RescueTask? TaskOf(Climber rescuer, Point at)
    {
        var carried = rescuer.Carrying;
        if (carried is not null)
        {
            var sets = rescuer.StandsStill && rescuer.LiftsAnew;
            return sets ? new RescueTask(RescueKind.SetDown, carried) : null;
        }
        return LineHaul(rescuer) ?? Aid(rescuer, at) ?? Lift(rescuer, at) ?? Anchor(rescuer);
    }

    /// <summary>At a rescue line's anchor, within the haul's reach: the casualty at its foot, or on
    /// it already, who can't walk and can be moved, is hauled up it.</summary>
    private RescueTask? LineHaul(Climber rescuer)
    {
        var (haul, rescue) = (_slope.Settings.Haul, _slope.Settings.Rescue);
        // The lines' anchors are on the trail: a rescuer off it across the glacier hauls on none.
        if (rescuer.OnTheGround is not { } here || !rescuer.OnTrail)
        {
            return null;
        }
        foreach (var line in _slope.Lines.Values)
        {
            if (!line.Ready || Math.Abs(here - line.Top) > haul.Reach)
            {
                continue;
            }
            var casualty = _climbers.FirstOrDefault(other =>
            {
                if (other == rescuer || !other.Down || !other.Movable)
                {
                    return false;
                }
                if (other.HauledOn is { } on)
                {
                    return on == line;
                }
                return other.Reachable is { } lies
                    && (line.Holds(lies) || Math.Abs(lies - line.Foot) <= rescue.Reach)
                    && Math.Abs(lies - line.Top) > AtALip;
            });
            if (casualty is not null)
            {
                return new RescueTask(RescueKind.LineHaul, casualty, line);
            }
        }
        return null;
    }

    /// <summary>By a casualty who's due first aid, a first-aid kit in the rescuer's pack: the nearest.</summary>
    private RescueTask? Aid(Climber rescuer, Point at)
    {
        if (rescuer.Carries.FirstAid != true)
        {
            return null;
        }
        var aid = _slope.Settings.Rescue.Aid;
        var casualty = Nearest(rescuer, at, other => other.AidDue(aid) is not null);
        return casualty is null ? null : new RescueTask(RescueKind.Aid, casualty);
    }

    /// <summary>By a casualty who can't walk and can be moved, on ground the route reaches: the
    /// nearest.</summary>
    private RescueTask? Lift(Climber rescuer, Point at)
    {
        if (!rescuer.LiftsAnew)
        {
            return null;
        }
        var faces = _slope.Faces;
        var casualty = Nearest(
            rescuer,
            at,
            other => other.Down && other.Movable && other.Reachable is { } lies && !faces.DeadEnd(lies));
        return casualty is null ? null : new RescueTask(RescueKind.Lift, casualty);
    }

    /// <summary>At the edge over a climber who lies where the route doesn't reach, a rescue kit in
    /// the rescuer's pack: the anchor of a line down to them, a new one or one half built there. None
    /// where a line that's ready runs down to them from that edge already.</summary>
    private RescueTask? Anchor(Climber rescuer)
    {
        if (rescuer.OnTheGround is not { } here || !rescuer.OnTrail || rescuer.Carries.RescueKit != true)
        {
            return null;
        }
        var slope = _slope;
        foreach (var casualty in _climbers)
        {
            var stranded = casualty == rescuer ? null : casualty.StrandedAt(slope);
            if (stranded is not { } lies)
            {
                continue;
            }
            foreach (var way in Ways)
            {
                var anchor = slope.AnchorSpot(lies, way);
                if (anchor is not { } spot || Math.Abs(here - spot) > AtALip)
                {
                    continue;
                }
                var thrown = slope.Lines.Values.FirstOrDefault(line => line.Top == spot);
                if (thrown?.Ready == true)
                {
                    continue;
                }
                return new RescueTask(RescueKind.Anchor, casualty, thrown ?? slope.ThrowLine(spot, lies, rescuer.Id));
            }
        }
        return null;
    }

    /// <summary>The climber nearest a rescuer who stands <paramref name="at"/>, within the rescue's
    /// reach, along the ground and across the glacier, whom they can reach on the ground and who is
    /// <paramref name="wanted"/>; none if there's none.</summary>
    private Climber? Nearest(Climber rescuer, Point at, Func<Climber, bool> wanted)
    {
        var (terrain, settings) = (_slope.Terrain, _slope.Settings);
        Climber? found = null;
        var least = settings.Rescue.Reach;
        foreach (var other in _climbers)
        {
            var reachable = other == rescuer ? null : other.Reachable;
            if (reachable is not { } lies || !wanted(other))
            {
                continue;
            }
            var point = terrain.Point(lies);
            var x = point.X - at.X;
            var y = point.Y - at.Y;
            // Across the glacier too (#338): a casualty off the trail is reached where they lie.
            var across = other.SideNow - rescuer.SideNow;
            var away = Math.Sqrt(x * x + y * y + across * across);
            if (away <= least)
            {
                found = other;
                least = away;
            }
        }
        return found;
    }
}

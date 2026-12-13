using System;
using Everest.Core.Climbers;
using Everest.Physics;

namespace Everest.Core.Ropework;

/// <summary>
/// Where a climber's devices are drawn between the climb's steps (#455): the core moves them on
/// its rope 20 times a second, and the body is drawn between its last two steps, so the devices
/// are too, as today's game draws them beside the body; straight to the last where a frame took
/// more than one step, or a device came on or off a rope.
/// </summary>
public sealed class DeviceSteps
{
    private int _step = -1;
    private Pair<Point?> _from;
    private Pair<Point?> _to;

    /// <summary>The carabiner's and the jumar's points in the physics' plane, at
    /// <paramref name="progress"/> (0 to 1) from the step before <paramref name="step"/> to it,
    /// where the core has them <paramref name="now"/>.</summary>
    public Pair<Point?> At(int step, double progress, Pair<Point?> now)
    {
        if (step != _step)
        {
            _from = step == _step + 1 ? _to : now;
            _to = now;
            _step = step;
        }
        return new Pair<Point?>(Mix(_from.Left, _to.Left, progress), Mix(_from.Right, _to.Right, progress));
    }

    private static Point? Mix(Point? from, Point? to, double share) =>
        from is { } a && to is { } b ? new Point(a.X + (b.X - a.X) * share, a.Y + (b.Y - a.Y) * share) : to;
}

/// <summary>The rope work's part in a climber's pose (#455, as today's <c>Climbers</c> folds it in).</summary>
public static class RopeFrames
{
    /// <summary>How far round the body must face along the route, the cosine of its turn from it,
    /// for it to face that way: between, it keeps the way it faced (today's player's give, so a
    /// glance sideways doesn't turn the rope work round).</summary>
    public const double Facing = 0.25;

    /// <summary><paramref name="stance"/> with the hands where the rope work has them
    /// (<paramref name="hands"/>): each wrist all the way to its hold, or the share of the way the
    /// hold says from where the stance has it (the gait's own <c>Held</c>); and, on the ground
    /// (<paramref name="ground"/>), the body bent down for a rope that lies lower than a hand
    /// reaches standing (<see cref="ClimberRopes.Stooped"/>).</summary>
    public static Stance Held(Stance stance, RopeHands hands, bool ground)
    {
        var held = hands.Holds.Left is null && hands.Holds.Right is null
            ? stance
            : stance with { Wrists = new Pair<Hold>(Toward(hands.Holds.Left, stance.Wrists.Left), Toward(hands.Holds.Right, stance.Wrists.Right)) };
        return ClimberRopes.Stooped(held, ground ? hands.Stoop : 0, new Pair<double>(Holding(hands.Holds.Left), Holding(hands.Holds.Right)));
    }

    /// <summary>How much a hand is on what it holds: none for nothing, all of it unless it says.</summary>
    public static double Holding(Hold? hold) => hold is { } held ? held.Share ?? 1 : 0;

    /// <summary>Which way along the route a body faces, 1 up or −1 down, turned to
    /// <paramref name="heading"/> where the route goes <paramref name="route"/> (both radians about
    /// the vertical): the way it <paramref name="was"/> facing until it has turned well round.</summary>
    public static int Way(int was, double heading, double route)
    {
        var along = Math.Cos(heading - route);
        return along > Facing ? 1 : along < -Facing ? -1 : was;
    }

    /// <summary>Which way a frame's root faces, radians about the vertical, as a figure is placed:
    /// its front is the way its z axis points away from.</summary>
    public static double Heading(Affine root) => Math.Atan2(root.Az.X, root.Az.Z);

    private static Hold Toward(Hold? hold, Hold free)
    {
        if (hold is not { } held)
        {
            return free;
        }
        var share = held.Share ?? 1;
        return share >= 1 ? held : new Hold(free.At.Lerp(held.At, share), held.Elbow);
    }
}

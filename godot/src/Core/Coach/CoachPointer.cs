using System;
using System.Collections.Generic;
using Everest.Physics;

namespace Everest.Core.Coach;

/// <summary>Which way today's arrow points, on its side-on screen.</summary>
public enum PointerWay { Up, Down, Left, Right }

/// <summary>What a pointing's words say: the control to use where it points, named in
/// content/coach.json as "point.&lt;says&gt;.pc".</summary>
public enum PointerSays
{
    Walk,
    ClipSecond,
    ClipFirst,
    OffSecond,
    OffFirst,
    Jumar,
    Up,
    Down,
    Cross,
    Pick,
    PickOver,
    StepDown,
    Lower,
    ClimbRope,
    JumarOn,
    Haul,
    Raise,
    BackOff,
    MoveOn,
    Refit,
}

/// <summary>A place the coach points at, in slope metres, the way today's arrow points, and what its
/// words say. <paramref name="AtThePlace"/> says the place is exactly where the thing is (a carabiner's
/// place on the rope, an edge to stand at), which the Godot game rings in the world; otherwise it only
/// shows the way to go, a little ahead of the climber, which the card's words say in first person.</summary>
public sealed record Pointing(Point At, PointerWay Way, bool AtThePlace, PointerSays Says);

/// <summary>
/// Where the coach's tip points (#233, today's src/interface/coach-pointer.ts): for the tip on the card,
/// the exact place it's about and the control its words name, so the player sees where as well as what
/// (docs/guidelines.md → The mountain is the interface). The place a carabiner goes on the rope within
/// reach, the second cowstail's first and then the jumar's; at a changeover (#247), the step to do now;
/// the way to walk, up a ladder at its foot and down one at its top, along a crossing; the jumar's slide;
/// where the next pick bites well, and over a lip; the face to step down onto and the rope to lower down;
/// up the rope when hanging, and the carabiner to clip the jumar beside; the edge to stand at to pull a
/// partner out or set a ladder back; back from under a cracking serac and on from under a standing one;
/// the boots to refit a crampon at. A tip about no place points at none. Pure: it reads the climb each
/// time it's asked.
/// </summary>
public static class CoachPointer
{
    /// <summary>How far ahead of the climber, and how high over the ground they stand on, a pointing at
    /// the way to go is, in metres: clear of the figure.</summary>
    private const double Ahead = 1.3;
    private const double Chest = 1.1;

    /// <summary>How far up a ladder from its foot, and down it from its top, it points, how far along a
    /// crossing from its end, and how near a ladder's end the player has to be for it.</summary>
    private const double OnLadder = 2.2;
    private const double AlongCrossing = 1.2;
    private const double AtTop = 0.6;
    private const double NearLadder = 3;

    /// <summary>How far over a hanging climber's feet it points up their rope, and how far down a face
    /// from its lip onto it and down it.</summary>
    private const double OverHead = 2.4;
    private const double DownFace = 0.7;

    /// <summary>How far under the boots it points at a loose crampon.</summary>
    private const double UnderBoots = 0.1;

    /// <summary>How far along the next rope from a changeover's anchor it points while a clip still
    /// takes the old one: where the rope they're on lets them reach.</summary>
    private const double PastAnchor = 0.6;

    /// <summary>The pointing for <paramref name="tip"/>, as the climb stands, or none; at a changeover,
    /// for the <paramref name="change"/> on the card (#247).</summary>
    public static Pointing? Point(CoachTip? tip, IPointerWorld world, Changeover? change = null)
    {
        if (tip is not { } shown)
        {
            return null;
        }
        var view = world.Player();
        Point Beside(int way) => new(view.X + way * Ahead, view.Y + Chest);
        switch (shown)
        {
            case CoachTip.Walk:
                return new Pointing(Beside(1), PointerWay.Right, false, PointerSays.Walk);
            case CoachTip.Clip:
            case CoachTip.Unclipped:
            case CoachTip.LadderCreak:
                return Clip(view, world);
            case CoachTip.Anchor:
            case CoachTip.RopeEnd:
                return change is null || view.Falling ? null : AtChangeover(view, world, change);
            case CoachTip.Jumar:
                return view.FirstAt is not { } jumar
                    ? null
                    : new Pointing(new Point(jumar.X + view.Facing * Ahead, jumar.Y + Chest), view.Facing > 0 ? PointerWay.Right : PointerWay.Left, false, PointerSays.Jumar);
            case CoachTip.LadderUp:
            case CoachTip.LadderDown:
            case CoachTip.Crossing:
                return Ladder(shown, view, world);
            case CoachTip.IceWall:
            case CoachTip.OnIce:
            case CoachTip.PickPoor:
            case CoachTip.HangingNoJumar:
            case CoachTip.CrevasseFloor:
                return Pick(view, world);
            case CoachTip.IceDown:
                return DownAFace(view, world, PointerSays.StepDown);
            case CoachTip.Rappel:
                return DownAFace(view, world, PointerSays.Lower);
            case CoachTip.Hanging:
                return new Pointing(new Point(view.X, view.Y + OverHead), PointerWay.Up, false, PointerSays.ClimbRope);
            case CoachTip.HangingCarabiner:
                return (view.SecondAt ?? view.FirstAt) is { } carabiner
                    ? new Pointing(carabiner, PointerWay.Down, true, PointerSays.JumarOn)
                    : null;
            case CoachTip.Haul:
                return world.LiftPoint() is { } edge ? new Pointing(edge, PointerWay.Down, true, PointerSays.Haul) : null;
            case CoachTip.LadderBroken:
                return NearestEnd(view, world, brokenOnly: true) is { } end ? new Pointing(end.Near, PointerWay.Down, true, PointerSays.Raise) : null;
            case CoachTip.SeracCrack:
                return new Pointing(Beside(-1), PointerWay.Left, false, PointerSays.BackOff);
            case CoachTip.StoppedUnderSeracs:
                return new Pointing(Beside(1), PointerWay.Right, false, PointerSays.MoveOn);
            case CoachTip.CramponLoose:
                return view.Ladder is null
                    ? new Pointing(new Point(view.X, view.Y - UnderBoots), PointerWay.Up, true, PointerSays.Refit)
                    : null;
            default:
                return null;
        }
    }

    /// <summary>Onto the place on the rope within reach a carabiner goes: the second cowstail's first,
    /// then the jumar's. None with both on, or with no rope in reach.</summary>
    private static Pointing? Clip(ClimberView view, IPointerWorld world)
    {
        if (world.RopeWithin() is not { } rope || view.Falling)
        {
            return null;
        }
        var at = NearestOn(world.Rope(rope), view.X, view.Y);
        PointerSays? says = view.Second is null ? PointerSays.ClipSecond : view.First is null ? PointerSays.ClipFirst : null;
        return at is { } place && says is { } said ? new Pointing(place, PointerWay.Up, true, said) : null;
    }

    /// <summary>At a changeover (#247), onto the place of its step to do now: the carabiner or the jumar
    /// to take off the rope they came on, where it is on it; or the place on the next rope it goes, its
    /// point nearest them once a clip takes that rope, and until then a little along it from the anchor.
    /// None once it's over.</summary>
    private static Pointing? AtChangeover(ClimberView view, IPointerWorld world, Changeover change)
    {
        Pointing Off(Point? at, PointerSays says) => new(at ?? change.Anchor, PointerWay.Up, true, says);
        switch (change.Now(view))
        {
            case null:
                return null;
            case ChangeoverStep.CarabinerOff:
                return Off(view.SecondAt, PointerSays.OffSecond);
            case ChangeoverStep.JumarOff:
                return Off(view.FirstAt, PointerSays.OffFirst);
            case var step:
                var rope = change.Next is { } next ? world.Rope(next) : [];
                var at = world.RopeWithin() == change.Next ? NearestOn(rope, view.X, view.Y) : Past(rope, change.Anchor);
                var says = step == ChangeoverStep.CarabinerOn ? PointerSays.ClipSecond : PointerSays.ClipFirst;
                return at is { } place ? new Pointing(place, PointerWay.Up, true, says) : null;
        }
    }

    /// <summary>The point of a rope a little along it from its end at <paramref name="anchor"/>, or none.</summary>
    private static Point? Past(IReadOnlyList<Point> rope, Point anchor)
    {
        if (rope.Count == 0)
        {
            return null;
        }
        var (first, last) = (rope[0], rope[^1]);
        var (from, to) = Coach.Distance(first, anchor.X, anchor.Y) <= Coach.Distance(last, anchor.X, anchor.Y) ? (first, last) : (last, first);
        var length = Coach.Distance(to, from.X, from.Y);
        if (length == 0)
        {
            length = 1;
        }
        var share = Math.Min(PastAnchor, length) / length;
        return new Point(from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share);
    }

    /// <summary>Up a wall's ladder from its foot, down one from its top, or along a crossing from its
    /// end: the ladder whose end is nearest the player.</summary>
    private static Pointing? Ladder(CoachTip tip, ClimberView view, IPointerWorld world)
    {
        if (NearestEnd(view, world) is not var (near, far))
        {
            return null;
        }
        var length = Coach.Distance(far, near.X, near.Y);
        if (length == 0)
        {
            length = 1;
        }
        Point Along(double metres) => new(near.X + (far.X - near.X) * metres / length, near.Y + (far.Y - near.Y) * metres / length);
        if (tip == CoachTip.Crossing)
        {
            var on = Along(AlongCrossing);
            return new Pointing(new Point(on.X, on.Y + Chest), far.X >= near.X ? PointerWay.Right : PointerWay.Left, false, PointerSays.Cross);
        }
        return tip == CoachTip.LadderUp
            ? new Pointing(Along(OnLadder), PointerWay.Up, false, PointerSays.Up)
            : new Pointing(Along(AtTop), PointerWay.Down, false, PointerSays.Down);
    }

    /// <summary>The ice the next pick goes into, or over the lip once it's there.</summary>
    private static Pointing? Pick(ClimberView view, IPointerWorld world)
    {
        if (world.PickSpot() is not { } spot || world.IceFace() is not { } face)
        {
            return null;
        }
        if (spot.Y >= face.Top.Y)
        {
            return new Pointing(spot, PointerWay.Down, true, PointerSays.PickOver);
        }
        return new Pointing(spot, spot.X >= view.X ? PointerWay.Left : PointerWay.Right, true, PointerSays.Pick);
    }

    /// <summary>A little down the face from its lip: to step down onto, or to lower down on its rope.</summary>
    private static Pointing? DownAFace(ClimberView view, IPointerWorld world, PointerSays says)
    {
        if (world.IceFace() is not { } face)
        {
            return null;
        }
        var at = new Point(face.Top.X, face.Top.Y - DownFace);
        if (says == PointerSays.Lower)
        {
            return new Pointing(at, PointerWay.Down, false, says);
        }
        return new Pointing(at, view.X >= face.Top.X ? PointerWay.Right : PointerWay.Left, true, says);
    }

    /// <summary>The ladder's end nearest the player, within reach of a tip about it, and its other end.</summary>
    private static (Point Near, Point Far)? NearestEnd(ClimberView view, IPointerWorld world, bool brokenOnly = false)
    {
        (Point Near, Point Far, double Away)? best = null;
        foreach (var id in world.Ladders)
        {
            if (brokenOnly && world.Condition(id) != LadderCondition.Broken)
            {
                continue;
            }
            var shape = world.Ladder(id);
            if (shape.Count == 0)
            {
                continue;
            }
            var (start, finish) = (shape[0], shape[^1]);
            foreach (var (near, far) in new[] { (start, finish), (finish, start) })
            {
                var away = Coach.Distance(near, view.X, view.Y);
                if (away <= NearLadder && away < (best?.Away ?? double.PositiveInfinity))
                {
                    best = (near, far, away);
                }
            }
        }
        return best is { } found ? (found.Near, found.Far) : null;
    }

    /// <summary>The point of a rope's line nearest a climber's point.</summary>
    private static Point? NearestOn(IReadOnlyList<Point> rope, double x, double y)
    {
        Point? best = null;
        var nearest = double.PositiveInfinity;
        for (var index = 0; index + 1 < rope.Count; index++)
        {
            var (from, to) = (rope[index], rope[index + 1]);
            var dx = to.X - from.X;
            var dy = to.Y - from.Y;
            var squared = dx * dx + dy * dy;
            var projected = squared == 0 ? 0 : ((x - from.X) * dx + (y - from.Y) * dy) / squared;
            var share = Math.Clamp(projected, 0, 1);
            var point = new Point(from.X + dx * share, from.Y + dy * share);
            var away = Coach.Distance(point, x, y);
            if (away < nearest)
            {
                nearest = away;
                best = point;
            }
        }
        return best;
    }
}

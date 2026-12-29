using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Coach;

/// <summary>
/// The coach (#192, today's src/interface/coach.ts, line for line): a tip at a time, the one that
/// matters most where the player is, by what they do, never by a clock of its own
/// (docs/guidelines/usability.md → Teaching: one thing at a time, where it's needed, then watched). The
/// tutorial teaches each control where the route first needs it, the walk at the start, the clip at the
/// first rope, until both cowstails are on one (#233), the ladders, the crossings and the ice, and lets
/// it go once the player has done it, which the game keeps; and the step down onto a face of ice from
/// its lip, and the rope down one. The ropes' tips come whenever the player is stuck on them (#247): the
/// jumar whenever its grip is what holds them back, and the changeover (<see cref="Coach.Changeover"/>)
/// at a rope's end, unasked until the first is done and after that wherever the rope holds them back
/// there. The warnings come whenever they matter: hanging on the rope, down in a crevasse off it,
/// careless steps on blue ice or a ladder (#208), unclipped where a slip is a fall, stopped under the
/// seracs, a crampon come loose, the headlamp dead in the dark (#196), the training events (#209), a
/// ladder fallen into its crevasse (#228), what jolts them (#197), and a hard landing (#241): a bone
/// broken, a sprain, and by a partner who lies hurt what a rescuer does next.
/// <para>Two things differ from today's, for the Godot game. The faces of ice climbed on the tools are
/// the ice tools' own coach's (#456: its card, its steps, its ring on the ice), so this one says nothing
/// of them (<see cref="Elsewhere"/>). And while the body climbs for the player (the assisted climb), it
/// says nothing of what the body does for them, and learns none of it, so the player who climbs by hand
/// later is taught it then (<see cref="BodyDoes"/>).</para>
/// </summary>
public sealed class Coach
{
    /// <summary>How long a tip stays up at the least, so it can be read, unless a warning comes.</summary>
    public const double LeastSeconds = 3;

    /// <summary>How long a climber may stand still under the seracs before the coach says so.</summary>
    public const double StoppedSeconds = 4;

    /// <summary>How long the coach says the headlamp has died, once the dark comes.</summary>
    public const double DarkSeconds = 6;

    /// <summary>How long a player stands still on their front points before the coach says so: longer
    /// than the pause before each pick (#197).</summary>
    public const double StanceSeconds = 2;

    /// <summary>How long the coach says what a sprain means, once it's there (#241).</summary>
    public const double SprainSeconds = 8;

    /// <summary>How far a climber walks before the walk is learnt; how near a ladder's end, an anchor and
    /// the ice ahead have to be for their tips; how far from a changeover's anchor the player goes before
    /// the coach lets it go, and how near two ropes' ends are to share an anchor (#247); how far from a
    /// crevasse's ladder an unclipped climber is warned; and the chance a metre of slipping past which
    /// their steps are careless.</summary>
    private const double Walked = 3;
    private const double NearLadder = 1.5;
    private const double NearAnchor = 1.5;
    private const double IceAhead = 5;
    private const double Leave = 3;
    private const double SameAnchor = 0.1;
    private const double ByACrevasseWithin = 3;
    private const double CarelessChance = 0.025;

    /// <summary>The tips, most pressing first: the warnings, then the tutorial in the route's order.</summary>
    public static readonly IReadOnlyList<CoachTip> Order =
    [
        CoachTip.Carried,
        CoachTip.HauledUp,
        CoachTip.BrokenLeg,
        CoachTip.BrokenArm,
        CoachTip.Carrying,
        CoachTip.CasualtyAid,
        CoachTip.CasualtyNoFirstAid,
        CoachTip.CasualtyAnchor,
        CoachTip.CasualtyNoRescueKit,
        CoachTip.CasualtyRopeDown,
        CoachTip.CasualtyRopeUp,
        CoachTip.CasualtyHaul,
        CoachTip.CasualtyCarry,
        CoachTip.Hanging,
        CoachTip.HangingCarabiner,
        CoachTip.HangingNoJumar,
        CoachTip.CrevasseFloor,
        CoachTip.PickPoor,
        CoachTip.SeracCrack,
        CoachTip.LadderCreak,
        CoachTip.LadderTwist,
        CoachTip.Gust,
        CoachTip.Haul,
        CoachTip.Passing,
        CoachTip.StoppedUnderSeracs,
        CoachTip.Unclipped,
        CoachTip.LadderShared,
        CoachTip.LadderBounced,
        CoachTip.FrontPoints,
        CoachTip.Careless,
        CoachTip.Sprained,
        CoachTip.CramponLoose,
        CoachTip.Lamp,
        CoachTip.LadderBroken,
        CoachTip.LadderWait,
        CoachTip.OnIce,
        CoachTip.IceWall,
        CoachTip.IceDown,
        CoachTip.Rappel,
        CoachTip.Anchor,
        CoachTip.RopeEnd,
        CoachTip.Jumar,
        CoachTip.Clip,
        CoachTip.Crossing,
        CoachTip.LadderUp,
        CoachTip.LadderDown,
        CoachTip.Ice,
        CoachTip.Seracs,
        CoachTip.Walk,
    ];

    private static readonly HashSet<CoachTip> Warnings =
    [
        CoachTip.Carried,
        CoachTip.HauledUp,
        CoachTip.BrokenLeg,
        CoachTip.BrokenArm,
        CoachTip.Carrying,
        CoachTip.CasualtyAid,
        CoachTip.CasualtyNoFirstAid,
        CoachTip.CasualtyAnchor,
        CoachTip.CasualtyNoRescueKit,
        CoachTip.CasualtyRopeDown,
        CoachTip.CasualtyRopeUp,
        CoachTip.CasualtyHaul,
        CoachTip.CasualtyCarry,
        CoachTip.Sprained,
        CoachTip.Hanging,
        CoachTip.HangingCarabiner,
        CoachTip.HangingNoJumar,
        CoachTip.CrevasseFloor,
        CoachTip.PickPoor,
        CoachTip.SeracCrack,
        CoachTip.LadderCreak,
        CoachTip.LadderTwist,
        CoachTip.Gust,
        CoachTip.Haul,
        CoachTip.Passing,
        CoachTip.StoppedUnderSeracs,
        CoachTip.Unclipped,
        CoachTip.LadderShared,
        CoachTip.LadderBounced,
        CoachTip.FrontPoints,
        CoachTip.Careless,
        CoachTip.CramponLoose,
        CoachTip.Lamp,
    ];

    /// <summary>The tutorial's tips that come back whenever the player is stuck on them, learnt or not:
    /// the ropes' (#247).</summary>
    private static readonly HashSet<CoachTip> Again = [CoachTip.Anchor, CoachTip.RopeEnd, CoachTip.Jumar];

    /// <summary>The tips the ice tools' own coach gives, on a face of ice (#456): never this one's.</summary>
    public static readonly IReadOnlySet<CoachTip> Elsewhere = new HashSet<CoachTip> { CoachTip.IceWall, CoachTip.OnIce, CoachTip.PickPoor };

    /// <summary>What the body does for the player while it climbs for them (the core's <c>Footwork</c>:
    /// the clips and the changeovers, the jumar, the ladders and the crossings in turn, careful steps on
    /// ice and ladders, back up the rope from a fall, the crampons refitted, the faces of ice and the
    /// ropes down them): while it does, the coach neither says these nor learns them.</summary>
    public static readonly IReadOnlySet<CoachTip> BodyDoes = new HashSet<CoachTip>
    {
        CoachTip.Clip,
        CoachTip.Anchor,
        CoachTip.RopeEnd,
        CoachTip.Jumar,
        CoachTip.LadderUp,
        CoachTip.LadderDown,
        CoachTip.Crossing,
        CoachTip.Ice,
        CoachTip.Careless,
        CoachTip.Unclipped,
        CoachTip.Hanging,
        CoachTip.HangingCarabiner,
        CoachTip.HangingNoJumar,
        CoachTip.CrevasseFloor,
        CoachTip.IceWall,
        CoachTip.OnIce,
        CoachTip.PickPoor,
        CoachTip.IceDown,
        CoachTip.Rappel,
        CoachTip.CramponLoose,
        CoachTip.FrontPoints,
        CoachTip.LadderCreak,
        CoachTip.LadderShared,
        CoachTip.LadderWait,
    };

    private readonly ICoachStorage? _storage;
    private readonly HashSet<CoachTip> _done;
    private CoachTip? _shown;
    private bool _keepRepair;
    private double _shownFor;
    private bool _assisted;

    /// <summary>Where the player stood when the coach first saw them, for the walk.</summary>
    private double? _start;

    /// <summary>The changeover the player is at, kept until it's over or they leave its anchor (#247);
    /// and whether the player was on the ice last frame.</summary>
    private Changeover? _change;
    private bool _onIce;

    /// <summary>Whether the player was on their tools last frame; and the wall of ice with no ladder they
    /// stood at last on their feet, which says how they got onto the ice.</summary>
    private bool _onTools;
    private IceWallEnd? _wallBefore;

    /// <summary>How long the player has stood still under the seracs, been in the dark, and stood still
    /// on their front points, nothing holding them.</summary>
    private double _still;
    private double _dark;
    private double _stance;

    /// <summary>How long the player has had a sprain nobody has wrapped, and what a partner who lies hurt
    /// needs of them now (#241).</summary>
    private double _sprained;
    private CasualtyStage? _casualty;

    /// <summary>Whether the player has been told to wait their turn at a ladder (#256).</summary>
    private bool _waited;

    public Coach(ICoachStorage? storage)
    {
        try
        {
            _done = [.. Kept(storage)];
            _storage = storage;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Keep the coach running without replacing progress it couldn't read.
            _done = [];
        }
    }

    /// <summary>Whether a tip is a warning, said whenever it matters, and not one of the tutorial's.</summary>
    public static bool IsWarning(CoachTip tip) => Warnings.Contains(tip);

    /// <summary>A tip's name in content/coach.json ("serac-crack").</summary>
    public static string Name(CoachTip tip) => Readouts.Word(tip);

    /// <summary>Whether a tutorial tip has been learnt, in the game's folder.</summary>
    public bool Learnt(CoachTip tip) => _done.Contains(tip);

    /// <summary>The tip shown now, or none.</summary>
    public CoachTip? Shown => _shown;

    // Pemba's voice follows the original warning transitions. Only the card and its
    // pointer stay on the repair while he steps back to help.
    internal CoachTip? CardTip => _keepRepair ? CoachTip.LadderBroken : _shown;

    /// <summary>The changeover the card shows now, or none (#247): its anchor and its steps.</summary>
    public Changeover? Changeover => _shown is CoachTip.Anchor or CoachTip.RopeEnd ? _change : null;

    /// <summary>The tip to show after <paramref name="seconds"/> more of the climb, or none.</summary>
    public CoachTip? Tip(ICoachWorld world, double seconds)
    {
        _shownFor += seconds;
        _assisted = world.Assisted;
        var view = world.Player();
        if (view.Dead)
        {
            _shown = null;
            _keepRepair = false;
            return null;
        }
        var along = world.Along();
        _start ??= along;
        // Watch learns and drops a completed changeover. Check the displayed one while we still know its ropes.
        var finishedFirstLadderChange = !_assisted && _shown == CoachTip.Anchor
            && _change is { From: "approach", Next: "block" } anchor && anchor.Over(view);
        Watch(world, view, along, seconds);
        CoachTip? wanted = null;
        foreach (var tip in Order)
        {
            if (Wants(tip, world, view, along))
            {
                wanted = tip;
                break;
            }
        }
        // The approach rope can stop the player before the first ladder card expires.
        // A changeover can outlast the reach of its anchor, so check the clip available now.
        var firstLadderChange = _shown == CoachTip.LadderUp && wanted == CoachTip.Anchor
            && !_assisted && view is { OnTrail: true, Ladder: null or "block" }
            && _change is { From: "approach", Next: "block" } change
            && (view.First == change.From || view.Second == change.From)
            && change.Away(view.X, view.Y) <= NearAnchor && world.RopeWithin() == change.Next;
        // A tip for a control the body has taken over is no longer actionable.
        var held = _shown is { } shown
            && !(_assisted && BodyDoes.Contains(shown))
            && wanted != _shown
            && _shownFor < LeastSeconds
            && !firstLadderChange && !finishedFirstLadderChange
            && !(wanted is { } warning && Warnings.Contains(warning));
        // Keep an existing repair cue only if it still wins without this particular pass.
        // During the warning's dwell the normal selection already gives us that answer.
        _keepRepair = held
            ? _keepRepair && wanted == CoachTip.LadderBroken
            : wanted == CoachTip.Passing && CardTip == CoachTip.LadderBroken
                && world is CoachedClimb climb && climb.ReturningToRepair()
                && Order.FirstOrDefault(t => t != CoachTip.Passing && Wants(t, world, view, along)) == CoachTip.LadderBroken;
        if (held)
        {
            return _shown;
        }
        if (wanted != _shown)
        {
            _shown = wanted;
            _shownFor = 0;
        }
        if (wanted is CoachTip.Seracs && _shown is CoachTip.Seracs)
        {
            Learn(CoachTip.Seracs);
        }
        return _shown;
    }

    /// <summary>What the player did since the last frame: each tutorial tip whose job is done is learnt.</summary>
    private void Watch(ICoachWorld world, ClimberView view, double along, double seconds)
    {
        if (Math.Abs(along - (_start ?? along)) >= Walked)
        {
            Learn(CoachTip.Walk);
        }
        // Clipped in is both cowstails on a rope: the clip's tip stays for the second (#233).
        if (view.First is not null && view.Second is not null)
        {
            Learn(CoachTip.Clip);
        }
        Follow(world, view);
        if (view.Ladder is { } ladder)
        {
            var kind = KindOf(world, ladder);
            Learn(kind switch { Way.Across => CoachTip.Crossing, Way.Up => CoachTip.LadderUp, _ => CoachTip.LadderDown });
            // Told to wait their turn, and now on a ladder nobody else is on: done (#256).
            if (_waited && world.OthersOn(ladder) == 0)
            {
                Learn(CoachTip.LadderWait);
            }
        }
        _waited |= _shown == CoachTip.LadderWait;
        if (view.OnIce)
        {
            // Onto the ice from its lip, they've stepped down onto it; from anywhere else, climbed it.
            Learn(_wallBefore is IceWallEnd.Lip or IceWallEnd.Rope ? CoachTip.IceDown : CoachTip.IceWall);
        }
        if (view.Lowering)
        {
            Learn(CoachTip.Rappel);
        }
        if (!view.OnIce && !view.Lowering)
        {
            _wallBefore = world.IceWall();
        }
        // Off the ice on their feet, not in a fall: they've climbed it.
        if (_onTools && !view.OnIce && !view.Falling)
        {
            Learn(CoachTip.OnIce);
        }
        _onTools = view.OnIce;
        var iceNow = OnBlueIce(world, along);
        if (_onIce && !iceNow)
        {
            Learn(CoachTip.Ice);
        }
        _onIce = iceNow;
        var underSeracs = InZone(world, along, HazardKind.Serac);
        _still = underSeracs && !view.Moving && !view.Falling ? _still + seconds : 0;
        _dark = world.InTheDark() ? _dark + seconds : 0;
        var hard = view.StillChance > 0 && view.Ladder is null && !view.Falling;
        _stance = hard ? _stance + seconds : 0;
        var sprain = view.Injuries.Any(injury => injury.Kind == InjuryKind.Sprain && !injury.Splinted);
        _sprained = sprain ? _sprained + seconds : 0;
        _casualty = view.Down || view.CarriedBy is not null ? null : world.Casualty();
    }

    /// <summary>Whether a tip is wanted where the player is now.</summary>
    private bool Wants(CoachTip tip, ICoachWorld world, ClimberView view, double along)
    {
        if (Elsewhere.Contains(tip) || (_assisted && BodyDoes.Contains(tip)))
        {
            return false;
        }
        if (!Warnings.Contains(tip) && !Again.Contains(tip) && _done.Contains(tip))
        {
            return false;
        }
        var clipped = view.First is not null || view.Second is not null;
        var brokenLeg = view.Injuries.Any(injury => injury.Part == InjuryPart.Leg && injury.Kind != InjuryKind.Sprain);
        return tip switch
        {
            CoachTip.Carried => view.CarriedBy is not null,
            CoachTip.HauledUp => view.Hauled,
            CoachTip.BrokenLeg => view.Down && brokenLeg,
            CoachTip.BrokenArm => view.Down && !brokenLeg,
            CoachTip.Carrying => view.Carrying is not null,
            CoachTip.CasualtyAid => _casualty == CasualtyStage.Aid,
            CoachTip.CasualtyNoFirstAid => _casualty == CasualtyStage.NoFirstAid,
            CoachTip.CasualtyAnchor => _casualty == CasualtyStage.Anchor,
            CoachTip.CasualtyNoRescueKit => _casualty == CasualtyStage.NoRescueKit,
            CoachTip.CasualtyRopeDown => _casualty == CasualtyStage.RopeDown,
            CoachTip.CasualtyRopeUp => _casualty == CasualtyStage.RopeUp,
            CoachTip.CasualtyHaul => _casualty == CasualtyStage.Haul,
            CoachTip.CasualtyCarry => _casualty == CasualtyStage.Carry,
            CoachTip.Sprained => _sprained > 0 && _sprained < SprainSeconds && !view.Falling,
            CoachTip.Hanging => view.Hanging && view.First is not null && view.Gear.Jumar,
            CoachTip.HangingCarabiner => view.Hanging && view.First is null && view.Gear.Jumar,
            CoachTip.HangingNoJumar => view.Hanging && !view.Gear.Jumar,
            CoachTip.CrevasseFloor => !view.Falling && !view.OnIce && world.InADeadEnd(),
            CoachTip.PickPoor => view.OnIce && view.PickPoor,
            CoachTip.OnIce => view.OnIce,
            CoachTip.IceWall => !view.Falling && !view.OnIce && world.IceWall() == IceWallEnd.Foot,
            CoachTip.IceDown => !view.Falling && !view.OnIce && !view.Lowering && world.IceWall() == IceWallEnd.Lip,
            CoachTip.Rappel => !view.Falling && !view.OnIce && !view.Lowering && world.IceWall() == IceWallEnd.Rope,
            CoachTip.StoppedUnderSeracs => _still >= StoppedSeconds,
            CoachTip.Unclipped => !clipped && !view.Falling && world.RopeWithin() is not null && ByACrevasse(world, view, along),
            CoachTip.Careless => view.Moving
                && !view.Falling
                && view.SlipChance >= CarelessChance
                && (view.Ladder is not null || OnBlueIce(world, along)),
            CoachTip.CramponLoose => view.CramponLoose && !view.Refitting && !view.Falling,
            CoachTip.Lamp => world.InTheDark() && _dark < DarkSeconds,
            CoachTip.SeracCrack => !view.Falling && world.Warning() == HazardKind.Serac,
            CoachTip.LadderCreak => view.Ladder is { } creaking && world.Condition(creaking) == LadderCondition.Creaking,
            CoachTip.LadderTwist => view.Ladder is not null && !view.Falling && world.Jolt() == JoltKind.Twist,
            CoachTip.Gust => !view.Falling && world.Jolt() == JoltKind.Gust,
            CoachTip.Passing => !view.Falling && world.Passing(),
            CoachTip.LadderShared => view.Ladder is { } shared && !view.Falling && world.OthersOn(shared) > 0,
            CoachTip.LadderBounced => view.Ladder is not null && !view.Falling && view.StillChance > 0,
            CoachTip.LadderWait => !view.Falling && AtATakenLadder(world, view),
            CoachTip.FrontPoints => _stance >= StanceSeconds,
            CoachTip.Haul => !view.Falling && !view.Hauling && world.PartnerHangs(),
            CoachTip.LadderBroken => !view.Falling && ByABrokenLadder(world, view),
            CoachTip.Anchor => !view.Falling && _change is { Next: not null },
            CoachTip.RopeEnd => !view.Falling && _change is { Next: null },
            CoachTip.Clip => (view.First is null || view.Second is null) && !view.Falling && world.RopeWithin() is not null,
            CoachTip.Jumar => !view.Falling && view.HeldBack == HeldBack.Jumar,
            CoachTip.Crossing => AtLadder(world, view, Way.Across),
            CoachTip.LadderUp => AtLadder(world, view, Way.Up),
            CoachTip.LadderDown => AtLadder(world, view, Way.Down),
            CoachTip.Ice => world.Ice.Any(ice => along < ice.To && along >= ice.From - IceAhead),
            CoachTip.Seracs => InZone(world, along, HazardKind.Serac),
            CoachTip.Walk => Math.Abs(along - (_start ?? along)) < Walked,
            _ => false,
        };
    }

    /// <summary>The changeover the player is at (#247): kept while they're at its anchor until it's
    /// over, which learns it; a new one where the end of a rope they're on is within reach, unasked
    /// until the first is done, and wherever that rope holds them back past it.</summary>
    private void Follow(ICoachWorld world, ClimberView view)
    {
        var change = _change;
        if (change is not null && change.Over(view))
        {
            if (change.Next is not null)
            {
                Learn(CoachTip.Anchor);
            }
            _change = null;
        }
        else if (change is not null && (view.Falling || change.Away(view.X, view.Y) > Leave))
        {
            _change = null;
        }
        if (_change is not null || view.Falling)
        {
            return;
        }
        var stuck = view.HeldBack == HeldBack.Rope;
        if (stuck || !_done.Contains(CoachTip.Anchor))
        {
            _change = ChangeoverAt(world, view, stuck);
        }
    }

    /// <summary>The changeover due at the end, the way the player faces, of a rope they're on, within
    /// reach of it: onto the rope a clip takes there now, if it's not one of theirs; or, held back there
    /// (<paramref name="stuck"/>), onto one that shares the anchor, or off with no next rope in reach.</summary>
    private static Changeover? ChangeoverAt(ICoachWorld world, ClimberView view, bool stuck)
    {
        var within = world.RopeWithin();
        string?[] theirs = [view.Second, view.First];
        foreach (var id in theirs)
        {
            if (id is null)
            {
                continue;
            }
            var shape = world.Rope(id);
            if (shape.Count == 0)
            {
                continue;
            }
            var end = view.Facing > 0 ? shape[^1] : shape[0];
            if (Distance(end, view.X, view.Y) > NearAnchor)
            {
                continue;
            }
            var onto = within is not null && !theirs.Contains(within) ? within : null;
            if (onto is not null || stuck)
            {
                return new Changeover(end, id, onto ?? Sharing(world, id, end));
            }
        }
        return null;
    }

    /// <summary>The rope other than <paramref name="id"/> with an end at <paramref name="anchor"/>,
    /// sharing it, or none.</summary>
    private static string? Sharing(ICoachWorld world, string id, Point anchor)
    {
        bool At(Point point) => Distance(point, anchor.X, anchor.Y) < SameAnchor;
        return world.Ropes.FirstOrDefault(other =>
        {
            var shape = world.Rope(other);
            return other != id && shape.Count > 0 && (At(shape[0]) || At(shape[^1]));
        });
    }

    /// <summary>Whether the player stands at the end of a ladder of <paramref name="kind"/> they'd go
    /// onto: a crossing's either end, a wall's foot to go up it, and its top to go down.</summary>
    private static bool AtLadder(ICoachWorld world, ClimberView view, Way kind)
    {
        if (view.Ladder is not null || view.Falling)
        {
            return false;
        }
        return world.Ladders.Any(id =>
        {
            if (Ends(world, id) is not var (start, end) || KindOf(world, id) != kind)
            {
                return false;
            }
            bool Near(Point point) => Distance(point, view.X, view.Y) <= NearLadder;
            // A ladder's first point is the foot of one up a wall, the top of one down.
            return kind == Way.Across ? Near(start) || Near(end) : Near(start);
        });
    }

    /// <summary>Whether the player stands at either end of a ladder someone else is on (#256).</summary>
    private static bool AtATakenLadder(ICoachWorld world, ClimberView view)
    {
        if (view.Ladder is not null)
        {
            return false;
        }
        return world.Ladders.Any(id => world.OthersOn(id) > 0 && NearAnEnd(world, id, view, NearLadder));
    }

    /// <summary>Whether an unclipped climber is where a slip is a fall: on blue ice, or by a crevasse's ladder.</summary>
    private static bool ByACrevasse(ICoachWorld world, ClimberView view, double along)
    {
        if (OnBlueIce(world, along))
        {
            return true;
        }
        return world.Ladders.Any(id =>
            Ends(world, id) is not null
            && KindOf(world, id) == Way.Across
            && (view.Ladder == id || NearAnEnd(world, id, view, ByACrevasseWithin)));
    }

    /// <summary>Whether the player stands at an end of a ladder that's broken, to haul back up (#228).</summary>
    private static bool ByABrokenLadder(ICoachWorld world, ClimberView view) =>
        world.Ladders.Any(id => world.Condition(id) == LadderCondition.Broken && NearAnEnd(world, id, view, NearLadder));

    private static bool NearAnEnd(ICoachWorld world, string id, ClimberView view, double within)
    {
        var shape = world.Ladder(id);
        return (shape.Count > 0 && Distance(shape[0], view.X, view.Y) <= within)
            || (shape.Count > 1 && Distance(shape[1], view.X, view.Y) <= within);
    }

    private static bool OnBlueIce(ICoachWorld world, double along) => world.Ice.Any(ice => along >= ice.From && along <= ice.To);

    /// <summary>Whether <paramref name="along"/> is in a hazard zone of <paramref name="kind"/>.</summary>
    private static bool InZone(ICoachWorld world, double along, HazardKind kind) =>
        world.Zones.Any(zone => zone.Kind == kind && along >= zone.From && along <= zone.To);

    /// <summary>A ladder's two ends, as today's reads them: its first two points.</summary>
    private static (Point Start, Point End)? Ends(ICoachWorld world, string id)
    {
        var shape = world.Ladder(id);
        return shape.Count < 2 ? null : (shape[0], shape[1]);
    }

    /// <summary>A ladder across a crevasse, up a wall or down one.</summary>
    internal static Way KindOf(ICoachWorld world, string id)
    {
        if (Ends(world, id) is not var (start, end))
        {
            return Way.Across;
        }
        var rise = end.Y - start.Y;
        if (Math.Abs(rise) < Math.Abs(end.X - start.X))
        {
            return Way.Across;
        }
        return rise > 0 ? Way.Up : Way.Down;
    }

    internal static double Distance(Point point, double x, double y) =>
        Math.Sqrt((point.X - x) * (point.X - x) + (point.Y - y) * (point.Y - y));

    /// <summary>Learns a tutorial tip, in the game's folder too; nothing the body does for the player.</summary>
    private void Learn(CoachTip tip)
    {
        if (_done.Contains(tip) || (_assisted && BodyDoes.Contains(tip)))
        {
            return;
        }
        _done.Add(tip);
        try
        {
            _storage?.Store(JsonSerializer.Serialize(Order.Where(_done.Contains).Select(Name).ToArray()));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A folder that refuses to keep it teaches it again next time.
        }
    }

    /// <summary>The tips the game has kept as learnt.</summary>
    private static IEnumerable<CoachTip> Kept(ICoachStorage? storage)
    {
        string[]? kept;
        try
        {
            kept = JsonSerializer.Deserialize<string[]>(storage?.Load() ?? "[]");
        }
        catch (JsonException)
        {
            return [];
        }
        var names = Order.ToDictionary(Name);
        return (kept ?? []).Where(name => name is not null && names.ContainsKey(name)).Select(name => names[name]);
    }

    /// <summary>Which way a ladder goes: across a crevasse, up a wall, or down one.</summary>
    internal enum Way { Across, Up, Down }
}

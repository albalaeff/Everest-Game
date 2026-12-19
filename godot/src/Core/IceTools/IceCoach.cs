using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.IceTools;

/// <summary>What the coach's card says on a face of ice: how to start up it, how to go on up it, that a
/// pick bites poorly, or that it's climbed.</summary>
public enum IceCoachSay { Wall, OnIce, Poor, Topped }

/// <summary>The steps of a face climbed on the tools, as the coach's card ticks them: the first pick in,
/// the other tool in beside it, the feet up under them, over the lip.</summary>
public enum IceCoachStep { FirstPick, SecondPick, FeetUp, OverLip }

/// <summary>A step of the card, and whether it's done.</summary>
public readonly record struct IceCoachTick(IceCoachStep Step, bool Done);

/// <summary>The coach's card while the player climbs a face of ice by hand: what it says, and its steps.</summary>
public sealed record IceCoachCard(IceCoachSay Say, IReadOnlyList<IceCoachTick> Steps)
{
    public bool Equals(IceCoachCard? other) => other is not null && Say == other.Say && Steps.SequenceEqual(other.Steps);

    public override int GetHashCode() => HashCode.Combine(Say, Steps.Count);
}

/// <summary>What the coach does this frame: asks the player whether they climb the face ahead
/// themselves (the sheet, once, the frame it opens); whether the player's hands climb now rather than
/// the body (<c>Climb.OwnIce</c>), held while it asks so the body waits at the foot; and its card, if any.</summary>
public readonly record struct IceCoaching(bool Ask, bool Hold, IceCoachCard? Card);

/// <summary>What the axe card and the next key say. A missing key with an action means the mouse.
/// Only a swing uses a hand, the same one as the ring previews.</summary>
public readonly record struct IceCue(string Words, string? Action = null, string? Key = null)
{
    public static Hand Next(ClimberView view) => view.PickHands.Count == 0 ? Hand.Right
        : view.Gear.Tools < 2 ? view.PickHands[0]
        : view.PickHands[0] == Hand.Right ? Hand.Left : Hand.Right;

    public static IceCue At(ClimberView view, bool captured, bool atFoot, double pitch, Bite? bite, bool over)
    {
        if (!captured)
        {
            return new("ice.say.capture", "ice.capture");
        }
        if (!view.OnIce && !view.OnTrail)
        {
            return new("ice.say.trail");
        }
        if (!view.OnIce && !atFoot)
        {
            return new("ice.say.approach", "ice.approach", "W");
        }
        if (view.RisingOnPick)
        {
            return new("ice.say.loading");
        }
        if (bite is null)
        {
            return new("ice.say.aim", "ice.aim");
        }
        if (bite == Bite.Poor)
        {
            return new(view.PickPoor ? "ice.say.poor" : "ice.say.weak", "ice.aim");
        }
        if (!over && pitch < IceReach.LookSound)
        {
            return new("ice.say.higher", "ice.aim");
        }
        var key = Next(view) == Hand.Left ? "ice.left" : "ice.right";
        if (view.PickPoor)
        {
            return new("ice.say.retry", "ice.retry", key);
        }
        var say = over ? "ice.say.lip"
            : !view.OnIce ? "ice.say.wall"
            : view.Gear.Tools < 2 ? "ice.say.single" : "ice.say.on-ice";
        return new(say, view.OnIce ? "ice.replant" : "key.swing", key);
    }
}

/// <summary>
/// The coach of the ice tools (#456): while the body climbs for the player, it asks them at the foot of
/// each face of ice with no ladder, approached from below, whether they climb it themselves, the body
/// waiting at the foot till they answer; climbing it themselves, its card ticks the steps as they do
/// them, and once they're over the lip the body climbs on for them; back down off its foot, the face is
/// given up, and the body takes over. Climbing by hand the whole way (<c>--manual</c>), its card comes up
/// at every face without asking. Pure: it reads the slope physics.
/// </summary>
public sealed class IceCoach(SlopePhysics physics, string player)
{
    /// <summary>How far below a face's foot the player must have been, along the ground, for it to ask at
    /// the foot (not on the way back down to it); how near the foot it asks, the body walking on to it
    /// meanwhile; how far a face counts as at hand past its foot's line (the physics' own).</summary>
    public const double Approach = 1.5;
    public const double Near = 0.6;
    public const double AtFace = 0.3;

    /// <summary>How far back below the foot, off the ice, a face climbed by hand is given up;
    /// how far the feet must rise over the foot to count as up under the picks.</summary>
    public const double Away = 2.0;
    public const double Risen = 0.6;

    /// <summary>How long the card stays, every step ticked, once over the lip, in seconds.</summary>
    public const double Lingers = 2.5;

    private double? _armed;
    private FaceEnds? _asking;
    private FaceEnds? _own;
    private bool _first;
    private bool _second;
    private bool _feet;
    private bool _topped;
    private double _since;

    /// <summary>The face it asks about now, if any.</summary>
    public FaceEnds? Asking => _asking;

    /// <summary>The face the player climbs by hand, if any.</summary>
    public FaceEnds? Own => _own;

    /// <summary>The coach's frame, <paramref name="seconds"/> after the last: <paramref name="assisted"/>,
    /// whether the body climbs for the player, who's asked; otherwise every face is theirs.</summary>
    public IceCoaching Frame(double seconds, bool assisted)
    {
        var view = physics.Climber(player);
        if (view.Dead)
        {
            _asking = null;
            _own = null;
            _armed = null;
            return default;
        }
        var along = physics.Along(player);
        var ahead = Ahead(along);
        if (ahead is not null && along < ahead.Foot - Approach)
        {
            _armed = ahead.Foot;
        }
        if (_asking is not null)
        {
            return new IceCoaching(false, true, null);
        }
        var standing = !view.OnIce && !view.Falling && view.Ladder is null && !view.Lowering;
        if (assisted && _own is null && ahead is not null && _armed == ahead.Foot && standing && view.OnTrail
            && along >= ahead.Foot - Near && along <= ahead.Foot + AtFace)
        {
            _asking = ahead;
            _armed = null;
            return new IceCoaching(true, true, null);
        }
        if (!assisted && _own is null && (view.OnIce || physics.IceWall(player) == IceWallEnd.Foot)
            && physics.Face(along) is { } at && at.Foot < at.Top)
        {
            Begin(at);
        }
        if (_own is not { } own)
        {
            return default;
        }
        if (view.Ladder is not null || view.Lowering || view.Down || (_topped && view.Falling)
            || (!view.OnIce && !view.Falling && (along < own.Foot - Away || along > own.Top + Away)))
        {
            // Give up the wall when the player retreats or moves on to another obstacle.
            _own = null;
            return default;
        }
        if (!_topped)
        {
            if (!view.OnIce && along < own.Top)
            {
                // A slip or a retreat cleared the picks. Start the next attempt afresh.
                _first = _second = _feet = false;
            }
            if (view.Falling || view.HeldBack is not null)
            {
                // Keep manual controls, but let the existing rope coach explain the catch,
                // locked jumar or anchor changeover rather than asking for another swing.
                return new IceCoaching(false, assisted, null);
            }
            _first |= view.Picks.Count >= 1;
            _second |= view.Picks.Count >= 2;
            _feet |= view.OnIce && view.Y - physics.Terrain.Point(own.Foot).Y >= Risen;
            if (!view.OnIce && along >= own.Top)
            {
                _topped = true;
                _since = 0;
            }
        }
        else
        {
            _since += seconds;
            if (_since >= Lingers)
            {
                _own = null;
                return default;
            }
        }
        var say = _topped ? IceCoachSay.Topped
            : view.OnIce && view.PickPoor ? IceCoachSay.Poor
            : view.OnIce ? IceCoachSay.OnIce
            : IceCoachSay.Wall;
        var steps = new List<IceCoachTick> { new(IceCoachStep.FirstPick, _topped || _first) };
        if (view.Gear.Tools >= 2)
        {
            steps.Add(new(IceCoachStep.SecondPick, _topped || _second));
        }
        steps.Add(new(IceCoachStep.FeetUp, _topped || _feet));
        steps.Add(new(IceCoachStep.OverLip, _topped));
        return new IceCoaching(false, assisted && !_topped, new IceCoachCard(say, steps));
    }

    /// <summary>The player's answer at the foot: they climb the face themselves, or the body does.</summary>
    public void Answer(bool myself)
    {
        if (_asking is not { } face)
        {
            return;
        }
        _asking = null;
        if (myself)
        {
            Begin(face);
        }
    }

    /// <summary>The face climbed by hand handed back to the body, partway up it.</summary>
    public void HandBack() => _own = null;

    /// <summary>The first face of ice with no ladder up the route from <paramref name="along"/>, its foot
    /// at hand or further on.</summary>
    private FaceEnds? Ahead(double along) =>
        physics.BareFaces.Where(face => face.Foot < face.Top && face.Foot >= along - AtFace).OrderBy(face => face.Foot).FirstOrDefault();

    private void Begin(FaceEnds face)
    {
        _own = face;
        _first = false;
        _second = false;
        _feet = false;
        _topped = false;
        _since = 0;
    }
}

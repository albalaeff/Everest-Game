using System.Collections.Generic;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Coach;

/// <summary>What a rescuer does next for a partner who lies hurt and can't walk (#241), as the coach
/// says it: first aid by them, with a first-aid kit or none; where they lie in a crevasse, the anchor
/// at its edge, with a rescue kit or none, down the rope to them, back up it and the haul; and, once
/// they can be moved, onto the rescuer's back.</summary>
public enum CasualtyStage { Aid, NoFirstAid, Anchor, NoRescueKit, RopeDown, RopeUp, Haul, Carry }

/// <summary>
/// What the coach reads of the climb (today's `CoachWorld`): the player's climber, the route's ropes,
/// ladders, blue ice and hazards, and whether the player is in the dark; and whether the body climbs
/// for the player now (the Godot game's assisted climb), which keeps the tips about what it does quiet.
/// </summary>
public interface ICoachWorld
{
    ClimberView Player();

    /// <summary>Whether the body climbs for the player now: the clips, the jumar, the changeovers, the
    /// ladders and the ice are its, and the coach says nothing of them.</summary>
    bool Assisted { get; }

    /// <summary>Whether the player's headlamp has died before first light (#196).</summary>
    bool InTheDark();

    /// <summary>The hazard going over where the player stands, a crack or a roar, or none (#209).</summary>
    HazardKind? Warning();

    /// <summary>The jolt on its way to the player, a gust or their lashed ladder twisting, or none (#197).</summary>
    JoltKind? Jolt();

    /// <summary>Whether someone is coming past the player on their rope (#197).</summary>
    bool Passing();

    /// <summary>Whether a ladder is whole, creaking or broken (#209).</summary>
    LadderCondition Condition(string ladder);

    /// <summary>Whether someone else hangs on the rope (#209), for the player to pull out.</summary>
    bool PartnerHangs();

    /// <summary>How many climbers besides the player are on a ladder now, on their feet (#256).</summary>
    int OthersOn(string ladder);

    /// <summary>What the player does next for a partner who lies hurt and can't walk, or none while
    /// nobody does, or while someone else carries them (#241).</summary>
    CasualtyStage? Casualty();

    /// <summary>How far along the ground the player is.</summary>
    double Along();

    /// <summary>The wall of ice with no ladder the player stands at: at its foot, to climb on their
    /// tools; at its lip, to climb down, or to lower themselves down the fixed rope that runs down it;
    /// or none.</summary>
    IceWallEnd? IceWall();

    /// <summary>Whether the player is on ground nobody walks out of: a ledge down a crevasse, or its foot.</summary>
    bool InADeadEnd();

    /// <summary>The rope a clip of the player's would take now, or none.</summary>
    string? RopeWithin();

    IReadOnlyList<string> Ropes { get; }

    IReadOnlyList<Point> Rope(string id);

    IReadOnlyList<string> Ladders { get; }

    IReadOnlyList<Point> Ladder(string id);

    IReadOnlyList<Stretch> Ice { get; }

    IReadOnlyList<HazardZone> Zones { get; }
}

/// <summary>What the coach's pointer reads of the climb besides (today's `PointerWorld`): the ice the
/// player is at and where their next pick bites well, and the edge a partner comes up at.</summary>
public interface IPointerWorld : ICoachWorld
{
    /// <summary>The face of ice the player stands at, hangs on or climbs: its foot and its top, or none.</summary>
    (Point Foot, Point Top)? IceFace();

    /// <summary>Where the next pick bites well on that face, going up, or none.</summary>
    Point? PickSpot();

    /// <summary>Where a partner who hangs on the rope comes back onto their feet: the place to stand
    /// at, an edge, or the foot of a step of ice (#305); or none.</summary>
    Point? LiftPoint();
}

/// <summary>Where the coach keeps what's been learnt: the game's own folder, or none.</summary>
public interface ICoachStorage
{
    string? Load();

    void Store(string kept);
}

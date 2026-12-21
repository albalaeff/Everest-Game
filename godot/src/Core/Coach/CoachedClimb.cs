using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Agents;
using Everest.Content;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Coach;

/// <summary>
/// The climb as the coach reads it (#192, today's src/page/coached-climb.ts), from the C# core, which it
/// only reads: the player's climber and the route's ropes, ladders, blue ice and hazard zones, the
/// player's lamp (#196), the jolts on their way to them (#197); as the pointer reads it (#233), the face
/// of ice the player is at, where their next pick bites well, as a careful climber's footwork has it, and
/// the edge a hanging partner comes up at; what a partner who lies hurt needs of the player next, as a
/// rescuer goes about it (#241); and whether the body climbs for the player now.
/// </summary>
public sealed class CoachedClimb(
    SlopePhysics physics,
    ObjectiveHazards hazards,
    ILamps lamps,
    string player,
    Jolts? jolts,
    double safeBelow,
    Func<bool> assisted,
    (Sherpa Guide, Section Route)? team = null) : IPointerWorld
{
    /// <summary>How near behind the player, along the ground, someone coming past them on their rope is
    /// said to be passing them: a few steps.</summary>
    private const double PassingWithin = 3;

    public ClimberView Player() => physics.Climber(player);

    public bool Assisted => assisted();

    public bool InTheDark() => lamps.InTheDark(player);

    public HazardKind? Warning() => hazards.WarningAt(physics.Along(player));

    public JoltKind? Jolt() => jolts?.ComingTo(player);

    public bool Passing() => physics.PasserOf(player, PassingWithin) is not null;

    // PasserOf also sees Pemba's steps back towards the lip. In Raising he stops there to
    // take the haul. Keep the warning if anyone else could be passing or his target is unclear.
    internal bool ReturningToRepair()
    {
        const string wide = "wide-crevasse";
        if (!Assisted || team is not { } solo || solo.Guide.View is not { Doing: SherpaDoing.Raising } guide
            || physics.Climbers.Count != 2 || physics.PasserOf(player, PassingWithin) != guide.Climber)
        {
            return false;
        }
        if (Player() is not { OnTrail: true, Walking: Direction.Stop, First: wide, Second: wide }
            || !Ladders.Where(id => Condition(id) == LadderCondition.Broken).SequenceEqual([wide]))
        {
            return false;
        }
        // Only the first step onto the far bank. Further along he could actually walk past us.
        var ladder = solo.Route.Layout.Ladders.FirstOrDefault(l => l.Id == wide);
        var step = solo.Route.Settings.FastestWalk * SimulationClock.StepSeconds;
        return ladder is not null && Along() >= ladder.To && Along() <= ladder.To + step && physics.Along(guide.Climber) > Along();
    }

    public LadderCondition Condition(string ladder) => physics.LadderCondition(ladder);

    public bool PartnerHangs() => physics.Climbers.Any(id => id != player && physics.Climber(id).Hanging);

    public int OthersOn(string ladder) => physics.Climbers.Count(id =>
    {
        if (id == player)
        {
            return false;
        }
        var other = physics.Climber(id);
        return other.Ladder == ladder && !other.Falling && !other.Dead;
    });

    public CasualtyStage? Casualty()
    {
        var me = physics.Climber(player);
        var hurt = physics.Climbers.FirstOrDefault(id => id != player && physics.Climber(id).Down && physics.Along(id) > safeBelow);
        if (hurt is null || me.Down || me.CarriedBy is not null)
        {
            return null;
        }
        var treated = physics.AidDue(hurt) is null;
        var aid = me.Gear.FirstAid == true ? CasualtyStage.Aid : CasualtyStage.NoFirstAid;
        var mine = physics.Along(player);
        if (me.OnLine is not null || (physics.DeadEnd(mine) && !me.Falling))
        {
            // Down the rope beside them, or on it: the first aid, then back up.
            return treated ? CasualtyStage.RopeUp : me.OnLine is not null ? CasualtyStage.RopeDown : aid;
        }
        var spots = physics.AnchorSpots(hurt);
        var hauled = physics.Climber(hurt).Hauled;
        if (spots.Count == 0 && !hauled)
        {
            return treated ? CasualtyStage.Carry : aid;
        }
        var thrown = physics.Lines.Any(line => line.Built >= 1 && spots.Contains(line.Top));
        if (!thrown && !hauled)
        {
            return me.Gear.RescueKit == true ? CasualtyStage.Anchor : CasualtyStage.NoRescueKit;
        }
        return treated ? CasualtyStage.Haul : me.Gear.FirstAid == true ? CasualtyStage.RopeDown : CasualtyStage.NoFirstAid;
    }

    public double Along() => physics.Along(player);

    public IceWallEnd? IceWall() => physics.IceWall(player);

    public bool InADeadEnd()
    {
        var view = physics.Climber(player);
        return !view.Falling && view.Ladder is null && physics.DeadEnd(physics.Along(player));
    }

    public string? RopeWithin() => physics.RopeWithin(player);

    public IReadOnlyList<string> Ropes => physics.Ropes;

    public IReadOnlyList<Point> Rope(string id) => physics.Rope(id);

    public IReadOnlyList<string> Ladders => physics.Ladders;

    public IReadOnlyList<Point> Ladder(string id) => physics.Ladder(id);

    public IReadOnlyList<Stretch> Ice => physics.Ice;

    public IReadOnlyList<HazardZone> Zones => hazards.Zones;

    public (Point Foot, Point Top)? IceFace()
    {
        if (physics.Face(physics.Along(player)) is not { } face)
        {
            return null;
        }
        return (physics.Terrain.Point(face.Foot), physics.Terrain.Point(face.Top));
    }

    public Point? PickSpot()
    {
        var view = physics.Climber(player);
        if (physics.Face(physics.Along(player)) is not { } face || view.Dead)
        {
            return null;
        }
        return Footwork.PickUp(physics, face, view.Y);
    }

    public Point? LiftPoint()
    {
        foreach (var id in physics.Climbers)
        {
            if (id != player && physics.LiftPoint(id) is { } edge)
            {
                return edge;
            }
        }
        return null;
    }
}

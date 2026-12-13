using Everest.Simulation;

namespace Everest.Agents;

/// <summary>How far, in metres: a near end, where something starts, and a far one, where it stops.</summary>
public sealed record SherpaReach(double Near, double Far);

/// <summary>The Sherpa's numbers (docs/conventions.md → Data, not literals): the knowledge base's
/// <c>technique.sherpa-*</c> records, and the haul's reach.</summary>
/// <param name="Lead">How far ahead of the first of his clients he walks, in metres: he walks on when
/// they come nearer than <c>Near</c>, and waits once he's <c>Far</c> ahead.</param>
/// <param name="Wait">How far the last of them may fall behind him before he waits, in metres.</param>
/// <param name="Behind">How far behind one who went ahead of him he follows, in metres: closing up
/// once they're <c>Far</c> ahead, standing once they're nearer than <c>Near</c>.</param>
/// <param name="Rest">The mountain's seconds he rests with a client he went to pull off the rope.</param>
/// <param name="Pass">The mountain's seconds a client he follows stands still before he goes past
/// them on the rope to lead again (#197).</param>
/// <param name="Reach">How near the point a hanging climber is hauled up to he has to stand: the
/// haul's reach.</param>
/// <param name="Aid">How near a casualty he kneels to treat them or take them on his back: the
/// rescue's reach (#241).</param>
public sealed record SherpaSettings(
    SherpaReach Lead,
    double Wait,
    SherpaReach Behind,
    double Rest,
    double Pass,
    double Reach,
    double Aid);

/// <summary>What the Sherpa is doing now, for his voice.</summary>
public enum SherpaDoing
{
    /// <summary>Standing for his clients: before they set off, or for the last of them.</summary>
    Waiting,

    /// <summary>Walking ahead of them.</summary>
    Leading,

    /// <summary>Behind a client who went ahead of him.</summary>
    Following,

    /// <summary>Going past a client who went ahead of him and stood still, to lead again (#197).</summary>
    Passing,

    /// <summary>At a ladder's far end, holding its line taut for a client to cross.</summary>
    Holding,

    /// <summary>Going to a client who hangs on the rope, or hauling them out.</summary>
    Rescuing,

    /// <summary>Going to a client who lies hurt (#241): along the route to them, or to the edge over them,
    /// down his rescue line and back up it.</summary>
    Reaching,

    /// <summary>Building the anchor of a rescue line at the edge over a client who lies in a crevasse.</summary>
    Anchoring,

    /// <summary>Kneeling by a client who lies hurt, at first aid: the tourniquet, the splint, the wrap.</summary>
    Treating,

    /// <summary>At his rescue line's anchor, hauling a client up it.</summary>
    HaulingOut,

    /// <summary>Taking a client who can't walk onto his back, and carrying them down the route.</summary>
    Carrying,

    /// <summary>In Base Camp with a client he carried down: the evacuation is over.</summary>
    Evacuated,

    /// <summary>At the lip of a ladder that broke and fell into its crevasse, holding its rope to haul it
    /// back up with a client, or on his way there (#228).</summary>
    Raising,

    /// <summary>Sitting with a client he went to pull out, on safe ground.</summary>
    Resting,

    /// <summary>Backing off out from under a hazard that's going.</summary>
    Retreating,

    /// <summary>In the camp the section ends at.</summary>
    Arrived,
}

/// <summary>The Sherpa as his voice and the picture see him.</summary>
/// <param name="Client">The client he's with: the one he waits for, holds the line for, hauls or rests
/// with; none while he leads or follows.</param>
/// <param name="Ladder">The ladder whose line he holds, or none.</param>
/// <param name="RestLeft">The mountain's seconds of his rest still to go, once it has begun; none
/// otherwise.</param>
public sealed record SherpaView(
    string Climber,
    SherpaDoing Doing,
    string? Client,
    string? Ladder,
    double? RestLeft);

/// <summary>A stretch along the ground, from one length to another, in metres: a camp's.</summary>
public sealed record SherpaStretch(double From, double To);

/// <summary>A Sherpa as a scenario starts him: his climber, the clients he guides, and the stretch of the
/// camp the section ends at. Plain data, so that saves keep it so.</summary>
/// <param name="Base">The stretch of the camp the section sets off from, where he carries a client who
/// can't walk (#241): missing from the saves of builds before it, the ground's start.</param>
public sealed record SherpaStart(
    string Climber,
    IReadOnlyList<string> Clients,
    SherpaStretch Arrival,
    SherpaStretch? Base = null);

/// <summary>The ground the Sherpa reads the hazards of: the section's zones, the training events staged
/// on it and the warnings going (<see cref="ObjectiveHazards"/>, through <see cref="SherpaHazards"/>).</summary>
public interface ISherpaHazards
{
    IReadOnlyList<HazardZone> Zones { get; }

    IReadOnlyList<HazardEvent> Events { get; }

    IReadOnlyList<Warning> Warnings { get; }
}

/// <summary>The mountain's clock as far as he uses it: the seconds since the expedition began
/// (<see cref="MountainClock"/>, through <see cref="SherpaClock"/>).</summary>
public interface ISherpaClock
{
    double Elapsed { get; }
}

/// <summary>The objective hazards as the Sherpa reads them. TypeScript hands him the hazards by their
/// shape; C# wants a class to say it fits, and the core can't name the agents above it
/// (docs/conventions.md → Modules), so this says it for them: it reads them live, each time he asks.</summary>
public sealed class SherpaHazards(ObjectiveHazards hazards) : ISherpaHazards
{
    public IReadOnlyList<HazardZone> Zones => hazards.Zones;

    public IReadOnlyList<HazardEvent> Events => hazards.Events;

    public IReadOnlyList<Warning> Warnings => hazards.Warnings;
}

/// <summary>The mountain's clock as the Sherpa reads it, live, as <see cref="SherpaHazards"/> reads the
/// hazards.</summary>
public sealed class SherpaClock(MountainClock clock) : ISherpaClock
{
    public double Elapsed => clock.Elapsed;
}

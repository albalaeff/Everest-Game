using Everest.Agents;
using Everest.Content;
using Everest.Physics;

namespace Everest.Core.Climb;

/// <summary>Match the travel of both bodies to their metre-based steps. The core's route
/// and clock compress differently, so using the full surplus speed runs through several
/// prints a second. See docs/khumbu-pace.md for measurements on the actual route.</summary>
public static class KhumbuPace
{
    public static readonly TravelPace Normal = new(Ground: 1.1, Across: 0.7, Upright: 0.35, Ice: 0.28, Excess: 0.2);

    public static void Apply(ExpeditionRules rules, string? sherpa)
    {
        // Leave Pemba's emergency approach, retreat, hauling and evacuation alone.
        rules.Physics.Travel = id => id == Section.Player || (id == sherpa &&
            rules.Sherpa.View.Doing is SherpaDoing.Leading or SherpaDoing.Following or SherpaDoing.Passing
                or SherpaDoing.Waiting or SherpaDoing.Holding or SherpaDoing.Arrived)
            ? Normal : null;
    }
}

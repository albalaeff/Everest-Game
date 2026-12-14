using Everest.Content;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;
using Everest.Tests.Climb;
using Everest.Tests.Level;

namespace Everest.Tests.Hazards;

/// <summary>The Icefall as the hazards' picture stands on it (#315): the climb's rules with the
/// training events, the trail the climb places the climbers along, the drawn ground's heights, and
/// the stretches the ladders carry the trail over.</summary>
internal static class HazardsPlace
{
    private static readonly Lazy<(Mountain Mountain, ExpeditionRules Rules)> Started = new(() =>
    {
        var mountain = new Mountain(TestIcefall.Knowledge);
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(7, training: true, alone: true), rules.All);
        return (mountain, rules);
    });

    public static Mountain Mountain => Started.Value.Mountain;

    public static ExpeditionRules Rules => Started.Value.Rules;

    public static SlopePhysics Physics => Rules.Physics;

    public static ObjectiveHazards Hazards => Rules.Hazards;

    public static Trail Trail { get; } = new(Physics.Terrain.Points[^1].X);

    public static Func<double, double, double> Height => TodaysIcefall.Place.Ground.Drawn.HeightAt;

    public static IReadOnlyList<(double From, double To)> Crossed =>
        [.. Mountain.Route.Layout.Ladders.Select(ladder => (ladder.From, ladder.To))];
}

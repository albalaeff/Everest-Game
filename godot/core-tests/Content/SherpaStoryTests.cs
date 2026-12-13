using Everest.Agents;
using Everest.Content.Testing;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What a crossing of the Icefall alone, by a walker careful or not, guided by Pemba on the
/// game's rules and numbers, showed of him, step by step: who was ahead, what he did, where he stood
/// still under the seracs, and how the player's falls ended (<c>sherpa.story.test.ts</c>).</summary>
internal sealed record Guided(
    Mountain Mountain,
    ExpeditionRules Rules,
    bool Arrived,
    double Ahead,
    IReadOnlySet<string> Held,
    IReadOnlySet<SherpaDoing> Doing,
    int LongestStill)
{
    private const double Hour = 3600;

    /// <summary>Longer than any crossing the sources give: a walker still short of Camp 1 after it is
    /// lost.</summary>
    private const double LongestHours = 8;

    public const string Sherpa = "pemba";

    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    public static Guided Crossing(double seed, bool careful, bool training)
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(seed, null, null, training, null, true);
        var expedition = Expedition.Start(scenario, rules.All);
        var crossing = new Crossing(expedition, rules.Physics, Section.Player, RouteWay.Up, careful);
        var (physics, sherpa, hazards, clock) = (rules.Physics, rules.Sherpa, rules.Hazards, rules.Clock);
        var end = mountain.Route.Destination.From;
        var seracs = hazards.Zones.Where(zone => zone.Kind == HazardKind.Serac).ToList();
        var held = new HashSet<string>(StringComparer.Ordinal);
        var doing = new HashSet<SherpaDoing>();
        var steps = 0;
        var ahead = 0;
        var still = 0;
        var longestStill = 0;
        while (physics.Along(Section.Player) < end && clock.Elapsed < LongestHours * Hour)
        {
            crossing.Step();
            steps += 1;
            var view = sherpa.View;
            var pemba = physics.Climber(Sherpa);
            var along = physics.Along(Sherpa);
            if (along > physics.Along(Section.Player))
            {
                ahead += 1;
            }
            if (view.Ladder is not null)
            {
                held.Add(view.Ladder);
            }
            doing.Add(view.Doing);
            var under = seracs.Any(zone => along >= zone.From && along <= zone.To);
            still = under && !pemba.Moving && !pemba.Falling && view.Doing != SherpaDoing.Holding ? still + 1 : 0;
            longestStill = Math.Max(longestStill, still);
        }
        return new Guided(
            mountain,
            rules,
            physics.Along(Section.Player) >= end,
            (double)ahead / steps,
            held,
            doing,
            longestStill);
    }
}

/// <summary>Pemba guides the player through the Khumbu Icefall (#212), as <c>sherpa.story.test.ts</c>
/// says.</summary>
public class PembaGuidesThePlayerThroughTheKhumbuIcefallTests
{
    private const string Sherpa = Guided.Sherpa;

    [Fact]
    public void LeadsACarefulPlayerAllTheWayToCamp1FirstAcrossEveryLadderHoldingItsLineFromTheFarEndAndNeverWaitsUnderTheSeracs()
    {
        // A seed with no slip of the player's to wait out (#278): on seed 2 they slip just above the
        // crux's step of ice, since the cowstails go across at the walls' ladders and the seed draws
        // otherwise (#305), and on seed 3 at the foot of the first step.
        var (mountain, rules, arrived, ahead, held, _, longestStill) = Guided.Crossing(12, true, false);
        var pemba = rules.Physics.Climber(Sherpa);

        Assert.True(arrived);
        Assert.True(ahead > 0.9);
        Assert.Equal(rules.Physics.Ladders.Order(StringComparer.Ordinal), held.Order(StringComparer.Ordinal));
        // The longest he stood still under the seracs was a changeover of his cowstails at an anchor: two
        // clips at his technique's pace (#197), and a step for each unclip.
        var technique = mountain.Route.Layout.Climbers.FirstOrDefault(climber => climber.Id == Sherpa)?.Technique ?? 1;
        var clip = mountain.Route.Settings.Clip / technique * SimulationClock.StepsPerSecond;
        Assert.True(longestStill <= 2 * Math.Ceiling(clip) + 5);
        Assert.False(pemba.Dead);
        Assert.True(pemba.Falls.All(fall => fall.Held != false));
        Assert.True(rules.Physics.Along(Sherpa) >= mountain.Route.Destination.From);
    }

    [Fact]
    public void PullsThePlayerOutWhenTheLadderStagedToBreakGivesWayUnderThemNearHisEndAndSitsWithThemOnSafeGround()
    {
        var (_, rules, arrived, _, _, doing, _) = Guided.Crossing(1, false, true);
        var player = rules.Physics.Climber(Section.Player);
        var broke = player.Falls.FirstOrDefault(fall => fall.Broke == true);

        Assert.NotNull(broke);
        Assert.True(broke.Held);
        Assert.True(broke.Pulled);
        Assert.Superset(new HashSet<SherpaDoing> { SherpaDoing.Holding, SherpaDoing.Rescuing, SherpaDoing.Resting }, doing.ToHashSet());
        Assert.True(arrived);
        Assert.False(rules.Physics.Climber(Sherpa).Dead);
    }
}

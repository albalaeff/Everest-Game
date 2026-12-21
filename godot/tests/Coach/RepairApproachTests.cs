using Everest.Agents;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Coaching;

public class RepairApproachTests
{
    private const string Player = Section.Player;
    private static readonly Texts Said = TextFile.Parse(Repository.Text("content/coach.json")).In(Language.English);
    private static readonly Texts Hud = TextFile.Parse(Repository.Text("content/hud.json")).In(Language.English);

    [Fact]
    public void The_repair_card_and_mark_stay_as_Pemba_returns_and_takes_the_haul()
    {
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        var expedition = Expedition.Start(ClimbChoices.StandIn(mountain, 1), rules.All);
        var physics = rules.Physics;
        var guide = rules.Sherpa.View.Climber;
        var feet = new Footwork(physics, Player);
        var pair = new RopeTeam(physics, Player, guide);
        var world = new CoachedClimb(physics, rules.Hazards, rules.Lamps, Player, rules.Jolts,
            mountain.Route.Base?.To ?? 0, () => true, (rules.Sherpa, mountain.Route));
        var coach = new Coach(null);
        var returning = false;
        for (var step = 0; step < 150 * SimulationClock.StepsPerSecond; step++)
        {
            expedition.Advance(feet.Actions(pair.HoldsBack(RouteWay.Up) ? null : RouteWay.Up));
            var tip = coach.Tip(world, SimulationClock.StepSeconds);
            if (rules.Sherpa.View.Doing == SherpaDoing.Raising && physics.PasserOf(Player, 3) == guide)
            {
                returning = true;
                Assert.Equal(LadderCondition.Broken, physics.LadderCondition("wide-crevasse"));
                Assert.Equal(CoachTip.Passing, tip); // Pemba's voice still sees the transition.
            }
            if (!returning)
            {
                continue;
            }
            Assert.Equal(CoachTip.LadderBroken, CoachCard.Of(coach, world, Said, Hud)?.Tip);
            Assert.Contains("F", Assert.Single(CoachCard.Marks(coach, world, Said)).Words);
            Assert.True(physics.Along(guide) > physics.Along(Player));
            if (tip == CoachTip.LadderBroken)
            {
                Assert.True(physics.Climber(guide).HaulHeld);
                Assert.False(physics.Climber(Player).Hauling);
                return;
            }
        }
        Assert.Fail("Never saw Pemba approach and take the haul");
    }

    [Fact]
    public void A_teammate_walking_past_on_the_approach_rope_still_gets_the_warning()
    {
        const string other = "teammate";
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        var expedition = Expedition.Start(mountain.Scenario(1), rules.All);
        var physics = rules.Physics;
        var feet = new Footwork(physics, Player);
        var theirs = new Footwork(physics, other);
        var world = new CoachedClimb(physics, rules.Hazards, rules.Lamps, Player, rules.Jolts,
            mountain.Route.Base?.To ?? 0, () => true, (rules.Sherpa, mountain.Route));
        var coach = new Coach(null);
        int? warnedAt = null;
        for (var step = 0; step < 30 * SimulationClock.StepsPerSecond; step++)
        {
            var stopped = physics.Along(Player) >= 24;
            expedition.Advance([.. feet.Actions(stopped ? null : RouteWay.Up), .. theirs.Actions(stopped ? RouteWay.Up : null)]);
            var tip = coach.Tip(world, SimulationClock.StepSeconds);
            var card = CoachCard.Of(coach, world, Said, Hud);
            Assert.Equal(tip, card?.Tip);
            if (physics.PasserOf(Player, 3) == other)
            {
                warnedAt ??= step;
                Assert.Equal(CoachTip.Passing, card?.Tip);
                Assert.Empty(CoachCard.Marks(coach, world, Said));
            }
            if (warnedAt is { } first)
            {
                if ((step - first) * SimulationClock.StepSeconds < Coach.LeastSeconds)
                {
                    Assert.Equal(CoachTip.Passing, card?.Tip);
                }
                else if (physics.Along(other) > physics.Along(Player))
                {
                    return;
                }
            }
        }
        Assert.Fail("Never saw the teammate pass");
    }
}

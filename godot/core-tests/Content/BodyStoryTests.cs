using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>
/// The body on the mountain (#22), as <c>body.story.test.ts</c> says: the knowledge base's numbers set
/// how far each climber's strides go, so the pace they choose shows on the slope, and in how they feel.
/// Nobody sees a number for their condition but the oximeter's. On the flat, both walk as fast as their
/// footing lets them (#150): the faster pace tells once the way goes up, its first 13 m from 20 m along.
/// </summary>
public class TheBodyOnTheMountainTheFasterPaceGetsAheadAndTiresFirstTests
{
    /// <summary>The mountain's minutes it lasts: to the first slope at the fastest walk, and a few metres
    /// up it, as far at any <c>time.compression</c>, since the climber goes as much faster as the
    /// clock.</summary>
    private const double Minutes = 12;

    private const string Teammate = "teammate";

    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    [Fact]
    public void TakesThePlayerAtTheFasterPacePastTheirSteadyTeammateOutOfBreathAndTired()
    {
        // Both set off a little short of tired, from the climb before.
        var fatigue = Knowledge.Number("body.tired") - 0.01;
        var icefall = SectionData.Icefall;
        var bodies = icefall.Bodies.Select(body => body with { Fatigue = fatigue }).ToList();
        var mountain = new Mountain(Knowledge, new Section(Knowledge, icefall with { Bodies = bodies }));
        var rules = mountain.Rules();
        var expedition = Expedition.Start(mountain.Scenario(2026), rules.All);
        IReadOnlyList<GameAction> setOff =
        [
            new Pace(Section.Player, Gait.Faster),
            new Walk(Section.Player, Direction.Right),
            new Walk(Teammate, Direction.Right),
        ];

        var steps = Minutes * 60 * SimulationClock.StepsPerSecond / Knowledge.Number("time.compression");
        expedition.Advance(setOff);
        for (var step = 1; step < steps; step += 1)
        {
            expedition.Advance();
        }

        var (physics, body) = (rules.Physics, rules.Body);
        Assert.True(physics.Climber(Section.Player).X > physics.Climber(Teammate).X);
        var player = body.Climber(Section.Player);
        Assert.Equal(Tiredness.Tired, player.Tiredness);
        Assert.Equal([Symptom.OutOfBreath], player.Symptoms);
        Assert.Equal(Gait.Faster, player.Pace);
        var teammate = body.Climber(Teammate);
        Assert.Equal(Tiredness.Fresh, teammate.Tiredness);
        Assert.Empty(teammate.Symptoms);
        Assert.Equal(Gait.Steady, teammate.Pace);
    }
}

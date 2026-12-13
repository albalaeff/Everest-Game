using System.Text.Json;
using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;
using static Everest.Physics.Testing.Climb;

namespace Everest.Physics.Tests;

/// <summary>
/// Jolts on the ground (#197): a gust across the slope slips whoever stands where a slip can
/// happen, on blue ice here, and their rope holds them; one on the snow of the flat keeps their
/// feet. A lashed ladder's twist slips whoever is on it, and spares one beside it.
/// </summary>
public class AGustAcrossTheSlopeAndALashedLadderTwistingTests
{
    /// <summary>Every step someone is on a jolt's stretch one is on its way, a mountain second off,
    /// two steps, and it slips whoever a slip can happen to.</summary>
    private static readonly JoltSettings Certain = new(
        new Dictionary<JoltKind, JoltOdds>
        {
            [JoltKind.Gust] = new(Rate: 1e9, Warmth: 1, Snow: 1, Wind: 1, Warning: 1, Slip: TestMountain.Sure),
            [JoltKind.Twist] = new(Rate: 1e9, Warmth: 1, Snow: 1, Wind: 1, Warning: 1, Slip: TestMountain.Sure),
        },
        new WarmthHours(From: 6, Peak: 14, Until: 20),
        new SunShares(Cloud: 1, Snow: 1));

    /// <summary>The physics and the jolts on the mountain's clock, the jolts before the physics, as
    /// the game runs them: a gust or a twist slips a climber in the step it comes.</summary>
    private sealed class Jolted
    {
        public Jolted(SlopeLayout layout, IReadOnlyList<JoltZone> zones)
        {
            Jolts = new Jolts(Certain, Clock, Physics);
            var scenario = new Scenario(
                1,
                [.. layout.Climbers.Select(climber => climber.Id)],
                new Dictionary<string, JsonElement>
                {
                    [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", "03:00")),
                    [Jolts.RuleName] = Jolts.StartState(new JoltStart(HazardWeather.Clear, zones)),
                    [SlopePhysics.RuleName] = SlopePhysics.StartState(layout),
                });
            Expedition = Expedition.Start(scenario, [Clock, Jolts, Physics]);
        }

        public MountainClock Clock { get; } = new(10);

        public SlopePhysics Physics { get; } = new(TestMountain.Calm);

        public Jolts Jolts { get; }

        public Expedition Expedition { get; }

        public void Play(int steps, IReadOnlyList<GameAction>? actions = null)
        {
            Expedition.Advance(actions ?? []);
            for (var step = 1; step < steps; step += 1)
            {
                Expedition.Advance();
            }
        }
    }

    [Fact]
    public void SlipsTheClimbersOnTheIceTheClippedOneOntoTheRopeAndTheOtherDownTheSlopeAndSparesOneOnTheSnow()
    {
        var rope = new RopeLayout("fixed", 50, 70, 21);
        var layout = TestMountain.Slope.Layout(
            [new ClimberLayout("anna", 60), new ClimberLayout("ben", 62), new ClimberLayout("cleo", 20)],
            [rope],
            [],
            null,
            [new Stretch(40, 105)]);
        var jolted = new Jolted(layout, [new JoltZone("wind", JoltKind.Gust, 0, 200)]);
        jolted.Play(1, [Clip("anna", Cowstail.Second)]);
        jolted.Play(5 * SimulationClock.StepsPerSecond);
        var physics = jolted.Physics;

        var anna = physics.Climber("anna");
        Assert.True(anna.Hanging || anna.Falls.ElementAtOrDefault(0)?.Held == true);
        Assert.True(physics.Along("ben") < 55);
        Assert.False(physics.Climber("ben").Falls.ElementAtOrDefault(0)?.Held ?? false);
        var cleo = physics.Climber("cleo");
        Assert.False(cleo.Falling);
        Assert.Empty(cleo.Falls);
        Assert.Equal(["anna", "ben"], jolted.Jolts.Came[0].Slipped);
    }

    [Fact]
    public void SlipsWhoeverIsOnALashedLadderAsItTwistsAndSparesOneAtItsEnd()
    {
        var layout = new SlopeLayout(
            [new(0, 0), new(20, 0), new(20, -30), new(28, -30), new(28, 0), new(60, 0)],
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot),
            [new RopeLayout("fixed", 16, 92, 17)],
            [new LadderLayout("long", 20, 88)],
            [new ClimberLayout("anna", 20), new ClimberLayout("ben", 17)]);
        var jolted = new Jolted(layout, [new JoltZone("lashed", JoltKind.Twist, 20, 88)]);
        jolted.Play(1, [Clip("anna", Cowstail.Second), Walk("anna", Direction.Right)]);
        jolted.Play(3 * SimulationClock.StepsPerSecond);
        var physics = jolted.Physics;

        Assert.True(physics.Climber("anna").Falling || physics.Climber("anna").Falls.Count > 0);
        Assert.False(physics.Climber("anna").Dead);
        var ben = physics.Climber("ben");
        Assert.False(ben.Falling);
        Assert.Empty(ben.Falls);
    }
}

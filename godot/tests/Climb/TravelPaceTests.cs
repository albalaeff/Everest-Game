using Everest.Agents;
using Everest.Content;
using Everest.Core.Climb;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

public class TravelPaceTests
{
    private const string Player = Section.Player;
    private const string Pemba = "pemba";

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.5, 0.5)]
    [InlineData(0.931, 0.931)]
    [InlineData(1.1, 1.1)]
    [InlineData(1.35, 1.225)]
    [InlineData(2.08, 1.59)]
    [InlineData(3.19, 2.145)]
    [InlineData(4.2, 2.65)]
    public void WalkingKeepsHalfOnlyAboveTheReference(double speed, double expected)
    {
        Assert.Equal(expected, KhumbuPace.Normal.Walking(speed), 10);
    }

    [Theory]
    [InlineData("block")]
    [InlineData("first-crevasse")]
    [InlineData("ice")]
    public void LaddersAndIceMatchTheOriginalTravelFromTheSameEntry(string kind)
    {
        var control = new TestIcefall(alone: true);
        var walker = new TestIcefall(alone: true);
        var start = kind switch
        {
            "block" => 32,
            "first-crevasse" => 39.5,
            _ => control.Physics.BareFaces[0].Foot - 1
        };
        bool OnTarget(TestIcefall a) => kind == "ice" ? a.Physics.Climber(Player).OnIce : a.Physics.Climber(Player).Ladder == kind;
        var footwork = new Footwork(control.Physics, Player);
        control.Physics.Stand(Player, start, true);
        walker.Physics.Stand(Player, start, true);
        void AdvanceBoth()
        {
            var actions = footwork.Actions(RouteWay.Up);
            control.Expedition.Advance(actions);
            walker.Expedition.Advance(actions);
        }
        // Enable the travel policy only once both bodies are on the same rung or face.
        for (var i = 0; i < 250 && !OnTarget(control); i++) AdvanceBoth();
        Assert.True(OnTarget(control) && OnTarget(walker));
        KhumbuPace.Apply(walker.Rules, null);
        var moved = 0;
        for (var i = 0; i < 300 && moved < 10 && OnTarget(control); i++)
        {
            var previous = control.Physics.Climber(Player);
            var position = (previous.X, previous.Y);
            AdvanceBoth();
            var a = control.Physics.Climber(Player);
            var b = walker.Physics.Climber(Player);
            Assert.Equal((a.X, a.Y, a.Ladder, a.OnIce), (b.X, b.Y, b.Ladder, b.OnIce));
            Assert.False(a.Falling);
            if ((a.X, a.Y) != position) moved++;
        }
        Assert.Equal(10, moved);
    }

    [Fact]
    public void BothClimbersTakeShorterStepsOnTheSameClockAndAnOldSaveResumes()
    {
        var original = new TestIcefall(alone: true);
        var saved = original.Expedition.Save();
        var rules = original.Mountain.Rules();
        KhumbuPace.Apply(rules, Pemba);
        var resumed = Expedition.Resume(saved, rules.All);
        var starts = new[] { Player, Pemba }.ToDictionary(id => id, original.Physics.Along);
        for (var i = 0; i < 22; i++)
        {
            GameAction[] actions = [new Walk(Player, Direction.Right)];
            original.Expedition.Advance(actions);
            resumed.Advance(actions);
        }
        foreach (var (id, from) in starts)
        {
            var distance = rules.Physics.Along(id) - from;
            Assert.True(distance > 0 && distance < original.Physics.Along(id) - from, $"{id} moved {distance} against {original.Physics.Along(id) - from}");
        }
        Assert.Equal(original.Rules.Clock.Elapsed, rules.Clock.Elapsed);
        Assert.Equal(original.Expedition.Step, resumed.Step);
    }

    [Fact]
    public void SlipOnTheLineAndReturnToTheFeetUseTheSamePhysics()
    {
        static List<(double X, double Y, bool Hanging)> Trace(bool tuned)
        {
            var a = new TestIcefall();
            // Enter on the same footwork before changing the pace. Drop from the same
            // rung on both runs, with the same clips, inputs and random state.
            a.Physics.Stand(Player, 39.5, true);
            var feet = new Footwork(a.Physics, Player);
            var drawn = new DrawnAlong(a.Physics, a.Mountain.Route.Layout.Ladders);
            for (var i = 0; i < 120 && drawn.Of(Player) < 52; i++)
            {
                a.Expedition.Advance(feet.Actions(RouteWay.Up));
            }
            Assert.Equal("first-crevasse", a.Physics.Climber(Player).Ladder);
            a.Physics.Upset(Player, a.Expedition.Step);
            if (tuned)
            {
                KhumbuPace.Apply(a.Rules, null);
            }
            var positions = new List<(double, double, bool)>();
            for (var i = 0; i < 200; i++)
            {
                a.Expedition.Advance([new Walk(Player, i < 10 ? Direction.Stop : Direction.Up), new Jumar(Player, true)]);
                var view = a.Physics.Climber(Player);
                positions.Add((view.X, view.Y, view.Hanging));
                if (!view.Falling)
                {
                    Assert.False(view.Dead);
                    Assert.True(Assert.Single(view.Falls).Held);
                    return positions;
                }
            }
            throw new InvalidOperationException("The climber did not recover.");
        }
        var original = Trace(false);
        Assert.True(original.Count > 10);
        Assert.Contains(original, sample => sample.Hanging);
        Assert.Equal(original, Trace(true));
    }

    [Theory]
    [InlineData(HazardWeather.Clear, 22, false)]
    [InlineData(HazardWeather.Snow, 22, false)]
    [InlineData(HazardWeather.Clear, 390, true)]
    [InlineData(HazardWeather.Snow, 390, true)]
    public void DeepSnowStillTakesTheSameShareOfTheStep(HazardWeather weather, double at, bool fasterThanWalk)
    {
        var a = new TestIcefall(alone: true);
        a.Rules.Weather.Hold(weather);
        a.Physics.Stand(Player, at, false);
        a.Expedition.Advance([new Across(Player, 1, 3)]);
        for (var i = 0; i < 80; i++)
        {
            a.Expedition.Advance();
        }
        var from = a.Physics.Along(Player);
        var side = a.Physics.Climber(Player).Side;
        Assert.Equal(3, side, 6);
        var snow = a.Physics.Snowpack.Pace(from, side);
        Assert.InRange(snow, 0.01, 0.999);
        var rules = a.Mountain.Rules();
        KhumbuPace.Apply(rules, Pemba);
        var tuned = Expedition.Resume(a.Expedition.Save(), rules.All);
        GameAction[] walk = [new Walk(Player, Direction.Right)];
        a.Expedition.Advance(walk);
        tuned.Advance(walk);
        var speed = (a.Physics.Along(Player) - from) / SimulationClock.StepSeconds;
        var actual = (rules.Physics.Along(Player) - from) / SimulationClock.StepSeconds;
        Assert.True(actual > 0);
        Assert.Equal(fasterThanWalk, speed / snow > KhumbuPace.Normal.Ground);
        Assert.Equal(fasterThanWalk, actual < speed - 1e-6);
        Assert.Equal(KhumbuPace.Normal.Walking(speed / snow) * snow, actual, 7);
    }

    [Fact]
    public void ManualGaitsRemainDistinctOnTheApproach()
    {
        static double WalkAt(Gait pace)
        {
            var a = new TestIcefall();
            KhumbuPace.Apply(a.Rules, null);
            a.Physics.Stand(Player, 21, false);
            var from = a.Physics.Along(Player);
            a.Expedition.Advance([new Pace(Player, pace), new Walk(Player, Direction.Right)]);
            return a.Physics.Along(Player) - from;
        }
        var steady = WalkAt(Gait.Steady);
        Assert.InRange(WalkAt(Gait.RestStep), 1e-6, steady - 1e-6);
        Assert.True(WalkAt(Gait.Faster) > steady);
    }
}

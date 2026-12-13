using Everest.Agents;
using Everest.Content;
using Everest.Core.Climb;
using Everest.Physics;
using Everest.Saves;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The god mode's powers over the climb alone (#245): today's `god-mode.test.ts`.</summary>
public class GodModeTests
{
    private const string Player = Section.Player;
    private const double Hour = 3600;

    private static readonly Mountain Mountain = new(TestIcefall.Knowledge);

    /// <summary>The saves as a test sees them: each as it came.</summary>
    private sealed class MemoryStore : IExpeditionStore
    {
        public List<ExpeditionSave> Stored { get; } = [];

        public ExpeditionSave? Load() => Stored.Count == 0 ? null : Stored[^1];

        public void Store(ExpeditionSave save) => Stored.Add(save);
    }

    /// <summary>A new climb alone on the Icefall with its Sherpa, and the god mode over it.</summary>
    private sealed class AClimb
    {
        public AClimb(double seed = 7, double sherpaAhead = 0)
        {
            Rules = Mountain.Rules();
            var scenario = Mountain.Scenario(seed, training: true, alone: true);
            Expedition = Expedition.Start(scenario, Rules.All);
            Game = new SoloClimb(Expedition, Queue, Store, Player);
            Sherpa = scenario.Npcs?[0] ?? "";
            God = new GodMode(Game, Rules, Mountain.Route, Player, scenario.Npcs?[0], seed) { SherpaAhead = sherpaAhead };
        }

        public ExpeditionRules Rules { get; }

        public Expedition Expedition { get; }

        public MemoryStore Store { get; } = new();

        public ActionQueue Queue { get; } = new();

        public SoloClimb Game { get; }

        public string Sherpa { get; }

        public GodMode God { get; }

        public SlopePhysics Physics => Rules.Physics;

        /// <summary>Plays <paramref name="seconds"/> of the climb alone, the player standing.</summary>
        public void Play(int seconds)
        {
            for (var second = 0; second < seconds; second++)
            {
                Game.Advance(1);
            }
        }
    }

    private static double AlongOf(GodMode god, string id) =>
        god.Places.FirstOrDefault(place => place.Id == id)?.Along ?? double.NaN;

    [Fact]
    public void ListsTheRoutesCampsPartsLaddersStepsOfIceHazardsStretchesAndTheSeedsTrainingEachWhereAClimberStandsThere()
    {
        var a = new AClimb();
        var ids = a.God.Places.Select(place => place.Id).ToList();
        var staged = Mountain.Route.Staged(7);

        Assert.Contains("camp:base-camp", ids);
        Assert.Contains("camp:camp-1", ids);
        Assert.Contains("part:maze", ids);
        Assert.Equal(664.5, AlongOf(a.God, "camp:camp-1"));
        Assert.Equal(384.25, AlongOf(a.God, "part:football-field"));
        Assert.Equal(318.75, AlongOf(a.God, "ladder:big-crevasse"));
        Assert.Equal(421.625, AlongOf(a.God, "hazard:hanging-glacier"));
        Assert.Equal(16, ids.Count(id => id.StartsWith("ladder:", StringComparison.Ordinal)));
        Assert.Equal(["face:popcorn", "face:maze", "face:upper-icefall"], ids.Where(id => id.StartsWith("face:", StringComparison.Ordinal)));
        Assert.Equal((staged.Collapse?.From ?? 0) - (staged.Collapse?.Lead ?? 0) - 1, AlongOf(a.God, "training:serac-collapse"), 9);
        Assert.Contains($"training:{staged.Ladder?.Id}", ids);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.God.Teleport("camp:summit"));
    }

    [Fact]
    public void PutsThePlayerOnTheirFeetAtAPlaceClippedToTheRopeTherePembaBesideThemAndSavesTheClimb()
    {
        var a = new AClimb();

        var along = a.God.Teleport("ladder:big-crevasse");
        var player = a.Physics.Climber(Player);

        Assert.Equal(318.75, along);
        Assert.Equal(318.75, a.Physics.Along(Player));
        Assert.False(player.Dead);
        Assert.False(player.Falling);
        Assert.Null(player.Ladder);
        Assert.NotNull(player.First);
        Assert.Equal(player.First, player.Second);
        Assert.Equal(318.75, a.Physics.Along(a.Sherpa));
        Assert.Equal(SherpaDoing.Waiting, a.Rules.Sherpa.View.Doing);
        Assert.Null(a.Rules.Sherpa.View.Client);
        Assert.NotEmpty(a.Store.Stored);
    }

    [Fact]
    public void PutsPembaHisLeadAheadOfThePlayerAcrossALadderOrAtopAStepOfIceItFallsIn()
    {
        var a = new AClimb(sherpaAhead: 3);
        var crevasse = Mountain.Route.Layout.Ladders.First(ladder => ladder.Id == "big-crevasse");
        var face = a.Physics.BareFaces[0];

        a.God.Teleport(22);
        Assert.Equal(25, a.Physics.Along(a.Sherpa), 9);

        a.God.Teleport("ladder:big-crevasse");
        Assert.Equal(318.75, a.Physics.Along(Player));
        Assert.Equal(crevasse.To, a.Physics.Along(a.Sherpa), 9);

        a.God.Teleport(face.Foot - 1);
        Assert.Equal(face.Top, a.Physics.Along(a.Sherpa), 9);
        Assert.False(a.Physics.Climber(a.Sherpa).Dead);
    }

    [Fact]
    public void TellsThePictureEachTimeItPutsThePlayerSomewhereAndNotWhenItPutsPemba()
    {
        var a = new AClimb();
        var put = new List<double>();
        a.God.Put += put.Add;

        a.God.Teleport("ladder:big-crevasse");
        a.God.Teleport(22);
        a.God.Teleport(120, a.Sherpa);

        Assert.Equal([318.75, 22], put);
    }

    [Fact]
    public void StandsThemAtALaddersNearerEndWhenSentUnderItsSpanAtAStepOfIcesFootOrTopAndAtTheGroundsEndsPastThem()
    {
        var a = new AClimb();
        var face = a.Physics.BareFaces[0];

        Assert.Equal(319.75, a.God.Teleport(330));
        Assert.Equal(379.5, a.God.Teleport(375));
        Assert.Equal(face.Foot, a.God.Teleport(face.Foot + 0.1));
        Assert.Equal(face.Top, a.God.Teleport(face.Top - 0.1));
        Assert.Equal(0, a.God.Teleport(-5));
        Assert.Equal(a.Physics.Terrain.Length, a.God.Teleport(10_000));
    }

    [Fact]
    public void SendsPembaAloneWhereHesAskedAndHeTakesTheClimbAfreshFromThere()
    {
        var a = new AClimb();
        a.God.Teleport(66);

        a.God.Teleport(505, a.Sherpa);

        Assert.Equal(505, a.Physics.Along(a.Sherpa));
        Assert.Equal(66, a.Physics.Along(Player));
    }

    [Fact]
    public void PutsThePlayerOnTheGroundNearestAPointOfTheSlope()
    {
        var a = new AClimb();
        var point = a.Physics.Terrain.Point(250);

        var along = a.God.TeleportTo(new Point(point.X, point.Y + 0.5));

        Assert.True(Math.Abs(along - 250) < 0.5, $"{along}");
        Assert.Equal(along, a.Physics.Along(Player));
    }

    [Fact]
    public void GoesOnFromTheClimbItSavedThePlayerWhereItPutThem()
    {
        var a = new AClimb();
        a.God.Teleport("camp:camp-1");
        var rules = Mountain.Rules();

        var resumed = SoloClimb.Resume(a.Store.Load(), rules.All);

        Assert.NotNull(resumed);
        Assert.Equal(664.5, rules.Physics.Along(Player));
    }

    [Fact]
    public void SetsTheClockOnToTheNextTimeOfDayAskedAndNeverBackAnHourGoneByIsTomorrows()
    {
        var a = new AClimb();

        a.God.Hour("13:00");
        var afternoon = (a.Rules.Clock.Day, a.Rules.Clock.TimeOfDay);
        a.God.Hour("04:30");

        Assert.Equal((0, 13 * Hour), afternoon);
        Assert.Equal(1, a.Rules.Clock.Day);
        Assert.Equal(4.5 * Hour, a.Rules.Clock.TimeOfDay);
        Assert.Equal("04:30", MountainClock.Text(a.Rules.Clock.TimeOfDay));
        Assert.Equal("04:30", a.God.State.Time);
    }

    [Fact]
    public void SetsTheWeatherForTheHazardsAndTheJoltsAlike()
    {
        var a = new AClimb();

        a.God.Weather(ClimbWeather.Snow);

        Assert.Equal(HazardWeather.Snow, a.Rules.Hazards.Weather);
        Assert.Equal("snow", a.Store.Load()!.Rules["jolts"].GetProperty("weather").GetString());
        Assert.Equal(ClimbWeather.Snow, a.God.State.Weather);
        a.God.Weather(ClimbWeather.Drawn);
        Assert.Equal(ClimbWeather.Drawn, a.God.State.Weather);
    }

    [Fact]
    public void CalmsTheMountainNoGustComesOnTheOpenGroundFromThenOnAndNoneCanBeStaged()
    {
        // Twenty minutes of play on the Popcorn in a wind, twelve hours of the mountain's.
        AClimb Windy(bool calmed)
        {
            var climb = new AClimb();
            climb.God.Teleport(250);
            climb.God.Weather(ClimbWeather.Wind);
            if (calmed)
            {
                climb.God.Calm();
            }
            climb.God.Speed(20);
            climb.Play(60);
            return climb;
        }
        var a = Windy(true);

        Assert.NotEmpty(Windy(false).Rules.Jolts.Came);
        Assert.Empty(a.Rules.Jolts.Came);
        Assert.False(a.God.Jolt(JoltKind.Gust));
        Assert.Equal(0, a.Store.Load()!.Rules["jolts"].GetProperty("zones").GetArrayLength());
    }

    [Fact]
    public void RunsTheClimbAsManyTimesFasterAsItsTold()
    {
        var a = new AClimb();

        a.God.Speed(20);
        a.Game.Advance(0.25);

        Assert.Equal(100, a.Game.Step);
        Assert.Equal(20, a.God.State.Speed);
    }

    [Fact]
    public void StagesASeracCollapseOverThePlayerItCracksAtOnceAndComesDownOnThemUnlessTheyGetClear()
    {
        var a = new AClimb();
        a.God.Teleport(390);

        var collapse = a.God.Serac();
        a.Game.Advance(0.05);
        var cracking = a.Rules.Hazards.Warnings.Select(warning => warning.Zone).ToList();
        a.Play(10);

        Assert.Equal("god-serac-1", collapse.Id);
        Assert.Equal(HazardKind.Serac, collapse.Kind);
        Assert.Equal([Player], collapse.Trainees);
        Assert.True(collapse.From < 390);
        Assert.True(collapse.To > 390);
        Assert.Equal(["god-serac-1"], cracking);
        var strike = Assert.Single(a.Rules.Hazards.Strikes);
        Assert.Equal("god-serac-1", strike.Zone);
        Assert.Equal([Player], strike.Climbers);
        Assert.True(strike.Training);
        Assert.Equal("god-serac-2", a.God.Serac().Id);
    }

    [Fact]
    public void StagesTheNextLadderAheadLongEnoughToBreakOrTheOneItNamesOrNonePastTheLast()
    {
        var a = new AClimb();
        a.God.Teleport("ladder:big-crevasse");

        Assert.Equal("big-crevasse", a.God.Ladder());
        Assert.Equal(LadderCondition.Whole, a.Physics.LadderCondition("big-crevasse"));
        Assert.Equal("block", a.God.Ladder("block"));
        a.God.Teleport("part:western-cwm");
        Assert.Null(a.God.Ladder());
    }

    [Fact]
    public void BringsAGustOntoThePlayerAndATwistAtTheLashedLadderTheyreAt()
    {
        var a = new AClimb();
        a.God.Teleport(66);

        var gust = a.God.Jolt(JoltKind.Gust);
        var twist = a.God.Jolt(JoltKind.Twist);
        a.God.Teleport("ladder:wide-crevasse");
        a.God.Teleport(202);

        Assert.True(gust);
        Assert.False(twist);
        Assert.True(a.God.Jolt(JoltKind.Twist));
        Assert.Equal([JoltKind.Gust, JoltKind.Twist], a.Rules.Jolts.Warnings.Select(warning => warning.Kind));
    }

    [Fact]
    public void SlipsThePlayerWhereTheyStandTheirRopeHoldsThem()
    {
        var a = new AClimb();
        a.God.Teleport(66);

        a.God.Slip();
        a.Play(5);

        var fall = Assert.Single(a.Physics.Climber(Player).Falls);
        Assert.True(fall.Held);
    }

    [Fact]
    public void StandsAnImmortalPlayerUpAgainWhereTheirBodyComesToRestTheFallKeptAndLeavesAMortalOneDead()
    {
        var a = new AClimb();
        a.God.Teleport(390);
        a.Physics.Kill(Player, a.Game.Step);
        a.God.Update(0.05);
        var mortal = a.Physics.Climber(Player).Dead;

        a.God.Immortal = true;
        a.God.Update(0.05);
        var falling = a.Physics.Climber(Player);
        a.Play(3);
        a.God.Update(3);

        Assert.True(mortal);
        Assert.True(falling.Dead);
        Assert.True(falling.Falling);
        Assert.False(a.Physics.Climber(Player).Dead);
        Assert.False(a.Physics.Climber(Player).Falling);
        Assert.Single(a.Physics.Climber(Player).Falls);
        Assert.True(a.God.State.Immortal);
    }

    [Fact]
    public void StandsAnImmortalPlayerUpAfterAWhileStillFallingBeforeTheGameSaysTheyDied()
    {
        var a = new AClimb();
        a.God.Teleport(390);
        a.God.Immortal = true;
        a.Physics.Kill(Player, a.Game.Step);

        a.God.Update(1.9);
        var lying = a.Physics.Climber(Player).Dead;
        a.God.Update(0.2);

        Assert.True(lying);
        Assert.False(a.Physics.Climber(Player).Dead);
    }

    [Fact]
    public void BreaksThePlayersLegWhereTheyStandDownTakingNoStepAndTheirSherpaComesToThem()
    {
        var a = new AClimb();
        a.God.Teleport(250);
        a.God.Teleport(240, a.Sherpa);

        a.God.Injure();
        a.Queue.Send(new Walk(Player, Direction.Right));
        a.Play(6);

        var player = a.Physics.Climber(Player);
        Assert.True(player.Down);
        Assert.False(player.Dead);
        Assert.False(player.Moving);
        var injury = Assert.Single(player.Injuries);
        Assert.Equal((InjuryPart.Leg, InjuryKind.Fracture, false), (injury.Part, injury.Kind, injury.Splinted));
        Assert.Equal(250, a.Physics.Along(Player));
        Assert.Equal(Player, a.Rules.Sherpa.View.Client);
        Assert.True(a.Physics.Along(a.Sherpa) > 240);
    }

    [Fact]
    public void StagesTheInjuryAskedForOnTheClimberAskedFor()
    {
        var a = new AClimb();
        a.God.Teleport(250);

        a.God.Injure(InjuryPart.Arm, InjuryKind.OpenFracture, a.Sherpa);

        var injury = Assert.Single(a.Physics.Climber(a.Sherpa).Injuries);
        Assert.Equal((InjuryPart.Arm, InjuryKind.OpenFracture, false), (injury.Part, injury.Kind, injury.Tourniquet));
        Assert.True(a.Physics.Climber(a.Sherpa).Down);
        Assert.Empty(a.Physics.Climber(Player).Injuries);
    }

    [Fact]
    public void LaysThemWhereItsToldFirstOffTheRopeACrevassesFloorAsAFallWouldHave()
    {
        var a = new AClimb();
        const double floor = 52;

        a.God.Injure(who: Player, at: floor);

        var player = a.Physics.Climber(Player);
        Assert.Equal(floor, a.Physics.Along(Player));
        Assert.True(player.Down);
        Assert.Null(player.First);
        Assert.Null(player.Second);
        Assert.True(a.Physics.DeadEnd(floor));
    }

    [Fact]
    public void LeavesASherpaWhoLiesWithABoneBrokenWhereHeLiesWhenThePlayerGoesElsewhere()
    {
        var a = new AClimb();
        a.God.Injure(who: a.Sherpa, at: 52);

        a.God.Teleport(39.3);

        Assert.Equal(52, a.Physics.Along(a.Sherpa));
        Assert.Equal(39.3, a.Physics.Along(Player));
    }
}

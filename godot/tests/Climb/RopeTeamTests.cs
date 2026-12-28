using Everest.Agents;
using Everest.Core.Climb;
using Everest.Core.Debrief;
using Everest.Physics;
using Everest.Saves;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Climb;

/// <summary>The player keeping a rope team's spacing behind Pemba (#451): the core's line has no
/// bodies to bump, so without it the eyes walked into him.</summary>
public class RopeTeamTests
{
    private const string Player = "player";

    private sealed class NoStore : IExpeditionStore
    {
        public ExpeditionSave? Load() => null;

        public void Store(ExpeditionSave save)
        {
        }
    }

    private sealed class ATeam
    {
        public ATeam()
        {
            Sherpa = Icefall.Mountain.Scenario(1, training: false, alone: true).Npcs![0];
            Team = new RopeTeam(Icefall.Physics, Player, Sherpa);
        }

        public TestIcefall Icefall { get; } = new(alone: true);

        public string Sherpa { get; }

        public RopeTeam Team { get; }

        public SlopePhysics Physics => Icefall.Physics;

        public void Stand(double player, double sherpa)
        {
            Physics.Stand(Player, player, true);
            Physics.Stand(Sherpa, sherpa, true);
        }
    }

    [Fact]
    public void HoldsBackWhilePembaIsLessThanTheSpacingAheadTheWayTheyGo()
    {
        var a = new ATeam();
        a.Stand(20, 21.5);

        Assert.True(a.Team.HoldsBack(RouteWay.Up));
        Assert.False(a.Team.HoldsBack(RouteWay.Down));
        Assert.False(a.Team.HoldsBack(null));

        a.Stand(20, 20 + RopeTeam.Spacing + 0.1);
        Assert.False(a.Team.HoldsBack(RouteWay.Up));

        a.Stand(20, 18.5);
        Assert.True(a.Team.HoldsBack(RouteWay.Down));
        Assert.False(a.Team.HoldsBack(RouteWay.Up));
    }

    [Fact]
    public void OnceHeldBackGoesOnOnlyWhenPembaIsFurtherAheadSoTheyDontStopAndGoAtEachOfHisSteps()
    {
        var a = new ATeam();
        a.Stand(20, 21.5);
        Assert.True(a.Team.HoldsBack(RouteWay.Up));

        a.Stand(20, 20 + RopeTeam.Resume - 0.2);
        Assert.True(a.Team.HoldsBack(RouteWay.Up));

        a.Stand(20, 20 + RopeTeam.Resume + 0.05);
        Assert.False(a.Team.HoldsBack(RouteWay.Up));

        a.Stand(20, 20 + RopeTeam.Resume - 0.2);
        Assert.False(a.Team.HoldsBack(RouteWay.Up));
    }

    [Fact]
    public void HoldsBackLevelWithPembaWhoLeadsOnFromThereButNotOncePastHim()
    {
        var a = new ATeam();
        a.Stand(20, 20);
        Assert.True(a.Team.HoldsBack(RouteWay.Up));

        a.Stand(20, 19.8);
        Assert.True(a.Team.HoldsBack(RouteWay.Up));

        a.Stand(20, 19);
        Assert.False(a.Team.HoldsBack(RouteWay.Up));
    }

    [Fact]
    public void GoesOnToAPembaWhoLiesWithABoneBrokenAndWithNoSherpaNeverHoldsBack()
    {
        var a = new ATeam();
        a.Stand(20, 21);
        a.Physics.Injure(a.Sherpa, InjuryPart.Leg, InjuryKind.Fracture, 0);

        Assert.False(a.Team.HoldsBack(RouteWay.Up));
        Assert.False(new RopeTeam(a.Physics, Player, null).HoldsBack(RouteWay.Up));
    }

    [Fact]
    public void WaitsOffALadderPembaIsOnUntilHesOffIt()
    {
        var a = new ATeam();
        var layout = a.Icefall.Mountain.Route.Layout.Ladders.First(ladder => ladder.Id == a.Physics.Ladders[0]);
        var foot = layout.From;
        a.Stand(foot - 3, foot - 0.5);
        var feet = new Footwork(a.Physics, Player);
        // The player sets off a step, so Pemba leads, and then stands while he goes onto the ladder.
        a.Icefall.Expedition.Advance(feet.Actions(RouteWay.Up));
        for (var step = 0; step < 2000 && !(a.Physics.Climber(a.Sherpa).Ladder is not null && a.Physics.Along(a.Sherpa) - foot > RopeTeam.Spacing + 0.5); step++)
        {
            a.Icefall.Expedition.Advance(feet.Actions(null));
        }
        Assert.NotNull(a.Physics.Climber(a.Sherpa).Ladder);

        a.Physics.Stand(Player, foot - 1, true);

        Assert.True(a.Team.HoldsBack(RouteWay.Up), $"Pemba {a.Physics.Along(a.Sherpa)} m on the ladder from {foot} m");
        Assert.False(a.Team.HoldsBack(RouteWay.Down));
    }

    [Fact]
    public void PembaLeavesRoomForTheAssistedPlayerToEnterCamp1()
    {
        var a = new ATeam();
        a.Icefall.Rules.Sherpa.KeepLeadInCamp = true;
        var camp = a.Icefall.Mountain.Route.Destination;
        var end = new ClimbEnd(camp.From);
        var feet = new Footwork(a.Physics, Player);
        Ending? ending = null;
        bool? wasInCamp = null;
        (double Player, double Pemba)? entry = null;
        for (var step = 0; step < 400 * SimulationClock.StepsPerSecond && ending is null; step++)
        {
            a.Icefall.Expedition.Advance(feet.Actions(a.Team.HoldsBack(RouteWay.Up) ? null : RouteWay.Up));
            var player = a.Physics.Climber(Player);
            var page = a.Icefall.Rules.Logbook.Page(Player);
            var along = a.Physics.Along(Player);
            var inCamp = along >= camp.From;
            // Measure room at the first crossing, before the camp banner finishes.
            if (entry is null && wasInCamp == false && inCamp)
            {
                entry = (along, a.Physics.Along(a.Sherpa));
            }
            wasInCamp = inCamp;
            ending = end.Frame(SimulationClock.StepSeconds, player.Dead, player.Falling, along, page.Evacuated is not null);
        }

        var (playerAtEntry, pembaAtEntry) = entry ?? throw new InvalidOperationException(
            $"Player at {a.Physics.Along(Player)} m, Pemba at {a.Physics.Along(a.Sherpa)} m, Camp 1 from {camp.From} m");
        Assert.InRange(pembaAtEntry, playerAtEntry + RopeTeam.Spacing, camp.To);
        Assert.NotNull(a.Icefall.Rules.Logbook.Page(Player).Arrived);
        Assert.Equal(Ending.Arrived, ending);
    }

    [Fact]
    public void AnAssistedClimbNeverWalksIntoPembaNorPastHim()
    {
        var a = new ATeam();
        var climb = new SoloClimb(a.Icefall.Expedition, new ActionQueue(), new NoStore(), Player);
        var feet = new Footwork(a.Physics, Player);
        climb.Assist = () => feet.Actions(a.Team.HoldsBack(RouteWay.Up) ? null : RouteWay.Up);
        var start = a.Physics.Along(Player);
        // On the ground with Pemba leading on it: no nearer than the spacing, less a step. Off a ladder
        // whose line he holds taut at its far end, the player comes over to him, and he goes on.
        var nearest = double.PositiveInfinity;
        var furthestPast = 0.0;
        var offLadder = 0;
        for (var step = 0; step < 20 * 150; step++)
        {
            climb.Advance(0.05);
            var (player, sherpa) = (a.Physics.Climber(Player), a.Physics.Climber(a.Sherpa));
            offLadder = player.Ladder is null ? offLadder + 1 : 0;
            var gap = a.Physics.Along(a.Sherpa) - a.Physics.Along(Player);
            furthestPast = Math.Max(furthestPast, -gap);
            var leading = a.Icefall.Rules.Sherpa.View.Doing == SherpaDoing.Leading;
            if (offLadder > 40 && sherpa.Ladder is null && leading && a.Physics.Along(Player) > start + 1)
            {
                nearest = Math.Min(nearest, gap);
            }
        }

        Assert.True(a.Physics.Along(Player) > start + 60, $"the player came only to {a.Physics.Along(Player)} m");
        Assert.True(nearest > RopeTeam.Spacing - 0.5, $"Pemba was {nearest} m ahead at the nearest");
        Assert.True(furthestPast < 0.05, $"the player went {furthestPast} m past Pemba");
    }
}

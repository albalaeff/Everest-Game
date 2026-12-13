using Everest.Agents;
using Everest.Content.Testing;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What <c>rescue.story.test.ts</c>'s stories share: a climb of the Icefall alone with Pemba,
/// and what he does once the player is hurt.</summary>
internal static class Rescue
{
    public const double Hour = 3600;
    public const string Player = Section.Player;
    public const string Sherpa = "pemba";

    private static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>A climb of the Icefall alone with Pemba, on the game's rules and numbers, with no
    /// training events: the player walks up it as a careful walker does until <paramref name="stop"/>
    /// says so.</summary>
    public static Climbing Climbing(double seed, Func<double, bool> stop)
    {
        var mountain = new Mountain(Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(seed, null, null, false, null, true);
        var expedition = Expedition.Start(scenario, rules.All);
        var crossing = new Crossing(expedition, rules.Physics, Player, RouteWay.Up, true);
        while (!stop(rules.Physics.Along(Player)) && rules.Clock.Elapsed < 8 * Hour)
        {
            crossing.Step();
        }
        return new Climbing(mountain, rules, expedition);
    }

    /// <summary>Plays on, the player doing nothing more, until they're set down in Base Camp or
    /// <paramref name="hours"/> of the mountain's have gone by since: what Pemba did meanwhile, and how
    /// long it took.</summary>
    public static (IReadOnlySet<SherpaDoing> Doing, double Hours) Rescued(Climbing climb, double hours)
    {
        var (_, rules, expedition) = climb;
        var (clock, logbook, sherpa) = (rules.Clock, rules.Logbook, rules.Sherpa);
        var from = clock.Elapsed;
        var doing = new HashSet<SherpaDoing>();
        expedition.Advance([new Walk(Player, Direction.Stop)]);
        while (logbook.Page(Player).Evacuated is null && clock.Elapsed - from < hours * Hour)
        {
            expedition.Advance();
            doing.Add(sherpa.View.Doing);
        }
        var took = (clock.Elapsed - from) / Hour;
        // A few seconds more, in camp.
        for (var step = 0; step < 100; step += 1)
        {
            expedition.Advance();
            doing.Add(sherpa.View.Doing);
        }
        return (doing, took);
    }
}

/// <summary>A climb part of the way up the Icefall, as <see cref="Rescue.Climbing"/> leaves it.</summary>
internal sealed record Climbing(Mountain Mountain, ExpeditionRules Rules, Expedition Expedition);

/// <summary>
/// A hard landing in the Khumbu Icefall, and the rescue (#241), on the game's own ground and numbers,
/// as <c>rescue.story.test.ts</c> says: Pemba treats the player where they lie and carries them down the
/// route, ladders and all, to Base Camp, where the climb ends.
/// </summary>
public class PembaRescuesThePlayerInTheKhumbuIcefallTests
{
    private const string Player = Rescue.Player;
    private const string Sherpa = Rescue.Sherpa;

    [Fact]
    public void SplintsALegBrokenPastThePopcornsCrevassesAndCarriesThePlayerBackAcrossBothLaddersToBaseCamp()
    {
        // A seed on which nobody slips on the way: on seed 3 Pemba's boots go on the blue ice he
        // carries the player back over, since #290 changed what the seed draws.
        var climb = Rescue.Climbing(6, along => along >= 150);
        var (physics, logbook) = (climb.Rules.Physics, climb.Rules.Logbook);
        var @base = climb.Mountain.Route.Base;
        physics.Injure(Player, InjuryPart.Leg, InjuryKind.Fracture, climb.Expedition.Step);
        var (doing, hours) = Rescue.Rescued(climb, 12);
        var player = physics.Climber(Player);
        var pemba = physics.Climber(Sherpa);

        Assert.NotNull(logbook.Page(Player).Evacuated);
        Assert.Superset(new HashSet<SherpaDoing> { SherpaDoing.Reaching, SherpaDoing.Treating, SherpaDoing.Carrying, SherpaDoing.Evacuated }, doing.ToHashSet());
        Assert.True(player.Down);
        Assert.False(player.Dead);
        Assert.Null(player.CarriedBy);
        var injury = Assert.Single(player.Injuries);
        Assert.Equal(InjuryKind.Fracture, injury.Kind);
        Assert.True(injury.Splinted);
        Assert.True(physics.Along(Player) <= (@base?.To ?? 0));
        Assert.False(pemba.Dead);
        Assert.Null(pemba.Carrying);
        Assert.True(pemba.Falls.All(fall => fall.Held != false));
        Assert.Equal(new KitsUsed(1, 0), physics.KitsSpent(Sherpa));
        // The way up to there takes the walker under an hour and a half; the carry down, a casualty on
        // his back at a third of his stride, takes a few hours.
        Assert.True(hours > 1);
        Assert.True(hours < 8);
    }

    [Fact]
    public void GoesDownHisRopeToAPlayerWhoLiesOnTheFirstCrevassesFloorHaulsThemOutAndCarriesThemToBaseCamp()
    {
        var climb = Rescue.Climbing(5, _ => true);
        var (physics, logbook, packs) = (climb.Rules.Physics, climb.Rules.Logbook, climb.Rules.Packs);
        // The floor of the first crevasse, 12 m under its ladder.
        var ladder = climb.Mountain.Route.Layout.Ladders.FirstOrDefault(laid => laid.Id == "first-crevasse");
        var floor = ((ladder?.From ?? 0) + (ladder?.To ?? 0)) / 2;
        physics.Stand(Player, floor, false);
        physics.Injure(Player, InjuryPart.Leg, InjuryKind.OpenFracture, climb.Expedition.Step);
        var lies = physics.Climber(Player);
        var spots = physics.AnchorSpots(Player);
        var (doing, hours) = Rescue.Rescued(climb, 12);
        var line = physics.Lines.Count == 0 ? null : physics.Lines[0];
        var player = physics.Climber(Player);

        Assert.True(physics.DeadEnd(floor));
        Assert.True(lies.Down);
        Assert.Equal([ladder?.From, ladder?.To], spots.Select(spot => (double?)spot));
        Assert.NotNull(logbook.Page(Player).Evacuated);
        Assert.Superset(
            new HashSet<SherpaDoing>
            {
                SherpaDoing.Anchoring,
                SherpaDoing.Reaching,
                SherpaDoing.Treating,
                SherpaDoing.HaulingOut,
                SherpaDoing.Carrying,
                SherpaDoing.Evacuated,
            },
            doing.ToHashSet());
        Assert.NotNull(line);
        Assert.Equal(ladder?.From, line.Top);
        Assert.Equal(1, line.Built);
        var injury = Assert.Single(player.Injuries);
        Assert.Equal(InjuryKind.OpenFracture, injury.Kind);
        Assert.True(injury.Tourniquet);
        Assert.True(injury.Splinted);
        Assert.True(player.Down);
        Assert.False(player.Dead);
        Assert.True(physics.Climber(Sherpa).Falls.All(fall => fall.Held != false));
        var items = packs.Pack(Sherpa).Items;
        Assert.Equal(0, items[PackItem.FirstAid]);
        Assert.Equal(0, items[PackItem.RescueKit]);
        Assert.True(hours < 6);
    }
}

using Everest.Agents;
using Everest.Content.Testing;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What <c>icefall.story.test.ts</c>'s stories share: the Icefall from Base Camp to Camp 1 on
/// the knowledge base's rules, its scenarios from another hour, from Camp 1 and with a heavier pack, and
/// the crossings a careful walker makes of it.</summary>
internal static class IcefallClimbs
{
    public const double Hour = 3600;

    /// <summary>Longer than any crossing the sources give: a walker still short of Camp 1 after it is
    /// lost.</summary>
    public const double LongestHours = 8;

    /// <summary>The crossings' seed. A careful crossing slips now and then (#208), and the rope holds it.
    /// The crossings here are the route's, without the training events a seed stages (#209), which have
    /// stories of their own.</summary>
    public const double Seed = 1;

    public const string Player = Section.Player;

    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);

    /// <summary>The steps in the longest hours a crossing may take, as many as today's loops take: a
    /// loop of <c>step &lt; steps</c> goes round the whole steps above a fraction.</summary>
    public static int Longest(ExpeditionRules rules) => (int)Math.Ceiling(LongestHours * Hour * (1 / rules.Clock.SecondsAStep));

    /// <summary>The rules a crossing with the hazards left out runs on: the clock, the weather, the
    /// oxygen, the body and the physics.</summary>
    public static IReadOnlyList<IRule> Unhazarded(ExpeditionRules rules) =>
        [rules.Clock, rules.Weather, rules.Oxygen, rules.Body, rules.Physics];

    /// <summary>The Icefall from <paramref name="time"/>, on the knowledge base's rules, the hazards left
    /// out so that the climber walks the same steps whatever the hour.</summary>
    public static Scenario ScenarioAt(Mountain mountain, double seed, string time)
    {
        var scenario = mountain.Scenario(seed, null, null, false);
        var start = new ClockStart(SectionData.Icefall.Date, time);
        return scenario.With(MountainClock.RuleName, MountainClock.StartState(start));
    }

    /// <summary>The Icefall with its climbers at Camp 1, the player where the way up arrives, to go
    /// down.</summary>
    public static Scenario AtCampOne(Mountain mountain, double seed)
    {
        var scenario = mountain.Scenario(seed, null, null, false);
        var (layout, destination) = (mountain.Route.Layout, mountain.Route.Destination);
        var climbers = layout.Climbers.Select((climber, index) => climber with { Along = destination.From + index }).ToList();
        var physics = SlopePhysics.StartState(layout with { Climbers = climbers });
        return scenario.With(SlopePhysics.RuleName, physics);
    }

    /// <summary>The Icefall with <paramref name="more"/> kilograms in the player's pack than the route
    /// gives them.</summary>
    public static Scenario Carrying(Mountain mountain, double seed, double more)
    {
        var scenario = mountain.Scenario(seed, null, null, false);
        var bodies = mountain.Route.Bodies.Select(body => body.Id == Player ? body with { Load = body.Load + more } : body).ToList();
        return scenario.With(Body.RuleName, Body.StartState(bodies));
    }

    /// <summary>What a careful crossing from <paramref name="scenario"/> up to Camp 1, or down to where the
    /// way up sets off, took of the player, the hazards left out: the hours, and the share of their
    /// endurance.</summary>
    public static Crossed Crossed(Mountain mountain, Scenario scenario, RouteWay way)
    {
        var rules = mountain.Rules();
        var expedition = Expedition.Start(scenario, Unhazarded(rules));
        var crossing = new Crossing(expedition, rules.Physics, Player, way);
        var setOff = mountain.Route.Layout.Climbers.FirstOrDefault(climber => climber.Id == Player)?.Along;
        var end = way == RouteWay.Up ? mountain.Route.Destination.From : setOff ?? 0;
        if (!crossing.Until(end, Longest(rules)))
        {
            throw new InvalidOperationException($"Still in the Icefall after {LongestHours} hours, going {way}");
        }
        var fatigue = rules.Body.Save().GetProperty("climbers").EnumerateArray()
            .Where(climber => climber.GetProperty("id").GetString() == Player)
            .Select(climber => climber.GetProperty("fatigue").GetDouble())
            .DefaultIfEmpty(0)
            .First();
        return new Crossed(rules.Clock.Elapsed / Hour, fatigue);
    }

    /// <summary>The hours a careful climber at a steady pace takes to Camp 1 with every rule, from
    /// <paramref name="scenario"/>, or throws if they're still short of it after the longest
    /// hours.</summary>
    public static double HoursUp(Mountain mountain, Scenario scenario, string what)
    {
        var rules = mountain.Rules();
        var expedition = Expedition.Start(scenario, rules.All);
        var crossing = new Crossing(expedition, rules.Physics, Player);
        if (!crossing.Until(mountain.Route.Destination.From, Longest(rules)))
        {
            throw new InvalidOperationException($"Still in the Icefall after {LongestHours} hours, {what}");
        }
        return rules.Clock.Elapsed / Hour;
    }

    /// <summary>Plays <paramref name="expedition"/> until <paramref name="done"/>, for
    /// <paramref name="steps"/> at most: whether it came to it.</summary>
    public static bool Until(Expedition expedition, Func<bool> done, int steps)
    {
        for (var step = 0; step < steps && !done(); step += 1)
        {
            expedition.Advance();
        }
        return done();
    }
}

/// <summary>The hours a crossing took, and the share of the climber's endurance it spent.</summary>
internal sealed record Crossed(double Hours, double Fatigue);

/// <summary>The crossing <see cref="BaseCampToCamp1AtASteadyPaceClippedInAllTheWayTests"/> reads, made
/// once, as its <c>describe</c> makes it.</summary>
public sealed class SteadyCrossing
{
    public SteadyCrossing()
    {
        Mountain = new Mountain(IcefallClimbs.Knowledge);
        Rules = Mountain.Rules();
        var expedition = Expedition.Start(Mountain.Scenario(IcefallClimbs.Seed, null, null, false), Rules.All);
        Crossing = new Crossing(expedition, Rules.Physics, Section.Player);
        Arrived = Crossing.Until(Mountain.Route.Destination.From, IcefallClimbs.Longest(Rules));
        Hours = Rules.Clock.Elapsed / IcefallClimbs.Hour;
    }

    public Mountain Mountain { get; }

    public ExpeditionRules Rules { get; }

    public Crossing Crossing { get; }

    public bool Arrived { get; }

    public double Hours { get; }
}

/// <summary>
/// The Khumbu Icefall (#26), as <c>icefall.story.test.ts</c> says: a careful climber at a steady pace,
/// clipped in all the way, takes the hours the sources give, short of their middle: they stop at each
/// anchor for their clips' seconds, as a player does (#197), but never longer, and wait their turn at
/// each ladder Pemba is on, one at a time (technique.one-on-a-ladder, #256), and the game eases the climb
/// up its slopes (technique.uphill-cost-share, #186); and the one who sets off in the night runs a
/// fraction of the risk of one who sets off in the morning (route.icefall-lessons).
/// </summary>
public class BaseCampToCamp1AtASteadyPaceClippedInAllTheWayTests(SteadyCrossing crossed) : IClassFixture<SteadyCrossing>
{
    [Fact]
    public void ReachesCamp1WithinTheHoursTheSourcesGiveAFirstCrossingShortOfTheirMiddleWaitingItsTurnAtTheLadders()
    {
        var sources = crossed.Mountain.Route.Hours;
        var middle = IcefallClimbs.Knowledge.Number("time.base-camp-to-camp-1");

        Assert.True(crossed.Arrived);
        Assert.True(crossed.Hours > sources.Min + 0.25);
        // In their faster half until the ladders were crossed one at a time (#256): the waits for Pemba
        // to get off them take about half an hour of it.
        Assert.True(crossed.Hours < middle);
    }

    [Fact]
    public void ClimbsEveryLadderOnTheWayAndTheStepsOfIceWithNoneOnTheToolsAndTheRopeHoldsAnyFallOfMoreThanASlide()
    {
        var player = crossed.Rules.Physics.Climber(Section.Player);

        Assert.Equal(crossed.Mountain.Route.Layout.Ladders.Select(ladder => ladder.Id), crossed.Crossing.LaddersClimbed);
        Assert.Equal(crossed.Rules.Physics.BareFaces.Select(face => face.Foot), crossed.Crossing.FacesClimbed);
        Assert.True(player.Falls.Count <= 3);
        Assert.True(player.Falls.Where(fall => fall.Drop > 2).All(fall => fall.Held == true));
        Assert.False(player.Dead);
    }

    [Fact]
    public void ArrivesInTheMorningBeforeTheSunIsOnTheIce()
    {
        Assert.True(crossed.Rules.Clock.TimeOfDay / IcefallClimbs.Hour < 10);
    }
}

/// <summary>Each crossing's hours, once it's been made, for
/// <see cref="ExperienceOnTheLaddersAndRopesANoviceAndAVeteranAsFitAsTheTypicalClientTests"/>: the three
/// stories ask for five between them.</summary>
public sealed class ExperienceHours
{
    /// <summary>A seed on which none of the three slips, and so none waits for Pemba's haul: on the
    /// crossings' own the novice slips on the crux's step of ice; and on seed 2, since the cowstails go
    /// across at the walls' ladders and the seed draws otherwise (#305), the novice does there, and the
    /// typical client just above it.</summary>
    private const double Uneventful = 12;

    private readonly Dictionary<string, double> _kept = new(StringComparer.Ordinal);

    /// <summary>The hours a careful climber at a steady pace, with this experience, takes to Camp 1.</summary>
    public double Hours(string experience)
    {
        if (_kept.TryGetValue(experience, out var known))
        {
            return known;
        }
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var answers = mountain.Questionnaire.Typical with { Experience = experience };
        var hours = IcefallClimbs.HoursUp(mountain, mountain.Scenario(Uneventful, answers, null, false), $"with {experience}");
        _kept[experience] = hours;
        return hours;
    }
}

/// <summary>Experience on the ladders and ropes: a novice and a veteran, as fit as the typical
/// client.</summary>
public class ExperienceOnTheLaddersAndRopesANoviceAndAVeteranAsFitAsTheTypicalClientTests(ExperienceHours experience)
    : IClassFixture<ExperienceHours>
{
    private static readonly KnowledgeRange Sources = new Mountain(IcefallClimbs.Knowledge).Route.Hours;

    [Fact]
    public void TakesOneWhoHasNeverUsedCramponsAJumarOrALadderPastTheMiddleOfTheHoursTheSourcesGiveShortOfTheirLongest()
    {
        var middle = IcefallClimbs.Knowledge.Number("time.base-camp-to-camp-1");
        var novice = experience.Hours("none");

        // About the middle until the ladders were crossed one at a time (#256): near the 6 hours a source
        // gives foreigners on their first rotation.
        Assert.True(novice > middle + 0.5);
        Assert.True(novice < Sources.Max - 0.5);
    }

    [Fact]
    public void TakesOneWhoHasClimbedAn8000MPeakAboutTheShortestTheSourcesGive()
    {
        Assert.True(Math.Abs(experience.Hours("8000") - Sources.Min) < 0.25);
    }

    [Fact]
    public void TakesTheVeteranLessThanTheTypicalClientAndTheTypicalClientLessThanTheNovice()
    {
        var hours = new[] { "8000", "alpine", "none" }.Select(experience.Hours).ToList();
        var (veteran, typical, novice) = (hours[0], hours[1], hours[2]);

        Assert.True(veteran < typical - 0.25);
        Assert.True(typical < novice - 1);
    }
}

/// <summary>The steps of ice on the tools: a second tool against the ice axe alone.</summary>
public class TheStepsOfIceOnTheToolsASecondToolAgainstTheIceAxeAloneTests
{
    /// <summary>The hours a careful climber at a steady pace takes to Camp 1 with <paramref name="tools"/>
    /// ice tools.</summary>
    private static double Hours(double tools)
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var pack = new Dictionary<PackItem, double>
        {
            [PackItem.Jumar] = 1,
            [PackItem.IceTool] = tools - 1,
            [PackItem.Water] = 2,
            [PackItem.Food] = 2,
            [PackItem.Oxygen] = 0,
            [PackItem.FirstAid] = 1,
            [PackItem.RescueKit] = 0,
        };
        return IcefallClimbs.HoursUp(mountain, mountain.Scenario(IcefallClimbs.Seed, null, null, false, pack), $"on {tools} tools");
    }

    [Fact]
    public void TakesAClimberUpTheStepsQuickerOnTwoToolsItsWeightAndAllThanOnTheAxeAlone()
    {
        Assert.True(Hours(2) < Hours(1) - 0.1);
    }
}

/// <summary>The way up <see cref="TheCostOfTheStepsDownFromCamp1AndUpWithAHeavierPackTests"/> compares
/// with, crossed once, as its <c>describe</c> crosses it.</summary>
public sealed class CrossingUp
{
    public CrossingUp()
    {
        Mountain = new Mountain(IcefallClimbs.Knowledge);
        var up = IcefallClimbs.Crossed(Mountain, Mountain.Scenario(IcefallClimbs.Seed, null, null, false), RouteWay.Up);
        (Hours, Fatigue) = (up.Hours, up.Fatigue);
    }

    public Mountain Mountain { get; }

    public double Hours { get; }

    public double Fatigue { get; }
}

/// <summary>
/// The cost of the steps: down from Camp 1, and up with a heavier pack. What the walking costs (Minetti
/// et al. 2002, technique.walking-cost-*): up the Icefall a climber is held back by their power, down it
/// by their footing, so the way down is quicker and tires them less; a heavier pack takes more of the
/// same power.
/// </summary>
public class TheCostOfTheStepsDownFromCamp1AndUpWithAHeavierPackTests(CrossingUp up) : IClassFixture<CrossingUp>
{
    private static readonly KnowledgeBase Knowledge = IcefallClimbs.Knowledge;

    [Fact]
    public void ComesDownInAboutTheHoursOfTheWayDownFromCamp2SharedAsTheWayUpsAre()
    {
        var mountain = up.Mountain;
        var hours = IcefallClimbs.Crossed(mountain, IcefallClimbs.AtCampOne(mountain, IcefallClimbs.Seed), RouteWay.Down).Hours;
        var icefall = Knowledge.Number("time.base-camp-to-camp-1");
        var cwm = Knowledge.Number("time.camp-1-to-camp-2");
        var down = Knowledge.Number("time.camp-2-to-base-camp") * icefall / (icefall + cwm);

        Assert.True(hours < up.Hours);
        // Within about three quarters of an hour: at the mountain's pace a step of play is 3.6 of its
        // seconds, and a clip at each anchor down takes whole steps, a few minutes over the way down
        // (#278); and the walls' ladders are climbed down no faster than up them (#256), each taking twelve
        // times its real minutes as the ladders drawn at life size do, which only the way up's eased
        // walking makes up for (technique.fastest-walk).
        Assert.True(Math.Abs(hours - down) < 0.75);
    }

    [Fact]
    public void TiresAClimberLessForEachHourOfTheWayDownThanOfTheWayUp()
    {
        var mountain = up.Mountain;
        var down = IcefallClimbs.Crossed(mountain, IcefallClimbs.AtCampOne(mountain, IcefallClimbs.Seed), RouteWay.Down);

        Assert.True(down.Fatigue > 0);
        Assert.True(down.Fatigue / down.Hours < up.Fatigue / up.Hours);
    }

    [Fact]
    public void TakesOneWith20KgMoreOnTheirBackLongerUpAndTiresThemMore()
    {
        var mountain = up.Mountain;
        var heavier = IcefallClimbs.Crossed(mountain, IcefallClimbs.Carrying(mountain, IcefallClimbs.Seed, 20), RouteWay.Up);

        Assert.True(heavier.Hours > up.Hours + 0.5);
        Assert.True(heavier.Fatigue > up.Fatigue);
    }
}

/// <summary>Slips by chance (#208): the rest step's care on the ice and the crossings, against the steady
/// pace.</summary>
public class SlipsByChanceTheRestStepsCareOnTheIceAndTheCrossingsAgainstTheSteadyPaceTests
{
    private static readonly double[] Seeds = [1, 2, 3, 4, 5, 6];

    /// <summary>The player at the end of a crossing to Camp 1 on <paramref name="seed"/>, the hazards
    /// left out, careful or not.</summary>
    private static ClimberView CrossedOn(double seed, bool careful)
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var expedition = Expedition.Start(mountain.Scenario(seed, null, null, false), IcefallClimbs.Unhazarded(rules));
        var crossing = new Crossing(expedition, rules.Physics, Section.Player, RouteWay.Up, careful);
        crossing.Until(mountain.Route.Destination.From, IcefallClimbs.Longest(rules));
        return rules.Physics.Climber(Section.Player);
    }

    [Fact]
    public void SlipsACarefulClimberAboutOnceInTwoCrossingsTheRopeHoldingAnyRealFallAndASteadyOneMoreOften()
    {
        var careful = Seeds.Select(seed => CrossedOn(seed, true)).ToList();
        var steady = Seeds.Select(seed => CrossedOn(seed, false)).ToList();
        static IReadOnlyList<Fall> Slips(IReadOnlyList<ClimberView> crossed) => [.. crossed.SelectMany(view => view.Falls)];

        Assert.True(Slips(careful).Count <= Seeds.Length);
        // Off the ropes, only a slide on the flat: no drop the rope didn't hold.
        Assert.True(Slips(careful).Where(fall => fall.Drop > 2).All(fall => fall.Held == true));
        Assert.True(careful.All(view => !view.Dead));
        Assert.True(Slips(steady).Count > Slips(careful).Count);
    }
}

/// <summary>The training events on a careful crossing (#209).</summary>
public class TheTrainingEventsOnACarefulCrossingTests
{
    [Fact]
    public void BringsDownTheSeracCollapseItStagesAndBreaksItsLadderUnderTheClimberWhomTheRopeHolds()
    {
        // A crossing to Camp 1 on the seed with every rule, the hazards and the training events too.
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var expedition = Expedition.Start(mountain.Scenario(IcefallClimbs.Seed), rules.All);
        var crossing = new Crossing(expedition, rules.Physics, Section.Player);
        var arrived = crossing.Until(mountain.Route.Destination.From, IcefallClimbs.Longest(rules));
        var staged = mountain.Route.Staged(IcefallClimbs.Seed);
        var player = rules.Physics.Climber(Section.Player);
        var collapse = rules.Hazards.Strikes.Where(strike => strike.Training == true).ToList();

        Assert.True(arrived);
        var strike = Assert.Single(collapse);
        Assert.Equal(staged.Collapse?.Id, strike.Zone);
        Assert.Equal(HazardKind.Serac, strike.Kind);
        var broke = Assert.Single(player.Falls, fall => fall.Broke == true);
        Assert.True(broke.Held);
        Assert.Equal(LadderCondition.Whole, rules.Physics.LadderCondition(staged.Ladder?.Id ?? ""));
        Assert.False(player.Dead);
    }
}

/// <summary>Pemba and a client hanging at the big crevasse (#239).</summary>
public class PembaAndAClientHangingAtTheBigCrevasseTests
{
    [Fact]
    public void ComesBackToItsLipFromWhereHeLeadsAndHaulsOutAClientWhoHangsThereAndDoesNothing()
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(IcefallClimbs.Seed, null, null, false);
        var layout = mountain.Route.Layout;
        var crevasse = layout.Ladders.FirstOrDefault(ladder => ladder.Id == "big-crevasse");
        var pemba = mountain.Route.Sherpa;
        if (crevasse is null || pemba is null)
        {
            throw new InvalidOperationException("The Icefall has no big crevasse, or no Sherpa");
        }
        // The player at its near lip; Pemba 3.5 m past its far one, where he leads; and its 8 m ladder
        // breaks under the player's step past its fifth metre, nearer his end than theirs.
        var climbers = layout.Climbers
            .Select(climber => climber with { Along = climber.Id == Section.Player ? crevasse.From : crevasse.To + 3.5 })
            .ToList();
        var ladders = layout.Ladders
            .Select(ladder => ReferenceEquals(ladder, crevasse) ? ladder with { Breaks = 5, Trainees = [Section.Player] } : ladder)
            .ToList();
        var physics = SlopePhysics.StartState(layout with { Climbers = climbers, Ladders = ladders });
        var expedition = Expedition.Start(scenario.With(SlopePhysics.RuleName, physics), rules.All);
        ClimberView Player() => rules.Physics.Climber(Section.Player);
        bool Until(Func<bool> done, int steps) => IcefallClimbs.Until(expedition, done, steps);
        var farLip = rules.Physics.Terrain.Point(crevasse.To);

        expedition.Advance([new Clip(Section.Player, Cowstail.Second)]);
        Until(() => Player().Second is not null, 200);
        expedition.Advance([new Walk(Section.Player, Direction.Right)]);
        var hung = Until(() => Player().Hanging, 2000);
        expedition.Advance([new Walk(Section.Player, Direction.Stop)]);
        var hauling = Until(() => rules.Physics.Climber(pemba).Hauling, 600);
        var from = rules.Physics.Along(pemba);
        var @out = Until(() => !Player().Falling, 3000);

        Assert.True(hung);
        Assert.True(hauling);
        // He stops short of the ladder that's down, and hauls from there: within the haul's reach.
        Assert.True(from - crevasse.To > 0.3);
        Assert.True(from - crevasse.To < 1);
        Assert.True(@out);
        var last = Player().Falls[^1];
        Assert.True(last.Held);
        Assert.True(last.Broke);
        Assert.True(last.Pulled);
        Expect.Close(farLip.X, Player().X, 1);
        Assert.False(Player().Dead);
    }
}

/// <summary>
/// The walls' ladders whose rope begins at the anchor the last one ends at, the upper wall's and the
/// crux's (#305): a careful climber moves their cowstails onto the ladder's rope at its foot; one who
/// doesn't and slips off it lands at its foot on the rope they came on, and nobody at its top hauls them
/// up a rope they aren't on.
/// </summary>
public class TheWallsLaddersWhereOneRopeEndsAndTheLaddersBeginsTests
{
    private static readonly string[] Walls = ["upper-wall", "high-wall"];

    [Fact]
    public void TakesTheCarefulWalkerAndPembaUpEachOnItsOwnRopeTheirCowstailsAcrossAtItsFootBeforeTheyStepOn()
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var expedition = Expedition.Start(mountain.Scenario(IcefallClimbs.Seed, null, null, false), rules.All);
        var crossing = new Crossing(expedition, rules.Physics, Section.Player);
        var pemba = mountain.Route.Sherpa ?? "";
        var top = mountain.Route.Layout.Ladders.Where(ladder => Walls.Contains(ladder.Id)).Max(ladder => ladder.To);
        // The ropes each climber's cowstails were on, on each of the walls' ladders.
        var on = new OrderedDictionary<string, List<string?>>(StringComparer.Ordinal);
        var steps = IcefallClimbs.LongestHours * IcefallClimbs.Hour * (1 / rules.Clock.SecondsAStep);
        for (var step = 0; step < steps && rules.Physics.Along(Section.Player) < top + 1; step += 1)
        {
            crossing.Step();
            foreach (var climber in new[] { Section.Player, pemba })
            {
                var view = rules.Physics.Climber(climber);
                if (view.Ladder is not null && Walls.Contains(view.Ladder))
                {
                    var key = $"{climber} on {view.Ladder}";
                    if (!on.TryGetValue(key, out var ropes))
                    {
                        ropes = [];
                        on[key] = ropes;
                    }
                    foreach (var rope in new[] { view.First, view.Second })
                    {
                        if (!ropes.Contains(rope))
                        {
                            ropes.Add(rope);
                        }
                    }
                }
            }
        }

        // On this route a wall's ladder and the rope along it share a name.
        Expect.SameJson<IReadOnlyDictionary<string, List<string?>>>(
            new Dictionary<string, List<string?>>
            {
                [$"{pemba} on upper-wall"] = ["upper-wall"],
                [$"{Section.Player} on upper-wall"] = ["upper-wall"],
                [$"{pemba} on high-wall"] = ["high-wall"],
                [$"{Section.Player} on high-wall"] = ["high-wall"],
            },
            on);
    }

    [Theory]
    [InlineData(76, "high-wall")]
    [InlineData(156, "upper-wall")]
    public void BringsANoviceToCamp1OnSeedWhereTheyHungOffTheWallsLadderForGoodOnTheRopeBelowItPembaHaulingAtItsTop(int seed, string wall)
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var answers = mountain.Questionnaire.Typical with { Experience = "none" };
        var expedition = Expedition.Start(mountain.Scenario(seed, answers, null, false), rules.All);
        var crossing = new Crossing(expedition, rules.Physics, Section.Player);
        var arrived = crossing.Until(mountain.Route.Destination.From, IcefallClimbs.Longest(rules));
        var player = rules.Physics.Climber(Section.Player);

        Assert.True(arrived, $"Short of Camp 1 on seed {seed}, past the {wall}'s ladder");
        Assert.False(player.Dead);
        Assert.False(player.Falling);
        Assert.True(rules.Clock.Elapsed / IcefallClimbs.Hour < mountain.Route.Hours.Max - 0.5);
    }

    [Theory]
    [InlineData("upper-wall")]
    [InlineData("high-wall")]
    public void LandsAClientWhoClimbsTheWallsLadderOnTheRopeTheyCameOnAndSlipsAtItsFootPembaAtItsTopHaulingNothing(string wall)
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(IcefallClimbs.Seed, null, null, false);
        var layout = mountain.Route.Layout;
        var ladder = layout.Ladders.FirstOrDefault(laid => laid.Id == wall);
        var pemba = mountain.Route.Sherpa;
        if (ladder is null || pemba is null)
        {
            throw new InvalidOperationException($"The Icefall has no ladder {wall}, or no Sherpa");
        }
        // Pemba half a metre short of its foot, the player 3 m behind him, both in reach of the rope that
        // ends there.
        var climbers = layout.Climbers
            .Select(climber => climber with { Along = climber.Id == Section.Player ? ladder.From - 3.5 : ladder.From - 0.5 })
            .ToList();
        var physics = SlopePhysics.StartState(layout with { Climbers = climbers });
        var expedition = Expedition.Start(scenario.With(SlopePhysics.RuleName, physics), rules.All);
        ClimberView Player() => rules.Physics.Climber(Section.Player);
        bool Until(Func<bool> done, int steps) => IcefallClimbs.Until(expedition, done, steps);
        var came = rules.Physics.RopeWithin(Section.Player);

        // The player clips in, takes a step and stands: Pemba goes up first, and holds the ladder's line
        // from its top.
        expedition.Advance(
        [
            new Clip(Section.Player, Cowstail.Second),
            new Clip(Section.Player, Cowstail.First),
            new Jumar(Section.Player, true),
        ]);
        Until(() => Player().First is not null && Player().Second is not null, 400);
        expedition.Advance([new Walk(Section.Player, Direction.Right)]);
        expedition.Advance([new Walk(Section.Player, Direction.Stop)]);
        var holding = Until(() => rules.Sherpa.View.Doing == SherpaDoing.Holding, 2000);
        // Then they walk to its foot and straight up it, changing nothing, until the rope they came on
        // stops them; there their foot slips, and they do nothing more.
        expedition.Advance([new Walk(Section.Player, Direction.Right)]);
        Until(() => !Player().Moving, 400);
        expedition.Advance([new Walk(Section.Player, Direction.Up)]);
        var stopped = Until(() => Player().HeldBack == HeldBack.Rope, 600);
        var stood = Player();
        rules.Physics.Upset(Section.Player, expedition.Step);
        var points = rules.Physics.HaulPoints(Section.Player);
        expedition.Advance([new Walk(Section.Player, Direction.Stop)]);
        var hauled = false;
        var @out = Until(() =>
        {
            hauled = hauled || rules.Physics.Climber(pemba).Hauling;
            return !Player().Falling;
        }, 600);
        var foot = rules.Physics.Terrain.Point(ladder.From);

        Assert.True(holding);
        Assert.True(stopped);
        Assert.NotEqual(wall, came);
        Assert.Equal(wall, stood.Ladder);
        Assert.Equal(came, stood.First);
        Assert.Equal(came, stood.Second);
        // Up it by the rope's slack and two cowstails, no more.
        Assert.True(stood.Y - foot.Y > 1);
        Assert.True(stood.Y - foot.Y < 2.5);
        // Only back to their rung: the ladder's top is past that rope's reach.
        Assert.Equal([new Point(stood.X, stood.Y)], points);
        Assert.True(@out);
        Assert.False(hauled);
        var player = Player();
        Assert.False(player.Dead);
        Assert.Null(player.Ladder);
        Assert.Equal(came, player.First);
        Assert.Equal(came, player.Second);
        Assert.True(rules.Physics.Along(Section.Player) <= ladder.From);
        Assert.True(ladder.From - rules.Physics.Along(Section.Player) < 2);
        Assert.True(player.Falls[^1].Held);
        Assert.Null(player.Falls[^1].Pulled);
    }
}

/// <summary>Pemba and a client hanging low on the crux's step of ice (#305).</summary>
public class PembaAndAClientHangingLowOnTheCruxsStepOfIceTests
{
    /// <summary>The Icefall's steps of ice with no ladder, as its physics finds them on the route's own
    /// start, bottom to top: the last is the crux's.</summary>
    private static IReadOnlyList<FaceEnds> StepsOfIce()
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        Expedition.Start(mountain.Scenario(IcefallClimbs.Seed, null, null, false), rules.All);
        return rules.Physics.BareFaces;
    }

    [Fact]
    public void HaulsThemUpItFromItsLipFromFurtherBelowThanTheHaulsReach()
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(IcefallClimbs.Seed, null, null, false);
        var layout = mountain.Route.Layout;
        var pemba = mountain.Route.Sherpa;
        var faces = StepsOfIce();
        var step = faces.Count == 0 ? null : faces[^1];
        if (step is null || pemba is null)
        {
            throw new InvalidOperationException("The Icefall has no step of ice, or no Sherpa");
        }
        // The player a metre short of its foot; Pemba a quarter of a metre past its lip, where he waits
        // for them.
        var climbers = layout.Climbers
            .Select(climber => climber with { Along = climber.Id == Section.Player ? step.Foot - 1 : step.Top + 0.25 })
            .ToList();
        var physics = SlopePhysics.StartState(layout with { Climbers = climbers });
        var expedition = Expedition.Start(scenario.With(SlopePhysics.RuleName, physics), rules.All);
        var crossing = new Crossing(expedition, rules.Physics, Section.Player);
        ClimberView Player() => rules.Physics.Climber(Section.Player);
        var lip = rules.Physics.Terrain.Point(step.Top);
        var foot = rules.Physics.Terrain.Point(step.Foot);
        var reach = mountain.Route.Settings.Haul.Reach;

        // The careful walker's picks take them a metre and a half up it; there their feet slip, and they
        // do nothing more.
        for (var taken = 0; taken < 2000 && Player().Y < foot.Y + 1.5; taken += 1)
        {
            crossing.Step();
        }
        var climbing = Player();
        rules.Physics.Upset(Section.Player, expedition.Step);
        expedition.Advance([new Walk(Section.Player, Direction.Stop)]);
        var hung = Player();
        var lift = rules.Physics.LiftPoint(Section.Player);
        var hauling = false;
        var @out = false;
        for (var waited = 0; waited < 3000 && !@out; waited += 1)
        {
            expedition.Advance();
            hauling = hauling || rules.Physics.Climber(pemba).Hauling;
            @out = !Player().Falling;
        }

        Assert.True(climbing.OnIce);
        Assert.False(climbing.Falling);
        Assert.True(hung.Hanging);
        Assert.False(hung.Dead);
        Assert.True(lip.Y - hung.Y > reach);
        Assert.Equal<Point?>(lip, lift);
        Assert.True(hauling);
        Assert.True(@out);
        var player = Player();
        Assert.Equal(lip.X, player.X);
        Assert.Equal(lip.Y, player.Y);
        Assert.False(player.OnIce);
        Assert.False(player.Dead);
        var last = player.Falls[^1];
        Assert.True(last.Held);
        Assert.True(last.Pulled);
        Assert.Equal([pemba], last.PulledBy ?? []);
    }
}

/// <summary>Leaving early is safer: the night's crossing against the morning's.</summary>
public class LeavingEarlyIsSaferTheNightsCrossingAgainstTheMorningsTests
{
    /// <summary>The chance a hazard goes on the climber, summed over every step they're under one, on a
    /// crossing that sets off at <paramref name="time"/>.</summary>
    private static double Risk(string time)
    {
        var mountain = new Mountain(IcefallClimbs.Knowledge);
        var rules = mountain.Rules();
        var chance = new HazardChance(mountain.HazardSettings());
        var (weather, zones) = (mountain.Route.Hazards.Weather, mountain.Route.Hazards.Zones);
        var expedition = Expedition.Start(IcefallClimbs.ScenarioAt(mountain, IcefallClimbs.Seed, time), IcefallClimbs.Unhazarded(rules));
        var crossing = new Crossing(expedition, rules.Physics, Section.Player);
        var risk = 0.0;
        var steps = IcefallClimbs.LongestHours * IcefallClimbs.Hour * (1 / rules.Clock.SecondsAStep);
        for (var step = 0; step < steps; step += 1)
        {
            crossing.Step();
            var along = rules.Physics.Along(Section.Player);
            if (along >= mountain.Route.Destination.From)
            {
                return risk;
            }
            foreach (var zone in zones)
            {
                if (along >= zone.From && along <= zone.To)
                {
                    risk += chance.Within(rules.Clock.SecondsAStep, zone.Kind, rules.Clock.TimeOfDay, weather);
                }
            }
        }
        throw new InvalidOperationException($"Still in the Icefall after {IcefallClimbs.LongestHours} hours from {time}");
    }

    [Fact]
    public void RunsLessThanHalfTheRiskFrom0300AsFrom1000OnTheSameSteps()
    {
        var night = Risk("03:00");
        var morning = Risk("10:00");

        Assert.True(night > 0);
        Assert.True(night < morning / 2);
    }
}

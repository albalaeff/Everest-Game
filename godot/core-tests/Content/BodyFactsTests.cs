using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What the tests of <c>body-facts.test.ts</c> share: the game's knowledge base, the
/// body's numbers from it, the route's places and summit day's hours, and hikes on those numbers.</summary>
internal static class Facts
{
    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    public static readonly BodyNumbers Numbers = new BodyFacts(Knowledge).Numbers;

    public static readonly double SouthCol = Fact("route.south-col-altitude");
    public static readonly double Summit = Fact("route.summit-altitude");

    /// <summary>The sections from Camp 2 up, whose hours the paces are fitted to.</summary>
    public static readonly IReadOnlyList<string> Sections =
    [
        "time.camp-2-to-camp-3",
        "time.camp-3-to-south-col",
        "time.south-col-to-balcony",
        "time.balcony-to-south-summit",
        "time.south-summit-to-summit",
    ];

    /// <summary>Summit day from the South Col: the hours the sections up take at a steady pace.</summary>
    public static readonly double Up = new[] { "south-col-to-balcony", "balcony-to-south-summit", "south-summit-to-summit" }
        .Select(section => Fact($"time.{section}"))
        .Aggregate(0.0, (hours, section) => hours + section);

    /// <summary>And the hours down.</summary>
    public static readonly double Down = Fact("time.summit-to-south-col");

    public static double Fact(string id) => Knowledge.Number(id);

    public static KnowledgeRange Range(string id) => Knowledge.Range(id);

    public static GameAction Walk(string climber) => new Walk(climber, Direction.Up);

    public static GameAction Pace(string climber, Gait chosen) => new Pace(climber, chosen);

    /// <summary>The hours from leaving the South Col, at the sources' hour, to an hour of the next day.</summary>
    public static double Since(double hour) => hour + 24 - Fact("time.south-col-departure");

    /// <summary>A hike on the game's own body numbers.</summary>
    public static Hike Hike(IReadOnlyList<RidgeStart> climbers) => Simulation.Testing.Hike.On(climbers, 0, Numbers);
}

public class BodyFactsBloodOxygenTests
{
    private static readonly BodyNumbers Numbers = Facts.Numbers;

    [Fact]
    public void PutsEachSpo2MeasuredOnTheRouteAtItsPlacesAltitudeFallingAsTheRouteClimbs()
    {
        var altitudes = Numbers.Saturation.Select(point => point.At).ToList();
        var readings = Numbers.Saturation.Select(point => point.Value).ToList();

        Assert.Equal(0, altitudes[0]);
        Assert.Equal(altitudes.OrderBy(altitude => altitude), altitudes);
        Assert.Equal(readings.OrderByDescending(reading => reading), readings);
    }

    [Fact]
    public void ReadsAboutThe70MeasuredClimbingOnOxygenAtTheSouthColAndOnTheSummit()
    {
        // The flows of the measurement: 2 L/min up to the South Col, 3 L/min on the summit.
        var climb = Facts.Hike([new("anna", Facts.SouthCol, Flow: 2), new("boris", Facts.Summit, Flow: 3)]);

        climb.Hours(1, [Facts.Walk("anna"), Facts.Walk("boris")]);

        foreach (var id in new[] { "anna", "boris" })
        {
            var oximeter = climb.Body.Climber(id).Oximeter;
            Assert.True(Math.Abs(oximeter - Facts.Fact("body.saturation-on-oxygen-climbing")) <= 2);
        }
        // What bottled oxygen is said to buy, a litre at a time at those flows.
        Assert.True(Numbers.OxygenGain.Moving >= Facts.Fact("oxygen.altitude-advantage") / 3);
        Assert.True(Numbers.OxygenGain.Moving <= Facts.Fact("oxygen.altitude-advantage") / 2);
    }

    [Fact]
    public void ReadsThe95MeasuredRestingAtTheSouthColOn2LMinAlmostSeaLevels()
    {
        var rest = Facts.Hike([new("anna", Facts.SouthCol, Flow: 2)]);

        rest.Hours(1);

        Assert.Equal(JsMath.Round(Facts.Fact("body.saturation-on-oxygen-resting")), rest.Body.Climber("anna").Oximeter);
    }

    [Fact]
    public void LeavesTheCapacityVo2maxKeepsAt3000MAt5000MAndOnTheSummitWithin5Points()
    {
        (string Id, double Altitude, double Kept)[] places =
        [
            ("anna", 3000, Facts.Fact("body.vo2max-3000")),
            ("boris", 5000, Facts.Fact("body.vo2max-5000")),
            ("vera", Facts.Summit, Facts.Fact("body.vo2max-summit")),
        ];
        var climb = Facts.Hike([.. places.Select(place => new RidgeStart(place.Id, place.Altitude))]);

        climb.Hours(1, [.. places.Select(place => Facts.Walk(place.Id))]);

        // Fresh, at a steady pace and carrying nothing, a climber's stride is the capacity they have.
        var shares = places.Select(place => (Left: JsMath.Round(100 * climb.Stride(place.Id)), place.Kept)).ToList();
        Assert.Equal([85, 65, 27], shares.Select(share => share.Left));
        foreach (var (left, kept) in shares)
        {
            Assert.True(Math.Abs(left - kept) <= 5);
        }
        var decline = Facts.Range("body.vo2max-decline");
        Assert.True(Numbers.Capacity.Decline >= decline.Min);
        Assert.True(Numbers.Capacity.Decline <= decline.Max);
    }
}

public class BodyFactsThePacesTests
{
    private static readonly BodyNumbers Numbers = Facts.Numbers;

    [Fact]
    public void LeavesAClimberSurerFootedAtTheRestStepAndLessAtTheFasterPaceAndLessTiredOrNot190()
    {
        Assert.Equal(Facts.Fact("body.rest-step-footing"), Numbers.Paces[Gait.RestStep].Footing);
        Assert.Equal(Facts.Fact("body.faster-footing"), Numbers.Paces[Gait.Faster].Footing);
        Assert.True(Numbers.Paces[Gait.RestStep].Footing > 1);
        Assert.True(Numbers.Paces[Gait.Faster].Footing < 1);
        Assert.Equal(
            new TiredFooting(Tired: Facts.Fact("body.tired-footing"), ProfoundlyTired: Facts.Fact("body.profoundly-tired-footing")),
            Numbers.Footing);
        Assert.True(Numbers.Footing.ProfoundlyTired < Numbers.Footing.Tired);
        Assert.True(Numbers.Footing.Tired < 1);
    }

    [Fact]
    public void GoesAtTheRestStepAndTheFasterPaceTheSectionsLongestAndShortestHoursAsk()
    {
        var restStep = Facts.Sections.Select(id => Facts.Fact(id) / Facts.Range(id).Max).ToList();
        var faster = Facts.Sections.Select(id => Facts.Fact(id) / Facts.Range(id).Min).ToList();

        Assert.Equal(new PaceNumbers(Speed: 1, Effort: 1, Footing: 1), Numbers.Paces[Gait.Steady]);
        Assert.True(Numbers.Paces[Gait.RestStep].Speed >= restStep.Min());
        Assert.True(Numbers.Paces[Gait.RestStep].Speed <= restStep.Max());
        Assert.True(Numbers.Paces[Gait.Faster].Speed >= faster.Min());
        Assert.True(Numbers.Paces[Gait.Faster].Speed <= faster.Max());
    }
}

public class BodyFactsSummitDayTests
{
    private static readonly BodyNumbers Numbers = Facts.Numbers;
    private static readonly KnowledgeRange Survivors = Facts.Range("time.summit-hour-survivors");
    private static readonly KnowledgeRange Back = Facts.Range("time.back-at-south-col");

    [Fact]
    public void TiresASteadyClimberAwayFromTheSouthColAt2200ByTheSurvivorsSummitHour()
    {
        var climb = Facts.Hike([new("anna", Facts.SouthCol)]);

        climb.Hours(Facts.Since(Survivors.Min), [Facts.Walk("anna")]);
        var early = climb.Body.Climber("anna").Tiredness;
        climb.Hours(Survivors.Max - Survivors.Min);

        Assert.Equal(Tiredness.Fresh, early);
        Assert.Equal(Tiredness.Tired, climb.Body.Climber("anna").Tiredness);
    }

    [Fact]
    public void BringsThemBackToTheSouthColTiredButAbleToGoOnByNoonTo1400()
    {
        var climb = Facts.Hike([new("anna", Facts.SouthCol)]);

        climb.Hours(Facts.Since(Back.Min), [Facts.Walk("anna")]);
        var noon = climb.Body.Climber("anna");
        climb.Hours(Back.Max - Back.Min);

        Assert.Equal((Tiredness.Tired, Gait.Steady), (noon.Tiredness, noon.Pace));
        var later = climb.Body.Climber("anna");
        Assert.Equal((Tiredness.Tired, Gait.Steady), (later.Tiredness, later.Pace));
    }

    [Fact]
    public void LeavesThemProfoundlyTiredOnTheWayDownFromASummitAtTheDeadsHourNotTheSurvivors()
    {
        var late = Facts.Hike([new("anna", Facts.SouthCol)]);
        var early = Facts.Hike([new("anna", Facts.SouthCol)]);

        late.Hours(Facts.Since(Facts.Fact("time.summit-hour-dead")), [Facts.Walk("anna")]);
        var onTheSummit = late.Body.Climber("anna").Tiredness;
        late.Hours(Facts.Down);
        early.Hours(Facts.Since(Survivors.Max) + Facts.Down, [Facts.Walk("anna")]);

        Assert.Equal(Tiredness.Tired, onTheSummit);
        var down = late.Body.Climber("anna");
        Assert.Equal((Tiredness.ProfoundlyTired, Gait.RestStep), (down.Tiredness, down.Pace));
        Assert.Equal(Tiredness.Tired, early.Body.Climber("anna").Tiredness);
    }

    [Fact]
    public void BringsAClimberAtTheFasterPaceToTheSummitProfoundlyTiredToRestStepDown()
    {
        var climb = Facts.Hike([new("anna", Facts.SouthCol)]);

        climb.Hours(Facts.Up / Numbers.Paces[Gait.Faster].Speed, [Facts.Walk("anna"), Facts.Pace("anna", Gait.Faster)]);
        var onTheSummit = climb.Body.Climber("anna");
        climb.Hours(Facts.Down / Numbers.Paces[Gait.RestStep].Speed);

        Assert.Equal((Tiredness.ProfoundlyTired, Gait.RestStep), (onTheSummit.Tiredness, onTheSummit.Pace));
        Assert.Equal(Tiredness.ProfoundlyTired, climb.Body.Climber("anna").Tiredness);
    }

    [Fact]
    public void LetsAClimberProfoundlyTiredOnTheSummitRestStepDownBeforeTheyreExhausted()
    {
        var climb = Facts.Hike([new("anna", Facts.Summit, Fatigue: Numbers.ProfoundlyTired)]);

        climb.Hours(Facts.Down / Numbers.Paces[Gait.RestStep].Speed, [Facts.Walk("anna")]);

        var view = climb.Body.Climber("anna");
        Assert.Equal((Tiredness.ProfoundlyTired, Gait.RestStep), (view.Tiredness, view.Pace));
    }
}

public class BodyFactsRestWaterFoodAndSleepTests
{
    private static readonly BodyNumbers Numbers = Facts.Numbers;

    [Fact]
    public void RestsAnExhaustedClimberAtTheSouthColBelowTheDeathZoneWithinTheHoursTheyStay()
    {
        var stay = Facts.Range("time.south-col-stay");
        var rest = Facts.Hike([new("anna", Facts.SouthCol, Fatigue: 1)]);

        rest.Hours(stay.Min);

        Assert.True(Facts.SouthCol < Numbers.DeathZone);
        Assert.Equal(Tiredness.Fresh, rest.Body.Climber("anna").Tiredness);
        Assert.True(Numbers.Recovery <= Facts.Fact("time.south-col-stay"));
    }

    [Fact]
    public void CostsAClimberWhatTheSourcesMeasuredOfThirstHungerAndShortNights()
    {
        var dehydration = Facts.Range("body.dehydration-effect");
        var eaten = Facts.Range("body.energy-intake-share");

        // A climber 1% of their body mass past the threshold does 8–11% less work.
        Assert.True(Numbers.Water.Cost >= dehydration.Min);
        Assert.True(Numbers.Water.Cost <= dehydration.Max);
        // Short of a day's energy, they do as much less as climbers given no carbohydrate.
        Assert.Equal(Facts.Fact("body.carbohydrate-effect"), Numbers.Food.Cost);
        // Hungry once they're shorter than a day of eating only 50–70% of what they spend leaves them.
        Assert.True(Numbers.Food.HungryAfter >= 1 - eaten.Max / 100);
        Assert.True(Numbers.Food.HungryAfter <= 1 - eaten.Min / 100);
        // Sleepy once the last 24 hours have left them no more sleep than acute sleep loss.
        Assert.Equal(24 - Facts.Fact("body.acute-sleep-loss"), Numbers.Sleep.SleepyAfter);
    }
}

public class BodyFactsOxygenTests
{
    [Fact]
    public void HandsTheOxygenSystemABottlesLitresAndPressureTheFewestBottlesAClimbTakesAndTheRegulatorsHighestFlow()
    {
        var oxygen = new BodyFacts(Facts.Knowledge).OxygenNumbers();

        Assert.Equal(
            new OxygenNumbers(
                BottleLitres: Facts.Fact("oxygen.bottle-litres"),
                BottlePressure: Facts.Fact("oxygen.bottle-pressure"),
                Bottles: Facts.Range("oxygen.bottles-per-climb").Min,
                MaximumFlow: Facts.Fact("oxygen.regulator-maximum")),
            oxygen);
        Assert.True(oxygen.BottleLitres > 0 && oxygen.BottlePressure > 0 && oxygen.Bottles > 0 && oxygen.MaximumFlow > 0);
    }
}

using Everest.Core;
using Everest.Core.Debrief;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Debrief;

using Kit = Everest.Physics.Kit;

/// <summary>Today's debrief.test.ts, the same cases, on the C# debrief the Godot game shows (#488).</summary>
public class ClimbDebriefTests
{
    private const double Hour = 3600;

    private static readonly TextFile Words = TextFile.Parse(Repository.Text("content/debrief.json"));
    private static readonly ClimbDebrief English = new(Words.In(Language.English), 6);
    private static readonly Kit Checked = new(true, true, true);

    /// <summary>A page of the logbook: a clean climb out of the Icefall at 05:30, unless it says otherwise.</summary>
    private static LogPage Page(double unclipped = 0, double exposed = 0, double underSeracs = 0, double stopped = 0,
        double? arrived = 5.5 * Hour, double? died = null, double? evacuated = null) =>
        new("player", unclipped, exposed, underSeracs, stopped, arrived, died, evacuated);

    private static DebriefFacts Facts(LogPage? page = null, IReadOnlyList<Fall>? falls = null, IReadOnlyList<Strike>? strikes = null,
        Kit? kit = null, string? sherpa = null, IReadOnlyList<Injury>? injuries = null, ColdView? cold = null) =>
        new(page ?? Page(), falls ?? [], strikes ?? [], "player", kit ?? Checked, sherpa, injuries, cold);

    private static Fall Held(double drop) => new(1, drop, 3, 1, true);

    private static Fall Unheld(double drop, double impact) => new(2, drop, impact, impact, false);

    private static DebriefLine? Line(DebriefSaid said, string label) => said.Lines.FirstOrDefault(line => line.Label == label);

    private static string? Value(DebriefSaid said, string label) => Line(said, label)?.Value;

    [Fact]
    public void ItCallsAClimbClippedInWhereverItMatteredCleanOutBeforeTheSun()
    {
        var said = English.Of(Facts(Page(unclipped: 600)));

        Assert.Equal(Tone.Good, said.Verdict.Tone);
        Assert.Equal("verdict.clean", said.Verdict.Key);
        Assert.Contains("clean", said.Verdict.Text);
        Assert.Equal("05:30, before the sun was on the ice", Value(said, "Out of the Icefall"));
        Assert.Equal("05:30", Line(said, "Out of the Icefall")?.Short);
        Assert.Equal("10 min", Value(said, "Unclipped on the route"));
        Assert.Equal("none", Value(said, "Unclipped where a slip was a fall"));
    }

    [Fact]
    public void ItCountsTheFallsTheRopeCaughtAndSaysItSavedThem()
    {
        var said = English.Of(Facts(falls: [Held(2), Held(4)]));

        Assert.Equal(Tone.Good, said.Verdict.Tone);
        Assert.Contains("2 times", said.Verdict.Text);
        Assert.Equal("2", Value(said, "Times the rope caught you"));
    }

    [Theory]
    [InlineData("en", false, "You fell without a rope to catch you.")]
    [InlineData("ru", true, "Ты сорвался без страховки.")]
    public void AnUnropedFallWarnsEvenWithoutRecordedExposure(string language, bool ropeAlsoCaught, string words)
    {
        Fall[] falls = ropeAlsoCaught ? [Held(2), Unheld(1, 3)] : [Unheld(1, 3)];
        var locale = Language.Of(language)!;
        var said = new ClimbDebrief(Words.In(locale), 6).Of(Facts(Page(unclipped: 30), falls: falls));

        Assert.Equal("verdict.lucky", said.Verdict.Key);
        Assert.Equal(Tone.Warn, said.Verdict.Tone);
        Assert.Contains(words, said.Verdict.Text);
        Assert.Equal("1", Assert.Single(said.Lines, line => line.Key == "unroped-falls").Value);
    }

    [Fact]
    public void ItTellsAClimberUnclippedWhereASlipWasAFallThatTheyWereLucky()
    {
        var said = English.Of(Facts(Page(unclipped: 900, exposed: 150)));

        Assert.Equal(Tone.Warn, said.Verdict.Tone);
        Assert.Contains("2 min", said.Verdict.Text);
        var exposed = Line(said, "Unclipped where a slip was a fall");
        Assert.Equal(("2 min", Tone.Bad), (exposed?.Value, exposed?.Tone));
    }

    [Fact]
    public void ItTellsAClimberOutAfterTheSunThatTheyWereLateAndHowLongTheyStoodUnderTheSeracs()
    {
        var said = English.Of(Facts(Page(arrived: 9 * Hour, underSeracs: 1800, stopped: 45)));

        Assert.Equal(Tone.Warn, said.Verdict.Tone);
        Assert.Equal("verdict.late", said.Verdict.Key);
        Assert.Equal("09:00, with the sun on the ice", Value(said, "Out of the Icefall"));
        Assert.Equal(Tone.Warn, Line(said, "Out of the Icefall")?.Tone);
        Assert.Equal("30 min", Value(said, "Under the seracs"));
        var stopped = Line(said, "Of it, standing still");
        Assert.Equal(("under a minute", Tone.Bad), (stopped?.Value, stopped?.Tone));
    }

    [Fact]
    public void ItNamesASeracThatKilledTheClimberAndTheHour()
    {
        var strike = new Strike("seracs", HazardKind.Serac, 9, 4 * Hour, ["player"], ["player"]);
        var said = English.Of(Facts(Page(arrived: null, died: 4 * Hour), strikes: [strike]));

        Assert.True(said.Dead);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Equal("died.serac", said.Verdict.Key);
        Assert.Contains("serac", said.Verdict.Text);
        Assert.Equal("04:00", Value(said, "Died at"));
        Assert.Equal("1", Value(said, "Ice and snow that came down near you"));
    }

    [Fact]
    public void ItSaysHowFarAnUnropedFallWasWhenAFallKilledTheClimber()
    {
        var said = English.Of(Facts(Page(arrived: null, died: 5 * Hour, exposed: 30), falls: [Unheld(26.4, 22)]));

        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Equal("died.fall", said.Verdict.Key);
        Assert.Contains("26 m", said.Verdict.Text);
        Assert.Equal("1", Value(said, "Falls with no rope to hold you"));
    }

    [Theory]
    [InlineData("en", false, "18 m while clipped in", "Fatal impact")]
    [InlineData("ru", true, "18 м, оставаясь пристёгнутым", "Смертельный удар")]
    public void ItReportsTheFatalImpactWhenTheClimberWasClippedIn(string language, bool earlierUnroped, string words, string badge)
    {
        var clipped = new Fall(3, 18.4, 22, Impact: 22, Held: true);
        Fall[] falls = earlierUnroped ? [Unheld(31.3, 5), clipped] : [clipped];
        var locale = Language.Of(language)!;
        var debrief = new ClimbDebrief(Words.In(locale), 6);
        var facts = Facts(Page(arrived: null, died: 5 * Hour), falls: falls) with { LethalLanding = 22 };
        var said = debrief.Of(facts);

        Assert.True(said.Dead);
        Assert.Equal("died.fall-held", said.Verdict.Key);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Contains(words, said.Verdict.Text);

        var screens = TextFile.Parse(Repository.Text("content/screens.json")).In(locale);
        Assert.Equal(badge, screens.Say($"debrief.{said.Verdict.Key}"));
    }

    [Theory]
    [InlineData("en", false, "died.fall", "You fell 4 m,")]
    [InlineData("ru", true, "died.fall-crampon", "4 м на расстегнувшейся кошке")]
    public void ItReportsTheFinalFatalUnclippedLandingAfterALongerEarlierFall(
        string language, bool looseCrampon, string verdict, string words)
    {
        var earlier = new Fall(1, 31.3, 5, Impact: 5, Held: false, Broke: true, TwoOn: true);
        var latest = new Fall(3, 4.4, 22, Impact: 22, Held: false, LooseCrampon: looseCrampon);
        var debrief = new ClimbDebrief(Words.In(Language.Of(language)!), 6);
        var facts = Facts(Page(arrived: null, died: 5 * Hour), falls: [earlier, latest]) with { LethalLanding = 22 };

        var said = debrief.Of(facts);

        Assert.True(said.Dead);
        Assert.Equal(verdict, said.Verdict.Key);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Contains(words, said.Verdict.Text);
    }

    [Fact]
    public void ItDoesNotAttributeADeathToAnOlderClippedImpact()
    {
        var older = new Fall(1, 18.4, 22, Impact: 22, Held: true);
        var latest = Unheld(4.4, 6);
        var facts = Facts(Page(arrived: null, died: 5 * Hour), falls: [older, latest]) with { LethalLanding = 22 };

        var said = English.Of(facts);

        Assert.Equal("died.fall", said.Verdict.Key);
        Assert.Contains("You fell 4 m,", said.Verdict.Text);
    }

    [Theory]
    [InlineData("en", false, "You died during the climb. The log does not confirm the cause.", "Cause unconfirmed")]
    [InlineData("ru", true, "Ты погиб во время восхождения. Журнал не подтверждает причину.", "Причина не подтверждена")]
    public void ItDoesNotInventAnUnropedFallWhenTheDeathHasNoRecordedCause(
        string language, bool earlierClipped, string words, string badge)
    {
        Fall[] falls = earlierClipped ? [Held(7) with { Impact = 5 }] : [];
        var locale = Language.Of(language)!;
        var debrief = new ClimbDebrief(Words.In(locale), 6);
        var facts = Facts(Page(arrived: null, died: 5 * Hour), falls: falls) with { LethalLanding = 22 };

        var said = debrief.Of(facts);

        Assert.True(said.Dead);
        Assert.Equal("died.unknown", said.Verdict.Key);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Equal(words, said.Verdict.Text);

        var screens = TextFile.Parse(Repository.Text("content/screens.json")).In(locale);
        Assert.Equal(badge, screens.Say($"debrief.{said.Verdict.Key}"));
    }

    [Theory]
    [InlineData("en", "You died during the climb. The log does not confirm the cause.", "Cause unconfirmed")]
    [InlineData("ru", "Ты погиб во время восхождения. Журнал не подтверждает причину.", "Причина не подтверждена")]
    public void ItDoesNotBlameAHistoricalUnropedFallAfterALaterSurvivedClippedLanding(
        string language, string words, string badge)
    {
        var earlier = Unheld(12, 9);
        var later = Held(7) with { Impact = 5 };
        var locale = Language.Of(language)!;
        var debrief = new ClimbDebrief(Words.In(locale), 6);
        var facts = Facts(Page(arrived: null, died: 5 * Hour), falls: [earlier, later]) with { LethalLanding = 22 };

        var said = debrief.Of(facts);

        Assert.True(said.Dead);
        Assert.Equal("died.unknown", said.Verdict.Key);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Equal(words, said.Verdict.Text);

        var screens = TextFile.Parse(Repository.Text("content/screens.json")).In(locale);
        Assert.Equal(badge, screens.Say($"debrief.{said.Verdict.Key}"));
        Assert.Equal("1", Assert.Single(said.Lines, line => line.Key == "unroped-falls").Value);
    }

    [Theory]
    [InlineData("en", "You died during the climb. The log does not confirm the cause.", "Cause unconfirmed")]
    [InlineData("ru", "Ты погиб во время восхождения. Журнал не подтверждает причину.", "Причина не подтверждена")]
    public void ItDoesNotBlameARecordedZeroImpactFallForADeath(string language, string words, string badge)
    {
        var fall = Unheld(21, 0) with { Broke = true, TwoOn = true };
        var locale = Language.Of(language)!;
        var debrief = new ClimbDebrief(Words.In(locale), 6);
        var facts = Facts(Page(arrived: null, died: 5 * Hour), falls: [fall]) with { LethalLanding = 22 };

        var said = debrief.Of(facts);

        Assert.True(said.Dead);
        Assert.Equal("died.unknown", said.Verdict.Key);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Equal(words, said.Verdict.Text);
        var screens = TextFile.Parse(Repository.Text("content/screens.json")).In(locale);
        Assert.Equal(badge, screens.Say($"debrief.{said.Verdict.Key}"));
        Assert.Equal("1", Assert.Single(said.Lines, line => line.Key == "unroped-falls").Value);
    }

    [Fact]
    public void ItDoesNotUseTheDropOfAZeroImpactFallForTheFallbackDeathVerdict()
    {
        var earlier = Unheld(4.4, 6);
        var later = Unheld(21, 0);
        var facts = Facts(Page(arrived: null, died: 5 * Hour), falls: [earlier, later]) with { LethalLanding = 22 };

        var said = English.Of(facts);

        Assert.Equal("died.fall", said.Verdict.Key);
        Assert.Contains("You fell 4 m,", said.Verdict.Text);
        Assert.Equal("2", Value(said, "Falls with no rope to hold you"));
    }

    [Fact]
    public void ItNamesTheColdAsWhatKilledAClimberWhoFroze()
    {
        var said = English.Of(Facts(Page(arrived: null, died: 14 * Hour), cold: new ColdView(24, [FrostPart.Face], true)));

        Assert.True(said.Dead);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Contains("The cold killed you", said.Verdict.Text);
        Assert.Contains("get into a tent", said.Verdict.Text);
        Assert.Equal("face", Value(said, "Frostbite"));
        Assert.Equal(["face"], Line(said, "Frostbite")?.Items);
    }

    [Fact]
    public void ItTellsAClimberWhoMadeItWithFrostbiteWhatItFrozeAndThatItStays()
    {
        var said = English.Of(Facts(cold: new ColdView(36.2, [FrostPart.Face, FrostPart.Fingers], false)));

        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Contains("froze your face and fingers", said.Verdict.Text);
        Assert.Equal("face and fingers", Value(said, "Frostbite"));
        var warm = English.Of(Facts(cold: new ColdView(37, [], false)));
        Assert.Null(Value(warm, "Frostbite"));
        Assert.Contains("clean", warm.Verdict.Text);
    }

    [Fact]
    public void ItListsTheChecksSkippedAtBaseCampAndSaysEverythingWasCheckedWhenItWas()
    {
        var all = Line(English.Of(Facts()), "Gear check at Base Camp");
        var skipped = Line(English.Of(Facts(kit: new Kit(false, false, true))), "Gear check at Base Camp");

        Assert.Equal(("everything checked", Tone.Good), (all?.Value, all?.Tone));
        Assert.Empty(all?.Items ?? ["?"]);
        Assert.Equal(("skipped: crampons, headlamp", Tone.Bad), (skipped?.Value, skipped?.Tone));
        Assert.Equal(["crampons", "lamp"], skipped?.Items);
    }

    [Fact]
    public void ItTracesAFatalFallOnALooseCramponBackToTheCheckSkippedAtBaseCamp()
    {
        var said = English.Of(Facts(
            Page(arrived: null, died: 5 * Hour, exposed: 30),
            falls: [Unheld(18.2, 20) with { LooseCrampon = true }],
            kit: Checked with { Crampons = false }));

        Assert.Contains("18 m", said.Verdict.Text);
        Assert.Contains("crampon", said.Verdict.Text);
        Assert.Contains("Base Camp", said.Verdict.Text);
    }

    [Fact]
    public void ItSaysHowTheTrainingEventsWent()
    {
        var collapse = new Strike("serac-collapse", HazardKind.Serac, 9, 4 * Hour, [], [], true);
        var said = English.Of(Facts(strikes: [collapse], falls: [Held(4) with { Broke = true, Pulled = true }]));

        Assert.Equal("you were clear of it", Value(said, "Serac collapse ahead (training)"));
        Assert.Equal("the rope held you, and your partner pulled you out", Value(said, "Ladder broke under you (training)"));
        Assert.Null(Value(English.Of(Facts()), "Ladder broke under you (training)"));
    }

    [Fact]
    public void ItNamesPembaWhenItWasHeWhoPulledThePlayerOut()
    {
        var fall = Held(4) with { Broke = true, Pulled = true, PulledBy = ["pemba"] };
        var said = English.Of(Facts(falls: [fall], sherpa: "pemba"));
        var byAPartner = English.Of(Facts(falls: [fall with { PulledBy = ["teammate"] }], sherpa: "pemba"));

        Assert.Equal("the rope held you, and Pemba pulled you out", Value(said, "Ladder broke under you (training)"));
        Assert.Equal("the rope held you, and your partner pulled you out", Value(byAPartner, "Ladder broke under you (training)"));
    }

    [Fact]
    public void ItTracesADeathOffALadderThatBrokeBackToTheRopeThatWasNotClipped()
    {
        var said = English.Of(Facts(Page(arrived: null, died: 5 * Hour), falls: [Unheld(30, 24) with { Broke = true }]));

        Assert.Contains("The ladder broke under you", said.Verdict.Text);
        Assert.Contains("30 m", said.Verdict.Text);
        Assert.Equal("no rope held you", Value(said, "Ladder broke under you (training)"));
    }

    [Fact]
    public void ItSaysALadderSlidOffItsLipWithTwoOnItAndTracesADeathToTheRule()
    {
        var slid = Held(4) with { Broke = true, TwoOn = true, Pulled = true, PulledBy = ["pemba"] };
        var said = English.Of(Facts(falls: [slid], sherpa: "pemba"));
        var died = English.Of(Facts(Page(arrived: null, died: 5 * Hour), falls: [Unheld(30, 24) with { Broke = true, TwoOn = true }]));

        Assert.Equal("the rope held you, and Pemba pulled you out", Value(said, "Ladder slid off its edge with two of you on it"));
        Assert.Null(Value(said, "Ladder broke under you (training)"));
        Assert.Contains("two of you", died.Verdict.Text);
        Assert.Contains("one at a time", died.Verdict.Text);
        Assert.Contains("30 m", died.Verdict.Text);
    }

    [Fact]
    public void ItWritesHoursAsHoursAndMinutes()
    {
        Assert.Equal("2 h 5 min", Value(English.Of(Facts(Page(unclipped: 2 * Hour + 5 * 60))), "Unclipped on the route"));
    }

    private static readonly Injury Leg = new(InjuryPart.Leg, InjuryKind.Fracture, 2, true, true, 0);

    [Fact]
    public void ItNamesTheInjuriesAndTracesAClimbThatEndedOnARescuersBackToTheFallWithNoRope()
    {
        var said = English.Of(Facts(
            Page(arrived: null, evacuated: 9 * Hour, unclipped: 120),
            falls: [Unheld(4.2, 9)],
            injuries: [Leg with { Kind = InjuryKind.OpenFracture }]));

        Assert.False(said.Dead);
        Assert.Equal(Tone.Bad, said.Verdict.Tone);
        Assert.Equal("verdict.evacuated", said.Verdict.Key);
        Assert.Contains("fell 4 m with no rope", said.Verdict.Text);
        Assert.Contains("an open fracture of the leg", said.Verdict.Text);
        Assert.Contains("carried down", said.Verdict.Text);
        Assert.Equal("09:00", Value(said, "Carried into Base Camp at"));
        Assert.Equal("an open fracture of the leg", Value(said, "Injuries"));
        Assert.Equal(["open-fracture.leg"], Line(said, "Injuries")?.Items);
        Assert.Null(Value(said, "Out of the Icefall"));
    }

    [Fact]
    public void ItSaysAClimbThatReachedTheCampOnASprainWasANearThing()
    {
        var said = English.Of(Facts(falls: [Unheld(2, 6)], injuries: [Leg with { Kind = InjuryKind.Sprain, Tourniquet = false }]));

        Assert.Equal(Tone.Warn, said.Verdict.Tone);
        Assert.Contains("a sprained ankle", said.Verdict.Text);
        Assert.Contains("2 m", said.Verdict.Text);
        Assert.Equal("a sprained ankle", Value(said, "Injuries"));
    }

    [Theory]
    [InlineData("en", true, "You were carried down with a broken leg. The climb ends here.")]
    [InlineData("ru", true, "Тебя снесли вниз. Травмы за это восхождение: перелом ноги. Восхождение закончилось.")]
    [InlineData("en", false, "Injuries from this climb: a broken leg.")]
    [InlineData("ru", false, "Травмы за это восхождение: перелом ноги.")]
    public void ItReportsTheRecordedInjuriesWhenThereWasNoUnropedFall(string language, bool evacuated, string words)
    {
        var debrief = new ClimbDebrief(Words.In(Language.Of(language)!), 6);
        var page = evacuated ? Page(arrived: null, evacuated: 5 * Hour) : Page();
        Fall[] falls = evacuated ? [Held(7) with { Impact = 13 }] : [];
        var said = debrief.Of(Facts(page, falls: falls, injuries: [Leg]));

        Assert.Equal(evacuated ? "verdict.evacuated" : "verdict.hurt", said.Verdict.Key);
        Assert.Equal(evacuated ? Tone.Bad : Tone.Warn, said.Verdict.Tone);
        Assert.Equal(words, said.Verdict.Text);
    }

    [Theory]
    [InlineData("en", false, "Injuries from this climb: a sprained ankle.")]
    [InlineData("ru", true, "Тебя снесли вниз. Травмы за это восхождение: перелом ноги. Восхождение закончилось.")]
    public void ItDoesNotBlameARecordedZeroImpactFallForAnInjury(string language, bool evacuated, string words)
    {
        var debrief = new ClimbDebrief(Words.In(Language.Of(language)!), 6);
        var page = evacuated ? Page(arrived: null, evacuated: 5 * Hour) : Page();
        var injury = evacuated ? Leg : Leg with { Kind = InjuryKind.Sprain, Tourniquet = false };
        var said = debrief.Of(Facts(page, falls: [Unheld(1, 0), Held(4) with { Impact = 13 }], injuries: [injury]));

        Assert.Equal(evacuated ? "verdict.evacuated" : "verdict.hurt", said.Verdict.Key);
        Assert.Equal(words, said.Verdict.Text);
        Assert.Equal("1", Assert.Single(said.Lines, line => line.Key == "unroped-falls").Value);
    }

    [Fact]
    public void ItKeepsTheDropOfTheUnropedLandingWithAnImpact()
    {
        var injury = Leg with { Kind = InjuryKind.Sprain, Tourniquet = false };
        var said = English.Of(Facts(falls: [Unheld(7, 0), Unheld(2, 6)], injuries: [injury]));

        Assert.Contains("a fall of 2 m", said.Verdict.Text);
        Assert.Equal("2", Value(said, "Falls with no rope to hold you"));
    }

    [Theory]
    [InlineData("en", "Injuries from this climb: a broken leg.", "Hurt")]
    [InlineData("ru", "Травмы за это восхождение: перелом ноги.", "Травма")]
    public void ItReportsTheRecordedArrivalEvenWithAPreviousFallAndFracture(
        string language, string words, string badge)
    {
        var locale = Language.Of(language)!;
        var debrief = new ClimbDebrief(Words.In(locale), 6);
        var facts = Facts(Page(arrived: 9 * Hour), falls: [Unheld(4.2, 9)], injuries: [Leg]);

        var said = debrief.Of(facts);

        Assert.False(said.Dead);
        Assert.Equal("verdict.hurt", said.Verdict.Key);
        Assert.Equal(Tone.Warn, said.Verdict.Tone);
        Assert.Equal(words, said.Verdict.Text);

        var screens = TextFile.Parse(Repository.Text("content/screens.json")).In(locale);
        Assert.Equal(badge, screens.Say($"debrief.{said.Verdict.Key}"));
    }

    [Fact]
    public void ItListsEachInjuryAndSaysNoneOfAClimberWhoIsWhole()
    {
        var both = English.Of(Facts(falls: [Unheld(5, 10)], injuries: [Leg with { Part = InjuryPart.Arm }, Leg with { Kind = InjuryKind.Sprain }]));

        Assert.Equal("a broken arm, a sprained ankle", Value(both, "Injuries"));
        Assert.Null(Value(English.Of(Facts()), "Injuries"));
    }

    [Fact]
    public void ItSaysItInRussianToo()
    {
        var russian = new ClimbDebrief(Words.In(Language.Russian), 6);
        var said = russian.Of(Facts(Page(arrived: null, evacuated: 9 * Hour), falls: [Unheld(4, 9)], injuries: [Leg]));

        Assert.Contains("перелом ноги", said.Verdict.Text);
        Assert.Equal("перелом ноги", Value(said, "Травмы"));
    }

    [Fact]
    public void ItRoundsADropOfHalfAMetreUpAsTodaysGameDoes()
    {
        var said = English.Of(Facts(Page(arrived: null, died: 5 * Hour), falls: [Unheld(12.5, 15)]));

        Assert.Contains("13 m", said.Verdict.Text);
    }

    /// <summary>Russian and English are equals: the debrief's words and the camps' have every text in both.</summary>
    [Theory]
    [InlineData("content/debrief.json")]
    [InlineData("content/camps.json")]
    public void ItsFilesSayEverythingInBothLanguages(string path)
    {
        var file = TextFile.Parse(Repository.Text(path));

        Assert.Equal(file.In(Language.English).Names.Order(), file.In(Language.Russian).Names.Order());
    }
}

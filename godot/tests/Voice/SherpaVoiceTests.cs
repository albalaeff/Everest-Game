using System.Text.Json;
using System.Text.RegularExpressions;
using Everest.Agents;
using Everest.Core;
using Everest.Core.Coach;
using Everest.Core.Voice;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Voice;

/// <summary>Pemba's voice (#212), ported from today's src/interface/sherpa-voice.ts with its tests:
/// the same lines at the same moments, and on a seed the same draws as today's game.</summary>
public class SherpaVoiceTests
{
    private static readonly IReadOnlyDictionary<string, object> Fills = new Dictionary<string, object>
    {
        ["flow"] = 1.1,
        ["least"] = 8.0,
        ["most"] = 21.0,
        ["fallYear"] = "2012",
        ["avalancheYear"] = "2014",
        ["stormYear"] = "1996",
        ["quakeYear"] = "2015",
        ["fieldAltitude"] = 5700.0,
        ["campAltitude"] = 5880.0,
        ["camp2Altitude"] = 6400.0,
        ["water"] = 3.3,
        ["clientLeast"] = 6.0,
        ["clientMost"] = 8.0,
        ["crossLeast"] = 30.0,
        ["crossMost"] = 40.0,
        ["firstYear"] = "1953",
        ["firstTime"] = "11:30",
        ["kamiRita"] = 32.0,
        ["lhakpa"] = 11.0,
        ["babuHours"] = 21.0,
    };

    private static readonly TextFile Lines = TextFile.Parse(Repository.Text("content/sherpa.json"));
    private static readonly Texts English = Lines.In(Language.English);

    /// <summary>The parts of the route he has lines for, in the order a climb goes through them.</summary>
    private static readonly string[] Parts = ["popcorn", "maze", "football-field", "upper-icefall", "western-cwm"];

    [Fact]
    public void SetsOffWithTheClocksTimeThenKeepsQuietWhileNothingHappens()
    {
        var climb = new Listening();

        var first = climb.Voice.Line(climb.World, 1.0 / 60);
        climb.Play(10);

        Assert.Equal("set-off", first?.Cue);
        Assert.False(first?.Urgent);
        Assert.Matches(@"^03:00\. .*\bcold\b", first?.Words);
        Assert.Equal(["set-off"], climb.Cues);
    }

    [Fact]
    public void KeepsALineUpAsLongAsItTakesToRead()
    {
        var climb = new Listening();

        var first = climb.Voice.Line(climb.World, 1.0 / 60)!;
        var reading = 1.2 + first.Words.Split(' ').Length / 2.6;

        Assert.Equal(first.Name, climb.Play(reading - 0.3));
        Assert.Null(climb.Play(0.6));
    }

    [Fact]
    public void CutsInAtOnceWithAWarningTheCoachShowsAndLetsItBeRead()
    {
        var climb = new Listening();
        climb.Play(1);

        climb.World.Tip = CoachTip.Unclipped;
        var now = climb.Play(1.0 / 60);
        climb.Play(2);
        climb.World.Tip = null;
        climb.Play(6);

        Assert.Equal("unclipped", CueOf(now));
        Assert.Equal(["set-off", "unclipped"], climb.Cues);
    }

    [Fact]
    public void CutsInWhenAGustComesAndTheLadderTwistsAndAsHeGoesPast()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Tip = CoachTip.Gust;
        climb.Play(4);
        climb.World.Tip = CoachTip.LadderTwist;
        climb.Play(4);
        climb.World.Tip = null;
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Passing };
        climb.Play(4);

        Assert.Equal(["set-off", "gust", "twist", "passing"], climb.Cues);
    }

    [Fact]
    public void SaysTheWeatherAsItComesAStormAtOnceAndTheSkyClearing()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Sky = HazardWeather.Cloud;
        climb.Play(12);
        climb.World.Sky = HazardWeather.Snow;
        climb.Play(12);
        climb.World.Sky = HazardWeather.Storm;
        climb.Play(2);
        Assert.Equal("weather-storm", climb.Cues[^1]);
        climb.Play(10);
        climb.World.Sky = HazardWeather.Clear;
        climb.Play(12);

        Assert.Equal(["set-off", "weather-cloud", "weather-snow", "weather-storm", "weather-clearing"], climb.Cues);
    }

    [Fact]
    public void SaysTheSameWarningAgainOnlyAfterAWhileTheNextOfItsLines()
    {
        var climb = new Listening();
        climb.Play(8);
        foreach (var seconds in new[] { 5.0, 15, 5 })
        {
            climb.World.Tip = CoachTip.Careless;
            climb.Play(4);
            climb.World.Tip = null;
            climb.Play(seconds);
        }
        var careless = climb.Heard.Where(name => CueOf(name) == "careless").ToList();
        var lines = LinesOf("careless");
        var first = lines.IndexOf(careless[0]);

        Assert.Equal([lines[first], lines[(first + 1) % lines.Count]], careless);
    }

    [Fact]
    public void SaysAPartOfTheRouteOnceAfterAQuietMomentThenTwoOfItsFactsAndStories()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Part = "popcorn";
        climb.Play(1);
        var early = climb.Cues.Count;
        climb.Play(60);
        climb.World.Part = "maze";
        climb.Play(1);
        climb.World.Part = "popcorn";
        climb.Play(30);
        var told = climb.Cues.Skip(2).Take(2).ToList();

        Assert.Equal(1, early);
        Assert.Equal("popcorn", climb.Cues[1]);
        Assert.Equal(2, told.Count(cue => Regex.IsMatch(cue, "^(?:fact|story)-")));
        Assert.Equal(climb.Cues.Count, climb.Cues.Distinct().Count());
    }

    [Fact]
    public void FillsHisFactsWithTheNumbersHeIsHandedOnAnyClimb()
    {
        var said = new[] { 1, 2, 3, 4, 5, 6 }.SelectMany(seed => Climbing(seed)).ToList();

        Assert.DoesNotContain(said, line => line.Words.Contains('{'));
        Assert.Equal(
            "Every spring the Icefall Doctors fix this route. 8 to 21 ladders, depends on the year.",
            said.First(line => line.Cue == "fact-ladders").Words);
    }

    [Fact]
    public void PicksByTheSeedWhatHeTellsAsTodaysGameDoesSoTwoClimbsDontSoundAlike()
    {
        var climbs = new[] { 1, 2, 3, 4, 5, 6 }.Select(seed => Climbing(seed).Select(line => line.Name).ToList()).ToList();
        var stories = climbs.Select(names => string.Join(",", names.Where(name => Regex.IsMatch(name, "^(?:fact|story)-")))).ToList();

        Assert.Equal(climbs[0], Climbing(1).Select(line => line.Name));
        Assert.Equal(climbs.Count, stories.Distinct().Count());
        Assert.True(climbs.Select(names => names[0]).Distinct().Count() > 1);
    }

    /// <summary>The lines today's game says on the same climb, a minute in each part of the route and
    /// four more of quiet (recorded from src/interface/sherpa-voice.ts into todays-lines.json).</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(12345)]
    [InlineData(987654321)]
    public void SaysWhatTodaysGameSaysOnTheSameSeed(double seed)
    {
        using var today = JsonDocument.Parse(Repository.Text("godot/tests/Voice/todays-lines.json"));
        var expected = today.RootElement.GetProperty($"climb-{seed}").EnumerateArray().Select(name => name.GetString()!).ToList();
        var climb = new Listening(seed);
        climb.Play(8);
        foreach (var part in Parts)
        {
            climb.World.Part = part;
            climb.Play(60);
        }
        climb.Play(240);

        Assert.Equal(expected, climb.Heard);
    }

    [Fact]
    public void TellsAJokeAfterAQuietMinuteAtMostOneAMinuteNeverTwice()
    {
        var climb = new Listening();

        climb.Play(5 * 60);
        var jokes = climb.Cues.Where(cue => cue.StartsWith("joke-", StringComparison.Ordinal)).ToList();

        Assert.Equal(4, jokes.Count);
        Assert.Equal(4, jokes.Distinct().Count());
    }

    [Fact]
    public void SaysWhatHeDoesTheFirstLadderTheLineHeHoldsAndHisRestAndGoingOn()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Pemba = new VoiceClimber { Ladder = "block" };
        climb.Play(4);
        climb.World.Pemba = new VoiceClimber();
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Holding, Ladder = "block", Client = "player" };
        climb.Play(5);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Resting, Ladder = null, RestLeft = 600 };
        climb.Play(5);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Leading, Client = null, RestLeft = null };
        climb.Play(5);

        Assert.Equal(["set-off", "first-ladder", "holding", "safe", "going-on"], climb.Cues);
    }

    [Fact]
    public void SaysSoWhenThePlayerCrossesALadderHeHoldsWithoutASlipTwiceAClimbAtMost()
    {
        var climb = new Listening();
        climb.Play(8);
        void Crossing(bool slip)
        {
            climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Holding, Ladder = "long", Client = "player" };
            climb.World.Player = new VoiceClimber { Ladder = "long" };
            climb.Play(slip ? 1 : 3);
            if (slip)
            {
                climb.World.Player = new VoiceClimber { Ladder = "long", Falling = true, Hanging = true };
                climb.Play(2);
                climb.World.Player = new VoiceClimber { Ladder = "long" };
                climb.Play(1);
            }
            climb.World.Player = new VoiceClimber();
            climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Leading, Ladder = null, Client = null };
            climb.Play(25);
        }

        Crossing(true);
        Crossing(false);
        Crossing(false);
        Crossing(false);
        var good = climb.Heard.Where(name => CueOf(name) == "good-crossing").ToList();

        Assert.Equal(2, good.Count);
        Assert.Equal(2, good.Distinct().Count());
    }

    [Fact]
    public void SaysHeHasThePlayerWhenTheyHangNearToClimbWhenHesFarAndCountsAsHeHauls()
    {
        var near = new Listening();
        near.Play(8);
        near.World.Player = new VoiceClimber { Falling = true, Hanging = true };
        near.World.PembaAlong = 12;
        near.Play(1);
        near.World.Pemba = new VoiceClimber { Hauling = true };
        near.Play(4);
        var far = new Listening();
        far.Play(8);
        far.World.PembaAlong = 40;
        far.World.Player = new VoiceClimber { Falling = true, Hanging = true };
        far.Play(1);

        Assert.Equal(["rescue-coming", "pulling"], near.Cues.Skip(1));
        Assert.Equal(["climb-yourself"], far.Cues.Skip(1));
    }

    [Fact]
    public void SaysAFallenLadderIsTheirsToHaulPullsAndSaysWhenItsLashedAgain()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Tip = CoachTip.LadderBroken;
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Raising };
        climb.Play(8);
        climb.World.Pemba = new VoiceClimber { Hauling = true };
        climb.Play(8);
        climb.World.Tip = null;
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Leading };
        climb.World.Pemba = new VoiceClimber();
        climb.Play(8);

        Assert.Equal(["broken", "raising", "set-back"], climb.Cues.Skip(1));
    }

    [Fact]
    public void TellsNoStoryWhileHeHaulsALadderBackAndSaysItsLashedTheMomentItIs()
    {
        var climb = new Listening();
        climb.Play(8);
        climb.World.Part = "maze";
        climb.Play(14);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Raising };
        climb.World.Pemba = new VoiceClimber { Hauling = true };
        climb.Play(11);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Leading };
        climb.World.Pemba = new VoiceClimber();
        var lashed = climb.Play(0.1);
        climb.Play(20);

        Assert.Equal(["maze", "raising", "set-back"], climb.Cues.Skip(1).Take(3));
        Assert.Equal("set-back", CueOf(lashed));
        Assert.Contains(climb.Cues.Skip(4), cue => Regex.IsMatch(cue, "^(?:fact|story)-"));
    }

    [Fact]
    public void SaysNoPlacesLineWhileThePlayerHangsAndHeGoesToThemButOnceTheyRest()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Part = "maze";
        climb.World.Player = new VoiceClimber { Falling = true, Hanging = true };
        climb.World.PembaAlong = 12;
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Rescuing, Client = "player" };
        climb.Play(20);
        var hanging = climb.Cues.Skip(1).ToList();
        climb.World.Player = new VoiceClimber();
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Resting, RestLeft = 600 };
        climb.Play(20);

        Assert.Equal(["rescue-coming"], hanging);
        Assert.Equal(["safe", "maze"], climb.Cues.Skip(2).Take(2));
    }

    [Fact]
    public void SaysTheLaddersLashedOnceTheWarningUpIsReadHoweverLongItTakes()
    {
        var climb = new Listening();
        climb.Play(8);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Raising };
        climb.World.Pemba = new VoiceClimber { Hauling = true };
        climb.Play(10);

        climb.World.Tip = CoachTip.Lamp;
        climb.Play(1.0 / 60);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Leading };
        climb.World.Pemba = new VoiceClimber();
        climb.Play(12);

        Assert.Equal(["raising", "lamp", "set-back"], climb.Cues.Skip(1));
    }

    [Fact]
    public void SaysNothingOfALadderSetBackWhenHeStoppedHoldingItsRopeBeforeAnyoneHauled()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Raising };
        climb.Play(4);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Waiting };
        climb.Play(8);

        Assert.DoesNotContain("set-back", climb.Cues);
    }

    [Fact]
    public void LaughsAtASlipTheRopeHeldAndHasNothingToSayOnceHesDead()
    {
        var climb = new Listening();
        climb.Play(8);

        climb.World.Player = new VoiceClimber { Falls = [new Fall(9, 2, 3, Impact: 0, Held: true)] };
        climb.Play(1);
        climb.World.Pemba = new VoiceClimber { Dead = true };
        climb.World.Tip = CoachTip.Unclipped;
        var dead = climb.Play(5);

        Assert.Equal(["slip-held"], climb.Cues.Skip(1));
        Assert.Null(dead);
    }

    [Fact]
    public void SaysTheArrivalsLineForTheCampAndHisName()
    {
        var climb = new Listening();

        Assert.Contains(climb.Voice.Arrival(), LinesOf("camp-1").Select(name => English.Say(name)));
        Assert.Equal("Pemba", climb.Voice.Name);
    }

    [Fact]
    public void SpeaksRussianOnceToldTo()
    {
        var climb = new Listening();
        var english = climb.Voice.Line(climb.World, 1.0 / 60)!;

        var again = climb.Voice.Speak(Lines.In(Language.Russian), "03:00")!;
        var next = climb.Voice.Line(climb.World, 1.0 / 60);

        Assert.Equal("Пемба", climb.Voice.Name);
        Assert.Equal(english.Name, again.Name);
        Assert.Matches("^03:00\\. [а-яё]", again.Words.ToLowerInvariant());
        Assert.Same(again, next);
    }

    [Fact]
    public void SaysHesComingToAClientWhoLiesHurtAndNothingOfThePlaceMeanwhile()
    {
        var climb = new Listening();
        climb.Play(8);
        climb.World.Part = "popcorn";
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Reaching, Client = "player" };
        climb.Play(30);

        Assert.Contains("hurt-coming", climb.Cues);
        Assert.DoesNotContain("popcorn", climb.Cues);
    }

    [Fact]
    public void SaysTheAnchorTheTourniquetTheSplintTheHaulTheCarryAndBaseCampAsEachBegins()
    {
        var climb = new Listening();
        climb.Play(8);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Reaching, Client = "player" };
        climb.Play(4);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Anchoring };
        climb.World.Pemba = new VoiceClimber { Helping = new Helping(RescueKind.Anchor, "player", 0.1) };
        climb.Play(8);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Treating };
        climb.World.Due = AidKind.Tourniquet;
        climb.World.Pemba = new VoiceClimber { Helping = new Helping(RescueKind.Aid, "player", 0.1) };
        climb.Play(8);
        climb.World.Due = AidKind.Splint;
        climb.Play(8);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.HaulingOut };
        climb.World.Due = null;
        climb.World.Pemba = new VoiceClimber { Hauling = true, Helping = new Helping(RescueKind.LineHaul, "player", 0.1) };
        climb.Play(8);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Carrying };
        climb.World.Pemba = new VoiceClimber { Carrying = "player" };
        climb.Play(8);
        climb.World.Sherpa = climb.World.Sherpa with { Doing = SherpaDoing.Evacuated };
        climb.World.Pemba = new VoiceClimber();
        climb.Play(8);

        Assert.Equal(["set-off", "hurt-coming", "anchor", "tourniquet", "splint", "haul-out", "on-my-back", "base-camp"], climb.Cues);
    }

    [Fact]
    public void NamesEveryWarningTheVoiceTakesFromTheCoachAsContentWritesIt()
    {
        foreach (var tip in Enum.GetValues<CoachTip>())
        {
            Assert.Matches("^[a-z]+(-[a-z0-9]+)*$", Readouts.Word(tip));
        }
        Assert.Equal("serac-crack", Readouts.Word(CoachTip.SeracCrack));
        Assert.Equal("casualty-no-first-aid", Readouts.Word(CoachTip.CasualtyNoFirstAid));
    }

    /// <summary>A climb on <paramref name="seed"/>: a minute in each part of the route, and what he said.</summary>
    private static List<SherpaLine> Climbing(double seed)
    {
        var climb = new Listening(seed);
        climb.Play(8);
        foreach (var part in Parts)
        {
            climb.World.Part = part;
            climb.Play(60);
        }
        return climb.Said;
    }

    private static string CueOf(string? name) => name is null ? "" : name[..name.LastIndexOf('.')];

    private static List<string> LinesOf(string cue) => [.. English.Names.Where(name => name.Contains('.') && CueOf(name) == cue)];

    /// <summary>The climb as a test sets it, frame by frame.</summary>
    private sealed class FakeWorld : ISherpaWorld
    {
        public SherpaView Sherpa { get; set; } = new("pemba", SherpaDoing.Waiting, null, null, null);

        public VoiceClimber Pemba { get; set; } = new();

        public VoiceClimber Player { get; set; } = new();

        public double Along { get; set; } = 10;

        public double PembaAlong { get; set; } = 14;

        public string? Part { get; set; } = "moraine";

        public bool UnderSeracs { get; set; }

        public bool FirstLight { get; set; }

        public string Clock => "03:00";

        public CoachTip? Tip { get; set; }

        public HazardWeather Sky { get; set; } = HazardWeather.Clear;

        public AidKind? Due { get; set; }

        public AidKind? AidDue(string climber) => Due;
    }

    /// <summary>A voice and its world on a climb's seed, played a sixtieth of a second a frame, with
    /// what was up: the lines said, their names and their cues.</summary>
    private sealed class Listening(double seed = 1)
    {
        public FakeWorld World { get; } = new();

        public SherpaVoice Voice { get; } = new(English, Fills, seed);

        public List<SherpaLine> Said { get; } = [];

        public List<string> Heard => [.. Said.Select(line => line.Name)];

        public List<string> Cues => [.. Heard.Select(CueOf)];

        public string? Play(double seconds)
        {
            string? line = null;
            for (var frame = 0; frame < Math.Floor(seconds * 60 + 0.5); frame += 1)
            {
                var up = Voice.Line(World, 1.0 / 60);
                line = up?.Name;
                if (up is not null && (Said.Count == 0 || !ReferenceEquals(Said[^1], up)))
                {
                    Said.Add(up);
                }
            }
            return line;
        }
    }
}

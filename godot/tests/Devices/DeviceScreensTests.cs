using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Content;
using Everest.Core;
using Everest.Core.Devices;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Devices;

/// <summary>The devices' screens worked as today's are (#486): the GPS watch's reading and its pages,
/// the sun clock, the readings' words, Base Camp on the radio, the radio's talk, the weather meter's
/// screens, the tracker's menu, the segment digits and the caps' long presses.</summary>
public class DeviceScreensTests
{
    private static readonly Texts English = TextFile.Parse(ContentFiles.Text("devices.json")).In(Language.English);
    private static readonly Texts Russian = TextFile.Parse(ContentFiles.Text("devices.json")).In(Language.Russian);

    /// <summary>A route of 3 km drawn on 600 m of ground, between a camp that ends 10 m along it and one
    /// that starts at 610 m, from 5,300 m to 5,900 m, in three parts (today's test).</summary>
    private static readonly GpsWatch Watch = new(new GpsRoute(3000, 10, 610, 5300, 5900,
        [new PartData("moraine", 0, 110), new PartData("popcorn", 110, 410), new PartData("cwm", 410, 620)]));

    /// <summary>An hour out of camp at 04:00, a third of the way along and 150 m up.</summary>
    private static readonly GpsPlace AnHourOut = new(210, 5450, true, 3600, 4 * 3600);

    private static CallScene Scene(HazardWeather weather = HazardWeather.Clear, int laddersDown = 0) =>
        new("popcorn", 5450.4, weather, -7.25, new SunReading(SunState.Cold, 1, 5, 0), laddersDown, 1500, []);

    [Fact]
    public void TheWatchSaysHowFarAlongAndUpItsWearerIs()
    {
        var fix = Watch.Reading(AnHourOut);
        Assert.True(fix.Fix);
        Assert.Equal(1000, fix.Done, 9);
        Assert.Equal(2000, fix.Left, 9);
        Assert.Equal(150, fix.Climbed, 9);
        Assert.Equal(450, fix.ToClimb, 9);
        Assert.Equal("popcorn", fix.Part);
        Assert.Equal(150, fix.Rate!.Value, 9);
        Assert.Equal(6 * 3600, fix.Arrival!.Value, 6);
    }

    [Fact]
    public void TheWatchGivesNoPaceBeforeThereIsATrackNorAtTheTop()
    {
        Assert.Null(Watch.Reading(AnHourOut with { Along = 12, Altitude = 5300, Elapsed = 60 }).Rate);
        var waiting = Watch.Reading(AnHourOut with { Along = 6, Altitude = 5300 });
        Assert.Equal(0, waiting.Done);
        Assert.Null(waiting.Arrival);
        var top = Watch.Reading(AnHourOut with { Along = 610, Altitude = 5900 });
        Assert.Equal(0, top.Left, 9);
        Assert.Null(top.Rate);
        Assert.Equal("cwm", top.Part);
        Assert.False(Watch.Reading(AnHourOut with { Sky = false }).Fix);
        Assert.Equal("cwm", Watch.Reading(AnHourOut with { Along = 700 }).Part);
    }

    [Fact]
    public void TheSunClockCountsDownToTheSunAndSaysHowWarmTheIceIs()
    {
        var sun = new SunClock(new WarmthHours(6, 14, 20));
        Assert.Equal(new SunReading(SunState.Cold, 3, 0, 0), sun.At(3 * 3600));
        Assert.Equal(new SunReading(SunState.Cold, 1, 4, 0), sun.At(4 * 3600 + 55 * 60 + 30));
        Assert.Equal(0.5, sun.At(10 * 3600).Warmth, 9);
        Assert.Equal(SunState.Cooling, sun.At(17 * 3600).State);
        Assert.Equal(new SunReading(SunState.Cold, 9, 0, 0), sun.At(21 * 3600));
        Assert.Equal(6 * 3600, sun.Sunrise);
    }

    [Theory]
    [InlineData(5450.49, "5,450 m", "5\u00a0450 м")]
    [InlineData(5450.5, "5,451 m", "5\u00a0451 м")]
    [InlineData(5451.5, "5,452 m", "5\u00a0452 м")]
    public void TheClimbAndWatchShowTheSameAltitude(double metres, string english, string russian)
    {
        Assert.Equal(english, DeviceReadouts.Altitude(English, metres));
        Assert.Equal(russian, DeviceReadouts.Altitude(Russian, metres));
        Assert.Equal(english, $"{Readouts.Altitude(Language.English, metres)} m");
        Assert.Equal(russian, $"{Readouts.Altitude(Language.Russian, metres)} м");
    }

    [Fact]
    public void ReadingsAreWrittenAsTheLanguageWritesThem()
    {
        Assert.Equal("−7.2 °C", DeviceReadouts.Temperature(Language.English, -7.25, 1));
        Assert.Equal("−7,2 °C", DeviceReadouts.Temperature(Language.Russian, -7.25, 1));
        Assert.Equal("0 °C", DeviceReadouts.Temperature(Language.English, -0.4));
        Assert.Equal("5,450 m", DeviceReadouts.Altitude(English, 5450.4));
        Assert.Equal("5\u00a0450 м", DeviceReadouts.Altitude(Russian, 5450.4));
        Assert.Equal("950 m", DeviceReadouts.Distance(English, 950));
        Assert.Equal("1.5 km", DeviceReadouts.Distance(English, 1460));
        Assert.Equal("1:02:05", DeviceReadouts.Timer(3725.9));
        Assert.Equal(3, DeviceReadouts.Round(2.5));
        Assert.Equal(-2, DeviceReadouts.Round(-2.5));
    }

    [Fact]
    public void BaseCampAnswersEachPhraseFromTheMountain()
    {
        var baseCamp = new BaseCampCalls(English);
        RadioCall Call(string phrase, bool heard = true) => new(1, 4 * 3600 + 5 * 60, Section.Player, RadioChannel.BaseCamp, phrase, heard);
        Assert.Equal("Base Camp, I'm at the Popcorn, 5,450 m.", baseCamp.Said("position", Scene()));
        Assert.Equal(["Loud and clear."], baseCamp.Answer(Call("radio-check"), Scene()));
        Assert.Equal(["Copy: the Popcorn, 5,450 m, at 04:05. It's in the log."], baseCamp.Answer(Call("position"), Scene()));
        Assert.Equal(
            ["Clear over the Icefall, hardly any wind.", "It's −7.2 °C here at Base Camp.", "The sun reaches the ice in 1 h 05 min. Be out of the Icefall before it."],
            baseCamp.Answer(Call("conditions"), Scene()));
        Assert.Equal(["The route is open to Camp 1. You have about 1.5 km to go."], baseCamp.Answer(Call("route"), Scene()));
        Assert.StartsWith("A ladder is down", baseCamp.Answer(Call("route"), Scene(laddersDown: 1))[0]);
        Assert.Equal(["Only static. Nothing gets out from down here."], baseCamp.Answer(Call("help", heard: false), Scene()));
        Assert.Equal(["Say again?"], baseCamp.Answer(Call("sing"), Scene()));
        Assert.Equal("База, я на участке «Попкорн», 5\u00a0450 м.", new BaseCampCalls(Russian).Said("position", Scene()));
    }

    [Fact]
    public void AForecastDayIsALineOfItsSkiesWindAndConfidence()
    {
        var day = new ForecastDay(1, [
            new ForecastPeriod(24 * 3600, 1, HazardWeather.Clear, -10, 12),
            new ForecastPeriod(30 * 3600, 1, HazardWeather.Clear, -5, 23),
            new ForecastPeriod(36 * 3600, 1, HazardWeather.Snow, -4, 18),
        ], Confidence.Medium);
        Assert.Equal("Tomorrow: clear, snow by afternoon, wind up to 25 km/h. Fairly sure.", new BaseCampCalls(English).ForecastOf(day));
        var still = day with { Periods = [day.Periods[0]], Confidence = null };
        Assert.Equal("Tomorrow: clear all day, wind up to 10 km/h. Not sure.", new BaseCampCalls(English).ForecastOf(still));
    }

    [Fact]
    public void TheRadioSendsWhileAPhraseIsSaidAndHearsTheAnswerAMomentLater()
    {
        var talk = new RadioTalk(new BaseCampCalls(English), 0);
        talk.Pick(1);
        Assert.Equal("position", talk.Phrase);
        talk.Pick(-2);
        Assert.Equal("help", talk.Phrase);
        talk.Pick(1);
        Assert.Equal("radio-check", talk.Phrase);
        Assert.Equal("radio-check", talk.Say(Scene()));
        Assert.Equal(RadioAir.Tx, talk.Air);
        Assert.Equal(RadioWho.You, talk.Lines[0].Who);
        Assert.Equal("Base Camp, radio check.", talk.Lines[0].Words);
        var calls = new[] { new RadioCall(1, 0, Section.Player, RadioChannel.BaseCamp, "radio-check", true) };
        Assert.False(talk.Hear(calls, () => Scene(), 0.5));
        Assert.Equal(2, talk.Lines.Count);
        Assert.Null(talk.Lines[1].Words);
        Assert.False(talk.Hear(calls, () => Scene(), 0.6));
        Assert.Equal(RadioAir.Idle, talk.Air);
        Assert.True(talk.Hear(calls, () => Scene(), 0.2));
        Assert.Equal("Loud and clear.", talk.Lines[1].Words);
        Assert.Equal(RadioAir.Rx, talk.Air);
        talk.Hear(calls, () => Scene(), RadioTalk.HeardSeconds);
        Assert.Equal(RadioAir.Idle, talk.Air);
    }

    [Fact]
    public void StaticOpensNoSquelchAndTheTalkKeepsItsLastLines()
    {
        var talk = new RadioTalk(new BaseCampCalls(English), 0);
        var calls = new List<RadioCall>();
        for (var said = 0; said < 5; said++)
        {
            talk.Say(Scene());
            calls.Add(new RadioCall(said, 0, Section.Player, RadioChannel.BaseCamp, "radio-check", false));
            Assert.False(talk.Hear(calls, () => Scene(), 2));
        }
        Assert.Equal(RadioTalk.LogLines, talk.Lines.Count);
        Assert.Equal(RadioWho.Static, talk.Lines[^1].Who);
        Assert.Equal(RadioAir.Idle, talk.Air);
    }

    [Fact]
    public void TheWatchTurnsItsPagesAndPausesItsActivity()
    {
        var pages = new WatchPages();
        var fix = new LastFix(Watch.Reading(AnHourOut), 5450, 100, 50, 300);
        pages.Locate(0.1, false, () => fix);
        Assert.Same(fix, pages.Fix);
        pages.Press("up", 0, 600);
        Assert.Equal(WatchPage.Time, pages.Page);
        pages.Press("down", 0, 600);
        pages.Press("down", 0, 600);
        Assert.Equal(WatchPage.Map, pages.Page);
        pages.Press("back", 0, 600);
        Assert.Equal(WatchPage.Altitude, pages.Page);
        pages.Track(0.5);
        pages.Press("start", 3600, 600);
        Assert.True(pages.Paused);
        Assert.Equal(3600, pages.Timer(5000));
        var later = new LastFix(Watch.Reading(AnHourOut with { Along = 310, Elapsed = 5000 }), 5500, 150, 70, 400);
        pages.Locate(0.6, false, () => later);
        Assert.Equal(1000, pages.Done(later.Reading), 9);
        pages.Track(0.66);
        Assert.Equal(0.5, pages.Recorded[0].To);
        pages.Press("start", 5000, 600);
        Assert.False(pages.Paused);
        Assert.Equal(3600, pages.Timer(5000));
        Assert.Equal(1000, pages.Done(later.Reading), 9);
        Assert.Equal(400.0 / 600, pages.Recorded[1].From, 9);
    }

    [Fact]
    public void TheWatchDoesNotSubtractDownhillMovementWhileItsActivityIsPaused()
    {
        var pages = new WatchPages();
        var before = new LastFix(Watch.Reading(AnHourOut), 5450, 100, 50, AnHourOut.Along);
        pages.Locate(0.6, false, () => before);
        pages.Press("start", 3600, 600);

        var down = new LastFix(Watch.Reading(AnHourOut with { Along = 110, Elapsed = 5000 }), 5400, 60, 25, 110);
        pages.Locate(0.6, false, () => down);
        Assert.Equal(1000, pages.Done(down.Reading), 9);

        pages.Press("start", 5000, 600);
        Assert.Equal(1000, pages.Done(down.Reading), 9);
        Assert.Equal(3600, pages.Timer(5000));

        var later = Watch.Reading(AnHourOut with { Along = 150, Elapsed = 5060 });
        Assert.Equal(1200, pages.Done(later), 9);
    }

    [Fact]
    public void TheWatchKeepsTheRecordedRouteWhenTheClimberBacktracks()
    {
        var pages = new WatchPages();

        pages.Track(0.65);
        pages.Track(0.40);
        Assert.Equal(0.65, Assert.Single(pages.Recorded).To);

        pages.Track(0.70);
        Assert.Equal(0.70, Assert.Single(pages.Recorded).To);
    }

    [Fact]
    public void TheWatchRecordsDownhillAfterResumingWithoutFillingThePausedGap()
    {
        var pages = new WatchPages();
        pages.Track(0.25);
        pages.Press("start", 3600, 600);

        var fix = new LastFix(Watch.Reading(AnHourOut with { Along = 450 }), 5450, 100, 50, 450);
        pages.Locate(0.6, false, () => fix);
        pages.Track(0.75);
        pages.Press("start", 5000, 600);
        pages.Track(0.50);
        pages.Track(0.60);

        Assert.Collection(pages.Recorded,
            first => Assert.Equal((0.0, 0.25), (first.From, first.To)),
            resumed => Assert.Equal((0.50, 0.75), (resumed.From, resumed.To)));
    }

    [Fact]
    public void TheWatchStartsTheResumedTrackAtItsFirstLiveFix()
    {
        var pages = new WatchPages();
        var before = new LastFix(Watch.Reading(AnHourOut with { Along = 150 }), 5450, 100, 50, 150);
        pages.Locate(0.6, false, () => before);
        pages.Track(0.25);
        pages.Press("start", 3600, 600);

        var lost = before with { Reading = before.Reading with { Fix = false }, Along = 450 };
        pages.Locate(0.6, false, () => lost);
        Assert.Same(before, pages.Fix);
        pages.Press("start", 5000, 600);
        pages.Track(0.25);
        Assert.False(pages.Paused);
        Assert.Single(pages.Recorded);

        var regained = new LastFix(Watch.Reading(AnHourOut with { Along = 480 }), 5500, 160, 70, 480);
        pages.Locate(0.6, false, () => regained);
        pages.Track(0.8);
        var later = regained with { Along = 510 };
        pages.Locate(0.6, false, () => later);
        pages.Track(0.85);

        Assert.Collection(pages.Recorded,
            first => Assert.Equal((0.0, 0.25), (first.From, first.To)),
            resumed => Assert.Equal((0.8, 0.85), (resumed.From, resumed.To)));
    }

    [Theory]
    [InlineData(false, 480, 510)]
    [InlineData(true, 480, 510)]
    [InlineData(false, 100, 130)]
    public void TheWatchExcludesThePausedGapFromDistanceWhenResumingWithoutAFix(bool pauseAgain, int along, int next)
    {
        var pages = new WatchPages();
        var before = new LastFix(Watch.Reading(AnHourOut with { Along = 250 }), 5450, 100, 50, 250);
        pages.Locate(0.6, false, () => before);
        pages.Track(250.0 / 600);
        pages.Press("start", 3600, 600);

        pages.Locate(0.6, false, () => before with { Reading = before.Reading with { Fix = false } });
        pages.Press("start", 5000, 600);
        Assert.Equal(before.Reading.Done, pages.Done(before.Reading), 9);
        if (pauseAgain)
        {
            pages.Press("start", 5010, 600);
        }

        var regained = new LastFix(Watch.Reading(AnHourOut with { Along = along }), 5500, 160, 70, along);
        pages.Locate(0.6, false, () => regained);
        if (pauseAgain)
        {
            pages.Press("start", 5020, 600);
        }
        pages.Track(along / 600.0);
        Assert.Equal(before.Reading.Done, pages.Done(regained.Reading), 9);

        var later = regained with { Reading = Watch.Reading(AnHourOut with { Along = next }), Along = next };
        pages.Locate(0.6, false, () => later);
        pages.Track(next / 600.0);
        Assert.Equal(before.Reading.Done + later.Reading.Done - regained.Reading.Done, pages.Done(later.Reading), 9);
    }

    [Fact]
    public void TheWatchKeepsItsLastFixWithoutTheSky()
    {
        var pages = new WatchPages();
        var seen = new LastFix(Watch.Reading(AnHourOut), 5450, 100, 50, 300);
        pages.Locate(1, false, () => seen);
        pages.Locate(1, false, () => seen with { Reading = seen.Reading with { Fix = false }, Altitude = 5400 });
        Assert.Equal(5450, pages.Fix!.Altitude);
    }

    [Fact]
    public void TheMeterSettlesOnTheWindAndKeepsItsStrongestAndAverage()
    {
        var meter = new MeterScreens(0);
        var wind = new WindNow(20, 50, false, 0);
        Assert.Equal("SPd", meter.Figures(-10, -20));
        meter.Read(1, wind);
        Assert.Equal(20 * (1 + 0.08 * Math.Sin(1.9) + 0.05 * Math.Sin(5.3 + 1)), meter.Shown, 9);
        Assert.Equal(((int)DeviceReadouts.Round(meter.Shown)).ToString(), meter.Figures(-10, -20));
        meter.Press("right");
        Assert.Equal(MeterScreen.Max, meter.Screen);
        meter.Feel(0.1, 1);
        meter.Read(5, wind);
        Assert.True(meter.Gusting);
        Assert.True(meter.Strongest > 40);
        meter.Press("right");
        meter.Press("right");
        meter.Read(1, wind);
        Assert.Equal("−10.2", meter.Figures(-10.25, -20));
        meter.Press("left");
        meter.Press("left");
        meter.Press("left");
        meter.Press("left");
        meter.Read(1, wind);
        Assert.Equal("−20", meter.Figures(-10.25, -20.4));
    }

    [Fact]
    public void TheMeterSwitchesOffAndStartsAfreshOnAgain()
    {
        var meter = new MeterScreens(0);
        meter.Read(2, new WindNow(30, 30, false, 0));
        meter.SwitchOff();
        Assert.Equal(" ", meter.Figures(0, 0));
        Assert.False(meter.Press("right"));
        Assert.True(meter.Press("power"));
        Assert.True(meter.On);
        Assert.Equal(0, meter.Seconds);
        Assert.Equal(0, meter.Strongest);
        Assert.Equal(MeterScreen.Wind, meter.Screen);
    }

    [Fact]
    public void TheTrackerMenuMovesItsBarAndOpensTheForecast()
    {
        var menu = new MessengerMenu();
        var rows = MessengerMenu.Rows(false, true);
        Assert.Equal([MessengerRow.Track, MessengerRow.CheckIn, MessengerRow.Weather, MessengerRow.Forecast], rows);
        menu.Up(rows);
        Assert.Equal(3, menu.Picked(rows));
        Assert.Equal(2, menu.Picked(MessengerMenu.Rows(true, false)));
        Assert.Equal(MessengerRow.Forecast, menu.Ok(rows));
        Assert.Equal(MessengerShows.Forecast, menu.Shows);
        menu.Down(rows);
        menu.Down(rows);
        menu.Down(rows);
        Assert.Equal(2, menu.Day);
        Assert.Null(menu.Ok(rows));
        menu.Back();
        menu.Down(rows);
        Assert.Equal(MessengerRow.Track, menu.Ok(rows));
        Assert.Equal(TrackerCommand.Track, MessengerMenu.Command(MessengerRow.Track));
        Assert.Null(MessengerMenu.Command(MessengerRow.Forecast));
    }

    [Fact]
    public void TheTrackerSaysTheSkyFirstThenTheSos()
    {
        var weather = new TrackerWeather(true, false, null);
        var tracker = new TrackerView(true, 0.5, 3, null, 0, 1, SosState.Sending, false, weather);
        Assert.Equal("tracker.no-sky", MessengerMenu.Status(tracker));
        Assert.Equal("tracker.sos-sending", MessengerMenu.Status(tracker with { Sky = true }));
        Assert.Equal("tracker.weather-asking", MessengerMenu.Status(tracker with { Sky = true, Sos = SosState.None }));
        Assert.Null(MessengerMenu.Status(tracker with { Sky = true, Sos = SosState.None, Sending = 0, Weather = weather with { Asking = false } }));
    }

    [Theory]
    [InlineData(false, 0, false, null)]
    [InlineData(false, 0, true, "tracker.weather-coming")]
    [InlineData(false, 1, false, "tracker.sending")]
    [InlineData(false, 1, true, "tracker.sending")]
    [InlineData(true, 0, false, "tracker.weather-asking")]
    [InlineData(true, 0, true, "tracker.weather-asking")]
    [InlineData(true, 2, false, "tracker.weather-asking")]
    [InlineData(true, 2, true, "tracker.weather-asking")]
    [InlineData(false, -1, false, null)]
    [InlineData(false, int.MinValue, true, "tracker.weather-coming")]
    [InlineData(false, int.MaxValue, true, "tracker.sending")]
    public void TheSkyAndSosTakePriorityOverMessagesAndWeather(bool asking, int sending, bool coming, string? ordinary)
    {
        var weather = new TrackerWeather(asking, coming, null);
        var tracker = new TrackerView(false, 1, 0, null, 0, sending, SosState.None, true, weather);
        Assert.Equal(ordinary, MessengerMenu.Status(tracker));
        Assert.Equal(ordinary, MessengerMenu.Status(tracker with { Sos = (SosState)(-1) }));
        Assert.Equal("tracker.sos-sending", MessengerMenu.Status(tracker with { Sos = SosState.Sending }));
        Assert.Equal("tracker.sos-sent", MessengerMenu.Status(tracker with { Sos = SosState.Sent }));

        foreach (var sos in Enum.GetValues<SosState>())
        {
            Assert.Equal("tracker.no-sky", MessengerMenu.Status(tracker with { Sky = false, Sos = sos }));
        }
    }

    [Theory]
    [InlineData(60, SosState.Sending, null)]
    [InlineData(3, SosState.Sent, "tracker.sos-sent")]
    public void TheTrackerStopsReportingPendingTransmissionsWhenTheBatteryRunsOut(
        double delivery, SosState state, string? status)
    {
        const string climber = "anna";
        var clock = new MountainClock(60);
        var devices = new Everest.Simulation.Devices(
            new DeviceNumbers(Interval: 600, Life: 6, Delivery: delivery, Answer: 300), clock, new OpenGround());
        var scenario = new Scenario(1, [climber], new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", "03:00")),
            [Everest.Simulation.Devices.RuleName] = Everest.Simulation.Devices.StartState(new DeviceStart([climber])),
        });
        var expedition = Expedition.Start(scenario, [clock, devices]);

        expedition.Advance([new Tracker(climber, TrackerCommand.Sos)]);
        var powered = devices.Tracker(climber);
        Assert.True(powered.Charge > 0);
        Assert.Equal(state, powered.Sos);
        Assert.Equal(state == SosState.Sending ? "tracker.sos-sending" : "tracker.sos-sent", MessengerMenu.Status(powered));

        expedition.Advance();
        var depleted = devices.Tracker(climber);
        Assert.Equal(0, depleted.Charge);
        Assert.Equal(state, depleted.Sos);
        Assert.Equal(status, MessengerMenu.Status(depleted));
    }

    private sealed class OpenGround : IDeviceGround
    {
        public DeviceGroundClimber Climber(string id) => new(Dead: false, Hanging: false, Altitude: 5600);
    }

    [Fact]
    public void SegmentDigitsLightTheBarsOfEachCharacterRightAligned()
    {
        var digits = new SegmentDigits(3, 10);
        var bars = digits.Draw("1.5");
        Assert.Equal(3 * 8, bars.Count);
        // The first cell blank, the 1 lighting b and c and its point, the 5 a, c, d, f and g.
        Assert.All(bars.Take(8), bar => Assert.False(bar.Lit));
        Assert.Equal([false, true, true, false, false, false, false, true], bars.Skip(8).Take(8).Select(bar => bar.Lit));
        Assert.Equal([true, false, true, true, false, true, true, false], bars.Skip(16).Take(8).Select(bar => bar.Lit));
        Assert.Equal(3 * (0.54 + 0.24) * 10 + 0.9, digits.Width, 9);
        Assert.Throws<ArgumentException>(() => digits.Draw("1234"));
        Assert.Throws<ArgumentException>(() => digits.Draw("X"));
        Assert.Equal(6, bars[0].Corners.Count);
    }

    [Fact]
    public void ACapHeldLongDoesItsLongPressAndNothingAsItComesUp()
    {
        var caps = new CapPresses(new Dictionary<string, double> { ["sos"] = 3 });
        Assert.Equal([("sos", CapPress.Down)], caps.Step(new HashSet<string> { "sos" }, 0.1));
        Assert.Empty(caps.Step(new HashSet<string> { "sos" }, 2));
        Assert.Equal("sos", caps.Holding!.Value.Cap);
        Assert.Equal([("sos", CapPress.Long)], caps.Step(new HashSet<string> { "sos" }, 1));
        Assert.Null(caps.Holding);
        Assert.Empty(caps.Step(new HashSet<string>(), 0.1));
        caps.Step(new HashSet<string> { "sos", "up" }, 0.1);
        Assert.Equal([("sos", CapPress.Up), ("up", CapPress.Up)], caps.Step(new HashSet<string>(), 0.1));
    }

    [Fact]
    public void TheRadioWarnsOnlyAboutBrokenLaddersStillAhead()
    {
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(1, training: false);
        Expedition.Start(scenario, rules.All);
        var readings = new DeviceReadings(mountain, rules, Section.Player, scenario.Seed);
        var ladder = mountain.Route.Layout.Ladders[0];
        var saved = JsonNode.Parse(rules.Physics.Save().GetRawText())!;
        var broken = saved["ladders"]!.AsArray().First(node => node!["id"]!.GetValue<string>() == ladder.Id)!;
        broken["broke"] = 0;
        broken["free"] = "start";
        rules.Physics.Load(JsonSerializer.SerializeToElement(saved));
        Assert.Equal(LadderCondition.Broken, rules.Physics.LadderCondition(ladder.Id));

        var call = new RadioCall(0, readings.TimeOfDay, Section.Player, RadioChannel.BaseCamp, "route", true);
        var baseCamp = new BaseCampCalls(English);
        rules.Physics.Stand(Section.Player, ladder.From, clipped: false);
        Assert.Equal([English.Say("reply.route.ladder")], baseCamp.Answer(call, readings.Scene));

        rules.Physics.Stand(Section.Player, ladder.To, clipped: false);
        var scene = readings.Scene;
        Assert.Equal(0, scene.LaddersDown);
        Assert.Equal(
            [English.Say("reply.route.open", ("left", DeviceReadouts.Distance(English, scene.Left)))],
            baseCamp.Answer(call, scene));
    }

    [Fact]
    public void TheWatchKeepsItsArrivalEstimateOnTheSameTimelineAcrossMidnight()
    {
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(1, training: false);
        Expedition.Start(scenario, rules.All);
        rules.Clock.Load(MountainClock.StartState(new ClockStart("2026-04-20", "23:49")));
        var route = GpsRoute.Of(mountain.Route);
        rules.Physics.Stand(Section.Player, (route.From + route.To) / 2, clipped: false);
        var readings = new DeviceReadings(mountain, rules, Section.Player, scenario.Seed);
        rules.Clock.Skip(10 * 60);
        var before = readings.Fix.Reading;
        Assert.True(before.Fix);
        Assert.NotNull(before.Arrival);
        Assert.Equal(0, rules.Clock.Day);
        var beforeDawn = readings.ArrivalAfterSunrise(before);
        Assert.NotNull(beforeDawn);
        Assert.True(beforeDawn < 0);

        // Stay in the same place for two minutes: the elapsed time lowers the estimated pace.
        const double wait = 2 * 60;
        rules.Clock.Skip(wait);
        var after = readings.Fix.Reading;

        Assert.Equal(1, rules.Clock.Day);
        Assert.Equal(before.Done, after.Done, 6);
        Assert.NotNull(after.Arrival);
        Assert.Equal(wait * (1 + before.Left / before.Done), after.Arrival!.Value - before.Arrival!.Value, 6);
        // Under the ice the watch keeps this earlier fix. Its sunrise comparison must stay stable.
        Assert.Equal(beforeDawn!.Value, readings.ArrivalAfterSunrise(before)!.Value, 6);
    }

    [Fact]
    public void TheReadingsComeOffTheRunningClimb()
    {
        var mountain = new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var rules = mountain.Rules();
        var scenario = mountain.Scenario(1, training: false);
        Expedition.Start(scenario, rules.All);
        var readings = new DeviceReadings(mountain, rules, Section.Player, scenario.Seed);
        Assert.True(readings.Gps.Fix);
        Assert.True(readings.Altitude > 5000);
        Assert.True(readings.Ground > 100);
        Assert.True(readings.Profile.Count > 10);
        Assert.True(readings.Air < 10);
        Assert.Equal(3, readings.Scene.Forecast.Count);
        Assert.Null(readings.Fetched);
        Assert.Empty(readings.Calls);
        Assert.True(readings.Interval > 60);
        Assert.Contains(readings.Scene.Part, mountain.Route.Parts.Select(part => part.Id));
    }
}

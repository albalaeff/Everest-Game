using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The slope under the devices: Anna on her feet, hanging in a crevasse, or dead.</summary>
internal sealed class DeviceSlope : IDeviceGround
{
    public bool Hanging { get; set; }

    public bool Dead { get; set; }

    public DeviceGroundClimber Climber(string id) => new(Dead, Hanging, 5600);
}

/// <summary>What the devices' tests share: their numbers, Anna's climb, and her presses.</summary>
internal static class Carried
{
    /// <summary>A point every 10 minutes, a battery of 2 hours and a message out in a minute: made
    /// up, to show the rule.</summary>
    public static readonly DeviceNumbers Numbers = new(Interval: 600, Life: 7200, Delivery: 60, Answer: 300);

    public const double Hour = 60 * 60;

    /// <summary>Anna normally sets off at 03:00 on a mountain whose clock runs 60 times faster than play: a
    /// step is three of its seconds, and the clock has taken it by the time the devices read the
    /// hour.</summary>
    public static (Expedition Expedition, Devices Devices, DeviceSlope Slope) Climb(DeviceNumbers? numbers = null, string time = "03:00")
    {
        var clock = new MountainClock(60);
        var slope = new DeviceSlope();
        var devices = new Devices(numbers ?? Numbers, clock, slope);
        var scenario = new Scenario(1, ["anna"], new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", time)),
            [Devices.RuleName] = Devices.StartState(new DeviceStart(["anna"])),
        });
        return (Expedition.Start(scenario, [clock, devices]), devices, slope);
    }

    /// <summary>The expedition's save, through JSON and back, as a resumed climb reads it.</summary>
    public static ExpeditionSave ThroughJson(Expedition expedition) =>
        JsonSerializer.Deserialize<ExpeditionSave>(JsonState.Text(expedition.Save()), JsonState.Options)!;

    public static GameAction Call(string phrase) => new Radio("anna", RadioChannel.BaseCamp, phrase);

    public static GameAction Press(TrackerCommand what) => new Tracker("anna", what);

    public static GameAction Take(HandDevice device) => new DeviceInHand("anna", device);

    /// <summary>Plays <paramref name="seconds"/> of the mountain's time, in whole steps.</summary>
    public static void Pass(Expedition expedition, double seconds)
    {
        for (var played = 0; played < seconds; played += 3)
        {
            expedition.Advance();
        }
    }
}

public class TheRadioTests
{
    [Fact]
    public void KeepsEachCallWithTheMountainsTimeAndSaysItWasHeard()
    {
        var (expedition, devices, _) = Carried.Climb();
        expedition.Advance([Carried.Call("radio-check")]);
        expedition.Advance();
        expedition.Advance([Carried.Call("position")]);

        RadioCall[] calls =
        [
            new(0, 3 * 3600 + 3, "anna", RadioChannel.BaseCamp, "radio-check", true),
            new(2, 3 * 3600 + 9, "anna", RadioChannel.BaseCamp, "position", true),
        ];
        Assert.Equal(calls, devices.Calls);
        Assert.Equal(new RadioView(true), devices.Radio("anna"));
    }

    [Fact]
    public void DoesntGetOutOfACrevasse()
    {
        var (expedition, devices, slope) = Carried.Climb();
        slope.Hanging = true;
        expedition.Advance([Carried.Call("help")]);

        Assert.Equal(new RadioView(false), devices.Radio("anna"));
        Assert.Equal("help", devices.Calls[^1].Phrase);
        Assert.False(devices.Calls[^1].Heard);

        slope.Hanging = false;
        expedition.Advance([Carried.Call("help")]);
        Assert.Equal("help", devices.Calls[^1].Phrase);
        Assert.True(devices.Calls[^1].Heard);
    }

    [Fact]
    public void IsSilentInADeadClimbersHand()
    {
        var (expedition, devices, slope) = Carried.Climb();
        slope.Dead = true;
        expedition.Advance([Carried.Call("radio-check")]);

        Assert.Empty(devices.Calls);
    }
}

public class TheTrackerTests
{
    [Fact]
    public void SetsOffChargedAndOffAndSendsNothing()
    {
        var (expedition, devices, _) = Carried.Climb();
        Carried.Pass(expedition, 1200);

        Assert.Equal(
            new TrackerView(
                Tracking: false,
                Charge: 1,
                Points: 0,
                Last: null,
                CheckIns: 0,
                Sending: 0,
                Sos: SosState.None,
                Sky: true,
                Weather: new TrackerWeather(false, false, null)),
            devices.Tracker("anna"));
    }

    [Fact]
    public void SendsAPointAtOnceAndOneEachIntervalAndItsBatteryRunsDown()
    {
        var (expedition, devices, _) = Carried.Climb();
        expedition.Advance([Carried.Press(TrackerCommand.Track)]);

        var started = devices.Tracker("anna");
        Assert.True(started.Tracking);
        Assert.Equal(1, started.Points);
        Assert.Equal(3 * 3600 + 3, started.Last);

        Carried.Pass(expedition, 1200);
        var tracker = devices.Tracker("anna");
        Assert.Equal(3, tracker.Points);
        Assert.Equal(3 * 3600 + 1203, tracker.Last);
        // 401 steps of three seconds out of a battery of 7,200.
        Expect.Close(1 - 401 * 3 / 7200.0, tracker.Charge, 9);
    }

    [Theory]
    [InlineData(8, 6, "03:00", 9, 1, 10803)]
    [InlineData(12, 9, "03:00", 12, 2, 10812)]
    [InlineData(8, 5, "03:00", 9, 2, 10808)]
    [InlineData(59, 56, "23:59", 60, 2, 86399)]
    public void RecordsTrackPointsOnlyWhileTheBatterySuppliesPower(
        double life, double interval, string time, double elapsed, int points, double last)
    {
        var numbers = Carried.Numbers with { Life = life, Interval = interval };
        var (expedition, devices, _) = Carried.Climb(numbers, time);
        expedition.Advance([Carried.Press(TrackerCommand.Track)]);
        Carried.Pass(expedition, elapsed - 3);

        var flat = devices.Tracker("anna");
        Assert.Equal(0, flat.Charge);
        Assert.Equal(points, flat.Points);
        Expect.Close(last, flat.Last ?? double.NaN, 8);
        expedition.Advance();
        Assert.Equal(flat, devices.Tracker("anna"));
    }

    [Fact]
    public void StopsWhenItsToldToAndWhenItsBatteryIsFlat()
    {
        var (expedition, devices, _) = Carried.Climb();
        expedition.Advance([Carried.Press(TrackerCommand.Track)]);
        expedition.Advance([Carried.Press(TrackerCommand.Stop)]);
        Carried.Pass(expedition, 1200);
        Assert.False(devices.Tracker("anna").Tracking);
        Assert.Equal(1, devices.Tracker("anna").Points);

        expedition.Advance([Carried.Press(TrackerCommand.Track)]);
        Carried.Pass(expedition, 7500);
        var flat = devices.Tracker("anna");
        Assert.Equal(0, flat.Charge);
        Assert.False(flat.Tracking);

        var points = flat.Points;
        expedition.Advance([Carried.Press(TrackerCommand.Track), Carried.Press(TrackerCommand.CheckIn)]);
        Carried.Pass(expedition, 1200);
        var after = devices.Tracker("anna");
        Assert.Equal(points, after.Points);
        Assert.Equal(0, after.CheckIns);
        Assert.Equal(0, after.Sending);
    }

    [Fact]
    public void MissesItsPointsUnderTheIceAndSendsOneAsSoonAsItSeesTheSkyAgain()
    {
        var (expedition, devices, slope) = Carried.Climb();
        expedition.Advance([Carried.Press(TrackerCommand.Track)]);
        slope.Hanging = true;
        Carried.Pass(expedition, 1500);
        Assert.Equal(1, devices.Tracker("anna").Points);
        Assert.False(devices.Tracker("anna").Sky);

        slope.Hanging = false;
        expedition.Advance();
        Assert.Equal(2, devices.Tracker("anna").Points);
        Assert.True(devices.Tracker("anna").Sky);
    }

    [Fact]
    public void TakesItsDeliveryTimeToSendACheckInWithTheSkyOverIt()
    {
        var (expedition, devices, slope) = Carried.Climb();
        expedition.Advance([Carried.Press(TrackerCommand.CheckIn)]);
        Assert.Equal((0, 1), (devices.Tracker("anna").CheckIns, devices.Tracker("anna").Sending));

        slope.Hanging = true;
        Carried.Pass(expedition, 300);
        Assert.Equal((0, 1), (devices.Tracker("anna").CheckIns, devices.Tracker("anna").Sending));

        slope.Hanging = false;
        Carried.Pass(expedition, 60);
        Assert.Equal((1, 0), (devices.Tracker("anna").CheckIns, devices.Tracker("anna").Sending));
    }

    /// <summary>#272.</summary>
    [Fact]
    public void AsksForTheWeatherTheRequestLeavesUnderTheSkyAndTheForecastComesBack()
    {
        var (expedition, devices, slope) = Carried.Climb();
        expedition.Advance([Carried.Press(TrackerCommand.Weather)]);
        expedition.Advance([Carried.Press(TrackerCommand.Weather)]);
        Assert.Equal(new TrackerWeather(true, false, null), devices.Tracker("anna").Weather);
        Assert.Equal(1, devices.Tracker("anna").Sending);

        Carried.Pass(expedition, 60);
        Assert.Equal(new TrackerWeather(false, true, null), devices.Tracker("anna").Weather);
        // Issued as the request reached the service: 03:01 on the first day, for where she was.
        const double issued = 3 * Carried.Hour + 60;

        slope.Hanging = true;
        Carried.Pass(expedition, 600);
        Assert.Null(devices.Tracker("anna").Weather.Arrived);

        slope.Hanging = false;
        Carried.Pass(expedition, 300);
        Assert.Equal(
            new TrackerWeather(false, false, new ArrivedForecast(issued, 5600, 3 * Carried.Hour + 16 * 60)),
            devices.Tracker("anna").Weather);
        Assert.Equal(0, devices.Tracker("anna").CheckIns);
    }

    [Fact]
    public void RaisesOneSosWhichTurnsTheTrackingOnAndGoesOnTrackingForTheDead()
    {
        var (expedition, devices, slope) = Carried.Climb();
        expedition.Advance([Carried.Press(TrackerCommand.Sos)]);
        expedition.Advance([Carried.Press(TrackerCommand.Sos)]);
        var raised = devices.Tracker("anna");
        Assert.Equal((SosState.Sending, 1, true), (raised.Sos, raised.Sending, raised.Tracking));

        Carried.Pass(expedition, 60);
        Assert.Equal((SosState.Sent, 0), (devices.Tracker("anna").Sos, devices.Tracker("anna").Sending));

        slope.Dead = true;
        expedition.Advance([Carried.Press(TrackerCommand.Stop)]);
        var points = devices.Tracker("anna").Points;
        Carried.Pass(expedition, 600);
        Assert.True(devices.Tracker("anna").Tracking);
        Assert.Equal(points + 1, devices.Tracker("anna").Points);
    }

    [Theory]
    [InlineData(4, 5, SosState.Sending, 1)]
    [InlineData(4, 4, SosState.Sent, 0)]
    [InlineData(6, 6, SosState.Sent, 0)]
    [InlineData(10, 10, SosState.Sent, 0)]
    public void AnSosCanOnlySendWhileTheBatterySuppliesPower(
        double life, double delivery, SosState expected, int pending)
    {
        var numbers = Carried.Numbers with { Life = life, Delivery = delivery };
        var (expedition, devices, _) = Carried.Climb(numbers);
        expedition.Advance([Carried.Press(TrackerCommand.Sos)]);
        Assert.Equal(SosState.Sending, devices.Tracker("anna").Sos);

        Carried.Pass(expedition, life - 3);

        var flat = devices.Tracker("anna");
        Assert.Equal(0, flat.Charge);
        Assert.Equal((expected, pending), (flat.Sos, flat.Sending));
        expedition.Advance();
        Assert.Equal(flat, devices.Tracker("anna"));
    }

    [Theory]
    [InlineData(8, false)]
    [InlineData(7, true)]
    public void AForecastCanOnlyArriveWhileTheBatterySuppliesPower(double answer, bool arrives)
    {
        var numbers = Carried.Numbers with { Life = 10, Delivery = 3, Answer = answer };
        var (expedition, devices, _) = Carried.Climb(numbers);
        expedition.Advance([Carried.Press(TrackerCommand.Track), Carried.Press(TrackerCommand.Weather)]);
        expedition.Advance();
        expedition.Advance();
        Assert.Equal(new TrackerWeather(false, true, null), devices.Tracker("anna").Weather);

        expedition.Advance();

        var flat = devices.Tracker("anna");
        Assert.Equal(0, flat.Charge);
        Assert.False(flat.Weather.Asking);
        Assert.Equal(!arrives, flat.Weather.Coming);
        Assert.Equal(arrives, flat.Weather.Arrived is not null);
    }

    [Theory]
    [InlineData(10, "03:00", 10810)]
    [InlineData(12, "03:00", 10812)]
    [InlineData(59, "23:59", 86399)]
    public void StampsAForecastReceivedAtBatteryCutoffWithThePoweredTime(double life, string time, double received)
    {
        var numbers = Carried.Numbers with { Life = life, Delivery = 3, Answer = life - 3 };
        var (expedition, devices, _) = Carried.Climb(numbers, time);
        expedition.Advance([Carried.Press(TrackerCommand.Track), Carried.Press(TrackerCommand.Weather)]);
        Carried.Pass(expedition, life - 3);

        var tracker = devices.Tracker("anna");
        Assert.Equal(0, tracker.Charge);
        var forecast = Assert.IsType<ArrivedForecast>(tracker.Weather.Arrived);
        Expect.Close(received, forecast.At, 8);
    }

    [Theory]
    [InlineData(10, "03:00", 10810)]
    [InlineData(12, "03:00", 10812)]
    [InlineData(59, "23:59", 86399)]
    [InlineData(61, "23:59", 86401)]
    public void StampsAForecastRequestSentAtBatteryCutoffWithThePoweredTime(double life, string time, double issued)
    {
        var numbers = Carried.Numbers with { Life = life, Delivery = life };
        var (expedition, devices, _) = Carried.Climb(numbers, time);
        expedition.Advance([Carried.Press(TrackerCommand.Track), Carried.Press(TrackerCommand.Weather)]);
        Carried.Pass(expedition, life - 3);

        var tracker = devices.Tracker("anna");
        Assert.Equal(0, tracker.Charge);
        Assert.Equal(new TrackerWeather(false, true, null), tracker.Weather);
        var incoming = devices.Save().GetProperty("trackers")[0].GetProperty("incoming");
        Expect.Close(issued, incoming.GetProperty("issued").GetDouble(), 8);
    }
}

public class ADeviceInTheHandTests
{
    [Fact]
    public void IsTakenOutAndSeenForAsLongAsItHasBeenHeld()
    {
        var (expedition, devices, _) = Carried.Climb();
        Assert.Equal(new HandView(null, null, 0, null), devices.Hand("anna"));

        expedition.Advance([Carried.Take(HandDevice.Radio)]);
        var taken = devices.Hand("anna");
        Assert.Equal(HandDevice.Radio, taken.Device);
        Assert.Null(taken.Was);
        Assert.Equal(0, taken.Seconds);

        expedition.Advance();
        expedition.Advance();
        Assert.Equal(HandDevice.Radio, devices.Hand("anna").Device);
        Assert.Equal(0.1, devices.Hand("anna").Seconds);
    }

    [Fact]
    public void GoesBackAndTheOneBeforeItIsRememberedWhileTheHandComesDown()
    {
        var (expedition, devices, _) = Carried.Climb();
        expedition.Advance([Carried.Take(HandDevice.Gps)]);
        Carried.Pass(expedition, 30);
        expedition.Advance([Carried.Take(HandDevice.None)]);
        expedition.Advance();

        var hand = devices.Hand("anna");
        Assert.Null(hand.Device);
        Assert.Equal(HandDevice.Gps, hand.Was);
        Assert.Equal(0.05, hand.Seconds);
    }

    [Fact]
    public void ChangesForAnotherAndTakingTheOneInTheHandAgainChangesNothing()
    {
        var (expedition, devices, _) = Carried.Climb();
        expedition.Advance([Carried.Take(HandDevice.Wind)]);
        Carried.Pass(expedition, 30);
        expedition.Advance([Carried.Take(HandDevice.Wind)]);
        Assert.True(devices.Hand("anna").Seconds > 0.4);

        expedition.Advance([Carried.Take(HandDevice.Tracker)]);
        var hand = devices.Hand("anna");
        Assert.Equal(HandDevice.Tracker, hand.Device);
        Assert.Equal(HandDevice.Wind, hand.Was);
        Assert.Equal(0, hand.Seconds);
    }

    [Fact]
    public void SaysHowLongAgoTheyLastSpokeOnTheRadio()
    {
        var (expedition, devices, _) = Carried.Climb();
        expedition.Advance([Carried.Take(HandDevice.Radio), Carried.Call("radio-check")]);
        Assert.Equal(0, devices.Hand("anna").Spoke);

        expedition.Advance();
        Expect.Close(0.05, devices.Hand("anna").Spoke!.Value);
    }

    [Fact]
    public void StaysAsItWasForTheDeadWhoTakeNothingOut()
    {
        var (expedition, devices, slope) = Carried.Climb();
        slope.Dead = true;
        expedition.Advance([Carried.Take(HandDevice.Radio)]);

        Assert.Null(devices.Hand("anna").Device);
    }

    [Fact]
    public void IsEmptyOnASaveFromBeforeDevicesWereHeld()
    {
        var first = Carried.Climb();
        first.Expedition.Advance([Carried.Press(TrackerCommand.Track)]);
        var save = Carried.ThroughJson(first.Expedition);
        var state = JsonNode.Parse(save.Rules[Devices.RuleName].GetRawText())!.AsObject();
        state.Remove("hands");
        state.Remove("step");
        var before = save with { Rules = new Dictionary<string, JsonElement>(save.Rules) { [Devices.RuleName] = JsonState.Parse(state.ToJsonString()) } };

        var clock = new MountainClock(60);
        var devices = new Devices(Carried.Numbers, clock, new DeviceSlope());
        Expedition.Resume(before, [clock, devices]);

        Assert.Equal(new HandView(null, null, 0, null), devices.Hand("anna"));
    }
}

public class TheDevicesStateTests
{
    [Fact]
    public void GoesOnExactlyFromASave()
    {
        var first = Carried.Climb();
        first.Expedition.Advance(
        [
            Carried.Call("radio-check"),
            Carried.Press(TrackerCommand.Track),
            Carried.Press(TrackerCommand.CheckIn),
            Carried.Take(HandDevice.Gps),
        ]);
        Carried.Pass(first.Expedition, 30);
        var save = Carried.ThroughJson(first.Expedition);

        var clock = new MountainClock(60);
        var devices = new Devices(Carried.Numbers, clock, new DeviceSlope());
        var resumed = Expedition.Resume(save, [clock, devices]);
        Carried.Pass(first.Expedition, 900);
        Carried.Pass(resumed, 900);

        Assert.Equal(first.Devices.Tracker("anna"), devices.Tracker("anna"));
        Assert.Equal(first.Devices.Calls, devices.Calls);
        Assert.Equal(first.Devices.Hand("anna"), devices.Hand("anna"));
        Expect.SameJson(first.Expedition.Save(), resumed.Save());
    }

    /// <summary>Not one of today's tests: the steps of Recorded/devices.json, as today's rule played
    /// them for Anna and Pemba, give the same saves, tracker and hand, to the last digit: a
    /// tracker's <c>incoming</c> left out until its first request reaches the service, then the
    /// forecast on its way, then null beside the forecast that came.</summary>
    [Fact]
    public void WritesItsSavesAsTodaysGameDoes()
    {
        var today = Today.Recorded("devices.json");
        var clock = new MountainClock(60);
        var slope = new DeviceSlope();
        var devices = new Devices(Carried.Numbers, clock, slope);
        var scenario = new Scenario(1, ["anna", "pemba"], new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-04-20", "03:00")),
            [Devices.RuleName] = Devices.StartState(new DeviceStart(["anna", "pemba"])),
        });
        var expedition = Expedition.Start(scenario, [clock, devices]);
        var saves = new List<JsonElement>();
        void Keep() => saves.Add(expedition.Save().Rules[Devices.RuleName]);

        expedition.Advance(
        [
            Carried.Call("radio-check"),
            Carried.Press(TrackerCommand.Track),
            Carried.Press(TrackerCommand.CheckIn),
            Carried.Take(HandDevice.Gps),
            new DeviceInHand("pemba", HandDevice.Radio),
        ]);
        Keep();
        Carried.Pass(expedition, 30);
        Keep();
        expedition.Advance([Carried.Press(TrackerCommand.Weather)]);
        Keep();
        Carried.Pass(expedition, 60);
        Keep();
        slope.Hanging = true;
        Carried.Pass(expedition, 30);
        Keep();
        slope.Hanging = false;
        Carried.Pass(expedition, 300);
        Keep();
        expedition.Advance(
        [
            Carried.Press(TrackerCommand.Weather),
            Carried.Take(HandDevice.None),
            Carried.Call("position"),
            new Tracker("pemba", TrackerCommand.Track),
        ]);
        Carried.Pass(expedition, 120);
        Keep();
        expedition.Advance([Carried.Press(TrackerCommand.Sos), Carried.Take(HandDevice.Wind)]);
        Carried.Pass(expedition, 90);
        Keep();
        slope.Dead = true;
        Carried.Pass(expedition, 600);
        Keep();

        Today.Same(today.GetProperty("start"), expedition.Scenario.Start[Devices.RuleName]);
        var recorded = Today.Saves(today);
        Assert.Equal(recorded.Count, saves.Count);
        for (var step = 0; step < saves.Count; step += 1)
        {
            Today.Same(recorded[step], saves[step], $"saves[{step}]");
        }
        Assert.Equal(JsonState.To<TrackerView>(today.GetProperty("tracker")), devices.Tracker("anna"));
        Assert.Equal(JsonState.To<HandView>(today.GetProperty("hand")), devices.Hand("anna"));
        Assert.Equal(JsonState.To<TrackerView>(today.GetProperty("pemba")), devices.Tracker("pemba"));
    }

    [Fact]
    public void KnowsOnlyTheClimbersWhoCarryThem()
    {
        var (_, devices, _) = Carried.Climb();

        Expect.Throws<ArgumentException>(() => devices.Tracker("boris"), "boris carries no devices");
    }

    [Fact]
    public void RefusesNumbersNoTrackerHas()
    {
        var clock = new MountainClock(60);

        Expect.Throws<ArgumentException>(() => new Devices(new DeviceNumbers(0, 1, 1, 1), clock, new DeviceSlope()));
    }
}

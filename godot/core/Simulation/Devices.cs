using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>
/// The electronics a climber carries (#260): a handheld radio and a satellite tracker. A call on
/// the radio gets out unless ice stands between it and Base Camp, as it does for a climber hanging
/// in a crevasse; every call is kept, heard or not, and the page gives Base Camp its answer. A
/// tracker that's tracking sends a point each <c>Interval</c> while it sees the sky, and its battery
/// runs down as it does; a check-in or an SOS takes <c>Delivery</c> seconds of sky to leave. A
/// tracker goes on tracking when its climber can't work it any more: that is what it's carried for.
/// A device is in the hand from the <see cref="DeviceInHand"/> action that takes it out to the one
/// that puts it away (#271), so a teammate and a replay see it: the picture shows it while a hand is
/// free. The rule runs after the slope physics, which says who hangs where, and draws nothing from
/// chance.
/// </summary>
public sealed class Devices : IRule
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "devices";

    // A final slice of charge is converted from a fraction back to seconds.
    private const double BatteryRoundoff = 1e-9;

    /// <summary>The devices a climber carries, in the order their card has them: the handheld radio,
    /// the GPS watch, the pocket weather meter and the satellite tracker. Every
    /// <see cref="HandDevice"/> but its None.</summary>
    public static readonly IReadOnlyList<HandDevice> DeviceKinds = [HandDevice.Radio, HandDevice.Gps, HandDevice.Wind, HandDevice.Tracker];

    private readonly DeviceNumbers _numbers;
    private readonly MountainClock _clock;
    private readonly IDeviceGround _ground;
    private readonly OrderedDictionary<string, TrackerSave> _trackers = new(StringComparer.Ordinal);
    private readonly OrderedDictionary<string, HandSave> _hands = new(StringComparer.Ordinal);
    private List<RadioCall> _kept = [];
    /// <summary>The step the rule last lived through: what the hands' seconds are counted to.</summary>
    private int _step;

    public Devices(DeviceNumbers numbers, MountainClock clock, IDeviceGround ground)
    {
        var (interval, life, delivery, _) = numbers;
        if (!(interval > 0 && life > 0 && delivery >= 0))
        {
            throw new ArgumentException(string.Create(
                CultureInfo.InvariantCulture,
                $"A tracker can't send every {interval} s, last {life} s and deliver in {delivery} s"));
        }
        _numbers = numbers;
        _clock = clock;
        _ground = ground;
    }

    public string Name => RuleName;

    /// <summary>The state a scenario starts the devices in: no hands and no step, which every save
    /// has.</summary>
    public static JsonElement StartState(DeviceStart start) =>
        JsonState.From(new DevicesSave([.. start.Climbers.Select(id => new TrackerSave { Id = id, Charge = 1 })], []));

    public void Load(JsonElement state)
    {
        var save = JsonState.To<DevicesSave>(state);
        _trackers.Clear();
        foreach (var tracker in save.Trackers)
        {
            _trackers[tracker.Id] = tracker;
        }
        _kept = [.. save.Calls];
        _hands.Clear();
        foreach (var (id, hand) in save.Hands ?? new Dictionary<string, HandSave>())
        {
            _hands[id] = hand;
        }
        _step = save.Step ?? 0;
    }

    public JsonElement Save() => JsonState.From(new DevicesSave([.. _trackers.Values], _kept, _hands, _step));

    public void Advance(Moment moment)
    {
        _step = moment.Step;
        foreach (var action in moment.Actions)
        {
            if (action is Radio call)
            {
                Call(moment.Step, call);
            }
            else if (action is Tracker press)
            {
                Work(press);
            }
            else if (action is DeviceInHand hold)
            {
                Hold(hold);
            }
        }
        foreach (var tracker in _trackers.Values)
        {
            Run(tracker);
        }
    }

    /// <summary>Every call made on the radio, in order, heard or not.</summary>
    public IReadOnlyList<RadioCall> Calls => _kept;

    /// <summary>A climber's radio: whether a call would get out from where they are now.</summary>
    public RadioView Radio(string id)
    {
        TrackerOf(id);
        return new RadioView(Sees(id));
    }

    /// <summary>A climber's tracker.</summary>
    public TrackerView Tracker(string id)
    {
        var tracker = TrackerOf(id);
        var outgoing = tracker.Outgoing;
        var raising = outgoing.Any(message => message.Kind == MessageKind.Sos);
        var weather = new TrackerWeather(
            Asking: outgoing.Any(message => message.Kind == MessageKind.Weather),
            Coming: tracker.Incoming.Coming is not null,
            Arrived: tracker.Forecast);
        return new TrackerView(
            Tracking: tracker.Tracking && tracker.Charge > 0,
            Charge: tracker.Charge,
            Points: tracker.Points,
            Last: tracker.Last,
            CheckIns: tracker.CheckIns,
            Sending: outgoing.Count,
            Sos: raising ? SosState.Sending : tracker.Sos ? SosState.Sent : SosState.None,
            Sky: Sees(id),
            Weather: weather);
    }

    /// <summary>A climber's hand: what's in it, what was, and for how long.</summary>
    public HandView Hand(string id)
    {
        TrackerOf(id);
        var hand = _hands.GetValueOrDefault(id);
        var last = _kept.LastOrDefault(call => call.Climber == id);
        double Since(int step) => (_step - step) * SimulationClock.StepSeconds;
        return new HandView(hand?.Device, hand?.Was, Since(hand?.At ?? _step), last is null ? null : Since(last.Step));
    }

    /// <summary>A device taken out, in place of the one in the hand, or put away: by a climber who
    /// can still do it. The one in the hand already stays as it is.</summary>
    private void Hold(DeviceInHand action)
    {
        var climber = action.Climber;
        TrackerOf(climber);
        HandDevice? device = action.Device == HandDevice.None ? null : action.Device;
        var held = _hands.GetValueOrDefault(climber)?.Device;
        if (_ground.Climber(climber).Dead || held == device)
        {
            return;
        }
        _hands[climber] = new HandSave(device, held, _step);
    }

    /// <summary>A call on the radio, by a climber who can still make one.</summary>
    private void Call(int step, Radio action)
    {
        var (climber, channel, phrase) = action;
        TrackerOf(climber);
        if (_ground.Climber(climber).Dead)
        {
            return;
        }
        _kept.Add(new RadioCall(step, _clock.TimeOfDay, climber, channel, phrase, Sees(climber)));
    }

    /// <summary>A press on the tracker, by a climber who can still press it, while it has charge.</summary>
    private void Work(Tracker action)
    {
        var tracker = TrackerOf(action.Climber);
        if (_ground.Climber(action.Climber).Dead || tracker.Charge <= 0)
        {
            return;
        }
        if (action.Do == TrackerCommand.Track)
        {
            tracker.Tracking = true;
        }
        else if (action.Do == TrackerCommand.Stop)
        {
            tracker.Tracking = false;
        }
        else if (action.Do == TrackerCommand.CheckIn)
        {
            tracker.Outgoing.Add(new Outgoing(MessageKind.CheckIn, _numbers.Delivery));
        }
        else if (action.Do == TrackerCommand.Weather)
        {
            // One request at a time: a press while one is on its way changes nothing.
            var asking = tracker.Outgoing.Any(message => message.Kind == MessageKind.Weather);
            if (!asking && tracker.Incoming.Coming is null)
            {
                tracker.Outgoing.Add(new Outgoing(MessageKind.Weather, _numbers.Delivery));
            }
        }
        else if (!tracker.Sos && !tracker.Outgoing.Any(message => message.Kind == MessageKind.Sos))
        {
            // An SOS turns the tracking on with it: the rescue follows the points.
            tracker.Tracking = true;
            tracker.Outgoing.Add(new Outgoing(MessageKind.Sos, _numbers.Delivery));
        }
    }

    /// <summary>One step of a tracker: its battery, its point if one is due, and the time its
    /// messages can travel while it has power and sees the sky.</summary>
    private void Run(TrackerSave tracker)
    {
        if (tracker.Charge <= 0)
        {
            return;
        }
        var sky = Sees(tracker.Id);
        var poweredSeconds = _clock.SecondsAStep;
        var poweredTimeOfDay = _clock.TimeOfDay;
        if (tracker.Tracking)
        {
            var secondsLeft = tracker.Charge * _numbers.Life;
            tracker.Charge = Math.Max(0, tracker.Charge - poweredSeconds / _numbers.Life);
            poweredSeconds = Math.Min(poweredSeconds, secondsLeft);
            // The final powered slice can end before the clock reaches the end of this step.
            var unpoweredSeconds = _clock.SecondsAStep - poweredSeconds;
            poweredTimeOfDay -= unpoweredSeconds;
            if (poweredTimeOfDay < 0)
            {
                poweredTimeOfDay += MountainClock.SecondsADay;
            }
            var elapsed = _clock.Elapsed - unpoweredSeconds;
            var roundoff = tracker.Charge <= 0 ? BatteryRoundoff : 0;
            var due = tracker.LastAt is not { } lastAt || elapsed - lastAt >= _numbers.Interval - roundoff;
            if (sky && due)
            {
                tracker.Points += 1;
                tracker.Last = poweredTimeOfDay;
                tracker.LastAt = elapsed;
            }
        }
        if (!sky)
        {
            return;
        }
        var completeBy = tracker.Charge <= 0 ? BatteryRoundoff : 0;
        foreach (var message in tracker.Outgoing)
        {
            message.Left -= poweredSeconds;
        }
        if (tracker.Incoming.Coming is { } incoming)
        {
            incoming.Left -= poweredSeconds;
            if (incoming.Left <= completeBy)
            {
                tracker.Forecast = new ArrivedForecast(incoming.Issued, incoming.Altitude, poweredTimeOfDay);
                tracker.Incoming = IncomingSlot.Came;
            }
        }
        var left = tracker.Outgoing.Where(message => message.Left > completeBy).ToList();
        foreach (var message in tracker.Outgoing.Where(message => message.Left <= completeBy))
        {
            if (message.Kind == MessageKind.Sos)
            {
                tracker.Sos = true;
            }
            else if (message.Kind == MessageKind.Weather)
            {
                // The service issues its forecast as the request reaches it, for where the tracker is.
                var issued = _clock.Day * MountainClock.SecondsADay + _clock.TimeOfDay
                    - (_clock.SecondsAStep - poweredSeconds);
                var altitude = _ground.Climber(tracker.Id).Altitude;
                tracker.Incoming = new IncomingSlot(new Incoming(issued, altitude, _numbers.Answer));
            }
            else
            {
                tracker.CheckIns += 1;
            }
        }
        tracker.Outgoing = left;
    }

    /// <summary>Whether a climber's devices see out: not from where they hang on their rope, in a
    /// crevasse or under a lip.</summary>
    private bool Sees(string id) => !_ground.Climber(id).Hanging;

    private TrackerSave TrackerOf(string id) =>
        _trackers.TryGetValue(id, out var tracker) ? tracker : throw new ArgumentException($"{id} carries no devices on this expedition");

    /// <summary>A hand, as saves keep it: the device in it, the one before, and the step it changed
    /// on (today's <c>Hand</c>, the name of the hands' own <see cref="Simulation.Hand"/>).</summary>
    private sealed record HandSave(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] HandDevice? Device,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] HandDevice? Was,
        int At);

    /// <summary>What leaves a tracker: a check-in, an SOS, or a request for the weather (#272).</summary>
    private enum MessageKind
    {
        CheckIn,
        Sos,
        Weather,
    }

    /// <summary>A message on its way out of a tracker: which, and the seconds of sky it still needs.</summary>
    private sealed class Outgoing(MessageKind kind, double left)
    {
        public MessageKind Kind { get; } = kind;

        public double Left { get; set; } = left;
    }

    /// <summary>A forecast on its way back to a tracker (#272): when it was issued and for what
    /// altitude, and the seconds of sky it still needs to come.</summary>
    private sealed class Incoming(double issued, double altitude, double left)
    {
        public double Issued { get; } = issued;

        public double Altitude { get; } = altitude;

        public double Left { get; set; } = left;
    }

    /// <summary>A tracker's <c>incoming</c>, as today's saves keep it: left out until its first
    /// request for the weather reaches the service, and in the saves of builds before the forecast
    /// (#272); then the forecast on its way back; and null once it has come. Null and left out are
    /// two saves, so <see cref="Kept"/> tells them apart: <c>default</c> is left out.</summary>
    [JsonConverter(typeof(IncomingSlot.Converter))]
    private readonly record struct IncomingSlot
    {
        /// <summary>The forecast came: null, as today's saves write it.</summary>
        public static readonly IncomingSlot Came = new(null);

        public IncomingSlot(Incoming? coming)
        {
            Kept = true;
            Coming = coming;
        }

        /// <summary>Whether a save writes it.</summary>
        public bool Kept { get; }

        /// <summary>The forecast on its way back, if one is.</summary>
        public Incoming? Coming { get; }

        /// <summary>Writes the slot as null or the forecast, and reads it back as kept: one that's
        /// left out is never read, and stays <c>default</c>.</summary>
        public sealed class Converter : JsonConverter<IncomingSlot>
        {
            public override bool HandleNull => true;

            public override IncomingSlot Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                new(JsonSerializer.Deserialize<Incoming>(ref reader, options));

            public override void Write(Utf8JsonWriter writer, IncomingSlot value, JsonSerializerOptions options) =>
                JsonSerializer.Serialize(writer, value.Coming, options);
        }
    }

    /// <summary>A tracker, as saves keep it: the rule keeps it so, and changes it in place.</summary>
    private sealed class TrackerSave
    {
        public required string Id { get; init; }

        public bool Tracking { get; set; }

        public double Charge { get; set; }

        public int Points { get; set; }

        /// <summary>The time of day of the last point.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public double? Last { get; set; }

        /// <summary>The mountain's seconds elapsed at the last point.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public double? LastAt { get; set; }

        public int CheckIns { get; set; }

        public bool Sos { get; set; }

        public List<Outgoing> Outgoing { get; set; } = [];

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public IncomingSlot Incoming { get; set; }

        /// <summary>Missing from the saves of builds before the forecast (#272), and until the first
        /// forecast comes.</summary>
        public ArrivedForecast? Forecast { get; set; }
    }

    /// <summary>The devices as saves keep them. The hands and the step are missing from the saves of
    /// builds before a device was seen in the hand (#271), and from a scenario's start: every hand
    /// is empty then.</summary>
    private sealed record DevicesSave(
        IReadOnlyList<TrackerSave> Trackers,
        IReadOnlyList<RadioCall> Calls,
        IReadOnlyDictionary<string, HandSave>? Hands = null,
        int? Step = null);
}

using System.Text.Json;
using Everest.Agents;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Content;

/// <summary>One expedition's rules, with their numbers: the page draws from the physics and reads the
/// clock, and the expedition runs them all, in this order.</summary>
/// <param name="Weather">The weather of the hour, the days ahead, and the sky turning (#272).</param>
/// <param name="Jolts">The gusts and the ladders' twists, which jolt the climbers off balance (#197).</param>
/// <param name="Logbook">The climb's logbook, which the debrief reads (#194).</param>
/// <param name="Lamps">Whose headlamps are lit, and who's in the dark (#196).</param>
/// <param name="Packs">What each climber carries, and what the camps hold.</param>
/// <param name="Tents">Who's in which tent, their chores, and the camps' gas and meals (#258).</param>
/// <param name="Sherpa">The climbers' Sherpa, Pemba, who guides them (#212).</param>
/// <param name="Devices">The radios and the satellite trackers the climbers carry (#260).</param>
public sealed record ExpeditionRules(
    MountainClock Clock,
    Weather Weather,
    Body Body,
    OxygenSystem Oxygen,
    ObjectiveHazards Hazards,
    Jolts Jolts,
    SlopePhysics Physics,
    Logbook Logbook,
    Lamplight Lamps,
    Packs Packs,
    Tents Tents,
    Sherpa Sherpa,
    Devices Devices,
    IReadOnlyList<IRule> All);

/// <summary>
/// The mountain as the game has it today: the route's section, the Khumbu Icefall (#26) unless another
/// is given, and the rules that run on it, handed their numbers from the knowledge base
/// (docs/conventions.md → Data, not literals). The game and the tests build their expeditions from it,
/// so a seed's expedition is the same wherever it's played.
/// </summary>
public sealed class Mountain
{
    /// <summary>The record the mountain's clock runs at: how many times faster than play.</summary>
    public const string Compression = "time.compression";

    private const double SecondsAnHour = 60 * 60;
    private const double SecondsAMinute = 60;
    private const double SecondsADay = 24 * 60 * 60;

    private readonly KnowledgeBase _knowledge;

    public Mountain(KnowledgeBase knowledge, Section? route = null, Questionnaire? questionnaire = null)
    {
        _knowledge = knowledge;
        Route = route ?? new Section(knowledge);
        Questionnaire = questionnaire ?? new Questionnaire();
        Climbers = new ClimberFacts(knowledge, Questionnaire);
        Tents = new TentFacts(knowledge);
    }

    public Section Route { get; }

    public Questionnaire Questionnaire { get; }

    /// <summary>What the player's answers make of their climber.</summary>
    public ClimberFacts Climbers { get; }

    /// <summary>The tents' numbers, and their sizes for the picture (#258).</summary>
    public TentFacts Tents { get; }

    /// <summary>How far a fixed rope gives under a climber's weight, as a share of its loaded length
    /// (<c>gear.fixed-rope-stretch</c>, #232): the picture draws a loaded rope's give by it.</summary>
    public double RopeStretch => _knowledge.Number("gear.fixed-rope-stretch");

    /// <summary>A new expedition's scenario on the route, from its seed, with the player as their
    /// <paramref name="answers"/> make them (#145), or as the route has them, with what they checked of
    /// their <paramref name="kit"/> before setting off (#196), or all of it, and the training events the
    /// seed stages (#209), unless <paramref name="training"/> is off; <paramref name="alone"/>, with the
    /// player and their Sherpa only, and no seat for a teammate (#212); the <paramref name="weather"/>
    /// drawn from the seed through the days, or held (#272): the one given, or the route's.</summary>
    public Scenario Scenario(
        double seed,
        ClimberAnswers? answers = null,
        Kit? kit = null,
        bool training = true,
        IReadOnlyDictionary<PackItem, double>? pack = null,
        bool alone = false,
        ClimbWeather? weather = null)
    {
        var player = answers is null ? null : Climbers.Climber(answers);
        var scenario = Route.Scenario(
            seed,
            player,
            kit is null ? null : new KitCheck(kit, _knowledge.Number("body.unchecked-water")),
            training,
            pack,
            alone,
            weather);
        var start = new OrderedDictionary<string, JsonElement>(scenario.Start)
        {
            [Logbook.RuleName] = Logbook.StartState(scenario.Climbers),
            [Devices.RuleName] = Devices.StartState(new DeviceStart(scenario.Climbers)),
        };
        return scenario with { Start = start };
    }

    /// <summary>Rules for one expedition, fresh: it loads its state into them, and nothing else shares
    /// them. The clock runs first, so the hazards read this step's hour, and the hazards and the jolts
    /// before the physics, so a climber they knock or upset falls in the same step.</summary>
    public ExpeditionRules Rules()
    {
        var clock = new MountainClock(_knowledge.Number(Compression));
        // The weather right after the clock (#272): the hazards and the jolts read the weather of the
        // hour from it, and the body feels its air and its wind in the same step.
        var weather = new Weather(
            WeatherNumbers(),
            clock,
            new AirTemperature(AirSettings()),
            new Wind(WindSpeeds(), DayWarmth()));
        // The snow underfoot softens with the day's warmth and under new snow, by the clock's hour and
        // the weather (#357): the physics sinks a boot into it and slows a walker off the trail.
        var softness = new SnowSoftness(DayWarmth(), clock, weather);
        var physics = new SlopePhysics(Route.Settings, new Softness(softness));
        var bodyFacts = new BodyFacts(_knowledge);
        var oxygen = new OxygenSystem(bodyFacts.OxygenNumbers(), clock);
        // The body moves the climbers through the light they see their feet by (#196).
        var lamps = new Lamplight(physics, clock, new LampSettings(
            _knowledge.Number("technique.dead-lamp-hours") * SecondsAnHour,
            _knowledge.Number("time.first-light") * SecondsAnHour,
            _knowledge.Number("technique.dark-footing")));
        var hazards = new ObjectiveHazards(HazardSettings(), clock, physics, weather);
        var jolts = new Jolts(JoltSettings(), clock, physics, weather);
        var cold = new ColdSense(ColdNumbers(), new WindChill(WindChill()), weather);
        var body = new Body(bodyFacts.Numbers, clock, lamps, oxygen, cold);
        // The packs first: the body carries this step what they weigh, and the physics climbs on what's
        // on the harness.
        var packs = new Packs(Route.PackNumbers, body, physics, oxygen);
        // The tents after the packs, whose bottles their stove fills, and before the body, which sleeps
        // this step, and the physics, which keeps whoever is inside where they are (#258).
        var tents = new Tents(Tents.Numbers, clock, physics, packs, body, Route.Tents);
        var logbook = new Logbook(physics, hazards, clock, Route.Logged, Route.Base?.To);
        // The devices after the physics: a climber who hangs in a crevasse this step has no contact.
        var devices = new Devices(DeviceNumbers(), clock, physics);
        // The Sherpa acts at the start of each step, from where the last left everyone (#212).
        var sherpa = new Sherpa(SherpaSettings(), physics, hazards, clock);
        return new ExpeditionRules(
            clock,
            weather,
            body,
            oxygen,
            hazards,
            jolts,
            physics,
            logbook,
            lamps,
            packs,
            tents,
            sherpa,
            devices,
            [clock, weather, packs, tents, oxygen, body, hazards, jolts, physics, logbook, devices, sherpa]);
    }

    /// <summary>The weather's numbers (#272), from their records in content/facts/weather.json: the
    /// chance a day is bad after a good one and after a bad one (<c>weather.bad-day-after-good</c>,
    /// <c>-after-bad</c>), the shares of good days that are windy and of bad days that are stormy
    /// (<c>weather.windy-days</c>, <c>weather.stormy-days</c>), the hours each part of a day begins
    /// between (<c>weather.&lt;part&gt;-hour</c>), and the minutes the sky takes to turn
    /// (<c>weather.turn-minutes</c>).</summary>
    public WeatherNumbers WeatherNumbers()
    {
        double Number(string name) => _knowledge.Number($"weather.{name}");
        HourRange Hours(string part)
        {
            var (min, max) = _knowledge.Range($"weather.{part}-hour");
            return new HourRange(min, max);
        }
        return new WeatherNumbers(
            new BadDayChances(Number("bad-day-after-good"), Number("bad-day-after-bad")),
            Number("windy-days"),
            Number("stormy-days"),
            new WeatherHours(
                Hours("cloud"),
                Hours("snow"),
                Hours("clearing"),
                Hours("wind"),
                Hours("calm"),
                Hours("storm"),
                Hours("easing")),
            Number("turn-minutes") * SecondsAMinute);
    }

    /// <summary>A forecaster's skill (#272), from the records in content/facts/weather.json: the chance
    /// it calls the sky right today, tomorrow and the day after
    /// (<c>weather.&lt;forecaster&gt;-forecast-right-&lt;day&gt;</c>), the chance it calls a storm a storm
    /// (<c>-forecast-storms</c>), and how far off its air and its wind are for each day further ahead
    /// (<c>weather.forecast-air-error</c>, <c>-wind-error</c>, the general model's
    /// <c>weather.general-forecast-error-factor</c> times as far).</summary>
    public ForecastNumbers ForecastNumbers(Forecaster forecaster)
    {
        var name = JsonState.From(forecaster).GetString();
        double Number(string record) => _knowledge.Number($"weather.{record}");
        double Right(string day) => Number($"{name}-forecast-right-{day}");
        var worse = forecaster == Forecaster.General ? Number("general-forecast-error-factor") : 1;
        return new ForecastNumbers(
            [Right("today"), Right("tomorrow"), Right("after")],
            Number($"{name}-forecast-storms"),
            Number("forecast-air-error") * worse,
            Number("forecast-wind-error") * worse);
    }

    /// <summary>The forecast <paramref name="forecaster"/> issues on a climb from <paramref name="seed"/>,
    /// of the weather <paramref name="weather"/> draws.</summary>
    public Forecast Forecast(Forecaster forecaster, Weather weather, double seed) =>
        new(forecaster, ForecastNumbers(forecaster), weather, seed);

    /// <summary>The cold's numbers (#272), from their records in content/facts/cold.json: the normal core
    /// and hypothermia's stages (<c>cold.normal-core</c>, <c>cold.hypothermia-mild</c>, <c>-moderate</c>,
    /// <c>-severe</c>, <c>-profound</c>), the wind chill a climber holds their heat in at rest and on the
    /// move (<c>cold.holds-resting</c>, <c>-moving</c>), how fast they cool and warm again
    /// (<c>cold.cooling-rate</c>, <c>cold.shivering-rewarming</c>, <c>cold.safe-rewarming</c>), a tent's
    /// warmth (<c>cold.tent-warmer</c>), each part's cover (<c>cold.cover-face</c>, <c>-fingers</c>), the
    /// frost's stages and thaw (<c>cold.frost-numb</c>, <c>-nip</c>, <c>-bite</c>, <c>cold.thaw-hours</c>),
    /// and how clumsy mild hypothermia leaves them (<c>cold.clumsy-footing</c>, <c>-stride</c>).</summary>
    public ColdNumbers ColdNumbers()
    {
        double Number(string name) => _knowledge.Number($"cold.{name}");
        double Top(string name) => _knowledge.Range($"cold.{name}").Max;
        return new ColdNumbers(
            Number("normal-core"),
            new HypothermiaStages(
                Top("hypothermia-mild"),
                Top("hypothermia-moderate"),
                Top("hypothermia-severe"),
                Top("hypothermia-profound")),
            new HeatKept(Number("holds-resting"), Number("holds-moving")),
            Number("cooling-rate"),
            new Rewarming(Number("shivering-rewarming"), Number("safe-rewarming")),
            Number("tent-warmer"),
            new Dictionary<FrostPart, double>
            {
                [FrostPart.Face] = Number("cover-face"),
                [FrostPart.Fingers] = Number("cover-fingers"),
            },
            new FrostStages(Number("frost-numb"), Number("frost-nip"), Number("frost-bite")),
            Number("thaw-hours"),
            new Clumsiness(Number("clumsy-footing"), Number("clumsy-stride")));
    }

    /// <summary>The devices' numbers (#260), from their records in content/facts/gear.json, in the
    /// mountain's seconds: a tracker's minutes between two points (<c>gear.tracker-interval</c>), the days
    /// its battery lasts tracking (<c>gear.tracker-battery</c>) and the minutes a message takes to leave
    /// it (<c>gear.messenger-delivery-time</c>).</summary>
    public DeviceNumbers DeviceNumbers() => new(
        _knowledge.Number("gear.tracker-interval") * SecondsAMinute,
        _knowledge.Number("gear.tracker-battery") * SecondsADay,
        _knowledge.Number("gear.messenger-delivery-time") * SecondsAMinute,
        _knowledge.Number("gear.messenger-weather-answer") * SecondsAMinute);

    /// <summary>The wind's speeds a wind meter reads in the Icefall (#260), from their records in
    /// content/facts/weather.json: <c>weather.icefall-wind-still</c>, <c>-thermal</c>, <c>-snow</c> and
    /// <c>-strong</c>, and <c>weather.icefall-gust</c>; and where the names it gives them start, the
    /// lowest speed of <c>weather.beaufort-light-breeze</c>, <c>-fresh-breeze</c>, <c>-near-gale</c> and
    /// <c>-gale</c>.</summary>
    public WindNumbers WindSpeeds()
    {
        double Number(string name) => _knowledge.Number($"weather.icefall-{name}");
        double Force(string name) => _knowledge.Range($"weather.beaufort-{name}").Min;
        return new WindNumbers(
            Number("wind-still"),
            Number("wind-thermal"),
            Number("wind-snow"),
            Number("wind-strong"),
            Number("wind-storm"),
            Number("gust"),
            new WindScale(Force("light-breeze"), Force("fresh-breeze"), Force("near-gale"), Force("gale")));
    }

    /// <summary>The air's temperatures (#260), from their records in content/facts/weather.json: a day's
    /// coldest and warmest at Base Camp's weather station in each weather
    /// (<c>weather.icefall-air-&lt;weather&gt;</c>), the hours they come at
    /// (<c>weather.icefall-coldest-hour</c> and <c>-warmest-hour</c>), the degrees it cools a kilometre
    /// higher (<c>weather.premonsoon-lapse-rate</c>), and the station's altitude
    /// (<c>weather.base-camp-station-altitude</c>).</summary>
    public AirNumbers AirSettings()
    {
        AirDay Day(HazardWeather weather)
        {
            var (min, max) = _knowledge.Range($"weather.icefall-air-{JsonState.From(weather).GetString()}");
            return new AirDay(min, max);
        }
        return new AirNumbers(
            new Dictionary<HazardWeather, AirDay>
            {
                [HazardWeather.Clear] = Day(HazardWeather.Clear),
                [HazardWeather.Cloud] = Day(HazardWeather.Cloud),
                [HazardWeather.Snow] = Day(HazardWeather.Snow),
                [HazardWeather.Wind] = Day(HazardWeather.Wind),
                [HazardWeather.Storm] = Day(HazardWeather.Storm),
            },
            _knowledge.Number("weather.icefall-coldest-hour"),
            _knowledge.Number("weather.icefall-warmest-hour"),
            _knowledge.Number("weather.premonsoon-lapse-rate"),
            _knowledge.Number("weather.base-camp-station-altitude"));
    }

    /// <summary>The wind chill a weather meter works out (#260), from the records in
    /// content/facts/cold.json and gear.json: the index's terms and limits in °C
    /// (<c>cold.wind-chill-constant</c>, <c>-air</c>, <c>-wind</c>, <c>-air-in-wind</c>, <c>-power</c>,
    /// <c>-warmest</c> and <c>-calmest</c>), the meter's factor for the wind 10 m up
    /// (<c>gear.wind-meter-chill-factor</c>), and Canada's bands of the risk of frostbite: the warmest
    /// chill of each (<c>cold.wind-chill-&lt;risk&gt;</c>) and the minutes bare skin can freeze in it
    /// (<c>cold.freeze-time-&lt;risk&gt;</c>).</summary>
    public WindChillNumbers WindChill()
    {
        double Term(string name) => _knowledge.Number($"cold.wind-chill-{name}");
        RiskBand Band(FrostbiteRisk risk, bool freezes)
        {
            var name = JsonState.From(risk).GetString();
            var minutes = freezes ? _knowledge.Range($"cold.freeze-time-{name}") : null;
            return new RiskBand(
                _knowledge.Range($"cold.wind-chill-{name}").Max,
                minutes is null ? null : new FreezeMinutes(minutes.Min, minutes.Max));
        }
        return new WindChillNumbers(
            Term("constant"),
            Term("air"),
            Term("wind"),
            Term("air-in-wind"),
            Term("power"),
            Term("warmest"),
            Term("calmest"),
            _knowledge.Number("gear.wind-meter-chill-factor"),
            new Dictionary<FrostbiteRisk, RiskBand>
            {
                [FrostbiteRisk.Moderate] = Band(FrostbiteRisk.Moderate, false),
                [FrostbiteRisk.High] = Band(FrostbiteRisk.High, true),
                [FrostbiteRisk.VeryHigh] = Band(FrostbiteRisk.VeryHigh, true),
                [FrostbiteRisk.Severe] = Band(FrostbiteRisk.Severe, true),
                [FrostbiteRisk.Extreme] = Band(FrostbiteRisk.Extreme, true),
            });
    }

    /// <summary>The day's warmth on the ice, as the hazards have it: what the thermals blow by (#260).</summary>
    public DayWarmth DayWarmth()
    {
        var settings = HazardSettings();
        return new DayWarmth(settings.Warmth, settings.Sun);
    }

    /// <summary>The Sherpa's numbers, from their records in content/facts/technique.json: how far ahead
    /// he leads (<c>technique.sherpa-lead</c>), when he waits (<c>-wait</c>), how far back he follows
    /// (<c>-behind</c>), how long he rests with a client he pulled out (<c>-rest</c>), how long a client
    /// ahead of him stands before he goes past them (<c>-pass</c>, #197), and the haul's reach.</summary>
    public SherpaSettings SherpaSettings()
    {
        KnowledgeRange Range(string name) => _knowledge.Range($"technique.sherpa-{name}");
        var lead = Range("lead");
        var behind = Range("behind");
        return new SherpaSettings(
            new SherpaReach(lead.Min, lead.Max),
            _knowledge.Number("technique.sherpa-wait"),
            new SherpaReach(behind.Min, behind.Max),
            _knowledge.Number("technique.sherpa-rest") * 60,
            _knowledge.Number("technique.sherpa-pass"),
            _knowledge.Number("technique.haul-reach"),
            _knowledge.Number("technique.rescue-reach"));
    }

    /// <summary>The hazards' numbers, from their records in content/facts/hazards.json: each kind's
    /// <c>hazards.&lt;kind&gt;-rate</c>, <c>-warmth</c>, <c>-snow</c>, <c>-wind</c>, <c>-warning</c>,
    /// <c>-deadly</c> and <c>-deadly-clipped</c>, a serac's <c>hazards.serac-fall</c> (#229), and the
    /// day's warmth. Only a serac's ice falls from above the route; the others' warning is their whole
    /// run.</summary>
    public HazardSettings HazardSettings()
    {
        double Number(string name) => _knowledge.Number($"hazards.{name}");
        HazardOdds Odds(HazardKind kind)
        {
            var name = JsonState.From(kind).GetString();
            return new HazardOdds(
                Rate: Number($"{name}-rate"),
                Warmth: Number($"{name}-warmth"),
                Snow: Number($"{name}-snow"),
                Wind: Number($"{name}-wind"),
                Warning: Number($"{name}-warning"),
                Deadly: Number($"{name}-deadly"),
                DeadlyClipped: Number($"{name}-deadly-clipped"),
                Fall: kind == HazardKind.Serac ? Number("serac-fall") : 0);
        }
        return new HazardSettings(
            new Dictionary<HazardKind, HazardOdds>
            {
                [HazardKind.Serac] = Odds(HazardKind.Serac),
                [HazardKind.Avalanche] = Odds(HazardKind.Avalanche),
                [HazardKind.Crevasse] = Odds(HazardKind.Crevasse),
                [HazardKind.Cornice] = Odds(HazardKind.Cornice),
            },
            new WarmthHours(Number("warmth-from"), Number("warmth-peak"), Number("warmth-until")),
            new SunShares(Number("sun-under-cloud"), Number("sun-in-snow")),
            new HazardTraining(Number("training-crack")));
    }

    /// <summary>The jolts' numbers (#197), from their records in content/facts/hazards.json: each kind's
    /// <c>hazards.&lt;kind&gt;-rate</c>, <c>-warmth</c>, <c>-snow</c>, <c>-wind</c>, <c>-warning</c> and
    /// <c>-slip</c>, and the day's warmth, the hazards'.</summary>
    public JoltSettings JoltSettings()
    {
        double Number(string name) => _knowledge.Number($"hazards.{name}");
        JoltOdds Odds(JoltKind kind)
        {
            var name = JsonState.From(kind).GetString();
            return new JoltOdds(
                Number($"{name}-rate"),
                Number($"{name}-warmth"),
                Number($"{name}-snow"),
                Number($"{name}-wind"),
                Number($"{name}-warning"),
                Number($"{name}-slip"));
        }
        var hazards = HazardSettings();
        return new JoltSettings(
            new Dictionary<JoltKind, JoltOdds> { [JoltKind.Gust] = Odds(JoltKind.Gust), [JoltKind.Twist] = Odds(JoltKind.Twist) },
            hazards.Warmth,
            hazards.Sun);
    }

    /// <summary>The snow's softness as the physics reads it (<c>ISoftness</c>), which the simulation's
    /// <see cref="SnowSoftness"/> can't say it is from below the physics: the mountain hands it over.</summary>
    private sealed class Softness(SnowSoftness snow) : ISoftness
    {
        public double Now => snow.Now;
    }
}

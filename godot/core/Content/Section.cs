using System.Globalization;
using System.Text.Json;
using Everest.Agents;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Content;

/// <summary>A tent as the data file pitches it (#258): where its door is, along the ground, and the way
/// its body lies from the door, 1 up the route and -1 down it.</summary>
public sealed record TentData(double Door, double Lies);

/// <summary>What a camp's tents hold of the stove's gas, in kilograms, and of meals, where they can run
/// out.</summary>
public sealed record LarderData(double? Gas = null, double? Meals = null);

/// <summary>A camp's stretch of the ground, as the data file keeps it: what its store and its kitchen
/// never run out of, everything at Base Camp; its tents, each by its door (#258); what its tents hold
/// of the stove's gas, in kilograms, and of meals, where they can run out; and whether there's a
/// guitar.</summary>
public record CampData(
    string Id,
    double From,
    double To,
    IReadOnlyList<string>? Endless = null,
    IReadOnlyList<TentData>? Tents = null,
    LarderData? Larder = null,
    bool? Guitar = null);

/// <summary>A part of the section, by the name the sources give it, and its stretch of the ground: the
/// parts follow each other from the section's foot to its top, with nothing between them.</summary>
public sealed record PartData(string Id, double From, double To);

/// <summary>The snow on a section's ground, as its file gives it: level over the camps, and trodden flat
/// <paramref name="Trodden"/> metres round each, where the climbs set off and arrive.</summary>
public sealed record SnowData(
    IReadOnlyList<SnowWave> Waves,
    double Rounding,
    double Margin,
    double Blend,
    double Seed,
    double Trodden);

/// <summary>A section's ground and what's fixed on it, as its file lays them.</summary>
/// <param name="Terrain">Its line, each point a pair of numbers.</param>
/// <param name="Snow">The snow on the ground, if it has any.</param>
/// <param name="Ice">The stretches of the ground that are bare blue ice, where the snow lies level on
/// the line and footing goes (#190).</param>
/// <param name="Brittle">The stretches of its faces of ice whose ice is brittle: a pick bites poorly
/// there.</param>
/// <param name="Stones">The stretches of the ground that are stones, the moraine's, with no snow on
/// them for a boot to sink into (#357).</param>
public sealed record SectionLayoutData(
    IReadOnlyList<IReadOnlyList<double>> Terrain,
    IReadOnlyList<RopeLayout> Ropes,
    IReadOnlyList<LadderLayout> Ladders,
    IReadOnlyList<ClimberLayout> Climbers,
    SnowData? Snow = null,
    IReadOnlyList<Stretch>? Ice = null,
    IReadOnlyList<Stretch>? Brittle = null,
    IReadOnlyList<Stretch>? Stones = null);

/// <summary>A stretch of the ground under a hazard, or a jolt, as the file names its kind.</summary>
public sealed record ZoneData(string Id, string Kind, double From, double To);

/// <summary>A section's weather, and its stretches under a hazard, as its file has them.</summary>
public sealed record HazardsData(string Weather, IReadOnlyList<ZoneData> Zones);

/// <summary>The stretches a jolt comes on (#197): the open slope a gust blows over, a lashed ladder's
/// from end to end, which twists.</summary>
public sealed record JoltsData(IReadOnlyList<ZoneData> Zones);

/// <summary>A section of the route as its file in content/route/ has it: its ground and what's fixed on
/// it, its camps at each end, its hazards, and who sets off on it. Its numbers come from the knowledge
/// base by its ids: the camps' altitudes, the hours it takes, its length and the hour it's set off
/// on.</summary>
/// <param name="From">The camp it starts at: <c>route.&lt;camp&gt;-altitude</c> in the knowledge base,
/// and <c>time.&lt;from&gt;-to-&lt;to&gt;</c> its hours.</param>
/// <param name="To">The camp it ends at.</param>
/// <param name="Date">The day the expedition sets off on it.</param>
/// <param name="Parts">Its parts, from its foot to its top, which the picture draws each in its own way.</param>
/// <param name="Bodies">Each climber's body as they set off: its load is what they wear and carry
/// besides what their pack holds.</param>
/// <param name="Sherpa">The climber of the layout whom the Sherpa's agent steers (#212), if the section
/// has one: never a player's seat.</param>
/// <param name="Jolts">The stretches a jolt comes on (#197).</param>
/// <param name="Packs">What each climber's pack holds as they set off, unless the player packs their own:
/// each by its <c>id</c>, and how many of each item, by the item's name.</param>
public sealed record SectionData(
    string Id,
    string From,
    string To,
    string Date,
    SectionLayoutData Layout,
    IReadOnlyList<PartData> Parts,
    IReadOnlyList<CampData> Camps,
    HazardsData Hazards,
    IReadOnlyList<BodyStart> Bodies,
    string? Sherpa = null,
    JoltsData? Jolts = null,
    IReadOnlyList<IReadOnlyDictionary<string, JsonElement>>? Packs = null)
{
    private static readonly Lazy<SectionData> IcefallFile = new(() => ContentFiles.Read<SectionData>("route/icefall.json"));

    /// <summary>The Khumbu Icefall, Base Camp to Camp 1: content/route/icefall.json.</summary>
    public static SectionData Icefall => IcefallFile.Value;
}

/// <summary>A camp on the section: its stretch of the ground, and its altitude from the knowledge base.</summary>
public sealed record Camp(
    string Id,
    double From,
    double To,
    IReadOnlyList<string>? Endless,
    IReadOnlyList<TentData>? Tents,
    LarderData? Larder,
    bool? Guitar,
    double Altitude) : CampData(Id, From, To, Endless, Tents, Larder, Guitar);

/// <summary>What a climber checked of their kit before setting off (#196), and the litres a skipped
/// water check leaves them short.</summary>
public sealed record KitCheck(Kit Kit, double Unchecked);

/// <summary>The weather a climb is set off in (#272): one held all climb long, or <see cref="Drawn"/>
/// from the seed through the days (TypeScript's <c>HazardWeather | "drawn"</c>).</summary>
public enum ClimbWeather
{
    Clear,
    Cloud,
    Snow,
    Wind,
    Storm,
    Drawn,
}

/// <summary>A ladder staged to break (#209, #245): which, and how far from its <c>from</c> end it
/// breaks, in metres.</summary>
public sealed record LadderBreak(string Id, double Breaks);

/// <summary>The training events a seed stages (#209): a serac collapse, and a ladder to break, either
/// none.</summary>
public sealed record StagedTraining(HazardEvent? Collapse, LadderBreak? Ladder);

/// <summary>
/// A section of the route, as the page plays it: the Khumbu Icefall, Base Camp to Camp 1, unless
/// another file is given (#26). Its ground, ropes and ladders are the file's; its ends' altitudes, the
/// hour it sets off at, its hours and its length are the knowledge base's, by the file's ids, and so
/// are the physics' numbers (<c>SlopeFacts</c>). It names its parts' and its camps' stretches for the
/// picture, and the camp it ends at for the arrival.
/// </summary>
public sealed class Section
{
    /// <summary>The training events' chance, apart from the expedition's: a seed's events are its own.</summary>
    private const int Training = 0x7a17;

    /// <summary>The staged serac collapse's id, among the hazards' zones and strikes.</summary>
    public const string Collapse = "serac-collapse";

    /// <summary>The player's climber in the layout.</summary>
    public const string Player = "player";

    /// <summary>The hazards' weather and zones as the file names them: <see cref="Hazards"/> reads them
    /// as the hazards know them, refusing a name they don't know, as the hazards' start would.</summary>
    private readonly HazardsData _hazards;

    private readonly IReadOnlyList<ZoneData> _jolts;

    /// <summary>What the training events (#209) are staged on: how far short of its stretch a serac
    /// collapse cracks, how long that stretch is, and the ladders long enough to break.</summary>
    private readonly TrainingGround _training;

    public Section(KnowledgeBase knowledge, SectionData? data = null)
    {
        data ??= SectionData.Icefall;
        var layout = data.Layout;
        Id = data.Id;
        Sherpa = data.Sherpa;
        if (Sherpa is not null && !layout.Climbers.Any(climber => climber.Id == Sherpa))
        {
            throw new ArgumentException($"The Sherpa {Sherpa} isn't one of the climbers of {data.Id}");
        }
        Settings = new SlopeFacts(knowledge).Settings;
        var terrain = Pairs(layout.Terrain, data.Id);
        var ground = new Terrain(terrain);
        var ice = StretchesOf("ice", layout.Ice ?? [], ground.Length, data.Id);
        var stones = StretchesOf("stones", layout.Stones ?? [], ground.Length, data.Id);
        Layout = new SlopeLayout(
            terrain,
            new SectionAltitude(
                knowledge.Number($"route.{data.From}-altitude"),
                knowledge.Number($"route.{data.To}-altitude")),
            layout.Ropes,
            layout.Ladders,
            layout.Climbers,
            Snow: layout.Snow is null ? null : Snow(layout.Snow, data.Camps, ice, ground.Length),
            Ice: ice.Count == 0 ? null : ice,
            Brittle: layout.Brittle,
            Stones: stones.Count == 0 ? null : stones);
        Parts = PartsOf(data, ground.Length);
        Camps = [.. data.Camps.Select(camp =>
        {
            if (!(camp.From >= 0 && camp.From < camp.To && camp.To <= ground.Length))
            {
                throw new ArgumentException($"The camp {camp.Id} isn't on the ground of {data.Id}");
            }
            return new Camp(
                camp.Id,
                camp.From,
                camp.To,
                camp.Endless,
                camp.Tents,
                camp.Larder,
                camp.Guitar,
                knowledge.Number($"route.{camp.Id}-altitude"));
        })];
        if (!Camps.Any(camp => camp.Id == data.To))
        {
            throw new ArgumentException($"{data.Id} ends at {data.To}, which isn't one of its camps");
        }
        _hazards = data.Hazards;
        _jolts = data.Jolts?.Zones ?? [];
        Bodies = [.. layout.Climbers.Select(climber =>
            data.Bodies.FirstOrDefault(start => start.Id == climber.Id)
                ?? throw new ArgumentException($"{climber.Id} has no body on {data.Id}"))];
        PackNumbers = new PackFacts(knowledge).Numbers;
        Packs = [.. Bodies.Select(body =>
        {
            var packed = data.Packs?.FirstOrDefault(pack =>
                pack.TryGetValue("id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == body.Id);
            var items = Simulation.Packs.PackItems.ToDictionary(
                item => item,
                item => packed is not null && packed.TryGetValue(NameOf(item), out var count) ? NumberOf(count) : 0);
            return new PackOf(body.Id, body.Load, items);
        })];
        var nothing = Simulation.Packs.PackItems.ToDictionary(item => item, _ => 0.0);
        // A camp's store is in reach of its tents and the trodden snow round them, where the climbs
        // set off and arrive.
        var round = layout.Snow?.Trodden ?? 0;
        Stores = [.. data.Camps.Select(camp => new CampStore(
            camp.Id,
            Math.Max(0, camp.From - round),
            Math.Min(ground.Length, camp.To + round),
            nothing,
            [.. Simulation.Packs.PackItems.Where(item => (camp.Endless ?? []).Contains(NameOf(item)))]))];
        // A tent's door is in reach of its camp's store, as the trodden snow round the camp is.
        const double kilogram = 1000;
        Tents = new TentStart(
            [.. data.Camps.Select(camp =>
            {
                var endless = camp.Endless ?? [];
                var tents = camp.Tents ?? [];
                foreach (var (door, lies) in tents)
                {
                    var near = door >= Math.Max(0, camp.From - round) && door <= Math.Min(ground.Length, camp.To + round);
                    if (!near || (lies != 1 && lies != -1))
                    {
                        throw new ArgumentException($"A tent of {camp.Id} isn't pitched by the camp on {data.Id}");
                    }
                }
                return new TentCamp(
                    camp.Id,
                    [.. tents.Select(tent => tent.Door)],
                    endless.Contains("gas") ? null : (camp.Larder?.Gas ?? 0) * kilogram,
                    endless.Contains("meals") ? null : camp.Larder?.Meals ?? 0,
                    camp.Guitar == true);
            })],
            Sherpa is null ? [] : [Sherpa]);
        Clock = new ClockStart(data.Date, MountainClock.Text(knowledge.Number($"time.{data.From}-departure") * 3600));
        Hours = knowledge.Range($"time.{data.From}-to-{data.To}");
        Length = knowledge.Number($"route.{data.Id}-length");
        var shortest = knowledge.Number("hazards.training-ladder-length");
        _training = new TrainingGround(
            knowledge.Number("hazards.training-serac-lead"),
            knowledge.Number("hazards.training-serac-length"),
            [.. layout.Ladders
                .Select(ladder =>
                {
                    var start = ground.Point(ladder.From);
                    var end = ground.Point(ladder.To);
                    var x = end.X - start.X;
                    var y = end.Y - start.Y;
                    return (ladder.Id, Length: Math.Sqrt(x * x + y * y), Across: Math.Abs(y) < Math.Abs(x));
                })
                .Where(crossing => crossing.Across && crossing.Length >= shortest)
                .Select(crossing => new LadderLength(crossing.Id, crossing.Length))]);
    }

    public string Id { get; }

    /// <summary>The climber the Sherpa's agent steers (#212), or none.</summary>
    public string? Sherpa { get; }

    public SlopeSettings Settings { get; }

    public SlopeLayout Layout { get; }

    /// <summary>Its parts, from its foot to its top, end to end over its whole ground.</summary>
    public IReadOnlyList<PartData> Parts { get; }

    /// <summary>Its camps, in the layout's order: the first at its foot, the last at its top.</summary>
    public IReadOnlyList<Camp> Camps { get; }

    /// <summary>Each climber's body as they set off, in the layout's order: its load is what they carry
    /// besides their pack.</summary>
    public IReadOnlyList<BodyStart> Bodies { get; }

    /// <summary>Each climber's pack as the file has it, in the layout's order.</summary>
    public IReadOnlyList<PackOf> Packs { get; }

    /// <summary>The packs' numbers.</summary>
    public PackNumbers PackNumbers { get; }

    /// <summary>The camps' stores.</summary>
    public IReadOnlyList<CampStore> Stores { get; }

    /// <summary>Its camps' tents as a scenario pitches them (#258): each one's door, the gas, in grams,
    /// and the meals, and who sleeps when the players do, the Sherpa.</summary>
    public TentStart Tents { get; }

    /// <summary>Its weather and the stretches of it under a hazard, which <c>ObjectiveHazards</c>' start
    /// checks: a weather or a hazard they don't know is refused here, where a scenario reads them.</summary>
    public HazardStart Hazards => new(
        KindOf<HazardWeather>(_hazards.Weather, $"The hazards don't know the weather {_hazards.Weather}"),
        [.. _hazards.Zones.Select(zone => new HazardZone(
            zone.Id,
            KindOf<HazardKind>(zone.Kind, $"The zone {zone.Id} is of a hazard the game doesn't know, {zone.Kind}"),
            zone.From,
            zone.To))]);

    /// <summary>The stretches a jolt comes on, in the same weather, which <c>Jolts</c>' start checks
    /// (#197).</summary>
    public JoltStart Jolts => new(
        KindOf<HazardWeather>(_hazards.Weather, $"The jolts don't know the weather {_hazards.Weather}"),
        [.. _jolts.Select(zone => new JoltZone(
            zone.Id,
            KindOf<JoltKind>(zone.Kind, $"The zone {zone.Id} is of a jolt the game doesn't know, {zone.Kind}"),
            zone.From,
            zone.To))]);

    public ClockStart Clock { get; }

    /// <summary>The hours the sources give it the first time.</summary>
    public KnowledgeRange Hours { get; }

    /// <summary>Its real length, in metres.</summary>
    public double Length { get; }

    /// <summary>Where the logbook counts (#194): from the moraine's end, where the route first needs a
    /// rope, to the camp the section ends at.</summary>
    public Stretch Logged
    {
        get
        {
            var first = Parts.Count == 0 ? null : Parts[0];
            return new Stretch(first?.Id == "moraine" ? first.To : 0, Destination.From);
        }
    }

    /// <summary>The stretch of the camp the section sets off from, along the ground: where a climber who
    /// can't walk is carried down to, and the climb ends, evacuated (#241). None if the section has the
    /// one camp.</summary>
    public Stretch? Base
    {
        get
        {
            var first = Camps.Count == 0 ? null : Camps[0];
            return first is null || ReferenceEquals(first, Destination) ? null : new Stretch(first.From, first.To);
        }
    }

    /// <summary>The camp the section ends at: reaching its stretch is the arrival.</summary>
    public Camp Destination => Camps.Count == 0 ? throw new ArgumentException($"{Id} has no camps") : Camps[^1];

    /// <summary>A scenario on the section: the seed, the climbers in the layout's order, the clock at its
    /// start, the player as their answers make them (#145), or as the file has them, and with what they
    /// checked of their kit (#196): a skipped water check leaves them <c>unchecked</c> litres short.
    /// Unless <paramref name="training"/> is off, it stages the training events from the seed (#209), for
    /// the players alone (#212). The player carries the <paramref name="pack"/> they chose at Base Camp,
    /// or the file's: its weight on their body with what they carry besides, its jumar and its tools on
    /// their harness, its bottles their oxygen. The Sherpa, if the section has one, is its NPC, guiding
    /// the players; <paramref name="alone"/>, the player is the only one, with no seat for a teammate
    /// (#212). The <paramref name="weather"/> is drawn from the seed through the days (#272), or held all
    /// climb long: the one given, or the file's when none is.</summary>
    public Scenario Scenario(
        double seed,
        ClimberStart? player = null,
        KitCheck? gear = null,
        bool training = true,
        IReadOnlyDictionary<PackItem, double>? pack = null,
        bool alone = false,
        ClimbWeather? weather = null)
    {
        var made = Climbing(alone, player is null ? new Climbers(Bodies, Layout) : WithPlayer(player));
        var kitted = gear is null ? made : WithKit(made, gear);
        var packs = Packs.Select(packed => packed.Id == Player && pack is not null ? packed with { Items = pack } : packed).ToList();
        PackOf PackOf(string id) => packs.FirstOrDefault(one => one.Id == id) ?? throw new ArgumentException($"{id} has no pack on {Id}");
        var bodies = kitted.Bodies.Select(body =>
        {
            var packed = PackOf(body.Id);
            return body with { Load = packed.Base + Simulation.Packs.Weight(packed.Items, PackNumbers) };
        }).ToList();
        var layout = kitted.Layout with
        {
            Climbers = [.. kitted.Layout.Climbers.Select(climber =>
            {
                var items = PackOf(climber.Id).Items;
                var carried = new Gear(
                    items[PackItem.Jumar] > 0,
                    1 + items[PackItem.IceTool],
                    items[PackItem.FirstAid] > 0,
                    items[PackItem.RescueKit] > 0);
                return climber with { Gear = carried };
            })],
        };
        var climbers = layout.Climbers.Select(climber => climber.Id).ToList();
        var sherpa = Sherpa;
        var trainees = climbers.Where(id => id != sherpa).ToList();
        var staged = training ? Staged(seed) : new StagedTraining(null, null);
        var hazards = Hazards;
        if (staged.Collapse is not null)
        {
            hazards = hazards with { Events = [staged.Collapse with { Trainees = trainees }] };
        }
        var breaking = staged.Ladder;
        var ladders = breaking is null
            ? layout.Ladders
            : [.. layout.Ladders.Select(ladder =>
                ladder.Id == breaking.Id ? ladder with { Breaks = breaking.Breaks, Trainees = trainees } : ladder)];
        var start = new OrderedDictionary<string, JsonElement>();
        if (sherpa is not null)
        {
            var arrival = new SherpaStretch(Destination.From, Destination.To);
            var home = Base is { } camp ? new SherpaStretch(camp.From, camp.To) : null;
            start[Agents.Sherpa.RuleName] = Agents.Sherpa.StartState(new SherpaStart(sherpa, trainees, arrival, home));
        }
        start[MountainClock.RuleName] = MountainClock.StartState(Clock);
        start[Weather.RuleName] = Weather.StartState(weather == ClimbWeather.Drawn
            ? new WeatherStart(seed)
            : new WeatherStart(seed, weather is { } held ? Enum.Parse<HazardWeather>(held.ToString()) : hazards.Weather));
        start[OxygenSystem.RuleName] = OxygenSystem.StartState(climbers, id => PackOf(id).Items[PackItem.Oxygen]);
        start[Body.RuleName] = Body.StartState(bodies);
        start[Simulation.Packs.RuleName] = Simulation.Packs.StartState(
            new PackStart([.. packs.Where(packed => climbers.Contains(packed.Id))], Stores),
            PackNumbers);
        start[Simulation.Tents.RuleName] = Simulation.Tents.StartState(Tents);
        start[ObjectiveHazards.RuleName] = ObjectiveHazards.StartState(hazards);
        start[Simulation.Jolts.RuleName] = Simulation.Jolts.StartState(Jolts);
        start[SlopePhysics.RuleName] = SlopePhysics.StartState(layout with { Ladders = ladders });
        return new Scenario(seed, climbers, start, sherpa is null ? null : [sherpa]);
    }

    /// <summary>The training events a seed stages (#209), once a climb each, from a chance of their own
    /// so the expedition's draws aren't touched: a serac collapse on a stretch of one of the serac zones,
    /// and a break in the middle third of one of the ladders long enough to break.</summary>
    public StagedTraining Staged(double seed)
    {
        var random = SeededRandom.FromSeed(JsMath.ToInt32(seed) ^ Training);
        var seracs = _hazards.Zones.Where(zone => zone.Kind == "serac").ToList();
        var zone = At(seracs, random.Between(0, seracs.Count - 1));
        var (lead, length, crossings) = _training;
        HazardEvent? collapse = null;
        if (zone is not null)
        {
            var room = Math.Max(0, zone.To - zone.From - length);
            var from = zone.From + random.Fraction() * room;
            var to = Math.Min(zone.To, from + length);
            collapse = new HazardEvent(Collapse, HazardKind.Serac, from, to, lead);
        }
        var crossing = At(crossings, random.Between(0, crossings.Count - 1));
        var ladder = crossing is null ? null : new LadderBreak(crossing.Id, crossing.Length * (1 + random.Fraction()) / 3);
        return new StagedTraining(collapse, ladder);
    }

    /// <summary>A serac collapse staged over <paramref name="along"/> on the spot, called
    /// <paramref name="id"/> (#245), as the seed stages one on a serac zone (<see cref="Staged"/>): the
    /// training's stretch round it, as far as the ground lets it, cracking the training's lead short of
    /// it.</summary>
    public HazardEvent CollapseOver(double along, string id)
    {
        var (lead, length, _) = _training;
        var end = new Terrain(Layout.Terrain).Length;
        var from = Math.Max(0, Math.Min(along - length / 2, end - length));
        return new HazardEvent(id, HazardKind.Serac, from, Math.Min(end, from + length), lead);
    }

    /// <summary>A ladder staged to break on the spot (#245): the first crossing long enough to break that
    /// a climber <paramref name="along"/> the ground hasn't crossed yet, the one under them too, breaking
    /// in its middle, where the seed breaks one in its middle third (<see cref="Staged"/>); none past the
    /// last of them.</summary>
    public LadderBreak? BreakAhead(double along)
    {
        var crossing = _training.Crossings.FirstOrDefault(crossing =>
            Layout.Ladders.Any(ladder => ladder.Id == crossing.Id && ladder.To > along));
        return crossing is null ? null : BreakOf(crossing.Id);
    }

    /// <summary>The ladder <paramref name="id"/> staged to break on the spot (#245), in the middle of its
    /// length.</summary>
    public LadderBreak BreakOf(string id)
    {
        var ladder = Layout.Ladders.FirstOrDefault(laid => laid.Id == id)
            ?? throw new ArgumentException($"{Id} has no ladder {id}");
        var ground = new Terrain(Layout.Terrain);
        var start = ground.Point(ladder.From);
        var end = ground.Point(ladder.To);
        var x = end.X - start.X;
        var y = end.Y - start.Y;
        return new LadderBreak(id, Math.Sqrt(x * x + y * y) / 2);
    }

    /// <summary>The bodies and the layout of the climbers who climb: everyone the file has, or,
    /// <paramref name="alone"/>, the player and the Sherpa, with no seat for a teammate (#212).</summary>
    private Climbers Climbing(bool alone, Climbers climbers)
    {
        if (!alone)
        {
            return climbers;
        }
        bool Kept(string id) => id == Player || id == Sherpa;
        return new Climbers(
            [.. climbers.Bodies.Where(body => Kept(body.Id))],
            climbers.Layout with { Climbers = [.. climbers.Layout.Climbers.Where(climber => Kept(climber.Id))] });
    }

    /// <summary>The bodies and the layout, with the player as their answers make them.</summary>
    private Climbers WithPlayer(ClimberStart player)
    {
        var (mass, fitness, technique) = player;
        static bool Mine(string id) => id == Player;
        var climbers = Layout.Climbers.Select(climber => Mine(climber.Id) ? climber with { Technique = technique } : climber);
        return new Climbers(
            [.. Bodies.Select(body => Mine(body.Id) ? body with { Mass = mass, Fitness = fitness } : body)],
            Layout with { Climbers = [.. climbers] });
    }

    /// <summary>The bodies and the layout with the player's kit: on their climber, and their water short
    /// by <c>unchecked</c> litres if they didn't fill their bottles.</summary>
    private static Climbers WithKit(Climbers climbers, KitCheck check)
    {
        var (kit, @unchecked) = check;
        static bool Mine(string id) => id == Player;
        return new Climbers(
            [.. climbers.Bodies.Select(body => Mine(body.Id) && !kit.Water ? body with { Water = body.Water + @unchecked } : body)],
            climbers.Layout with
            {
                Climbers = [.. climbers.Layout.Climbers.Select(climber => Mine(climber.Id) ? climber with { Kit = kit } : climber)],
            });
    }

    /// <summary>The file's parts, each from where the one before it ends, the first from the foot and the
    /// last to the top.</summary>
    private static IReadOnlyList<PartData> PartsOf(SectionData data, double length)
    {
        var (id, parts) = (data.Id, data.Parts);
        if (parts.Count == 0)
        {
            throw new ArgumentException($"{id} has no parts");
        }
        for (var index = 0; index < parts.Count; index += 1)
        {
            var part = parts[index];
            var from = index == 0 ? 0 : parts[index - 1].To;
            var to = index == parts.Count - 1 ? length : part.To;
            if (!(part.From == from && part.To == to && from < to))
            {
                throw new ArgumentException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The part {part.Id} of {id} isn't from {from} to {to} m along"));
            }
        }
        return parts;
    }

    /// <summary>The file's snow, level over the camps and <c>trodden</c> metres round each, as far as the
    /// ground goes, and gone from its bare ice, where it lies level on the line.</summary>
    private static SnowLayout Snow(SnowData snow, IReadOnlyList<CampData> camps, IReadOnlyList<Stretch> ice, double length)
    {
        var level = camps.Select(camp => new Stretch(Math.Max(camp.From - snow.Trodden, 0), Math.Min(camp.To + snow.Trodden, length)));
        return new SnowLayout(snow.Waves, snow.Rounding, snow.Margin, snow.Blend, snow.Seed, [.. level, .. ice]);
    }

    /// <summary>The file's stretches of bare ice, or of stones, each on the ground.</summary>
    private static IReadOnlyList<Stretch> StretchesOf(string what, IReadOnlyList<Stretch> stretches, double length, string id)
    {
        foreach (var (from, to) in stretches)
        {
            if (!(from >= 0 && from < to && to <= length))
            {
                throw new ArgumentException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The {what} from {from} to {to} m isn't on the ground of {id}"));
            }
        }
        return [.. stretches.Select(stretch => new Stretch(stretch.From, stretch.To))];
    }

    private static IReadOnlyList<Pair> Pairs(IReadOnlyList<IReadOnlyList<double>> points, string id) =>
        [.. points.Select((point, index) => point.Count == 2
            ? new Pair(point[0], point[1])
            : throw new ArgumentException($"Point {index} of {id} isn't a pair of numbers"))];

    /// <summary>The word the file names, as <typeparamref name="T"/>'s kebab-case name, or
    /// <paramref name="refusal"/>.</summary>
    private static T KindOf<T>(string name, string refusal)
        where T : struct, Enum
    {
        foreach (var kind in Enum.GetValues<T>())
        {
            if (NameOf(kind) == name)
            {
                return kind;
            }
        }
        throw new ArgumentException(refusal);
    }

    /// <summary>A word of a union as the JSON writes it: <c>PackItem.IceTool</c> is <c>ice-tool</c>.</summary>
    private static string NameOf<T>(T kind)
        where T : struct, Enum => JsonState.From(kind).GetString() ?? "";

    /// <summary>A count of the file's, as JavaScript's <c>Number</c> reads a number or its text.</summary>
    private static double NumberOf(JsonElement count) => count.ValueKind switch
    {
        JsonValueKind.Number => count.GetDouble(),
        JsonValueKind.String when count.GetString() is { } text => text.Trim().Length == 0
            ? 0
            : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : double.NaN,
        _ => double.NaN,
    };

    /// <summary>The <paramref name="index"/>th of <paramref name="all"/>, or none past their end, as
    /// JavaScript indexes an array.</summary>
    private static T? At<T>(IReadOnlyList<T> all, double index)
        where T : class => index >= 0 && index < all.Count ? all[(int)index] : null;

    /// <summary>The bodies and the layout of the climbers a scenario sets off.</summary>
    private sealed record Climbers(IReadOnlyList<BodyStart> Bodies, SlopeLayout Layout);

    /// <summary>A ladder long enough to break, and its length end to end.</summary>
    private sealed record LadderLength(string Id, double Length);

    private sealed record TrainingGround(double Lead, double Length, IReadOnlyList<LadderLength> Crossings);
}

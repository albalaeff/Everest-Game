namespace Everest.Simulation;

/// <summary>The parts of a climber the cold freezes first (#272): the face, which a hood, goggles
/// and a buff leave partly bare, and the fingers, in mittens that come off to clip in.</summary>
public enum FrostPart { Face, Fingers }

/// <summary>Where hypothermia's stages begin, in °C of the core: mild, moderate and severe, and the
/// profound cold a body dies in.</summary>
public sealed record HypothermiaStages(double Mild, double Moderate, double Severe, double Death);

/// <summary>The coldest wind chill, in °C, a climber dressed for the mountain keeps their heat in:
/// at rest, and on the move, working.</summary>
public sealed record HeatKept(double Resting, double Moving);

/// <summary>How fast the core warms again, in °C an hour: by shivering, out of the cold, while the
/// body can still rewarm itself, above moderate hypothermia; and in a tent, from the stove and the
/// bag.</summary>
public sealed record Rewarming(double Shivering, double Sheltered);

/// <summary>A part's frost, in the times bare skin takes to freeze in the chill: numb from,
/// frostnip from, frostbite from. Frostbite stays; numbness and frostnip thaw out of the freezing
/// chill.</summary>
public sealed record FrostStages(double Numb, double Nip, double Bite);

/// <summary>How sure-footed, and how fast, a mildly hypothermic climber still is: shares.</summary>
public sealed record Clumsiness(double Footing, double Stride);

/// <summary>The cold's numbers, from the knowledge base (cold.*, #272).</summary>
/// <param name="Normal">The core temperature a body keeps, in °C.</param>
/// <param name="Stages">Where hypothermia's stages begin.</param>
/// <param name="Holds">The coldest wind chill a dressed climber keeps their heat in.</param>
/// <param name="Cooling">How fast their core cools, in °C an hour, for each degree of wind chill
/// colder than they hold their heat in.</param>
/// <param name="Rewarming">How fast it warms again.</param>
/// <param name="Tent">How many degrees warmer a tent's air is than the air outside, out of the
/// wind.</param>
/// <param name="Covers">How many times slower than bare skin each part freezes, covered as climbers
/// cover it: every part.</param>
/// <param name="Frost">Where a part's frost numbs it, nips it and bites it.</param>
/// <param name="Thaw">The hours a part frostnipped takes to thaw out of the freezing chill.</param>
/// <param name="Clumsy">How sure-footed, and how fast, a mildly hypothermic climber still is.</param>
public sealed record ColdNumbers(
    double Normal,
    HypothermiaStages Stages,
    HeatKept Holds,
    double Cooling,
    Rewarming Rewarming,
    double Tent,
    IReadOnlyDictionary<FrostPart, double> Covers,
    FrostStages Frost,
    double Thaw,
    Clumsiness Clumsy);

/// <summary>The cold where a climber is, as their body feels it: the air, in °C, the wind, in
/// km/h, and whether they're in a tent, out of it.</summary>
public sealed record Exposure(double Air, double Wind, bool Sheltered);

/// <summary>A climber's cold, as saves keep it: their core, each part's frost, and the parts
/// frostbitten.</summary>
public sealed record ColdSave(double Core, IReadOnlyDictionary<FrostPart, double> Frost, IReadOnlyList<FrostPart> Bitten);

/// <summary>How cold a climber is, in words: as they feel it, never a number (spec.md → Simulation
/// systems). Losing heat is <see cref="Cold"/>; then hypothermia's stages; and the frost on each
/// part. They're the last of a climber's <see cref="Symptom"/>s, with the same values, so one is
/// the other cast.</summary>
public enum ColdSymptom
{
    Cold = Symptom.Cold,
    Shivering = Symptom.Shivering,
    Confused = Symptom.Confused,
    Unconscious = Symptom.Unconscious,
    NumbFingers = Symptom.NumbFingers,
    NumbFace = Symptom.NumbFace,
    Frostnip = Symptom.Frostnip,
    Frostbite = Symptom.Frostbite,
}

/// <summary>
/// One climber's body in the cold (#272): their core temperature and the frost on their face and
/// fingers. Colder than they hold their heat in, their core cools in proportion to how much
/// colder, faster at rest than on the move, who make heat (cold.exercise-prevents-hypothermia);
/// out of it, they shiver warm again while they still can, above moderate hypothermia
/// (cold.shivering-rewarming, cold.below-moderate-needs-heat), and a tent's stove and bag warm
/// them from any cold (cold.safe-rewarming). Mild hypothermia makes them clumsy and slow, moderate
/// stops them, severe takes their consciousness, and profound kills (cold.hypothermia-*). Skin
/// freezes by Canada's times for the wind chill (cold.freeze-time-*), slower covered, in freezing
/// air only (cold.frostbite-needs-freezing-air): numb, then frostnip, which thaws, then frostbite,
/// which stays.
/// </summary>
public sealed class Cold
{
    /// <summary>The parts the cold freezes, in the order the saves and the debrief list them.</summary>
    public static readonly IReadOnlyList<FrostPart> FrostParts = [FrostPart.Face, FrostPart.Fingers];

    private double _core;
    private readonly Dictionary<FrostPart, double> _frost;
    private readonly HashSet<FrostPart> _bitten;

    private Cold(double core, Dictionary<FrostPart, double> frost, HashSet<FrostPart> bitten)
    {
        _core = core;
        _frost = frost;
        _bitten = bitten;
    }

    /// <summary>A climber warm and unfrozen, as a scenario starts them.</summary>
    public static Cold Warm(ColdNumbers numbers) =>
        new(numbers.Normal, new Dictionary<FrostPart, double> { [FrostPart.Face] = 0, [FrostPart.Fingers] = 0 }, []);

    public static Cold Load(ColdSave save) => new(save.Core, new Dictionary<FrostPart, double>(save.Frost), [.. save.Bitten]);

    public ColdSave Save() =>
        new(_core, FrostParts.ToDictionary(part => part, part => _frost[part]), Frostbitten);

    /// <summary>Lives through <paramref name="hours"/> of the mountain's time in
    /// <paramref name="exposure"/>, on the move or not.</summary>
    public void Live(double hours, Exposure exposure, bool moving, ColdNumbers numbers, WindChill chill)
    {
        if (Dead(numbers))
        {
            return;
        }
        var felt = Felt(exposure, numbers, chill);
        var holds = moving ? numbers.Holds.Moving : numbers.Holds.Resting;
        if (exposure.Sheltered)
        {
            _core = Math.Min(numbers.Normal, _core + numbers.Rewarming.Sheltered * hours);
        }
        else if (felt.Chill < holds)
        {
            _core -= numbers.Cooling * (holds - felt.Chill) * hours;
        }
        else if (_core >= numbers.Stages.Moderate)
        {
            _core = Math.Min(numbers.Normal, _core + numbers.Rewarming.Shivering * hours);
        }
        var freezes = exposure.Sheltered || exposure.Air >= 0 ? null : felt.Freezes;
        foreach (var part in FrostParts)
        {
            Freeze(part, hours, freezes, numbers);
        }
    }

    /// <summary>Whether the cold has killed them: their core down to profound hypothermia's death.</summary>
    public bool Dead(ColdNumbers numbers) => _core <= numbers.Stages.Death;

    /// <summary>Whether they can go on at all: not below moderate hypothermia.</summary>
    public bool Stopped(ColdNumbers numbers) => _core < numbers.Stages.Moderate;

    /// <summary>Their stride as the cold leaves it: slower in mild hypothermia, as a share; nought
    /// once it stops them.</summary>
    public double Stride(ColdNumbers numbers) => Stopped(numbers) ? 0 : Mild(numbers) ? numbers.Clumsy.Stride : 1;

    /// <summary>Their footing as the cold leaves it: clumsy in mild hypothermia, as a share.</summary>
    public double Footing(ColdNumbers numbers) => Mild(numbers) ? numbers.Clumsy.Footing : 1;

    /// <summary>How the cold feels, in the order of <see cref="ColdSymptom"/>:
    /// <paramref name="losing"/>, whether they're losing heat where they are now.</summary>
    public IReadOnlyList<ColdSymptom> Symptoms(ColdNumbers numbers, bool losing)
    {
        var stages = numbers.Stages;
        bool Numb(FrostPart part) =>
            !_bitten.Contains(part) && _frost[part] >= numbers.Frost.Numb && _frost[part] < numbers.Frost.Nip;
        var nipped = FrostParts.Any(part => !_bitten.Contains(part) && _frost[part] >= numbers.Frost.Nip);
        (ColdSymptom Symptom, bool Feels)[] felt =
        [
            (ColdSymptom.Cold, _core >= stages.Mild && (losing || _core < numbers.Normal - 1)),
            (ColdSymptom.Shivering, _core < stages.Mild && _core >= stages.Moderate),
            (ColdSymptom.Confused, _core < stages.Moderate && _core >= stages.Severe),
            (ColdSymptom.Unconscious, _core < stages.Severe),
            (ColdSymptom.NumbFingers, Numb(FrostPart.Fingers)),
            (ColdSymptom.NumbFace, Numb(FrostPart.Face)),
            (ColdSymptom.Frostnip, nipped),
            (ColdSymptom.Frostbite, _bitten.Count > 0),
        ];
        return [.. felt.Where(each => each.Feels).Select(each => each.Symptom)];
    }

    /// <summary>Whether they're losing heat in <paramref name="exposure"/>, on the move or not:
    /// colder than they hold.</summary>
    public bool Losing(Exposure exposure, bool moving, ColdNumbers numbers, WindChill chill)
    {
        var holds = moving ? numbers.Holds.Moving : numbers.Holds.Resting;
        return !exposure.Sheltered && Felt(exposure, numbers, chill).Chill < holds;
    }

    /// <summary>The parts frostbitten, which stay so: for the debrief.</summary>
    public IReadOnlyList<FrostPart> Frostbitten => [.. FrostParts.Where(_bitten.Contains)];

    /// <summary>Their core temperature, in °C: never shown (spec.md → Simulation systems), but the
    /// debrief and the tests read it.</summary>
    public double Temperature => _core;

    private bool Mild(ColdNumbers numbers) => _core < numbers.Stages.Mild;

    /// <summary>The wind chill on them: the wind's in the open, the tent's warmer, still air inside it.</summary>
    private static ChillReading Felt(Exposure exposure, ColdNumbers numbers, WindChill chill) =>
        exposure.Sheltered ? chill.Of(exposure.Air + numbers.Tent, 0) : chill.Of(exposure.Air, exposure.Wind);

    /// <summary>A part's frost over <paramref name="hours"/>: it grows by the share of the time bare
    /// skin takes to freeze that passed, slower as it's covered, while the chill freezes; it thaws
    /// back otherwise, but frostbite stays.</summary>
    private void Freeze(FrostPart part, double hours, FreezeMinutes? freezes, ColdNumbers numbers)
    {
        var frost = numbers.Frost;
        if (freezes is not null)
        {
            var minutes = (freezes.Min + freezes.Max) / 2;
            _frost[part] += (hours * 60) / minutes / numbers.Covers[part];
        }
        else
        {
            var floor = _bitten.Contains(part) ? frost.Bite : 0;
            _frost[part] = Math.Max(floor, _frost[part] - (frost.Nip * hours) / numbers.Thaw);
        }
        if (_frost[part] >= frost.Bite)
        {
            _bitten.Add(part);
        }
    }
}

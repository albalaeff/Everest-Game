using System.Globalization;

namespace Everest.Simulation;

/// <summary>How a climber starts an expedition, as its scenario sets them.</summary>
/// <param name="Mass">Their own mass, in kg.</param>
/// <param name="Load">Their pack's, in kg.</param>
/// <param name="Fitness">Their VO2max at sea level, as a share of the typical client's, whom the
/// body's numbers are fitted to: 1 for them.</param>
/// <param name="Fatigue">The share of their endurance already spent: 0 fresh, 1 exhausted.</param>
/// <param name="Awake">Hours since they last slept.</param>
/// <param name="Water">The litres of water they're short of.</param>
/// <param name="Food">The kcal of food they're short of.</param>
public sealed record BodyStart(
    string Id,
    double Mass,
    double Load,
    double Fitness,
    double Fatigue,
    double Awake,
    double Water,
    double Food);

/// <summary>How tired a climber feels.</summary>
public enum Tiredness { Fresh, Tired, ProfoundlyTired, Exhausted }

/// <summary>What else a climber feels: out of breath, thirsty, hungry, sleepy, and the cold (#272),
/// whose words are <see cref="ColdSymptom"/>'s too.</summary>
public enum Symptom
{
    OutOfBreath,
    Thirsty,
    Hungry,
    Sleepy,
    Cold,
    Shivering,
    Confused,
    Unconscious,
    NumbFingers,
    NumbFace,
    Frostnip,
    Frostbite,
}

/// <summary>
/// A climber's body as they feel it, and as the self-check (#25) shows it: words, and the one
/// number a pulse oximeter on their finger reads. The player judges by symptoms, never by their
/// condition's numbers (spec.md → Simulation systems).
/// </summary>
/// <param name="Symptoms">In the order of <see cref="Symptom"/>.</param>
/// <param name="Oximeter">Their SpO2, in whole %.</param>
/// <param name="Pace">The pace they go at: the one chosen, or the rest step once they're profoundly
/// tired.</param>
public sealed record BodyView(Tiredness Tiredness, IReadOnlyList<Symptom> Symptoms, double Oximeter, Gait Pace);

/// <summary>A climber's condition, as saves keep it.</summary>
/// <param name="Fitness">Missing from the saves of builds before climbers had one (#145), which
/// can't go on.</param>
public sealed record ConditionSave(
    string Id,
    double Mass,
    double Load,
    double? Fitness,
    Gait Chosen,
    double Fatigue,
    bool Exhausted,
    double Awake,
    double Water,
    double Food);

/// <summary>
/// One climber's condition: how much of their endurance they've spent, the pace they chose, and
/// how short they are of water, food and sleep. On the move they tire at their pace's rate for
/// the work their steps do, faster the shorter they are; at rest they recover, where the body can.
/// Spent, they're exhausted and stop, until rest brings them back below profound fatigue.
/// </summary>
public sealed class Condition
{
    private const double HoursADay = 24;

    private readonly double _mass;
    private double _load;
    private readonly double _fitness;
    private Gait _chosen;
    private double _fatigue;
    private bool _exhausted;
    private double _awake;
    private double _water;
    private double _food;

    private Condition(
        string id,
        double mass,
        double load,
        double fitness,
        Gait chosen,
        double fatigue,
        bool exhausted,
        double awake,
        double water,
        double food)
    {
        Id = id;
        _mass = mass;
        _load = load;
        _fitness = fitness;
        _chosen = chosen;
        _fatigue = fatigue;
        _exhausted = exhausted;
        _awake = awake;
        _water = water;
        _food = food;
    }

    public string Id { get; }

    /// <summary>A climber as a scenario starts them, at a steady pace.</summary>
    public static Condition Start(BodyStart start)
    {
        var (id, mass, load, fitness, fatigue, awake, water, food) = start;
        double[] shortOf = [load, awake, water, food];
        var whole = mass > 0 && fitness > 0 && fatigue >= 0 && fatigue <= 1;
        if (!(whole && shortOf.All(amount => amount >= 0)))
        {
            throw new ArgumentException(
                $"{id}'s body needs a mass, a fitness, a fatigue from 0 to 1, and nothing below nought");
        }
        var exhausted = fatigue >= 1;
        return new Condition(id, mass, load, fitness, Gait.Steady, fatigue, exhausted, awake, water, food);
    }

    public static Condition Load(ConditionSave save)
    {
        var (id, mass, load, fitness, chosen, fatigue, exhausted, awake, water, food) = save;
        if (fitness is not { } known)
        {
            throw new ArgumentException($"{id}'s body was saved before climbers had a fitness (#145)");
        }
        return new Condition(id, mass, load, known, chosen, fatigue, exhausted, awake, water, food);
    }

    public ConditionSave Save() =>
        new(Id, _mass, _load, _fitness, _chosen, _fatigue, _exhausted, _awake, _water, _food);

    public void Choose(Gait pace) => _chosen = pace;

    /// <summary>What they carry from now on, in kilograms: their pack's weight changes as they
    /// drink, eat and repack at a camp (<c>Packs</c>).</summary>
    public void Carry(double kilograms)
    {
        if (!(kilograms >= 0))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{Id} can't carry {kilograms} kg"));
        }
        _load = kilograms;
    }

    /// <summary>Drinks <paramref name="litres"/>: that much less short of water, and never ahead of
    /// it.</summary>
    public void Drink(double litres) => _water = Math.Max(0, _water - litres);

    /// <summary>Eats <paramref name="kcal"/>: that much less short of food, and never ahead of it.</summary>
    public void Eat(double kcal) => _food = Math.Max(0, _food - kcal);

    /// <summary>How far their strides go, as a share of a fresh typical client's at sea level with
    /// nothing to carry: their pace's, of their fitness and the <paramref name="capacity"/> the
    /// altitude leaves of it, less what their load takes. Exhausted, they don't move.</summary>
    public double Stride(BodyNumbers numbers, double capacity)
    {
        if (_exhausted)
        {
            return 0;
        }
        var speed = numbers.Paces[Pace(numbers)].Speed;
        return (speed * capacity * _fitness * _mass) / (_mass + _load);
    }

    /// <summary>Lives through <paramref name="hours"/> of the mountain's time, on the move, their
    /// steps taking <paramref name="exertion"/> of their stride's power, or not: they grow short of
    /// water, food and sleep, and tire as <paramref name="effort"/> says or, where the body
    /// <paramref name="recovers"/>, rest. <paramref name="asleep"/>, in a tent, each hour takes its
    /// share of the hours awake off instead of adding one (#258).</summary>
    public void Live(
        double hours,
        bool moving,
        double exertion,
        bool recovers,
        BodyNumbers numbers,
        PaceEffort effort,
        bool asleep = false)
    {
        if (moving)
        {
            var rate = effort.At(numbers.Paces[Pace(numbers)], exertion);
            var spent = (rate / numbers.Endurance) * Strain(numbers) * hours;
            _fatigue = Math.Min(1, _fatigue + spent);
        }
        else if (recovers)
        {
            _fatigue = Math.Max(0, _fatigue - hours / numbers.Recovery);
        }
        _exhausted = _fatigue >= 1 || (_exhausted && _fatigue >= numbers.ProfoundlyTired);
        var days = hours / HoursADay;
        _awake = asleep
            ? Math.Max(0, _awake - hours * numbers.Sleep.Restores)
            : _awake + hours;
        _water += numbers.Water.Loss * days;
        _food += numbers.Food.Expenditure * days;
    }

    /// <summary>How they feel, on the move or not, with their SpO2 at <paramref name="saturation"/>.</summary>
    public BodyView View(BodyNumbers numbers, bool moving, double saturation)
    {
        var pace = Pace(numbers);
        var (water, food, sleep) = (numbers.Water, numbers.Food, numbers.Sleep);
        (Symptom Symptom, bool Feels)[] felt =
        [
            (Symptom.OutOfBreath, moving && pace == Gait.Faster),
            (Symptom.Thirsty, Dehydration > water.Threshold),
            (Symptom.Hungry, _food / food.Expenditure > food.HungryAfter),
            (Symptom.Sleepy, _awake > sleep.SleepyAfter),
        ];
        return new BodyView(
            TirednessOf(numbers),
            [.. felt.Where(each => each.Feels).Select(each => each.Symptom)],
            JsMath.Round(saturation),
            pace);
    }

    /// <summary>How sure-footed they are: their pace's, as tired as they are (#190).</summary>
    public double Sureness(BodyNumbers numbers)
    {
        var footing = numbers.Paces[Pace(numbers)].Footing;
        var tiredness = TirednessOf(numbers);
        if (tiredness == Tiredness.Fresh)
        {
            return footing;
        }
        return footing * (tiredness == Tiredness.Tired ? numbers.Footing.Tired : numbers.Footing.ProfoundlyTired);
    }

    /// <summary>The pace they go at: the one chosen, or the rest step once they're profoundly tired.</summary>
    private Gait Pace(BodyNumbers numbers) => _fatigue >= numbers.ProfoundlyTired ? Gait.RestStep : _chosen;

    private Tiredness TirednessOf(BodyNumbers numbers)
    {
        if (_exhausted)
        {
            return Tiredness.Exhausted;
        }
        if (_fatigue >= numbers.ProfoundlyTired)
        {
            return Tiredness.ProfoundlyTired;
        }
        return _fatigue >= numbers.Tired ? Tiredness.Tired : Tiredness.Fresh;
    }

    /// <summary>How many times faster than a fresh climber they tire: each % of their endurance that
    /// thirst, hunger and lost sleep cost them makes them tire 1% faster.</summary>
    private double Strain(BodyNumbers numbers)
    {
        var (water, food, sleep) = (numbers.Water, numbers.Food, numbers.Sleep);
        var thirst = Math.Max(0, Dehydration - water.Threshold) * water.Cost;
        var hunger = (_food / food.Expenditure) * food.Cost;
        var sleepless = Math.Max(0, _awake - sleep.SleepyAfter) * sleep.Cost;
        return 1 + (thirst + hunger + sleepless) / 100;
    }

    /// <summary>The water they're short of, as a % of their body mass: a litre of it weighs a
    /// kilogram.</summary>
    private double Dehydration => (100 * _water) / _mass;
}

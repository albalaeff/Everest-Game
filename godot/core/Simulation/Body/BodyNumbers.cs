namespace Everest.Simulation;

/// <summary>What a pace asks of a climber, against the steady pace: its speed, how fast it tires
/// them, and how sure-footed it leaves them (#190).</summary>
public sealed record PaceNumbers(double Speed, double Effort, double Footing);

/// <summary>How many metres lower the body feels for each L/min of supplemental oxygen: on the
/// move, and at rest, breathing slower.</summary>
public sealed record OxygenGain(double Moving, double Resting);

/// <summary>The altitude, in metres, above which a climber's capacity, their VO2max, falls; and the
/// % of their sea-level capacity they lose for each 1,000 m above it.</summary>
public sealed record CapacityDecline(double Onset, double Decline);

/// <summary>How sure-footed a tired climber is, and a profoundly tired one, against a fresh one
/// (#190).</summary>
public sealed record TiredFooting(double Tired, double ProfoundlyTired);

/// <summary>The litres of water a climber loses a day; the % of their body mass lost past which it
/// costs them; and the % of their endurance each further % costs.</summary>
public sealed record WaterNumbers(double Loss, double Threshold, double Cost);

/// <summary>The kcal a climber spends a day; how many days of that they can be short before
/// they're hungry; and the % of their endurance each day short costs.</summary>
public sealed record FoodNumbers(double Expenditure, double HungryAfter, double Cost);

/// <summary>The hours awake past which a climber is short of sleep; the % of their endurance each
/// hour past them costs; and the hours awake an hour's sleep takes off (#258).</summary>
public sealed record SleepNumbers(double SleepyAfter, double Cost, double Restores);

/// <summary>
/// The numbers the body runs on, handed to it (docs/conventions.md → Data, not literals): the page
/// and the room server take them from the knowledge base, and the tests have test numbers of their
/// own.
/// </summary>
/// <param name="Saturation">SpO2 at rest, in %, by the altitude the body feels, in metres, from sea
/// level up.</param>
/// <param name="OxygenGain">How many metres lower the body feels for each L/min of supplemental
/// oxygen.</param>
/// <param name="Capacity">Where a climber's capacity starts to fall, and how fast.</param>
/// <param name="Paces">Each pace against the steady one, which is 1 and 1: every pace.</param>
/// <param name="Endurance">Hours on the move at the steady pace that exhaust a fresh climber.</param>
/// <param name="Recovery">Hours of rest that bring an exhausted climber back to fresh.</param>
/// <param name="DeathZone">The altitude, in metres, above which a resting body doesn't recover: the
/// death zone.</param>
/// <param name="Tired">The share of their endurance spent at which a climber is tired.</param>
/// <param name="ProfoundlyTired">The share at which they're profoundly tired.</param>
/// <param name="Footing">How sure-footed a tired climber is, and a profoundly tired one (#190).</param>
/// <param name="Water">What thirst does.</param>
/// <param name="Food">What hunger does.</param>
/// <param name="Sleep">What lost sleep does, and what sleep gives back (#258).</param>
public sealed record BodyNumbers(
    IReadOnlyList<CurvePoint> Saturation,
    OxygenGain OxygenGain,
    CapacityDecline Capacity,
    IReadOnlyDictionary<Gait, PaceNumbers> Paces,
    double Endurance,
    double Recovery,
    double DeathZone,
    double Tired,
    double ProfoundlyTired,
    TiredFooting Footing,
    WaterNumbers Water,
    FoodNumbers Food,
    SleepNumbers Sleep);

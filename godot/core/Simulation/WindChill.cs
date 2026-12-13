namespace Everest.Simulation;

/// <summary>Canada's names for the risk of frostbite at a wind chill, from the least
/// (cold.wind-chill-*).</summary>
public enum FrostbiteRisk
{
    Low,
    Moderate,
    High,
    VeryHigh,
    Severe,
    Extreme,
}

/// <summary>How soon bare skin can freeze, in minutes: from the soonest to the latest.</summary>
public sealed record FreezeMinutes(double Min, double Max);

/// <summary>A risk over low: the warmest wind chill it starts at, in whole degrees, and how soon
/// bare skin can freeze in it, in minutes, where Canada gives a time.</summary>
public sealed record RiskBand(double From, FreezeMinutes? Freezes);

/// <summary>
/// The wind chill's numbers, from the knowledge base (#260): the index's terms,
/// constant + air·T − wind·V^power + airInWind·T·V^power for the air at T °C and the wind at
/// V km/h 10 m up, and the warmest air and the calmest wind it holds for (cold.wind-chill-*); what
/// the meter multiplies the wind in its hand by for the wind 10 m up
/// (gear.wind-meter-chill-factor); and Canada's bands of the risk of frostbite, with the minutes
/// bare skin can freeze in each (cold.wind-chill-&lt;risk&gt;, cold.freeze-time-&lt;risk&gt;).
/// </summary>
/// <param name="Risks">Each risk's band but <see cref="FrostbiteRisk.Low"/>'s: every one of them.</param>
public sealed record WindChillNumbers(
    double Constant,
    double Air,
    double Wind,
    double AirInWind,
    double Power,
    double Warmest,
    double Calmest,
    double Factor,
    IReadOnlyDictionary<FrostbiteRisk, RiskBand> Risks);

/// <summary>A wind chill, in °C, its risk of frostbite, and how soon bare skin can freeze in it.</summary>
public sealed record ChillReading(double Chill, FrostbiteRisk Risk, FreezeMinutes? Freezes);

/// <summary>
/// The wind chill (#260): how cold the air feels on bare skin in the wind, by the index Canada and
/// the United States have used since 2001, from the air's temperature and the wind in hand, as a
/// pocket weather meter reads it (gear.wind-meter-readings), raised to the wind 10 m up that the
/// index takes (gear.wind-meter-chill-factor). Where the index doesn't hold, in a calm or in air
/// over its warmest, the chill is the air's own. Its risk of frostbite is Canada's, by the band its
/// whole degrees fall in. It's the core's since #272, the body's cold as much as the meter's: the
/// wind's power is raised with square roots (<see cref="Simulation.Power"/>), so it comes out the
/// same everywhere.
/// </summary>
public sealed class WindChill
{
    /// <summary>The risks of frostbite, from the least.</summary>
    public static readonly IReadOnlyList<FrostbiteRisk> FrostbiteRisks =
    [
        FrostbiteRisk.Low,
        FrostbiteRisk.Moderate,
        FrostbiteRisk.High,
        FrostbiteRisk.VeryHigh,
        FrostbiteRisk.Severe,
        FrostbiteRisk.Extreme,
    ];

    /// <summary>The risks over low, the worst first: a chill has the first whose band it's in.</summary>
    private static readonly IReadOnlyList<FrostbiteRisk> WorstFirst =
        [.. FrostbiteRisks.Where(risk => risk != FrostbiteRisk.Low).Reverse()];

    private readonly WindChillNumbers _numbers;
    private readonly Power _power;

    public WindChill(WindChillNumbers numbers)
    {
        var froms = WorstFirst.Select(risk => numbers.Risks[risk].From).ToList();
        var warmer = froms.Select((from, at) => at == 0 || from > froms[at - 1]).All(rises => rises);
        if (!(warmer && numbers.Factor > 0 && numbers.Power > 0 && numbers.Calmest >= 0))
        {
            throw new ArgumentException("The risks of frostbite have to start colder as they rise");
        }
        _numbers = numbers;
        _power = new Power(numbers.Power);
    }

    /// <summary>The wind chill of air at <paramref name="air"/> °C in a wind the meter reads at
    /// <paramref name="wind"/> km/h in its hand.</summary>
    public ChillReading Of(double air, double wind)
    {
        var chill = Chill(air, wind);
        var degrees = JsMath.Round(chill);
        var risks = _numbers.Risks;
        var risk = WorstFirst.Where(band => degrees <= risks[band].From).Select(band => (FrostbiteRisk?)band).FirstOrDefault()
            ?? FrostbiteRisk.Low;
        return new ChillReading(chill, risk, risk == FrostbiteRisk.Low ? null : risks[risk].Freezes);
    }

    /// <summary>The index, for the wind 10 m up; the air itself where it doesn't hold.</summary>
    private double Chill(double air, double wind)
    {
        var numbers = _numbers;
        var high = wind * numbers.Factor;
        if (air > numbers.Warmest || high < numbers.Calmest)
        {
            return air;
        }
        var blown = _power.Of(high);
        return numbers.Constant + numbers.Air * air - numbers.Wind * blown + numbers.AirInWind * air * blown;
    }
}

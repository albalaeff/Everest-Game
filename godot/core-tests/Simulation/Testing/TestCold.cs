using Everest.Simulation;

namespace Everest.Simulation.Testing;

/// <summary>
/// The cold for the core's tests (#272): hypothermia's stages; a climber holding their heat down
/// to −20 °C of wind chill at rest and −45 °C on the move, cooling 0.02 °C an hour a degree colder;
/// shivering warm at 3.5 °C an hour, a tent at 1.5; covered skin three and forty times slower than
/// bare; Canada's index and bands. Made up, near the knowledge base's, to show the body. It isn't
/// game code: only tests use it.
/// </summary>
public sealed class TestCold
{
    public ColdNumbers Numbers { get; } = new(
        Normal: 37,
        Stages: new(Mild: 35, Moderate: 32, Severe: 28, Death: 24),
        Holds: new(Resting: -20, Moving: -45),
        Cooling: 0.02,
        Rewarming: new(Shivering: 3.5, Sheltered: 1.5),
        Tent: 8,
        Covers: new Dictionary<FrostPart, double> { [FrostPart.Face] = 3, [FrostPart.Fingers] = 40 },
        Frost: new(Numb: 0.5, Nip: 1, Bite: 2),
        Thaw: 0.5,
        Clumsy: new(Footing: 0.6, Stride: 0.8));

    public WindChill Chill { get; } = new(new WindChillNumbers(
        Constant: 13.12,
        Air: 0.6215,
        Wind: 11.37,
        AirInWind: 0.3965,
        Power: 0.16,
        Warmest: 10,
        Calmest: 4.8,
        Factor: 1.5,
        Risks: new Dictionary<FrostbiteRisk, RiskBand>
        {
            [FrostbiteRisk.Moderate] = new(-10, null),
            [FrostbiteRisk.High] = new(-28, new FreezeMinutes(10, 30)),
            [FrostbiteRisk.VeryHigh] = new(-40, new FreezeMinutes(5, 10)),
            [FrostbiteRisk.Severe] = new(-48, new FreezeMinutes(2, 5)),
            [FrostbiteRisk.Extreme] = new(-55, new FreezeMinutes(2, 2)),
        }));

    /// <summary>A storm at Camp 1: −20 °C air in a 60 km/h wind, a wind chill of about −39 °C,
    /// Canada's high risk: bare skin freezes in 10 to 30 minutes.</summary>
    public Exposure Storm { get; } = new(Air: -20, Wind: 60, Sheltered: false);

    /// <summary>The body's sense of the cold in a weather that's always <paramref name="exposure"/>'s
    /// air and wind: the storm's unless it says otherwise.</summary>
    public ColdSense In(Exposure? exposure = null) => new(Numbers, Chill, new SteadyWeather(exposure ?? Storm));

    /// <summary>How fast a climber at rest in <paramref name="exposure"/>, the storm unless it says
    /// otherwise, cools, in °C an hour.</summary>
    public double Cooling(Exposure? exposure = null)
    {
        var (air, wind, _) = exposure ?? Storm;
        return Numbers.Cooling * (Numbers.Holds.Resting - Chill.Of(air, wind).Chill);
    }

    /// <summary>A weather that never changes: <paramref name="exposure"/>'s air at any altitude, and
    /// its wind.</summary>
    private sealed class SteadyWeather(Exposure exposure) : IOutdoors
    {
        public double AirNow(double altitude) => exposure.Air;

        public double WindNow() => exposure.Wind;
    }
}

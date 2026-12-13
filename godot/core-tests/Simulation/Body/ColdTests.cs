using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>The body in the cold (#272), as <c>cold.test.ts</c> says.</summary>
public class ColdTests
{
    private static readonly TestCold TestCold = new();
    private static readonly ColdNumbers Numbers = TestCold.Numbers;
    private static readonly WindChill Chill = TestCold.Chill;
    private static readonly Exposure Storm = TestCold.Storm;

    /// <summary>A gale at −30 °C: a wind chill of about −53 °C, a severe risk, freezing in 2 to 5
    /// minutes.</summary>
    private static readonly Exposure Gale = new(Air: -30, Wind: 60, Sheltered: false);

    /// <summary>How fast a climber at rest in the storm cools, in °C an hour.</summary>
    private static readonly double Cooling = TestCold.Cooling();

    private static readonly Exposure StillNight = new(Air: -10, Wind: 4, Sheltered: false);
    private static readonly Exposure Tent = Storm with { Sheltered = true };

    /// <summary><paramref name="cold"/> lives <paramref name="hours"/> in <paramref name="exposure"/>,
    /// an hour at a time, moving or not.</summary>
    private static Cold Live(Cold cold, double hours, Exposure exposure, bool moving = false)
    {
        for (var hour = 0; hour < hours; hour += 1)
        {
            cold.Live(1, exposure, moving, Numbers, Chill);
        }
        return cold;
    }

    private static IReadOnlyList<ColdSymptom> Symptoms(Cold cold, Exposure exposure, bool moving = false) =>
        cold.Symptoms(Numbers, cold.Losing(exposure, moving, Numbers, Chill));

    [Fact]
    public void KeepsItsHeatOnAStillNightAndOnTheMoveInAStorm()
    {
        Assert.Equal(37, Live(Cold.Warm(Numbers), 8, StillNight).Temperature);
        Assert.Equal(37, Live(Cold.Warm(Numbers), 8, Storm, true).Temperature);
        Assert.Empty(Symptoms(Cold.Warm(Numbers), StillNight));
    }

    [Fact]
    public void LosesItAtRestInAStormInProportionToHowMuchColderThanItHolds()
    {
        var chill = Chill.Of(Storm.Air, Storm.Wind).Chill;
        var cold = Live(Cold.Warm(Numbers), 1, Storm);
        Expect.Close(37 - 0.02 * (-20 - chill), cold.Temperature, 9);
        // An hour of it nips the face, too, behind its hood, goggles and buff.
        Assert.Equal([ColdSymptom.Cold, ColdSymptom.Frostnip], Symptoms(cold, Storm));
    }

    [Fact]
    public void GoesThroughHypothermiasStagesToDeathRestingInTheStorm()
    {
        var cold = Cold.Warm(Numbers);
        ColdSymptom[] stages = [ColdSymptom.Cold, ColdSymptom.Shivering, ColdSymptom.Confused, ColdSymptom.Unconscious];
        IEnumerable<ColdSymptom> Felt(double hours)
        {
            Live(cold, hours, Storm);
            return Symptoms(cold, Storm).Where(stages.Contains);
        }
        double HoursTo(double temperature) => (37 - temperature) / Cooling;
        Assert.Equal([ColdSymptom.Shivering], Felt(Math.Ceiling(HoursTo(35))));
        Assert.Equal(0.8, cold.Stride(Numbers));
        Assert.Equal(0.6, cold.Footing(Numbers));
        Assert.Equal([ColdSymptom.Confused], Felt(Math.Ceiling(HoursTo(32)) - Math.Ceiling(HoursTo(35))));
        Assert.True(cold.Stopped(Numbers));
        Assert.Equal(0, cold.Stride(Numbers));
        Assert.Equal([ColdSymptom.Unconscious], Felt(Math.Ceiling(HoursTo(28)) - Math.Ceiling(HoursTo(32))));
        Assert.False(cold.Dead(Numbers));
        Live(cold, Math.Ceiling(HoursTo(24)) - Math.Ceiling(HoursTo(28)), Storm);
        Assert.True(cold.Dead(Numbers));
        var dead = cold.Temperature;
        Live(cold, 5, Tent);
        Assert.Equal(dead, cold.Temperature);
    }

    [Fact]
    public void ShiversItselfWarmOutOfTheColdWhileItCanAndNeedsATentsHeatPastThat()
    {
        var shivering = Live(Cold.Warm(Numbers), Math.Ceiling(3.5 / Cooling), Storm);
        Assert.True(shivering.Temperature < 35);
        Assert.True(shivering.Temperature > 32);
        Live(shivering, 1, StillNight);
        Assert.True(shivering.Temperature > 35);
        var confused = Live(Cold.Warm(Numbers), Math.Ceiling(6 / Cooling), Storm);
        Assert.True(confused.Temperature < 32);
        var before = confused.Temperature;
        Live(confused, 2, StillNight);
        Assert.Equal(before, confused.Temperature);
        Live(confused, 2, Tent);
        Expect.Close(before + 3, confused.Temperature, 9);
    }

    [Fact]
    public void FreezesTheFaceBeforeTheFingersNumbThenFrostnipWhichThaws()
    {
        // Bare skin freezes in 20 minutes, on the band's middle; the face three times slower.
        var cold = Cold.Warm(Numbers);
        cold.Live(0.6, Storm, true, Numbers, Chill);
        Assert.Equal([ColdSymptom.NumbFace], Symptoms(cold, Storm, true));
        cold.Live(0.5, Storm, true, Numbers, Chill);
        Assert.Equal([ColdSymptom.Frostnip], Symptoms(cold, Storm, true));
        cold.Live(1, Tent, false, Numbers, Chill);
        Assert.Empty(Symptoms(cold, Tent));
        Assert.Empty(cold.Frostbitten);
    }

    [Fact]
    public void FrostbitesWhatStaysOutLongerAndFrostbiteStays()
    {
        var cold = Cold.Warm(Numbers);
        Live(cold, 6, Storm, true);
        Assert.Equal([FrostPart.Face], cold.Frostbitten);
        Live(cold, 5, Gale, true);
        Assert.Equal([FrostPart.Face, FrostPart.Fingers], cold.Frostbitten);
        Live(cold, 10, Tent);
        Assert.Equal([FrostPart.Face, FrostPart.Fingers], cold.Frostbitten);
        Assert.Equal([ColdSymptom.Frostbite], Symptoms(cold, Tent));
    }

    [Fact]
    public void FreezesNoSkinInAirAboveFreezingNorInAModerateWindChill()
    {
        var thaw = new Exposure(Air: 1, Wind: 80, Sheltered: false);
        var unfrozen = new Dictionary<FrostPart, double> { [FrostPart.Face] = 0, [FrostPart.Fingers] = 0 };
        Expect.SameJson<IReadOnlyDictionary<FrostPart, double>>(unfrozen, Live(Cold.Warm(Numbers), 8, thaw, true).Save().Frost);
        Expect.SameJson<IReadOnlyDictionary<FrostPart, double>>(unfrozen, Live(Cold.Warm(Numbers), 8, StillNight).Save().Frost);
    }

    [Fact]
    public void GoesOnExactlyFromItsSave()
    {
        var cold = Live(Cold.Warm(Numbers), 3, Storm);
        var again = Cold.Load(cold.Save());
        Live(cold, 2, Storm);
        Live(again, 2, Storm);
        Expect.SameJson(cold.Save(), again.Save());
    }

    [Fact]
    public void SavesAsTodaysGameDoesItsCoreEachPartsFrostAndThePartsBitten()
    {
        var cold = Live(Cold.Warm(Numbers), 6, Storm, true);

        var save = JsonState.From(cold.Save());

        Assert.Equal(["core", "frost", "bitten"], save.EnumerateObject().Select(entry => entry.Name));
        Assert.Equal(["face", "fingers"], save.GetProperty("frost").EnumerateObject().Select(entry => entry.Name));
        Assert.Equal("[\"face\"]", save.GetProperty("bitten").GetRawText());
        Expect.SameJson(cold.Save(), Cold.Load(JsonState.To<ColdSave>(save)).Save());
    }

    [Fact]
    public void NamesEachSymptomAsASymptomOfTheBodyDoesWithTheSameWord()
    {
        foreach (var symptom in Enum.GetValues<ColdSymptom>())
        {
            Assert.Equal(JsonState.Text(symptom), JsonState.Text((Symptom)symptom));
        }
        Assert.Equal(
            "[\"cold\",\"shivering\",\"confused\",\"unconscious\",\"numb-fingers\",\"numb-face\",\"frostnip\",\"frostbite\"]",
            JsonState.Text(Enum.GetValues<ColdSymptom>()));
    }
}

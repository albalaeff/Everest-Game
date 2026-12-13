using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Content.Tests;

/// <summary>What the tent facts' tests share: the knowledge base, and the facts from it.</summary>
internal static class TentKnowledge
{
    public static readonly KnowledgeBase Knowledge = new(KnowledgeFiles.All);
    public static readonly TentFacts Facts = new(Knowledge);

    public static TentNumbers Numbers => Facts.Numbers;

    public static TentSizes Sizes => Facts.Sizes;

    public static KnowledgeRange Range(string id) => Knowledge.Range(id);

    public static double Fact(string id) => Knowledge.Number(id);
}

/// <summary>The tents' coefficients, held to the facts they were fitted to (#258).</summary>
public class TentFactsTheStoveFromTheKnowledgeBaseTests
{
    [Fact]
    public void MeltsALitreOfSnowOnTheGasACanistersLaboratoryLitresGiveItThreeToFourTimesOver()
    {
        var boiled = TentKnowledge.Range("gear.stove-water-boiled");
        var harder = TentKnowledge.Range("gear.snow-melt-fuel");
        var canister = TentKnowledge.Fact("gear.gas-canister") * 1000;
        var melt = TentKnowledge.Numbers.Melt;

        Assert.True(melt.Gas >= canister / boiled.Max * harder.Min);
        Assert.True(melt.Gas <= canister / boiled.Min * harder.Max);
        Assert.Equal(1, melt.Litres);
    }

    [Fact]
    public void TakesThreeToFourTimesALaboratoryBoilToMeltItAndACanistersLitresWithinTheTimeItBurns()
    {
        var boil = TentKnowledge.Range("gear.stove-boil-time");
        var harder = TentKnowledge.Range("gear.snow-melt-fuel");
        var minutes = TentKnowledge.Numbers.Melt.Seconds / 60;
        var litres = TentKnowledge.Fact("gear.gas-canister") * 1000 / TentKnowledge.Numbers.Melt.Gas;

        Assert.True(minutes >= boil.Min * harder.Min);
        Assert.True(minutes <= boil.Max * harder.Max);
        Assert.True(litres * minutes <= TentKnowledge.Fact("gear.stove-burn-time"));
        Assert.True(litres * minutes > 0.75 * TentKnowledge.Fact("gear.stove-burn-time"));
    }

    [Fact]
    public void CooksAMealWithThePouchsWaterAndEnergyInItsWaitAndTheTimeToBoilItsWaterOnLessGasThanMeltingIt()
    {
        var (_, melt, meal, _, _) = TentKnowledge.Numbers;

        Assert.Equal(TentKnowledge.Fact("gear.meal-water"), meal.Water);
        Assert.Equal(TentKnowledge.Fact("gear.meal-energy"), meal.Kcal);
        Assert.True(meal.Seconds / 60 > TentKnowledge.Fact("gear.meal-wait"));
        Assert.True(
            meal.Seconds / 60
            <= TentKnowledge.Fact("gear.meal-wait") + TentKnowledge.Range("gear.stove-boil-time").Max * TentKnowledge.Range("gear.snow-melt-fuel").Max);
        Assert.True(meal.Gas < melt.Gas * meal.Water);
        Assert.True(meal.Gas > TentKnowledge.Fact("gear.gas-canister") * 1000 / TentKnowledge.Range("gear.stove-water-boiled").Max * meal.Water);
    }
}

public class TentFactsSleepAndTheTentsSizesTests
{
    [Fact]
    public void RingsTheAlarmABreakfastBeforeTheHourClimbersLeaveBaseCampAndNapsAnHour()
    {
        Assert.Equal((TentKnowledge.Fact("time.base-camp-departure") - TentKnowledge.Fact("time.breakfast")) * 3600, TentKnowledge.Numbers.Wake);
        Assert.Equal(2 * 3600, TentKnowledge.Numbers.Wake);
        Assert.Equal(3600, TentKnowledge.Numbers.Nap);
    }

    [Fact]
    public void ClearsTheEighteenHoursAwakeThatGoWithSixHoursSleep()
    {
        var slept = TentKnowledge.Fact("body.acute-sleep-loss");

        Expect.Close(TentKnowledge.Fact("body.sleepy-after"), TentKnowledge.Fact("body.sleep-restores") * slept, 9);
    }

    [Fact]
    public void CountsACanistersGasInGramsAsTheCampsGasIsCounted()
    {
        Assert.Equal(TentKnowledge.Fact("gear.gas-canister") * 1000, TentKnowledge.Facts.Canister);
        Assert.Equal(227, TentKnowledge.Facts.Canister);
    }

    [Fact]
    public void DrawsAnExpeditionDomeAtItsFloorsLengthAndItsPeakLowerThanAClimberWithAVestibuleThatCoversItsGround()
    {
        var sizes = TentKnowledge.Sizes;

        Assert.Equal(TentKnowledge.Fact("gear.tent-length"), sizes.Length);
        Assert.Equal(TentKnowledge.Fact("gear.tent-height"), sizes.Height);
        Assert.True(sizes.Height < 1.77);
        Expect.Close(TentKnowledge.Fact("gear.tent-vestibule"), sizes.Vestibule * TentKnowledge.Fact("gear.tent-width") / 2, 9);
        Expect.Close(sizes.Vestibule / 2, sizes.Tail, 9);
        Assert.Equal(new DomeSize(TentKnowledge.Fact("gear.dome-tent-width"), TentKnowledge.Fact("gear.dome-tent-height")), sizes.Dome);
        Assert.True(sizes.Dome.Height > 1.77);
    }

    /// <summary>Not one of today's tests: today's TentFacts read the same numbers and sizes from the
    /// same knowledge base (Recorded/tents.json), to the last digit.</summary>
    [Fact]
    public void ReadsTheNumbersAndSizesTodaysGameReads()
    {
        var facts = TentKnowledge.Facts;

        Today.Same(
            Today.Recorded("tents.json").GetProperty("facts"),
            JsonState.From(new { numbers = facts.Numbers, sizes = facts.Sizes, canister = facts.Canister }));
    }
}

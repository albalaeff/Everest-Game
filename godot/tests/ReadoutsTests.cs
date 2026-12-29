using Everest.Content;
using Everest.Core;
using Everest.Physics;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests;

public class ReadoutsTests
{
    [Theory]
    [InlineData(PackItem.Food, 0, false)]
    [InlineData(PackItem.Food, 0.5, false)]
    [InlineData(PackItem.Food, 1, true)]
    [InlineData(PackItem.Water, 0, false)]
    [InlineData(PackItem.Water, 0.25, true)]
    [InlineData(PackItem.Jumar, 1, false)]
    public void BackpackOffersUseOnlyWhenThereIsEnoughOfAProvision(PackItem item, double count, bool usable) =>
        Assert.Equal(usable, Packs.CanUse(item, count));

    [Fact]
    public void TheSelfCheckNamesABrokenLegEvenWhenTheClimberFeelsFresh()
    {
        var leg = new Injury(InjuryPart.Leg, InjuryKind.Fracture, 1392, Tourniquet: false, Splinted: false, Aid: 0);
        var words = TextFile.Parse(ContentFiles.Text("debrief.json"));
        var key = Assert.Single(Readouts.SelfCheck([], [leg]));

        Assert.Equal("a broken leg", words.In(Language.English).Say(key));
        Assert.Equal("перелом ноги", words.In(Language.Russian).Say(key));
        Assert.Equal([key], Readouts.SelfCheck([], [leg with { Splinted = true }]));
        Assert.Equal([key, "numb-fingers"], Readouts.SelfCheck([Symptom.NumbFingers], [leg]));
    }

    [Fact]
    public void WithoutAnInjuryTheSelfCheckKeepsTheUsualSymptoms()
    {
        Assert.Empty(Readouts.SelfCheck([], []));
        Assert.Equal(["out-of-breath", "thirsty"], Readouts.SelfCheck([Symptom.OutOfBreath, Symptom.Thirsty], []));
    }

    [Theory]
    [InlineData(6.4, "06:24")]
    [InlineData(6.4166, "06:24")]
    [InlineData(23.999, "23:59")]
    [InlineData(24.5, "00:30")]
    [InlineData(-0.5, "23:30")]
    [InlineData(13, "13:00")]
    public void TheClockShowsTheMinuteItIs(double hour, string shown) => Assert.Equal(shown, Readouts.Clock(hour));

    [Fact]
    public void AnAltitudeIsWrittenToTheMetreAsEachLanguageWritesNumbers()
    {
        Assert.Equal("5,412", Readouts.Altitude(Language.English, 5411.6));
        Assert.Equal("5 412", Readouts.Altitude(Language.Russian, 5411.6).Replace(' ', ' '));
    }

    [Theory]
    [InlineData(2.17, 2, 10)]
    [InlineData(0.66, 0, 40)]
    [InlineData(0.999, 1, 0)]
    [InlineData(-1, 0, 0)]
    public void AWhileIsHoursAndMinutes(double hours, int whole, int minutes) => Assert.Equal((whole, minutes), Readouts.Span(hours));

    [Theory]
    [InlineData(0.844, 84)]
    [InlineData(1.2, 100)]
    [InlineData(-0.1, 0)]
    public void APercentIsWhole(double share, int percent) => Assert.Equal(percent, Readouts.Percent(share));

    [Theory]
    [InlineData(6.4, 2.1666, false)]
    [InlineData(9.0, 0.4333, true)]
    [InlineData(8.5666, 0, true)]
    [InlineData(16, 16.5666, false)]
    [InlineData(20, 12.5666, false)]
    [InlineData(-1, 9.5666, false)]
    public void TheSunIsOnTheIceInItsWarmHoursAndComesAgainTomorrow(double hour, double hours, bool on)
    {
        var (left, now) = Readouts.Sun(hour, 8.5666, 16);
        Assert.Equal(on, now);
        Assert.Equal(hours, left, 3);
    }

    public enum Named { ProfoundlyTired, IceTool, RestStep, Water }

    [Theory]
    [InlineData(2, 4, true, 3.0, true, true)]
    [InlineData(0, 4, true, 3.0, false, true)]
    [InlineData(4, 4, true, 3.0, true, false)]
    [InlineData(3.5, 4, true, null, true, false)]
    [InlineData(1, 4, true, 0.5, true, false)]
    [InlineData(1, 4, true, null, true, true)]
    [InlineData(1, 4, false, null, false, false)]
    public void OneIsLeftOrTakenAtACampAsFarAsThePackAndTheStoreAllow(double count, double most, bool atCamp, double? held, bool less, bool more) =>
        Assert.Equal((less, more), Readouts.LeaveTake(count, most, atCamp, held));

    [Theory]
    [InlineData(Named.ProfoundlyTired, "profoundly-tired")]
    [InlineData(Named.IceTool, "ice-tool")]
    [InlineData(Named.RestStep, "rest-step")]
    [InlineData(Named.Water, "water")]
    public void TheCoresNamesAreWrittenAsContentWritesThem(Named name, string word) => Assert.Equal(word, Readouts.Word(name));
}

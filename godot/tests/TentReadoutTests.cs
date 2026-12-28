using Everest.Content;
using Everest.Core;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests;

public class TentReadoutTests
{
    private static readonly TentFacts Facts = new(new KnowledgeBase(KnowledgeFiles.All));
    private static readonly TextFile Words = TextFile.Parse(Repository.Text("content/tent.json"));
    private static readonly TextFile Camps = TextFile.Parse(Repository.Text("content/pack.json"));

    private static readonly Dictionary<Chore, Lack?> Able = Tents.Chores.ToDictionary(chore => chore, _ => (Lack?)null);

    [Fact]
    public void ItSaysTheCampTheTentIsIn()
    {
        var panel = Read(BaseCamp());

        Assert.Equal("Base Camp", panel.Where);
    }

    [Fact]
    public void TheStoresAreTheBottlesTheCampsGasAndMealsThePacksBarsAndOxygen()
    {
        var camp1 = Tent("camp-1", gas: Facts.Canister * 1.5, meals: 6);
        var stores = Read(camp1, water: 1.5, bottles: 2, bars: 3, oxygen: 0).Stores;

        Assert.Equal(["water", "gas", "meals", "bars", "oxygen"], stores.Select(store => store.Key));
        Assert.Equal(["water", "gas", "meal", "food", "oxygen"], stores.Select(store => store.Picture));
        Assert.Equal("1.5/2 L", stores[0].Amount);
        Assert.Equal(0.75, stores[0].Share!.Value, 6);
        Assert.Equal($"{Math.Floor(Facts.Canister * 1.5 + 0.5):#,0} g", stores[1].Amount);
        // The canister on the stove is half gone; the full one beside it isn't on the meter.
        Assert.Equal(0.5, stores[1].Share!.Value, 6);
        Assert.Equal("6", stores[2].Amount);
        Assert.Null(stores[2].Share);
        Assert.Equal("3", stores[3].Amount);
        Assert.True(stores[4].None);
        Assert.False(stores[3].None);
    }

    [Fact]
    public void BaseCampsKitchenNeverRunsOut()
    {
        var stores = Read(BaseCamp()).Stores;

        Assert.Equal("∞", stores[1].Amount);
        Assert.Null(stores[1].Share);
        Assert.Equal("∞", stores[2].Amount);
        Assert.False(stores[2].None);
    }

    [Fact]
    public void EachChoreSaysWhatItTakesAndGivesByTheTentsNumbers()
    {
        var chores = Read(BaseCamp()).Chores;

        Assert.Equal([Chore.Melt, Chore.Cook, Chore.Nap, Chore.Sleep, Chore.Guitar], chores.Select(chore => chore.Chore));
        Assert.Equal(["melt", "cook", "nap", "sleep", "guitar"], chores.Select(chore => chore.Glyph));
        var melt = chores[0];
        Assert.Equal("Melt snow", melt.Name);
        Assert.Equal(["clock", "flame", "drop"], melt.Marks.Select(mark => mark.Glyph));
        Assert.Equal($"{Math.Floor(Facts.Numbers.Melt.Seconds / 60 + 0.5)} min", melt.Marks[0].Text);
        Assert.Equal($"+{Facts.Numbers.Melt.Litres:0.#} L", melt.Marks[2].Text);
        Assert.All(chores, chore => Assert.True(chore.Able));
        Assert.All(chores, chore => Assert.False(chore.Doing));
        Assert.Equal(["clock", "flame", "drop", "energy"], chores[1].Marks.Select(mark => mark.Glyph));
        Assert.Equal(["alarm"], chores[3].Marks.Select(mark => mark.Glyph));
        Assert.Equal(Readouts.Clock(Facts.Numbers.Wake / 3600), chores[3].Marks[0].Text);
        Assert.Empty(chores[4].Marks);
    }

    [Fact]
    public void WhatAChoreLacksIsCrossedOutAndMarksItsSquare()
    {
        var lacks = new Dictionary<Chore, Lack?>(Able) { [Chore.Melt] = Lack.Gas, [Chore.Cook] = Lack.Meals, [Chore.Guitar] = Lack.Guitar };
        var chores = Read(Tent("camp-1", gas: 0, meals: 0, lacks: lacks)).Chores;

        Assert.False(chores[0].Able);
        Assert.Equal("flame", chores[0].Lacks);
        Assert.True(chores[0].Marks.Single(mark => mark.Glyph == "flame").Lacking);
        Assert.False(chores[0].Marks.Single(mark => mark.Glyph == "drop").Lacking);
        // No meals: the meal's glyph is added, crossed out, with none.
        Assert.Equal(new TentMark("food", "0", true), chores[1].Marks[^1]);
        Assert.Equal([new TentMark("tent", "Base Camp", true)], chores[4].Marks);
        Assert.True(chores[2].Able);
    }

    [Fact]
    public void TheChoreInHandSaysHowLongItHasLeftAndItsStop()
    {
        var melting = Read(BaseCamp(chore: Chore.Melt, progress: 0.4) with { Whole = Facts.Numbers.Melt.Seconds });
        var melt = melting.Chores[0];

        Assert.True(melt.Doing);
        Assert.Equal(0.4, melt.Progress);
        var left = (int)Math.Ceiling(Facts.Numbers.Melt.Seconds * 0.6 / 60 - 1e-9);
        Assert.Equal($"{left} min", melt.Left);
        Assert.Equal([new TentMark("clock", $"{left} min"), new TentMark("stop", "Stop")], melt.Marks);
        Assert.Equal(new TentNote("alert", "Door open for the fumes", true), melting.Note);

        var guitar = Read(BaseCamp(chore: Chore.Guitar)).Chores[4];
        Assert.Equal([new TentMark("stop", "Stop")], guitar.Marks);
        Assert.Null(guitar.Left);
    }

    [Fact]
    public void AsleepTheNightWaitsAndOnlyTheWayOutIsLeft()
    {
        // Asleep at 22:00 with the alarm at the knowledge base's hour: the hours to it, over midnight.
        var night = 22 * 3600.0;
        var until = MountainClock.SecondsADay - night + Facts.Numbers.Wake;
        var panel = Read(BaseCamp(chore: Chore.Sleep) with { Whole = until });
        var minutes = (int)Math.Ceiling(until / 60 - 1e-9);

        Assert.True(panel.Asleep);
        Assert.Equal($"{minutes / 60} h {minutes % 60} min", panel.Chores[3].Left);
        Assert.Equal(new TentMark("stop", "Wake up"), panel.Chores[3].Marks[^1]);
        Assert.Equal("sleepy", panel.Note!.Glyph);
        Assert.False(panel.Note.Danger);
        Assert.Equal([TentAct.Leave], panel.Doings.Where(doing => doing.Able).Select(doing => doing.Act));
    }

    [Fact]
    public void StartingSleepAtTheAlarmShowsTheNextDay()
    {
        var tent = BaseCamp(chore: Chore.Sleep) with { Whole = MountainClock.SecondsADay };
        var sleep = Read(tent).Chores.Single(chore => chore.Chore == Chore.Sleep);

        Assert.Equal("24 h 0 min", sleep.Left);
        Assert.Contains(new TentMark("clock", "24 h 0 min"), sleep.Marks);
    }

    [Fact]
    public void AwakeTheyDrinkAndEatWhileThereIsWaterAndABar()
    {
        var doings = Read(BaseCamp(), water: 0, bars: 2).Doings;

        Assert.Equal([TentAct.Drink, TentAct.Eat, TentAct.Pack, TentAct.Devices, TentAct.Leave], doings.Select(doing => doing.Act));
        Assert.Equal(["drop", "food", "pack", "devices", "door"], doings.Select(doing => doing.Glyph));
        Assert.False(doings[0].Able);
        Assert.True(doings[1].Able);
        Assert.Equal("×2", doings[1].Count);
        Assert.Equal("Leave the tent", doings[4].Name);
    }

    [Fact]
    public void TheDevicesSquareIsFaintWithNoDevicesToTakeOut()
    {
        Assert.True(Read(BaseCamp()).Doings[3].Able);
        Assert.False(Read(BaseCamp(), devices: false).Doings[3].Able);
    }

    [Fact]
    public void TheyFeelAsTheSelfCheckSaysTheColdsInjuriesInRed()
    {
        var thirsty = Read(BaseCamp(), body: new BodyView(Tiredness.Fresh, [Symptom.Thirsty, Symptom.Frostnip], 88, Gait.Steady)).Feel;
        Assert.Equal([new TentMark("drop", "Thirsty"), new TentMark("hand", "Frostnip", Danger: true)], thirsty);

        var tired = Read(BaseCamp(), body: new BodyView(Tiredness.ProfoundlyTired, [], 88, Gait.Steady)).Feel;
        Assert.Equal([new TentMark("energy", "Very tired")], tired);
    }

    [Fact]
    public void TheSleepSleptIsSaidUntilTheNextChore()
    {
        var slept = new SleepTime(0, 7 * 3600 + 20 * 60);

        Assert.Equal(new TentNote("nap", "Slept 7 h 20 min", false), Read(BaseCamp(slept: slept)).Slept);
        Assert.Null(Read(BaseCamp(chore: Chore.Melt, slept: slept)).Slept);
    }

    [Fact]
    public void ItSpeaksRussian()
    {
        var panel = Read(Tent("camp-1", gas: 300, meals: 2), language: Language.Russian, water: 0.5);

        Assert.Equal("Лагерь 1", panel.Where);
        Assert.Equal("0,5/2 л", panel.Stores[0].Amount);
        Assert.Equal("Натопить снега", panel.Chores[0].Name);
        Assert.Equal("Выйти из палатки", panel.Doings[4].Name);
    }

    [Fact]
    public void TheTentsWordsAreInBothLanguages()
    {
        Assert.Equal(Words.In(Language.English).Names.Order(), Words.In(Language.Russian).Names.Order());
    }

    private static TentPanel Read(
        TentView tent,
        Language? language = null,
        double water = 1.5,
        double bottles = 2,
        double bars = 3,
        double oxygen = 1,
        BodyView? body = null,
        bool devices = true)
    {
        var spoken = language ?? Language.English;
        var camps = Camps.In(spoken);
        var readout = new TentReadout(Words.In(spoken), Facts.Numbers, Facts.Canister, camp => camps.Say($"camp.{camp}"));
        return readout.Of(new TentState(tent, body ?? new BodyView(Tiredness.Tired, [], 90, Gait.Steady), water, bottles, bars, oxygen, devices));
    }

    private static TentView BaseCamp(Chore? chore = null, double progress = 0, SleepTime? slept = null) =>
        Tent("base-camp", null, null, chore, progress, slept: slept, guitar: true);

    private static TentView Tent(string camp, double? gas, double? meals, Chore? chore = null, double progress = 0, Dictionary<Chore, Lack?>? lacks = null, SleepTime? slept = null, bool guitar = false) =>
        new(camp, 0, chore, progress, 0, gas, meals, guitar, lacks ?? Able, slept);
}

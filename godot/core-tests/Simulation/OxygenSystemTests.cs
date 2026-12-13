using System.Text.Json;
using Xunit;

namespace Everest.Simulation.Tests;

/// <summary>Bottled oxygen, as <c>oxygen.test.ts</c> says.</summary>
public class OxygenSystemTests
{
    private static readonly OxygenNumbers Numbers = new(BottleLitres: 120, BottlePressure: 300, Bottles: 2, MaximumFlow: 8);

    private static readonly GameAction FlowUp = new Oxygen("anna", FlowChange.Up);

    private static (Expedition Expedition, OxygenSystem Oxygen) Climb()
    {
        var clock = new MountainClock(60);
        var oxygen = new OxygenSystem(Numbers, clock);
        var scenario = new Scenario(1, ["anna"], new Dictionary<string, JsonElement>
        {
            [MountainClock.RuleName] = MountainClock.StartState(new ClockStart("2026-05-20", "00:00")),
            [OxygenSystem.RuleName] = OxygenSystem.StartState(["anna"], Numbers.Bottles),
        });
        return (Expedition.Start(scenario, [clock, oxygen]), oxygen);
    }

    [Fact]
    public void RaisesAndLowersTheRegulatorInOneLitreSteps()
    {
        var (expedition, oxygen) = Climb();

        expedition.Advance([FlowUp, FlowUp]);
        var view = oxygen.Climber("anna");
        Assert.Equal((2.0, 300.0, 2.0), (view.Flow, view.Pressure, view.Bottles));
        expedition.Advance([new Oxygen("anna", FlowChange.Down)]);
        Assert.Equal(1, oxygen.Climber("anna").Flow);
    }

    [Fact]
    public void EmptiesABottleAtItsChosenFlowAndSwapsToTheNextOne()
    {
        var (expedition, oxygen) = Climb();

        for (var step = 0; step < 1800; step += 1)
        {
            expedition.Advance([FlowUp, FlowUp, FlowUp, FlowUp]);
        }

        Assert.Equal(new OxygenView(Bottles: 0, Flow: 0, Pressure: 0), oxygen.Climber("anna"));
    }

    [Fact]
    public void KeepsBottleStateWhenAnExpeditionIsSavedAndResumed()
    {
        var first = Climb();
        first.Expedition.Advance([FlowUp, FlowUp]);
        var save = first.Expedition.Save();
        var restored = Expedition.Resume(save, [new MountainClock(60), new OxygenSystem(Numbers, new MountainClock(60))]);

        Expect.SameJson(save, restored.Save());
    }

    [Fact]
    public void StartsEachClimberWithTheFirstBottleFullOnTheRegulatorAsTodaysGameWritesIt()
    {
        var start = OxygenSystem.StartState(["anna", "boris", "vera"], id => id == "anna" ? 3 : id == "boris" ? 1 : 0);

        Assert.Equal(
            """{"seen":0,"climbers":[{"id":"anna","bottles":2,"remaining":null,"flow":0},{"id":"boris","bottles":0,"remaining":null,"flow":0},{"id":"vera","bottles":0,"remaining":0,"flow":0}]}""",
            start.GetRawText());
        Expect.Throws<ArgumentException>(() => OxygenSystem.StartState(["anna"], -1), "anna can't carry -1 bottles of oxygen");
    }

    [Fact]
    public void StocksTheBottlesAPackCarriesTheOneOnTheRegulatorAsFullAsItIs()
    {
        var (expedition, oxygen) = Climb();
        IBottles bottles = oxygen;
        expedition.Advance([FlowUp, FlowUp]);
        Played(expedition, 600);
        var pressure = oxygen.Climber("anna").Pressure;

        bottles.Stock("anna", 4);
        Assert.Equal(new OxygenView(Bottles: 4, Flow: 2, Pressure: pressure), oxygen.Climber("anna"));
        Assert.Equal(new BottlesClimber(4), bottles.Climber("anna"));
        bottles.Stock("anna", 0);
        Assert.Equal(new OxygenView(Bottles: 0, Flow: 0, Pressure: 0), oxygen.Climber("anna"));
        bottles.Stock("anna", 1);
        Assert.Equal(new OxygenView(Bottles: 1, Flow: 0, Pressure: 300), oxygen.Climber("anna"));
        Expect.Throws<ArgumentException>(() => bottles.Stock("anna", -1), "anna can't carry -1 bottles of oxygen");
        Expect.Throws<ArgumentException>(() => oxygen.Flow("boris"), "boris has no oxygen on this expedition");
    }

    [Fact]
    public void HandsTheBodyTheFlowItBreathes()
    {
        var (expedition, oxygen) = Climb();
        IBreathing breathing = oxygen;

        expedition.Advance([FlowUp, FlowUp, FlowUp]);

        Assert.Equal(3, breathing.Flow("anna"));
    }

    private static void Played(Expedition expedition, int steps)
    {
        for (var step = 0; step < steps; step += 1)
        {
            expedition.Advance();
        }
    }
}

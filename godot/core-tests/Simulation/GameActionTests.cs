using System.Text.Json;
using Everest.Simulation;
using Xunit;

namespace Everest.Simulation.Tests;

public class GameActionTests
{
    /// <summary>One of each, in the JSON today's game writes: the spec's controls table (Gameplay)
    /// is the list, and a new action needs its line here.</summary>
    public static readonly TheoryData<string, GameAction> EveryAction = new()
    {
        { """{"kind":"walk","climber":"anna","direction":"up"}""", new Walk("anna", Direction.Up) },
        { """{"kind":"across","climber":"anna","share":-0.5,"to":-12.25}""", new Across("anna", -0.5, -12.25) },
        { """{"kind":"pace","climber":"anna","pace":"rest-step"}""", new Pace("anna", Gait.RestStep) },
        { """{"kind":"clip","climber":"anna","cowstail":"first"}""", new Clip("anna", Cowstail.First) },
        { """{"kind":"unclip","climber":"anna","cowstail":"second"}""", new Unclip("anna", Cowstail.Second) },
        { """{"kind":"turn","climber":"anna","toward":"viewer"}""", new Turn("anna", Toward.Viewer) },
        { """{"kind":"jumar","climber":"anna","held":true}""", new Jumar("anna", true) },
        { """{"kind":"haul","climber":"anna","held":true}""", new Haul("anna", true) },
        { """{"kind":"tool","climber":"anna","tool":"ice-axe","x":12.5,"y":3}""", new Tool("anna", ToolKind.IceAxe, 12.5, 3) },
        { """{"kind":"pack","climber":"anna","item":"ice-tool","change":"take"}""", new PackChange("anna", PackItem.IceTool, PackMove.Take) },
        { """{"kind":"use","climber":"anna","item":"water"}""", new UseItem("anna", Provision.Water) },
        { """{"kind":"oxygen","climber":"anna","change":"up"}""", new Oxygen("anna", FlowChange.Up) },
        { """{"kind":"check-self","climber":"anna"}""", new CheckSelf("anna") },
        { """{"kind":"radio","climber":"anna","channel":"base-camp","phrase":"at-camp"}""", new Radio("anna", RadioChannel.BaseCamp, "at-camp") },
        { """{"kind":"tracker","climber":"anna","do":"check-in"}""", new Tracker("anna", TrackerCommand.CheckIn) },
        { """{"kind":"device","climber":"anna","device":"radio"}""", new DeviceInHand("anna", HandDevice.Radio) },
        { """{"kind":"tent","climber":"anna","go":"in"}""", new TentDoorway("anna", Going.In) },
        { """{"kind":"chore","climber":"anna","chore":"melt"}""", new TentChore("anna", Chore.Melt) },
    };

    [Theory]
    [MemberData(nameof(EveryAction))]
    public void IsPlainDataThatJsonKeepsWholeAsTodaysGameWritesIt(string json, GameAction action)
    {
        Assert.Equal(json, JsonState.Text(action));
        Assert.Equal(action, JsonSerializer.Deserialize<GameAction>(json, JsonState.Options));
    }

    [Fact]
    public void ReadsAnActionWhoseKindComesLast()
    {
        var action = JsonSerializer.Deserialize<GameAction>("""{"climber":"anna","direction":"down","kind":"walk"}""", JsonState.Options);

        Assert.Equal(new Walk("anna", Direction.Down), action);
    }

    [Fact]
    public void WalksInEightDirectionsOrStops()
    {
        GameAction walk = new Walk("anna", Direction.UpRight);

        Assert.Equal("""{"kind":"walk","climber":"anna","direction":"up-right"}""", JsonState.Text(walk));
        Assert.Equal(walk, JsonSerializer.Deserialize<GameAction>(JsonState.Text(walk), JsonState.Options));
    }

    [Fact]
    public void ATechnicalToolSwungWithAHandSaysWhichHand()
    {
        GameAction swing = new Tool("anna", ToolKind.Crampons, 1, 2, Hand.Left);

        Assert.Equal("""{"kind":"tool","climber":"anna","tool":"crampons","x":1,"y":2,"hand":"left"}""", JsonState.Text(swing));
    }
}

public class LetGoTests
{
    [Fact]
    public void LeavesAClimberHoldingNothingStoppedAtASteadyPaceTheJumarAndTheHaulLetGo()
    {
        Assert.Equal(
            [
                new Walk("anna", Direction.Stop),
                new Across("anna", 0, 0),
                new Pace("anna", Gait.Steady),
                new Jumar("anna", false),
                new Haul("anna", false),
            ],
            new LetGo("anna").Actions());
    }
}

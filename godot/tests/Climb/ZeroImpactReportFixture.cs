using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Everest.Content;
using Everest.Core.Climb;
using Everest.Physics;
using Everest.Saves;
using Xunit;

namespace Everest.Tests.Climb;

public sealed class ZeroImpactReportFixture
{
    [Fact]
    public void WritesAValidatedDisposableTerminalSave()
    {
        if (Environment.GetEnvironmentVariable("EVEREST_ZERO_IMPACT_FIXTURE") is not { Length: > 0 } directory)
        {
            return;
        }

        Assert.True(Path.IsPathFullyQualified(directory));
        Assert.False(Directory.Exists(directory));
        var icefall = new TestIcefall(seed: 1, alone: true);
        var player = Section.Player;
        var slope = JsonNode.Parse(icefall.Physics.Save().GetRawText())!.AsObject();
        var climber = Assert.Single(slope["climbers"]!.AsArray(), entry => entry!["id"]!.GetValue<string>() == player)!;
        // Seed the terminal input, then let the production physics reader, logbook and solo store
        // write it. This fixture represents missing cause evidence, not a replay of a death.
        climber["dead"] = true;
        climber["falls"] = JsonSerializer.SerializeToNode(new[] { new Fall(0, 12, 0, Impact: 0, Held: false) }, Everest.Simulation.JsonState.Options);
        icefall.Physics.Load(JsonSerializer.SerializeToElement(slope));
        icefall.Rules.Logbook.Advance();

        var files = new FileStore(directory);
        new SoloClimb(icefall.Expedition, new ActionQueue(), files, player).Save();

        var restored = icefall.Mountain.Rules();
        Assert.NotNull(SoloClimb.Resume(files.Load(), restored.All));
        Assert.True(restored.Physics.Climber(player).Dead);
        Assert.False(restored.Physics.Climber(player).Falling);
        Assert.NotNull(restored.Logbook.Page(player).Died);
        Assert.Null(restored.Logbook.Page(player).Evacuated);
        Assert.DoesNotContain(restored.Hazards.Strikes, strike => strike.Killed.Contains(player));
        Assert.False(restored.Body.Chilled(player)?.Froze == true);
        var fall = Assert.Single(restored.Physics.DebriefFalls(player));
        Assert.Equal<double?>(0, fall.Impact);
        Assert.Equal<bool?>(false, fall.Held);
        Console.WriteLine("TERMINAL FIXTURE seed=1 fall=12 impact=0 held=false producer=solo-store");
    }
}

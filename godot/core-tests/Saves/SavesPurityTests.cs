using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Saves.Tests;

/// <summary>The saves keep the core's state as the core saves it, and need nothing above it.</summary>
public class SavesPurityTests
{
    [Fact]
    public void UseTheSimulationCoreAloneNotThePhysicsTheAgentsNorTheContent()
    {
        Assert.Empty(new ModuleCode("Saves").Reaching("Everest.Physics", "Everest.Agents", "Everest.Content"));
    }
}

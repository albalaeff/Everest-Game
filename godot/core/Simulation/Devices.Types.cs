namespace Everest.Simulation;

// The devices' types that other parts of the game meet them by, ported ahead of the rule (#399):
// the ground they're carried on. The piece that ports `devices.ts` adds the rest here (their
// numbers, calls and views), and the rule in Devices.cs.

/// <summary>A climber as the devices need to know them: dead, hanging on their rope in a crevasse
/// or under a lip, and how high they are, in metres.</summary>
public sealed record DeviceGroundClimber(bool Dead, bool Hanging, double Altitude);

/// <summary>Where the devices are: a climber who hangs on their rope in a crevasse or under a lip
/// has ice between their radio and Base Camp, and no sky over their tracker. The slope
/// physics.</summary>
public interface IDeviceGround
{
    DeviceGroundClimber Climber(string id);
}

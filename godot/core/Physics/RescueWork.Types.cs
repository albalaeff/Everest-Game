namespace Everest.Physics;

// The rescue's types: the settings the slope's settings hold, ported ahead of the rescue work itself
// (#408), and its tasks, with the work in RescueWork.cs (#414).

/// <summary>
/// A rescue's numbers (#241), handed to the physics with its others: how near a casualty a
/// rescuer kneels to treat or lift them, in metres; the seconds of play, at a whole stride, the
/// anchor of a rescue line takes to build, and each piece of first aid; how fast a whole stride
/// hauls a casualty up a rescue line on its pulleys, in m/s; the seconds a casualty takes to get
/// onto a rescuer's back, or off it; and the share of their stride a rescuer keeps with a casualty
/// on their back.
/// </summary>
public sealed record RescueSettings(double Reach, double Anchor, AidSeconds Aid, double Haul, double Lift, double Carry);

/// <summary>What a rescuer does for a casualty in a step, the haul held (#241): first aid; lifting
/// them onto their back, or setting them down off it; building the anchor of a rescue
/// <paramref name="Line"/> over them; or hauling them up one. The anchor's and the haul's have
/// their line; the others have none.</summary>
public sealed record RescueTask(RescueKind Kind, Climber Casualty, RescueLine? Line = null);

/// <summary>Who works for a casualty this step, and at what.</summary>
public interface IRescueTasks
{
    RescueTask? Of(Climber climber);
}

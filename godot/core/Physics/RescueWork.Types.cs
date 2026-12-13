namespace Everest.Physics;

// The rescue's types that the slope's settings hold, ported ahead of the rescue work itself (#408):
// the piece that ports `rescue-work.ts` (#414) adds the rest here (its tasks), and the work in
// RescueWork.cs.

/// <summary>
/// A rescue's numbers (#241), handed to the physics with its others: how near a casualty a
/// rescuer kneels to treat or lift them, in metres; the seconds of play, at a whole stride, the
/// anchor of a rescue line takes to build, and each piece of first aid; how fast a whole stride
/// hauls a casualty up a rescue line on its pulleys, in m/s; the seconds a casualty takes to get
/// onto a rescuer's back, or off it; and the share of their stride a rescuer keeps with a casualty
/// on their back.
/// </summary>
public sealed record RescueSettings(double Reach, double Anchor, AidSeconds Aid, double Haul, double Lift, double Carry);

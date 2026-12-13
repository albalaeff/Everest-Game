using System;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>What a tent does to the player's eyes (#454), as the camps have it: how far they've opened
/// to its dim light, a multiplier of the exposure, 1 outside; and how far the lids are shut while they
/// nap or sleep, 0 open to 1.</summary>
public interface ITentEyes
{
    double Adaptation { get; }

    double Shut { get; }
}

/// <summary>
/// The climb's side of the way into a tent and out of it (#454, agreed with #451): each frame the
/// climb tells the camps whether the core has the player sheltered, the tent it has them in, where
/// they stand on the trail, the way their body faces and where they look, and takes back the way the
/// door carries them. While that way leads the head, the look is turned where it goes; the body's
/// place and pose are the climbers' to draw from <see cref="Passing"/>.
/// </summary>
public sealed class ClimbTent
{
    /// <summary>The camps' answer this frame: none outside with nothing under way, or with no camps.</summary>
    public Passing? Passing { get; private set; }

    /// <summary>A frame <paramref name="seconds"/> after the last: the player, as the core has them
    /// (<paramref name="sheltered"/> or not, in <paramref name="tent"/>), handed to
    /// <paramref name="camps"/> as <paramref name="standing"/>, and <paramref name="look"/> turned where
    /// the way leads it.</summary>
    public Passing? Frame(ITentPassage? camps, double seconds, bool sheltered, TentView? tent, Standing standing, FirstPersonLook look)
    {
        Passing = camps?.Pass(seconds, sheltered, Of(tent), standing);
        if (Passing?.Look is { } led)
        {
            look.Face(led.Yaw, led.Pitch);
        }
        return Passing;
    }

    /// <summary>How much of the light the player's eyes let in through <paramref name="eyes"/>, as
    /// today's scene light has it: the adaptation, darkened as the lids shut; 1 with no camps.</summary>
    public static double Exposure(ITentEyes? eyes) =>
        eyes is null ? 1 : eyes.Adaptation * (1 - Math.Clamp(eyes.Shut, 0, 1));

    /// <summary>The core's tent of a climber in one, as the camps read it: its camp, which of its
    /// tents, the chore in hand by its name in today's game ("melt", "cook", "nap", "sleep",
    /// "guitar"), the camp's gas and its whole meals, and how far through the chore they are; none
    /// for one outside.</summary>
    public static InTent? Of(TentView? tent) => tent is null
        ? null
        : new InTent(
            tent.Camp,
            tent.Tent,
            tent.Chore?.ToString().ToLowerInvariant(),
            tent.Gas,
            tent.Meals is { } meals ? (int)Math.Floor(meals) : null,
            tent.Progress);

    /// <summary>Where the player stands on the <paramref name="trail"/>, at <paramref name="x"/> and
    /// <paramref name="y"/> on the physics' plane, <paramref name="side"/> metres to the right of its
    /// middle, their body facing <paramref name="heading"/> and the head turned as <paramref name="look"/>.</summary>
    public static Standing Stood(Trail trail, double x, double y, double side, double heading, FirstPersonLook look)
    {
        var at = trail.Place(new Point(x, y), side);
        return new Standing(new V3(at.X, at.Y, at.Z), heading, look.Yaw, look.Pitch);
    }
}

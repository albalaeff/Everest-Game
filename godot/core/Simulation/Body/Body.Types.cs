namespace Everest.Simulation;

// The body's types that other parts of the game meet it by (#399): where a climber is, the legs
// that move them and the weather outdoors, ported ahead of the rule; and the cold it feels, the
// oxygen it breathes and the debrief's view of its cold, ported with it (#410). The rule is in
// Body/Body.cs. The body's own classes are in Everest.Simulation too, as the README says.

/// <summary>Where a climber is, as the body needs to know it.</summary>
/// <param name="Altitude">Metres above sea level.</param>
/// <param name="Moving">Whether they took a step in the last step, on their feet: not stopped, held
/// back or falling.</param>
/// <param name="Exertion">The share of their stride's power that step took: all of it where the
/// power holds them back, as up a slope, less where their footing does, and nought still.</param>
/// <param name="Sheltered">Whether they're in a tent, out of the wind (#258): the slope physics
/// says; a stand-in may not.</param>
/// <param name="Hanging">Whether they're hanging on their rope in a crevasse or under a lip, out of
/// the wind too (#272).</param>
/// <param name="Dead">Whether they're dead (#272).</param>
public sealed record Whereabouts(
    double Altitude,
    bool Moving,
    double Exertion,
    bool Sheltered = false,
    bool Hanging = false,
    bool Dead = false);

/// <summary>What moves the climbers, as the body sees it: the slope physics, which sits above the
/// core.</summary>
public interface ILegs
{
    Whereabouts Climber(string id);

    /// <summary>Sets how far their strides go from now on, as a share of a fresh climber's at sea
    /// level with nothing to carry: 0 stops them.</summary>
    void Stride(string id, double share);

    /// <summary>Sets how sure-footed they are from now on, as a share of a fresh climber's at a
    /// steady pace (#190).</summary>
    void Sureness(string id, double share);

    /// <summary>The cold has killed them on this step (#272): they fall where they are, and never
    /// get up. A stand-in with no ground to fall on may leave it as it is, doing nothing.</summary>
    void Perish(string id, int step)
    {
    }
}

/// <summary>The weather outdoors, as the body feels it (#272): the air, in °C,
/// <paramref name="altitude"/> metres up now, and the steady wind, in km/h, in the open. The
/// weather is it in the game.</summary>
public interface IOutdoors
{
    double AirNow(double altitude);

    double WindNow();
}

/// <summary>What the body feels the cold by (#272): the cold's numbers, the wind chill and the
/// weather.</summary>
public sealed record ColdSense(ColdNumbers Numbers, WindChill Chill, IOutdoors Outdoors);

/// <summary>A climber's cold as the debrief reads it (#272): their core, in °C, the parts
/// frostbitten, and whether the cold killed them.</summary>
public sealed record ColdView(double Core, IReadOnlyList<FrostPart> Frostbitten, bool Froze);

/// <summary>The supplemental oxygen the climbers breathe: the oxygen system's (#23).</summary>
public interface IBreathing
{
    /// <summary>In L/min: nought on the air alone.</summary>
    double Flow(string id);
}

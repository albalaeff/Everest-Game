using System;
using Everest.Core.Climbers;

namespace Everest.Core.Hazards;

/// <summary>
/// A puff of what a hazard raises (#315): ice dust off a serac's fall, snow sloughing off its top, an
/// avalanche's powder, a snow bridge's snow going down. Born at a moment, from a place, it bursts out
/// at a speed the air takes off it, rises or sinks, grows from one size to another, and shows then
/// fades. Seconds are the hazard's own, from its start; the wind's drift is the picture's to add.
/// </summary>
/// <param name="Born">When it's born, in seconds.</param>
/// <param name="From">Where, in the world.</param>
/// <param name="Out">How fast it bursts out as it's born, metres a second.</param>
/// <param name="Drag">How soon the air stops it: the share of its speed it loses each second, as a rate.</param>
/// <param name="Rise">How fast it rises, metres a second; down if less than nought.</param>
/// <param name="Radius">How big it is born, how big it grows to, and over how many seconds it grows.</param>
/// <param name="Shows">How much of it shows at most, 0 to 1.</param>
/// <param name="Fades">Over how many seconds it fades, once shown.</param>
/// <param name="Snow">How white it is, 0 for the blue-grey of ice dust, 1 for snow.</param>
public readonly record struct Puff(
    double Born,
    V3 From,
    V3 Out,
    double Drag,
    double Rise,
    (double From, double To, double Grows) Radius,
    double Shows,
    double Fades,
    double Snow = 1)
{
    /// <summary>How long after it's born it shows as anything, in seconds.</summary>
    public double Lasts => 3 * Fades + 0.3;

    /// <summary>When it's gone.</summary>
    public double Gone => Born + Lasts;

    /// <summary>Where it is, how big and how much of it shows at <paramref name="seconds"/>: nothing
    /// before it's born or once it's gone. The wind isn't in it.</summary>
    public (V3 At, double Radius, double Shows)? At(double seconds)
    {
        var age = seconds - Born;
        if (age < 0 || age > Lasts)
        {
            return null;
        }
        var carried = Drag > 1e-6 ? (1 - Math.Exp(-Drag * age)) / Drag : age;
        var at = From + Out * carried + new V3(0, Rise * age, 0);
        var radius = Radius.From + (Radius.To - Radius.From) * (1 - Math.Exp(-age / Math.Max(Radius.Grows, 1e-3)));
        // It comes up over a fifth of a second, and fades away, gone by the end.
        var shows = Shows * Math.Min(age / 0.2, 1) * Math.Exp(-age / Fades) * Math.Clamp((Lasts - age) / 0.3, 0, 1);
        return (at, radius, shows);
    }
}

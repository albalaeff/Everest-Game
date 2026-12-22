using System;
using System.Collections.Generic;
using Everest.Simulation;

namespace Everest.Core.Sound;

/// <summary>The live climber's exertion and oxygen regulator, read by the audio system.</summary>
public readonly record struct BreathState(double Altitude, Tiredness Tiredness, bool Moving, bool Masked, bool Dead);

/// <summary>
/// The player's breath as it's heard (#371, #404), as today's game paces it
/// (`src/rendering/breathing.ts` and `SceneEars.breathe`): a breath every few seconds at rest at the
/// mountain's foot, faster on the move, faster the higher and the more tired, and never faster than
/// a gasp. Each breath out is told at the middle of a breath and each breath in at its end, with how
/// hard it is, from 0 at rest at the foot to 1 gasping. It keeps only where in the breath it is.
/// </summary>
public sealed class Breathing
{
    /// <summary>Seconds a breath takes at rest at the base, and at the fastest, a gasp.</summary>
    public const double RestSeconds = 4;
    public const double FastestSeconds = 1.2;
    public const double BaseAltitude = 5000;
    /// <summary>How much shorter a breath gets for each 1000 m above the base.</summary>
    private const double AltitudeShare = 0.12;
    /// <summary>How much of a breath at rest one on the move takes.</summary>
    private const double MovingShare = 0.6;
    /// <summary>Where in a breath the breath out starts.</summary>
    private const double ExhaleFrom = 0.5;

    private double _phase;

    /// <summary>Where in the breath it is, 0 at its start to 1 at its end.</summary>
    public double Where => _phase;

    /// <summary>How many seconds a breath takes at <paramref name="altitude"/> metres, as tired as
    /// that, on the move or at rest.</summary>
    public static double Period(double altitude, Tiredness tiredness, bool moving)
    {
        var above = Math.Max(0, altitude - BaseAltitude) / 1000;
        var slower = Math.Max(0, 1 - AltitudeShare * above) * Tired(tiredness);
        var seconds = RestSeconds * slower * (moving ? MovingShare : 1);
        return Math.Max(FastestSeconds, seconds);
    }

    /// <summary>The breaths heard in the next <paramref name="seconds"/>: the breath out at the
    /// middle of a breath, then the next breath in at its end.</summary>
    public IReadOnlyList<BreathHeard> Breathe(double seconds, double altitude, Tiredness tiredness, bool moving, bool masked)
    {
        var period = Period(altitude, tiredness, moving);
        var before = _phase;
        var phase = _phase + Math.Max(seconds, 0) / Math.Max(period, 1e-6);
        _phase = phase - Math.Floor(phase);
        var after = _phase;
        var hard = Math.Clamp((RestSeconds - period) / (RestSeconds - FastestSeconds), 0, 1);
        var breaths = new List<BreathHeard>(2);
        if (before < ExhaleFrom && (after >= ExhaleFrom || after < before))
        {
            breaths.Add(new BreathHeard(true, hard, masked));
        }
        if (after < before)
        {
            breaths.Add(new BreathHeard(false, hard, masked));
        }
        return breaths;
    }

    private static double Tired(Tiredness tiredness) => tiredness switch
    {
        Tiredness.Tired => 0.85,
        Tiredness.ProfoundlyTired => 0.7,
        Tiredness.Exhausted => 0.55,
        _ => 1,
    };
}

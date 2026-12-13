using System;

namespace Everest.Core.Sound;

/// <summary>
/// The player's own breath (#371), from real recordings: in the thin air of the Icefall it's heard,
/// quiet standing, and harder, louder, the faster the body breathes, on the move, high, tired;
/// through an oxygen mask, muffled in its rubber. The breath out a little louder than the breath in.
/// A take at random each time, a little louder or quieter, so no two sound alike.
/// </summary>
public sealed class BreathSound(IPlayer player, SeededRandom random)
{
    /// <summary>How loud a breath is at rest and gasping, in and out.</summary>
    private static readonly (double Still, double Gasping) In = (0.05, 0.38);
    private static readonly (double Still, double Gasping) Out = (0.07, 0.5);
    /// <summary>How bright a breath is, in Hz, in the open air and through the mask.</summary>
    private const double Open = 9000;
    private const double Masked = 1500;
    /// <summary>How much louder a breath through the mask is, for the hiss of it in the rubber.</summary>
    private const double Mask = 1.2;

    /// <summary>Plays a breath: true when it sounded.</summary>
    public bool Breathe(BreathHeard breath)
    {
        var (rest, gasp) = breath.Out ? Out : In;
        var share = Math.Min(Math.Max(breath.Hard, 0), 1);
        var gain = (rest + (gasp - rest) * share) * (breath.Masked ? Mask : 1) * (0.85 + 0.3 * random.Fraction());
        var rate = 0.96 + 0.08 * random.Fraction();
        return player.Play(
            breath.Out ? TakeKind.BreathOut : TakeKind.BreathIn,
            new Mix(gain, 0, breath.Masked ? Masked : Open, rate, 0));
    }
}

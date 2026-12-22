using System;

namespace Everest.Core.Kathmandu;

/// <summary>Crossfade adjacent recordings at equal power. Both microphones
/// follow the same four firing rates, measured at 28, 49, 67 and 85 Hz.</summary>
internal static class EngineBands
{
    private static readonly float[] Centres = [840, 1470, 2010, 2550];
    internal static int Count => Centres.Length;

    internal static (float Pitch, float Gain) At(int band, float rpm)
    {
        // Ease the last octave to keep the highest sample under double speed.
        float speed = Math.Clamp(rpm, 820, 5500);
        if (speed > 3000) speed = 3000 + .77f * (speed - 3000);
        float centre = Centres[band];
        int next = speed > centre ? band + 1 : band - 1;
        float share = next < 0 || next >= Count ? 0 : (speed - centre) / (Centres[next] - centre);
        float gain = share >= 1 ? 0 : MathF.Cos(share * MathF.PI * .5f);
        return (Math.Clamp(speed / centre, .57f, 1.94f), gain);
    }
}

using System;
using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>
/// The steam off a pot on the stove (#454, today's <c>Steam</c>, #314): soft puffs that rise from
/// its rim, spread and thin out as they go, drifting on the tent's air. Each puff runs its own way
/// up again and again, out of step with the others (its <see cref="Seeds"/>), so the steam never
/// stops rising while the pot is hot. Here are the puffs' starts on the rim; a shader moves them.
/// </summary>
public sealed class Steam
{
    /// <summary>How many puffs, how high one rises in its life in metres, how long its life is in
    /// seconds, and how wide it is at its start and at its end.</summary>
    public const int Puffs = 14;
    public const double Rise = 0.42;
    public const double Life = 2.6;
    public static readonly (double From, double To) Size = (0.05, 0.16);

    /// <summary>Steam off a pot whose rim's middle is at (<paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/>) of the tent's frame, as wide as <paramref name="radius"/>.</summary>
    public Steam(double x, double y, double z, double radius)
    {
        Starts = new V3[Puffs];
        Seeds = new float[Puffs];
        for (var puff = 0; puff < Puffs; puff++)
        {
            var turn = puff * 2.399963;
            var out_ = radius * 0.6 * Math.Sqrt((puff + 0.5) / Puffs);
            Starts[puff] = new V3((float)(x + Math.Cos(turn) * out_), (float)y, (float)(z + Math.Sin(turn) * out_));
            Seeds[puff] = (float)(puff * 0.6180339887 % 1);
        }
    }

    /// <summary>Where each puff starts, on the rim.</summary>
    public V3[] Starts { get; }

    /// <summary>How far through its life each puff is at the picture's start, 0 to 1.</summary>
    public float[] Seeds { get; }
}

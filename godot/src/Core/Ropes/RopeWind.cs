using System;

namespace Everest.Core.Ropes;

/// <summary>
/// How hard the wind blows on a fixed line (#453), as the ropes' world takes it: a strength, 0 to 1,
/// whose square times a quarter of a newton is the push on a metre of 9 mm rope (<see
/// cref="RopeWorld.Step"/>). Today's game swung it round a strength each weather set; here it's the
/// wind the weather has at the moment (<c>IcefallWind.At</c>), turned into the drag on the rope: half
/// the air's density times the drag of a cylinder across the flow times the rope's width times the
/// speed squared. At the Icefall's 5,500 m the air is 0.7 kg/m³; a rope's drag coefficient across
/// the wind is about 1.2. A quarter of a newton is reached at about 30 km/h, a strong breeze; a
/// stronger wind is held to that, which already lifts a slack line off the snow.
/// </summary>
public static class RopeWind
{
    private const double Density = 0.7;
    private const double Drag = 1.2;
    private const double Width = 0.009;
    private const double Full = 0.25;

    /// <summary>The strength of a wind of <paramref name="kmh"/> km/h on a fixed line, 0 to 1.</summary>
    public static double Strength(double kmh)
    {
        var speed = Math.Max(kmh, 0) / 3.6;
        var push = 0.5 * Density * Drag * Width * speed * speed;
        return Math.Min(Math.Sqrt(push / Full), 1);
    }
}

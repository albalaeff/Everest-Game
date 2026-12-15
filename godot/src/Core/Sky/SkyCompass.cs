using System;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>
/// Which way the game's world faces (#525): the real peaks are laid round its glacier turned
/// so the real Icefall runs up its valley (<see cref="Peaks.PeakFit"/>), and the world's −z, up the
/// valley, points east-south-east, toward Lhotse, as the real Western Cwm does. The sky is turned the
/// same way, so the Pole Star stands over the real north and the Sun rises where it does there.
/// </summary>
public static class SkyCompass
{
    /// <summary>The bearing of the world's −z, in degrees from north through east, as the peaks'
    /// fit turns the real map (checked against it).</summary>
    public const double UpValley = 123.23;

    private const double Degree = Math.PI / 180;

    /// <summary>The level way in the world toward <paramref name="bearing"/> degrees from north
    /// through east (a camera's yaw grows the other way, to the left).</summary>
    public static V3 Toward(double bearing)
    {
        var (sin, cos) = Math.SinCos((bearing - UpValley) * Degree);
        return new V3(sin, 0, -cos);
    }

    public static V3 North => Toward(0);

    public static V3 East => Toward(90);

    /// <summary>The turn from the world's axes to east, north and up.</summary>
    public static Turn Frame => new(East, North, V3.Up);

    /// <summary>The bearing of a way in the world, degrees from north through east, 0 to 360.</summary>
    public static double Bearing(V3 way)
    {
        var degrees = Math.Atan2(way.Dot(East), way.Dot(North)) / Degree;
        return (degrees + 360) % 360;
    }

    /// <summary>How high a way in the world points, degrees over the horizon.</summary>
    public static double Height(V3 way) => Math.Asin(Math.Clamp(way.Normalized().Y, -1, 1)) / Degree;
}

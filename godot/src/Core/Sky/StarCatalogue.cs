using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Everest.Core.Climbers;

namespace Everest.Core.Sky;

/// <summary>A star: its way in ICRS, its V magnitude and its B−V colour.</summary>
public readonly record struct Star(V3 Way, double Magnitude, double Colour);

/// <summary>
/// The real stars (#525): every star brighter than V 7.5, from the Hipparcos catalogue and the
/// Yale Bright Star Catalogue (godot/sky/stars.bin, made by godot/tools/make_sky.py): about 25,700,
/// brightest first, moved by their own motions to the climb's year.
/// </summary>
public static class StarCatalogue
{
    private const int Record = 5;

    /// <summary>The stars in <paramref name="compressed"/>, stars.bin's bytes.</summary>
    public static IReadOnlyList<Star> Read(byte[] compressed)
    {
        using var input = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        input.CopyTo(bytes);
        var data = bytes.ToArray();
        var floats = new float[data.Length / sizeof(float)];
        Buffer.BlockCopy(data, 0, floats, 0, floats.Length * sizeof(float));
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException("stars.bin is little-endian");
        }
        var stars = new Star[floats.Length / Record];
        for (var i = 0; i < stars.Length; i++)
        {
            var at = i * Record;
            stars[i] = new Star(new V3(floats[at], floats[at + 1], floats[at + 2]).Normalized(), floats[at + 3], floats[at + 4]);
        }
        return stars;
    }
}

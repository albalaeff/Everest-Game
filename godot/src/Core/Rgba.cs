using System;
using System.Globalization;

namespace Everest.Core;

/// <summary>A colour of the screens (#406): red, green and blue from 0 to 255, and how opaque it is,
/// from 0 to 1.</summary>
public readonly record struct Rgba(byte R, byte G, byte B, double A = 1)
{
    /// <summary>A colour written `#rrggbb`, opaque.</summary>
    public static Rgba Hex(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#')
        {
            throw new FormatException($"{hex} is not a colour written #rrggbb");
        }
        return new Rgba(Channel(hex, 1), Channel(hex, 3), Channel(hex, 5));
    }

    /// <summary>The same colour, <paramref name="alpha"/> opaque.</summary>
    public Rgba WithAlpha(double alpha) => this with { A = alpha };

    private static byte Channel(string hex, int at) => byte.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}

using System;

namespace Everest.Core;

/// <summary>A colour of light as the 3D picture adds it up (#450): red, green and blue in linear
/// light, as bright as they are, not kept under 1.</summary>
public readonly record struct Radiance(double R, double G, double B)
{
    public static Radiance Black { get; } = new(0, 0, 0);

    /// <summary>A colour from the light table's `[r, g, b]`.</summary>
    public static Radiance Of(double[] rgb)
    {
        ArgumentNullException.ThrowIfNull(rgb);
        if (rgb.Length != 3)
        {
            throw new ArgumentException("A colour of light has three numbers", nameof(rgb));
        }
        return new Radiance(rgb[0], rgb[1], rgb[2]);
    }

    /// <summary>A grey as bright as <paramref name="value"/>.</summary>
    public static Radiance Grey(double value) => new(value, value, value);

    /// <summary>How bright it looks: its luminance (Rec. 709's weights, which Godot's linear light uses).</summary>
    public double Luminance => 0.2126 * R + 0.7152 * G + 0.0722 * B;

    /// <summary>Its brightest of the three, which Godot calls a light's energy.</summary>
    public double Brightest => Math.Max(R, Math.Max(G, B));

    /// <summary>The same light with <paramref name="share"/> of its colour gone to grey, as bright.</summary>
    public Radiance Greyer(double share)
    {
        var grey = Luminance;
        return new Radiance(R + (grey - R) * share, G + (grey - G) * share, B + (grey - B) * share);
    }

    /// <summary>The way from this to <paramref name="to"/>, <paramref name="share"/> of it.</summary>
    public Radiance Toward(Radiance to, double share) =>
        new(R + (to.R - R) * share, G + (to.G - G) * share, B + (to.B - B) * share);

    public static Radiance operator +(Radiance a, Radiance b) => new(a.R + b.R, a.G + b.G, a.B + b.B);

    public static Radiance operator *(Radiance a, double k) => new(a.R * k, a.G * k, a.B * k);

    public static Radiance operator *(Radiance a, Radiance b) => new(a.R * b.R, a.G * b.G, a.B * b.B);
}

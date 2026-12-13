using System;

namespace Everest.Core;

/// <summary>
/// How big the screens are drawn (#406): as designed for a screen 1,080 pixels high at 1, and in
/// proportion on any other, so the words are as crisp on the laptop's screen as on a 4K one; on a
/// screen narrower than 4:3, in proportion to its width instead, so the words' column still fits.
/// </summary>
public static class InterfaceScale
{
    /// <summary>The screen the screens are designed for: 1,080 pixels high, at least 1,440 wide.</summary>
    public const double Height = 1080;
    public const double Width = 1440;

    /// <summary>How much bigger than designed the screens are drawn on a screen of this size.</summary>
    public static double Of(double width, double height) => Math.Clamp(Math.Min(height / Height, width / Width), 0.25, 4);
}

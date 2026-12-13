using System;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A unit beside its number (#406), "5,412 m", standing on the number's baseline as print sets it,
/// not at the foot of its box, which a big number's deeper descent would leave it under.
/// </summary>
public static class Baseline
{
    /// <summary><paramref name="unit"/> in <paramref name="unitLook"/>, raised to stand on the
    /// baseline of a number in <paramref name="numberLook"/>, by <paramref name="themed"/>'s theme.</summary>
    public static Control Unit(Control themed, string unit, string numberLook, string unitLook)
    {
        var number = themed.GetThemeFont("font", numberLook).GetDescent(themed.GetThemeFontSize("font_size", numberLook));
        var small = themed.GetThemeFont("font", unitLook).GetDescent(themed.GetThemeFontSize("font_size", unitLook));
        var raised = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkEnd };
        raised.AddThemeConstantOverride("margin_bottom", Math.Max(0, (int)Math.Round(number - small)));
        raised.AddChild(new Label { Text = unit, ThemeTypeVariation = unitLook, MouseFilter = Control.MouseFilterEnum.Ignore });
        return raised;
    }
}

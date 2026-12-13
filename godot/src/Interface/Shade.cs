using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The shade behind the screens' words (#406): the night over the mountain where the words stand,
/// gone beside them (`shaders/shade.gdshader`), its reach from the theme, so it fits the column of
/// words on any screen.
/// </summary>
public sealed partial class Shade : ColorRect
{
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://shaders/shade.gdshader") };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Color = Colors.White;
        Material = _material;
        var night = Palette.Night;
        _material.SetShaderParameter("night", new Vector3(night.R / 255f, night.G / 255f, night.B / 255f));
        _material.SetShaderParameter("at_edge", (float)Palette.ShadeAtEdge.A);
        _material.SetShaderParameter("at_words", (float)Palette.ShadeAtWords.A);
        Fit();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized || what == NotificationThemeChanged)
        {
            Fit();
        }
    }

    private void Fit()
    {
        _material.SetShaderParameter("size", Size);
        _material.SetShaderParameter("words_end", (float)GetThemeConstant("shade_words", GameTheme.Screen));
        _material.SetShaderParameter("fade_end", (float)GetThemeConstant("shade_end", GameTheme.Screen));
        _material.SetShaderParameter("bottom", (float)GetThemeConstant("shade_bottom", GameTheme.Screen));
    }
}

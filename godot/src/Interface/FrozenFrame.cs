using Godot;

namespace Everest.Interface;

/// <summary>
/// The climb's last picture, held still behind the pause menu (#406): softened, darkened and cooled
/// over a moment (`shaders/frozen_frame.gdshader`), so the menu stands out and the mountain is still
/// there behind it. While it's up, the mountain needn't be drawn at all, and the laptop rests.
/// </summary>
public sealed partial class FrozenFrame : TextureRect
{
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://shaders/frozen_frame.gdshader") };
    private Tween? _tween;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        TextureFilter = TextureFilterEnum.Linear;
        Material = _material;
        Visible = false;
    }

    /// <summary>Holds <paramref name="picture"/> and softens it over <paramref name="seconds"/>.</summary>
    public void Freeze(Image picture, double seconds)
    {
        Texture = ImageTexture.CreateFromImage(picture);
        // An eighth of the size, halved three times so each halving averages its four pixels.
        var soft = (Image)picture.Duplicate();
        for (var i = 0; i < 3; i++)
        {
            soft.Resize(System.Math.Max(1, soft.GetWidth() / 2), System.Math.Max(1, soft.GetHeight() / 2), Image.Interpolation.Bilinear);
        }
        _material.SetShaderParameter("soft", ImageTexture.CreateFromImage(soft));
        _material.SetShaderParameter("soft_texel", new Vector2(1f / soft.GetWidth(), 1f / soft.GetHeight()));
        _material.SetShaderParameter("amount", 0f);
        Modulate = Colors.White;
        Visible = true;
        Fade(() => _tween!.TweenProperty(_material, "shader_parameter/amount", 1f, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out));
    }

    /// <summary>Lets the picture go over <paramref name="seconds"/>, the climb showing through it.</summary>
    public Tween Thaw(double seconds)
    {
        Fade(() => _tween!.TweenProperty(this, "modulate:a", 0f, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut));
        _tween!.TweenCallback(Callable.From(Clear));
        return _tween;
    }

    /// <summary>Takes the picture down at once.</summary>
    public void Drop()
    {
        _tween?.Kill();
        Clear();
    }

    private void Clear()
    {
        Visible = false;
        Texture = null;
        _material.SetShaderParameter("soft", default(Variant));
    }

    private void Fade(System.Action steps)
    {
        _tween?.Kill();
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        steps();
    }
}

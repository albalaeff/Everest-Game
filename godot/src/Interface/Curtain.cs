using Everest.Core;
using Godot;

namespace Everest.Interface;

/// <summary>
/// The night drawn across the whole screen between the menu and the climb (#406): it closes, the
/// view changes behind it, and it opens again, so the player never sees the eyes jump.
/// </summary>
public sealed partial class Curtain : ColorRect
{
    private Tween? _tween;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Color = Palette.Night.Paint();
    }

    /// <summary>Closes the curtain over <paramref name="seconds"/>.</summary>
    public Tween Close(double seconds) => Fade(1, seconds);

    /// <summary>Opens the curtain over <paramref name="seconds"/>.</summary>
    public Tween Open(double seconds) => Fade(0, seconds);

    private Tween Fade(float to, double seconds)
    {
        _tween?.Kill();
        Visible = true;
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Process);
        _tween.TweenProperty(this, "modulate:a", to, seconds).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        if (to == 0)
        {
            _tween.TweenCallback(Callable.From(Hide));
        }
        return _tween;
    }
}

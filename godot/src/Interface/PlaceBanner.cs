using System;
using Everest.Core;
using Everest.Core.Debrief;
using Godot;

namespace Everest.Interface;

/// <summary>
/// A place reached (#488, docs/design/godot-interface.md → A place reached): over the climb, at the
/// top in the middle, on a dark plate, the place's name in Jost's lightest capitals with small
/// capitals over it saying where it is, a strip of the route with how far the climb has come, and the
/// altitude under it, for a few seconds, fading in and out. The camps by their names, the route's
/// parts as the devices name them (content/devices.json).
/// </summary>
public sealed partial class PlaceBanner : Control
{
    /// <summary>How long a banner stays, fading in and out, in seconds.</summary>
    public const double Seconds = 4.5;

    private Words _words = Words.In(Language.English);
    private PlaceView? _shown;
    private Tween? _tween;
    private double _scale;

    /// <summary>A place's name, as the banner and the debrief say it.</summary>
    public static string NameOf(Words words, RoutePlace place) =>
        place.Camp ? words.Camps.Say(place.Id) : words.Devices.Say($"part.{place.Id}");

    /// <summary>The small capitals over a place's name: the Icefall for its parts, out of it for the
    /// Western Cwm, the cwm for Camp 1, the route for Base Camp.</summary>
    public static string Over(Words words, RoutePlace place) => place.Id switch
    {
        "western-cwm" => words.Debrief.Say("out"),
        "camp-1" => words.Devices.Say("part.western-cwm"),
        _ when place.Camp || place.Id == "moraine" => words.Menu.Say("route"),
        _ => words.Screens.Say("place.icefall"),
    };

    public override void _Ready()
    {
        HudVisibility.Follow(this, shown => Visible = shown);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Fit();
        GetViewport().SizeChanged += Refit;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= Refit;
    }

    /// <summary>Speaks <paramref name="words"/>' language from now on.</summary>
    public void Speak(Words words)
    {
        _words = words;
        if (_shown is { } shown)
        {
            Build(shown);
        }
    }

    /// <summary>Names <paramref name="place"/> for a few seconds; held there if <paramref name="held"/>,
    /// for a picture of it.</summary>
    public void Show(PlaceView place, bool held = false)
    {
        _shown = place;
        Build(place);
        _tween?.Kill();
        Modulate = new Color(1, 1, 1, 0);
        _tween = CreateTween();
        _tween.TweenProperty(this, "modulate:a", 1f, held ? 0.01 : 0.6).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        if (held)
        {
            return;
        }
        _tween.TweenInterval(Seconds - 1.5);
        _tween.TweenProperty(this, "modulate:a", 0f, 0.9).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        _tween.TweenCallback(Callable.From(TakeDown));
    }

    /// <summary>Takes the banner down at once.</summary>
    public void TakeDown()
    {
        _tween?.Kill();
        _shown = null;
        Clear();
    }

    private void Build(PlaceView view)
    {
        Clear();
        int Constant(string name) => GetThemeConstant(name, GameTheme.Debriefing);
        var plate = new Plate { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", Constant("small_gap") / 2);
        column.AddChild(new Label { Text = Over(_words, view.Place), ThemeTypeVariation = GameTheme.Eyebrow, Uppercase = true, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
        column.AddChild(new Label { Text = NameOf(_words, view.Place), ThemeTypeVariation = GameTheme.PlaceName, Uppercase = true, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
        var strip = new RouteStrip(view.Places, view.Along)
        {
            CustomMinimumSize = new Vector2(Constant("banner_strip"), Constant("strip_height")),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
        };
        column.AddChild(strip);
        var altitude = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        altitude.AddThemeConstantOverride("separation", Constant("small_gap"));
        altitude.AddChild(Icons.GlyphPicture("altitude", Constant("eyebrow_icon"), Palette.Ice.Paint()));
        altitude.AddChild(new Label { Text = Readouts.Altitude(_words.Language, view.Altitude), ThemeTypeVariation = GameTheme.Status, MouseFilter = MouseFilterEnum.Ignore });
        altitude.AddChild(new Label { Text = _words.Hud.Say("metres"), ThemeTypeVariation = GameTheme.ReadoutUnit, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        column.AddChild(altitude);
        plate.AddChild(column);
        AddChild(plate);
        plate.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        plate.GrowHorizontal = GrowDirection.Both;
        plate.OffsetTop = Constant("banner_top");
        plate.OffsetBottom = Constant("banner_top");
        plate.OffsetLeft = 0;
        plate.OffsetRight = 0;
    }

    private void Clear()
    {
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
    }

    private void Fit()
    {
        var size = GetViewport().GetVisibleRect().Size;
        var scale = InterfaceScale.Of(size.X, size.Y);
        if (Math.Abs(scale - _scale) > 1e-9)
        {
            _scale = scale;
            Theme = GameTheme.Build(scale);
        }
    }

    private void Refit()
    {
        Fit();
        if (_shown is { } shown)
        {
            Build(shown);
        }
    }
}

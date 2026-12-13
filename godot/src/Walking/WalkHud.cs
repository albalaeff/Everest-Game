using System;
using Everest.Simulation;
using Everest.World;
using Godot;

namespace Everest.Walking;

/// <summary>
/// The walk's few words on the screen (#393): the keys, and the mountain's clock, which the
/// square brackets turn back and on by half an hour; keys 1 to 5 turn the weather (#450) to clear,
/// cloud, snow, wind or storm. Not drawn in the benchmark, whose pictures are of the place alone.
/// </summary>
public sealed partial class WalkHud : CanvasLayer
{
    private Daylight _daylight = null!;
    private Walker _walker = null!;
    private readonly Label _label = new()
    {
        Position = new Vector2(24, 18),
        LabelSettings = new LabelSettings { FontSize = 20, OutlineSize = 6, OutlineColor = new Color(0, 0, 0, 0.7f) },
    };

    public void Build(Daylight daylight, Walker walker)
    {
        _daylight = daylight;
        _walker = walker;
        AddChild(_label);
        Tell();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true } key)
        {
            return;
        }
        HazardWeather? weather = key.Keycode switch
        {
            Key.Key1 => HazardWeather.Clear,
            Key.Key2 => HazardWeather.Cloud,
            Key.Key3 => HazardWeather.Snow,
            Key.Key4 => HazardWeather.Wind,
            Key.Key5 => HazardWeather.Storm,
            _ => null,
        };
        if (weather is { } next)
        {
            if (!key.Echo)
            {
                _daylight.TurnTo(next);
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        var turn = key.Keycode switch
        {
            Key.Bracketright => 0.5,
            Key.Bracketleft => -0.5,
            _ => 0.0,
        };
        if (turn == 0)
        {
            return;
        }
        _daylight.SetHour(((_daylight.Hour + turn) % 24 + 24) % 24);
        _walker.Lamp.Visible = _daylight.Dark;
        Tell();
    }

    private void Tell()
    {
        var minutes = (int)Math.Round(_daylight.Hour * 60) % (24 * 60);
        _label.Text = $"{minutes / 60:00}:{minutes % 60:00}    W / S walk, Shift faster    click, then the mouse to look    [ ] the clock    Esc the menu";
    }
}

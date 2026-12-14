using System.Collections.Generic;
using Everest.Core;
using Everest.Core.Devices;
using Everest.Simulation;
using Godot;

namespace Everest.Devices;

/// <summary>
/// The pocket weather meter's segment screen (#486, today's <c>MeterFace</c>, #284), worked as the real
/// one is (gear.wind-meter-layout, <see cref="MeterScreens"/>): one big number, with the screen's sign
/// and its unit under it, the wind's icon or the thermometer's, MAX or AVG. ► and ◄ step through its
/// screens, ◐ lights it for 10 seconds, and held 3 seconds switches it off. Beside it, the wind's name
/// and the risk of frostbite in the wind chill it reads (<see cref="DeviceCaptions"/>).
/// </summary>
internal sealed class MeterFace : DeviceFace
{
    private static readonly Color Unlit = new("#c3cbb4"), UnlitDown = new("#a4ae95"), Ink = new("#161d12");
    private static readonly Color LitTop = new("#b8f4b0"), LitDown = new("#79d97a");

    private readonly SegmentDigits _digits = new(5, 8.4);
    private MeterScreens _meter = new(0);
    private string _figures = " ";
    private string _unit = "";
    private string[] _modes = ["", ""];

    public MeterFace(DeviceModel model, Node3D root, double pixelsAMillimetre)
        : base(model, root, pixelsAMillimetre, MeterScreens.LightSeconds)
    {
    }

    public override IReadOnlyDictionary<string, double> Longs { get; } = new Dictionary<string, double> { ["power"] = MeterScreens.OffSeconds };

    /// <summary>The wind's name, or the gust's warning, and the risk of frostbite in the chill it reads,
    /// with whether bare skin can freeze in it; none while it's off.</summary>
    public (string Name, bool Gust, string Risk, bool Warn)? Caption { get; private set; }

    /// <summary>A new climb: the meter has felt no gusts.</summary>
    public void Forget(int gusts) => _meter = new MeterScreens(gusts);

    public override void TakenOut(DeviceFrame frame)
    {
        _meter.TakeOut();
        base.TakenOut(frame);
    }

    public override void Press(string name, CapPress press, DeviceFrame frame)
    {
        if (name == "power" && press == CapPress.Long)
        {
            _meter.SwitchOff();
            Dark();
        }
        else if (name == "power" && press == CapPress.Up)
        {
            _meter.Press(name);
            LightUp();
        }
        else if (name is "left" or "right" && press == CapPress.Down && !_meter.Press(name))
        {
            Dark();
        }
    }

    protected override void Read(DeviceFrame frame)
    {
        var (readings, texts) = (frame.Readings, frame.Texts);
        var wind = readings.Wind;
        _meter.Feel(frame.Seconds, wind.Gusts);
        if (!frame.InHand)
        {
            return;
        }
        _meter.Read(frame.Seconds, wind);
        var air = readings.Air;
        var chill = readings.Chill(_meter.Shown);
        _figures = _meter.Figures(air, chill.Chill);
        var degrees = _meter.Screen is MeterScreen.Air or MeterScreen.Chill;
        _unit = degrees ? "°C" : texts.Say("wind.unit");
        _modes = [texts.Say("wind.lcd.max"), texts.Say("wind.lcd.average")];
        var risk = chill.Freezes is { } freezes
            ? texts.Say($"wind.risk.{Readouts.Word(chill.Risk)}", ("min", freezes.Min), ("max", freezes.Max))
            : texts.Say($"wind.risk.{Readouts.Word(chill.Risk)}");
        Caption = _meter.On
            ? (_meter.Gusting ? texts.Say("wind.gust") : texts.Say($"wind.name.{Readouts.Word(readings.Named(_meter.Shown))}"), _meter.Gusting, risk, chill.Freezes is not null)
            : null;
    }

    protected override void Paint(Control canvas)
    {
        var lit = Lit;
        Ground(canvas, lit ? LitTop : Unlit, lit ? LitDown : UnlitDown);
        if (_meter.On)
        {
            var ink = Ink;
            Segments(canvas, _digits, _figures, 34.2 - _digits.Width, 3.6, ink);
            // The screen's line: its icon, MAX or AVG, and its unit.
            var screen = _meter.Screen;
            if (screen is MeterScreen.Air or MeterScreen.Chill)
            {
                Thermometer(canvas, 2.6, 15.6, ink);
                if (screen == MeterScreen.Chill)
                {
                    WindMark(canvas, 5.2, 16.4, ink);
                }
            }
            else
            {
                WindMark(canvas, 2.2, 16.4, ink);
            }
            for (var mode = 0; mode < 2; mode++)
            {
                var on = (mode == 0 && screen == MeterScreen.Max) || (mode == 1 && screen == MeterScreen.Average);
                Words(canvas, _modes[mode], Face(800), 3, 10.4 + mode * 7.4, 21.2, 7, on ? ink : new Color(ink, 0.07f));
            }
            Words(canvas, _unit, Face(800), 3.4, 24, 21.4, 10, ink, HorizontalAlignment.Right);
        }
        Sheen(canvas);
    }

    /// <summary>The wind's mark: three streaks, the middle longest, curled at their ends.</summary>
    private void WindMark(Control canvas, double left, double top, Color ink)
    {
        double[] lengths = [4.2, 5.6, 3.4];
        for (var line = 0; line < 3; line++)
        {
            var y = top + line * 1.6;
            canvas.DrawLine(P(left, y), P(left + lengths[line], y), ink, P(0.5), true);
            canvas.DrawArc(P(left + lengths[line], y - 0.55), P(0.55), -Mathf.Pi / 2, Mathf.Pi * 0.75f, 8, ink, P(0.45), true);
        }
    }

    /// <summary>The thermometer's mark: a stem and its bulb.</summary>
    private void Thermometer(Control canvas, double left, double top, Color ink)
    {
        canvas.DrawRect(new Rect2(P(left - 0.45, top), new Vector2(P(0.9), P(3.6))), ink, false, P(0.35));
        canvas.DrawCircle(P(left, top + 4.3), P(1), ink, true, -1, true);
        canvas.DrawRect(new Rect2(P(left - 0.2, top + 1.5), new Vector2(P(0.4), P(2.4))), ink);
    }
}

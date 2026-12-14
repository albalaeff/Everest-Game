using System;
using System.Collections.Generic;
using Everest.Core.Devices;
using Everest.Simulation;
using Godot;

namespace Everest.Devices;

/// <summary>
/// The handheld radio's screen (#486, today's <c>RadioFace</c>, #284): the signal's bars, TX or RX as it
/// sends or hears, the battery, the channel in segment digits and its name. Its talk with Base Camp is
/// its own (<see cref="RadioTalk"/>): ▲ and ▼ pick a ready phrase, and the push-to-talk says it, held
/// while it's said; Base Camp's answer comes a moment later and lights the screen. What's said shows
/// beside it as the words heard (<see cref="DeviceCaptions"/>).
/// </summary>
internal sealed class RadioFace : DeviceFace
{
    private static readonly Color Unlit = new("#b7c1a4"), UnlitDown = new("#98a387"), Ink = new("#182012");
    private static readonly Color LitTop = new("#f8c560"), LitDown = new("#e89d2c");

    private readonly SegmentDigits _channel = new(1, 10);
    private readonly Action<GameAction> _send;
    private BaseCampCalls? _baseCamp;
    private bool _contact = true;

    public RadioFace(DeviceModel model, Node3D root, double pixelsAMillimetre, Action<GameAction> send)
        : base(model, root, pixelsAMillimetre)
    {
        _send = send;
    }

    /// <summary>The talk with Base Camp, none until the climb is read.</summary>
    public RadioTalk? Talk { get; private set; }

    /// <summary>The push-to-talk held while a phrase is said.</summary>
    public override IEnumerable<string> HeldCaps => Talk is { Talking: true } ? ["ptt"] : [];

    public override void Press(string name, CapPress press, DeviceFrame frame)
    {
        if (press != CapPress.Down || Talk is not { } talk)
        {
            return;
        }
        if (name is "up" or "down")
        {
            talk.Pick(name == "down" ? 1 : -1);
        }
        else if (name == "ptt" && !talk.Talking)
        {
            var phrase = talk.Say(frame.Readings.Scene);
            _send(new Radio(frame.Readings.Player, RadioChannel.BaseCamp, phrase));
        }
    }

    protected override void Read(DeviceFrame frame)
    {
        var readings = frame.Readings;
        // A new climb, or the words in another language: a fresh radio, which hears only the calls
        // made from now.
        if (Talk is null || _baseCamp?.Texts != frame.Texts)
        {
            _baseCamp = new BaseCampCalls(frame.Texts);
            Talk = new RadioTalk(_baseCamp, readings.Calls.Count);
        }
        if (Talk.Hear(readings.Calls, () => readings.Scene, frame.Seconds))
        {
            LightUp();
        }
        _contact = readings.Radio.Contact;
        Name = frame.Texts.Say("radio.channel");
        AirWords = Talk.Air == RadioAir.Idle ? "" : frame.Texts.Say(Talk.Air == RadioAir.Tx ? "radio.tx" : "radio.rx");
    }

    /// <summary>A new climb: the radio starts afresh.</summary>
    public void Forget() => Talk = null;

    private string Name { get; set; } = "";

    private string AirWords { get; set; } = "";

    protected override void Paint(Control canvas)
    {
        var lit = Lit;
        Ground(canvas, lit ? LitTop : Unlit, lit ? LitDown : UnlitDown);
        var ink = Ink;
        // The signal's bars, bottom left of the top row; faint with no contact.
        var bars = _contact ? ink : new Color(ink, 0.12f);
        double[] heights = [0.3, 0.52, 0.76, 1];
        for (var bar = 0; bar < heights.Length; bar++)
        {
            var high = 3.4 * heights[bar];
            canvas.DrawRect(new Rect2(P(2 + bar * 1.25, 6.2 - high), new Vector2(P(0.85), P(high))), bars);
        }
        // TX or RX in the middle, and the battery, full, at the right.
        Words(canvas, AirWords, Face(800), 4.2, 9, 6.1, 17, ink, HorizontalAlignment.Center);
        var battery = new Rect2(P(30.4, 2.8), new Vector2(P(6.4), P(3.4)));
        canvas.DrawRect(battery, ink, false, P(0.55));
        canvas.DrawRect(new Rect2(P(36.8, 3.8), new Vector2(P(0.6), P(1.4))), ink);
        for (var cell = 0; cell < 3; cell++)
        {
            canvas.DrawRect(new Rect2(P(31.2 + cell * 1.85, 3.6), new Vector2(P(1.35), P(1.8))), ink);
        }
        // The channel, big, and its name.
        Segments(canvas, _channel, "1", 2.2, 8.6, ink);
        Words(canvas, Name, Face(800), 6.4, 10, 17.4, 27, ink, HorizontalAlignment.Right);
        Sheen(canvas);
    }
}

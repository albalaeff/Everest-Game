using System;
using System.Collections.Generic;
using Everest.Core;
using Everest.Core.Devices;
using Everest.Interface;
using Godot;

namespace Everest.Devices;

/// <summary>
/// What the device in the hand says beyond its own small screen (#486, today's devices' side panels,
/// #284), on a dark plate at the left of the climb's screen, as the interface's plates are
/// (docs/design/godot-interface.md): with the radio, the words heard, the climber's and Base Camp's,
/// as subtitles, the latest last, and the ready phrases it can say, ▲ and ▼ to pick one and the
/// push-to-talk to say it; with the weather meter, the wind's name, or a gust's warning, and the risk
/// of frostbite in the chill it reads, on a red plate once bare skin can freeze. Nothing with any other
/// device, or none.
/// </summary>
internal sealed class DeviceCaptions
{
    private static readonly FontFile InterFile = GD.Load<FontFile>("res://fonts/Inter.ttf");
    private static readonly FontFile JostFile = GD.Load<FontFile>("res://fonts/Jost.ttf");

    private readonly Control _canvas;
    private readonly Font _words = Face(InterFile, 450);
    private readonly Font _strong = Face(InterFile, 650);
    private readonly Font _name = Face(JostFile, 500);
    private RadioTalk? _talk;
    private (string Name, bool Gust, string Risk, bool Warn)? _meter;
    private Texts? _texts;

    public DeviceCaptions(Node parent)
    {
        var layer = new CanvasLayer { Name = "DeviceCaptions", Layer = 2 };
        parent.AddChild(layer);
        HudVisibility.Follow(layer, shown => layer.Visible = shown);
        _canvas = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        layer.AddChild(_canvas);
        _canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _canvas.Draw += Paint;
    }

    /// <summary>The radio's talk to show, the meter's caption, or nothing.</summary>
    public void Show(Texts? texts, RadioTalk? talk, (string Name, bool Gust, string Risk, bool Warn)? meter)
    {
        _texts = texts;
        _talk = talk;
        _meter = meter;
        _canvas.Visible = texts is not null && (talk is not null || meter is not null);
        if (_canvas.Visible)
        {
            _canvas.QueueRedraw();
        }
    }

    private void Paint()
    {
        if (_texts is not { } texts)
        {
            return;
        }
        var size = _canvas.Size;
        var scale = (float)InterfaceScale.Of(size.X, size.Y);
        if (_talk is { } talk)
        {
            Radio(texts, talk, size, scale);
        }
        else if (_meter is { } meter)
        {
            Meter(meter, size, scale);
        }
    }

    /// <summary>The radio's words heard, then its phrases, on one plate.</summary>
    private void Radio(Texts texts, RadioTalk talk, Vector2 size, float scale)
    {
        var wide = 430 * scale;
        var pad = 18 * scale;
        var fontSize = (int)(19 * scale);
        var line = 26 * scale;
        var heard = new List<(string Who, Color Colour, string Words)>();
        foreach (var said in talk.Lines)
        {
            var (who, colour) = said.Who switch
            {
                RadioWho.You => (texts.Say("who.you"), Palette.Ice.Paint()),
                RadioWho.BaseCamp => (texts.Say("who.base-camp"), Palette.Rope.Paint()),
                _ => ("", Palette.Faint.Paint()),
            };
            heard.Add((who, colour, said.Words ?? texts.Say("radio.waiting")));
        }
        // The lines heard, wrapped, at most the last few that fit.
        var rows = new List<(string Text, Font Font, Color Colour)>();
        foreach (var (who, colour, words) in heard)
        {
            if (who.Length > 0)
            {
                rows.Add((who.ToUpperInvariant(), _name, colour));
            }
            foreach (var part in Wrap(words, _words, fontSize, wide - 2 * pad))
            {
                rows.Add((part, _words, who.Length > 0 ? Palette.Snow.Paint() : colour));
            }
        }
        if (rows.Count == 0)
        {
            foreach (var part in Wrap(texts.Say("radio.empty"), _words, fontSize, wide - 2 * pad))
            {
                rows.Add((part, _words, Palette.Faint.Paint()));
            }
        }
        const int Most = 9;
        if (rows.Count > Most)
        {
            rows.RemoveRange(0, rows.Count - Most);
        }
        var left = 28 * scale;
        var high = Lay(0, false);
        var top = size.Y * 0.62f - high / 2;
        Plate(new Rect2(left, top, wide, high), false, scale);
        Lay(top, true);

        // The plate's words from its top, drawn or only measured: its height.
        float Lay(float top, bool draw)
        {
            var y = top + pad;
            foreach (var (text, font, colour) in rows)
            {
                if (draw)
                {
                    _canvas.DrawString(font, new Vector2(left + pad, y + line * 0.78f), text, HorizontalAlignment.Left, -1, font == _name ? (int)(16 * scale) : fontSize, colour);
                }
                y += line;
            }
            y += 6 * scale;
            if (draw)
            {
                _canvas.DrawLine(new Vector2(left + pad, y), new Vector2(left + wide - pad, y), Palette.Hairline.Paint(), Math.Max(1, scale));
            }
            y += 8 * scale;
            var phrases = BaseCampCalls.Phrases;
            for (var at = 0; at < phrases.Count; at++)
            {
                var picked = at == talk.Picked;
                var row = new Rect2(left + pad * 0.5f, y, wide - pad, line * 1.08f);
                if (draw)
                {
                    if (picked)
                    {
                        var bar = new StyleBoxFlat { BgColor = Palette.Rope.Paint() };
                        bar.SetCornerRadiusAll((int)(6 * scale));
                        _canvas.DrawStyleBox(bar, row);
                    }
                    var colour = picked ? Palette.RopeInk.Paint() : phrases[at] == "help" ? Palette.Danger.Paint() : Palette.Snow.Paint();
                    _canvas.DrawString(picked ? _strong : _words, new Vector2(row.Position.X + pad * 0.5f, row.Position.Y + line * 0.8f), texts.Say($"phrase.{phrases[at]}"), HorizontalAlignment.Left, -1, fontSize, colour);
                }
                y += line * 1.12f;
            }
            // The keys: ▲ ▼ to pick, Enter to talk, and TX or RX as it sends or hears.
            y += 10 * scale;
            if (draw)
            {
                var baseline = y + 18 * scale;
                var after = Key(new Vector2(left + pad, baseline), "▲▼", scale);
                after = Key(new Vector2(after + 10 * scale, baseline), "Enter", scale);
                var air = talk.Air switch
                {
                    RadioAir.Tx => texts.Say("radio.tx"),
                    RadioAir.Rx => texts.Say("radio.rx"),
                    _ => "",
                };
                _canvas.DrawString(_strong, new Vector2(after + 16 * scale, baseline), air, HorizontalAlignment.Left, -1, fontSize, Palette.Sun.Paint());
            }
            y += 25 * scale;
            return y + pad - top;
        }
    }

    /// <summary>The meter's wind name, or the gust's warning, and the risk of frostbite.</summary>
    private void Meter((string Name, bool Gust, string Risk, bool Warn) meter, Vector2 size, float scale)
    {
        var wide = 380 * scale;
        var pad = 18 * scale;
        var fontSize = (int)(19 * scale);
        var line = 26 * scale;
        var risk = Wrap(meter.Risk, _words, fontSize, wide - 2 * pad);
        var high = pad * 2 + line * 1.3f + risk.Count * line;
        var top = size.Y * 0.62f - high / 2;
        var left = 28 * scale;
        Plate(new Rect2(left, top, wide, high), meter.Warn, scale);
        var y = top + pad + line * 0.95f;
        _canvas.DrawString(_strong, new Vector2(left + pad, y), meter.Name, HorizontalAlignment.Left, -1, (int)(24 * scale), meter.Gust ? Palette.Sun.Paint() : Palette.Snow.Paint());
        y += line * 1.3f;
        foreach (var part in risk)
        {
            _canvas.DrawString(_words, new Vector2(left + pad, y), part, HorizontalAlignment.Left, -1, fontSize, Palette.Mist.Paint());
            y += line;
        }
    }

    /// <summary>The dark plate the words sit on, as the climb's screen's: red for a warning.</summary>
    private void Plate(Rect2 box, bool warning, float scale)
    {
        // GameTheme's Plate and PlateWarning, drawn here: this layer has no theme of its own.
        var plate = new StyleBoxFlat
        {
            BgColor = (warning ? Palette.PlateDanger : Palette.Plate).Paint(),
            BorderColor = (warning ? Palette.Danger.WithAlpha(0.45) : Palette.Hairline).Paint(),
            AntiAliasing = true,
        };
        plate.SetCornerRadiusAll((int)Math.Round((warning ? 12 : 14) * scale));
        plate.SetBorderWidthAll(Math.Max(1, (int)scale));
        _canvas.DrawStyleBox(plate, box);
    }

    /// <summary>A key's cap with its name on it, its baseline at <paramref name="at"/>.</summary>
    private float Key(Vector2 at, string name, float scale)
    {
        var fontSize = (int)(15 * scale);
        var wide = _strong.GetStringSize(name, HorizontalAlignment.Left, -1, fontSize).X + 14 * scale;
        var cap = new StyleBoxFlat { BgColor = Palette.Chosen.Paint(), BorderColor = Palette.Mist.Paint() };
        cap.SetCornerRadiusAll((int)(5 * scale));
        cap.SetBorderWidthAll(Math.Max(1, (int)scale));
        _canvas.DrawStyleBox(cap, new Rect2(at.X, at.Y - 18 * scale, wide, 25 * scale));
        _canvas.DrawString(_strong, new Vector2(at.X + 7 * scale, at.Y), name, HorizontalAlignment.Left, -1, fontSize, Palette.Snow.Paint());
        return at.X + wide;
    }

    /// <summary><paramref name="text"/> broken into lines no wider than <paramref name="room"/> pixels.</summary>
    private static List<string> Wrap(string text, Font font, int fontSize, float room)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && font.GetStringSize(longer, HorizontalAlignment.Left, -1, fontSize).X > room)
            {
                lines.Add(line);
                line = word;
            }
            else
            {
                line = longer;
            }
        }
        if (line.Length > 0)
        {
            lines.Add(line);
        }
        return lines;
    }

    private static FontVariation Face(FontFile font, int weight) => new()
    {
        BaseFont = font,
        VariationOpentype = new Godot.Collections.Dictionary { [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = weight },
    };
}

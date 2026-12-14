using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core;
using Everest.Core.Devices;
using Everest.Simulation;
using Godot;

namespace Everest.Devices;

/// <summary>
/// The satellite messenger's screen (#486, today's <c>MessengerFace</c>, #284), worked by its buttons as
/// the real one is (gear.messenger-layout, <see cref="MessengerMenu"/>): the battery, the sky and the
/// time along its top; whether it's tracking, and its menu, to start or stop tracking, send a check-in
/// or ask for the weather, with the forecast once one has come, a day at a time with a sky's mark, the
/// air and the wind for each six hours; what it's sending along the bottom. ▲ and ▼ move the bar, OK
/// does the row, BACK comes away from the forecast. The SOS is under its cap, held 3 seconds, as the
/// screen counts down. Each row is an action of the game's, sent to the climb.
/// </summary>
internal sealed class TrackerFace : DeviceFace
{
    private static readonly Color Unlit = new("#d6dccf"), UnlitDown = new("#bfc7b8"), Ink = new("#11181c");
    private static readonly Color LitTop = new("#f6fbff"), LitDown = new("#dfeaf2");

    private const double SixHours = 6 * 60 * 60;

    private readonly Action<GameAction> _send;
    private MessengerMenu _menu = new();
    private IReadOnlyList<MessengerRow> _rows = MessengerMenu.Rows(false, false);
    private TrackerView? _tracker;
    private IReadOnlyList<ForecastDay>? _fetched;
    private Texts? _texts;
    private double _time;
    private string _player = "";

    public TrackerFace(DeviceModel model, Node3D root, double pixelsAMillimetre, Action<GameAction> send)
        : base(model, root, pixelsAMillimetre)
    {
        _send = send;
    }

    public override IReadOnlyDictionary<string, double> Longs { get; } = new Dictionary<string, double> { ["sos"] = 3 };

    /// <summary>A new climb: the menu back at its top.</summary>
    public void Forget() => _menu = new MessengerMenu();

    public override void Press(string name, CapPress press, DeviceFrame frame)
    {
        var flat = _tracker is { Charge: <= 0 };
        if (name == "sos")
        {
            if (press == CapPress.Long && !flat && _tracker is { Sos: SosState.None })
            {
                Work(TrackerCommand.Sos);
            }
            return;
        }
        if (press != CapPress.Down)
        {
            return;
        }
        switch (name)
        {
            case "up":
                _menu.Up(_rows);
                break;
            case "down":
                _menu.Down(_rows);
                break;
            case "back":
                _menu.Back();
                break;
            case "ok":
                var picked = _rows[_menu.Picked(_rows)];
                if (!flat && !Off(picked) && MessengerMenu.Command(_menu.Ok(_rows)) is { } command)
                {
                    Work(command);
                }
                break;
        }
    }

    protected override void Read(DeviceFrame frame)
    {
        var readings = frame.Readings;
        _player = readings.Player;
        _tracker = readings.Tracker;
        _fetched = readings.Fetched;
        _rows = MessengerMenu.Rows(_tracker.Tracking, _fetched is not null);
        _texts = frame.Texts;
        _time = readings.TimeOfDay;
        _interval = readings.Interval;
    }

    private double _interval;

    /// <summary>A weather row is off while a request is out, and every row with the battery flat.</summary>
    private bool Off(MessengerRow row) => _tracker is { } tracker
        && (tracker.Charge <= 0 || (row == MessengerRow.Weather && (tracker.Weather.Asking || tracker.Weather.Coming)));

    private void Work(TrackerCommand command) => _send(new Tracker(_player, command));

    protected override void Paint(Control canvas)
    {
        var lit = Lit;
        Ground(canvas, lit ? LitTop : Unlit, lit ? LitDown : UnlitDown);
        if (_tracker is not { } tracker || _texts is not { } texts)
        {
            return;
        }
        var ink = Ink;
        // The top: the battery, the sky's mark, the time.
        var charge = Math.Clamp(tracker.Charge, 0, 1);
        canvas.DrawRect(new Rect2(P(1.2, 1.1), new Vector2(P(3.2), P(1.7))), ink, false, P(0.28));
        canvas.DrawRect(new Rect2(P(4.4, 1.55), new Vector2(P(0.4), P(0.8))), ink);
        canvas.DrawRect(new Rect2(P(1.55, 1.45), new Vector2(P(2.5 * charge), P(1))), ink);
        Words(canvas, texts.Say("tracker.percent", ("percent", (int)Math.Ceiling(charge * 100))), Face(600), 1.9, 5.3, 2.75, 5.5, ink);
        Satellite(canvas, 12.4, 1.95, tracker.Sky ? ink : new Color(ink, 0.18f));
        Words(canvas, DeviceReadouts.Clock(_time), Face(600), 1.9, 15, 2.75, 7, ink, HorizontalAlignment.Right);
        canvas.DrawLine(P(0.8, 3.7), P(22.2, 3.7), new Color(ink, 0.5f), P(0.14));
        if (_menu.Shows == MessengerShows.Forecast && _fetched is { } days && tracker.Weather.Arrived is { } arrived)
        {
            Forecast(canvas, texts, days, arrived, ink);
        }
        else
        {
            Home(canvas, texts, tracker, ink);
        }
        // The bottom: what it's sending, the SOS heavier.
        if (MessengerMenu.Status(tracker) is { } status)
        {
            canvas.DrawLine(P(0.8, 19.6), P(22.2, 19.6), new Color(ink, 0.5f), P(0.14));
            Words(canvas, texts.Say(status), Face(tracker.Sos == SosState.None ? 500 : 800), 1.75, 1, 21.8, 21, ink, HorizontalAlignment.Center);
        }
        if (Holding is { Cap: "sos" } holding)
        {
            Countdown(canvas, texts, holding.Share, ink);
        }
        Sheen(canvas);
    }

    /// <summary>The menu: whether it's tracking, then the rows, the bar on the one picked.</summary>
    private void Home(Control canvas, Texts texts, TrackerView tracker, Color ink)
    {
        var state = tracker.Charge <= 0
            ? texts.Say("tracker.flat")
            : tracker.Tracking ? texts.Say("tracker.on", ("minutes", (int)DeviceReadouts.Round(_interval / 60))) : texts.Say("tracker.off");
        Words(canvas, state, Face(700), 1.9, 1, 6.2, 21, ink);
        var picked = _menu.Picked(_rows);
        for (var row = 0; row < _rows.Count; row++)
        {
            var top = 7.3 + row * 3;
            var on = row == picked;
            var off = Off(_rows[row]);
            if (on)
            {
                canvas.DrawRect(new Rect2(P(0.8, top), new Vector2(P(21.4), P(2.7))), ink);
            }
            var words = _rows[row] == MessengerRow.Forecast
                ? texts.Say("tracker.forecast-row", ("time", DeviceReadouts.Clock(DeviceReadouts.Day(tracker.Weather.Arrived?.Issued ?? 0))))
                : texts.Say(Label(_rows[row]));
            var colour = on ? (Lit ? LitTop : Unlit) : ink;
            Words(canvas, words, Face(600), 2, 1.6, top + 2.05, 19.8, off ? new Color(colour, 0.4f) : colour);
        }
    }

    private static string Label(MessengerRow row) => row switch
    {
        MessengerRow.Track => "tracker.track",
        MessengerRow.Stop => "tracker.stop",
        MessengerRow.CheckIn => "tracker.check-in",
        _ => "tracker.weather",
    };

    /// <summary>The forecast's day on the screen: its day and the time it was issued at, then its four
    /// six hours, each with a sky's mark, the air and the wind, a dash for those already past.</summary>
    private void Forecast(Control canvas, Texts texts, IReadOnlyList<ForecastDay> days, ArrivedForecast arrived, Color ink)
    {
        var day = days[Math.Min(_menu.Day, days.Count - 1)];
        var heading = texts.Say("tracker.weather-of",
            ("day", texts.Say($"forecast.day.{Math.Min(day.Day, 2)}")),
            ("time", DeviceReadouts.Clock(DeviceReadouts.Day(arrived.Issued))));
        Words(canvas, heading, Face(700), 1.9, 1, 6.2, 21, ink);
        for (var part = 0; part < 4; part++)
        {
            var baseline = 9.6 + part * 3;
            Words(canvas, texts.Say($"forecast.part.{part}"), Face(600), 1.6, 1, baseline, 6.2, ink);
            var period = day.Periods.FirstOrDefault(each => (int)(Math.Floor(each.From / SixHours) % 4) == part);
            if (period is null)
            {
                Words(canvas, "—", Face(500), 1.8, 7.4, baseline, 14, new Color(ink, 0.6f), HorizontalAlignment.Center);
                continue;
            }
            Sky(canvas, period.Sky, 8.6, baseline - 0.7, ink);
            Words(canvas, texts.Say("tracker.weather-air", ("air", (int)DeviceReadouts.Round(period.Air))).Replace("-", DeviceReadouts.Minus), Face(600), 1.6, 10.4, baseline, 5.6, ink, HorizontalAlignment.Right);
            Words(canvas, texts.Say("tracker.weather-wind", ("wind", (int)DeviceReadouts.Round(period.Wind))), Face(600), 1.6, 16.2, baseline, 5.9, ink, HorizontalAlignment.Right);
        }
    }

    /// <summary>The SOS held: the screen counts down to it, filling a bar.</summary>
    private void Countdown(Control canvas, Texts texts, double share, Color ink)
    {
        canvas.DrawRect(new Rect2(P(1, 8), new Vector2(P(21), P(9))), ink);
        var paper = Lit ? LitTop : Unlit;
        Words(canvas, texts.Say("tracker.sos"), Face(900), 3.4, 1, 12.2, 21, paper, HorizontalAlignment.Center);
        Words(canvas, texts.Say("tracker.sos-countdown"), Face(600), 1.6, 1.6, 14.4, 19.8, paper, HorizontalAlignment.Center);
        canvas.DrawRect(new Rect2(P(2.5, 15.3), new Vector2(P(18), P(0.9))), paper, false, P(0.2));
        canvas.DrawRect(new Rect2(P(2.7, 15.5), new Vector2(P(17.6 * Math.Clamp(share, 0, 1)), P(0.5))), paper);
    }

    /// <summary>The sky's mark: a dish and its waves.</summary>
    private void Satellite(Control canvas, double x, double y, Color ink)
    {
        canvas.DrawCircle(P(x, y), P(0.45), ink, true, -1, true);
        canvas.DrawArc(P(x, y), P(1.0), -Mathf.Pi * 0.85f, -Mathf.Pi * 0.15f, 10, ink, P(0.22), true);
        canvas.DrawArc(P(x, y), P(1.55), -Mathf.Pi * 0.82f, -Mathf.Pi * 0.18f, 12, ink, P(0.22), true);
    }

    /// <summary>A sky's mark on the forecast, centred at <paramref name="x"/>, <paramref name="y"/>.</summary>
    private void Sky(Control canvas, HazardWeather sky, double x, double y, Color ink)
    {
        void Cloud(double dx, double dy)
        {
            canvas.DrawCircle(P(x - 0.45 + dx, y + 0.1 + dy), P(0.5), ink, true, -1, true);
            canvas.DrawCircle(P(x + 0.25 + dx, y - 0.15 + dy), P(0.65), ink, true, -1, true);
            canvas.DrawRect(new Rect2(P(x - 0.95 + dx, y + 0.1 + dy), new Vector2(P(1.9), P(0.5))), ink);
        }
        switch (sky)
        {
            case HazardWeather.Clear:
                canvas.DrawCircle(P(x, y), P(0.55), ink, true, -1, true);
                for (var ray = 0; ray < 8; ray++)
                {
                    var turn = ray * Mathf.Pi / 4;
                    var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                    canvas.DrawLine(P(x, y) + way * P(0.8), P(x, y) + way * P(1.15), ink, P(0.18), true);
                }
                break;
            case HazardWeather.Cloud:
                Cloud(0, 0);
                break;
            case HazardWeather.Snow:
                Cloud(0, -0.4);
                for (var flake = 0; flake < 3; flake++)
                {
                    canvas.DrawCircle(P(x - 0.6 + flake * 0.6, y + 0.85 + flake % 2 * 0.3), P(0.15), ink, true, -1, true);
                }
                break;
            case HazardWeather.Wind:
                for (var line = 0; line < 3; line++)
                {
                    var high = y - 0.6 + line * 0.6;
                    canvas.DrawLine(P(x - 1.1, high), P(x + 0.7 - line % 2 * 0.4, high), ink, P(0.2), true);
                }
                break;
            default:
                Cloud(0, -0.4);
                canvas.DrawPolyline([P(x + 0.1, y + 0.3), P(x - 0.3, y + 0.9), P(x + 0.2, y + 0.9), P(x - 0.2, y + 1.5)], ink, P(0.2), true);
                break;
        }
    }
}

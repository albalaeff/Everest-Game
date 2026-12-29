using System;
using System.Collections.Generic;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>A row of the satellite messenger's menu: start or stop tracking, send a check-in, ask for
/// the weather, and the forecast that came back.</summary>
public enum MessengerRow
{
    Track,
    Stop,
    CheckIn,
    Weather,
    Forecast,
}

/// <summary>What the messenger's screen shows: its menu, or the forecast a day at a time.</summary>
public enum MessengerShows
{
    Menu,
    Forecast,
}

/// <summary>
/// The satellite messenger's menu (#486, today's <c>MessengerMenu</c>, #284), worked by its buttons as
/// a real one's is: up and down move the bar through the rows, OK does what the row says, and back
/// comes away from what OK opened. On the forecast, up and down go from day to day. The rows are the
/// tracker's as it is: tracking or not, and the forecast once one has come. It holds only what the
/// screen shows; what a row does is the tracker's, in the climb.
/// </summary>
public sealed class MessengerMenu
{
    /// <summary>The forecast's last day, from the day it was issued.</summary>
    private const int LastDay = 2;

    private int _at;

    public MessengerShows Shows { get; private set; } = MessengerShows.Menu;

    /// <summary>The forecast's day on the screen, from the day it was issued.</summary>
    public int Day { get; private set; }

    /// <summary>The rows for a tracker that's <paramref name="tracking"/> or not, with a
    /// <paramref name="forecast"/> come back or none.</summary>
    public static IReadOnlyList<MessengerRow> Rows(bool tracking, bool forecast) => forecast
        ? [tracking ? MessengerRow.Stop : MessengerRow.Track, MessengerRow.CheckIn, MessengerRow.Weather, MessengerRow.Forecast]
        : [tracking ? MessengerRow.Stop : MessengerRow.Track, MessengerRow.CheckIn, MessengerRow.Weather];

    /// <summary>The command a row sends the tracker, if it sends one.</summary>
    public static TrackerCommand? Command(MessengerRow? row) => row switch
    {
        MessengerRow.Track => TrackerCommand.Track,
        MessengerRow.Stop => TrackerCommand.Stop,
        MessengerRow.CheckIn => TrackerCommand.CheckIn,
        MessengerRow.Weather => TrackerCommand.Weather,
        _ => null,
    };

    /// <summary>Where the bar is among <paramref name="rows"/>: on the last, if the rows have grown fewer.</summary>
    public int Picked(IReadOnlyList<MessengerRow> rows) => Math.Min(_at, rows.Count - 1);

    public void Up(IReadOnlyList<MessengerRow> rows) => Step(rows, -1);

    public void Down(IReadOnlyList<MessengerRow> rows) => Step(rows, 1);

    /// <summary>OK: the row the bar is on, for the tracker to do, and the forecast opened if that's the
    /// row; nothing on the forecast itself.</summary>
    public MessengerRow? Ok(IReadOnlyList<MessengerRow> rows)
    {
        if (Shows == MessengerShows.Forecast)
        {
            return null;
        }
        var row = rows[Picked(rows)];
        if (row == MessengerRow.Forecast)
        {
            Shows = MessengerShows.Forecast;
            Day = 0;
        }
        return row;
    }

    /// <summary>Back: from the forecast to the menu.</summary>
    public void Back() => Shows = MessengerShows.Menu;

    /// <summary>Up and down: through the rows round and round, or from day to day of the forecast.</summary>
    private void Step(IReadOnlyList<MessengerRow> rows, int by)
    {
        if (Shows == MessengerShows.Forecast)
        {
            Day = Math.Clamp(Day + by, 0, LastDay);
            return;
        }
        var next = Picked(rows) + by;
        _at = (next + rows.Count) % rows.Count;
    }

    /// <summary>The status line under the menu, by its text's name: the sky first, then the SOS, the
    /// weather asked for, a message leaving, the weather on its way. A flat battery can only confirm
    /// an SOS that was already sent.</summary>
    public static string? Status(TrackerView tracker)
    {
        if (tracker.Charge <= 0)
        {
            return tracker.Sos == SosState.Sent ? "tracker.sos-sent" : null;
        }
        if (!tracker.Sky)
        {
            return "tracker.no-sky";
        }
        if (tracker.Sos == SosState.Sending)
        {
            return "tracker.sos-sending";
        }
        if (tracker.Sos == SosState.Sent)
        {
            return "tracker.sos-sent";
        }
        if (tracker.Weather.Asking)
        {
            return "tracker.weather-asking";
        }
        if (tracker.Sending > 0)
        {
            return "tracker.sending";
        }
        if (tracker.Weather.Coming)
        {
            return "tracker.weather-coming";
        }
        return null;
    }
}

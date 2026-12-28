using System;

namespace Everest.Core.Kathmandu;

/// <summary>One fictional city scenario. Five seconds of play advance one city minute.
/// The scenarios and trading points are game rules, independent of dates and expedition cash.</summary>
internal sealed class CityDay(int day = 0)
{
    private const int MinutesPerDay = 24 * 60;
    private const int SecondsPerMinute = 5;
    private double _seconds;
    public int TotalMinutes { get; private set; } = checked(Math.Max(0, day) * MinutesPerDay + 450);
    public int Day => TotalMinutes / MinutesPerDay;
    public int Minute => TotalMinutes % MinutesPerDay;
    private int Hour => Minute / 60;
    public double LocalHour => (Minute + _seconds / SecondsPerMinute) / 60;
    private double _front;
    public bool Monsoon { get; set; }
    public float MonsoonCloud => (float)(_front * _front * (3 - 2 * _front));

    public void SkipHours(int hours) => Advance(hours * 60f * SecondsPerMinute);

    public void Advance(float dt)
    {
        if (dt <= 0 || !float.IsFinite(dt)) return;
        // A seven-second weather front can reverse at any point in its approach.
        _front = Math.Clamp(_front + (Monsoon ? dt : -dt) / 7.0, 0, 1);
        double seconds = _seconds + dt;
        int next = checked(TotalMinutes + (int)(seconds / SecondsPerMinute));
        if (next / 60 != TotalMinutes / 60) _wholesale = HourlySupply;
        TotalMinutes = next;
        _seconds = seconds % SecondsPerMinute;
    }

    // Keep the fractional minute for gradual changes to the light and weather.
    private float Ramp(int start, int end) =>
        Math.Clamp((float)((Minute + _seconds / SecondsPerMinute - start) / (end - start)), 0f, 1f);

    /// <summary>From 0 to 1 with the winter sun the sky draws, from 8 degrees under the horizon to 4 over it.
    /// Lamps, windows and headlights go by it.</summary>
    public float Daylight => Ramp(375, 435) - Ramp(1005, 1065);
    public float Rain => Math.Max(MonsoonCloud, Shower);
    private float Shower => Day % 2 == 0
        ? Ramp(460, 470) - Ramp(480, 495)
        : Ramp(840, 870) - Ramp(900, 930);
    public float Haze => (1 - Ramp(420, 600) + Ramp(1020, 1200)) * (1 - .8f * Rain);
    public bool Outage => Day % 2 == 0 && Minute is >= 1155 and < 1175;

    // Rotate playable situations without assigning real calendar dates.
    private int Scenario => Day % 6;
    public string Festival => Scenario switch
    {
        1 => "Dashain",
        2 => "Tihar",
        3 => "Holi",
        4 => "Indra Jatra",
        _ => ""
    };
    public bool Bandh => Scenario == 5 && Hour is >= 7 and < 14;
    public bool Rush => !Bandh && Hour is (>= 7 and < 9) or (>= 16 and < 18);

    public float Activity(bool market)
    {
        float crowd = Hour switch
        {
            < 5 or >= 22 => market ? .04f : .12f,
            < 7 => market ? .85f : .4f,
            >= 19 => market ? .25f : .5f,
            _ when Rush => 1f,
            _ => market ? .8f : .65f
        };
        if (Festival.Length > 0 && Hour is >= 8 and < 22) crowd = Math.Min(1, crowd + .2f);
        return crowd * (Bandh ? .2f : 1f) * (1 - .45f * Rain);
    }

    // Only completed trades move stall goods. An hourly shipment refills the wholesaler.
    private const int Capacity = 12, HourlySupply = 24;
    private int _wholesale = HourlySupply;
    public int Stock { get; private set; } = 8;
    public int Price => 20 + 5 * (Capacity - Stock);

    public bool Buy(int budget)
    {
        if (Stock == 0 || budget < Price) return false;
        Stock--;
        return true;
    }

    public bool Deliver()
    {
        if (_wholesale == 0 || Stock == Capacity) return false;
        _wholesale--;
        Stock++;
        return true;
    }
}

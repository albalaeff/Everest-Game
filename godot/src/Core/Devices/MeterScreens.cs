using System;
using System.Collections.Generic;

namespace Everest.Core.Devices;

/// <summary>The meter's screens, in the order its right button steps through them: the wind as it is,
/// its strongest and its average since the meter was switched on, the air, and the wind chill.</summary>
public enum MeterScreen
{
    Wind,
    Max,
    Average,
    Air,
    Chill,
}

/// <summary>The wind where the climber stands, in km/h: as it blows steadily, as a gust would, whether
/// a gust is on its way to them, and how many gusts have caught them so far.</summary>
public readonly record struct WindNow(double Steady, double Gust, bool Coming, int Gusts);

/// <summary>
/// The pocket weather meter's screens (#486, today's <c>MeterFace</c>, #284), worked as the real one
/// is (gear.wind-meter-layout): one big number on its segment screen, with the screen's sign and its
/// unit under it. ► steps on through the wind, its strongest and its average, the air and the wind
/// chill, ◄ back, each screen's hint flashing first; ◐ lights it, and held 3 seconds switches it off,
/// and on again with nothing averaged. Its number settles on the wind and flutters about it, jumps to
/// a gust as one comes, and keeps its average and its strongest since it was switched on.
/// </summary>
public sealed class MeterScreens
{
    /// <summary>How fast the number settles, how long a gust shows after it came, how long a hint
    /// flashes, and how long ◐ is held to switch the meter off; the light's seconds
    /// (gear.wind-meter-layout). The screen's numbers, not the mountain's, but for the light.</summary>
    public const double Settle = 2.5;
    public const double GustSeconds = 2.5;
    public const double HintSeconds = 0.9;
    public const double OffSeconds = 3;
    public const double LightSeconds = 10;

    /// <summary>What each screen's hint spells.</summary>
    private static readonly Dictionary<MeterScreen, string> Hints = new()
    {
        [MeterScreen.Wind] = "SPd",
        [MeterScreen.Air] = "dEG",
        [MeterScreen.Chill] = "chiLL",
    };

    private double _hint;
    private bool _first = true;
    private int _gusts;
    private double _gusting;

    /// <summary>A meter that has felt <paramref name="gusts"/> gusts already.</summary>
    public MeterScreens(int gusts)
    {
        _gusts = gusts;
        TurnTo(MeterScreen.Wind);
    }

    public MeterScreen Screen { get; private set; }

    public bool On { get; private set; } = true;

    /// <summary>The seconds it's been on, the wind it shows, and its average and strongest since.</summary>
    public double Seconds { get; private set; }

    public double Shown { get; private set; }

    public double Average => Seconds > 0 ? _sum / Seconds : Shown;

    public double Strongest { get; private set; }

    /// <summary>Whether it shows a gust: one on its way, or one that has just come.</summary>
    public bool Gusting { get; private set; }

    private double _sum;

    /// <summary>The meter as it comes out of the pocket: on, at the wind, nothing averaged yet.</summary>
    public void TakeOut()
    {
        On = true;
        Seconds = 0;
        Shown = 0;
        _sum = 0;
        Strongest = 0;
        _first = true;
        TurnTo(MeterScreen.Wind);
    }

    /// <summary>A gust that has just caught the climber still blows for a moment, whether or not the
    /// meter is out: one that came before isn't blowing now.</summary>
    public void Feel(double seconds, int gusts)
    {
        _gusting = gusts > _gusts ? GustSeconds : Math.Max(0, _gusting - seconds);
        _gusts = gusts;
    }

    /// <summary>The meter in the hand, <paramref name="seconds"/> after the last frame, in the wind
    /// <paramref name="wind"/>: its number settles on it, fluttering, and its hint fades.</summary>
    public void Read(double seconds, WindNow wind)
    {
        _hint = Math.Max(0, _hint - seconds);
        Gusting = wind.Coming || _gusting > 0;
        Seconds += seconds;
        var flutter = 1 + 0.08 * Math.Sin(Seconds * 1.9) + 0.05 * Math.Sin(Seconds * 5.3 + 1);
        var aim = (Gusting ? wind.Gust : wind.Steady) * flutter;
        Shown = _first ? aim : Shown + (aim - Shown) * Math.Min(1, seconds * Settle);
        _first = false;
        _sum += Shown * seconds;
        Strongest = Math.Max(Strongest, Shown);
    }

    /// <summary>What the segment screen shows: blank while it's off, the screen's hint as it's turned
    /// to, or its figure, the air's to a tenth of a degree as a pocket meter reads it
    /// (gear.wind-meter-readings) and the chill's whole. A segment screen's decimal mark is its point,
    /// in any language.</summary>
    public string Figures(double air, double chill)
    {
        if (!On)
        {
            return " ";
        }
        if (_hint > 0 && Hints.TryGetValue(Screen, out var hint))
        {
            return hint;
        }
        return Screen switch
        {
            MeterScreen.Max => Whole(Strongest),
            MeterScreen.Average => Whole(Average),
            MeterScreen.Air => DeviceReadouts.Figures(Language.English, air, 1),
            MeterScreen.Chill => DeviceReadouts.Figures(Language.English, chill, 0),
            _ => Whole(Shown),
        };
    }

    /// <summary>A press of ◄, ► or ◐: ◐ switches a meter that's off on; ◄ and ► step through the
    /// screens of one that's on. Whether the light comes on with it.</summary>
    public bool Press(string name)
    {
        if (name == "power")
        {
            if (!On)
            {
                TakeOut();
            }
            return true;
        }
        if (!On)
        {
            return false;
        }
        var count = Enum.GetValues<MeterScreen>().Length;
        TurnTo((MeterScreen)((((int)Screen + (name == "right" ? 1 : -1)) % count + count) % count));
        return true;
    }

    /// <summary>◐ held: the screen goes blank and its light out.</summary>
    public void SwitchOff() => On = false;

    private void TurnTo(MeterScreen screen)
    {
        Screen = screen;
        _hint = Hints.ContainsKey(screen) ? HintSeconds : 0;
    }

    private static string Whole(double value) => ((int)DeviceReadouts.Round(value)).ToString(System.Globalization.CultureInfo.InvariantCulture);
}

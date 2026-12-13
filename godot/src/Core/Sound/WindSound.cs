using System;
using System.Collections.Generic;

namespace Everest.Core.Sound;

/// <summary>
/// The wind (#371), from real recordings, all round the player: the wind over the glacier in any
/// weather, a breath of it on a clear night and a roar in a gale; a snowstorm's wind over it as the
/// wind rises; the wind whistling over the ridges in the hardest of it; and gusts, that come and go
/// in a wind, and one that's on its way to jolt the climbers, heard before it hits (#197). The harder
/// it blows, the higher it hisses. Sat in a tent, its walls take the most of it, and its hiss.
/// </summary>
public sealed class WindSound(IPlayer player, SeededRandom random)
{
    /// <summary>A bed of the wind: its loop; from how hard a wind it's heard and how hard one it's
    /// at its loudest in, 0 to 1; how loud it is then; and how much of that it keeps in a calm.</summary>
    private readonly record struct Bed(LoopKind Kind, double From, double Full, double Gain, double Calm);

    private static readonly Bed[] Beds =
    [
        new(LoopKind.Wind, 0, 0.75, 0.5, 0.15),
        new(LoopKind.Storm, 0.35, 0.9, 0.7, 0),
        new(LoopKind.Whistle, 0.5, 1, 0.3, 0),
    ];

    /// <summary>How bright the wind is in a calm and in a gale, in Hz.</summary>
    private const double BrightCalm = 1400;
    private const double BrightGale = 9000;
    /// <summary>How much of the wind a tent's walls let through, sat in it: of its loudness and of
    /// its brightness.</summary>
    private const double WallsGain = 0.45;
    private const double WallsCutoff = 0.15;
    /// <summary>How fast the beds follow the wind, in seconds.</summary>
    private const double Smoothing = 0.8;

    /// <summary>The gusts: how hard one on its way blows when it's first heard; how many of the
    /// wind's own come a minute, for each tenth it blows harder than <see cref="GustsFrom"/>; how
    /// loud one is, in a calm and in a gale; and how far to a side it may come from.</summary>
    private const double GustHeard = 0.15;
    private const double GustsPerMinute = 0.5;
    private const double GustsFrom = 0.3;
    private const double GustCalm = 0.25;
    private const double GustGale = 0.7;
    private const double GustSide = 0.6;

    private readonly Dictionary<LoopKind, ILoop> _loops = [];
    private double _blew;

    /// <summary>The wind <paramref name="seconds"/> after the last frame, in the air as it is now.</summary>
    public void Blow(double seconds, AirHeard air)
    {
        var wind = Unit(air.Wind);
        var walls = Unit(air.Inside);
        var muffled = 1 - (1 - WallsGain) * walls;
        var cutoff = (BrightCalm + (BrightGale - BrightCalm) * wind) * (1 - (1 - WallsCutoff) * walls);
        foreach (var bed in Beds)
        {
            var share = Ramp(bed.From, bed.Full, wind);
            var gain = bed.Gain * (bed.Calm + (1 - bed.Calm) * share) * muffled;
            BedLoop(bed.Kind, gain)?.Set(gain, cutoff, 0, Smoothing);
        }
        var blowing = Unit(air.Blowing);
        var coming = blowing >= GustHeard && _blew < GustHeard;
        _blew = blowing;
        var often = GustsPerMinute * Math.Max(wind - GustsFrom, 0) * 10 / 60;
        if (coming || random.Chance(often * Math.Max(seconds, 0)))
        {
            var loud = coming ? 1 : wind;
            var gain = (GustCalm + (GustGale - GustCalm) * loud) * muffled;
            var pan = (2 * random.Fraction() - 1) * GustSide;
            var rate = 0.9 + 0.2 * random.Fraction();
            player.Play(TakeKind.Gust, new Mix(gain, pan, cutoff, rate, 0));
        }
    }

    /// <summary>A bed's loop, started once it's first heard; none before.</summary>
    private ILoop? BedLoop(LoopKind kind, double gain)
    {
        if (_loops.TryGetValue(kind, out var playing))
        {
            return playing;
        }
        if (gain <= 0)
        {
            return null;
        }
        var started = player.Loop(kind, true);
        if (started is not null)
        {
            _loops[kind] = started;
        }
        return started;
    }

    /// <summary>0 below <paramref name="from"/>, 1 above <paramref name="full"/>, and smoothly between.</summary>
    private static double Ramp(double from, double full, double value)
    {
        var share = Unit((value - from) / Math.Max(full - from, 1e-6));
        return share * share * (3 - 2 * share);
    }

    private static double Unit(double value) => Math.Min(Math.Max(value, 0), 1);
}

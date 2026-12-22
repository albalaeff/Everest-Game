using System;
using System.Collections.Generic;
using Everest.Core.Camps;
using Everest.Core.Climbers;

namespace Everest.Core.Sound;

/// <summary>
/// The camps (#371), from real recordings: a tent's nylon shaking and snapping in the wind, the
/// harder it blows the louder, heard from outside as the player comes up to a tent, from where it
/// stands, and all round them sat in one; and the gas stove's roar beside them while it melts snow
/// or cooks. Asleep, they hear the tent on, a little quieter.
/// </summary>
public sealed class CampSounds(IPlayer player)
{
    /// <summary>How far a tent's cloth is heard, how near it's as loud as sat in it, and how far the
    /// snow takes a third of its brightness; see <see cref="Earshot"/>.</summary>
    private const double Range = 40;
    private static readonly Earshot Cloth = new(Range, 1.5, 10);
    /// <summary>How loud the cloth is in a calm and in a gale, sat in the tent; how much of it is
    /// heard asleep.</summary>
    private const double FlapCalm = 0.03;
    private const double FlapGale = 0.55;
    private const double FlapAsleep = 0.6;
    /// <summary>How loud the stove roars sat beside it, how bright, and to which side.</summary>
    private const double StoveGain = 0.6;
    private const double StoveCutoff = 12000;
    private const double StovePan = 0.3;
    /// <summary>How fast they follow the wind, a tent and the stove, in seconds.</summary>
    private const double Smoothing = 0.4;

    private readonly Dictionary<LoopKind, ILoop> _loops = [];

    /// <summary>One source for fluttering fabric, above the nearest tent's stake. Search in
    /// squared metres and pan the sound from the camera, just as for Pemba's steps.</summary>
    public static TentHeard? Nearest(CampSite? site, Spot eye, Spot right)
    {
        if (site is null) return null;
        const double fabricHeight = 0.8;
        var best = Range * Range;
        var side = 0.0;
        void Consider(V3 at)
        {
            var x = at.X - eye.X;
            var y = at.Y + fabricHeight - eye.Y;
            var z = at.Z - eye.Z;
            var squared = x * x + y * y + z * z;
            if (squared >= best) return;
            best = squared;
            side = x * right.X + y * right.Y + z * right.Z;
        }
        for (var i = 0; i < site.Tents.Count; i++) Consider(site.Tents[i].At);
        for (var i = 0; i < site.Far.Count; i++) Consider(site.Far[i].At);
        if (site.Dome is { } dome) Consider(dome.At);
        if (best >= Range * Range) return null;
        var distance = Math.Sqrt(best);
        return new TentHeard(distance, distance < 1e-3 ? 0 : side / distance);
    }

    /// <summary>The camp's sounds as the air is now.</summary>
    public void Listen(AirHeard air)
    {
        var inside = Math.Min(Math.Max(air.Inside, 0), 1);
        var wind = Math.Min(Math.Max(air.Wind, 0), 1);
        var near = air.Tent is { } tent ? Cloth.Reach(new Heard(false, tent.Distance, tent.Pan)) : null;
        var nearness = near?.Gain ?? 0;
        // Sat in it, the tent is all round, bright; outside, it's where it stands.
        var inTent = inside >= nearness;
        var flap = (FlapCalm + (FlapGale - FlapCalm) * wind) * Math.Max(inside, nearness);
        StartedLoop(LoopKind.Tent, flap)?.Set(
            flap * (air.Asleep ? FlapAsleep : 1),
            inTent ? 18000 : (near?.Cutoff ?? 18000),
            inTent ? 0 : (near?.Pan ?? 0) * (1 - inside),
            Smoothing);
        var roar = air.Stove ? StoveGain * inside : 0;
        StartedLoop(LoopKind.Stove, roar)?.Set(roar, StoveCutoff, StovePan, Smoothing);
    }

    /// <summary>A loop, started once it's first heard; none before.</summary>
    private ILoop? StartedLoop(LoopKind kind, double gain)
    {
        if (_loops.TryGetValue(kind, out var playing))
        {
            return playing;
        }
        if (gain <= 0)
        {
            return null;
        }
        var started = player.Loop(kind, false);
        if (started is not null)
        {
            _loops[kind] = started;
        }
        return started;
    }
}

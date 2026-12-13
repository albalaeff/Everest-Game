using System;
using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>
/// The tent the player is at, as the picture keeps it frame to frame (#454, today's
/// <c>IcefallScene.lightTents</c>, #314): the eyes shutting while they nap or sleep and opening
/// after; the lantern lit while it's dark enough for it and they're awake; and what the tent's
/// inside shows of the climb (<see cref="KitState"/>): the stove burning for melting snow or
/// cooking and the steam off the pot as the chore goes on, the boots left in the vestibule once
/// they're in, the meals and canisters the camp has (two canisters while there's more than half
/// the gas they came in to, one after, none once it's gone).
/// </summary>
public sealed class TentWatch
{
    /// <summary>How dark it is, as the headlamps' share, before the lantern is lit.</summary>
    public const double LanternFrom = 0.3;
    /// <summary>How quickly the eyes shut and open, a second.</summary>
    public const double Eyelids = 1.6;
    /// <summary>The meals shown where the camp's aren't counted.</summary>
    public const int MealsUncounted = 4;

    private double? _gasAtFirst;

    /// <summary>How far the eyes are shut, 0 open to 1 asleep.</summary>
    public double Shut { get; private set; }

    /// <summary>What the inside showed last.</summary>
    public KitState Kit { get; private set; } = KitState.Before;

    /// <summary>A frame, <paramref name="seconds"/> after the last: the tent the core has the
    /// player in (none: they're out), the way through the door as it has them, and how dark it is,
    /// as the headlamps' share (<see cref="TentLight.Lamps"/>).</summary>
    public KitState Watch(double seconds, InTent? inTent, Passing? passing, double lamps)
    {
        var asleep = inTent?.Chore is "nap" or "sleep";
        Shut += ((asleep ? 1 : 0) - Shut) * Math.Min(seconds * Eyelids, 1);
        var lantern = lamps >= LanternFrom && Shut < 0.5;
        var home = (passing?.Inside ?? 0) > 0.5;
        if (inTent is null)
        {
            _gasAtFirst = null;
            Kit = Kit with { Burning = false, Steam = 0, Home = home, Lit = lantern };
        }
        else
        {
            var burning = inTent.Chore is "melt" or "cook";
            _gasAtFirst ??= inTent.Gas;
            var half = (_gasAtFirst ?? 0) / 2;
            var gas = inTent.Gas;
            Kit = new KitState(
                burning,
                burning ? 0.5 + 0.5 * inTent.Progress : 0,
                home,
                inTent.Meals ?? MealsUncounted,
                gas is null ? 2 : gas <= 0 ? 0 : gas > half ? 2 : 1,
                lantern);
        }
        return Kit;
    }
}

/// <summary>
/// The light of a camp's tents (#454, today's <c>DayLight</c> and <c>SceneLight.shelter</c>): how
/// dark it is for lamps and lanterns, what comes through a gold fly onto what's inside it by day,
/// and how far the eyes open to the dimmer light inside.
/// </summary>
public static class TentLight
{
    /// <summary>The colour the gold fly passes, of the light through it.</summary>
    public static readonly V3 ThroughFly = new(1, 0.76, 0.36);
    /// <summary>The lantern's light through a fly at night, warm, as bright as it glows.</summary>
    public static readonly V3 Glow = new V3(1, 0.76, 0.42) * 2.6;
    /// <summary>The lantern's own light on what's near it, lit, as today's game has it.</summary>
    public static readonly V3 Lantern = new V3(1, 0.84, 0.6) * 0.55;

    /// <summary>How bright a headlamp or a lantern shows, 0 by day to 1 at night, by how high the
    /// sun is (today's <c>DayLight.lamps</c>: on until −0.05, off by 0.1).</summary>
    public static double Lamps(double sun) => 1 - Smooth(-0.05, 0.1, sun);

    /// <summary>How much daylight there is, 0 at night to 1 by day (today's <c>DayLight.daylight</c>).</summary>
    public static double Daylight(double sun) => Smooth(-0.12, 0.12, sun);

    /// <summary>What comes through the fly onto what's inside the tent, from all round above: the
    /// sun's light and the sky's, through the gold cloth.</summary>
    public static V3 Shelter(V3 sun, V3 sky, double sunUp)
    {
        var up = Math.Max(sunUp, 0);
        var light = sun * (0.2 + 0.25 * up) + sky * 0.5;
        return new V3(light.X * ThroughFly.X, light.Y * ThroughFly.Y, light.Z * ThroughFly.Z);
    }

    /// <summary>How far the eyes open to the dimmer light inside: the exposure's multiplier,
    /// <paramref name="inside"/> 0 at the door to 1 in, by <paramref name="daylight"/>, and none
    /// with the eyes <paramref name="shut"/>.</summary>
    public static double Adapted(double inside, double daylight, double shut) =>
        (1 + 1.9 * inside * daylight) * (1 - Math.Clamp(shut, 0, 1));

    private static double Smooth(double from, double to, double value)
    {
        var share = Math.Clamp((value - from) / (to - from), 0, 1);
        return share * share * (3 - 2 * share);
    }
}

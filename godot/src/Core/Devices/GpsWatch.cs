using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;

namespace Everest.Core.Devices;

/// <summary>The route a GPS watch has loaded: its real length in metres, from where it leaves its first
/// camp to where it reaches its last, each as far along the ground as the game draws it; the altitudes
/// of its foot and its top; and its parts, each a stretch of that ground.</summary>
public sealed record GpsRoute(double Length, double From, double To, double Foot, double Top, IReadOnlyList<PartData> Parts)
{
    /// <summary>The route of a section: from its first camp to its last.</summary>
    public static GpsRoute Of(Section route) => new(
        route.Length,
        route.Camps.Count > 0 ? route.Camps[0].To : 0,
        route.Destination.From,
        route.Camps.Count > 0 ? route.Camps[0].Altitude : 0,
        route.Destination.Altitude,
        route.Parts);
}

/// <summary>Where the watch's wearer is: how far along the drawn ground, their altitude, whether the
/// watch sees the sky, the mountain's seconds since they set off and since the start day's midnight.</summary>
public readonly record struct GpsPlace(double Along, double Altitude, bool Sky, double Elapsed, double ClockSeconds);

/// <summary>What the watch shows: whether it has a fix; the share of the route done; the metres done
/// and left along it, and climbed and left to climb; the rate of climb so far, in metres an hour; the
/// projected arrival at the top, in seconds since the start day's midnight; and the part it's on. The rate
/// and the arrival are null until there's enough of a track to tell.</summary>
public sealed record GpsFix(
    bool Fix,
    double Share,
    double Done,
    double Left,
    double Climbed,
    double ToClimb,
    double? Rate,
    double? Arrival,
    string Part);

/// <summary>
/// A GPS watch on the wrist (#486, today's <c>GpsWatch</c>, #260), as climbers wear on Everest
/// (gear.watch-altimeter): where its wearer is on the route it has loaded, how far and how high
/// they've come and have left, how fast they climb, and when they'd be at the top at the pace so far,
/// which tells them whether they'll be out of the Icefall before the sun is on it. It needs a clear
/// view of the sky (gear.gps-limits): with none, it has no fix. It keeps nothing.
/// </summary>
public sealed class GpsWatch
{
    /// <summary>The mountain's seconds of track, and the metres of route, before the watch gives a
    /// pace: the screen's own patience, not the mountain's.</summary>
    private const double EnoughSeconds = 300;
    private const double EnoughMetres = 20;
    private const double SecondsAnHour = 3600;

    private readonly GpsRoute _route;

    public GpsWatch(GpsRoute route)
    {
        if (!(route.Length > 0 && route.To > route.From && route.Parts.Count > 0))
        {
            throw new ArgumentException("A GPS watch needs a route with a length and its parts", nameof(route));
        }
        _route = route;
    }

    /// <summary>The watch's reading at a place.</summary>
    public GpsFix Reading(GpsPlace place)
    {
        var (length, from, to, foot, top) = (_route.Length, _route.From, _route.To, _route.Foot, _route.Top);
        // The way starts where the camp ends: a climber still among the tents has gone nowhere.
        var share = Math.Clamp((place.Along - from) / (to - from), 0, 1);
        var done = share * length;
        var left = length - done;
        var climbed = place.Altitude - foot;
        var tracked = place.Elapsed >= EnoughSeconds && done >= EnoughMetres && left > 0;
        return new GpsFix(
            place.Sky,
            share,
            done,
            left,
            climbed,
            Math.Max(0, top - place.Altitude),
            tracked ? climbed / place.Elapsed * SecondsAnHour : null,
            tracked ? place.ClockSeconds + left / (done / place.Elapsed) : null,
            PartAt(place.Along));
    }

    /// <summary>The part of the route a place along the ground is on: the last, past the top.</summary>
    private string PartAt(double along) => (_route.Parts.FirstOrDefault(part => along < part.To) ?? _route.Parts[^1]).Id;
}

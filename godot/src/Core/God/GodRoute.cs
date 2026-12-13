using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climb;
using Everest.Physics;

namespace Everest.Core.God;

/// <summary>A point of the route's profile: how far along the ground, and the real altitude there,
/// in metres.</summary>
public readonly record struct ProfilePoint(double Along, double Altitude);

/// <summary>
/// The route as the god mode's sheet draws it (#485): its profile from Base Camp to Camp 1, each
/// corner of the ground at its real altitude, as today's altimeter reads it (<see cref="SectionScale"/>),
/// so the crevasses show as the dips they are; the god mode's places sorted by kind and along the
/// ground; and each place's name in content/hud.json (<c>place.*</c>).
/// </summary>
public sealed class GodRoute
{
    public GodRoute(Terrain terrain, SectionAltitude altitude, IReadOnlyList<GodPlace> places)
    {
        var scale = new SectionScale(terrain, altitude);
        Profile = [.. terrain.Points.Zip(terrain.Alongs, (point, along) => new ProfilePoint(along, scale.AltitudeAt(new Point(point.X, point.Y))))];
        Length = terrain.Length;
        Places = [.. places.OrderBy(place => place.Kind).ThenBy(place => place.Along)];
    }

    /// <summary>The ground's corners, from Base Camp to Camp 1.</summary>
    public IReadOnlyList<ProfilePoint> Profile { get; }

    /// <summary>How long the ground is, in metres along it.</summary>
    public double Length { get; }

    /// <summary>The god mode's places, by kind, then along the ground.</summary>
    public IReadOnlyList<GodPlace> Places { get; }

    /// <summary>The lowest and the highest the profile reaches, in metres.</summary>
    public (double Low, double High) Altitudes => (Profile.Min(point => point.Altitude), Profile.Max(point => point.Altitude));

    /// <summary>The kinds that have places, in the order the sheet shows them.</summary>
    public IReadOnlyList<GodPlaceKind> Kinds => [.. Enum.GetValues<GodPlaceKind>().Where(kind => Places.Any(place => place.Kind == kind))];

    /// <summary>The places of <paramref name="kind"/>, along the ground.</summary>
    public IReadOnlyList<GodPlace> Of(GodPlaceKind kind) => [.. Places.Where(place => place.Kind == kind)];

    /// <summary>The real altitude <paramref name="along"/> metres along the ground, between the
    /// profile's corners.</summary>
    public double AltitudeAt(double along)
    {
        var points = Profile;
        if (along <= points[0].Along)
        {
            return points[0].Altitude;
        }
        for (var i = 1; i < points.Count; i++)
        {
            if (along <= points[i].Along)
            {
                var (from, to) = (points[i - 1], points[i]);
                var span = to.Along - from.Along;
                return span <= 0 ? to.Altitude : from.Altitude + (to.Altitude - from.Altitude) * (along - from.Along) / span;
            }
        }
        return points[^1].Altitude;
    }

    /// <summary>Which of <paramref name="places"/> to offer first for a climber
    /// <paramref name="along"/> the ground: the first at or ahead of them, or the last if all are behind;
    /// -1 if there are none.</summary>
    public static int Ahead(IReadOnlyList<GodPlace> places, double along)
    {
        if (places.Count == 0)
        {
            return -1;
        }
        for (var i = 0; i < places.Count; i++)
        {
            if (places[i].Along >= along - 0.5)
            {
                return i;
            }
        }
        return places.Count - 1;
    }

    /// <summary>The place nearest <paramref name="along"/> of <paramref name="places"/>, if one is within
    /// <paramref name="reach"/> metres of it.</summary>
    public static int Nearest(IReadOnlyList<GodPlace> places, double along, double reach)
    {
        var best = -1;
        var bestGap = reach;
        for (var i = 0; i < places.Count; i++)
        {
            var gap = Math.Abs(places[i].Along - along);
            if (gap <= bestGap)
            {
                (best, bestGap) = (i, gap);
            }
        }
        return best;
    }

    /// <summary>A place's name in content/hud.json, and the number after it: a second step of ice in
    /// one part of the route is the part's name and 2 (its name in the god mode is <c>part-2</c>).</summary>
    public static (string Key, int? Number) NameOf(GodPlace place)
    {
        if (place.Kind == GodPlaceKind.Face)
        {
            var dash = place.Name.LastIndexOf('-');
            if (dash > 0 && int.TryParse(place.Name[(dash + 1)..], out var number))
            {
                return ($"place.{place.Name[..dash]}", number);
            }
        }
        return ($"place.{place.Name}", null);
    }

    /// <summary>The time of day <paramref name="minutes"/> on from <paramref name="hours"/>, on the
    /// nearest step of that many minutes, round the clock.</summary>
    public static double Step(double hours, int minutes)
    {
        var step = Math.Abs(minutes) / 60.0;
        var on = minutes > 0 ? Math.Floor(hours / step + 1e-9) * step + step : Math.Ceiling(hours / step - 1e-9) * step - step;
        return (on % 24 + 24) % 24;
    }

    /// <summary>The time of day at <paramref name="share"/> of the day's band, on a step of
    /// <paramref name="minutes"/>, 24:00 read as 00:00.</summary>
    public static double OnBand(double share, int minutes)
    {
        var step = minutes / 60.0;
        var hours = Math.Round(Math.Clamp(share, 0, 1) * 24 / step) * step;
        return hours >= 24 ? 0 : hours;
    }
}

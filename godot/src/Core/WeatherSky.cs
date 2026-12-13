using System;
using Everest.Content;
using Everest.Simulation;

namespace Everest.Core;

/// <summary>
/// What a weather does to the sky over the Icefall (#450): how much of it the cloud closes, how
/// much light comes down through the cloud and how much of the sun, how low the cloud's base is,
/// and how far the eye sees through the air. <see cref="SkyLight"/> works the light out of it, and
/// the sky shader draws it.
///
/// A clear day is today's light as it is, with a few streaks of cirrus far overhead. A day of
/// strong wind is as clear, the cirrus streaming in the jet stream. Cloud is a grey deck with gaps,
/// its base round 6,700 m, on the summits; the sun's warmth under it, and so its light, a share of
/// a clear day's (hazards.sun-under-cloud). Snow brings the cloud down onto the glacier and lets no
/// sun through (hazards.sun-in-snow): the eye sees about as far as through moderate snow
/// (weather.moderate-snow-visibility). A storm is a blizzard: falling and blown snow, the eye in
/// the cloud and seeing a few hundred metres at most (weather.blizzard-visibility). Over unbroken
/// snow under an even grey sky, the light comes from everywhere at once and the snow, the horizon
/// and the cloud run into one glow (weather.whiteout).
/// </summary>
/// <param name="Weather">The weather this is the look of: the one turned to, once it's halfway.</param>
/// <param name="Cover">How much of the sky the cloud's deck closes, 0 to 1.</param>
/// <param name="Wisps">How thick the high cirrus is, 0 (none) to 1.</param>
/// <param name="Through">How much of the light falling on the deck comes down through it, spread
/// out, 0 to 1: the light the snow sends back up and the cloud sends down again isn't counted here
/// (<see cref="SkyLight"/> adds it).</param>
/// <param name="SunThrough">How much of the sun's own light comes straight through the deck where
/// it's cloud, 0 to 1: the sun a pale disc through thin cloud, none through thick.</param>
/// <param name="Dark">How dark and mottled the deck's underside is, 0 to 1: a storm's.</param>
/// <param name="Base">How high the deck's base is, in metres over Base Camp (the level's y = 0).</param>
/// <param name="Clearance">The fewest metres of clear air between the eyes and the cloud's base: a
/// low cloud keeps this far over the climber as they climb.</param>
/// <param name="Lying">How far the eyes are in the cloud or in falling snow, 0 to 1: the sky closes into the haze.</param>
/// <param name="Visibility">How far the eye sees through the air near the ground, in metres, where
/// a dark thing against the sky fades to a fiftieth of its contrast.</param>
/// <param name="Scale">How far across the deck's swirls of cloud repeat, in metres: wide on a high
/// deck, small and quick in the low cloud of a storm.</param>
/// <param name="Rising">How fast the cloud's base thins into clear air below it, in metres: the
/// mountains above the base fade into the cloud over about this height.</param>
public sealed record WeatherSky(
    HazardWeather Weather,
    double Cover,
    double Wisps,
    double Through,
    double SunThrough,
    double Dark,
    double Base,
    double Clearance,
    double Lying,
    double Visibility,
    double Scale,
    double Rising)
{
    /// <summary>A clear day's air, in metres seen: the haze Godot's picture has had since #393
    /// (fog 0.00018 a metre, so about 22 km), the far peaks a little blue.</summary>
    private const double ClearAir = 3.912 / 0.00018;

    /// <summary>How much of the deck covers the sky on a cloudy day: grey with gaps, the sun out
    /// through one now and then.</summary>
    private const double CloudCover = 0.85;

    /// <summary>The deck's base on a cloudy day, in metres over Base Camp: round 6,700 m, on the
    /// summits and the upper walls of the Cwm.</summary>
    private const double CloudBase = 1300;

    /// <summary>A cloud's base under which the eyes are near enough in it: only the glacier round
    /// them shows.</summary>
    private const double LowBase = 120;

    /// <summary>How much of the light falling on it each deck lets down through it, before the
    /// snow and the cloud light each other: altostratus, nimbostratus, a storm's.</summary>
    private const double CloudThrough = 0.4;
    private const double SnowThrough = 0.2;
    private const double StormThrough = 0.08;

    public static WeatherSky Of(HazardWeather weather, KnowledgeBase knowledge)
    {
        ArgumentNullException.ThrowIfNull(knowledge);
        var underCloud = knowledge.Number("hazards.sun-under-cloud");
        var inSnow = knowledge.Number("hazards.sun-in-snow");
        return weather switch
        {
            HazardWeather.Clear => new(weather, Cover: 0, Wisps: 0.25, Through: 1, SunThrough: 1, Dark: 0, Base: 4500, Clearance: 300, Lying: 0, Visibility: ClearAir, Scale: 8000, Rising: 300),
            HazardWeather.Wind => new(weather, Cover: 0, Wisps: 0.85, Through: 1, SunThrough: 1, Dark: 0, Base: 4500, Clearance: 300, Lying: 0, Visibility: ClearAir * 0.6, Scale: 8000, Rising: 300),
            // The sun's mean share under the deck, its gaps and the cloud together, as the warmth's.
            HazardWeather.Cloud => new(weather, Cover: CloudCover, Wisps: 0.1, Through: CloudThrough, SunThrough: SunThroughFor(underCloud, CloudCover), Dark: 0.2, Base: CloudBase, Clearance: 200, Lying: 0, Visibility: ClearAir * 0.4, Scale: 10000, Rising: 300),
            HazardWeather.Snow => new(weather, Cover: 1, Wisps: 0, Through: SnowThrough, SunThrough: SunThroughFor(inSnow, 1), Dark: 0.35, Base: LowBase, Clearance: 60, Lying: 0.4, Visibility: knowledge.Number("weather.moderate-snow-visibility"), Scale: 1500, Rising: 70),
            _ => new(weather, Cover: 1, Wisps: 0, Through: StormThrough, SunThrough: SunThroughFor(inSnow, 1), Dark: 0.6, Base: LowBase * 0.5, Clearance: 40, Lying: 1, Visibility: knowledge.Number("weather.blizzard-visibility"), Scale: 700, Rising: 40),
        };
    }

    /// <summary>The sky <paramref name="share"/> of the way from this weather's to
    /// <paramref name="to"/>, as it turns from one weather to the next: every amount between the
    /// two, and the air's haze as thick as each weather's mixed, so the far ridges go evenly.</summary>
    public WeatherSky Toward(WeatherSky to, double share)
    {
        ArgumentNullException.ThrowIfNull(to);
        ArgumentOutOfRangeException.ThrowIfLessThan(share, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(share, 1);
        if (share <= 0 || share >= 1)
        {
            return share <= 0 ? this : to;
        }
        double Mix(double a, double b) => a + (b - a) * share;
        return new WeatherSky(
            share >= 0.5 ? to.Weather : Weather,
            Mix(Cover, to.Cover),
            Mix(Wisps, to.Wisps),
            Mix(Through, to.Through),
            Mix(SunThrough, to.SunThrough),
            Mix(Dark, to.Dark),
            Mix(Base, to.Base),
            Mix(Clearance, to.Clearance),
            Mix(Lying, to.Lying),
            1 / Mix(1 / Visibility, 1 / to.Visibility),
            Mix(Scale, to.Scale),
            Mix(Rising, to.Rising));
    }

    /// <summary>The share of the air's light a metre of it takes away, for a haze in which the eye
    /// sees <see cref="Visibility"/> metres: Koschmieder's 3.912 over the distance, where a dark
    /// thing's contrast is down to 2 %.</summary>
    public double Extinction => 3.912 / Visibility;

    /// <summary>How much of the sun comes through the deck where it's cloud, for its mean share
    /// <paramref name="share"/> under a deck covering <paramref name="cover"/> of the sky.</summary>
    private static double SunThroughFor(double share, double cover) => Math.Clamp((share - (1 - cover)) / cover, 0, 1);
}

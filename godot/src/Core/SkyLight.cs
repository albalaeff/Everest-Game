using System;

namespace Everest.Core;

/// <summary>
/// The light of an hour in a weather (#450): a clear day's, as the light table has it, and what
/// the weather's cloud and air make of it. In Godot's terms, as the sky shader and the scene use
/// them: a light's colour times its energy, and the sky's light as the light a surface facing up
/// gets from it, the same units as the sun's on a surface it shines straight down on, over π.
///
/// The sun comes through the gaps in the deck and, dimmed, through its thin parts. The light that
/// falls on the deck comes down through it spread out and greyed, as a grey sky's light, a little
/// bluer than the sun's; and the snow sends most of it back up, which the deck's base sends most
/// of down again, so a grey sky over snow is far brighter than over dark ground (the light
/// between the two gives a white-out its glow, weather.whiteout). The snow's own light thrown
/// back up follows what falls on it. The eye adapts some of the way to the duller light by day; by
/// night there's nothing to adapt to, and a storm hides the moon and the stars.
/// </summary>
/// <param name="ClearSun">The sun's light on a clear day, or the moon's by night: as it lights the
/// deck's top and the sunlit edges of the cloud.</param>
/// <param name="SunShare">How much of the clear day's sun reaches the ground, on average.</param>
/// <param name="Sky">The sky's light, from all of it: the clear sky's in the gaps, the deck's under it.</param>
/// <param name="Deck">The deck's base, its light where it's even: what a grey sky shines with.</param>
/// <param name="Bounce">The snow's light, thrown back up.</param>
/// <param name="Haze">The colour the far peaks fade to through the air, and into the cloud.</param>
/// <param name="Extinction">How much of the light a metre of the air takes away (Godot's fog density).</param>
/// <param name="Exposure">The camera's exposure: the light table's, opened as the eye adapts.</param>
/// <param name="Saturation">How much of the colour a grey day leaves, 0 to 1.</param>
public sealed record SkyLight(
    Radiance ClearSun,
    double SunShare,
    Radiance Sky,
    Radiance Deck,
    Radiance Bounce,
    Radiance Haze,
    double Extinction,
    double Exposure,
    double Saturation)
{
    /// <summary>How much of the light on it the Icefall sends back up: snow and ice, with the
    /// valley's rock walls among them.</summary>
    private const double GroundAlbedo = 0.75;

    /// <summary>Of the light that doesn't come down through a deck, the share it sends back down
    /// from under it: the rest it takes in or lets out above.</summary>
    private const double DeckSendsBack = 0.8;

    /// <summary>A grey sky's light, as a share of each colour: a little bluer than the sun's.</summary>
    private static readonly Radiance GreySky = new(0.97, 0.99, 1.04);

    /// <summary>How much of a clear day's colour the light keeps under a closed deck.</summary>
    private const double GreyColour = 0.15;

    /// <summary>How far the eye adapts to a duller day: the exposure opens by the light's fall to
    /// this power, and at most this much.</summary>
    private const double Adapting = 0.55;
    private const double MostOpened = 2.4;

    public static SkyLight Of(LightTable.Hour hour, WeatherSky weather)
    {
        ArgumentNullException.ThrowIfNull(hour);
        ArgumentNullException.ThrowIfNull(weather);
        var sun = Radiance.Of(hour.LightColor);
        var clearSky = Radiance.Of(hour.Sky);
        // The light falling on a surface facing up, on the deck's top as on a clear day's ground.
        var up = Math.Max(hour.LightDirection[1], 0);
        var falling = sun * (up / Math.PI) + clearSky;
        var cover = weather.Cover;
        var share = 1 - cover * (1 - weather.SunThrough);
        // What comes down through the deck, with the light the snow and the deck send each other.
        var through = weather.Through / (1 - GroundAlbedo * (1 - weather.Through) * DeckSendsBack);
        var deck = falling.Greyer(1 - GreyColour) * GreySky * through;
        var sky = clearSky * (1 - cover) + deck * cover;
        var lit = sun * (share * up / Math.PI) + sky;
        // The snow sends back what falls on it: the light table's for a clear day, as much more or
        // less as the light on it, and greyer with the grey sky.
        var clearLit = falling.Luminance;
        var ratio = clearLit > 1e-9 ? lit.Luminance / clearLit : 1;
        var bounce = (Radiance.Of(hour.Bounce) * ratio).Toward(lit.Greyer(1 - GreyColour) * GroundAlbedo, cover * 0.6);
        var haze = Radiance.Of(hour.Fog).Toward(deck, Math.Max(cover, weather.Lying));
        // By day the eye opens to the duller light; by night there's nothing to open to.
        var day = Smooth(Math.Clamp((hour.Sun[1] + 0.1) / 0.25, 0, 1));
        var opened = Math.Min(Math.Pow(Math.Max(ratio, 1e-6), -Adapting), MostOpened);
        var exposure = hour.Exposure * (1 + (Math.Max(opened, 1) - 1) * day);
        return new SkyLight(sun, share, sky, deck, bounce, haze, weather.Extinction, exposure, 1 - 0.2 * cover);
    }

    /// <summary>The sun's light as it reaches the ground, on average.</summary>
    public Radiance Sun => ClearSun * SunShare;

    private static double Smooth(double share) => share * share * (3 - 2 * share);
}

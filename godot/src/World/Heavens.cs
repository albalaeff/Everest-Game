using System;
using System.Linq;
using System.Text.Json;
using Everest.Core;
using Everest.Core.Climbers;
using Everest.Core.Sky;
using Godot;

namespace Everest.World;

/// <summary>
/// The real sky over the Icefall (#525), for the sky shader to draw behind the day's light and
/// the weather's cloud: the stars as they are, from the Hipparcos catalogue to magnitude 7, where they
/// stand over Base Camp at the climb's date and hour, turning with the mountain's clock; the Milky
/// Way's glow from NASA's map of its faint stars; the planets, and the Moon at its phase. They are
/// drawn as bright as they are against the night's sky (<see cref="StarLight"/>): a star of the sixth
/// magnitude a faint point, Sirius and Jupiter bright, and the stars come out through twilight by the
/// sun's height, the brightest first.
///
/// The shader looks the stars up by their cell of the sky (<see cref="StarCells"/>), in the stars'
/// own frame (ICRS): each frame only the turn from the world to it changes, a global uniform, which
/// doesn't make Godot work the sky's light out again.
/// </summary>
public sealed class Heavens
{
    private const double Degree = Math.PI / 180;

    private readonly ShaderMaterial _sky;
    private readonly double _zeroMagnitude;
    private readonly double _milkyWay;
    private readonly double _nightZenith;

    public Heavens(ShaderMaterial sky, LightTable table)
    {
        _sky = sky;
        var darkest = StarLight.Faintest(-90);
        var stars = StarCatalogue.Read(FileAccess.GetFileAsBytes("res://sky/stars.bin"))
            .Where(star => star.Magnitude <= darkest)
            .ToArray();
        var cells = StarCells.Of(stars);
        var cellImage = Image.CreateFromData(StarCells.Width, StarCells.Side, false, Image.Format.Rgf, Bytes(cells.Cells));
        var listImage = Image.CreateFromData(StarCells.ListWidth, cells.ListHeight, false, Image.Format.Rgbaf, Bytes(cells.List));
        _sky.SetShaderParameter("star_cells", ImageTexture.CreateFromImage(cellImage));
        _sky.SetShaderParameter("star_list", ImageTexture.CreateFromImage(listImage));
        _sky.SetShaderParameter("milky_way", GD.Load<Texture2D>("res://sky/milky-way.jpg"));

        // The night's sky overhead, as the game draws it at midnight, is a dark high site's: the
        // measure the stars and the Milky Way are drawn in, whatever the hour's sky.
        _nightZenith = Luminance(table.At(0).Zenith);
        _zeroMagnitude = StarLight.ZeroMagnitude(_nightZenith);
        using var meta = JsonDocument.Parse(FileAccess.GetFileAsString("res://sky/sky.json"));
        var one = meta.RootElement.GetProperty("milkyWay").GetProperty("one").GetDouble();
        _milkyWay = StarLight.Radiance(one, _nightZenith);
        GD.Print($"Everest Godot: the night sky's {stars.Length} stars to V {darkest:0.0}, in {cells.Entries} cells' entries (the fullest {cells.Fullest})");
    }

    /// <summary>The sky at the moment last shown.</summary>
    public SkyView View { get; private set; } = null!;

    /// <summary>Shows the sky <paramref name="view"/> (<see cref="NightSky.At"/>), with the sun the
    /// sky's colours follow <paramref name="sunHeight"/> degrees up (its twilight, which the stars
    /// come out by) and its sky overhead drawn at <paramref name="zenith"/>.</summary>
    public void Show(SkyView view, double sunHeight, double[] zenith)
    {
        View = view;
        var toStars = view.WorldToStars;
        // The shader's mat3 takes a Basis's columns: these make it the turn's rows.
        RenderingServer.GlobalShaderParameterSet("sky_turn", new Basis(
            new Vector3((float)toStars.X.X, (float)toStars.Y.X, (float)toStars.Z.X),
            new Vector3((float)toStars.X.Y, (float)toStars.Y.Y, (float)toStars.Z.Y),
            new Vector3((float)toStars.X.Z, (float)toStars.Y.Z, (float)toStars.Z.Z)));

        // The Moon's light fills the sky: fewer stars, and the Milky Way fades (#527).
        var moonUp = RealLight.MoonShare(view.Moon.Magnitude, SkyCompass.Height(view.Moon.Way));
        var faintest = StarLight.Faintest(sunHeight) - RealLight.MoonDims * moonUp + Daylight.Look("faintest", 0f);
        _sky.SetShaderParameter("star_light", (float)(_zeroMagnitude * Daylight.Look("stars", 1f)));
        _sky.SetShaderParameter("star_fade", new Vector2((float)(faintest - StarLight.Fade), (float)faintest));
        // The Milky Way shows once the sky is dark, at the end of nautical twilight on.
        var dark = Smooth(-11, -16, sunHeight) * (1 - moonUp) * (1 - moonUp);
        _sky.SetShaderParameter("milky_light", (float)(_milkyWay * dark * Daylight.Look("milky_way", 1f)));

        _sky.SetShaderParameter("planets", view.Planets.Select(planet => Four(toStars.Of(planet.Way), planet.Magnitude)).ToArray());
        _sky.SetShaderParameter("planet_colours", view.Planets.Select(planet => Three(StarLight.AsSeen(planet.Colour, planet.Magnitude))).ToArray());

        var moon = view.Moon;
        var sky = StarLight.SkyBrightness(sunHeight);
        var face = StarLight.MoonFace(moon.Magnitude, moon.Radius, moon.Lit);
        var radiance = StarLight.MoonRadiance(face, sky, Luminance(zenith));
        // The Earth's light on the Moon's dark part, a thin crescent's ashen glow: the eye sees it far
        // fainter than the lit part, and not at all by day.
        var earthshine = Math.Min(radiance, StarLight.MoonAtMost) * StarLight.Earthshine * (1 - moon.Lit);
        _sky.SetShaderParameter("moon_way", Four(toStars.Of(moon.Way), moon.Radius));
        _sky.SetShaderParameter("moon_sun", Four(toStars.Of(moon.Sunward), radiance));
        _sky.SetShaderParameter("moon_most", (float)StarLight.MoonAtMost);
        _sky.SetShaderParameter("moon_earth", (float)earthshine);
    }

    private static double Smooth(double from, double to, double value)
    {
        var t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double Luminance(double[] rgb) => 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2];

    private static Vector4 Four(V3 way, double w) => new((float)way.X, (float)way.Y, (float)way.Z, (float)w);

    private static Vector3 Three(V3 way) => new((float)way.X, (float)way.Y, (float)way.Z);

    private static byte[] Bytes(float[] floats)
    {
        var bytes = new byte[floats.Length * sizeof(float)];
        Buffer.BlockCopy(floats, 0, bytes, 0, bytes.Length);
        return bytes;
    }
}

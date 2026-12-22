using System;
using System.Collections.Generic;
using Everest.Content;
using Everest.Core;
using Everest.Core.Sky;
using Everest.Simulation;
using Godot;

namespace Everest.World;

/// <summary>
/// The sky and the light by the mountain's clock (#393), as today's game lights a clear day at
/// 5,400 m (`level/light.json`): the sun, or the moon at night, where the game has it and as
/// bright, casting shadows; the sky in the game's colours by the hour, overhead, at the horizon and
/// the snow's light below it, which also lights what the sun doesn't (`shaders/sky.gdshader`); the
/// haze that blues the far peaks; and the headlamp when it's dark.
///
/// And by the weather (#450): the scene's one weather, which the snow in the air reads here too,
/// turning from one to the next over a few seconds. The cloud closes the sky as the weather has it
/// (<see cref="WeatherSky"/>), and the light is worked out from the clear day's
/// (<see cref="SkyLight"/>): the sun dimmed, softened or gone, the sky's light greyer, the haze
/// thicker, the peaks above the cloud's base faded into it, the exposure opened as an eye adapts.
/// The deck drifts with the wind over the summits, and as it goes over the sun the sun's light
/// comes and goes, read from the same cloud the sky shader draws. Until the game's own weather
/// comes over (#399), EVEREST_WEATHER picks it (clear, cloud, snow, wind or storm; clear when it
/// isn't set), and keys 1 to 5 change it in the walk.
///
/// Behind it all the real sky (#525, <see cref="Heavens"/>): the stars, the Milky Way, the planets
/// and the Moon where they are over Base Camp at the climb's <see cref="Date"/> and hour; and the
/// light comes from where the real sun and Moon are (#527, <see cref="RealLight"/>), in the table's
/// colours by the sun's height.
/// </summary>
public sealed partial class Daylight : Node3D
{
    /// <summary>Today's exposure is for its own tone curve; this brings it to Godot's AgX.</summary>
    public const float ExposureScale = 1.0f;

    /// <summary>How long the sky takes to turn from one weather to the next, in seconds.</summary>
    public const double Change = 4;

    /// <summary>The cloud's square of noise, texels a side, and its seed.</summary>
    private const int NoiseSize = 256;
    private const int NoiseSeed = 450;

    /// <summary>The sun's width, in degrees, and its widest through thin cloud, which spreads its
    /// light round it and softens the shadows.</summary>
    private const float SunWidth = 0.53f;
    private const float WidestSun = 6f;

    /// <summary>The cirrus: how high over the eyes, round 10 km up, and how far its streaks repeat,
    /// in metres.</summary>
    private const double WispsHeight = 4500;
    private const double WispsScale = 9000;

    /// <summary>How fast the deck drifts, a share of the wind over the summits: lower down, slower.</summary>
    private const double DeckWind = 0.6;

    /// <summary>How long the sun's light takes to follow the cloud going over it, in seconds.</summary>
    private const double SunFollows = 0.2;

    private LightTable _table = null!;
    private ShaderMaterial _sky = null!;
    private IcefallWind _wind = null!;
    private CloudNoise _noise = null!;
    private readonly Dictionary<HazardWeather, WeatherSky> _looks = [];
    private WeatherSky _look = null!;
    private SkyLight _light = null!;
    private float _sunEnergy;
    private double _sunShare = 1;
    private Vector2 _deckDrift;
    private Vector2 _wispsDrift;
    private double _eyes = 1;
    private bool _lit;

    public DirectionalLight3D Sun { get; private set; } = null!;

    public Godot.Environment Air { get; private set; } = null!;

    public double Hour { get; private set; }

    /// <summary>The mountain's date, for the night sky (<see cref="Heavens"/>): the Icefall's, 20 April
    /// 2026, until the climb sets its own day; the sky changes with it at the next <see cref="SetHour"/>.</summary>
    public DateOnly Date { get; set; } = new(2026, 4, 20);

    /// <summary>The real sky behind the day's light (#525): the stars, the Milky Way, the planets and the Moon.</summary>
    public Heavens Heavens { get; private set; } = null!;

    /// <summary>The light of the hour as it's drawn: the table's colours by the real sun's height,
    /// from the real sun or Moon (<see cref="RealLight"/>).</summary>
    public LightTable.Hour Light { get; private set; } = null!;

    /// <summary>True when it's dark enough for the headlamp.</summary>
    public bool Dark { get; private set; }

    /// <summary>How much of the light the player's eyes let in, a multiplier of the exposure (#454,
    /// today's scene light's <c>adapted * (1 - shut)</c>): more inside a tent as they open to its dim
    /// light, none with the lids shut asleep; 1 outside.</summary>
    public double Eyes
    {
        get => _eyes;
        set
        {
            if (value == _eyes)
            {
                return;
            }
            _eyes = value;
            Expose();
        }
    }

    /// <summary>The sky turning from one weather to the next, as the core's weather will hand it
    /// over (<see cref="ITurningSky"/>): steady once its share is 1.</summary>
    public SkyTurn Turn { get; private set; } = new(HazardWeather.Clear, HazardWeather.Clear, 1);

    internal IcefallWind Wind => _wind;

    public void Build(LightTable table, Graphics graphics)
    {
        _table = table;
        var knowledge = new KnowledgeBase(KnowledgeFiles.All);
        _wind = new IcefallWind(knowledge);
        foreach (var weather in Enum.GetValues<HazardWeather>())
        {
            _looks[weather] = WeatherSky.Of(weather, knowledge);
        }
        var weatherNow = StartingWeather();
        Turn = new SkyTurn(weatherNow, weatherNow, 1);
        _noise = new CloudNoise(NoiseSize, NoiseSeed);
        var image = Image.CreateFromData(NoiseSize, NoiseSize, false, Image.Format.Rgba8, _noise.Rgba8());
        image.GenerateMipmaps();
        _sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
        _sky.SetShaderParameter("cloud_noise", ImageTexture.CreateFromImage(image));
        Heavens = new Heavens(_sky, table);
        Air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Godot.Sky { SkyMaterial = _sky, RadianceSize = Godot.Sky.RadianceSizeEnum.Size256 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Look("tonemap", 3f) switch
            {
                1f => Godot.Environment.ToneMapper.Reinhardt,
                2f => Godot.Environment.ToneMapper.Filmic,
                4f => Godot.Environment.ToneMapper.Aces,
                _ => Godot.Environment.ToneMapper.Agx,
            },
            GlowIntensity = 0.35f,
            GlowBloom = 0.03f,
            GlowHdrThreshold = 1.4f,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Exponential,
            FogDensity = 0.00018f,
            FogAerialPerspective = 0.85f,
            FogSkyAffect = 0f,
            // The fog's glow toward the sun stays off: with it on, Godot works the sky's light out
            // again whenever the sun's light changes, as it does each frame under drifting cloud.
            FogSunScatter = 0f,
            AdjustmentEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = Air });
        Sun = new DirectionalLight3D
        {
            DirectionalShadowBlendSplits = true,
            LightAngularDistance = SunWidth,
            // With a 2048 map the snow seen at a slant striped with the sun's own shadow (shadow
            // acne): the depth bias grows with the map's texels (Draw), and the normal bias, 1.2
            // before, is 3, which leaves no stripes and no gap under the ladders' shadows.
            ShadowNormalBias = Look("normal_bias", 3f),
            // The sky shader draws the sun from its own uniforms, not the scene's lights.
            SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
        };
        AddChild(Sun);
        Draw(graphics);
    }

    /// <summary>Draws the sun's shadows and the snow's glow as <paramref name="graphics"/> says, from
    /// now on: at the start, and whenever the player changes them in the settings. The shadows cost
    /// the graphics chip most of all (#398): their splits, reach, map and filter.</summary>
    public void Draw(Graphics graphics)
    {
        Air.GlowEnabled = graphics.Glow;
        Sun.ShadowEnabled = graphics.ShadowSplits > 0 && Look("shadows", 1f) > 0;
        Sun.DirectionalShadowMode = graphics.ShadowSplits switch
        {
            1 => DirectionalLight3D.ShadowMode.Orthogonal,
            2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
            _ => DirectionalLight3D.ShadowMode.Parallel4Splits,
        };
        Sun.DirectionalShadowMaxDistance = (float)graphics.ShadowDistance;
        Sun.ShadowBias = Look("shadow_bias", (float)graphics.ShadowBias);
        RenderingServer.DirectionalShadowAtlasSetSize(graphics.ShadowSize, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)graphics.ShadowFilter);
    }

    private static Vector3 Vector(double[] rgb) => new((float)rgb[0], (float)rgb[1], (float)rgb[2]);

    private static Vector3 Vector(Radiance colour) => new((float)colour.R, (float)colour.G, (float)colour.B);

    /// <summary>A number of the look, from EVEREST_LOOK ("tonemap=3;exposure=1.2;shadows=0;prints=0"),
    /// for trying looks without building again; <paramref name="fallback"/> when it isn't set.</summary>
    internal static float Look(string name, float fallback)
    {
        foreach (var pair in (System.Environment.GetEnvironmentVariable("EVEREST_LOOK") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=');
            if (parts.Length == 2 && parts[0].Trim() == name && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }
        }
        return fallback;
    }

    /// <summary>Sets the mountain's clock: each frame as the climb runs it, or in a jump to another
    /// hour (the benchmark's places, the menu, the walk's and god mode's keys).</summary>
    public void SetHour(double hour)
    {
        var jump = HourJump.Between(Hour, hour) || !_lit;
        Hour = hour;
        _lit = true;
        Apply();
        if (!jump)
        {
            return;
        }
        // The sun's light as the cloud has it there, at once; and the sky's light worked out again in
        // the next frame. Godot spreads that over some eight frames (incremental), and finishes the
        // round it's in before it starts on a change: a picture or a few frames after a jump had the
        // hour before's sky lighting this one, Camp 1's dusk brown with the orange sun alone. A change
        // of the sky's mode has Godot make its light anew, all in the next frame.
        _sunShare = SunShare();
        Shine(0);
        var sky = Air.Sky;
        sky.ProcessMode = sky.ProcessMode == Godot.Sky.ProcessModeEnum.Incremental
            ? Godot.Sky.ProcessModeEnum.Automatic
            : Godot.Sky.ProcessModeEnum.Incremental;
    }

    /// <summary>Starts the sky turning to <paramref name="weather"/>, from the weather it's nearer now.</summary>
    public void TurnTo(HazardWeather weather)
    {
        if (weather == Turn.To)
        {
            return;
        }
        Turn = new SkyTurn(Turn.Share >= 0.5 ? Turn.To : Turn.From, weather, 0);
        Apply();
    }

    public override void _Process(double delta)
    {
        if (_light is null)
        {
            return;
        }
        var seconds = Math.Clamp(delta, 0, 0.1);
        if (Turn.Share < 1)
        {
            Turn = Turn with { Share = Math.Min(1, Turn.Share + seconds / Change) };
            Apply();
        }
        Drift(seconds);
        Shine(seconds);
    }

    /// <summary>The exposure of the hour's light, through the player's eyes.</summary>
    private void Expose()
    {
        if (_light is null)
        {
            return;
        }
        Air.TonemapExposure = (float)_light.Exposure * ExposureScale * Look("exposure", 1f) * (float)_eyes;
    }

    /// <summary>The light of the hour in the weather now: the sun, the sky and its cloud, the
    /// haze and the exposure. Godot works the sky's light out again after this, over a few frames.</summary>
    private void Apply()
    {
        var view = NightSky.At(Date, Hour);
        // The table's colours by the real sun's height, its light from the real sun or Moon (#527);
        // EVEREST_LOOK real_light=0 keeps the table's own sun and moonlight, to compare.
        var light = Look("real_light", 1f) > 0 ? RealLight.Of(_table, view) : _table.At(Hour);
        Light = light;
        _look = Looks(Turn);
        _light = SkyLight.Of(light, _look);
        var toward = new Vector3((float)light.LightDirection[0], (float)light.LightDirection[1], (float)light.LightDirection[2]).Normalized();
        // A directional light shines down its own −z.
        var up = Math.Abs(toward.Y) > 0.99f ? Vector3.Forward : Vector3.Up;
        Sun.GlobalBasis = Basis.LookingAt(-toward, up);
        var colour = Vector(light.LightColor);
        _sunEnergy = Math.Max(colour.X, Math.Max(colour.Y, colour.Z));
        Sun.LightColor = _sunEnergy > 0 ? new Color(colour.X / _sunEnergy, colour.Y / _sunEnergy, colour.Z / _sunEnergy) : Colors.Black;
        Expose();
        var fog = Vector(_light.Haze);
        var fogBright = Math.Max(fog.X, Math.Max(fog.Y, fog.Z));
        // Godot takes the fog's colour as sRGB, as a light's.
        Air.FogLightColor = fogBright > 0 ? new Color(fog.X / fogBright, fog.Y / fogBright, fog.Z / fogBright).LinearToSrgb() : Colors.Black;
        // Godot tints the haze with the sky's light behind it (aerial perspective), but its sky
        // light there comes out darker than the sky drawn: under a grey sky the far peaks stood out
        // dark against it. So the grey sky's haze is the haze's own colour, the sky's at the horizon.
        Air.FogAerialPerspective = (float)(0.85 * (1 - Math.Max(_look.Cover, _look.Lying)));
        Air.FogLightEnergy = fogBright;
        Air.FogDensity = (float)_light.Extinction;
        // The cloud's base: the peaks above it fade into the cloud over the height it thins in.
        Air.FogHeightDensity = (float)(-1 / _look.Rising);
        _sky.SetShaderParameter("zenith", Vector(light.Zenith));
        _sky.SetShaderParameter("horizon", Vector(light.Horizon));
        _sky.SetShaderParameter("bounce", Vector(_light.Bounce));
        _sky.SetShaderParameter("sky_light", Vector(_light.Sky));
        _sky.SetShaderParameter("disc", (float)light.Disc);
        // The stars come out by the height of the sun the sky's colours follow.
        Heavens.Show(view, Height(light.Sun), light.Zenith);
        // The Moon's glow in the air round it, as bright as its light (#527).
        _sky.SetShaderParameter("moon_glow", Look("real_light", 1f) > 0 && RealLight.ByMoon(light) ? 1f : 0f);
        // The sun's light as the scene has it: Godot takes a light's colour as sRGB.
        _sky.SetShaderParameter("sun_light", Linear(Sun.LightColor) * _sunEnergy);
        _sky.SetShaderParameter("sun_share", (float)_light.SunShare);
        _sky.SetShaderParameter("deck_light", Vector(_light.Deck));
        _sky.SetShaderParameter("haze", Vector(_light.Haze));
        _sky.SetShaderParameter("cover", (float)_look.Cover);
        _sky.SetShaderParameter("wisps", (float)_look.Wisps);
        _sky.SetShaderParameter("sun_through", (float)_look.SunThrough);
        _sky.SetShaderParameter("dark", (float)_look.Dark);
        _sky.SetShaderParameter("lying", (float)_look.Lying);
        var added = Math.Max(0, _light.Extinction - _looks[HazardWeather.Clear].Extinction);
        _sky.SetShaderParameter("murk", (float)added);
        Dark = light.Sun[1] < -0.04;
        // By moonlight the eye sees little colour: the night greyer than the day, as today's is; and
        // a grey day greyer than a clear one.
        var day = Math.Clamp((light.Sun[1] + 0.1) / 0.15, 0, 1);
        Air.AdjustmentSaturation = (float)((0.55 + 0.45 * day * day * (3 - 2 * day)) * _light.Saturation);
        RenderingServer.GlobalShaderParameterSet("sun_direction", toward);
        // The light that has gone into the ice and comes back out of it, as today's game works it
        // out (GroundMaterial): from the sky, the snow's light thrown back and a quarter of the sun's.
        var glow = new Vector3(0.05f, 0.29f, 0.36f) * (Vector(_light.Sky) + Vector(_light.Bounce) + Vector(_light.Sun) * 0.25f) * 0.22f;
        RenderingServer.GlobalShaderParameterSet("ice_glow", glow);
    }

    /// <summary>Moves the deck and the cirrus with the wind over the summits, which blows out of the
    /// west, up the valley: toward the world's −z.</summary>
    private void Drift(double seconds)
    {
        var aloft = Mix(_wind.OverTheSummits(Turn.From), _wind.OverTheSummits(Turn.To), Turn.Share) / 3.6;
        // A feature of the cloud at a point of the noise is where its distance less the drift is:
        // as the drift grows along z, it goes toward −z.
        _deckDrift = Wrapped(_deckDrift + new Vector2(0, (float)(aloft * DeckWind * seconds / _look.Scale)));
        // The cirrus's drift runs down its streaks, which lie along the jet stream.
        _wispsDrift = Wrapped(_wispsDrift + new Vector2((float)(aloft * seconds / WispsScale), 0));
    }

    /// <summary>Each frame: the cloud's base over the eyes, and the sun's light as the deck goes over it.</summary>
    private void Shine(double seconds)
    {
        var eye = GetViewport()?.GetCamera3D()?.GlobalPosition.Y ?? 0;
        // A low cloud keeps its clearance over the climber as they climb into it.
        var baseHeight = Math.Max(_look.Base, eye + _look.Clearance);
        Air.FogHeight = (float)baseHeight;
        var deckHeight = baseHeight - eye;
        RenderingServer.GlobalShaderParameterSet("sky_deck", new Vector4((float)deckHeight, (float)_look.Scale, _deckDrift.X, _deckDrift.Y));
        RenderingServer.GlobalShaderParameterSet("sky_wisps", new Vector4((float)WispsHeight, (float)WispsScale, _wispsDrift.X, 0));
        var deck = DeckAtSun();
        _sunShare += (1 - deck * (1 - _look.SunThrough) - _sunShare) * Math.Min(1, seconds / SunFollows);
        var energy = (float)(_sunEnergy * _sunShare);
        // With no sun to speak of, none at all: its shadows cost the most of anything drawn.
        Sun.Visible = energy > 0.002f;
        Sun.LightEnergy = energy;
        Sun.LightAngularDistance = SunWidth + (WidestSun - SunWidth) * (float)deck;
    }

    /// <summary>How much of the sun comes through the deck where it is now.</summary>
    private double SunShare() => 1 - DeckAtSun() * (1 - _look.SunThrough);

    /// <summary>How thick the deck is where the sun is, as the sky shader reads it there.</summary>
    private double DeckAtSun()
    {
        var eye = GetViewport()?.GetCamera3D()?.GlobalPosition.Y ?? 0;
        var deckHeight = Math.Max(_look.Base, eye + _look.Clearance) - eye;
        var sun = Sun.GlobalBasis.Z.Normalized();
        var rise = Math.Max(sun.Y, 0.03);
        var u = sun.X * deckHeight / rise / _look.Scale + _deckDrift.X;
        var v = sun.Z * deckHeight / rise / _look.Scale + _deckDrift.Y;
        return _noise.Deck(u, v, _look.Cover);
    }

    /// <summary>The sky's look as it turns from one weather to the next.</summary>
    private WeatherSky Looks(SkyTurn turn) => _looks[turn.From].Toward(_looks[turn.To], turn.Share);

    private static Vector2 Wrapped(Vector2 drift) => new(Mathf.PosMod(drift.X, 1f), Mathf.PosMod(drift.Y, 1f));

    private static HazardWeather StartingWeather()
    {
        var name = System.Environment.GetEnvironmentVariable("EVEREST_WEATHER");
        if (string.IsNullOrWhiteSpace(name))
        {
            return HazardWeather.Clear;
        }
        if (Enum.TryParse<HazardWeather>(name.Trim(), ignoreCase: true, out var weather) && Enum.IsDefined(weather))
        {
            return weather;
        }
        GD.PushWarning($"EVEREST_WEATHER: no weather is called {name} (clear, cloud, snow, wind or storm); clear it is");
        return HazardWeather.Clear;
    }

    /// <summary>How high a way points, in degrees over the horizon.</summary>
    private static double Height(double[] way) =>
        Math.Asin(Math.Clamp(way[1] / Math.Sqrt(way[0] * way[0] + way[1] * way[1] + way[2] * way[2]), -1, 1)) * 180 / Math.PI;

    private static Vector3 Linear(Color colour)
    {
        var linear = colour.SrgbToLinear();
        return new Vector3(linear.R, linear.G, linear.B);
    }

    private static double Mix(double from, double to, double share) => from + (to - from) * share;
}

using System;
using Everest.Core;
using Godot;

namespace Everest.World;

/// <summary>
/// The sky and the light by the mountain's clock (#393), as today's game lights a clear day at
/// 5,400 m (`level/light.json`): the sun, or the moon at night, where the game has it and as
/// bright, casting shadows; the sky in the game's colours by the hour, overhead, at the horizon and
/// the snow's light below it, which also lights what the sun doesn't (`shaders/sky.gdshader`); the
/// haze that blues the far peaks; and the headlamp when it's dark.
/// </summary>
public sealed partial class Daylight : Node3D
{
    /// <summary>Today's exposure is for its own tone curve; this brings it to Godot's AgX.</summary>
    public const float ExposureScale = 1.0f;

    private LightTable _table = null!;
    private ShaderMaterial _sky = null!;

    public DirectionalLight3D Sun { get; private set; } = null!;

    public Godot.Environment Air { get; private set; } = null!;

    public double Hour { get; private set; }

    /// <summary>True when it's dark enough for the headlamp.</summary>
    public bool Dark { get; private set; }

    public void Build(LightTable table, Graphics graphics)
    {
        _table = table;
        _sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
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
            GlowEnabled = graphics.Glow,
            GlowIntensity = 0.35f,
            GlowBloom = 0.03f,
            GlowHdrThreshold = 1.4f,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Exponential,
            FogDensity = 0.00018f,
            FogAerialPerspective = 0.85f,
            FogSkyAffect = 0f,
            AdjustmentEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = Air });
        // The sun's shadows cost the laptop most of all (#398): their splits, reach, map and filter
        // come from the command line, so the benchmark can try them.
        Sun = new DirectionalLight3D
        {
            ShadowEnabled = graphics.ShadowSplits > 0 && Look("shadows", 1f) > 0,
            DirectionalShadowMode = graphics.ShadowSplits switch
            {
                1 => DirectionalLight3D.ShadowMode.Orthogonal,
                2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
                _ => DirectionalLight3D.ShadowMode.Parallel4Splits,
            },
            DirectionalShadowMaxDistance = (float)graphics.ShadowDistance,
            DirectionalShadowBlendSplits = true,
            LightAngularDistance = 0.53f,
            // With a 2048 map the snow seen at a slant striped with the sun's own shadow (shadow
            // acne): the depth bias now grows with the map's texels, and the normal bias, 1.2
            // before, is 3, which leaves no stripes and no gap under the ladders' shadows.
            ShadowBias = Look("shadow_bias", (float)graphics.ShadowBias),
            ShadowNormalBias = Look("normal_bias", 3f),
            SkyMode = DirectionalLight3D.SkyModeEnum.LightAndSky,
        };
        AddChild(Sun);
        RenderingServer.DirectionalShadowAtlasSetSize(graphics.ShadowSize, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)graphics.ShadowFilter);
    }

    private static Vector3 Vector(double[] rgb) => new((float)rgb[0], (float)rgb[1], (float)rgb[2]);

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

    public void SetHour(double hour)
    {
        var light = _table.At(hour);
        var toward = new Vector3((float)light.LightDirection[0], (float)light.LightDirection[1], (float)light.LightDirection[2]).Normalized();
        // A directional light shines down its own −z.
        var up = Math.Abs(toward.Y) > 0.99f ? Vector3.Forward : Vector3.Up;
        Sun.GlobalBasis = Basis.LookingAt(-toward, up);
        var colour = new Vector3((float)light.LightColor[0], (float)light.LightColor[1], (float)light.LightColor[2]);
        var energy = Math.Max(colour.X, Math.Max(colour.Y, colour.Z));
        Sun.LightColor = energy > 0 ? new Color(colour.X / energy, colour.Y / energy, colour.Z / energy) : Colors.Black;
        Sun.LightEnergy = energy;
        Air.TonemapExposure = (float)light.Exposure * ExposureScale * Look("exposure", 1f);
        var fog = new Vector3((float)light.Fog[0], (float)light.Fog[1], (float)light.Fog[2]);
        var fogBright = Math.Max(fog.X, Math.Max(fog.Y, fog.Z));
        Air.FogLightColor = fogBright > 0 ? new Color(fog.X / fogBright, fog.Y / fogBright, fog.Z / fogBright) : Colors.Black;
        Air.FogLightEnergy = fogBright;
        _sky.SetShaderParameter("zenith", Vector(light.Zenith));
        _sky.SetShaderParameter("horizon", Vector(light.Horizon));
        _sky.SetShaderParameter("bounce", Vector(light.Bounce));
        _sky.SetShaderParameter("sky_light", Vector(light.Sky));
        _sky.SetShaderParameter("disc", (float)light.Disc);
        _sky.SetShaderParameter("stars", (float)light.Stars);
        Dark = light.Sun[1] < -0.04;
        // By moonlight the eye sees little colour: the night greyer than the day, as today's is.
        var day = Math.Clamp((light.Sun[1] + 0.1) / 0.15, 0, 1);
        Air.AdjustmentSaturation = (float)(0.55 + 0.45 * day * day * (3 - 2 * day));
        RenderingServer.GlobalShaderParameterSet("sun_direction", toward);
        // The light that has gone into the ice and comes back out of it, as today's game works it
        // out (GroundMaterial): from the sky, the snow's light thrown back and a quarter of the sun's.
        var glow = new Vector3(0.05f, 0.29f, 0.36f) * (Vector(light.Sky) + Vector(light.Bounce) + colour * 0.25f) * 0.22f;
        RenderingServer.GlobalShaderParameterSet("ice_glow", glow);
        Hour = hour;
    }
}

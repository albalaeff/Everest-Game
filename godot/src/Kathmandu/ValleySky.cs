using System;
using System.Linq;
using Everest.Core;
using Everest.Core.Kathmandu;
using Everest.Core.Climbers;
using Everest.Core.Sky;
using Everest.World;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Winter light for the city. The climb's clock, saves and weather are independent.</summary>
internal sealed class ValleySky
{
    private readonly ShaderMaterial _sky = new() { Shader = GD.Load<Shader>("res://shaders/sky.gdshader") };
    private readonly ShaderMaterial _snow = new() { Shader = GD.Load<Shader>("res://shaders/valley_peaks.gdshader") };
    private readonly ShaderMaterial _mist = new() { Shader = GD.Load<Shader>("res://shaders/valley_sky_mist.gdshader") };
    private readonly Heavens _heavens;
    private readonly Godot.Environment _air;
    internal float Exposure => _air.TonemapExposure;
    private readonly DirectionalLight3D _sun;
    private readonly MeshInstance3D _peaks, _pool;
    private static readonly DateOnly Winter = new(2026, 1, 3);
    private readonly CityDay _day;
    internal CloudNoise ReliefNoise { get; }
    internal ImageTexture NoiseTexture { get; }
    private readonly Viewport _view;
    private float _elapsed, _direct, _ambient, _openExposure, _shelter;
    private double _east, _south, _cirrus;
    internal Func<Vector3, float>? Ground { get; set; }
    private float SunShare => 1 - Mathf.SmoothStep(.12f, 1, Cloud);
    /// <summary>1 between the old town's brick fronts, which throw warm light back into their lanes.</summary>
    internal float Lanes { get; set; }

    /// <summary>Whether the Boudhanath Stupa stands under this sky: its dome, the paving and the walls round it light each other.</summary>
    internal bool Square { get; init; }

    /// <summary>For a hill in a valley of its true size, whose floor lies so high. The mist pools down there, and the great
    /// peaks stand far behind the valley's rim, where the city's own small one brings them near.</summary>
    internal void Overlook(float floor)
    {
        const float away = 2.4f, tall = 1.15f;
        _peaks.Transform = new(Basis.FromScale(new(away, tall, away)), Vector3.Up * floor);
        _snow.SetShaderParameter("steepness", away / tall);
        _mist.SetShaderParameter("ground", floor);
        _mist.SetShaderParameter("farthest", 9000f);
    }

    // Local showers thin the view. A full monsoon closes the entire horizon.
    internal float Cloud => _day.CloudCover;
    internal float Hour => (float)_day.LocalHour;

    internal ValleySky(Node3D root, Graphics graphics, CityDay day)
    {
        _day = day;
        _view = root.GetViewport();
        // The cloud deck and high cirrus use the same noise channels as Everest's weather.
        ReliefNoise = new CloudNoise(256, 738);
        using var image = Image.CreateFromData(256, 256, false, Image.Format.Rgba8, ReliefNoise.Rgba8());
        image.GenerateMipmaps();
        NoiseTexture = ImageTexture.CreateFromImage(image);
        _sky.SetShaderParameter("cloud_noise", NoiseTexture);
        _snow.SetShaderParameter("ridges", NoiseTexture);
        _mist.SetShaderParameter("cloud_noise", NoiseTexture);
        _heavens = new Heavens(_sky, LightTable.Parse(FileAccess.GetFileAsString("res://level/light.json")));
        _air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Godot.Sky
            {
                SkyMaterial = _sky,
                RadianceSize = Godot.Sky.RadianceSizeEnum.Size128,
                ProcessMode = Godot.Sky.ProcessModeEnum.Incremental
            },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            FogEnabled = true, FogSkyAffect = 0,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapWhite = 4
        };
        _sun = new DirectionalLight3D
        {
            Name = "ValleyLight",
            SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
            DirectionalShadowBlendSplits = true,
            ShadowNormalBias = 1.3f
        };
        SetShadows(graphics);
        _peaks = new MeshInstance3D
        {
            Name = "Himalaya", Mesh = Himalaya(ReliefNoise), MaterialOverride = _snow,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _pool = new MeshInstance3D
        {
            Name = "MorningMist", Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            MaterialOverride = _mist, ExtraCullMargin = 5000,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(new WorldEnvironment { Environment = _air });
        root.AddChild(_sun);
        root.AddChild(_peaks);
        root.AddChild(_pool);
        Drift(0);
        Apply();
        _air.TonemapExposure = _openExposure;
    }

    internal void SetShadows(Graphics graphics)
    {
        _sky.SetShaderParameter("valley_light_steps", graphics.ShadowSplits >= 4 ? 6 : graphics.ShadowSplits >= 2 ? 4 : 3);
        _sun.ShadowEnabled = graphics.ShadowSplits > 0;
        _sun.DirectionalShadowMode = graphics.ShadowSplits >= 4 ? DirectionalLight3D.ShadowMode.Parallel4Splits :
            graphics.ShadowSplits == 2 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal;
        _sun.DirectionalShadowMaxDistance = (float)graphics.ShadowDistance;
        _sun.ShadowBias = (float)graphics.ShadowBias;
    }

    // The rotated fields in valley_clouds.gdshaderinc meet again at 16
    // squares. Keep fractions in double precision, including on long walks.
    // Globals let the clouds move between incremental reflection updates.
    private void Drift(float dt)
    {
        const int repeat = 16, span = 4700;
        Vector2 wind = new(_day.WindX, _day.WindZ);
        _east = (_east - wind.X * dt * 1.85 / span) % repeat;
        _south = (_south - wind.Y * dt * 1.85 / span) % repeat;
        _cirrus = (_cirrus + dt * (.0011 + wind.Length() * .00014)) % repeat;
        RenderingServer.GlobalShaderParameterSet("sky_deck", new Vector4(690 - 170 * Cloud, span, (float)_east, (float)_south));
        RenderingServer.GlobalShaderParameterSet("sky_wisps", new Vector4(3800, 9600, (float)_cirrus, 0));
    }

    internal void Step(float dt)
    {
        Drift(dt);
        _elapsed += dt;
        if (_elapsed >= .125f) Apply();
        _sun.LightEnergy = _direct * SunShare;
        _air.AmbientLightEnergy = _ambient + .17f * _day.Flash;
        if (Ground != null && _view.GetCamera3D() is { } camera) Adapt(dt, camera);
    }

    // Mobile has no luminance pyramid for auto-exposure. Meter the incident
    // daylight at the lens and just ahead of it, weighted for wet paving,
    // without a framebuffer readback. Close faster than we adapt to shade.
    private void Adapt(float dt, Camera3D camera)
    {
        Vector3 eye = camera.GlobalPosition;
        var forward = -camera.GlobalBasis.Z;
        _shelter = float.Lerp(_shelter, StreetWeather.CoverAt(eye), 1 - Mathf.Exp(-5 * dt));
        float shade = .68f * _shelter + .32f * StreetWeather.CoverAt(eye + forward * 2);
        float glint = _day.Puddles * (.55f + .45f * Math.Max(-forward.Y, 0)) * SunShare;
        float target = _openExposure * (1 + _day.Daylight * (.19f * shade - .085f * glint * (1 - shade)));
        float current = _air.TonemapExposure;
        float speed = target < current ? 3.8f : 1.35f;
        _air.TonemapExposure = float.Lerp(current, target, 1 - Mathf.Exp(-speed * dt));
    }

    private SkyView LocalSky()
    {
        // NightSky's observer faces along the Khumbu glacier. Transform its ephemerides
        // through the equator of date to the basin's east, up and south axes. Retain the
        // small lunar parallax correction computed at Base Camp.
        var date = Winter.AddDays(_day.Day);
        var sky = NightSky.At(date, _day.LocalHour);
        double sidereal = Earth.SiderealTime(SkyClock.JulianDay(date, _day.LocalHour));
        var old = Earth.Overhead(sidereal + NightSky.Longitude, NightSky.Latitude);
        var here = Earth.Overhead(sidereal + 85.33, 27.71);
        var city = new Turn(new V3(1, 0, 0), new V3(0, 0, 1), new V3(0, -1, 0));
        var local = SkyCompass.Frame.Then(old.Back).Then(here).Then(city);
        return new SkyView(local.Back.Then(sky.WorldToStars), local.Of(sky.Sun),
            sky.Moon with { Way = local.Of(sky.Moon.Way), Sunward = local.Of(sky.Moon.Sunward) },
            sky.Planets.Select(p => p with { Way = local.Of(p.Way) }).ToArray());
    }

    private void Apply()
    {
        _elapsed = 0;
        var view = LocalSky();
        float altitude = (float)SkyCompass.Height(view.Sun);
        float day = Mathf.SmoothStep(-8, 4, altitude);
        float high = Mathf.SmoothStep(4, 33, altitude);
        float mist = Mathf.SmoothStep(3, 6, Hour) * (1 - Mathf.SmoothStep(8, 11, Hour));
        bool night = altitude < -4;
        var source = night ? view.Moon.Way : view.Sun;
        var toward = new Vector3((float)source.X, (float)source.Y, (float)source.Z).Normalized();
        float moon = (float)RealLight.MoonShare(view.Moon.Magnitude, SkyCompass.Height(view.Moon.Way));
        float sunlight = Mathf.SmoothStep(-1, 4, altitude);
        float direct = night ? .19f * moon * Mathf.SmoothStep(4, 9, -altitude) :
            sunlight * float.Lerp(1.95f, 2.45f, high);
        _sun.Basis = Basis.LookingAt(-toward, Math.Abs(toward.Y) > .99f ? Vector3.Forward : Vector3.Up);
        _sun.LightColor = night ? new("b8d5ff") : new Color("ffbc7b").Lerp(new("fff3db"), high);
        float cloud = Cloud;
        _direct = direct;
        _sun.LightEnergy = SunShare * direct;
        // Cloud can extinguish the direct beam entirely. Removing the light
        // at that point makes the mobile renderer switch shading pipelines
        // for every visible material in the middle of the transition.
        _sun.Visible = direct > .001f;
        RenderingServer.GlobalShaderParameterSet("sun_direction", toward);

        _air.AmbientLightColor = new Color("8ba9e4").Lerp(new Color("b8d3f8").Lerp(new("c7d4e4"), cloud), day);
        float broken = 4 * cloud * (1 - cloud);
        _air.AmbientLightEnergy = float.Lerp(.075f, .45f + cloud * .12f - .075f * broken, day);
        float warm = Lanes * day * (1 - .6f * cloud);
        _air.AmbientLightColor = _air.AmbientLightColor.Lerp(new Color("e2c6a4"), .62f * warm);
        _air.AmbientLightEnergy *= 1 + .3f * warm;
        _ambient = _air.AmbientLightEnergy;
        _openExposure = float.Lerp(1.95f, 1.09f, day) * (1 + .2f * warm);
        if (Ground == null) _air.TonemapExposure = _openExposure;
        _air.AdjustmentEnabled = true;
        _air.AdjustmentContrast = 1 + .1f * warm + .035f * broken * day;
        _air.AdjustmentSaturation = 1 + .06f * warm;
        // The mist quad lays the ground mist: the engine's own height fog turns the far trees black.
        // Cooking smoke and dust hang between the houses, thickest in the early light.
        float smoke = Lanes * (1 - cloud) * float.Lerp(.0008f, .0019f, mist);
        _air.FogDensity = float.Lerp(.00021f + .00013f * mist, .00118f, cloud) + smoke;
        _air.FogLightColor = new Color("788bb0").Lerp(new Color("b0c9e2").Lerp(new("aab6c5"), cloud), day).Lerp(new("e3cba8"), .6f * warm);
        _air.FogLightEnergy = float.Lerp(.055f, .83f - .15f * cloud, day);

        static Vector3 Linear(Color c, float energy)
        {
            var rgb = c.SrgbToLinear();
            return new Vector3(rgb.R, rgb.G, rgb.B) * energy;
        }
        var light = Linear(_sun.LightColor, direct);
        var ambient = Linear(_air.AmbientLightColor, _air.AmbientLightEnergy);
        var haze = Linear(_air.FogLightColor, _air.FogLightEnergy);
        // Low sun strikes the walls, high sun the paving, which is darker and redder but lies in front of everything.
        float flat = Mathf.Sqrt(1 - toward.Y * toward.Y);
        RenderingServer.GlobalShaderParameterSet("square_light", Square ? light * SunShare * (new Vector3(.27f, .215f, .175f) * Math.Max(toward.Y, 0) + new Vector3(.090f, .085f, .078f) * flat) : Vector3.Zero);
        var blue = new Vector3(.003f, .006f, .018f).Lerp(new(.045f, .205f, .54f), day);
        var rim = new Vector3(.012f, .02f, .045f).Lerp(
            new Vector3(.84f, .76f, .69f).Lerp(new(.56f, .76f, 1.04f), high), day);
        _heavens.Show(view, altitude, [blue.X, blue.Y, blue.Z]);
        _sky.SetShaderParameter("zenith", blue);
        _sky.SetShaderParameter("horizon", rim);
        _sky.SetShaderParameter("bounce", ambient * .32f);
        _sky.SetShaderParameter("sky_light", ambient);
        _sky.SetShaderParameter("haze", haze);
        _sky.SetShaderParameter("sun_light", light);
        _sky.SetShaderParameter("disc", night ? 0f : Mathf.SmoothStep(-1, 2, altitude));
        _sky.SetShaderParameter("moon_glow", night ? 1f : 0f);
        _sky.SetShaderParameter("cover", cloud);
        _sky.SetShaderParameter("wisps", 1 - cloud);
        _sky.SetShaderParameter("sun_share", SunShare);
        _sky.SetShaderParameter("valley_humidity", _day.Humidity);
        _sky.SetShaderParameter("deck_light", ambient + new Vector3(.065f, .085f, .12f) * _day.Flash);
        _sky.SetShaderParameter("murk", .00027f * cloud);
        _peaks.Visible = cloud < 1;
        _snow.SetShaderParameter("cloud", cloud);
        _snow.SetShaderParameter("sun_light", light);
        _snow.SetShaderParameter("sky_light", ambient);
        _snow.SetShaderParameter("haze", haze);
        float spray = 0, steam = 0;
        if (Ground is { } floor && _view.GetCamera3D() is { } camera)
        {
            Vector3 eye = camera.GlobalPosition;
            float open = (1 - _shelter) * (1 - .5f * Lanes);
            spray = _day.Rain * _day.Humidity * open;
            // On a long taper the film tracks the rain down to zero, but
            // hollows are still draining. Fade their weaker contribution with
            // the shoreline (PuddleField) and count the two sources only once.
            float supply = 1.3f * _day.Rain;
            float film = Math.Max(0, _day.Wetness - supply);
            float pools = .55f * Math.Max(0, _day.Puddles - supply) * Mathf.SmoothStep(.035f, .45f, _day.Puddles);
            steam = Math.Max(film, pools) * SunShare * sunlight * open;
            _mist.SetShaderParameter("paving_height", floor(eye));
            // The shallow mist still repeats over one square.
            _mist.SetShaderParameter("drift", new Vector2((float)(_east - Math.Floor(_east)), (float)(_south - Math.Floor(_south))));
        }
        _pool.Visible = mist + spray + steam > .001f;
        _mist.SetShaderParameter("haze", haze);
        _mist.SetShaderParameter("density", mist * .00053f);
        _mist.SetShaderParameter("spray", spray);
        _mist.SetShaderParameter("steam", steam);
    }

    // Artistic bearings, ranges and relief angles for the compressed map. Each asymmetric
    // summit falls away along two ridges. Secondary summits separate the major massifs.
    private readonly record struct Summit(float Bearing, float Range, float Rise, float West, float East);
    private static readonly Summit[] Summits =
    [
        new(-43, 10700, .21f, .7f, .9f), new(-35, 10100, .24f, .9f, .6f),
        new(-28, 9650, .30f, .85f, 1.4f), new(-23, 10000, .34f, 1.3f, .8f), // Ganesh Himal
        new(-17, 9870, .37f, 1.1f, 1.5f), // Yangra
        new(-12, 9360, .28f, .7f, 1.2f), new(-5, 8750, .245f, 1.5f, .7f),
        new(6, 8300, .395f, 1.3f, .91f), // Langtang Lirung
        new(12, 8660, .305f, 1.1f, 1.35f),
        new(20, 9000, .355f, 1.05f, 1.45f), // Dorje Lakpa
        new(27, 10500, .31f, .85f, 1.2f), new(32, 10800, .34f, 1.4f, .8f), // Jugal
        new(40, 9950, .24f, .6f, .7f),
        new(49, 11400, .315f, 1.2f, .96f), new(51, 11450, .329f, 1.5f, 1.4f), // Gaurishankar
        new(58, 10600, .26f, .6f, 1.1f), new(67, 10100, .21f, .9f, .8f)
    ];

    private static ArrayMesh Himalaya(CloudNoise noise)
    {
        const int across = 720, deep = 94;
        var vertices = new Vector3[(across + 1) * (deep + 1)];
        var indices = new int[across * deep * 6];
        int next = 0;
        for (int i = 0; i <= across; i++)
        {
            float t = (float)i / across;
            float angle = float.Lerp(-67, 86, t);
            var ray = Vector3.Forward.Rotated(Vector3.Up, -Mathf.DegToRad(angle));
            for (int j = 0; j <= deep; j++)
            {
                float depth = (float)j / deep;
                float r = float.Lerp(5800, 12100, depth);
                // Warp the spurs at two scales and cut narrow, downhill ravines. Taper the
                // irregularity near each summit so that its silhouette remains identifiable.
                float broad = (float)noise.Sample(0, t * 5, depth * 1.4f) - .5f;
                float ribs = (float)noise.Sample(1, t * 10 + broad * .038f, depth * .81f) - .5f;
                float fine = (float)noise.Sample(0, t * 33, depth * 3.2f) - .5f;
                float y = 1280 + 500 * broad + 190 * ribs;
                foreach (var peak in Summits)
                {
                    if (Math.Abs(peak.Bearing - angle) > 24) continue;
                    float dz = r - peak.Range;
                    float dx = Mathf.DegToRad(angle - peak.Bearing) * peak.Range;
                    float rough = Mathf.SmoothStep(0, 680, Math.Abs(dx) + Math.Abs(dz));
                    dx += rough * (440 * broad + 145 * ribs);
                    float drop = Math.Abs(dx) * (dx < 0 ? peak.West : peak.East);
                    float face = Math.Abs(dz) * .85f;
                    float spur = Math.Max(drop, face) + .36f * Math.Min(drop, face);
                    y = Math.Max(y, peak.Rise * peak.Range - spur + rough * (380 * broad + 245 * ribs));
                }
                y += fine * 108;
                y *= Mathf.SmoothStep(0, .26f, depth) * Mathf.SmoothStep(0, .14f, Math.Min(t, 1 - t));
                int k = i * (deep + 1) + j;
                vertices[k] = ray * r + Vector3.Up * y;
                if (i == 0 || j == 0) continue;
                int prev = k - deep - 1;
                indices[next++] = prev - 1; indices[next++] = prev; indices[next++] = k;
                indices[next++] = prev - 1; indices[next++] = k; indices[next++] = k - 1;
            }
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}

using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Street presentation follows CityDay. The active city owns the shader globals
/// and their CPU counterparts. Other scenes start with neutral uniforms.</summary>
internal sealed partial class StreetWeather
{
    private static StreetWeather? _active;
    private readonly RainCover _roof;
    private readonly PuddleField _pools;
    private readonly RoadGrade _grade;
    private readonly StreetWear _wear = new();
    private readonly Viewport _view;
    private readonly ShaderMaterial _pavement;
    private readonly ShaderMaterial _drops = new() { Shader = GD.Load<Shader>("res://shaders/street_rain.gdshader") };
    private readonly RainImpacts _impacts;
    private readonly MultiMeshInstance3D _rain;
    private readonly Vector3 _centre;
    private const uint Monument = 1u << 16, Paving = 1u << 19;
    private readonly ReflectionProbe _probe = new()
    {
        Name = "SquareReflection", UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
        Size = new(38, 8, 38), BlendDistance = 2.5f, MaxDistance = 82,
        CullMask = Monument, ReflectionMask = Paving,
        EnableShadows = false, MeshLodThreshold = 3, Visible = false
    };
    private Vector3 _travel;
    private float _water, _refresh, _light, _gloss, _lift = .01f;
    private Node3D? _car;
    private const int Count = 3072;

    internal StreetWeather(Node3D root, Valley valley)
    {
        _view = root.GetViewport();
        _grade = valley.Grade;
        _roof = valley.Roofs;
        _pools = new PuddleField(valley.Sky.ReliefNoise);
        _centre = valley.Boudhanath.Centre;
        valley.Boudhanath.Shelter(_roof);
        _roof.Build(root, _centre);
        var ground = root.GetNode<StaticBody3D>("CityGround");
        // The wet ground receives the capture but never renders into itself.
        // Keep the fine work on screen. Only static silhouettes more than
        // three metres across need drawing a second time in the cubemap.
        foreach (var tile in ground.GetChildren())
            if (tile is MeshInstance3D road) road.Layers |= Paving;
        var shrine = root.GetNode<Node3D>("Boudhanath");
        foreach (var node in shrine.GetChildren())
            if (node is MeshInstance3D { Mesh: not null } stone &&
                stone.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly &&
                stone.Mesh.GetAabb().Size.LengthSquared() > 9)
                stone.Layers |= Monument;
        foreach (var node in shrine.GetNode<Node3D>("GuruLhakhang").GetChildren())
            if (node is MultiMeshInstance3D front && (front.Name.ToString().StartsWith("Structure") ||
                front.Name.ToString().StartsWith("FacadePanel"))) front.Layers |= Monument;
        _pavement = (ShaderMaterial)ground.GetChild<MeshInstance3D>(0).MaterialOverride;
        _pavement.SetShaderParameter("pool_noise", valley.Sky.NoiseTexture);
        // Fixed GPU seeds. Instances wrap in world space and are shaded in one draw.
        var mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true, Mesh = new QuadMesh(), InstanceCount = Count,
            CustomAabb = new Aabb(new(-21, -12, -21), new(42, 24, 42)),
            VisibleInstanceCount = 0
        };
        var rng = new Random(645);
        for (int i = 0; i < Count; i++)
        {
            mesh.SetInstanceTransform(i, Transform3D.Identity);
            mesh.SetInstanceCustomData(i, new Color(rng.NextSingle(), rng.NextSingle(), rng.NextSingle(), i % 12));
        }
        _rain = new MultiMeshInstance3D
        {
            Name = "StreetRain", Multimesh = mesh, MaterialOverride = _drops,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off
        };
        root.AddChild(_rain);
        root.AddChild(_probe);
        _impacts = new RainImpacts(root, _roof, _grade);
        _active = this;
    }

    internal static float CoverAt(Vector3 at) =>
        _active != null && _active._roof.Height(at) > at.Y + .08f ? 1 : 0;

    internal static Vector3? NearEave(Vector3 at) => _active?._roof.Eave(at);

    internal static bool OnHood(Vector3 at)
    {
        if (_active?._car is not { } car || at.DistanceSquaredTo(car.Position) > 12) return false;
        var p = car.ToLocal(at);
        return Math.Abs(p.X) < .93f && p.Z is >= -2.16f and <= -1.16f && p.Y is > .24f and < .66f;
    }

    // Same world-space low spots as city_pool. Keep this independent of tyre grip.
    internal static float WaterAt(Vector3 at)
    {
        if (_active is not { } active || active._water < .035f || CoverAt(at) > 0) return 0;
        return active._pools.Coverage(at.X, at.Z, active._water) * Shechen.Site.PoolScale(at);
    }

    internal void Splash(Vector3 at, float power) => _impacts.Foot(at, power, OnHood(at) ? _car : null);

    internal void Step(float dt, Vector3 viewer, CityDay day, bool cockpit, Node3D? car)
    {
        var eye = _view.GetCamera3D()?.GlobalPosition ?? viewer;
        _car = car;
        _water = day.Puddles;
        _wear.Stream(eye, _pavement);
        _roof.Stream(eye);
        RenderingServer.GlobalShaderParameterSet("city_rain_eye", new Vector2(eye.X, eye.Z));
        RenderingServer.GlobalShaderParameterSet("Wetness", day.Wetness);
        RenderingServer.GlobalShaderParameterSet("city_weather", new Vector4(day.Rain, _water, day.WindX, day.WindZ));
        Reflect(dt, eye, day);
        int count = (int)MathF.Ceiling(Count * day.Rain);
        if (_rain.Multimesh.VisibleInstanceCount != count) _rain.Multimesh.VisibleInstanceCount = count;
        if (count > 0)
        {
            _rain.Position = eye;
            // The three widths all divide 360. Wrapping the odometer never shifts a layer.
            _travel += new Vector3(day.WindX * .44f, -9.4f, day.WindZ * .44f) * dt;
            _travel = _travel.PosMod(360);
            _drops.SetShaderParameter("travel", _travel);
            _drops.SetShaderParameter("cockpit", cockpit);
            _drops.SetShaderParameter("daylight", day.Daylight);
            _drops.SetShaderParameter("car_inverse", new Projection(car?.GlobalTransform.AffineInverse() ?? new Transform3D(Basis.Identity, Vector3.Up * 5000)));
        }
        _impacts.Step(dt, eye, day, cockpit, car);
    }

    // A single low cubemap at the kora, capturing the actual monument. Keep it still
    // between captures and fall back to the live sky on small and distant pools.
    private void Reflect(float dt, Vector3 eye, CityDay day)
    {
        _refresh -= dt;
        var radial = (eye - _centre) with { Y = 0 };
        bool near = radial.LengthSquared() is > 42 * 42 and < 69 * 69;
        float target = near ? Mathf.SmoothStep(.06f, .6f, _water) : 0;
        _gloss = Mathf.MoveToward(_gloss, target, dt * .5f);
        if (_gloss <= 0)
        {
            if (_probe.Visible) _probe.Visible = false;
            return;
        }
        float light = day.Daylight - .52f * day.CloudCover;
        _probe.Intensity = _gloss;
        if (!near || _probe.Visible && _refresh > 0) return;

        // Compare capture sites on the circuit. Near the end of a radial lane
        // even a stationary eye can be more than 13 m from its own capture.
        var origin = _centre + radial.Normalized() * BoudhaPlan.KoraOut;
        if (_probe.Visible && Math.Abs(light - _light) <= .38f)
        {
            var shift = (origin - _probe.Position) with { Y = 0 };
            if (shift.LengthSquared() < 2 * 2 || eye.DistanceSquaredTo(_probe.Position) <= 13 * 13)
                return;
        }
        // UPDATE_ONCE needs a transform change even if only the light moved.
        _lift = -_lift;
        _probe.Position = origin with { Y = _grade.Height(origin) + .62f + _lift };
        _probe.Visible = true;
        _refresh = 9;
        _light = light;
    }

    internal void Dispose()
    {
        _impacts.Dispose();
        if (_active != this) return;
        _active = null;
        _roof.Release();
        RenderingServer.GlobalShaderParameterSet("city_weather", Vector4.Zero);
        RenderingServer.GlobalShaderParameterSet("Wetness", 0f);
    }
}

using System;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Bounded secondary spray. Cast only the drops that need an impact,
/// and snap to render-only canopies when they stand above the physics surface.</summary>
internal sealed class RainImpacts
{
    private readonly record struct Mark(Vector3 At, Vector3 Normal, float Strength, float Lifetime, Node3D? Surface)
    {
        internal float Age { get; init; }
    }

    private const int Limit = 80;
    private readonly Mark[] _marks = new Mark[Limit];
    private readonly Random _rng = new(823);
    private readonly Node3D _root;
    private readonly RainCover _roof;
    private readonly RoadGrade _grade;
    private readonly PhysicsRayQueryParameters3D _ray = new() { CollisionMask = 1 | 2 | 4 | 8 };
    private readonly MultiMesh _spray = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
        Mesh = new QuadMesh(), InstanceCount = Limit, VisibleInstanceCount = 0
    };
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://shaders/drop_crown.gdshader") };
    private int _count;
    private float _arrival, _hood, _drip;
    private readonly float[] _data = new float[Limit * 16];

    internal RainImpacts(Node3D root, RainCover roof, RoadGrade grade)
    {
        (_root, _roof, _grade) = (root, roof, grade);
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "SplashCrowns", Multimesh = _spray, MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            PhysicsInterpolationMode = Node.PhysicsInterpolationModeEnum.Off
        });
    }

    internal void Foot(Vector3 at, float power, Node3D? car)
    {
        if (power < .01f || _count == Limit || StreetWeather.CoverAt(at) > 0) return;
        var p = car?.ToLocal(at) ?? at;
        _marks[_count++] = new(p, Vector3.Up, .5f + .5f * power, .36f, car);
    }

    private void Hit(Vector3 at, float energy)
    {
        // Only visible impacts in a seven-metre band around the lens are kept.
        _ray.From = at + Vector3.Up * 22;
        _ray.To = at - Vector3.Up * 7;
        using var hit = _root.GetWorld3D().DirectSpaceState.IntersectRay(_ray);
        if (hit.Count == 0) return;
        var spot = hit["position"].AsVector3();
        var normal = hit["normal"].AsVector3();
        float roof = _roof.Height(spot);
        if (roof > spot.Y) (spot, normal) = (spot with { Y = roof }, Vector3.Up);
        if (normal.Y < .65f || Math.Abs(spot.Y - at.Y) > 7) return;
        // Carry marks with a rolling vehicle. Do not paint a phantom
        // second impact on the 4×4's box below its profiled bonnet.
        Node3D? surface = null;
        if (roof <= hit["position"].AsVector3().Y && hit["collider"].AsGodotObject() is Node3D body
            && body is RigidBody3D or AnimatableBody3D)
        {
            if (StreetWeather.OnHood(spot)) return;
            surface = body;
            spot = body.ToLocal(spot);
            normal = body.GlobalBasis.Transposed() * normal;
        }
        _marks[_count++] = new(spot, normal, energy, .19f, surface);
    }

    internal void Step(float dt, Vector3 eye, CityDay day, bool cockpit, Node3D? car)
    {
        _arrival = Math.Min(3, _arrival + dt * day.Rain * 102);
        while (_arrival >= 1 && _count < Limit - 6)
        {
            _arrival--;
            float a = _rng.NextSingle() * Mathf.Tau;
            float r = 1.1f + 6.6f * _rng.NextSingle();
            Hit(eye + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * r, .12f + .21f * _rng.NextSingle());
        }
        if (day.Wetness > .1f && (_drip -= dt) <= 0 && _count < Limit - 6)
        {
            _drip = (.12f + .36f * _rng.NextSingle()) / day.Wetness;
            if (_roof.Eave(eye) is { } lip)
            {
                // Runoff leaves the low edge even as the sky clears.
                var p = lip with { Y = _grade.Height(lip) };
                _marks[_count++] = new(p, Vector3.Up, .23f, .22f, null);
            }
        }
        if (day.Rain > 0 && car != null && eye.DistanceSquaredTo(car.Position) < 110 &&
            (_hood -= dt * day.Rain) <= 0 && _count < Limit - 6)
        {
            _hood = .036f + .07f * _rng.NextSingle();
            float z = -1.34f - .73f * _rng.NextSingle();
            var local = new Vector3((_rng.NextSingle() - .5f) * 1.53f, .45f + (z + 1.34f) * .046f, z);
            if (StreetWeather.CoverAt(car.ToGlobal(local)) == 0)
                _marks[_count++] = new(local, Vector3.Up, cockpit ? .13f : .21f, .17f, car);
        }
        if (_count == 0 && _spray.VisibleInstanceCount == 0) return;
        int next = 0;
        for (int i = 0; i < _count; i++)
        {
            var m = _marks[i];
            if (m.Age >= m.Lifetime || m.Surface != null && !GodotObject.IsInstanceValid(m.Surface)) continue;
            var p = m.Surface?.ToGlobal(m.At) ?? m.At;
            if (p.DistanceSquaredTo(eye) > 144) continue;
            var up = m.Surface == null ? m.Normal : m.Surface.GlobalBasis * m.Normal;
            int j = next * 16;
            _data[j] = _data[j+5] = _data[j+10] = 1;
            _data[j+3] = p.X; _data[j+7] = p.Y + .012f; _data[j+11] = p.Z;
            _data[j+12] = m.Age / m.Lifetime; _data[j+13] = m.Strength;
            _data[j+14] = up.X; _data[j+15] = up.Z;
            _marks[next++] = m with { Age = m.Age + dt };
        }
        _count = next;
        _material.SetShaderParameter("daylight", day.Daylight);
        _spray.Buffer = _data;
        _spray.VisibleInstanceCount = next;
    }

    internal void Dispose() => _ray.Dispose();
}

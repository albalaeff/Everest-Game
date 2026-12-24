using System;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The traffic's lamps after dark: a pool of light on the road before each vehicle, and a glare round
/// every lamp that looks at the eye. Both are painted, one draw for all pools and one for all glares.
/// Only the player's own car has real beams.</summary>
internal sealed class NightLights
{
    private const int Stride = 16, Vehicles = 440;
    private const float Reach = 15, Side = 3.4f;

    private readonly Sheet _pools = new("LampPools", "lamp_pool", Vehicles, new PlaneMesh { Size = new(Side * 2, Reach), CenterOffset = new(0, 0, -Reach / 2) });
    private readonly Sheet _glares = new("LampGlares", "lamp_glare", Vehicles * 4, new QuadMesh());
    private float _pool, _glare;

    internal NightLights(Node3D root)
    {
        root.AddChild(_pools.Node);
        root.AddChild(_glares.Node);
    }

    /// <summary>Lamps hardly show by day, and only their glare in the rain.</summary>
    internal void Set(float daylight, bool dipped)
    {
        _pool = dipped ? Mathf.Clamp(1.1f - daylight * 2.4f, 0, 1) : 0;
        _glare = dipped ? Mathf.Lerp(1, .22f, Mathf.Clamp(daylight * 1.6f, 0, 1)) : 0;
    }

    /// <summary>A vehicle under way, on the road at <paramref name="pose"/>.</summary>
    internal void Add(FleetKind kind, Transform3D pose, RoadGrade grade, bool braking)
    {
        if (_glare <= 0) return;
        Glares(kind.Heads, kind.Tails, pose, 1, braking ? 1 : 0);
        if (_pool <= 0 || kind.Heads.Length == 0) return;
        var ahead = (-pose.Basis.Z with { Y = 0 }).Normalized();
        var right = ahead.Cross(Vector3.Up);
        var foot = pose.Origin + ahead * -kind.Heads[0].Z;
        // Laid along the road from the nose to where the light ends.
        float near = grade.Height(foot + ahead * 2), far = grade.Height(foot + ahead * 11);
        var along = ahead with { Y = (far - near) / 9 };
        foot.Y = near - along.Y * 2 + .045f;
        _pools.Add(new(new Basis(right, right.Cross(along), -along), foot), new(MathF.Abs(kind.Heads[0].X), _pool * (kind.Bike ? .62f : 1), 0));
    }

    /// <summary>The glare alone, for a car with beams of its own.</summary>
    internal void Glares(Vector3[] heads, Vector3[] tails, Transform3D pose, float dipped, float brake)
    {
        if (dipped > 0)
            foreach (var lamp in heads) Glare(lamp, -1, .62f, new Vector3(1, .88f, .66f) * 1.5f * dipped);
        float red = .3f * dipped + .75f * brake;
        if (red > 0)
            foreach (var lamp in tails) Glare(lamp, 1, .36f, new Vector3(1, .07f, .035f) * red);

        void Glare(Vector3 lamp, float way, float size, Vector3 colour) =>
            _glares.Add(new(pose.Basis * Basis.FromScale(new(size, size, way * size)), pose * lamp), colour * Math.Max(_glare, .22f));
    }

    internal void Flush()
    {
        _pools.Flush();
        _glares.Flush();
    }

    private sealed class Sheet
    {
        private readonly float[] _rows;
        private readonly MultiMesh _mesh;
        private int _count;
        internal readonly MultiMeshInstance3D Node;

        internal Sheet(string name, string shader, int most, Mesh quad)
        {
            _rows = new float[most * Stride];
            _mesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = quad, InstanceCount = most, VisibleInstanceCount = 0 };
            Node = new()
            {
                Name = name,
                Multimesh = _mesh,
                MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                PhysicsInterpolationMode = Godot.Node.PhysicsInterpolationModeEnum.Off,
                CustomAabb = new(new(-2000, -100, -2000), new(4000, 300, 4000)),
                Visible = false
            };
        }

        internal void Add(Transform3D at, Vector3 data)
        {
            if ((_count + 1) * Stride > _rows.Length) return;
            var row = _rows.AsSpan(_count++ * Stride, Stride);
            var b = at.Basis;
            (row[0], row[1], row[2], row[3]) = (b.X.X, b.Y.X, b.Z.X, at.Origin.X);
            (row[4], row[5], row[6], row[7]) = (b.X.Y, b.Y.Y, b.Z.Y, at.Origin.Y);
            (row[8], row[9], row[10], row[11]) = (b.X.Z, b.Y.Z, b.Z.Z, at.Origin.Z);
            (row[12], row[13], row[14], row[15]) = (data.X, data.Y, data.Z, 0);
        }

        internal void Flush()
        {
            if (_count > 0) _mesh.Buffer = _rows;
            if (_mesh.VisibleInstanceCount != _count) _mesh.VisibleInstanceCount = _count;
            Node.Visible = _count > 0;
            _count = 0;
        }
    }
}

using System;
using Godot;

namespace Everest.Kathmandu.Birds;

/// <summary>The drops that feet, breasts and wings throw up from the river.</summary>
internal sealed class Spray
{
    private const int Most = 320;
    private readonly (Vector3 At, Vector3 Going, float Size)[] _drops = new (Vector3, Vector3, float)[Most];
    private readonly MultiMesh _mesh;
    private readonly MultiMeshInstance3D _node;
    private readonly float[] _places = new float[Most * 12];
    private readonly Random _chance = new(41);
    private readonly float _water;
    private int _next, _alive;

    internal Spray(Node3D root, float water)
    {
        _water = water;
        _mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, InstanceCount = Most, VisibleInstanceCount = 0,
            Mesh = new SphereMesh
            {
                Radius = .5f, Height = 1, RadialSegments = 6, Rings = 3,
                Material = new StandardMaterial3D { AlbedoColor = new(.80f, .88f, .90f, .62f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = .06f, MetallicSpecular = .9f }
            }
        };
        root.AddChild(_node = new MultiMeshInstance3D { Name = "Spray", Multimesh = _mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false });
    }

    /// <summary>Up from a place on the water, the more the harder it was struck, and on with whoever struck it.</summary>
    internal void Throw(Vector3 at, float loud, Vector3 along)
    {
        for (int i = 0, n = 6 + (int)(30 * loud); i < n; i++)
        {
            float a = _chance.NextSingle() * Mathf.Tau, out1 = (.15f + .75f * _chance.NextSingle()) * loud, up = (.5f + 1.5f * _chance.NextSingle()) * MathF.Sqrt(loud);
            _drops[_next] = (at + new Vector3(MathF.Sin(a), .1f, MathF.Cos(a)) * .035f, new Vector3(MathF.Sin(a) * out1, up, MathF.Cos(a) * out1) + along * (.35f * _chance.NextSingle()), (.004f + .012f * MathF.Pow(_chance.NextSingle(), 3)) * (.6f + .6f * loud));
            _next = (_next + 1) % Most;
        }
        _alive = Most;
    }

    internal void Step(float dt)
    {
        if (_alive == 0) return;
        int n = 0;
        Vector3 low = Vector3.One * 1e9f, high = -low;
        for (int i = 0; i < Most; i++)
        {
            ref var drop = ref _drops[i];
            if (drop.Size <= 0) continue;
            drop.Going += Vector3.Down * (9.81f * dt);
            drop.At += drop.Going * dt;
            if (drop.At.Y < _water) { drop.Size = 0; continue; }
            // A quick drop is a streak.
            var way = drop.Going.Normalized();
            var side = way.Cross(MathF.Abs(way.Y) < .95f ? Vector3.Up : Vector3.Right).Normalized();
            var third = side.Cross(way);
            float s = drop.Size, tall = s * (1 + .5f * drop.Going.Length());
            var to = _places.AsSpan(n++ * 12, 12);
            (to[0], to[1], to[2], to[3]) = (side.X * s, way.X * tall, third.X * s, drop.At.X);
            (to[4], to[5], to[6], to[7]) = (side.Y * s, way.Y * tall, third.Y * s, drop.At.Y);
            (to[8], to[9], to[10], to[11]) = (side.Z * s, way.Z * tall, third.Z * s, drop.At.Z);
            (low, high) = (low.Min(drop.At), high.Max(drop.At));
        }
        _alive = n;
        _node.Visible = n > 0;
        _mesh.VisibleInstanceCount = n;
        if (n == 0) return;
        _mesh.Buffer = _places;
        _mesh.CustomAabb = new(low - Vector3.One * .1f, high - low + Vector3.One * .2f);
    }
}

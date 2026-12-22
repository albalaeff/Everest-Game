using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>Street-level effects only. The city clock owns every change of conditions.</summary>
internal sealed class StreetWeather
{
    private float _fall;
    private readonly ShaderMaterial _pavement;
    private float _lastRain = -1;
    private readonly StreetWear _wear = new();
    private readonly Viewport _view;

    private readonly record struct Roof(Vector3 Center, Basis Local, Vector3 Half);
    private readonly List<Roof> _roofs = [], _nearby = new(64);
    private Vector3? _center;

    // As with the climb's dust, reuse one particle batch and one transform buffer.
    private const int Count = 384;
    private readonly Vector3[] _seeds = new Vector3[Count];
    private readonly float[] _buffer = new float[Count * 12];
    private readonly MultiMesh _rain = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        Mesh = new BoxMesh { Size = new(.009f, .103f, .009f) },
        InstanceCount = Count,
        VisibleInstanceCount = 0
    };

    internal StreetWeather(Node3D root)
    {
        _view = root.GetViewport();
        var ground = root.GetNode<StaticBody3D>("CityGround");
        _pavement = (ShaderMaterial)ground.GetChild<MeshInstance3D>(0).MaterialOverride;
        foreach (var child in root.GetChildren())
        {
            if (child is StaticBody3D { CollisionLayer: 1 } block)
                foreach (var part in block.GetChildren())
                    if (part is CollisionShape3D { Shape: BoxShape3D box } wall
                        && box.Size is { X: >= 4, Y: >= 4, Z: >= 4 })
                    {
                        // House and outfitter solids include the upper floor. Allow for
                        // their projecting balconies, awnings and rear courtyard eaves.
                        var pose = block.Transform * wall.Transform;
                        _roofs.Add(new(pose.Origin with { Y = 0 }, pose.Basis.Transposed(),
                            box.Size * .5f + new Vector3(.25f, 0, 1.4f)));
                    }
        }

        var rng = new Random(645);
        for (int i = 0; i < Count; i++)
        {
            _seeds[i] = new(rng.NextSingle() * 18, rng.NextSingle() * 7, rng.NextSingle() * 18);
            _buffer[i * 12] = _buffer[i * 12 + 5] = _buffer[i * 12 + 10] = 1;
        }
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "StreetRain",
            Multimesh = _rain,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = new(.75f, .84f, .91f, .27f)
            }
        });
    }

    internal void Step(float dt, Vector3 viewer, CityDay day, bool sheltered = false)
    {
        // ShopRoom drives its own light and fan from the shared Valley.Day.
        var eye = _view.GetCamera3D()?.GlobalPosition ?? viewer;
        _wear.Stream(eye, _pavement);
        // Keep rain around the active lens horizontally. Anchor its vertical
        // cycle at the feet or chassis, even when the chase lens rises overhead.
        // For remote inspection shots estimate a standing eye above the pavement.
        viewer = eye with { Y = eye.DistanceSquaredTo(viewer) < 144 ? viewer.Y : eye.Y - 1.65f };
        if (day.Rain != _lastRain)
        {
            _lastRain = day.Rain;
            _pavement.SetShaderParameter("rain", _lastRain);
        }
        int drops = (int)(day.Rain * Count);
        if (drops > 0 && !sheltered) FindRoofs(viewer with { Y = 0 });
        if (sheltered || drops == 0)
        {
            if (_rain.VisibleInstanceCount != 0) _rain.VisibleInstanceCount = 0;
            return;
        }
        DrawRain(dt, viewer, drops);
    }

    private void FindRoofs(Vector3 viewer)
    {
        if (_center is { } center && viewer.DistanceSquaredTo(center) <= 16) return;
        _center = viewer;
        _nearby.Clear();
        foreach (var roof in _roofs)
        {
            // Nine metres of drops plus four metres before the next refresh.
            var local = roof.Local * (viewer - roof.Center);
            if (Math.Abs(local.X) <= roof.Half.X + 13 && Math.Abs(local.Z) <= roof.Half.Z + 13)
                _nearby.Add(roof);
        }
    }

    private bool Covered(Vector3 point)
    {
        // The arrivals hall's render-only canopy continues across the kerb.
        if (point.X is >= 656.4f and <= 689 && Math.Abs(point.Z - 150) <= 42.5f) return true;
        foreach (var roof in _nearby)
        {
            var local = roof.Local * (point - roof.Center);
            if (Math.Abs(local.X) <= roof.Half.X && Math.Abs(local.Z) <= roof.Half.Z) return true;
        }
        return false;
    }

    private void DrawRain(float dt, Vector3 viewer, int drops)
    {
        // Wrap in world space so the showers stay put when the viewer walks or turns.
        _fall = (_fall + 8 * dt) % 7;
        int shown = 0;
        for (int i = 0; i < drops; i++)
        {
            var seed = _seeds[i];
            float x = Mathf.Wrap(seed.X - viewer.X, -9f, 9f);
            float z = Mathf.Wrap(seed.Z - viewer.Z, -9f, 9f);
            float d = x * x + z * z;
            if (d is < 1 or > 81) continue;
            var p = viewer + new Vector3(x, Mathf.Wrap(seed.Y - _fall - viewer.Y, -1.6f, 5.4f), z);
            if (Covered(p)) continue;
            int row = shown++ * 12;
            _buffer[row + 3] = p.X;
            _buffer[row + 7] = p.Y;
            _buffer[row + 11] = p.Z;
        }
        _rain.Buffer = _buffer;
        _rain.VisibleInstanceCount = shown;
    }
}

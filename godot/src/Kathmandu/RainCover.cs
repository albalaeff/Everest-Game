using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Everest.Core.Kathmandu;
using Godot;

namespace Everest.Kathmandu;

/// <summary>A local overhead height atlas. The same texel shelters cloth, pavement,
/// drops, footsteps and the listener. Never modify a collision shape for rain.</summary>
internal sealed class RainCover
{
    private const int Pixels = 256, Span = 48, Tile = 32;
    private const float Scale = (float)Pixels / Span, Open = -10000;
    private readonly record struct Roof(Vector3 At, Vector2 Out, float Wide, float Deep, float Rise);
    private readonly Dictionary<(int, int), List<Roof>> _tiles = [];
    private readonly List<Roof> _eaves = [];
    private readonly byte[] _data = new byte[Pixels * Pixels * sizeof(float)];
    private ImageTexture? _map;
    private Vector2 _corner;

    private static int Cell(float v) => (int)MathF.Floor(v / Tile);

    // At is the middle in plan, at the low edge's height. Out points to the street.
    internal void Add(Vector3 at, Basis axes, float width, float depth, float rise = 0)
    {
        var key = (Cell(at.X), Cell(at.Z));
        if (!_tiles.TryGetValue(key, out var roofs)) _tiles[key] = roofs = [];
        roofs.Add(new(at, new(axes.Z.X, axes.Z.Z), width / 2, depth / 2, rise));
    }

    internal void Build(Node3D root, Vector3 centre)
    {
        foreach (var child in root.GetChildren())
        {
            if (child is not StaticBody3D { CollisionLayer: 1 } block) continue;
            foreach (var part in block.GetChildren())
            {
                if (part is not CollisionShape3D { Shape: BoxShape3D box } wall) continue;
                var size = box.Size;
                if (size.X < 1.6f || size.Z < 1.6f || size.Y < 2.1f) continue;
                var pose = block.Transform * wall.Transform;
                // Inset a little so the vertical facade itself can catch rain.
                Add(pose.Origin + Vector3.Up * (size.Y / 2), pose.Basis, size.X - .18f, size.Z - .18f);
            }
        }
        Add(new(672.7f, 5.6f, 150), Basis.Identity, 32.6f, 85);
        foreach (var x in BoudhaSquare.Niches)
            Add(centre + new Vector3(x, 2.1f, -BoudhaPlan.Plinths[0].Out - .28f), Basis.Identity, 1.13f, .72f);
        foreach (var i in BoudhaSquare.Corners)
        {
            var axes = new Basis(Vector3.Up, (i + .5f) * Mathf.Tau / BoudhaPlan.Sides);
            Add(centre + axes.Z * (BoudhaSquare.PierOut - .2f) + Vector3.Up * 2.1f, axes, .96f, .86f);
        }
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            var axes = new Basis(Vector3.Up, i * Mathf.Tau / BoudhaPlan.Sides);
            var mid = centre + axes.Z * (BoudhaPlan.Wall - BoudhaPlan.Thick / 2) + Vector3.Up * BoudhaPlan.WallHigh;
            if (i != BoudhaPlan.North) Add(mid, axes, BoudhaPlan.Side, BoudhaPlan.Thick);
            else
            {
                float wing = BoudhaPlan.Half - BoudhaPlan.Gate;
                var offset = axes.X * (BoudhaPlan.Gate + wing / 2);
                Add(mid - offset, axes, wing, BoudhaPlan.Thick);
                Add(mid + offset, axes, wing, BoudhaPlan.Thick);
            }
        }
    }

    internal void Stream(Vector3 eye)
    {
        // Hysteresis keeps camera bob on a cell boundary from triggering uploads.
        var corner = new Vector2(eye.X, eye.Z) - Vector2.One * (Span / 2);
        var delta = (corner - _corner).Abs();
        if (_map != null && delta.X <= 4 && delta.Y <= 4) return;
        corner = corner.Snapped(Vector2.One * 6);
        _corner = corner;
        _eaves.Clear();
        System.Span<float> heights = MemoryMarshal.Cast<byte, float>(_data.AsSpan());
        heights.Fill(Open);
        // Include adjacent plots even when only an eave overhangs this window.
        for (int x = Cell(corner.X - 48); x <= Cell(corner.X + Span + 48); x++)
            for (int z = Cell(corner.Y - 48); z <= Cell(corner.Y + Span + 48); z++)
                if (_tiles.TryGetValue((x, z), out var roofs))
                    foreach (var roof in roofs) Stamp(roof, heights);
        using var image = Image.CreateFromData(Pixels, Pixels, false, Image.Format.Rf, _data);
        if (_map == null)
        {
            _map = ImageTexture.CreateFromImage(image);
            RenderingServer.GlobalShaderParameterSet("city_roof_map", _map);
        }
        else _map.Update(image);
        RenderingServer.GlobalShaderParameterSet("city_roof_window", new Vector3(corner.X, corner.Y, 1f / Span));
    }

    private void Stamp(in Roof roof, System.Span<float> heights)
    {
        var centre = (new Vector2(roof.At.X, roof.At.Z) - _corner) * Scale;
        var axis = roof.Out;
        var bounds = (axis.Abs() * roof.Deep + axis.Orthogonal().Abs() * roof.Wide) * Scale;
        int x0 = Math.Max(0, (int)(centre.X - bounds.X)), z0 = Math.Max(0, (int)(centre.Y - bounds.Y));
        int x1 = Math.Min(Pixels - 1, (int)(centre.X + bounds.X)), z1 = Math.Min(Pixels - 1, (int)(centre.Y + bounds.Y));
        if (x1 < x0 || z1 < z0) return;
        if (roof.Rise > 0) _eaves.Add(roof);
        for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                var offset = (new Vector2(x + .5f, z + .5f) - centre) / Scale;
                float along = axis.Dot(offset);
                if (Math.Abs(along) > roof.Deep || Math.Abs(axis.Cross(offset)) > roof.Wide) continue;
                int index = z * Pixels + x;
                float y = roof.At.Y + roof.Rise * (.5f - along / (2 * roof.Deep));
                heights[index] = Math.Max(heights[index], y);
            }
    }

    internal float Height(Vector3 at)
    {
        var uv = (new Vector2(at.X, at.Z) - _corner) * Scale;
        if (_map == null || uv.X < 0 || uv.Y < 0 || uv.X >= Pixels || uv.Y >= Pixels) return Open;
        return MemoryMarshal.Cast<byte, float>(_data)[(int)uv.Y * Pixels + (int)uv.X];
    }

    internal Vector3? Eave(Vector3 at)
    {
        float nearest = 12 * 12;
        Vector3? point = null;
        foreach (var roof in _eaves)
        {
            var edge = roof.At + new Vector3(roof.Out.X, 0, roof.Out.Y) * (roof.Deep + .15f);
            float d = at.DistanceSquaredTo(edge);
            if (d < nearest) (nearest, point) = (d, edge);
        }
        return point;
    }

    internal void Release()
    {
        RenderingServer.GlobalShaderParameterSet("city_roof_window", Vector3.Zero);
        RenderingServer.GlobalShaderParameterSet("city_roof_map", default(Rid));
        _map?.Dispose();
        _map = null;
    }
}

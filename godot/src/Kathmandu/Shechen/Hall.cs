using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

/// <summary>Assembly room measured from the centre of the inner door, looking down -Z.
/// Dimensions and photographic limits in docs/shechen-hall.md.</summary>
internal sealed partial class Hall
{
    private enum Skin { Lacquer, Leaf, Silk, Wool, Stone, Brocade, Wick, Timber }
    private readonly Node3D _root;
    private readonly StaticBody3D _solid = new() { Name = "ShechenHall", CollisionLayer = 1 };
    private readonly Dictionary<Mesh, List<(Transform3D Pose, Color Colour)>> _pieces = [];
    private readonly List<(SpotLight3D Light, float Energy, bool Day)> _pools = [];
    private readonly BoxMesh _box = new();
    private readonly CylinderMesh _disc = new() { Height = 1, RadialSegments = 32, Rings = 1 };
    private readonly SphereMesh _bud = new() { RadialSegments = 12, Rings = 6 };
    private readonly Color _red = new("a33020"), _ox = new("671921"), _lapis = new("193660"),
        _jade = new("217e72"), _gold = new("f3bb54"), _cream = new("f6dec1"),
        _yellow = new("ed9826"), _pine = new("1e3734"), _oak = new("70341e");

    internal Hall(Node3D root, Texture2D grain)
    {
        _root = root;
        _plaster = grain;
        _root.AddChild(_solid);
        Beams();
        Seats();
        Altar();
        Paintings();
        _ = new Sculptures(root);
        // Diffuse sky arriving at the window reveals. The city's directional
        // source and the real gaps in the masonry still cast the sun patches.
        Light(new(0, 7.35f, -5.26f), new(0, 1, -11), 13, 49, 3.5f, true);
        foreach (int side in new[] { -1, 1 })
        {
            Light(new(side * 12.78f, 3.35f, -8), new(side * 8, .4f, -8.6f), 8, 52, 2.2f, true);
            Light(new(side * 6.75f, 7.45f, -13), new(side * 2, 1, -12.5f), 11, 48, 2.6f, true);
        }
        SetLight(1, false);
        Bake(grain);
    }

    private void Light(Vector3 at, Vector3 target, float range, float angle, float energy, bool day)
    {
        var spot = new SpotLight3D
        {
            Transform = new(Basis.LookingAt(target - at), at), SpotRange = range, SpotAngle = angle,
            SpotAngleAttenuation = 1.26f, SpotAttenuation = .83f, LightSpecular = day ? .22f : .67f,
            LightColor = day ? new("deeaff") : new("ffe3ac"),
            DistanceFadeEnabled = true, DistanceFadeBegin = 37, DistanceFadeLength = 17
        };
        _root.AddChild(spot);
        _pools.Add((spot, energy, day));
    }

    internal void SetLight(float daylight, bool outage)
    {
        foreach (var (light, energy, day) in _pools)
            light.LightEnergy = energy * (day ? daylight : outage ? 0 : 1);
    }

    private void Block(Vector3 at, Vector3 size) =>
        _solid.AddChild(new CollisionShape3D { Position = at, Shape = new BoxShape3D { Size = size } });

    private void Piece(Vector3 at, Vector3 size, Color tint, Skin skin = Skin.Lacquer,
        Mesh? shape = null, float yaw = 0, float roll = 0)
    {
        var mesh = shape ?? _box;
        if (!_pieces.TryGetValue(mesh, out var batch)) _pieces[mesh] = batch = [];
        tint.A = (int)skin / 15f;
        var frame = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Back, roll);
        batch.Add((new(frame * Basis.FromScale(size), at), tint));
    }

    private void Bake(Texture2D grain)
    {
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shechen_hall.gdshader") };
        paint.SetShaderParameter("grain", grain);
        paint.SetShaderParameter("base_height",_root.GlobalPosition.Y);
        paint.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        foreach (var (mesh, parts) in _pieces)
        {
            var batch = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
                Mesh = mesh, InstanceCount = parts.Count
            };
            for (int i = 0; i < parts.Count; i++)
            {
                batch.SetInstanceTransform(i, parts[i].Pose);
                batch.SetInstanceColor(i, parts[i].Colour);
            }
            _root.AddChild(new MultiMeshInstance3D
            {
                Multimesh = batch, MaterialOverride = paint, VisibilityRangeEnd = 68,
                CastShadow = mesh == _bud ? GeometryInstance3D.ShadowCastingSetting.Off :
                    GeometryInstance3D.ShadowCastingSetting.On
            });
        }
        _pieces.Clear();
    }

    private void Beams()
    {
        void Ceiling(Vector3 centre, Vector3 size)
        {
            Piece(centre, size, _ox, Skin.Timber);
            Block(centre, size);
        }
        Ceiling(new(0, 5.06f, -2.5f), new(26, .12f, 5));
        Ceiling(new(0, 9.56f, -13.5f), new(14, .12f, 17));
        foreach (int side in new[] { -1, 1 })
        {
            Ceiling(new(10 * side, 5.06f, -13.5f), new(6, .12f, 17));
            Piece(new(7 * side, 4.74f, -13.5f), new(.52f, .52f, 17), _red);
            Piece(new(7 * side, 4.53f, -13.5f), new(.55f, .11f, 17), _jade);
            Piece(new(7 * side, 4.47f, -13.5f), new(.56f, .04f, 17), _gold, Skin.Leaf);
            foreach (float z in new[] { -5, -10, -15, -20 })
                Column(7 * side, z);
            Column(2.45f * side, -5);
            for (int i = 0; i < 20; i++)
                Piece(new(side * 10.1f, 4.91f, -5.37f - i * .85f), new(5.8f, .18f, .15f), _red);
        }
        for (int i = 0; i < 15; i++)
            Piece(new(-12.25f + 1.75f * i, 4.87f, -2.45f), new(.19f, .26f, 4.9f), _red);
        Piece(new(0, 4.72f, -5), new(25.98f, .53f, .48f), _red);
        Piece(new(0, 4.49f, -5), new(26, .09f, .52f), _jade);
        Piece(new(0, 4.435f, -5), new(26, .025f, .54f), _gold, Skin.Leaf);
        for (int i = 0; i < 11; i++)
        {
            float z = -5.61f - i * 1.58f;
            Piece(new(0, 9.32f, z), new(14, .36f, .24f), _red);
            Piece(new(0, 9.13f, z), new(14, .05f, .26f), _jade);
        }
        for (int i = 0; i < 9; i++)
            Piece(new(-6.4f + 1.6f * i, 9.42f, -13.5f), new(.22f, .16f, 17), _lapis);
        foreach (int side in new[] { -1, 1 })
            for (int i = 0; i < 3; i++)
                Pendant(side * (i == 1 ? 5.95f : 5.52f), -7.19f - i * 3.16f, i + (side + 1) * 2);
    }

    private void Column(float x, float z)
    {
        Vector3 At(float y) => new(x, y, z);
        Block(At(2.23f), new(.632f, 4.46f, .632f));
        Block(At(.18f), new(.76f, .36f, .76f));
        Block(At(3.91f), new(1.29f, .39f, .836f));
        Block(At(4.275f), new(2.13f, .354f, 1.1f));
        Piece(At(.12f), new(.75f, .24f, .75f), new("9a8977"), Skin.Stone);
        Piece(At(.29f), new(.66f, .1f, .66f), _pine);
        Piece(At(2.08f), new(.56f, 3.48f, .56f), _red);
        foreach (float y in new[] { .4f, .61f, 3.24f, 3.55f })
        {
            Piece(At(y), new(.584f, .066f, .584f), _lapis);
            Piece(At(y + .044f), new(.598f, .022f, .598f), _gold, Skin.Leaf);
        }
        for (int k = 0; k < 4; k++)
        {
            float yaw = k * PI * .5f;
            Vector3 Face(float dx, float y, float dz) => At(y) + new Vector3(dx, 0, dz).Rotated(Vector3.Up, yaw);
            Piece(Face(0, 1.917f, .285f), new(.37f, 2.54f, .022f), _jade, Skin.Brocade, yaw: yaw);
            foreach (int s in new[] { -1, 1 })
                Piece(Face(s * .204f, 1.91f, .286f), new(.022f, 2.53f, .028f), _gold, Skin.Leaf, yaw: yaw);
            for (int i = 0; i < 3; i++)
            {
                float y = 1.11f + i * .79f;
                Piece(Face(0, y, .301f), new(.24f, .24f, .016f), _lapis, yaw: yaw, roll: PI / 4);
                for (int j = 0; j < 8; j++)
                {
                    float a = PI * j / 4;
                    Piece(Face(-.077f * Sin(a), y + .077f * Cos(a), .316f),
                        new(.046f, .104f, .025f), j % 2 == 0 ? _gold : _cream, Skin.Leaf, _bud, yaw, a);
                }
                Piece(Face(0, y, .323f), new(.06f, .06f, .034f), _red, shape: _bud, yaw: yaw);
            }
        }
        for (int i = 0; i < 6; i++)
        {
            var size = new Vector3(.73f + i * .28f, .122f, .68f + i * .085f);
            Piece(At(3.775f + i * .122f), size, i switch { 1 or 4 => _jade, 2 => _lapis, _ => _red });
            Piece(At(3.824f + i * .122f), size with { Y = .026f, Z = size.Z + .022f }, _gold, Skin.Leaf);
        }
    }
}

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
        Light(new(0, 7.35f, -5.26f), new(0, 1, -11), 14, 53, 4.8f, true);
        foreach (int side in new[] { -1, 1 })
        {
            Light(new(side * 12.78f, 3.35f, -8), new(side * 8, .4f, -8.6f), 9, 55, 3.55f, true);
            Light(new(side * 12.78f, 3.52f, -13), new(side * 8.45f, .82f, -13.8f), 9, 55, 3.1f, true);
            Light(new(side * 9.3f, 3.59f, -.3f), new(side * 6.83f, .46f, -4), 8, 62, 3.7f, true);
            Light(new(side * 6.75f, 7.45f, -13), new(side * 2, 1, -12.5f), 12, 56, 3.45f, true);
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
            LightColor = day ? new("f4f6ff") : new("ffe3ac"),
            DistanceFadeEnabled = true, DistanceFadeBegin = 37, DistanceFadeLength = 17
        };
        _root.AddChild(spot);
        _pools.Add((spot, energy, day));
    }

    internal void SetLight(float daylight, bool outage)
    {
        // The high window ledges catch skylight. Keep the bounce on the
        // painted work proportional to the same sky, including outages.
        float bounce = .25f * daylight + (outage ? 0 : .04f);
        if (Abs(_lastBounce - bounce) > .001f)
        {
            _lastBounce = bounce;
            foreach (var paint in _pigments) paint.EmissionEnergyMultiplier = bounce;
        }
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
        paint.SetShaderParameter("silk_flowers", GD.Load<Texture2D>("res://textures/shechen/silk_flowers.svg"));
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
                Multimesh = batch, MaterialOverride = paint, VisibilityRangeEnd = _altarClose.Contains(mesh) ? 22 : 68,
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
            // The coffer ribs project below the boards. Looking straight
            // down raises the shoulder camera to their level over the aisles.
            const float ribs = .172f;
            Block(centre - Vector3.Up * (ribs / 2), size + Vector3.Up * ribs);
        }
        Ceiling(new(0, 5.06f, -2.5f), new(26, .12f, 5));
        Ceiling(new(0, 9.56f, -13.5f), new(14, .12f, 17));
        Coffers(new(0, 5, -2.39f), 25.74f, 4.56f, 15, 3);
        Coffers(new(0, 9.5f, -13.51f), 13.79f, 15.8f, 9, 10);
        Frieze(new(0, 4.72f, -5), 25.98f, .55f, .5f, 0);
        foreach (int side in new[] { -1, 1 })
        {
            Ceiling(new(10 * side, 5.06f, -13.5f), new(6, .12f, 17));
            Coffers(new(10.1f * side, 5, -13.57f), 5.5f, 16.44f, 4, 11);
            Frieze(new(7 * side, 4.72f, -13.625f), 16.75f, .548f, .52f, PI / 2);
            foreach (float z in new[] { -5, -10, -15, -20 })
                Column(7 * side, z, longitudinal: z < -5);
            Column(2.45f * side, -5);
        }
        // The hanging silks finish on the cross beams below the coffer grid.
        for (int i = 0; i < 11; i++)
            Frieze(new(0, 9.312f, -5.61f - i * 1.58f), 14, .376f, .246f, 0);
        foreach (int side in new[] { -1, 1 })
            for (int i = 0; i < 3; i++)
                Pendant(side * (i == 1 ? 5.95f : 5.52f), -7.19f - i * 3.16f, i + (side + 1) * 2);
        HangJoinery();
    }

    private void Column(float x, float z, bool longitudinal = false)
    {
        // Follow the central crossbeam at the doorway and the return beams
        // down the aisles. The upper camera solids turn with the carved arms.
        float along = longitudinal ? PI / 2 : 0;
        Vector3 At(float y) => new(x, y, z);
        Vector3 Arms(float w, float h, float d) => longitudinal ? new(d,h,w) : new(w,h,d);
        Block(At(2.23f), new(.632f, 4.46f, .632f));
        Block(At(.18f), new(.76f, .36f, .76f));
        Block(At(3.91f), Arms(1.29f, .39f, .836f));
        Block(At(4.275f), Arms(2.13f, .354f, .84f));
        Piece(At(.116f), new(.75f, .232f, .75f), new("a09685"), Skin.Stone);
        Piece(At(.257f), new(.704f, .05f, .704f), _cream, Skin.Stone);
        Piece(At(.311f), new(.655f, .058f, .655f), _pine);
        Piece(At(2.04f), new(.56f, 3.4f, .56f), new("ae253a"));
        void Band(float y, float width, float height, Color dye, Skin skin = Skin.Lacquer) =>
            Piece(At(y), new(width, height, width), dye, skin);
        Band(.38f, .61f, .084f, _jade);
        Band(.439f, .618f, .034f, _gold, Skin.Leaf);
        Band(.528f, .589f, .144f, _lapis);
        Band(.613f, .602f, .026f, _cream);
        Band(.639f, .613f, .026f, _gold, Skin.Leaf);
        Band(3.54f, .587f, .045f, _gold, Skin.Leaf);
        Band(3.609f, .61f, .093f, _lapis);
        Band(3.67f, .62f, .029f, _gold, Skin.Leaf);
        Band(3.708f, .63f, .047f, _jade);
        Piece(At(3.786f), new(.744f, .11f, .766f), _lapis, yaw:along);
        Piece(At(3.747f), new(.76f, .029f, .781f), _gold, Skin.Leaf, yaw:along);
        _capitals.Add(new(new Basis(Vector3.Up, along), At(4.446f)));
        for (int k = 0; k < 4; k++)
        {
            float yaw = k * PI * .5f;
            var face = new Basis(Vector3.Up, yaw);
            Vector3 Front(float dx, float y, float dz) => At(y) + face * new Vector3(dx, 0, dz);
            var crown = Front(0, 2.97f, .283f);
            _shafts.Add(new(face * Basis.FromScale(new(.556f, 1.112f, 1)), crown));
            Piece(crown, Vector3.One, _gold, Skin.Leaf, _shaftLeaves, yaw);
            // The long pinstriping stops below the central painted pendant.
            for (int n = -1; n <= 1; n++)
            {
                float high = n == 0 ? 2.996f : 2.884f;
                Piece(Front(n * .088f, (high + .788f) / 2, .286f),
                    new(.008f, high - .788f, .009f), _gold, Skin.Leaf, yaw: yaw);
                Piece(Front(n * .088f, high, .285f), new(.013f, .047f, .01f), _cream, shape: _bud, yaw: yaw);
            }
            for (int n = -3; n <= 3; n++)
            {
                float u = n * .086f;
                Piece(Front(u, 3.61f, .303f), new(.052f, .061f, .023f), _cream, shape: _bud, yaw: yaw);
                Piece(Front(u, .532f, .296f), new(.066f, .093f, .024f), _jade, shape: _bud, yaw: yaw);
                Piece(Front(u, .531f, .304f), new(.039f, .06f, .019f), _gold, Skin.Leaf, _bud, yaw);
            }
        }
    }
}

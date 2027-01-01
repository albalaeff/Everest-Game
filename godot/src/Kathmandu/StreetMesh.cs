using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu;

internal enum Finish { Paint, Brick, Glass, Tar, Shutter, Stone, Tile, Leaves, Lamp, Stucco, Fabric, Street, Soil, Lettering, Window, Joinery }

/// <summary>Batch static detail by block and range. Each block uses one material, including
/// the masonry, shutters, glazing and metal fittings. Collision is separate from trim.</summary>
internal sealed class StreetMesh
{
    internal static readonly Color Ink = new("27272c"), White = new("efe5cf"), Gold = new("e5a945"),
        Wood = new("5e342a"), Red = new("ad4535"), Glass = new("33414a");
    private readonly Node3D _root;
    private readonly ShaderMaterial _surface;
    internal ShaderMaterial Surface => _surface;
    internal Wayfinding Lettering { get; }
    internal Texture2D Grain { get; }
    internal Texture2D Signs { get; } = GD.Load<Texture2D>("res://textures/kt_signs.svg");
    /// <summary>Nothing is placed while this is set.</summary>
    internal bool Mute { get; set; }
    private readonly Mesh _box = new BoxMesh();
    private readonly Mesh _drum = new CylinderMesh { RadialSegments = 16, Rings = 1, Height = 1 };
    private readonly Mesh _sphere = new SphereMesh { RadialSegments = 16, Rings = 8 };
    private readonly Dictionary<(int, int, Mesh, int), List<(Transform3D, Color, float Sill, int Print, string? Maker)>> _blocks = [];
    private readonly Dictionary<(int, int), StaticBody3D> _walls = [];
    private readonly int _range;
    internal float Offset { get; private set; }
    internal void Level(float y) => Offset = y;
    internal float Sill { get; set; }
    public int Pieces { get; private set; }
    internal readonly List<ValleyFlora.Planting> Plantings = [];

    internal void Plant(Vector3 foot, float height, float radius = 0, Vector3 along = default)
    {
        if (!Mute) Plantings.Add(new(foot + Vector3.Up * Offset, along, height, radius));
    }

    internal StreetMesh(Node3D root, int range)
    {
        _root = root;
        _range = range;
        Lettering = new(root);
        _surface = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/kathmandu.gdshader") };
        _surface.SetShaderParameter("facade_range", (float)range);
        _surface.SetShaderParameter("grain", Grain = Noise());
        _surface.SetShaderParameter("signs", Signs);
        _surface.SetShaderParameter("fabric_scan", GD.Load<TextureLayered>("res://climbers/cloth/cloth.jpg"));
        _surface.SetShaderParameter("stone_cut", GD.Load<Texture2D>("res://textures/rock_albedo.jpg"));
        _surface.SetShaderParameter("joinery", GD.Load<Texture2D>("res://textures/kt_joinery.svg"));
        _surface.SetShaderParameter("brick", GD.Load<Texture2D>("res://textures/kt_brick.jpg"));
        _surface.SetShaderParameter("asphalt", GD.Load<Texture2D>("res://textures/kt_asphalt.jpg"));
        _surface.SetShaderParameter("shutter", GD.Load<Texture2D>("res://textures/kt_shutter.jpg"));
        _surface.SetShaderParameter("plaster", GD.Load<Texture2D>("res://textures/kt_plaster.jpg"));
    }

    /// <summary>The grain every surface of the city is mottled with.</summary>
    internal static ImageTexture Noise()
    {
        var pixels = new byte[128 * 128 * 3];
        new Random(809).NextBytes(pixels);
        var noise = Image.CreateFromData(128, 128, false, Image.Format.Rgb8, pixels);
        noise.GenerateMipmaps();
        return ImageTexture.CreateFromImage(noise);
    }

    public void Add(Mesh mesh, Vector3 p, Vector3 size, Color color, Basis basis, Finish kind, int range, int print = 0)
    {
        if (Mute) return;
        var key = ((int)Math.Floor(p.X / 72), (int)Math.Floor(p.Z / 72), mesh, range);
        if (!_blocks.TryGetValue(key, out var batch)) _blocks.Add(key, batch = []);
        color.A = (int)kind / 15f;
        p.Y += Offset;
        batch.Add((new Transform3D(basis * Basis.FromScale(size), p), color, Sill + Offset, print, Houses.Seams.Maker()));
        Pieces++;
    }

    public void Box(Vector3 p, Vector3 size, Color color, float yaw = 0, Finish kind = Finish.Paint,
        int range = 1, bool solid = false)
    {
        var basis = new Basis(Vector3.Up, yaw);
        Add(_box, p, size, color, basis, kind, range);
        if (solid) Wall(p, size, yaw);
    }

    // Encode bay count and course in centimetres for the facade impostor.
    // The west/east ends use the local mesh axes, even on a diagonal parcel.
    internal void Shell(Vector3 centre, Vector3 size, Color tint, float yaw, Finish finish,
        float course, int bays, bool street)
    {
        int profile = (street ? 10000 : 0) + bays * 1000 + Mathf.RoundToInt(course * 100);
        Add(_box, centre, size, tint, new Basis(Vector3.Up, yaw), finish, 0, -profile);
        Wall(centre, size, yaw);
    }

    internal void Trim(Vector3 centre, Vector3 size, float yaw, Color tint, int strip, int range = 2) =>
        Add(_box, centre, size, tint, new Basis(Vector3.Up, yaw), Finish.Joinery, range, strip);

    private readonly List<Vector3> _occlusion = [];
    private readonly List<int> _indices = [];

    // A conservative closed hull inside the permanent shell. Leave shop rooms,
    // rooftop terraces and overhanging balconies out of the depth buffer.
    internal void Occlude(Vector3 p, Vector3 size, float yaw)
    {
        int start = _occlusion.Count;
        var half = size * .5f - Vector3.One * .12f;
        for (int i = 0; i < 8; ++i)
        {
            var v = new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y,
                (i & 4) == 0 ? -half.Z : half.Z);
            _occlusion.Add(p + Vector3.Up * Offset + v.Rotated(Vector3.Up, yaw));
        }
        void Face(int a, int b, int c, int d)
        {
            _indices.AddRange([start+a, start+b, start+c, start+a, start+c, start+d]);
        }
        Face(0,1,3,2); Face(4,6,7,5); Face(0,2,6,4);
        Face(1,5,7,3); Face(0,4,5,1); Face(2,3,7,6);
    }

    public void Wall(Vector3 p, Vector3 size, float yaw = 0, bool floor = false)
    {
        if (Mute) return;
        var key = floor ? (-100, -100) : ((int)Math.Floor(p.X / 72), (int)Math.Floor(p.Z / 72));
        if (!_walls.TryGetValue(key, out var body))
        {
            _walls[key] = body = new StaticBody3D { CollisionLayer = floor ? 2u : 1u };
            _root.AddChild(body);
        }
        body.AddChild(new CollisionShape3D
        {
            Position = p + Vector3.Up * Offset,
            Rotation = Vector3.Up * yaw,
            Shape = new BoxShape3D { Size = size }
        });
    }

    internal void Pitch(Vector3 p, Vector3 size, Basis basis, Color c, Finish finish) =>
        Add(_box,p,size,c,basis,finish,0);

    public void Ball(Vector3 p, Vector3 size, Color color, int range = 1, Finish kind = Finish.Paint) =>
        Add(_sphere, p, size, color, Basis.Identity, kind, range);

    public void Drum(Vector3 p, float diameter, float height, Color color, int range = 1) =>
        Add(_drum, p, new(diameter, height, diameter), color, Basis.Identity, Finish.Paint, range);

    public void Beam(Vector3 a, Vector3 b, float width, Color color, int range = 2, float height = 0)
    {
        var axis = b - a;
        var basis = Basis.LookingAt(axis, Math.Abs(axis.Normalized().Y) > .99f ? Vector3.Forward : Vector3.Up);
        Add(_box, (a + b) / 2, new(width, height == 0 ? width : height, axis.Length()), color, basis, Finish.Paint, range);
    }

    // Print directly on the case. Its two sides share a slot but read in opposite directions.
    internal void Board(Vector3 centre, float yaw, Vector3 size, Color rim, int slot, bool projecting = false) =>
        Add(_box, centre, size, rim, new Basis(Vector3.Up, yaw), Finish.Lettering, 1, slot + (projecting ? 40 : 0));

    public void Sign(Vector3 position, float angle, string text, float height, Color color, float distance = 48)
    {
        _root.AddChild(new Label3D
        {
            Text = text,
            Position = position + Vector3.Up * Offset,
            Rotation = Vector3.Up * angle,
            FontSize = 56,
            Font = GD.Load<Font>(text[0] >= '\u0900' && text[0] <= '\u097f' ?
                "res://fonts/NotoSansDevanagari.ttf" : "res://fonts/Inter.ttf"),
            PixelSize = height / 50,
            Modulate = color,
            OutlineSize = 0,
            Shaded = false,
            VisibilityRangeEnd = distance,
            DoubleSided = false
        });
    }

    /// <summary>Every box of the streets and landmarks, for the seam check.</summary>
    internal void Trace(Houses.Seams seams)
    {
        int piece = 0;
        foreach (var ((_, _, mesh, _), pieces) in _blocks)
        {
            if (mesh != _box) continue;
            foreach (var (at, color, sill, print, maker) in pieces)
            {
                piece--;
                seams.Box("Street " + maker, piece, HashCode.Combine(color, sill, print), at);
            }
        }
    }

    // Godot measures the end range from the batch centre, not its closest
    // window, sign or bollard. Protect the near edge without pushing every
    // high-quality cell further away. Zero is the permanent skyline.
    internal static float EndRange(MultiMesh batch, float end, float minimum) =>
        end == 0 ? 0 : Math.Max(end, minimum + batch.GetAabb().Size.Length() * .5f);

    public void Flush()
    {
        foreach (var ((_, _, mesh, range), pieces) in _blocks)
        {
            var batch = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                UseCustomData = true,
                Mesh = mesh,
                InstanceCount = pieces.Count
            };
            for (int i = 0; i < pieces.Count; i++)
            {
                batch.SetInstanceTransform(i, pieces[i].Item1);
                batch.SetInstanceColor(i, pieces[i].Item2);
                batch.SetInstanceCustomData(i, new Color(pieces[i].Sill, pieces[i].Print, 0));
            }
            float end = range switch { 0 => 0, 1 => _range, 2 => _range * .52f, _ => _range * .33f };
            _root.AddChild(new MultiMeshInstance3D
            {
                Multimesh = batch,
                MaterialOverride = _surface,
                VisibilityRangeEnd = EndRange(batch, end, range switch { 1 => 110, 2 => 64, _ => 36 }),
                CastShadow = range > 1 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On
            });
        }
        _blocks.Clear();
        if (_indices.Count == 0) return;
        var hulls = new ArrayOccluder3D();
        hulls.SetArrays(_occlusion.ToArray(), _indices.ToArray());
        _root.AddChild(new OccluderInstance3D { Name = "BuildingSolids", Occluder = hulls });
        _indices.Clear();
        _occlusion.Clear();
    }
}

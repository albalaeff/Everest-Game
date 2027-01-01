using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

/// <summary>Architectural pieces measured in a wall frame. Keep one draw per finish,
/// primitive and distance band. Only the masonry and substantial joinery obstruct movement.</summary>
internal abstract class ExteriorCraft
{
    protected enum Skin { Wood, Lime, Leaf, Iron, Incised, Glass }
    protected static readonly Color Red = new("b3362b"), Ox = new("71232a"), Beam = new("522828"),
        Ink = new("212033"), Blue = new("235985"), Jade = new("287968"), Sun = new("f5bc50"),
        Cream = new("f2d9a4"), Milk = new("e5dfcc"), Rust = new("bb5930"), Pine = new("264239");
    private readonly Dictionary<(Mesh Shape, Skin Finish, int Range), List<(Transform3D Pose, Color Dye)>> _batches = [];
    private readonly BoxMesh _block = new();
    private readonly SphereMesh _bud = new() { RadialSegments = 12, Rings = 6 };
    private readonly CylinderMesh _pole = new() { RadialSegments = 10, Rings = 1, Height = 1 };
    private readonly StaticBody3D _body = new() { Name = "ShechenWalls" };
    private readonly Node3D _root;
    private readonly Texture2D _grain, _repousse;
    protected Transform3D Frame = Transform3D.Identity;

    protected ExteriorCraft(Node3D root, Texture2D grain, Texture2D repousse)
    {
        _root = root;
        _grain = grain;
        _repousse = repousse;
        root.AddChild(_body);
    }

    protected void Solid(Vector3 p, Vector3 size) =>
        _body.AddChild(new CollisionShape3D { Transform = Frame * new Transform3D(Basis.Identity, p),
            Shape = new BoxShape3D { Size = size } });

    private void Place(Mesh shape, Vector3 p, Vector3 size, Color dye, Skin finish, int range, Basis turn)
    {
        var key = (shape, finish, range);
        if (!_batches.TryGetValue(key, out var batch)) _batches.Add(key, batch = []);
        batch.Add((Frame * new Transform3D(turn * Basis.FromScale(size), p), dye));
    }

    protected void Box(Vector3 p, Vector3 size, Color dye, Skin finish = Skin.Wood, int range = 155,
        float roll = 0, float pitch = 0) =>
        Place(_block, p, size, dye, finish, range, new Basis(Vector3.Back, roll) * new Basis(Vector3.Right, pitch));

    protected void Bud(Vector3 p, Vector3 size, Color dye, Skin finish = Skin.Wood, int range = 40, float roll = 0) =>
        Place(_bud, p, size, dye, finish, range, new Basis(Vector3.Back, roll));

    protected void Rod(Vector3 a, Vector3 b, float radius, Color dye, Skin finish = Skin.Wood, int range = 40)
    {
        var y = (b - a).Normalized();
        var x = y.Cross(Abs(y.Z) > .9f ? Vector3.Right : Vector3.Back).Normalized();
        Place(_pole, (a + b) * .5f, new(2 * radius, a.DistanceTo(b), 2 * radius), dye, finish, range,
            new Basis(x, y, x.Cross(y)));
    }

    // A half-million source triangles per repeating tile. Bake both faces of
    // each cell into the normal map, then discard the source. Coordinates
    // increase down the image here, so Y is reversed in the tangent frame.
    internal static Texture2D Repousse()
    {
        const int n = 256, cells = n * 2, stride = cells + 1;
        var source = new Vector3[stride * stride];
        for (int i = 0; i < source.Length; i++)
        {
            float x = (i % stride) / (float)cells - .5f, y = (i / stride) / (float)cells - .5f;
            float r = Sqrt(x*x + y*y), angle = Atan2(y,x);
            float petal = r - .3f - .089f*Cos(8*angle);
            float ring = r - .45f;
            float h = Exp(-640*petal*petal) + .72f*Exp(-95*r*r) + .55f*Exp(-1900*ring*ring)
                + .14f*Exp(-1700*(petal+.068f)*(petal+.068f)) + .085f*Exp(-1200*ring*ring)*Cos(64*angle);
            source[i] = new(x,y,h*.022f);
        }
        var pixels = new byte[n * n * 3];
        for (int i = 0; i < n * n; i++)
        {
            int top = (i / n * stride + i % n)*2;
            Vector3 sum = default;
            for (int j = 0; j < 4; j++)
            {
                int k = top + j % 2 + j / 2 * stride;
                var a = source[k];
                var b = source[k+1];
                var c = source[k+stride];
                var d = source[k+stride+1];
                sum += (b-a).Cross(c-a) + (c-d).Cross(b-d);
            }
            var normal = sum.Normalized();
            normal.Y = -normal.Y;
            for (int j = 0; j < 3; j++) pixels[i * 3 + j] = (byte)(127.5f * (1 + normal[j]));
        }
        using var image = Image.CreateFromData(n, n, false, Image.Format.Rgb8, pixels);
        image.GenerateMipmaps(true);
        return ImageTexture.CreateFromImage(image);
    }

    protected void Finish()
    {
        var lime = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shechen_lime.gdshader") };
        lime.SetShaderParameter("plaster", GD.Load<Texture2D>("res://textures/kt_plaster.jpg"));
        lime.SetShaderParameter("grain", _grain);
        lime.SetShaderParameter("base_height", _root.GlobalPosition.Y);
        var paint = new Dictionary<Skin, StandardMaterial3D>();
        foreach (var ((shape, skin, reach), pieces) in _batches)
        {
            if (!paint.TryGetValue(skin, out var mat))
            {
                bool metal = skin is Skin.Leaf or Skin.Incised or Skin.Iron;
                mat = paint[skin] = new()
                {
                    VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                    Roughness = skin switch { Skin.Lime => .91f, Skin.Wood => .53f, Skin.Iron => .59f,
                        Skin.Glass => .17f, _ => .345f },
                    Metallic = metal ? .72f : 0
                };
                if (skin == Skin.Incised)
                {
                    mat.NormalEnabled = true;
                    mat.NormalTexture = _repousse;
                    mat.Uv1Scale = new(7, 2, 1);
                }
                if (skin == Skin.Glass)
                {
                    mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                    mat.AlbedoColor = new Color(1, 1, 1, .24f);
                }
            }
            var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true, Mesh = shape, InstanceCount = pieces.Count };
            for (int i = 0; i < pieces.Count; i++)
            {
                mesh.SetInstanceTransform(i, pieces[i].Pose);
                mesh.SetInstanceColor(i, pieces[i].Dye);
            }
            _root.AddChild(new MultiMeshInstance3D { Multimesh = mesh, MaterialOverride = skin == Skin.Lime ? lime : mat, VisibilityRangeEnd = reach,
                CastShadow = skin == Skin.Glass || reach <= 28 ? GeometryInstance3D.ShadowCastingSetting.Off :
                    GeometryInstance3D.ShadowCastingSetting.On });
        }
        _batches.Clear();
    }

    protected void Flower(Vector3 p, float r, Color petals)
    {
        for (int k = 0; k < 8; k++)
        {
            float a = k * PI / 4;
            Bud(p + new Vector3(-Sin(a), Cos(a), 0) * (.57f * r), new(.4f * r, .93f * r, .36f * r),
                petals, Skin.Leaf, 28, a);
        }
        Bud(p + Vector3.Back * (.12f * r), new(.65f * r, .65f * r, .46f * r), Sun, Skin.Leaf, 28);
    }

    protected void Cornice(float x, float y, float z, float width, int count)
    {
        Box(new(x, y, z), new(width, .21f, .41f), Ink);
        Box(new(x, y + .124f, z), new(width + .1f, .055f, .46f), Sun, Skin.Incised);
        Box(new(x, y - .146f, z - .03f), new(width - .09f, .086f, .34f), Jade);
        for (int i = 0; i < count; i++)
        {
            float px = x + width * ((i + .5f) / count - .5f);
            Box(new(px, y, z + .09f), new(width / count * .61f, .16f, .37f), i % 2 == 0 ? Red : Blue, Skin.Wood, 72);
            Bud(new(px, y, z + .277f), new(.082f, .082f, .04f), Milk, Skin.Wood, 40);
        }
    }

    protected void Column(float x, float z, float height, bool gate)
    {
        float wing = height - .72f;
        Box(new(x, wing / 2, z), new(.56f, wing, .56f), Red);
        Solid(new(x, height / 2, z), new(.6f, height, .6f));
        Solid(new(x, wing - .15f, z), new(.89f, .45f, .89f));
        Solid(new(x, wing + .178f, z), new(1.68f, .604f, .91f));
        Solid(new(x, wing + .397f, z), new(2.68f, .564f, .86f));
        Solid(new(x, wing + .509f, z), new(3.36f, .488f, .77f));
        Box(new(x, .32f, z), new(.6f, .64f, .6f), gate ? Ox : Milk);
        int row = 0;
        float bottom = .64f;
        foreach (var dye in new[] { Sun, Jade, Sun, Red, Sun, Blue, Sun })
        {
            float thick = row % 2 == 0 ? .023f : .085f;
            Box(new(x, bottom + thick / 2, z), new(.586f, thick, .586f), dye);
            bottom += thick;
            row++;
        }
        for (int i = 0; i < 5; i++)
        {
            float w = .64f + i * .06f;
            Box(new(x, wing - .33f + .09f * i, z), new(w, .09f, w),
                i switch { 0 => Jade, 1 => Sun, 2 => Ox, 3 => Ink, _ => Jade }, i == 1 ? Skin.Incised : Skin.Wood);
        }
        for (int i = 0; i < 3; i++)
            Box(new(x, wing + .16f + i * .21f, z), new(1.35f + .68f * i, .21f, .79f + i * .006f),
                i == 1 ? Jade : Ink);
        foreach (int s in new[] { -1, 1 })
        {
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                Bud(new(x + s * (.08f + .155f * t), wing - .425f - .74f * t, z + .287f),
                    new(.19f - .127f * t, .254f, .079f), Sun, Skin.Leaf, 40, -.23f * s);
                Bud(new(x + s * (.56f + .18f * i), wing + .091f + .078f * i, z), new(.44f, .43f, .74f), Ox);
            }
            Flower(new(x + s * .62f, wing + .336f, z + .405f), .158f, Rust);
            Flower(new(x + s * .15f, wing - .505f, z + .327f), .094f, Sun);
        }
        Flower(new(x, wing + .322f, z + .42f), .262f, Sun);
    }
}

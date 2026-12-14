using System;
using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Godot;

namespace Everest.IceTools;

/// <summary>
/// What the picks and the boots do to the ice, drawn (#456, today's <c>IceStrikes</c>): the marks
/// on the ice as quads drawn from the baked craters (<c>shaders/ice-craters.gdshader</c>, drawn once
/// into a texture as the climb loads; <c>shaders/ice-mark.gdshader</c>), the chips and plates of ice
/// flying, coming down and lying on the snow, each a ragged flake lit flat, and the powder in the air
/// (<c>shaders/ice-powder.gdshader</c>), each pool one multimesh. None of it throws a shadow, as
/// today's doesn't.
/// </summary>
internal sealed partial class IceMarks : Node3D
{
    /// <summary>How big the crater texture is: four marks across, two up.</summary>
    private const int CratersWide = 1024;
    private const int CratersHigh = 512;

    /// <summary>Where the marks and the ice knocked off can be: anywhere on the Icefall.</summary>
    private static readonly Aabb Anywhere = new(new Vector3(-4000, -1000, -4000), new Vector3(8000, 4000, 8000));

    /// <summary>The way a flake of ice spalls off a face: how many corners its rim has, how long it is
    /// up for its width, how domed its back, and how thick its edge (today's <c>flake</c>).</summary>
    private readonly record struct Flake(int Corners, double Long, double Dome, double Edge);

    private ShaderMaterial _marks = null!;
    private MultiMesh _picks = null!;
    private MultiMesh _kicks = null!;
    private MultiMesh _chips = null!;
    private MultiMesh _plates = null!;
    private MultiMesh _puffs = null!;
    private SubViewport? _baking;
    private int _laid = -1;
    private bool _chipsShown;
    private bool _puffsShown;

    /// <summary>The meshes and their materials, and the craters set baking.</summary>
    public void Build()
    {
        _marks = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ice-mark.gdshader") };
        var quad = Quad();
        _picks = Pool(quad, _marks, IceScars.PickMarks, "Picks", custom: true);
        _kicks = Pool(quad, _marks, IceScars.KickMarks, "Kicks", custom: true);
        var ice = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.15f,
            MetallicSpecular = 0.6f,
        };
        _chips = Pool(FlakeMesh(new Flake(7, 0.75, 0.3, 0.08), 7), ice, IceScars.Chips, "Chips", custom: false);
        _plates = Pool(FlakeMesh(new Flake(11, 0.8, 0.24, 0.14), 3), ice, IceScars.Plates, "Plates", custom: false);
        var powder = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ice-powder.gdshader") };
        _puffs = Pool(new QuadMesh { Size = Vector2.One }, powder, IceScars.Puffs, "Powder", custom: true);
        Bake();
    }

    /// <summary>The scars as they are this frame.</summary>
    public void Draw(IceScars scars)
    {
        _marks.SetShaderParameter("now", (float)scars.Now);
        if (scars.Laid != _laid)
        {
            _laid = scars.Laid;
            Lay(_picks, scars.PickScars);
            Lay(_kicks, scars.KickScars);
        }
        var flying = Fly(_chips, scars.ChipPieces, _chipsShown);
        flying = Fly(_plates, scars.PlatePieces, _chipsShown) || flying;
        _chipsShown = flying;
        _puffsShown = Drift(scars);
    }

    /// <summary>The craters drawn once into a texture by the graphics card: a viewport drawn a single
    /// time, read back, its levels of detail made, and let go.</summary>
    private void Bake()
    {
        if (DisplayServer.GetName() == "headless")
        {
            return;
        }
        _baking = new SubViewport
        {
            Size = new Vector2I(CratersWide, CratersHigh),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };
        var canvas = new ColorRect
        {
            Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ice-craters.gdshader") },
            Size = new Vector2(CratersWide, CratersHigh),
        };
        _baking.AddChild(canvas);
        AddChild(_baking);
        RenderingServer.FramePostDraw += Baked;
    }

    private void Baked()
    {
        if (_baking is null)
        {
            return;
        }
        var image = _baking.GetTexture().GetImage();
        if (image is null || image.IsEmpty())
        {
            return;
        }
        RenderingServer.FramePostDraw -= Baked;
        image.Convert(Image.Format.Rgba8);
        image.GenerateMipmaps();
        _marks.SetShaderParameter("craters", ImageTexture.CreateFromImage(image));
        _baking.QueueFree();
        _baking = null;
    }

    public override void _ExitTree()
    {
        if (_baking is not null)
        {
            RenderingServer.FramePostDraw -= Baked;
        }
    }

    /// <summary>The marks of one pool, each in its slot: laid on the ice a hair out from it, its slot
    /// along its quad's height, and its cell of the craters, when it was made and how deep it goes.</summary>
    private static void Lay(MultiMesh pool, System.Collections.Generic.IReadOnlyList<Scar?> scars)
    {
        for (var slot = 0; slot < scars.Count; slot++)
        {
            if (scars[slot] is not { } scar)
            {
                pool.SetInstanceTransform(slot, Hidden);
                continue;
            }
            var basis = new Basis(Vector(scar.Across * scar.Size), Vector(scar.Up * scar.Size), Vector(scar.Out));
            pool.SetInstanceTransform(slot, new Transform3D(basis, Vector(scar.At)));
            pool.SetInstanceCustomData(slot, new Color(scar.Column, scar.Row, (float)scar.Born, (float)scar.Deep));
        }
    }

    /// <summary>The pieces of one pool, each flying, lying or gone: drawn at its size, shrunk away at the
    /// end of its life; written while any is about, and once more after the last has gone.</summary>
    private static bool Fly(MultiMesh pool, System.Collections.Generic.IReadOnlyList<Piece> pieces, bool shown)
    {
        var any = false;
        foreach (var piece in pieces)
        {
            any |= piece.Live;
        }
        if (!any && !shown)
        {
            return false;
        }
        for (var slot = 0; slot < pieces.Count; slot++)
        {
            var piece = pieces[slot];
            var size = piece.Drawn;
            if (size <= 0)
            {
                pool.SetInstanceTransform(slot, Hidden);
                continue;
            }
            var turn = new Quaternion((float)piece.Turn.X, (float)piece.Turn.Y, (float)piece.Turn.Z, (float)piece.Turn.W);
            var basis = new Basis(turn).Scaled(Vector(piece.Shape * size));
            pool.SetInstanceTransform(slot, new Transform3D(basis, Vector(piece.At)));
        }
        return any;
    }

    /// <summary>The powder in the air: each puff carried out on its speed, slowed by the air and
    /// settling, growing as it spreads and fading out.</summary>
    private bool Drift(IceScars scars)
    {
        var any = false;
        var puffs = scars.PuffPool;
        for (var slot = 0; slot < puffs.Count; slot++)
        {
            if (puffs[slot] is { } puff && scars.Now - puff.Born is var age && age >= 0 && age < puff.Life)
            {
                any = true;
                var share = age / puff.Life;
                var at = puff.At + puff.Speed * ((1 - Math.Exp(-3 * age)) / 3) - new V3(0, 0.18 * age * age, 0);
                var size = (float)(puff.Size * (0.6 + 1.8 * Math.Sqrt(share)));
                var seen = 0.5 * (1 - share) * Smooth(share / 0.06);
                _puffs.SetInstanceTransform(slot, new Transform3D(Basis.Identity.Scaled(new Vector3(size, size, size)), Vector(at)));
                _puffs.SetInstanceCustomData(slot, new Color((float)seen, 0, 0, 0));
            }
            else if (_puffsShown)
            {
                _puffs.SetInstanceTransform(slot, Hidden);
            }
        }
        return any;
    }

    /// <summary>A pool of <paramref name="most"/> of a mesh, drawn as one, every one out of sight to begin
    /// with.</summary>
    private MultiMesh Pool(Mesh mesh, Material material, int most, string name, bool custom)
    {
        var pool = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = custom,
            Mesh = mesh,
            InstanceCount = most,
        };
        for (var slot = 0; slot < most; slot++)
        {
            pool.SetInstanceTransform(slot, Hidden);
        }
        AddChild(new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = pool,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = Anywhere,
        });
        return pool;
    }

    /// <summary>Out of sight: at no size.</summary>
    private static readonly Transform3D Hidden = new(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero);

    /// <summary>A quad a unit wide facing +z, its texture's places up its height as the marks read them.</summary>
    private static ArrayMesh Quad()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
        arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Back };
        arrays[(int)Mesh.ArrayType.TexUV] = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        // Godot's triangles face the eye clockwise.
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 0, 3, 2 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>
    /// A flake of ice as it spalls off a face (today's <c>flake</c>): a ragged rim of corners round its
    /// middle, a unit out at most across it and <c>Long</c> up it, each at its own distance (from
    /// <paramref name="seed"/>); flat on its front, which was the face's surface, white with
    /// weathering; domed behind, where it broke out of the ice, clear; an edge round it, white where it
    /// broke. Its front faces along +z. Each facet lit flat, as a shard of ice is.
    /// </summary>
    private static ArrayMesh FlakeMesh(Flake shape, int seed)
    {
        double Hash(double n)
        {
            var x = Math.Sin(n * 127.1 + seed * 311.7) * 43758.5453;
            return x - Math.Floor(x);
        }
        const double bevel = 0.92;
        var corners = shape.Corners;
        var rim = new V3[corners];
        for (var k = 0; k < corners; k++)
        {
            var angle = 2 * Math.PI * (k + 0.35 * (Hash(k) - 0.5)) / corners;
            var out_ = 0.45 + 0.55 * Hash(k + 17);
            rim[k] = new V3(Math.Cos(angle) * out_, Math.Sin(angle) * out_ * shape.Long, 0);
        }
        var middle = new V3((Hash(31) - 0.5) * 0.2, (Hash(37) - 0.5) * 0.2 * shape.Long, -shape.Dome);
        var points = new System.Collections.Generic.List<Vector3>();
        var normals = new System.Collections.Generic.List<Vector3>();
        var colours = new System.Collections.Generic.List<Color>();
        // Three.js's triangles face it counter-clockwise; Godot's, clockwise: each laid the other way round.
        void Triangle(V3 a, V3 b, V3 c, int colour)
        {
            var normal = (b - a).Cross(c - a).Normalized();
            var linear = Colours.Linear(colour);
            var tint = new Color((float)linear.X, (float)linear.Y, (float)linear.Z);
            foreach (var corner in new[] { a, c, b })
            {
                points.Add(Vector(corner));
                normals.Add(Vector(normal));
                colours.Add(tint);
            }
        }
        for (var k = 0; k < corners; k++)
        {
            var (a, b) = (rim[k], rim[(k + 1) % corners]);
            var (innerA, innerB) = (new V3(a.X * bevel, a.Y * bevel, -shape.Edge), new V3(b.X * bevel, b.Y * bevel, -shape.Edge));
            Triangle(V3.Zero, a, b, 0xd4e6ef);
            Triangle(middle, innerB, innerA, 0x9fd0e4);
            Triangle(a, innerA, innerB, 0xe8f2f8);
            Triangle(a, innerB, b, 0xe8f2f8);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static double Smooth(double share)
    {
        var x = Math.Clamp(share, 0, 1);
        return x * x * (3 - 2 * x);
    }

    private static Vector3 Vector(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
}

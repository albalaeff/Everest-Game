using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Hall
{
    // The painted fields share their underlying timber. The medallions, coloured
    // lattice rails and the projecting edges of the corbels are modelled separately.
    private readonly List<Transform3D> _soffits = [], _coffers = [], _capitals = [], _shafts = [];
    private static readonly Basis FacingFloor = new(Vector3.Right, PI * .5f);

    private StandardMaterial3D JoineryPaint(string part)
    {
        var map = GD.Load<Texture2D>($"res://textures/shechen/joinery_{part}.svg");
        var pigment = new StandardMaterial3D
        {
            AlbedoTexture = map, Roughness = .55f, EmissionEnabled = true,
            Emission = Colors.White, EmissionTexture = map
        };
        _pigments.Add(pigment);
        // Use a smaller mask for raised mordant, tracing the warm yellow strokes
        // of each painting. Red lacquer and blue mineral pigment stay nonmetallic.
        using var source = map.GetImage();
        if (source == null || source.IsCompressed()) return pigment;
        source.ClearMipmaps();
        int width = source.GetWidth() / 2, height = source.GetHeight() / 2;
        source.Resize(width, height, Image.Interpolation.Bilinear);
        source.Convert(Image.Format.Rgb8);
        var rgb = source.GetData();
        var cut = new byte[width * height];
        for (int i = 0; i < cut.Length; i++)
        {
            int r = rgb[3 * i], g = rgb[3 * i + 1], b = rgb[3 * i + 2];
            cut[i] = (byte)Math.Clamp(Math.Min(Math.Min(r - 130, g - 72), g - b - 24) * 3, 0, 255);
        }
        using var foil = Image.CreateFromData(width, height, false, Image.Format.L8, cut);
        foil.GenerateMipmaps();
        pigment.MetallicTexture = ImageTexture.CreateFromImage(foil);
        pigment.MetallicTextureChannel = BaseMaterial3D.TextureChannel.Red;
        pigment.Metallic = .51f;
        using var relief = Image.CreateFromData(width, height, false, Image.Format.L8, cut);
        relief.BumpMapToNormalMap(1.8f);
        relief.GenerateMipmaps(true);
        pigment.NormalEnabled = true;
        pigment.NormalTexture = ImageTexture.CreateFromImage(relief);
        pigment.NormalScale = .67f;
        return pigment;
    }

    private void HangJoinery()
    {
        var face = new QuadMesh { Size = Vector2.One };
        void Batch(string name, List<Transform3D> places, Mesh mesh, Material? paint = null)
        {
            var batch = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh, InstanceCount = places.Count
            };
            for (int i = 0; i < places.Count; i++) batch.SetInstanceTransform(i, places[i]);
            _root.AddChild(new MultiMeshInstance3D
            {
                Name = "Shechen" + name, Multimesh = batch, MaterialOverride = paint,
                CastShadow = mesh == face ? GeometryInstance3D.ShadowCastingSetting.Off :
                    GeometryInstance3D.ShadowCastingSetting.On, VisibilityRangeEnd = 68
            });
            places.Clear();
        }
        Batch("CloudFrieze", _soffits, face, JoineryPaint("beam"));
        Batch("CeilingFlowers", _coffers, face, JoineryPaint("coffer"));
        Batch("ScallopedCorbels", _capitals, Corbel(JoineryPaint("capital")));
        Batch("ColumnGilding", _shafts, face, JoineryPaint("shaft"));
    }

    // Taper the stepped bracket inside the two existing camera solids. The
    // underside is a continuous cut following the lower outline of the painting.
    private static ArrayMesh Corbel(StandardMaterial3D painting)
    {
        const float half = 1.055f, depth = .39f, drop = .644f;
        static float Profile(float x)
        {
            float t = Abs(x / half);
            if (t < .174f) return 1;
            if (t < .278f)
            {
                float f = (t - .174f) / .104f;
                return 1 - .235f * (1 - Sqrt(Max(0, 1 - f * f)));
            }
            float a = (t - .278f) / .722f;
            float lobe = a * 6;
            return .765f - .657f * a + .071f * Sqrt(Max(0, 1 - Pow(2 * (lobe - Floor(lobe)) - 1, 2)));
        }
        using var faces = new SurfaceTool();
        using var cuts = new SurfaceTool();
        using var edge = new SurfaceTool();
        foreach (var tool in new[] { faces, cuts, edge }) tool.Begin(Mesh.PrimitiveType.Triangles);

        static void Quad(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, bool paint = false)
        {
            var normal = (b - a).Cross(c - a).Normalized();
            bool flip = normal.Dot(outwards) > 0;
            // Godot winds the front clockwise. Choose the face winding and
            // the outward shading normal independently.
            if (!flip) normal = -normal;
            void Vertex(Vector3 v)
            {
                tool.SetNormal(normal);
                if (paint) tool.SetUV(new(.5f + Sign(outwards.Z) * v.X / (2 * half), -v.Y / drop));
                tool.AddVertex(v);
            }
            Vertex(a); Vertex(flip ? c : b); Vertex(flip ? b : c);
            Vertex(a); Vertex(flip ? d : c); Vertex(flip ? c : d);
        }

        const int samples = 176;
        for (int i = 0; i < samples; i++)
        {
            float x = (2f * i / samples - 1) * half, next = (2f * (i + 1) / samples - 1) * half;
            float y = -drop * Profile(x), end = -drop * Profile(next);
            foreach (int s in new[] { -1, 1 })
            {
                float z = depth * s;
                var a = new Vector3(x, y, z);
                var b = new Vector3(next, end, z);
                Quad(faces, a, b, new(next, 0, z), new(x, 0, z), Vector3.Back * s, true);
                var bead = Vector3.Back * (s * .012f);
                var lip = Vector3.Up * .014f;
                Quad(edge, a + bead, b + bead, b + bead + lip, a + bead + lip, Vector3.Back * s);
                Quad(edge, a, b, b + bead, a + bead, Vector3.Down);
                Quad(cuts, a + bead + lip, b + bead + lip, b + 3 * lip, a + 3 * lip, Vector3.Back * s);
            }
            Quad(cuts, new(x, y, -depth), new(next, end, -depth), new(next, end, depth), new(x, y, depth), Vector3.Down);
        }
        Quad(cuts, new(-half, 0, -depth), new(half, 0, -depth), new(half, 0, depth), new(-half, 0, depth), Vector3.Up);
        foreach (int s in new[] { -1, 1 })
        {
            float x = half * s, y = -drop * Profile(x);
            Quad(cuts, new(x, y, -depth), new(x, y, depth), new(x, 0, depth), new(x, 0, -depth), Vector3.Right * s);
        }
        faces.SetMaterial(painting);
        faces.GenerateTangents();
        cuts.SetMaterial(new StandardMaterial3D { AlbedoColor = new("901f31"), Roughness = .45f });
        edge.SetMaterial(new StandardMaterial3D { AlbedoColor = new("f5c667"), Metallic = .66f, Roughness = .34f });
        var result = faces.Commit();
        cuts.Commit(result);
        edge.Commit(result);
        return result;
    }

    private void Strip(Vector3 middle, Basis frame, float width, float height)
    {
        int count = Math.Max(1, (int)Round(width / (6.4f * height)));
        float length = width / count;
        var plane = frame * Basis.FromScale(new(length, height, 1));
        for (int i = 0; i < count; i++)
            _soffits.Add(new(plane, middle + frame.X * ((i + .5f) * length - width / 2)));
    }

    private void Frieze(Vector3 at, float length, float height, float depth, float yaw)
    {
        var axes = new Basis(Vector3.Up, yaw);
        // The open spans between the posts include the gilt lips and soffit.
        // All spans here run either across the entrance or along the aisles.
        var bounds = new Vector3(length, height + .012f, depth + .024f);
        Block(at, (axes * bounds).Abs());
        Piece(at, new(length, height, depth), _ox, Skin.Timber, yaw: yaw);
        foreach (int side in new[] { -1, 1 })
        {
            var frame = new Basis(Vector3.Up, yaw + (side < 0 ? PI : 0));
            Strip(at + frame.Z * (depth * .5f + .004f), frame, length, height - .026f);
            Piece(at + Vector3.Up * (side * (height * .5f - .012f)), new(length, .025f, depth + .018f),
                _gold, Skin.Leaf, yaw: yaw);
        }
        var underside = at - Vector3.Up * (height * .5f + .004f);
        Strip(underside, axes * FacingFloor, length, depth - .03f);
    }

    private void Coffers(Vector3 middle, float width, float depth, int across, int along)
    {
        float sx = width / across, sz = depth / along;
        float rim = Min(sx, sz) * .102f;
        float left = middle.X - width / 2, back = middle.Z - depth / 2;
        var plane = FacingFloor * Basis.FromScale(new(sx - rim, sz - rim, 1));
        for (int i = 0; i < across; i++)
            for (int j = 0; j < along; j++)
            {
                var at = new Vector3(left + sx * (i + .5f), middle.Y, back + sz * (j + .5f));
                _coffers.Add(new(plane, at - Vector3.Up * .006f));
                Piece(at - Vector3.Up * .021f, new(.108f, .044f, .108f), _gold, Skin.Leaf, _bud);
            }
        // Four reveals at the edge of each painted field, and a lower rail
        // running beneath the joints. Keep narrow air gaps out of the corners.
        for (int i = 0; i <= across; i++)
        {
            var at = new Vector3(left + sx * i, middle.Y, middle.Z);
            Piece(at - Vector3.Up * .046f, new(rim + .015f, .093f, depth), _jade);
            Piece(at - Vector3.Up * .081f, new(rim * .76f, .11f, depth), _ox);
            Piece(at - Vector3.Up * .142f, new(rim * .51f, .016f, depth), _gold, Skin.Leaf);
        }
        for (int i = 0; i <= along; i++)
        {
            var at = new Vector3(middle.X, middle.Y, back + sz * i);
            Piece(at - Vector3.Up * .061f, new(width, .122f, rim + .016f), _lapis);
            Piece(at - Vector3.Up * .117f, new(width, .083f, rim * .81f), _red);
            Piece(at - Vector3.Up * .164f, new(width, .016f, rim * .52f), _gold, Skin.Leaf);
        }
    }

    // Rounded gilding following the two long flourishes on the upper shaft.
    // Control points are in the 512 by 1024 painting's coordinates. The narrow
    // edge has a real undercut and a domed highlight above the mordant.
    private readonly Mesh _shaftLeaves = ShaftLeaves();

    private static ArrayMesh ShaftLeaves()
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        const int along = 24, across = 6;
        int vertices = 0;
        void Tendril(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float halfWidth, float taper)
        {
            foreach (int side in new[] { -1, 1 })
            {
                int first = vertices;
                for (int i = 0; i <= along; i++)
                {
                    float t = i / (float)along;
                    var centre = a.BezierInterpolate(b, c, d, t);
                    var axis = a.BezierDerivative(b, c, d, t).Normalized();
                    var normal = new Vector2(-axis.Y, axis.X);
                    float size = halfWidth * (1 - taper * t) * (.3f + .7f * Pow(Max(0, Sin(PI * t)), .37f));
                    for (int j = 0; j <= across; j++)
                    {
                        float angle = PI * (j / (float)across - .5f);
                        var p = centre + normal * (size * Sin(angle));
                        float h = .0015f + size * .00112f * Cos(angle);
                        tool.AddVertex(new(side * (p.X - 256) * (.556f / 512), (512 - p.Y) * (.556f / 512), h));
                        vertices++;
                        if (i == 0 || j == 0) continue;
                        int corner = first + i * (across + 1) + j;
                        int prev = corner - across - 1;
                        int left = side > 0 ? corner - 1 : prev;
                        int right = side > 0 ? prev : corner - 1;
                        tool.AddIndex(prev - 1); tool.AddIndex(left); tool.AddIndex(corner);
                        tool.AddIndex(prev - 1); tool.AddIndex(corner); tool.AddIndex(right);
                    }
                }
            }
        }
        Tendril(new(207, 208), new(278, 329), new(71, 806), new(5, 984), 8, .83f);
        Tendril(new(145, 207), new(259, 310), new(130, 431), new(17, 443), 13, .27f);
        Tendril(new(19, 335), new(-10, 231), new(117, 188), new(136, 283), 12, .06f);
        Tendril(new(136, 283), new(172, 346), new(79, 402), new(26, 336), 9, .65f);
        Tendril(new(60, 190), new(128, 154), new(205, 169), new(218, 252), 9, .47f);
        tool.GenerateNormals();
        return tool.Commit();
    }
}

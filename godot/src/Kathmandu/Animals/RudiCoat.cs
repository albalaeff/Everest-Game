using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Animals;

// Rudi's markings are in body coordinates. No photographs or imported textures.
// Loft sections are millimetres along the spine (or up the part), with two radii
// and a displaced centre. Each moving part is batched once when the city opens.
internal sealed partial class RudiModel
{
    private static readonly Color White = new("fffbf4"), Red = new("a94f23"), Sable = new("652e19"),
        Honey = new("ce8048"), Ink = new("181315"), Mouth = new("371c20");
    private readonly ShaderMaterial _fur = new() { Shader = GD.Load<Shader>("res://shaders/rudi.gdshader") };
    private readonly StandardMaterial3D _wet = new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .32f, MetallicSpecular = .51f
    };
    private readonly Random _hair = new(741);

    private readonly record struct Section(float Along, float Width, float Depth, float Offset = 0, float Side = 0);

    private sealed class Hide
    {
        private readonly List<Vector3> _points = [], _normals = [];
        private readonly List<Color> _colors = [];
        private readonly List<int> _indices = [];

        private void Point(Vector3 p, Vector3 n, Color c)
        {
            _points.Add(p * .001f);
            _normals.Add(n);
            _colors.Add(c);
        }

        // Closed rings with shared, smoothly varying normals. The spine runs
        // towards the tail (+Z), and Rudi looks along Godot's -Z.
        internal void Loft(Section[] rings, Func<Vector3, Color> tint, bool spine = false, int sides = 28)
        {
            // Sample the edges of the white blaze and saddle more closely
            // than the rings required to describe their underlying shapes.
            if (sides >= 48)
            {
                const int steps = 5;
                var fine = new Section[(rings.Length - 1) * steps + 1];
                for (int j = 0; j < fine.Length - 1; j++)
                {
                    var a = rings[j / steps];
                    var b = rings[j / steps + 1];
                    float t = j % steps / (float)steps;
                    fine[j] = new(Mathf.Lerp(a.Along, b.Along, t), Mathf.Lerp(a.Width, b.Width, t),
                        Mathf.Lerp(a.Depth, b.Depth, t), Mathf.Lerp(a.Offset, b.Offset, t));
                }
                fine[^1] = rings[^1];
                rings = fine;
                sides *= 2;
            }
            Vector3 At(int i, float a)
            {
                var s = rings[i];
                float x = s.Side + Cos(a) * s.Width, d = Sin(a) * s.Depth;
                return spine ? new(x, s.Offset - d, s.Along) : new(x, s.Along, s.Offset + d);
            }
            int start = _points.Count;
            for (int i = 0; i < rings.Length; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a = Mathf.Tau * j / sides;
                    var p = At(i, a);
                    var along = At(Math.Min(i + 1, rings.Length - 1), a) - At(Math.Max(i - 1, 0), a);
                    var n = along.Cross(At(i, a + .05f) - At(i, a - .05f)).Normalized();
                    Point(p, n, tint(p));
                    if (i == 0) continue;
                    int k = start + (i - 1) * sides + j, l = j + 1 == sides ? k + 1 - sides : k + 1;
                    _indices.AddRange([k, l, k + sides, l, l + sides, k + sides]);
                }
        }

        internal void Oval(Vector3 centre, Vector3 r, Color c, int sides = 16)
        {
            var rings = new Section[sides / 2 + 1];
            for (int i = 0; i < rings.Length; i++)
            {
                float a = (i / (rings.Length - 1f) - .5f) * 3.136f;
                rings[i] = new(centre.Y + r.Y * Sin(a), r.X * Cos(a), r.Z * Cos(a), centre.Z, centre.X);
            }
            Loft(rings, _ => c, sides: sides);
        }

        // Tapered locks. Blend the normals into the coat so individual waves
        // catch the light without making the feathering look like wire.
        internal void Lock(Vector3 root, Vector3 tip, Vector3 outwards, float width, float wave, float phase, Color c)
        {
            var across = outwards.Cross(tip - root).Normalized();
            int k = _points.Count;
            for (int i = 0; i <= 8; i++, k += 3)
            {
                float u = i / 8f, r = width * (.02f + 1 - u * u);
                float a = phase + u * 10;
                var p = root.Lerp(tip, u) + across * (wave * Sin(a) * u)
                    + outwards * ((width + wave * .45f * Cos(a)) * Sin(u * PI));
                for (int j = -1; j <= 1; j++)
                    Point(p + across * (j * r) - outwards * (Abs(j) * r * .38f),
                        (outwards + across * (j * .48f)).Normalized(), c.Lightened(u * .085f));
                if (i > 0)
                    for (int j = k - 3; j < k - 1; j++)
                        _indices.AddRange([j, j + 1, j + 3, j + 1, j + 4, j + 3]);
            }
        }

        internal Node3D Finish(Node3D parent, string name, Material material, float hair = .007f, bool spine = false)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            GeometryInstance3D part;
            if (material is ShaderMaterial)
            {
                // One draw for the opaque base and its short guard hairs.
                var layers = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh,
                    UseCustomData = true, InstanceCount = hair > .008f ? 5 : 3
                };
                for (int i = 0; i < layers.InstanceCount; i++)
                {
                    layers.SetInstanceTransform(i, Transform3D.Identity);
                    layers.SetInstanceCustomData(i, new(i / (float)layers.InstanceCount, hair, spine ? 1 : 0));
                }
                part = new MultiMeshInstance3D { Multimesh = layers, ExtraCullMargin = .035f };
            }
            else part = new MeshInstance3D { Mesh = mesh };
            part.Name = name;
            part.MaterialOverride = material;
            parent.AddChild(part);
            return part;
        }
    }

    private float Pick(float a, float b) => Mathf.Lerp(a, b, _hair.NextSingle());

    // From shoulder to rump: chestnut cape, white collar, broad broken saddle,
    // narrow streak, white band and the patch at the root of the tail.
    private static Color Saddle(Vector3 p)
    {
        float z = p.Z + p.X * .18f + 5 * Sin(.09f * p.Y) + 2 * Sin(.24f * p.X);
        float bib = -29 + 16 * Sin(.026f * z) + p.X * .19f;
        float red = Max(Min(-111 - z, z + 192), Max(Min(z + 76, 97 - z), z - 145));
        red = Min(red, Max(Abs(z - 47 + .38f * p.Y) - 6, 39 - p.Y));
        return White.Lerp(Red.Lerp(Honey, .18f + .12f * Sin(.042f * z)),
            Mathf.SmoothStep(-5, 5, Min(red, p.Y - bib)));
    }

    private Node3D Trunk()
    {
        var body = new Hide();
        body.Loft([new(-218, 1, 1, 16), new(-205, 44, 52, 10), new(-175, 73, 90),
            new(-134, 88, 106, -6), new(-84, 86, 109, -9), new(-56, 88, 105, -8),
            new(-17, 89, 98, -5), new(30, 80, 88, 1), new(63, 74, 83, 6),
            new(90, 77, 79, 10), new(111, 84, 82, 10), new(142, 85, 83, 8),
            new(169, 78, 78, 3), new(196, 56, 62), new(211, 30, 37), new(217, 1, 1)],
            Saddle, spine: true, sides: 48);
        for (int i = 0; i < 105; i++)
        {
            float a = Pick(-1.42f, 1.42f);
            var n = new Vector3(Sin(a), -.25f, -Cos(a)).Normalized();
            var p = new Vector3(77 * Sin(a), Pick(-63, 30), -134 - 76 * Cos(a));
            body.Lock(p, p + new Vector3(Pick(-5, 5), -Pick(48, 83), 13), n, Pick(3, 8),
                Pick(1, 5), Pick(0, 6), White.Darkened(Pick(0, .13f)));
        }
        return body.Finish(Root, "Blenheim", _fur, .018f, spine: true);
    }

    private Node3D Ruff()
    {
        var neck = new Hide();
        neck.Loft([new(-38, 40, 44), new(0, 76, 80), new(50, 75, 77, -4),
            new(101, 67, 68), new(145, 53, 50), new(163, 1, 1)], p =>
            White.Lerp(Red, Mathf.SmoothStep(7, 38, p.Z - .31f * p.Y)));
        for (int i = 0; i < 95; i++)
        {
            float a = Pick(-1.73f, 1.73f);
            var n = new Vector3(Sin(a), 0, -Cos(a));
            var p = n * 68 + Vector3.Up * Pick(24, 109);
            neck.Lock(p, p + new Vector3(0, -Pick(39, 76), -6), n, Pick(3, 7), Pick(2, 6),
                Pick(0, 6), White.Darkened(Pick(.015f, .12f)));
        }
        return neck.Finish(Root, "Ruff", _fur, .022f);
    }

    private static Color Blaze(Vector3 p)
    {
        float x = Abs(p.X + 2 * Sin(.08f * p.Y));
        float edge = 11 + .28f * Max(p.Y - 6, 0) + .52f * Max(4 - p.Y, 0);
        float socket = new Vector2(x - 38, p.Y - 5).Length();
        var brown = Red.Lerp(Honey, .52f * Mathf.SmoothStep(8, 42, p.Y))
            .Lerp(Sable, 1 - Mathf.SmoothStep(16, 36, socket));
        return White.Lerp(brown, Mathf.SmoothStep(-2.6f, 2.6f, x - edge + .15f * Max(p.Z, 0)));
    }

    private Node3D Face()
    {
        var face = new Hide();
        face.Loft([new(-72, 1, 1, -7), new(-65, 40, 45, -6), new(-53, 62, 60, -7),
            new(-32, 78, 70), new(-12, 85, 76, 4), new(6, 85, 76, 8), new(17, 84, 78, 7),
            new(28, 82, 78, 7), new(42, 76, 73, 8), new(57, 64, 63, 8),
            new(67, 46, 44, 9), new(73, 24, 24, 10), new(75, 1, 1, 10)], Blaze, sides: 60);
        // A short stop, twin white flews, and one tiny ginger freckle.
        face.Oval(new(0, -14, -67), new(34, 31, 39), White, 24);
        var nose = new Hide();
        foreach (int s in new[] { -1, 1 })
        {
            face.Oval(new(16 * s, -33, -77), new(27, 29, 32), White, 24);
            for (int j = 0; j < 5; j++)
            {
                var p = new Vector3(s * 33, -24 - j * 3, -98);
                face.Lock(p, p + new Vector3(s * (37 + j), -j * 3, -9), Vector3.Forward, .4f, .8f, 0, White);
            }
        }
        face.Oval(new(30, -32, -104), new(3, 3, 1.6f), Honey);
        nose.Loft([new(-32, 2, 2, -108), new(-28, 12, 11, -109), new(-19, 21, 15, -108),
            new(-10, 23, 15, -107), new(-4, 20, 12, -106), new(1, 11, 7, -105), new(2, 1, 1, -104)], _ => Ink);
        foreach (int s in new[] { -1, 1 })
            nose.Oval(new(10.6f * s, -15, -119), new(5.8f, 5.4f, 1.8f), new("070508"));
        var head = face.Finish(Root, "WhiteBlaze", _fur);
        nose.Finish(head, "Nose", _wet);
        return head;
    }

    private Node3D Eye(int s)
    {
        var eye = new Hide();
        eye.Oval(default, new(18, 17, 12), Ink, 28);
        eye.Oval(new(0, 0, -4), new(16, 15.7f, 11), new("512e20"), 24);
        eye.Oval(new(0, 1, -8), new(13, 13, 8), new("130e13"), 24);
        eye.Oval(new(-4, 7, -15), new(2.9f, 2.4f, 1), new("e5f3ff"));
        eye.Oval(new(1, 9, -14), new(1, 1, .65f), White);
        var part = eye.Finish(_head, s < 0 ? "LeftEye" : "RightEye", _wet);
        part.Position = new(.038f * s, .006f, -.051f);
        part.Rotation = new(0, -.29f * s, .06f * s);
        return part;
    }

    private Node3D Ear(int s)
    {
        var ear = new Hide();
        ear.Loft([new(-156, 2, 2, 13, s * 40), new(-148, 25, 36, 10, s * 40),
            new(-130, 37, 46, 7, s * 42), new(-98, 39, 53, 9, s * 40),
            new(-60, 32, 54, 6, s * 29), new(-20, 25, 46, 4, s * 15),
            new(5, 22, 35, 5, s * 5), new(17, 15, 22, 5), new(21, 1, 1, 6)],
            p => Sable.Lerp(Red, .9f + .005f * p.Y));
        for (int i = 0; i < 185; i++)
        {
            float a = Pick(-2.62f, 2.52f), h = Pick(-113, 9);
            var n = new Vector3(s * Cos(a), 0, Sin(a));
            var p = new Vector3(s * (Math.Min(43, 9 - h * .37f) + (29 - h * .12f) * Cos(a)), h, 6 + 52 * Sin(a));
            float bottom = Max(h - Pick(53, 101), -Pick(147, 169));
            var q = new Vector3(s * (43 + 40 * Cos(a)), bottom, 10 + 51 * Sin(a));
            var c = Sable.Lerp(Honey, Pick(.25f, .82f));
            ear.Lock(p, q, n, Pick(1.8f, 4.7f), Pick(2.5f, 6), Pick(0, 6), c);
        }
        var part = ear.Finish(_head, s < 0 ? "LeftEar" : "RightEar", _fur, .024f);
        part.Position = new(.068f * s, .045f, .01f);
        return part;
    }

    private Node3D Jaw()
    {
        var jaw = new Hide();
        jaw.Oval(new(0, -12, -28), new(32, 14, 38), White);
        jaw.Oval(new(0, -6, -35), new(34, 11, 39), Mouth);
        jaw.Oval(new(0, -1, -50), new(17, 5, 20), new("d27879"));
        var part = jaw.Finish(_head, "Chin", _fur);
        part.Position = new(0, -.043f, -.028f);
        return part;
    }
}

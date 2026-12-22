using System;
using Godot;

namespace Everest.Kathmandu;

internal sealed partial class ValleyFlora
{
    private static Vector3 Radial(float angle) => new(MathF.Cos(angle), 0, MathF.Sin(angle));
    private static readonly Vector3 Up = Vector3.Up;

    // UV2.x selects bark/stone, leaf sprays, grass, grain or petals. UV2.y is
    // flexibility in local space, with the stem base and woody joints pinned.
    private static void Vertex(SurfaceTool mesh, Vector3 p, Vector3 normal, Color tint,
        int surface = 0, float bend = 0, float u = 0, float v = 0)
    {
        mesh.SetNormal(normal);
        mesh.SetColor(tint);
        mesh.SetUV(new(u, v));
        mesh.SetUV2(new(surface, bend));
        mesh.AddVertex(p);
    }

    private static ArrayMesh Model(Form form)
    {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Random(43011 + (int)form);
        switch (form)
        {
            case Form.Outcrop: Outcrop(mesh, rng); break;
            case Form.Oak or Form.Broadleaf or Form.Rhododendron: Tree(mesh, rng, form); break;
            default: Clump(mesh, rng, form); break;
        }
        mesh.Index();
        return mesh.Commit();
    }

    // Two crossed, mipmapped profiles keep the canopy irregular beyond the
    // detailed stands. The crown and trunk use the same local scale as Tree().
    private static ArrayMesh Silhouette()
    {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        for (int j = 0; j < 2; j++)
        {
            var radius = Radial(j * Mathf.Pi / 2) * 1.14f;
            void Corner(float u, float v)
            {
                var point = radius * (2 * u - 1) + Up * (v * 1.19f - .04f);
                Vertex(mesh, point, (Up + radius * (u - .5f)).Normalized(), Colors.White, 0, 0, u, v);
            }
            Corner(0, 0); Corner(0, 1); Corner(1, 1);
            Corner(0, 0); Corner(1, 1); Corner(1, 0);
        }
        mesh.Index();
        return mesh.Commit();
    }

    private static ImageTexture Crown()
    {
        const int n = 160;
        var pixels = new byte[n * n * 4];
        var rng = new Random(489);
        void Paint(int x, int y, Color colour)
        {
            int k = 4 * (y * n + x);
            pixels[k] = (byte)colour.R8;
            pixels[k + 1] = (byte)colour.G8;
            pixels[k + 2] = (byte)colour.B8;
            pixels[k + 3] = 255;
        }
        var wood = new Color("594934");
        for (int y = 0; y < 94; y++)
            for (int x = 76 + y / 30; x <= 84 - y / 30; x++) Paint(x, y, wood);
        var deep = new Color("273e23");
        var light = new Color("789244");
        for (int i = 0; i < 142; i++)
        {
            float a = rng.NextSingle() * Mathf.Tau;
            float radius = MathF.Sqrt(rng.NextSingle());
            float cx = 80 + 60 * radius * MathF.Cos(a), cy = 98 + 40 * radius * MathF.Sin(a);
            float size = 8 + rng.NextSingle() * 12;
            for (int y = (int)(cy - size); y <= Math.Min(n - 1, cy + size); y++)
                for (int x = Math.Max(0, (int)(cx - size)); x <= Math.Min(n - 1, cx + size); x++)
                {
                    float d = new Vector2(cx - x, cy - y).Length() / size;
                    if (d > .68f + rng.NextSingle() * .32f) continue;
                    float value = .24f + (y - 60) * .006f + .27f * rng.NextSingle() - .28f * d;
                    Paint(x, y, deep.Lerp(light, Mathf.Clamp(value, 0, 1)));
                }
        }
        using var image = Image.CreateFromData(n, n, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static void Limb(SurfaceTool mesh, Vector3 from, Vector3 to, float baseRadius, float endRadius, int sides)
    {
        var axis = from.DirectionTo(to);
        var radial = axis.Cross(Math.Abs(axis.Z) > .9f ? Vector3.Right : Vector3.Back).Normalized();
        var bark = new Color("655343");
        for (int i = 0; i < sides; i++)
        {
            var a = radial.Rotated(axis, i * Mathf.Tau / sides);
            var b = radial.Rotated(axis, (i + 1) * Mathf.Tau / sides);
            var tone = bark.Darkened(.13f * (i % 2));
            Vertex(mesh, from + a * baseRadius, a, tone);
            Vertex(mesh, to + a * endRadius, a, tone);
            Vertex(mesh, from + b * baseRadius, b, tone);
            Vertex(mesh, from + b * baseRadius, b, tone);
            Vertex(mesh, to + a * endRadius, a, tone);
            Vertex(mesh, to + b * endRadius, b, tone);
        }
    }

    private static void Tree(SurfaceTool mesh, Random rng, Form form)
    {
        bool oak = form == Form.Oak, shrub = form == Form.Rhododendron;
        var leaf = new Color(oak ? "597434" : shrub ? "396246" : "789038");
        var fork = Up * (shrub ? .19f : oak ? .29f : .38f);
        Limb(mesh, -Up * .075f, Up * .07f, .103f, .06f, 9);
        Limb(mesh, Up * .07f, fork, .06f, .05f, 9);
        var leader = new Vector3(.045f, .81f, -.06f);
        Limb(mesh, fork, leader, .05f, .01f, 7);
        int levels = oak ? 16 : 13;
        for (int i = 0; i < levels; i++)
        {
            float t = i / (levels - 1f);
            var outward = Radial(i * 2.39996f + rng.NextSingle() * .52f);
            var across = outward.Cross(Up);
            var start = fork.Lerp(leader, t * .88f);
            float reach = (oak ? .69f : .61f) * (1 - t * t * (oak ? .94f : .85f));
            var end = outward * reach + Up * (float.Lerp(shrub ? .32f : .47f, .85f, t) + rng.NextSingle() * .035f);
            var elbow = start.Lerp(end, .47f) + across * .065f + Up * (oak ? .037f : -.038f);
            Limb(mesh, start, elbow, .027f - .014f * t, .017f, 5);
            Limb(mesh, elbow, end, .017f, .005f, 4);
            for (int j = -1; j <= 1; j++)
            {
                var tip = j == 0 ? end : elbow.Lerp(end, .62f) + across * (.26f * j) + Up * (rng.NextSingle() * .12f);
                if (j != 0) Limb(mesh, elbow, tip, .009f, .003f, 3);
                var dir = (outward + across * j).Normalized();
                var shade = leaf.Lerp(new Color("a6ab55"), rng.NextSingle() * .23f).Darkened(.23f * (1 - t));
                // Interleaved vertical and sloping sprays give volume above and below the branch.
                for (int k = 0; k < 4; k++)
                {
                    var aim = dir.Rotated(Up, k * 1.94f + rng.NextSingle() * .5f);
                    var side = aim.Cross(Up) * (.24f + rng.NextSingle() * .12f);
                    var shoot = aim * (k % 2 == 0 ? .43f : .19f) + Up * (k % 2 == 0 ? .046f : .185f);
                    var n = (dir + aim * .63f + Up * (.63f + rng.NextSingle())).Normalized();
                    var basePoint = tip - shoot * .14f;
                    var top = tip + shoot;
                    Vertex(mesh, basePoint - side, n, shade.Darkened(.24f), 1, 0, 0, 0);
                    Vertex(mesh, top - side, n, shade, 1, .011f, 0, 1);
                    Vertex(mesh, top + side, n, shade, 1, .011f, 1, 1);
                    Vertex(mesh, basePoint - side, n, shade.Darkened(.24f), 1, 0, 0, 0);
                    Vertex(mesh, top + side, n, shade, 1, .011f, 1, 1);
                    Vertex(mesh, basePoint + side, n, shade.Darkened(.24f), 1, 0, 1, 0);
                }
                if (shrub && j == 0) Rosette(mesh, tip + dir * .28f + Up * .047f, .071f, new Color("b93146"));
            }
        }
    }

    private static void Rosette(SurfaceTool mesh, Vector3 centre, float radius, Color petals)
    {
        for (int k = 0; k < 6; k++)
        {
            var dir = Radial(k * Mathf.Tau / 6);
            var tip = centre + dir * radius + Up * (radius * .38f);
            var side = dir.Cross(Up) * (radius * .42f);
            Vertex(mesh, centre, Up, new Color("dd942e"), 4, .016f);
            Vertex(mesh, tip + side, Up, petals, 4, .016f);
            Vertex(mesh, tip - side, Up, petals, 4, .016f);
        }
    }

    private static void Clump(SurfaceTool mesh, Random rng, Form form)
    {
        bool reed = form == Form.Reed, rice = form == Form.Rice, flower = form == Form.Flower;
        var leaf = new Color(reed ? "85964d" : rice ? "c1aa53" : "8d943e");
        int count = reed ? 12 : rice ? 10 : 8;
        for (int i = 0; i < count; i++)
        {
            var dir = Radial(i * 2.39996f);
            var side = dir.Cross(Up) * (reed ? .019f : .012f);
            var normal = (Up + dir * .41f).Normalized();
            float height = (reed ? 1.4f : rice ? .49f : .31f) * (.47f + rng.NextSingle() * .6f);
            var root = dir * (rng.NextSingle() * (rice ? .045f : .11f));
            var knee = root + Up * (.58f * height) + dir * .041f;
            var tip = root + Up * height + dir * (.08f + rng.NextSingle() * (reed ? .32f : .14f));
            var shade = leaf.Lerp(new Color("c9b271"), .58f * rng.NextSingle());
            int kind = rice ? 3 : 2;
            Vertex(mesh, root - side, normal, shade.Darkened(.51f), kind);
            Vertex(mesh, root + side, normal, shade.Darkened(.51f), kind);
            Vertex(mesh, knee - side, normal, shade, kind, .023f);
            Vertex(mesh, root + side, normal, shade.Darkened(.51f), kind);
            Vertex(mesh, knee + side, normal, shade, kind, .023f);
            Vertex(mesh, knee - side, normal, shade, kind, .023f);
            Vertex(mesh, knee - side, normal, shade, kind, .023f);
            Vertex(mesh, knee + side, normal, shade, kind, .023f);
            Vertex(mesh, tip, normal, shade.Lightened(.09f), kind, reed ? .12f : .052f);
            if (i % 3 != 0) continue;
            if (flower)
            {
                var top = root + Up * (.31f + rng.NextSingle() * .17f) + dir * .1f;
                Vertex(mesh, root - side * .28f, normal, leaf, kind);
                Vertex(mesh, root + side * .28f, normal, leaf, kind);
                Vertex(mesh, top, normal, leaf, kind, .016f);
                Rosette(mesh, top, .036f, new Color(i == 0 ? "fff6da" : "efc239"));
            }
            else if (reed || rice)
            {
                var seed = new Color(reed ? "d3be96" : "d2b56c");
                Vertex(mesh, knee - side * .4f, normal, shade, kind, .023f);
                Vertex(mesh, knee + side * .4f, normal, shade, kind, .023f);
                Vertex(mesh, tip + side, normal, seed, kind, .052f);
                Vertex(mesh, tip - side * 1.3f, normal, seed, kind, .052f);
                Vertex(mesh, tip + side * 1.3f, normal, seed, kind, .052f);
                Vertex(mesh, tip + Up * (reed ? .21f : .064f), normal, seed, kind, .067f);
            }
        }
    }

    private static void Outcrop(SurfaceTool mesh, Random rng)
    {
        var top = new Vector3(-.2f, .96f, .18f);
        var slate = new Color("8c8372");
        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = (b - a).Cross(c - a).Normalized();
            if (n.Dot(a) < 0) n = -n;
            var tone = slate.Darkened(rng.NextSingle() * .22f);
            Vertex(mesh, a, n, tone, 5);
            Vertex(mesh, b, n, tone, 5);
            Vertex(mesh, c, n, tone, 5);
        }
        var ridge = new Vector3[8];
        for (int i = 0; i < 8; i++)
            ridge[i] = Radial(i * Mathf.Tau / 8) * (.58f + rng.NextSingle() * .28f) + Up * (.38f + rng.NextSingle() * .4f);
        for (int i = 0; i < 8; i++)
        {
            var a = Radial(i * Mathf.Tau / 8) - Up;
            var b = Radial((i + 1) * Mathf.Tau / 8) - Up;
            var u = ridge[i];
            var v = ridge[(i + 1) % 8];
            Face(a, b, u);
            Face(b, v, u);
            Face(u, v, top);
            Face(a, b, -Up);
        }
    }

    // One mipmapped branch cutout, grown in texture space. The bark and each
    // alternating blade are rasterised once; no runtime texture or asset downloads.
    private static ImageTexture Sprig()
    {
        const int size = 192;
        var pixels = new byte[size * size * 4];
        var rng = new Random(6296);
        void Stroke(Vector2 start, Vector2 end, float width, float light)
        {
            var axis = end - start;
            int x0 = Math.Max(0, (int)(Math.Min(start.X, end.X) - width));
            int y0 = Math.Max(0, (int)(Math.Min(start.Y, end.Y) - width));
            int x1 = Math.Min(size - 1, (int)(Math.Max(start.X, end.X) + width));
            int y1 = Math.Min(size - 1, (int)(Math.Max(start.Y, end.Y) + width));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x, y) - start;
                    float t = p.Dot(axis) / axis.LengthSquared();
                    float d = p.Cross(axis) / axis.Length();
                    if (Math.Abs(d) > width * (1 - Math.Abs(2 * t - 1) * .85f)) continue;
                    int index = 4 * (y * size + x);
                    byte value = (byte)Math.Clamp(light + t * 38 + (d > 0 ? 21 : 0), 0, 255);
                    pixels[index] = pixels[index + 1] = pixels[index + 2] = value;
                    pixels[index + 3] = 255;
                }
        }
        Stroke(new(96, 0), new(96, 185), 2.6f, 78);
        for (int j = 0; j < 17; j++)
        {
            float y = 11 + 9 * j;
            var start = new Vector2(96, y);
            var branch = new Vector2((j % 2 == 0 ? -1 : 1) * (32 + 43 * MathF.Sin(j * .21f)), 21 + rng.NextSingle() * 16);
            Stroke(start, start + branch, 1.72f, 89);
            for (int k = 0; k < 14; k++)
            {
                var basePoint = start + branch * ((k + .5f) / 14);
                var dir = branch.Normalized().Rotated((k % 2 == 0 ? 1 : -1) * (.52f + rng.NextSingle() * .88f));
                Stroke(basePoint, basePoint + dir * (11 + rng.NextSingle() * 15), 3 + rng.NextSingle() * 3, 104 + rng.NextSingle() * 88);
            }
        }
        using var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}

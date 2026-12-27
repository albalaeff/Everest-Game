using System;
using Godot;

namespace Everest.Kathmandu;

internal sealed partial class ValleyFlora
{
    private static Vector3 Radial(float angle) => new(MathF.Cos(angle), 0, MathF.Sin(angle));
    private static readonly Vector3 Up = Vector3.Up;

    // UV2.x selects bark, sprays, grass, grain, petals or stone. UV2.y is
    // flexibility in local space, with the stem base and woody joints pinned.
    private static void Vertex(SurfaceTool mesh, Vector3 p, Vector3 normal, Color tint,
        float surface = 0, float bend = 0, float u = 0, float v = 0)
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
                Vertex(mesh, point, (Up + radius * (u - .5f)).Normalized(), Colors.White, j, 0, u, v);
            }
            Corner(0, 0); Corner(0, 1); Corner(1, 1);
            Corner(0, 0); Corner(1, 1); Corner(1, 0);
        }
        mesh.Index();
        return mesh.Commit();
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
}

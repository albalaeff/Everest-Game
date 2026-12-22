using System;
using Godot;
using static Everest.Kathmandu.StreetMesh;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>Painted trade reliefs on one solid, shuttered house on the walk to Ason.</summary>
internal sealed class AsonMarket(StreetMesh street, float angle, Func<float, float, float, Vector3> at)
{
    // Chainage from Ason. The 7 m street's footway ends 5.32 m from its axis.
    private const float Station = 56.64f;
    private const float WallOffset = 5.60f;
    private const float TrimFace = .142f;
    private const float InkGap = .010f;
    private const float TypeSize = .35f;

    private readonly record struct Bay(float X, float Width, float Header, float Face, string Text, Color Metal, Color Board);
    private static readonly Bay Cloth = new(-2.78f, 3.10f, 2.37f, .076f, "सल र कम्बल", new("407875"), new("263557"));
    private static readonly Bay Brass = new(.25f, 2.60f, 2.18f, .057f, "पित्तलका भाँडा", new("77716a"), new("7f2c24"));
    private static readonly Bay Grain = new(3.07f, 2.50f, 2.26f, .086f, "दाल र चामल", new("71774c"), new("164839"));

    internal static bool TryDraw(StreetMesh mesh, float width, float yaw, Func<float, float, float, Vector3> place)
    {
        if (width is < 9f or > 9.1f) return false;
        var along = Ason.DirectionTo(Durbar);
        var side = along.Cross(Vector3.Up);
        var wall = Ason + along * Station + side * WallOffset;
        // Chainage identifies the plot in plan, independently of its raised sill.
        var front = place(0, 0, 0);
        if (P(front.X, front.Z).DistanceTo(wall) >= .01f || Vector3.Back.Rotated(Vector3.Up, yaw).Dot(-side) <= .99999f)
            return false;
        if (!Roads.Exists(r => r.A == Ason && r.B == Durbar && r.Width == 7)) return false;
        new AsonMarket(mesh, yaw, place).Draw();
        return true;
    }

    // All depths are measured back from the visible face. No new walkable space or solids.
    private void Panel(float x, float y, float front, float w, float h, float depth, Color color,
        Finish finish = Finish.Paint, int range = 2) =>
        street.Box(at(x, y, front - depth / 2), new(w, h, depth), color, angle, finish, range);

    private void Draw()
    {
        Panel(-1.14f, 1.46f, .119f, .18f, 2.92f, .13f, Wood);
        Panel(1.685f, 1.46f, .106f, .27f, 2.92f, .12f, new("b16c51"), Finish.Brick);
        Panel(0, 2.957f, TrimFace, 8.86f, .135f, .15f, Wood);
        Shutter(Cloth);
        Shutter(Brass);
        Shutter(Grain);
        Shawl(-.65f, .97f, new("a43938"));
        Shawl(0, 1.25f, new("e1ad4e"));
        Shawl(.65f, 1.10f, new("384364"));

        // One batch of shallow signwork. The grain and vessels are part of the shutters.
        using var paint = new SurfaceTool();
        paint.Begin(Mesh.PrimitiveType.Triangles);
        Vessels(paint);
        Sack(paint, -.43f, 1.05f, new("c65a29"));
        Sack(paint, .43f, .86f, new("fff0bf"));
        street.Add(paint.Commit(), at(0, 0, 0), Vector3.One, Colors.White,
            new Basis(Vector3.Up, angle), Finish.Paint, 2);
    }

    private void Shutter(Bay b)
    {
        float top = b.Header - .31f;
        Panel(b.X, top / 2, b.Face, b.Width, top, b.Face + .01f, b.Metal, Finish.Shutter, 1);
        Panel(b.X, .115f, b.Face + .023f, b.Width, .115f, .035f, Ink);
        Panel(b.X, .225f, b.Face + .037f, .22f, .065f, .046f, new("a29a84"));
        foreach (int side in new[] { -1, 1 })
            Panel(b.X + side * (b.Width / 2 - .042f), top / 2, b.Face + .034f, .084f, top, .052f, Wood);
        Panel(b.X, b.Header, TrimFace, b.Width, .62f, .15f, b.Board, range: 1);
        street.Sign(at(b.X, b.Header, TrimFace + InkGap), angle, b.Text, TypeSize, White, 40);
    }

    private void Shawl(float offset, float length, Color cloth)
    {
        float x = Cloth.X + offset, hem = 1.85f - length, z = Cloth.Face + .016f;
        Panel(x, hem + length / 2, z, .56f, length, .02f, cloth, Finish.Fabric);
        Panel(x, hem + .13f, z + .009f, .54f, .055f, .012f, White);
        Panel(x, hem + .06f, z + .009f, .54f, .022f, .012f, Ink);
        for (int i = -3; i <= 3; i++)
            Panel(x + i * .077f, hem - .038f, z, .026f, .08f, .018f, cloth);
    }

    private static void Vessels(SurfaceTool paint)
    {
        Color lip = new("ffe4a0"), bronze = new("a6652e");
        Profile(paint, Brass, -.48f, .63f, 1,
            (0, .14f, bronze), (.07f, .25f, bronze), (.32f, .39f, Gold), (.54f, .36f, Gold),
            (.76f, .17f, bronze), (.91f, .15f, Gold), (.99f, .24f, lip), (1.04f, .24f, lip));
        for (int i = 0; i < 3; i++)
            Profile(paint, Brass, .48f, .63f + i * .27f, 1,
                (0, .18f, bronze), (.08f, .29f, Gold), (.21f, .36f, Gold), (.25f, .37f, lip));
    }

    private static void Sack(SurfaceTool paint, float offset, float scale, Color crop)
    {
        Color jute = new("b58b5d"), seam = new("74452e");
        Profile(paint, Grain, offset, .61f, scale,
            (0, .29f, seam), (.08f, .36f, jute), (.38f, .34f, jute), (.41f, .34f, seam),
            (.46f, .34f, seam), (.49f, .34f, jute), (.70f, .29f, jute), (.74f, .34f, White),
            (.80f, .34f, White), (.81f, .31f, crop), (.91f, .17f, crop), (.94f, .04f, crop));
    }

    // Each row folds back into the sheet at its edges. A narrow, off-centre light band
    // describes the turned forms without requiring a new reflective material.
    private static void Profile(SurfaceTool paint, Bay bay, float offset, float y, float scale,
        params (float Rise, float Half, Color Tint)[] rows)
    {
        void Vertex(int i, int j)
        {
            var row = rows[i];
            float u = j / 6f;
            float crown = i == 0 || i == rows.Length - 1 ? 0 : 1 - u * u;
            float shine = Mathf.Max(0, 1 - Mathf.Abs(u + .33f) * 4);
            var color = row.Tint.Darkened(.35f * u * u).Lightened(.18f * shine);
            paint.SetColor(color);
            paint.SetNormal(Vector3.Back);
            paint.AddVertex(new(bay.X + offset + u * row.Half * scale, y + row.Rise * scale,
                bay.Face - .002f + .026f * crown));
        }
        for (int i = 1; i < rows.Length; i++)
            for (int j = -6; j < 6; j++)
            {
                Vertex(i - 1, j); Vertex(i, j); Vertex(i, j + 1);
                Vertex(i - 1, j); Vertex(i, j + 1); Vertex(i - 1, j + 1);
            }
    }
}

using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

internal sealed partial class Civic
{
    // One turned section for the shaft rather than a stack of shrinking cylinders.
    // The thin collars and the deck have their own overhanging profiles.
    private void Turn(Color paint, params (float Radius, float Height)[] profile)
    {
        const int steps = 48;
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int j = 1; j < profile.Length; j++)
        {
            var (r0, y0) = profile[j - 1];
            var (r1, y1) = profile[j];
            for (int i = 0; i <= steps; i++)
            {
                var outwards = Vector3.Back.Rotated(Vector3.Up, Mathf.Tau * i / steps);
                var normal = (outwards * (y1 - y0) - Vector3.Up * (r1 - r0)).Normalized();
                tool.SetNormal(normal);
                tool.AddVertex(outwards * r0 + Vector3.Up * y0);
                tool.SetNormal(normal);
                tool.AddVertex(outwards * r1 + Vector3.Up * y1);
                if (i == 0) continue;
                int first = ((j - 1) * (steps + 1) + i - 1) * 2;
                tool.AddIndex(first);
                tool.AddIndex(first + 1);
                tool.AddIndex(first + 2);
                tool.AddIndex(first + 1);
                tool.AddIndex(first + 3);
                tool.AddIndex(first + 2);
            }
        }
        _m.Add(tool.Commit(), _site.Origin, Vector3.One, paint, Basis.Identity, Finish.Paint, 0);
    }

    private void RoundContact(float radius, float bottom, float top, string name,
        float baseRadius, float upperRadius, float height)
    {
        var body = new StaticBody3D
        {
            Name = name, Position = _site.Origin + Vector3.Up * _m.Offset, CollisionLayer = 1
        };
        body.AddChild(new CollisionShape3D
        {
            Position = Vector3.Up * ((bottom + top) * .5f),
            Shape = new CylinderShape3D { Radius = radius, Height = top - bottom }
        });
        // The clipped camera can pass above a low plinth. Give it a tapered
        // contact matching the glass or masonry instead of a tall fat cylinder.
        var points = new Vector3[64];
        for (int i = 0; i < 32; i++)
        {
            var outward = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 32);
            points[i] = outward * baseRadius + Vector3.Up * top;
            points[i + 32] = outward * upperRadius + Vector3.Up * height;
        }
        body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = points } });
        _root.AddChild(body);
    }

    private readonly CylinderMesh _disc = new() { Height = 1, RadialSegments = 16, Rings = 1 };
    private readonly CylinderMesh _collar = new() { Height = 1, RadialSegments = 48, Rings = 1 };
    private void Disc(Vector3 p, float yaw, float radius, float depth, Color paint, int range = 1) =>
        _m.Add(_disc, p, new(2 * radius, depth, 2 * radius), paint,
            new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Mathf.Pi / 2), Finish.Paint, range);

    private void Tower()
    {
        var cut = SetGrade(10, -10, 10);
        var origin = _site.Origin;
        Vector3 Point(float angle, float height, float radius) =>
            origin + Vector3.Up * height + Vector3.Back.Rotated(Vector3.Up, angle) * radius;
        // The circular retaining wall is the full (closed) player contact.
        RoundContact(9.48f, -cut, 2.92f, "DharaharaPlinth", 6.72f, 4.29f, 56.6f);
        _m.Occlude(origin + Vector3.Up * 30, new(5.8f, 52, 5.8f), 0);
        Turn(Dressed, (9.48f, -cut), (9.48f, 2.67f), (9.56f, 2.73f), (9.56f, 2.88f),
            (9.49f, 2.92f), (6.6f, 2.92f));
        for (int i = 0; i < 4; i++)
            _m.Add(_collar, origin + Vector3.Up * (.47f + .56f * i), new(19.05f, .075f, 19.05f),
                Ash, Basis.Identity, Finish.Paint, 1);
        Turn(Lime, (7.2f, 2.92f), (7.2f, 3.16f), (6.8f, 3.34f), (6.8f, 3.6f), (6.62f, 3.72f),
            (4.29f, 56.6f), (4.5f, 56.67f), (4.5f, 56.86f), (5.15f, 57.12f), (6.8f, 57.12f),
            (6.8f, 57.54f), (4.11f, 57.54f), (4.11f, 60.5f), (4.37f, 60.72f), (4.37f, 60.98f),
            (4.07f, 61.04f), (4.07f, 61.8f), (4.2f, 61.85f), (4.2f, 62), (4.05f, 62),
            (3.97f, 62.53f), (3.75f, 63.18f), (3.45f, 63.76f), (3.05f, 64.23f), (2.55f, 64.65f),
            (1.84f, 65.09f), (.96f, 65.39f), (.45f, 65.5f));
        Turn(Gold, (.83f, 65.36f), (.85f, 65.6f), (.66f, 65.76f), (.61f, 66.03f), (.53f, 66.13f),
            (.54f, 66.45f), (.28f, 66.83f), (.34f, 67.05f), (.26f, 67.35f), (.18f, 70.7f),
            (.24f, 70.87f), (.16f, 71.04f), (.01f, 72));
        for (int i = 0; i < 10; i++)
            _m.Drum(origin + Vector3.Up * (67.46f + i * .32f), .61f - .024f * i, .085f, Gold);

        float Shaft(float y) => float.Lerp(6.62f, 4.29f, (y - 3.72f) / (56.6f - 3.72f));
        for (int i = 1; i < 9; i++)
        {
            float y = 3.72f + i * 5.88f, r = Shaft(y);
            // Share the same cylindrical meshes for all the illuminated collars.
            _m.Add(_collar, origin + Vector3.Up * y, new(2 * r + .4f, .13f, 2 * r + .4f),
                Amber, Basis.Identity, Finish.Lamp, 1);
            foreach (var side in new[] { -1, 1 })
                _m.Add(_collar, origin + Vector3.Up * (y + side * .14f), new(2 * r + .44f, .15f, 2 * r + .44f),
                    Chalk, Basis.Identity, Finish.Paint, 0);
        }

        // Helical sequence of deep round openings. The external bands group
        // floors in pairs, unlike a conventional high-rise window grid.
        for (int i = 0; i < 18; i++)
        {
            float angle = -.61f + i * Mathf.Tau / 8, y = 5.17f + i * 2.94f, r = Shaft(y);
            Disc(Point(angle, y, r), angle, .48f, .16f, Chalk);
            Disc(Point(angle, y, r + .09f), angle, .4f, .07f, Ash);
            Disc(Point(angle, y, r + .13f), angle, .32f, .026f, Ink, 0);
        }

        // A single east entrance on the plinth and eight arches above the deck.
        Block(0, 5.79f, 6.29f, 2.98f, 4.18f, .8f, Lime);
        Block(0, 7.94f, 6.29f, 3.28f, .18f, 1.12f, Chalk);
        for (int i = 0; i < 5; i++)
        {
            float rise = .16f * (i + 1);
            Block(0, 2.92f + rise / 2, 8.29f - .31f * i, 3.06f, rise, .34f, Ash);
        }
        for (int i = -1; i < 8; i++)
        {
            bool entry = i < 0;
            float a = entry ? _site.Yaw : Mathf.Tau * i / 8;
            float r = entry ? 6.66f : 4.11f, floor = entry ? 3.72f : 57.54f;
            float h = entry ? 2.88f : 1.67f, half = entry ? 1.08f : .52f;
            var across = Vector3.Right.Rotated(Vector3.Up, a);
            _m.Box(Point(a, floor + h / 2, r), new(half * 2, h, .23f), Bottle, a);
            Disc(Point(a, floor + h, r), a, half, .19f, Bottle);
            foreach (int side in new[] { -1, 1 })
                _m.Box(Point(a, floor + h / 2, r + .125f) + across * (side * half),
                    new(.16f, h, .21f), Chalk, a);
            Arc(Point(a, floor + h, r + .125f), across, half, .16f, .21f, Chalk, 1);
            _m.Box(Point(a, floor + h / 2, r + .13f), new(.065f, h, .06f), Iron, a);
        }

        for (int i = 0; i < 40; i++)
        {
            float a = Mathf.Tau * i / 40, b = Mathf.Tau * (i + 1) / 40;
            _m.Box(Point(a, 58.2f, 6.67f), new(.059f, 1.36f, .06f), Iron, a);
            for (int row = 0; row < 4; row++)
            {
                float y = 57.72f + row * .38f;
                _m.Beam(Point(a, y, 6.67f), Point(b, y, 6.67f), row == 3 ? .081f : .04f, Iron, row == 3 ? 0 : 1);
            }
            if (i % 2 == 0) _m.Ball(Point(a, 57.08f, 6.3f), new(.26f, .12f, .26f), Amber, 1, Finish.Lamp);
        }
    }

    private void Memorial()
    {
        float cut = SetGrade(6, -6, 6);
        var origin = _site.Origin;
        RoundContact(5.98f, -cut, .82f, "DharaharaMemorial", 5.87f, .12f, 7.64f);
        Turn(Ash, (5.98f, -cut), (5.98f, .7f), (5.9f, .82f), (.01f, .82f));
        _m.Drum(origin + Vector3.Up * 1.74f, 5.52f, 1.85f, new("977361"));
        for (int i = 0; i < 16; i++)
        {
            float a = Mathf.Tau * i / 16;
            var edge = Vector3.Back.Rotated(Vector3.Up, a);
            float h = 1.75f + .32f * Mathf.Cos(a) + .11f * Mathf.Sin(a * 5);
            _m.Box(origin + edge * 2.58f + Vector3.Up * (.82f + h / 2),
                new(1.13f, h, .71f), new("ad7359"), a, Finish.Brick);
            _m.Beam(origin + edge * 5.87f + Vector3.Up * .82f,
                origin + edge * .12f + Vector3.Up * 7.64f, .12f, Lime, 1);
            for (int j = 1; j <= 5; j++)
            {
                var centre = origin + Vector3.Up * (.82f + 6.82f * j / 6);
                float r = 5.87f - 5.75f * j / 6;
                _m.Beam(centre + edge * r, centre + edge.Rotated(Vector3.Up, Mathf.Tau / 16) * r, .086f, Ash, 1);
            }
        }
        _root.AddChild(new MeshInstance3D
        {
            Name = "DharaharaMemorialGlazing", Position = origin + Vector3.Up * (_m.Offset + 4.23f),
            Mesh = new CylinderMesh { TopRadius = .12f, BottomRadius = 5.87f, Height = 6.82f, RadialSegments = 16, Rings = 1 },
            MaterialOverride = new StandardMaterial3D
            {
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new(.54f, .74f, .78f, .32f),
                Roughness = .12f, Metallic = .17f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 145
        });
    }
}

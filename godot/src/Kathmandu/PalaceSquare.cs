using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>West gate and Nasal Chowk, with the separate raised Taleju precinct to
/// the northeast. Dimensions are local to the square. See docs/kathmandu-palace-views.md.</summary>
internal sealed partial class PalaceSquare(StreetMesh mesh)
{
    private static readonly Color Fired = new("be7455"), Tile = new("97543f"), Lime = new("f2e7d0"),
        Slab = new("ae9985"), Sal = new("492a20"), Cut = new("915539"), Ink = new("211915"),
        Ochre = new("bd8743"), Gilt = new("e5b459"), Copper = new("788269");
    private const float West = -Mathf.Pi / 2;
    private const float GateZ = -17;

    internal static void Build(StreetMesh mesh)
    {
        var site = new PalaceSquare(mesh);
        site.GateRange();
        site.Court();
        site.Temple();
        site.FinishRoofs();
    }

    private static Vector3 At(float x, float y, float z) => Durbar + new Vector3(x, y, z);

    // In a facade frame positive depth faces the viewer. Keep all carved details
    // separate from the structural collision, particularly above the passage.
    private sealed record Face(StreetMesh Mesh, Vector3 Origin, float Yaw)
    {
        internal Vector3 Point(float x, float y, float z) =>
            Origin + new Vector3(x, y, z).Rotated(Vector3.Up, Yaw);

        internal void Box(float x, float y, float z, float w, float h, float d, Color c,
            int range = 1, Finish finish = Finish.Paint, bool solid = false) =>
            Mesh.Box(Point(x, y, z), new(w, h, d), c, Yaw, finish, range, solid);

        internal void Band(float x, float y, float z, float w, float h, float d, int strip = 0) =>
            Mesh.Trim(Point(x, y, z), new(w, h, d), Yaw, new("d4976d"), strip, 1);

        internal void Arch(float x, float y, float z, float radius, float height, float width, Color color)
        {
            Vector3 Prev(int i)
            {
                float a = Mathf.Pi * i / 10;
                return Point(x + radius * Mathf.Cos(a), y + height * Mathf.Sin(a), z);
            }
            for (int i = 0; i < 10; i++)
                Mesh.Beam(Prev(i), Prev(i + 1), width, color, 1);
        }

        internal void Strut(float x, float y, float overhang, float height)
        {
            var a = Point(x, y - height, 0);
            var b = Point(x, y, overhang);
            Mesh.Beam(a, b, .14f, Sal, 1);
            Mesh.Beam(a.Lerp(b, .18f), a.Lerp(b, .54f), .22f, Cut, 1, .18f);
            Mesh.Beam(a.Lerp(b, .66f), a.Lerp(b, .86f), .195f, Sal, 1, .21f);
            Box(x, y - .08f, overhang - .08f, .29f, .16f, .38f, Sal);
        }
    }

    private void GateRange()
    {
        var west = new Face(mesh, At(8.3f, 0, GateZ), West);
        var inside = new Face(mesh, At(12.4f, 0, GateZ), -West);
        // No ground-level plate or continuous occluder across the portal.
        foreach (int side in new[] { -1, 1 })
        {
            west.Box(4.85f * side, 1.45f, -2.05f, 7.1f, 2.9f, 4.1f, Lime, 0, Finish.Stucco, true);
            west.Box(4.85f * side, .205f, -2.05f, 7.12f, .41f, 4.24f, Slab, 1, Finish.Stone);
            // Recessed open leaves, within the width of the jambs.
            west.Box(1.23f * side, 1.445f, -1.26f, .15f, 2.87f, 2.1f, Sal);
            west.Box(1.22f * side, 1.45f, -3.76f, .16f, 2.9f, .36f, Cut);
            foreach (float y in new[] { .34f, 1.08f, 2.42f })
                west.Box(1.15f * side, y, -1.26f, .07f, .1f, 2.1f, Ochre);
            mesh.Wall(west.Point(1.21f * side, 1.45f, -2.05f), new(.19f, 2.9f, 4.1f), West);
        }
        west.Box(0, 5.57f, -2.05f, 16.8f, 5.34f, 4.1f, Lime, 0, Finish.Stucco, true);
        for (int i = 0; i < 6; i++)
            west.Box(0, 2.82f, -.34f - .69f * i, 2.6f, .2f, .22f, Sal);
        west.Box(0, .001f, -2.05f, 2.58f, .03f, 4.2f, Slab, 1, Finish.Stone);
        foreach (var face in new[] { west, inside })
        {
            face.Box(0, 5.42f, .42f, 17.12f, .24f, 1.14f, Sal, 0);
            face.Box(0, 5.56f, .49f, 17.18f, .08f, 1.17f, Cut);
            for (int i = -5; i <= 5; i++)
            {
                float x = i * 1.49f;
                if (Mathf.Abs(i) > 1)
                {
                    foreach (float jamb in new[] { -.5f, .5f })
                        face.Box(x + jamb, 1.1f, .045f, .088f, 1.44f, .085f, Slab);
                    face.Arch(x, 1.82f, .045f, .5f, .65f, .088f, Slab);
                    face.Strut(x, 5.31f, .86f, 1.11f);
                }
                face.Box(x, 6.72f, .93f, .113f, 2.48f, .115f, Sal);
                face.Box(x, 7.83f, .93f, .38f, .18f, .2f, Cut);
                face.Box(x, 6.74f, .02f, .82f, 1.92f, .11f, Sal);
                face.Box(x, 6.85f, .09f, .71f, 1.54f, .05f, new("375045"));
                face.Box(x, 5.95f, .915f, 1.49f, .068f, .09f, Sal);
                if (i == 5) continue;
                for (int j = 1; j <= 7; j++)
                    face.Box(x + j * .18625f, 5.76f, .917f, .055f, .37f, .06f, Sal, 2);
            }
            face.Box(0, 7.99f, .68f, 17.4f, .2f, 1.47f, Sal, 0);
        }
        Roof(10.35f, GateZ, 8.19f, 3.64f, 9.54f, .09f, 6, 1.46f);
        Portal(west);
        EndGallery(10.35f, -8.6f, 4.1f, 0, true);
        EndGallery(10.35f, -25.4f, 4.1f, Mathf.Pi, true);

        // A lower wall leaves a sightline north of the gallery to Taleju.
        var wall = new Face(mesh, At(8.3f, 0, -29.43f), West);
        wall.Box(0, 1.13f, -.26f, 8.06f, 2.26f, .52f, Fired, 0, Finish.Brick, true);
        wall.Box(0, 2.31f, -.26f, 8.22f, .16f, .8f, Slab, 0, Finish.Stone);
        wall.Box(0, 2.48f, -.26f, 8.33f, .2f, 1.1f, Tile, 0, Finish.Tile);
    }

    private void Portal(Face f)
    {
        Color blue = new("387481"), red = new("9c3025");
        // Match the projecting portal cheeks. A capsule can still move in a
        // straight line either way under the gold head with both shutters open.
        foreach (int side in new[] { -1, 1 })
            mesh.Wall(f.Point(side * 1.64f, 1.45f, .22f), new(1.05f, 2.9f, .46f), West);
        f.Box(0, 3.96f, .066f, 4.28f, 2.16f, .21f, blue, 0);
        f.Box(0, 3.32f, .21f, 4.69f, .16f, .44f, Sal);
        f.Band(0, 3.08f, .2f, 4.43f, .34f, .17f, 2);
        f.Box(0, 2.8f, .15f, 3.04f, .27f, .61f, Ochre);
        f.Box(0, 2.68f, .19f, 2.78f, .09f, .64f, Gilt);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 1.39f, y = i == 0 ? 4.48f : 4.32f;
            f.Box(x, 3.79f, .18f, 1.26f, .73f, .085f, new("295561"));
            f.Arch(x, y, .245f, .65f, .47f, .108f, Ochre);
            f.Box(x, 3.95f, .27f, .61f, .12f, .17f, Cut);
            f.Box(x, y + .51f, .23f, .19f, .24f, .21f, Gilt);
            foreach (int s in new[] { -1, 1 })
            {
                f.Box(x + s * .65f, (y + 3.4f) / 2, .22f, .09f, y - 3.4f, .15f, Cut);
                f.Box(x + s * .65f, y, .23f, .23f, .14f, .23f, red);
            }
        }
        foreach (int s in new[] { -1, 1 })
        {
            f.Box(s * 1.72f, 1.45f, .11f, .86f, 2.9f, .34f, blue, 0);
            f.Box(s * 1.35f, 1.45f, .12f, .41f, 2.9f, .54f, Ochre);
            for (int k = 0; k < 3; k++)
                f.Box(s * (1.17f + .135f * k), 1.39f, .416f, .06f, 2.76f, .095f, k == 1 ? Cut : Gilt);
            for (int k = 0; k < 7; k++)
                f.Box(s * 1.86f, .28f + k * .395f, .296f, .18f, .21f, .06f, red, 2);
            // Pale stone guardians. Keep their pedestals clear of the doorway.
            float x = s * 2.19f;
            f.Box(x, .25f, .82f, .86f, .5f, 1.21f, Slab, 0, Finish.Stone, true);
            f.Box(x, .53f, .82f, .96f, .11f, 1.28f, Lime);
            mesh.Wall(f.Point(x, 1.12f, .92f), new(.71f, 1.31f, 1.09f), West);
            mesh.Ball(f.Point(x, .94f, .76f), new(.78f, .75f, .55f), Lime);
            mesh.Ball(f.Point(x, 1.29f, .99f), new(.53f, .88f, .52f), Lime);
            mesh.Ball(f.Point(x, 1.59f, 1.1f), new(.52f, .51f, .55f), Ochre);
            mesh.Ball(f.Point(x, 1.6f, 1.28f), new(.36f, .3f, .4f), Lime);
            mesh.Ball(f.Point(x, 1.54f, 1.422f), new(.12f, .09f, .23f), red);
            foreach (int side in new[] { -1, 1 })
            {
                float dx = side * .17f;
                mesh.Beam(f.Point(x + dx, 1.23f, 1.04f), f.Point(x + dx, .59f, 1.24f), .151f, Lime, 1);
                mesh.Ball(f.Point(x + dx * .75f, 1.68f, 1.36f), Vector3.One * .063f, Ink);
                mesh.Ball(f.Point(x + dx, 1.785f, 1.16f), Vector3.One * .15f, Lime);
            }
        }
        // Cloth-covered marker under the parasol on the left of the gate.
        var p = f.Point(-3.41f, 0, 1.26f);
        f.Box(-3.41f, .78f, 1.26f, .93f, 1.56f, .93f, Slab, 0, Finish.Stone, true);
        f.Box(-3.41f, 1.6f, 1.26f, 1.15f, .13f, 1.15f, Sal);
        mesh.Drum(p + Vector3.Up * 2.21f, .67f, 1.08f, red);
        mesh.Ball(p + Vector3.Up * 2.71f, new(.65f, .62f, .65f), red);
        mesh.Drum(p + Vector3.Up * 3.17f, .068f, .55f, Ochre);
        mesh.Drum(p + Vector3.Up * 3.39f, 1.56f, .17f, red);
        mesh.Ball(p + Vector3.Up * 3.48f, new(1.6f, .32f, 1.6f), Sal);
        mesh.Ball(p + Vector3.Up * 3.72f, new(.13f, .29f, .13f), Gilt);
    }

    private void Court()
    {
        // Keep the square's continuous floor collision through the shaded passage.
        mesh.Box(At(17.6f, .001f, GateZ), new(10.47f, .024f, 8.37f), new("b7927b"),
            kind: Finish.Stone);
        mesh.Box(At(11.9f, .011f, GateZ), new(1, .028f, 2.52f), new("8d7866"),
            kind: Finish.Stone);
        foreach (int side in new[] { -1, 1 })
        {
            mesh.Box(At(17.6f, .009f, GateZ + side * 3.64f), new(10.4f, .02f, .3f),
                new("7d726a"), kind: Finish.Stone);
            mesh.Box(At(17.6f + side * 4.65f, .009f, GateZ), new(.3f, .02f, 6.96f),
                new("7d726a"), kind: Finish.Stone);
        }

        // North and south ranges wrap between the two taller ones. Deep reveals
        // are cut from the last 26 cm of masonry on both faces of every wing.
        Wing(17.6f, -23.275f, 10.4f, 4.25f, 4, 2, 0);
        Wing(17.6f, -10.725f, 10.4f, 4.25f, 4, 2, 0);
        Wing(25.2f, -14.875f, 12.55f, 4.8f, 5, 3, West);
        Roof(17.6f, -23.275f, 6.15f, 5.57f, 3.15f, 3.5f, .08f, 1.36f);
        Roof(17.6f, -10.725f, 6.15f, 5.57f, 3.15f, 3.5f, .08f, 1.36f);
        Roof(25.2f, -14.875f, 9.15f, 3.64f, 7.55f, .09f, 4.01f, 1.42f);

        // Projecting timber gallery and the arched cap above the brick corner.
        var centre = At(25.2f, 0, -13.1f);
        mesh.Box(centre + Vector3.Up * 10.9f, new(3.66f, 2.4f, 4.48f), Fired,
            kind: Finish.Brick, range: 0);
        for (int i = 0; i < 4; i++)
        {
            float yaw = i * Mathf.Pi / 2;
            float half = i % 2 == 0 ? 2.24f : 1.83f;
            var f = new Face(mesh, centre + (Vector3.Back * half).Rotated(Vector3.Up, yaw), yaw);
            f.Box(0, 11.1f, .062f, 2.86f, 1.2f, .16f, Ink, 0);
            f.Band(0, 10.55f, .16f, 3.02f, .19f, .27f);
            for (int j = -2; j <= 2; j++)
            {
                f.Box(j * .66f, 11.1f, .21f, .125f, 1.13f, .19f, Cut);
                if (j % 2 == 0) f.Strut(j * .66f, 11.95f, .8f, .69f);
            }
        }
        Roof(25.2f, -13.1f, 12.05f, 2.97f, 3.37f, 1.65f, 1.92f, .86f);
        Barrel(25.2f, -13.1f, 12.88f);
        EndGallery(25.2f, -8.6f, 4.8f, 0, false);
    }

    private void Wing(float x, float z, float length, float depth, int bays, int levels, float yaw)
    {
        float height = levels * 3 + .22f;
        var centre = At(x, height / 2, z);
        mesh.Box(centre, new(length, height, depth - .52f), Fired, yaw, Finish.Brick, 0);
        mesh.Wall(centre, new(length, height, depth), yaw);
        mesh.Occlude(centre, new(length, height, depth - .52f), yaw);
        float pitch = length / bays;
        foreach (float a in new[] { yaw, yaw + Mathf.Pi })
        {
            var f = new Face(mesh, At(x, 0, z) + (Vector3.Back * (depth / 2)).Rotated(Vector3.Up, a), a);
            for (int row = 0; row < levels; row++)
            {
                float y = row * 3;
                f.Box(0, y + 2.91f, -.09f, length, .18f, .43f, Sal, 0);
                f.Box(0, y + 2.69f, -.13f, length, .26f, .26f, Fired, 0, Finish.Brick);
                for (int i = 0; i < bays; i++)
                {
                    bool door = row == 0 && (i == bays / 2 || i == 0);
                    float u = (i - (bays - 1) * .5f) * pitch;
                    float w = door ? 1.25f : row == levels - 1 ? 1.78f : 1.02f;
                    float bottom = door ? .04f : y + .97f;
                    float top = y + 2.3f;
                    if (row == 0 && !door)
                        f.Box(u, .14f, -.07f, pitch, .28f, .41f, Slab, 0, Finish.Stone);
                    foreach (int s in new[] { -1, 1 })
                        f.Box(u + s * (w + pitch) / 4, y + 1.28f, -.13f,
                            (pitch - w) / 2, 2.56f, .26f, Fired, 0, Finish.Brick);
                    if (!door)
                        f.Box(u, y + .485f, -.13f, w, .97f, .26f, Fired, 0, Finish.Brick);
                    f.Box(u, y + 2.43f, -.13f, w, .26f, .26f, Fired, 0, Finish.Brick);
                    Opening(f, u, bottom, top, w, door);
                    if (row == levels - 1) f.Strut(u - pitch * .43f, y + 3.07f, .82f, 1.2f);
                }
            }
        }
    }

    private void Opening(Face f, float x, float bottom, float top, float w, bool door)
    {
        float h = top - bottom, mid = (bottom + top) / 2;
        f.Box(x, mid, -.225f, w, h, .09f, Ink, 0);
        foreach (int sign in new[] { -1, 1 })
        {
            float edge = x + sign * w / 2;
            f.Box(edge, mid, -.045f, .18f, h, .32f, Sal);
            f.Box(edge + sign * .021f, mid, .128f, .059f, h, .052f, Cut);
            f.Box(edge, top - .095f, .083f, .25f, .19f, .158f, Cut);
            f.Box(edge, bottom + .13f, .081f, .23f, .26f, .15f, Cut);
        }
        f.Box(x, bottom, -.014f, w + .42f, door ? .075f : .155f, .48f, door ? Slab : Sal);
        f.Box(x, top, -.015f, w + .44f, .18f, .5f, Sal);
        f.Band(x, top + .027f, .25f, w + .39f, .14f, .054f);
        f.Box(x, top + .143f, .038f, w + .53f, .107f, .53f, Cut);
        if (door)
        {
            for (int i = -3; i <= 3; i++)
                f.Box(x + i * w / 7, mid, -.128f, w / 7 - .014f, h, .12f, i % 2 == 0 ? Sal : new("643b29"));
            f.Box(x, mid, -.032f, .078f, h, .09f, Cut);
            foreach (int s in new[] { -1, 1 })
            {
                f.Box(x + s * .27f, mid, -.052f, .4f, .079f, .05f, Ink);
                mesh.Ball(f.Point(x + s * .12f, mid, -.015f), Vector3.One * .106f, Ochre);
            }
            return;
        }

        f.Band(x, bottom - .14f, .069f, w + .24f, .14f, .23f, 2);
        // Diagonal rails meet the four sides exactly, with a second layer behind.
        for (int i = 1; i < 16; i++)
        {
            float u = Mathf.Min(i, 8) * .125f, v = Mathf.Max(i - 8, 0) * .125f;
            foreach (int s in new[] { -1, 1 })
            {
                float z = -.088f + .024f * s;
                mesh.Beam(f.Point(x + s * (u - .5f) * w, bottom + v * h, z),
                    f.Point(x + s * (v - .5f) * w, bottom + u * h, z), .041f, Cut, 2);
            }
        }
        if (w < 1.4f) return;
        foreach (int s in new[] { -1, 1 })
            f.Box(x + s * .297f, mid, .035f, .124f, h, .22f, Sal);
        for (int i = -1; i <= 1; i++)
            f.Arch(x + i * .592f, top - .32f, .025f, .25f, .24f, .072f, Sal);
    }

    private void EndGallery(float x, float z, float width, float yaw, bool plaster)
    {
        // The narrow ends face New Road and the path north. Each carries an oriel.
        var f = new Face(mesh, At(x, 0, z), yaw);
        for (int i = 0; i < 3; i++)
        {
            float y = i * (plaster ? 2.7f : 3);
            float projection = i == 2 ? .54f : .03f;
            float w = i == 2 ? 2.75f : 1.67f;
            f.Box(0, y + 1.52f, projection / 2, w, 1.62f, projection + .034f, Sal, 0);
            f.Box(0, y + .68f, projection / 2, w + .45f, .18f, projection + .36f, Sal);
            f.Box(0, y + 2.32f, projection / 2, w + .55f, .19f, projection + .42f, Sal, 0);
            f.Band(0, y + 2.32f, projection + .23f, w + .43f, .15f, .09f, 2);
            foreach (int side in new[] { -1, 1 })
            {
                if (i == 2)
                    f.Strut(side * 1.07f, y + .61f, .51f, .88f);
                f.Box(side * w / 2, y + 1.54f, projection + .047f, .17f, 1.42f, .22f, Cut);
            }
            for (int j = -1; j <= 1; j++)
            {
                float u = j * w / 3;
                f.Box(u, y + 1.51f, projection + .021f, w / 3 - .15f, 1.35f, .062f, Ink);
                for (int k = -1; k <= 1; k++)
                    f.Box(u + k * w / 14, y + 1.51f, projection + .083f, .046f, 1.34f, .069f, Cut, 2);
            }
            if (i == 2) continue;
            f.Box(0, y + (plaster ? 2.69f : 2.93f), .031f, width + .15f, .14f, .218f, plaster ? Slab : Sal);
        }
    }
}

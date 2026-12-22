using Godot;

namespace Everest.Kathmandu;

internal sealed partial class PalaceSquare
{
    private const float TempleX = 29.4f, TempleZ = -27.45f;
    private static Vector3 Centre(float y) => At(TempleX, y, TempleZ);

    private void Temple()
    {
        // Twelve masonry stages, including the high enclosure at the eighth.
        // No visitor path, stairs, collision with a false deck, or ritual inside.
        float y = 0;
        for (int i = 0; i < 12; i++)
        {
            float span = 12.6f - .46f * i;
            float height = i == 7 ? 1.36f : .54f;
            mesh.Box(Centre(y + height / 2), new(span, height, span),
                i % 2 == 0 ? Fired : new("a8654e"), kind: Finish.Brick, range: 0);
            y += height;
            mesh.Box(Centre(y - .044f), new(span + .07f, .092f, span + .07f),
                i == 7 ? Lime : Slab, kind: Finish.Stone, range: 0);
        }
        // The entire masonry base is closed. Keep occlusion inside its smallest stage.
        mesh.Wall(Centre(y / 2), new(12.6f, y, 12.6f));
        mesh.Occlude(Centre(y / 2), new(7.5f, y, 7.5f), 0);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2;
            var radius = Vector3.Back.Rotated(Vector3.Up, a);
            var f = new Face(mesh, Centre(0) + radius * 4.69f, a);
            f.Box(0, 4.45f, .096f, 1.41f, 1.46f, .37f, Cut, 0);
            f.Box(0, 4.37f, .312f, .88f, 1.29f, .13f, Ink);
            f.Arch(0, 4.7f, .407f, .45f, .32f, .11f, Ochre);
            f.Box(0, 5.2f, .22f, 1.76f, .146f, .95f, Slab);
            // One two-tier pavilion at each corner and one on each lower face.
            Satellite(f.Point(-4.84f, 3.24f, .16f));
            Satellite(f.Point(1.95f, 1.62f, .77f));
        }

        // Wide shelter below, two decreasing metal roofs and a slender finial.
        Storey(y, 10.96f, 6.43f, 10.9f, 4.21f, 1.58f, 7);
        Storey(12.48f, 14.24f, 4.22f, 7.1f, 2.45f, 1.27f, 5);
        Storey(15.45f, 16.68f, 2.48f, 4.47f, .77f, .78f, 3);
        Crown(17.46f);
    }

    private void Satellite(Vector3 p)
    {
        mesh.Box(p + Vector3.Up * .47f, new(.79f, 1.08f, .79f), Fired, kind: Finish.Brick, range: 0);
        mesh.Box(p + Vector3.Up * 1.29f, new(.61f, .76f, .61f), Sal, range: 0);
        var local = p - Streets.Durbar;
        Roof(local.X, local.Z, p.Y + .94f, .794f, .794f, .26f, .26f, .31f);
        Roof(local.X, local.Z, p.Y + 1.56f, .595f, .595f, .07f, .07f, .29f);
        mesh.Drum(p + Vector3.Up * 1.95f, .071f, .26f, Ochre);
    }

    private void Storey(float floor, float eaves, float width, float span, float top, float rise, int posts)
    {
        float height = eaves - floor;
        mesh.Box(Centre(floor + height / 2), new(width, height + .22f, width), Fired,
            kind: Finish.Brick, range: 0);
        for (int i = 0; i < 4; i++)
        {
            float yaw = i * Mathf.Pi / 2;
            var f = new Face(mesh, Centre(floor) + (Vector3.Back * (width / 2)).Rotated(Vector3.Up, yaw), yaw);
            float transom = height * .63f;
            f.Box(0, transom, .053f, width + .32f, .21f, .35f, Sal, 0);
            f.Box(0, transom + .135f, .094f, width + .39f, .062f, .41f, Cut);
            f.Band(0, transom + .27f, .109f, width + .14f, .21f, .245f);
            f.Box(0, .079f, .029f, width + .15f, .175f, .269f, Ink, 0);
            if (posts == 7) Doors(f);
            else
            {
                f.Box(0, transom * .52f, .071f, width * .53f, transom, .16f, Sal, 0);
                for (int k = -1; k <= 1; k++)
                    f.Box(k * width * .154f, transom * .5f, .169f, width * .112f,
                        transom * .72f, .06f, Ink);
            }
            float overhang = (span - width) / 2;
            for (int j = 0; j < posts; j++)
            {
                float x = ((float)j / (posts - 1) - .5f) * (width - .31f);
                f.Strut(x, height, overhang - .34f, height - transom);
            }
            var corner = f.Point(width / 2, transom, 0);
            mesh.Beam(corner, f.Point(span / 2 - .25f, height + .12f, overhang - .25f), .22f, Sal, 0);
            // Bells along the fascia and a deeper pendant at the turn of each hip.
            int pairs = Mathf.FloorToInt(span / 1.05f);
            for (int j = -pairs; j <= pairs; j++)
            {
                float x = j * (span / 2 - .43f) / pairs;
                bool end = Mathf.Abs(j) == pairs;
                float length = end ? .43f : .17f;
                var point = f.Point(x, height - .14f + (end ? .09f : 0), overhang - .125f);
                mesh.Box(point - Vector3.Up * length / 2, new(.031f, length, .031f), Ochre, range: 2);
                if (end) mesh.Ball(point - Vector3.Up * length, Vector3.One * .166f, Gilt, 2);
                else mesh.Box(point - Vector3.Up * length, new(.08f, .092f, .08f), Gilt, range: 2);
            }
        }
        Roof(TempleX, TempleZ, eaves, span / 2, span / 2, top / 2, top / 2, rise, true);
    }

    private static void Doors(Face f)
    {
        f.Box(0, 1.14f, .065f, 3.82f, 2.28f, .21f, Sal, 0);
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 1.13f;
            float height = i == 0 ? 1.86f : 1.52f;
            f.Box(x, .18f + height / 2, .172f, .78f, height, .06f, Gilt, 0);
            f.Box(x, .18f + height / 2, .216f, .034f, height, .043f, Ochre);
            foreach (int side in new[] { -1, 1 })
            {
                f.Box(x + side * .468f, 1.12f, .208f, .14f, 2.23f, .28f, Cut);
                f.Box(x + side * .469f, 1.12f, .352f, .057f, 2.23f, .04f, Sal);
            }
            if (i != 0) f.Arch(x, 1.59f, .215f, .387f, .29f, .136f, Cut);
        }
        f.Arch(0, 2.16f, .382f, .64f, .58f, .137f, Ochre);
        foreach (int s in new[] { -1, 1 })
        {
            f.Box(s * 2.63f, 1.19f, .056f, .4f, .56f, .13f, Ink);
            f.Box(s * 2.63f, .94f, .103f, .51f, .073f, .23f, Cut);
            f.Arch(s * 2.63f, 1.47f, .071f, .22f, .16f, .09f, Sal);
        }
    }

    private void Crown(float y)
    {
        mesh.Box(Centre(y), new(.96f, .21f, .96f), Ochre, range: 0);
        mesh.Drum(Centre(y + .23f), .82f, .28f, Gilt, 0);
        mesh.Ball(Centre(y + .59f), new(.72f, .81f, .72f), Gilt, 0);
        mesh.Drum(Centre(y + 1.31f), .148f, 1.85f, Gilt, 0);
        for (int j = 0; j < 5; j++)
            mesh.Drum(Centre(y + .97f + j * .25f), .51f - j * .069f, .112f, Ochre, 0);
        for (int i = 0; i < 4; i++)
        {
            var p = Centre(y + .16f) + new Vector3(.43f, 0, .43f).Rotated(Vector3.Up, i * Mathf.Pi / 2);
            mesh.Beam(p, Centre(y + 1.95f), .051f, Ochre, 0);
            mesh.Ball(p + Vector3.Up * .162f, new(.15f, .24f, .15f), Gilt, 0);
        }
    }
}

using Godot;

namespace Everest.Kathmandu;

internal sealed partial class OuterSquare
{
    private static readonly Color Buff = new("ddaa77"), Rail = new("aa7b51");

    private void Kasthamandap()
    {
        // Leave the two axes open. Four principal timbers carry the inner bay.
        Block(0, .11f, 0, 19.2f, .22f, 19.2f, Slate, 0, Finish.Stone);
        Block(0, .45f, 0, 17.4f, .46f, 17.4f, Buff, 0, Finish.Brick);
        Block(0, .72f, 0, 17.54f, .11f, 17.54f, Stone, 0, Finish.Stone);
        Block(0, .97f, 0, 3.7f, .39f, 3.7f, Stone, 0, Finish.Stone);
        Block(0, 1.24f, 0, 3.35f, .16f, 3.35f, Slate, 1, Finish.Stone);
        foreach (int i in Both)
            foreach (int j in Both)
            {
                Block(i * 2.67f, 2.77f, j * 2.67f, .47f, 4.1f, .47f, Sal, 0);
                Block(i * 2.67f, .94f, j * 2.67f, .66f, .34f, .66f, Slate, 1, Finish.Stone);
                Block(i * 6.05f, 1.4f, j * 6.05f, 3.94f, 1.26f, 3.94f, Buff, 0, Finish.Brick);
            }
        Block(0, 4.74f, 0, 16.64f, .23f, 16.64f, Dark, 0);
        Block(0, 5.94f, 0, 10.96f, 2.1f, 10.96f, Buff, 0, Finish.Brick);
        Block(0, 7.24f, 0, 13.16f, .19f, 13.16f, Sal, 0);
        Block(0, 8.57f, 0, 8.35f, 2.62f, 8.35f, Dark, 0);
        Block(0, 10.92f, 0, 4.5f, 2.34f, 4.5f, Dark, 0);

        Roof(11.13f, 5.45f, 4.14f, 1.91f, new("c18557"));
        Roof(7.14f, 2.15f, 9.32f, 1.56f, Clay);
        Roof(3.71f, .08f, 11.84f, 1.29f, Clay);
        mesh.Drum(At(0, 13.21f, 0), .54f, .19f, Dark, 0);
        mesh.Ball(At(0, 13.49f, 0), new(.39f, .53f, .39f), Dark, 0);
        mesh.Drum(At(0, 13.69f, 0), .33f, .073f, Edge, 1);
        mesh.Ball(At(0, 13.82f, 0), new(.19f, .28f, .19f), Brass, 0);
    }

    private void Colonnade()
    {
        // Public approach ends at the timber fence. Keep its silhouette porous.
        mesh.Wall(At(0, .72f, 9.59f), new(19.3f, 1.44f, .16f), yaw);
        for (int j = -4; j < 4; j++)
        {
            Block(2.4f * j, .8f, 9.59f, .108f, 1.31f, .108f, Rail, 0);
            Block(2.4f * j, 1.43f, 9.59f, .135f, .07f, .135f, Buff, 1);
        }
        for (int i = 0; i < 104; i++)
            Block((i + .5f) * 19.2f / 104 - 9.6f, .81f, 9.59f, .058f, 1.14f, .063f, Rail, 1);
        Block(0, 1.27f, 9.53f, 19.1f, .079f, .071f, Rail, 0);
        Block(0, .28f, 9.53f, 19.1f, .095f, .071f, Rail, 0);
        for (int i = 0; i < 3; i++)
        {
            float depth = .79f - i * .244f;
            Block(0, .287f + i * .14f, 8.7f + depth / 2, 2.84f, .14f, depth, Stone, 0, Finish.Stone);
            Block(0, .348f + i * .14f, 8.7f + depth, 2.9f, .034f, .063f, Slate, 1);
        }

        // Two spandrels leave a broad opening onto the stair and the interior posts.
        foreach (int side in Both)
        {
            float x = side * 6.02f;
            Block(x, 2.06f, 8.19f, 4.44f, .16f, .58f, Sal, 0);
            Block(x, 2.19f, 8.25f, 4.45f, .085f, .51f, Edge);
            Block(x, 2.8f, 8.35f, 4.57f, .095f, .31f, Edge, 0);
            for (int i = -14; i <= 14; i++)
            {
                float dx = i * .148f;
                Block(x + dx, 2.51f, 8.29f, i % 7 == 0 ? .15f : .045f, .59f, .094f, Dark, 1);
                if (i % 7 == 0) Block(x + dx, 2.51f, 8.35f, .11f, .41f, .055f, Edge, 2);
            }
            Block(side * 2.67f, 4.42f, 4.18f, .34f, .45f, 8.36f, Dark, 0);
        }
        Block(0, 4.29f, 8.36f, 16.94f, .29f, .33f, Dark, 0);
        Block(0, 4.13f, 8.36f, 16.87f, .064f, .36f, Edge, 1);
        // Share the last pillar with the next face. Keep its smaller brackets
        // inside the slope so their heads meet the purlin below the tile lip.
        for (int i = -5; i < 5; i++)
        {
            if (i == 0) continue; // no post in the middle of the steps
            float x = i * 1.672f;
            Block(x, 2.45f, 8.36f, .215f, 3.4f, .215f, Sal, 0);
            Block(x, .92f, 8.36f, .31f, .29f, .31f, Stone, 1, Finish.Stone);
            Block(x, 3.93f, 8.36f, .31f, .32f, .31f, Dark);
            Block(x, 4.075f, 8.36f, .89f, .095f, .36f, Sal);
            if (i > -5) Strut(x, 3.36f, 8.36f, .76f, 2.16f, .145f);
        }
        Block(0, 4.075f, 10.52f, 21.1f, .17f, .17f, Sal, 0);
        for (int i = -16; i <= 16; i++)
            mesh.Beam(At(i * .61f, 4.25f, 10.17f), At(i * .61f, 3.934f, 11.06f), .091f, Dark, 1);

        // Clerestory windows below a continuous projecting gallery.
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 2.33f;
            Block(x, 6.44f, 5.5f, 1.06f, .63f, .18f, Dark, 0);
            Block(x, 6.44f, 5.59f, .84f, .48f, .052f, Shadow);
            Block(x, 6.77f, 5.53f, 1.29f, .089f, .22f, Sal);
            for (int j = -1; j <= 1; j++) Block(x + .24f * j, 6.44f, 5.64f, .067f, .52f, .075f, Edge);
        }
        Block(0, 7.1f, 6.48f, 13.08f, .17f, .16f, Dark, 0);
        for (int i = -10; i <= 10; i++) Block(i * .59f, 7.02f, 5.85f, .14f, .25f, 1.37f, Sal);
        for (int i = -4; i < 4; i++)
        {
            float x = i * 1.615f;
            Block(x, 8.35f, 6.46f, .152f, 2.1f, .152f, Dark, 0);
            Block(x, 9.24f, 6.46f, .23f, .25f, .23f, Edge);
        }
        Block(0, 9.32f, 6.46f, 13, .15f, .21f, Sal, 0);
        foreach (int side in Both)
            Block(side * 4.89f, 8.3f, 5.38f, 1.37f, 2.03f, 1.63f, Brick, 0, Finish.Brick);
        for (int i = -13; i <= 13; i++)
            mesh.Beam(At(i * .49f, 9.41f, 6.24f), At(i * .49f, 9.12f, 7.07f), .091f, Dark, 1);
        Block(0, 7.93f, 6.5f, 13.11f, .104f, .17f, Edge, 0);
        for (int i = -40; i < 40; i++)
            Block((i + .5f) * .162f, 7.61f, 6.47f, .054f, .59f, .076f, Sal);
        for (int i = -3; i <= 3; i++)
            mesh.Beam(At(i * .71f, 10.77f, 2.19f), At(i * 1.14f, 11.78f, 3.34f), .15f, Sal, 0);
        // Recessed grille in the flare below the top roof.
        for (int i = -17; i <= 17; i++)
            mesh.Beam(At(i * .121f, 10.79f, 2.24f), At(i * .186f, 11.72f, 3.28f), .037f, Edge, 1);
        for (int i = 1; i < 9; i++)
        {
            float t = i / 9f;
            Block(0, 10.79f + t * .93f, 2.23f + t * 1.04f, 4.3f + t * 2.31f, .041f, .044f, Edge);
        }
        Block(0, 11.73f, 3.34f, 6.82f, .15f, .2f, Edge, 0);
    }
}

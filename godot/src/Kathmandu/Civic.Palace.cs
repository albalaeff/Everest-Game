using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

internal sealed partial class Civic
{
    // A reduced west range and its forecourt, in the intact period. The small
    // triangular heads belong over the windows and the *gate* carries the arch.
    private void Palace()
    {
        float cut = SetGrade(27, -10, 42);
        Block(0, (.78f - cut) / 2, 0, 49.8f, .78f + cut, 15.8f, Dressed, 0, Finish.Stone, true);
        Block(0, 7.16f, 0, 49.2f, 12.76f, 15.2f, Lime, 0, solid: true);
        Block(0, .8f, 0, 49.66f, .21f, 15.66f, Ash);
        Block(0, 10.11f, 0, 49.65f, .22f, 15.65f, Ash);
        Block(0, 10.29f, 0, 49.93f, .16f, 15.93f, Chalk, 0);
        Block(0, 13.47f, 0, 50.07f, .35f, 16.07f, Ash, 0);
        Block(0, 13.75f, 0, 50.52f, .26f, 16.52f, Chalk, 0);
        Block(0, 14.19f, 0, 48.8f, .64f, 14.7f, Lime);
        Block(0, 14.64f, 0, 49.08f, .26f, 14.98f, Chalk);
        Block(0, 15.18f, 0, 13.91f, 1.26f, 9.5f, Lime, 0);
        Block(0, 15.9f, 0, 14.32f, .19f, 9.91f, Chalk, 0);

        // Dark, patterned tall doors, shorter mezzanine lights, and paired
        // pilasters set the scale of the building well before the small mouldings.
        for (int i = -8; i <= 8; i++)
        {
            float x = i * 2.88f;
            for (int level = 0; level < 4; level++)
            {
                float y = level switch { 0 => 2.74f, 1 => 5.57f, 2 => 8.19f, _ => 11.84f };
                float h = level == 1 ? 1.63f : 2.23f;
                if (level == 0 && i is >= -1 and <= 1)
                {
                    Block(x, 2.49f, 7.67f, 2.18f, 3.34f, .24f, Bottle);
                    Block(x, 2.49f, 7.82f, .05f, 3.34f, .08f, Ash);
                }
                else Window(x, y, 7.6f, 1.43f, h, level == 1);
                // The rear and short returns can be seen over the perimeter.
                Block(x, y, -7.64f, 1.43f, h, .13f, Bottle, 1, Finish.Glass);
                Block(x, y - h / 2, -7.7f, 1.8f, .12f, .22f, Chalk, 2);
                if (i is < -2 or > 2) continue;
                foreach (var side in new[] { -1, 1 })
                {
                    Block(side * 24.65f, y, x, .13f, h, 1.43f, Bottle, 1, Finish.Glass);
                    Block(side * 24.7f, y - h / 2, x, .22f, .12f, 1.8f, Chalk, 2);
                }
            }

            // Baluster panels along the attic.
            Block(x, 14.22f, 7.37f, 2.08f, .44f, .13f, Ash, 1);
            for (int k = -3; k <= 3; k++)
                Block(x + k * .286f, 14.22f, 7.46f, .11f, .47f, .11f, Chalk, 2);
        }
        foreach (var side in new[] { -1, 1 })
            for (int i = 3; i <= 8; i++)
            {
                float x = side * (i - .5f) * 2.88f;
                Block(x, 8.98f, 7.65f, .47f, 8.67f, .19f, Ash);
                foreach (var s in new[] { -1, 1 })
                    Block(x + s * .148f, 8.98f, 7.76f, .176f, 8.67f, .19f, Chalk);
                foreach (float y in new[] { 4.68f, 9.75f, 13.22f })
                    Block(x, y, 7.76f, .82f, .22f, .34f, Lime);
            }

        // Portico, two orders of paired columns, and shadowed dentils.
        Block(0, (.76f - cut) / 2, 9.42f, 16.66f, .76f + cut, 4.32f, Dressed, 1, Finish.Stone, true);
        for (int i = 0; i < 5; i++)
        {
            float top = .15f * (i + 1);
            Block(0, (top - cut) / 2, 12.97f - .31f * i, 11 - i * .12f, top + cut, .33f, Ash);
        }
        foreach (float x in new[] { -7.2f, -4.32f, -1.44f, 1.44f, 4.32f, 7.2f })
        {
            Column(x, .76f, 10.83f, 3.49f, .59f);
            Column(x, 4.7f, 10.83f, 5.25f, .63f);
        }
        foreach (float y in new[] { 4.42f, 10.12f })
        {
            Block(0, y, 9.58f, 16.7f, .36f, 4.48f, Ash, 0);
            Block(0, y + .24f, 9.58f, 16.94f, .13f, 4.72f, Chalk, 0);
            for (int i = -22; i <= 22; i++)
                Block(i * .35f, y - .17f, 11.79f, .17f, .19f, .22f, Chalk, 2);
        }
        for (int i = -18; i <= 18; i++)
            Block(i * .42f, 5.09f, 11.58f, .145f, .88f, .14f, Chalk, 2);
        Block(0, 5.59f, 11.58f, 15.6f, .13f, .24f, Lime);

        // Axis from the centre of the paired gate houses to the three doors.
        Enclosure(cut, 26, -9, 40, 8, Lime);
        WestGate(cut);
        foreach (int side in new[] { -1, 1 })
        {
            for (int i = 0; i < 10; i++)
            {
                float z = 14.5f + i * 2.35f;
                Shrub(side * 5.2f, z, .84f, i);
                Shrub(side * 21, z, 1.33f, i + 1);
            }
            foreach (float z in new[] { 16f, 24f, 32f })
                Topiary(side * 13.1f, z, 3.5f);
        }
    }

    private void Window(float x, float y, float z, float w, float h, bool pediment)
    {
        Block(x, y, z + .026f, w + .29f, h + .23f, .117f, Ash, 1);
        Block(x, y, z + .085f, w, h, .077f, Bottle, 1, Finish.Window);
        Block(x, y, z + .14f, .075f, h, .045f, Iron, 2);
        for (int i = -1; i <= 1; i++)
            Block(x, y + i * h / 4, z + .14f, w, .055f, .045f, Iron, 2);
        Block(x, y - h / 2 - .09f, z + .146f, w + .43f, .13f, .28f, Chalk);
        Block(x, y + h / 2 + .16f, z + .116f, w + .47f, .15f, .22f, Chalk);
        if (!pediment) return;
        foreach (int side in new[] { -1, 1 })
            _m.Beam(At(x + side * (w * .5f + .21f), y + h / 2 + .23f, z + .14f),
                At(x, y + h / 2 + .63f, z + .14f), .18f, Chalk, 1, .14f);
    }

    private void WestGate(float cut)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float x = 5.64f * side;
            Block(x, (8 - cut) / 2, 39.57f, 4.76f, 8 + cut, 4.44f, Lime, 0, solid: true);
            foreach (float y in new[] { .54f, 4.33f, 7.84f })
                Block(x, y, 39.57f, 5.05f, .27f, 4.7f, Ash, 1);
            _m.Ball(At(x, 8.05f, 39.57f), new(4.44f, 2.51f, 4.17f), new("884134"), 0, Finish.Tile);
            _m.Drum(At(x, 9.46f, 39.57f), .14f, .56f, Gold);
            _m.Ball(At(x, 9.79f, 39.57f), new(.21f, .29f, .21f), Gold);
            Block(x, (3 - cut) / 2, 41.81f, 2.08f, 3 + cut, .16f, Bottle);
            Disc(At(x, 3, 41.81f), _site.Yaw, 1.04f, .12f, Bottle);
            Arc(At(x, 3, 41.87f), _site.Along, 1.04f, .18f, .18f, Chalk, 1);
            foreach (int s in new[] { -1, 1 })
                Column(x + s * 1.67f, .61f, 41.76f, 3.58f, .37f);
            for (int i = -1; i <= 1; i++)
            {
                float centre = x + 1.31f * i, radius = i == 0 ? .7f : .37f;
                Disc(At(centre, 6.43f, 41.81f), _site.Yaw, radius, .12f, Bottle);
                Block(centre, 5.85f, 41.82f, radius * 2, 1.2f, .15f, Bottle);
            }
        }
        // Open sight line through ironwork. The closed grille has a thin wall
        // exactly in its plane. Nothing occupies the public footpath.
        Arc(At(0, 4.23f, 40), _site.Along, 3.29f, .65f, 1.98f, Lime, 0);
        Arc(At(0, 4.23f, 41), _site.Along, 3.58f, .14f, .13f, Ash, 1);
        foreach (int side in new[] { -1, 1 })
        {
            Column(3.27f * side, 0, 40, 4.31f, .6f);
            _m.Beam(At(3.47f * side, 7.11f, 40), At(0, 8.43f, 40), 2.17f, Chalk, 0, .27f);
        }
        Grille(40, 6.52f, cut, 3.73f, new("977036"));
    }
}

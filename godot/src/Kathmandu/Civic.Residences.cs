using Godot;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

internal sealed partial class Civic
{
    // A Lazimpat garden mansion after the balcony and fenestration of Agni Bhawan.
    // Much smaller than the hotel, with two raised end pavilions.
    private void GardenHouse()
    {
        float cut = SetGrade(14, -12, 12);
        Block(0, (.5f - cut) / 2, -4, 22.68f, .5f + cut, 11.6f, Dressed, 1, Finish.Stone, true);
        Block(0, 4.35f, -4, 22.28f, 7.7f, 11.14f, Lime, 0, solid: true);
        Block(0, 4.23f, -4, 22.6f, .27f, 11.52f, Ash);
        Block(0, 8.19f, -4, 22.96f, .29f, 11.75f, Chalk, 0);
        Block(0, 8.77f, -4, 22.13f, .94f, 10.96f, Lime, 0);
        Block(0, 9.28f, -4, 22.49f, .14f, 11.38f, Chalk, 0);
        for (int i = -4; i <= 4; i++)
        {
            float x = i * 2.4f;
            Window(x, 2.35f, 1.57f, 1.43f, 2.34f, false);
            Block(x, 5.57f, 1.63f, 1.49f, 2.19f, .18f, Bottle, 1, Finish.Window);
            Disc(At(x, 6.66f, 1.63f), _site.Yaw, .745f, .14f, Bottle);
            Arc(At(x, 6.66f, 1.73f), _site.Along, .825f, .17f, .19f, Chalk, 1);
            Block(x, 5.62f, 1.74f, .06f, 2.17f, .055f, Ash);
            Block(x, 6.65f, 1.74f, 1.51f, .09f, .055f, Ash);
            Block(x, 8.77f, 1.48f, 1.93f, .56f, .055f, Ash);
            for (int j = -3; j <= 3; j++)
                Block(x + j * .26f, 8.77f, 1.58f, .1f, .61f, .12f, Lime, 2);
            foreach (float y in new[] { 2.35f, 5.91f })
                Block(x, y, -9.61f, 1.54f, 2.32f, .13f, Bottle, 1, Finish.Glass);
        }
        foreach (var side in new[] { -1, 1 })
        {
            float edge = side * 8.46f;
            Block(edge, 9.9f, -2.6f, 5.26f, 1.21f, 8.42f, Lime, 0);
            Block(edge, 10.5f, -2.6f, 5.7f, .22f, 8.84f, Chalk, 0);
            Block(edge, 9.82f, 1.64f, 3.78f, .88f, .09f, Iron);
            foreach (int dir in new[] { -1, 1 })
            {
                _m.Beam(At(edge + dir * 2.78f, 10.62f, 1.71f), At(edge, 11.35f, 1.71f), .43f, Chalk, 0, .22f);
                Block(edge + dir * .93f, 9.84f, 1.72f, .14f, .91f, .11f, Chalk);
                Column(edge + dir * 2.38f, 4.33f, 1.92f, 3.73f, .46f);
            }
            for (int j = -1; j <= 1; j++)
                foreach (float y in new[] { 2.35f, 5.91f })
                    Block(side * 11.19f, y, -4 + j * 2.98f, .13f, 2.16f, 1.73f, Bottle, 1, Finish.Glass);
            foreach (float z in new[] { 4.3f, 8.6f }) Topiary(9 * side, z, 3.96f);
            for (int j = 0; j < 5; j++) Shrub(side * 4.76f, 4.68f + j * 1.22f, .71f, j);
        }
        Block(0, 4.12f, 3.11f, 9.46f, .46f, 3.44f, Chalk, 0);
        Block(0, 4.56f, 4.69f, 9.12f, .59f, .22f, Lime);
        foreach (int x in new[] { -4, -2, 2, 4 })
        {
            Column(x, -cut, 4.38f, 3.94f + cut, .46f);
            _m.Ball(At(x, 4.96f, 4.69f), new(.32f, .4f, .32f), Amber, 1, Finish.Lamp);
        }
        Enclosure(cut, 13, -11, 11, 3, Lime);
        Grille(11, 6, cut, 1.77f, Iron);
    }

    private void Duplex()
    {
        float cut = SetGrade(10, -12, 12);
        Color blue = new("6289ae"), pale = new("d8dfe2");
        Block(0, (.46f - cut) / 2, -4.13f, 12.62f, .46f + cut, 11.78f, Dressed, 1, Finish.Stone, true);
        Block(0, 4.89f, -4.13f, 12.17f, 8.86f, 11.43f, pale, 0, Finish.Stucco, true);
        Block(-3.48f, 5.04f, 1.68f, 4.86f, 9.21f, 1.76f, Lime, 0);
        Block(-3.39f, 10.47f, -5.21f, 5.19f, 2.55f, 5.46f, pale, 0);
        Block(-3.39f, 11.8f, -5.21f, 5.56f, .26f, 5.84f, blue, 0);
        Block(0, 9.4f, -4.13f, 12.52f, .23f, 11.82f, blue, 0);
        Block(0, 9.89f, 1.61f, 12.16f, .78f, .28f, pale);
        Block(0, 10.32f, 1.61f, 12.43f, .11f, .43f, blue);
        for (int j = 0; j < 3; j++)
        {
            float y = 2.12f + j * 2.95f;
            Window(-3.49f, y, 2.56f, 2.67f, 1.69f, false);
            Block(-3.49f, y + 1.04f, 2.73f, 3.3f, .14f, .55f, blue);
            Block(2.82f, y - .12f, 1.62f, 3.82f, 2.25f, .14f, Iron, 1, Finish.Window);
            for (int i = -1; i <= 1; i++)
                Block(2.82f + i * .92f, y - .12f, 1.71f, .08f, 2.25f, .06f, Chalk);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (float z in new[] { -6.68f, -1.32f })
                {
                    Block(side * 6.1f, y, z, .13f, 1.79f, 2.19f, Iron, 1, Finish.Glass);
                    Block(side * 6.22f, y + .98f, z, .53f, .15f, 2.78f, blue);
                }
                Block(side * 3.07f, y, -9.91f, 2.76f, 1.63f, .16f, Iron, 1, Finish.Glass);
                Block(side * 6.12f, y - 1.47f, -4.13f, .13f, .15f, 11.57f, blue);
            }
            if (j == 0) continue;
            float sill = y - 1.43f;
            Block(2.84f, sill, 2.41f, 5.17f, .21f, 2.01f, blue, 0);
            Block(2.84f, sill + .36f, 3.29f, 5.13f, .58f, .2f, pale);
            for (int i = 0; i <= 6; i++)
                Block(.32f + i * .84f, sill + .86f, 3.29f, .05f, .48f, .05f, Iron);
            foreach (var rise in new[] { .73f, 1.08f })
                Block(2.84f, sill + rise, 3.29f, 5.14f, .06f, .06f, Iron);
            foreach (int side in new[] { -1, 1 })
                Block(2.84f + side * 2.47f, sill + .58f, 2.46f, .14f, 1, 1.76f, pale);
        }
        foreach (var side in new[] { -1, 1 })
            Block(side * 5.94f, 9.89f, -4.26f, .27f, .78f, 11.52f, pale);
        _m.Drum(At(-3.42f, 12.73f, -5.5f), 1.46f, 1.61f, Iron);
        for (int i = 0; i < 4; i++)
        {
            var p = At(1 + i * 1.31f, 9.8f, .58f);
            _m.Drum(p, .68f, .57f, Red);
            _m.Ball(p + Vector3.Up * .64f, new(.87f, .81f + .18f * (i % 3), .76f), new("586e3e"), 1, Finish.Leaves);
        }
        Enclosure(cut, 9, -11, 11, 2.4f, pale);
        Grille(11, 4.8f, cut, 1.88f, blue);
        Topiary(-5.3f, 6.54f, 3.18f);
        Topiary(6.7f, 8.12f, 2.93f);
    }

    private void Enclosure(float cut, float side, float rear, float front, float opening, Color paint)
    {
        const float h = 1.47f;
        float halfHeight = (h - cut) / 2;
        Block(0, halfHeight, rear, 2 * side, h + cut, .34f, paint, 1, solid: true);
        foreach (int sign in new[] { -1, 1 })
        {
            float mid = (side + opening) * .5f * sign;
            Block(side * sign, halfHeight, (rear + front) * .5f, .36f, h + cut,
                front - rear, paint, 1, solid: true);
            Block(mid, halfHeight, front, side - opening, h + cut, .36f, paint, 1, solid: true);
            Block(mid, h + .07f, front, side - opening, .14f, .43f, Ash);
            Block(side * sign, h + .07f, (rear + front) * .5f, .43f, .14f, front - rear, Ash);
            int bays = Mathf.CeilToInt((side - opening) / 4.55f);
            for (int i = 0; i <= bays; i++)
            {
                float x = sign * float.Lerp(opening + .28f, side, i / (float)bays);
                Block(x, (2.1f - cut) / 2, front, .56f, 2.1f + cut, .56f, paint, 1, solid: true);
                Block(x, 2.13f, front, .67f, .12f, .67f, Ash);
                Block(x, 2.33f, front, .29f, .28f, .29f, Amber, 1, Finish.Lamp);
                Block(x, 2.49f, front, .42f, .054f, .42f, Iron);
            }
        }
    }

    private void Grille(float z, float w, float cut, float h, Color paint)
    {
        _m.Wall(At(0, (h - cut) / 2, z), new(w, h + cut, .15f), _site.Yaw);
        Block(0, (.43f - cut) / 2, z, w, .43f + cut, .14f, paint);
        int bars = Mathf.CeilToInt(w / .21f);
        for (int i = 0; i <= bars; i++)
        {
            float x = w * ((float)i / bars - .5f);
            Block(x, (h + .43f) / 2, z, .048f, h - .43f, .068f, paint);
            _m.Ball(At(x, h + .025f, z), new(.091f, .181f, .091f), Gold, 2);
        }
        foreach (float height in new[] { .61f, h - .27f, h - .09f })
            Block(0, height, z, w, .055f, .103f, paint);
    }

    private void Shrub(float x, float z, float radius, int index)
    {
        var p = At(x, 0, z);
        p.Y = _grade.Height(p) - _m.Offset + radius * .41f;
        _m.Ball(p, new(radius * 1.66f, radius, radius * 2), index % 2 == 0 ?
            new("435a31") : new("53663d"), 1, Finish.Leaves);
    }

    private void Topiary(float x, float z, float h)
    {
        var p = At(x, 0, z);
        p.Y = _grade.Height(p) - _m.Offset;
        _m.Drum(p + Vector3.Up * (.31f * h), .25f, h * .68f, Wood);
        for (int i = 0; i < 5; i++)
        {
            var offset = Vector3.Right.Rotated(Vector3.Up, i * 2.4f) * .43f;
            var centre = p + offset + Vector3.Up * h * (.68f + .048f * i);
            _m.Ball(centre, new(1.81f, 1.47f, 1.79f), i % 2 == 0 ?
                new("52673f") : new("405533"), 1, Finish.Leaves);
        }
    }
}

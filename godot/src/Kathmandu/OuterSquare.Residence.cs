using Godot;

namespace Everest.Kathmandu;

internal sealed partial class OuterSquare
{
    private static readonly Color Ebony = new("362320"), Cut = new("774734"), Vermilion = new("843529");

    private void KumariGhar()
    {
        // Four deep wings around a 10.4 m court. Keep the through passage level
        // with the walking surface. Private doors have no collision gaps.
        Block(0, -.017f, 0, 10.4f, .05f, 10.4f, Stone, 1, Finish.Stone);
        Block(0, -.011f, -7.3f, 2.43f, .043f, 4.2f, Slate, 1, Finish.Stone);
        Block(0, -.007f, -9.83f, 2.37f, .039f, .93f, Stone, 1, Finish.Stone);
        Block(0, 4.05f, 7.3f, 18.24f, 8.1f, 3.64f, Shadow, 0);
        mesh.Wall(At(0, 4, 7.3f), new(18.8f, 8, 4.2f));
        foreach (int side in Both)
        {
            Block(7.3f * side, 4.05f, 0, 3.64f, 8.1f, 10.96f, Shadow, 0);
            mesh.Wall(At(side * 7.3f, 4, 0), new(4.2f, 8, 10.4f));
            Block(side * 5.18f, 4.05f, -7.3f, 7.88f, 8.1f, 3.64f, Shadow, 0);
            mesh.Wall(At(side * 5.24f, 4, -7.3f), new(8.32f, 8, 4.2f));
            Block(side * 1.21f, 1.15f, -7.3f, .11f, 2.3f, 4.2f, Sal);
            for (int j = 0; j < 6; j++)
                Block(side * 1.14f, 1.14f, -9.23f + j * .78f, .096f, 2.28f, .14f, Ebony);
            Block(side * 5.47f, .21f, -9.83f, 7.82f, .42f, .91f, Brick, 0, Finish.Brick, true);
            Block(side * 5.47f, .455f, -9.86f, 7.86f, .086f, .97f, Stone, 1, Finish.Stone);
            Guardian(side * 1.77f);
        }
        Block(0, 5.2f, -7.3f, 2.48f, 5.8f, 3.64f, Dark, 0);
        mesh.Wall(At(0, 5.2f, -7.3f), new(2.16f, 5.8f, 4.2f));
        for (int i = 0; i < 6; i++) Block(0, 2.27f, -9.23f + i * .78f, 2.4f, .11f, .17f, Sal);

        // Dark, shallow outer pitch and an inward pitch to a continuous hip.
        var fired = new Color("806254");
        Roof(10.98f, 7.3f, 7.82f, 1.39f, fired);
        Roof(4.28f, 7.3f, 7.82f, 1.39f, fired);
        for (int i = -2; i <= 2; i++)
        {
            float x = i * .37f;
            mesh.Drum(At(x, 9.34f, -7.3f), .29f, .25f, Brass, 0);
            mesh.Ball(At(x, 9.58f, -7.3f), new(.21f, .38f, .21f), Brass, 1);
            mesh.Drum(At(x, 9.81f, -7.3f), .054f, .28f, Brass);
        }
        mesh.Beam(At(0, 9.34f, -7.3f), At(0, 7.93f, -11), .19f, Brass, 0, .034f);
        mesh.Beam(At(0, 7.93f, -11), At(0, 7.08f, -10.15f), .19f, Brass, 1, .034f);
        CourtPlant();
    }

    private void CourtPlant()
    {
        Block(0, .18f, 0, 1.48f, .36f, 1.48f, Slate, 1, Finish.Stone, true);
        Block(0, .38f, 0, 1.59f, .093f, 1.59f, Stone, 1, Finish.Stone);
        Block(0, .43f, 0, 1.28f, .04f, 1.28f, Dark, 1, Finish.Soil);
        mesh.Drum(At(0, .87f, 0), .096f, .95f, Sal);
        for (int i = 0; i < 9; i++)
        {
            float angle = 2.4f * i;
            var p = At(Mathf.Cos(angle) * .49f, 1.16f + .096f * i, Mathf.Sin(angle) * .49f);
            mesh.Beam(At(0, .73f + .068f * i, 0), p, .036f, Sal, 1);
            mesh.Ball(p, new(.64f, .44f, .61f), i % 2 == 0 ? new("72803e") : new("536432"), 1, Finish.Leaves);
        }
    }

    // Restrained shapes and painted collar of the light-coloured entrance pair.
    private void Guardian(float x)
    {
        var white = new Color("e9dfcf");
        Block(x, .27f, -9.95f, .96f, .54f, 1.14f, Slate, 0, Finish.Stone);
        Block(x, .56f, -9.95f, 1, .1f, 1.17f, Stone, 1, Finish.Stone);
        mesh.Wall(At(x, 1.04f, -9.95f), new(1, 2.08f, 1.16f));
        void Form(float dx, float y, float z, float w, float h, float d, Color paint) =>
            mesh.Ball(At(x + dx, y, -9.95f - z), new(w, h, d), paint);
        Form(0, 1.1f, -.11f, .69f, .95f, .87f, white);
        Form(0, 1.38f, .15f, .73f, .71f, .56f, white);
        Form(0, 1.64f, .14f, .66f, .24f, .61f, Red);
        Form(0, 1.67f, .15f, .68f, .078f, .64f, Brass);
        Form(0, 1.91f, .13f, .81f, .69f, .68f, white);
        Form(0, 1.86f, .45f, .48f, .21f, .22f, Vermilion);
        Form(0, 1.94f, .46f, .44f, .14f, .24f, white);
        Form(0, 1.99f, .53f, .14f, .095f, .075f, Dark);
        foreach (int s in Both)
        {
            Form(s * .32f, 2.12f, .084f, .16f, .27f, .18f, white);
            Form(s * .162f, 2.063f, .41f, .084f, .081f, .062f, Ebony);
            Form(s * .246f, 1.02f, .25f, .215f, .8f, .22f, white);
            Form(s * .246f, .69f, .32f, .255f, .18f, .36f, white);
        }
    }

    private readonly record struct Opening(float Centre, float Width, int Lights = 1);

    private void StreetFace(bool entrance)
    {
        Opening centreDoor = entrance ? new(0, 2.48f, 0) : new(0, 1.71f);
        Course(9.4f, 9.4f, 0, 2.75f, .51f, 2.26f,
            [new(-7, 1.42f), new(-4.06f, 1.48f), centreDoor, new(4.06f, 1.48f), new(7, 1.42f)]);
        Course(9.4f, 9.4f, 2.75f, 5.15f, 3.04f, 4.38f,
            [new(-7, 1.63f), new(-4.09f, 1.44f), new(-2.01f, .89f), new(0, 1.67f),
             new(2.01f, .89f), new(4.09f, 1.44f), new(7, 1.63f)]);
        Course(9.4f, 9.4f, 5.15f, 8.06f, 5.56f, 7.15f,
            [new(-6.54f, 3.14f, 3), new(-3.52f, 1.32f), new(0, 4.09f, 3),
             new(3.52f, 1.32f), new(6.54f, 3.14f, 3)], entrance);
        for (int i = -6; i <= 6; i++)
        {
            if (i is -4 or -1 or 0 or 1 or 4) continue;
            Strut(i * 1.465f, 6.43f, 9.4f, 1.31f, 1.22f, .145f);
        }
        Block(0, 7.71f, 10.62f, 21.3f, .15f, .19f, Sal, 0);
        Block(0, 8.14f, 9.28f, 18.57f, .29f, .29f, Dark, 0);
        for (int i = -20; i <= 20; i++)
            mesh.Beam(At(i * .49f, 8.04f, 9.69f), At(i * .49f, 7.58f, 10.9f), .082f, Dark, 1);
    }

    // Here +Z looks inwards at the opposite wing, so the passage faces south.
    private void CourtFace(bool passage)
    {
        const float face = -5.2f;
        Course(face, 5.2f, 0, 2.75f, .11f, 2.26f,
            [new(-3.71f, 1.25f), new(0, 2.48f, passage ? 0 : 2), new(3.71f, 1.25f)]);
        Course(face, 5.2f, 2.75f, 5.15f, 3.1f, 4.53f,
            [new(-3.76f, 1.09f), new(0, 4.03f, 3), new(3.76f, 1.09f)]);
        Course(face, 5.2f, 5.15f, 8.06f, 5.47f, 7.05f, [new(0, 4.29f, 3)]);
        foreach (int side in Both)
        {
            float x = side * 2.03f;
            Block(x, 1.32f, -4.96f, .22f, 2.64f, .22f, Dark, 0, solid: true);
            Block(x, .23f, -4.96f, .32f, .46f, .32f, Slate, 1, Finish.Stone);
            Block(x, 2.41f, -4.96f, .42f, .21f, .32f, Cut);
            Block(x, 2.56f, -4.96f, .91f, .15f, .34f, Dark);
            Strut(side * 2.46f, 6.95f, face, .81f, .73f, .13f);
            Strut(side * 3.83f, 6.95f, face, .81f, .73f, .13f);
        }
        Block(0, 7.75f, -4.46f, 8.94f, .123f, .16f, Dark, 0);
    }
}

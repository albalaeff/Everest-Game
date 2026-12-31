using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

/// <summary>The street opening and, beyond the lower garden, the tunnel through
/// the residential building. Both sets of iron leaves stand open for the visit.</summary>
internal sealed partial class Gate : ExteriorCraft
{
    private static readonly Color Metal = new("5d3830");

    internal Gate(Node3D root, Texture2D grain, Texture2D repousse, bool inner = false) : base(root, grain, repousse)
    {
        if (inner) Passage();
        else Street();
        foreach (int side in new[] { -1, 1 }) Leaf(side, inner ? 3.5f : 0);
        Finish();
    }

    private void Street()
    {
        foreach (int side in new[] { -1, 1 })
        {
            var p = new Vector3(side * 2.16f, 1.8f, 0);
            Box(p, new(.68f, 3.6f, .96f), Cream, Skin.Lime);
            Solid(p, new(.68f, 3.6f, .96f));
            Box(new(p.X, .31f, 0), new(.69f, .62f, 1), Ox);
            Box(new(p.X, 3.45f, 0), new(.83f, .24f, 1.14f), Beam);
        }
        Box(new(0, 3.762f, 0), new(5.04f, .324f, 1.87f), Ox);
        Solid(new(0, 3.762f, 0), new(5.04f, .324f, 1.87f));
        Box(new(0, 3.977f, 0), new(5.03f, .108f, 2.84f), Beam);
        for (int i = -9; i <= 9; i++)
            Box(new(i * .259f, 3.818f, 0), new(.12f, .148f, 2.76f), Metal);
        foreach (int side in new[] { -1, 1 })
            Box(new(0, 3.991f, 1.38f * side), new(5.04f, .117f, .079f), Rust, Skin.Iron);
    }

    private void Passage()
    {
        Box(new(0, 4.1f, 0), new(5, .2f, 7), Cream, Skin.Lime);
        // The eye can swing above head height when looking down the stair.
        // Carry the camera collision down to the exposed crossbeams and lip.
        Solid(new(0, 4.015f, -.115f), new(5.19f, .37f, 7.23f));
        Solid(new(0, 4.125f, -3.791f), new(5.55f, .25f, .286f));
        for (int i = -1; i <= 1; i++)
            Box(new(0, 3.94f, i * 3.28f), new(3.64f, .12f, .39f), Cream, Skin.Lime);
        foreach (int s in new[] { -1, 1 })
        {
            Box(new(2.16f * s, 2, 0), new(.68f, 4, 7), Cream, Skin.Lime);
            Solid(new(2.16f * s, 2, 0), new(.68f, 4, 7));
            Box(new(1.814f * s, .167f, 0), new(.036f, .334f, 7), Beam);
            Column(2.1f * s, 4.58f, 4.32f, true);
            Column(5.35f * s, 4.58f, 4.32f, true);
            Kings(s);
        }
        Box(new(0, 4.348f, 4.23f), new(11.58f, .2f, 1.52f), Cream, Skin.Lime);
        Solid(new(0, 4.348f, 4.23f), new(11.58f, .2f, 1.52f));
        Box(new(0, 4.326f, 5.038f), new(11.5f, .263f, .182f), Pine);
        for (int i = 0; i < 3; i++)
            Cornice(0, 4.627f + i * .289f, 4.931f + .116f * i, 11.63f + i * .18f, 57 + i * 2);
        Box(new(0, 5.186f, 4.41f), new(11.95f, .137f, 1.8f), Ox);
        // Frame the other side of the cut through the residence as well.
        // A thin return hides the joint between the two plaster colours.
        foreach (int s in new[] {-1,1})
        {
            float x = s*2.16f;
            Solid(new(x,2.025f,-3.61f),new(.775f,4.05f,.225f));
            Box(new(x,2.025f,-3.545f),new(.775f,4.05f,.135f),Ox);
            Box(new(x,.345f,-3.618f),new(.736f,.69f,.092f),Beam);
            Box(new(x,2.187f,-3.627f),new(.591f,2.88f,.101f),Red);
            foreach (float y in new[] {.69f,.758f,3.568f,3.632f})
                Box(new(x,y,-3.689f),new(.681f,.047f,.046f),y<.72f||y>3.6f?Sun:Jade);
            for (int j=0;j<3;j++)
            {
                float z = -3.36f+j*3.36f;
                Solid(new(1.791f*s,2,z),new(.075f,3.96f,.208f));
                Solid(new(1.693f*s,3.69f,z),new(.23f,.46f,.293f));
                Solid(new(1.601f*s,3.82f,z),new(.363f,.18f,.33f));
                Box(new(1.806f*s,2,z),new(.061f,3.92f,.202f),Ox);
                Box(new(1.774f*s,2,z),new(.013f,3.92f,.052f),Sun,Skin.Incised);
                Box(new(1.704f*s,3.684f,z),new(.219f,.42f,.287f),Jade);
                Box(new(1.596f*s,3.811f,z),new(.344f,.159f,.327f),Red);
            }
            Box(new(1.814f*s,.392f,0),new(.054f,.056f,6.96f),Ox);
            Box(new(1.814f*s,3.502f,0),new(.057f,.119f,6.96f),Beam);
        }
        for (int j=-1;j<=1;j++)
        {
            Box(new(0,3.928f,j*3.36f),new(3.62f,.16f,.28f),Beam);
            Box(new(0,3.844f,j*3.36f),new(3.37f,.028f,.125f),Ox);
        }
        Box(new(0,4.046f,-3.6f),new(5.2f,.43f,.243f),Ox);
        Box(new(0,4.101f,-3.737f),new(5.48f,.183f,.238f),Jade);
        Box(new(0,4.235f,-3.69f),new(5.74f,.107f,.53f),Beam);
        Box(new(0,4.016f,-3.87f),new(5.52f,.034f,.124f),Sun,Skin.Incised);
        // Painted and gilt fillets continue along the underside of the eaves.
        for (int i = 0; i < 5; i++)
            Box(new(0, 4.236f, 3.648f + i * .126f), new(11.37f, .035f, .109f),
                i % 2 == 0 ? Jade : Sun, i % 2 == 0 ? Skin.Wood : Skin.Incised);
    }

    private void Leaf(int side, float z)
    {
        // One half of the wrought gate. Posts, pins and handles stand clear
        // of the central axis, including when viewed from under the arch.
        Frame = new(new Basis(Vector3.Up, PI / 2 * side), new(side * 1.753f, 0, z));
        Solid(new(side * .872f, 1.385f, 0), new(1.76f, 2.65f, .132f));
        float Crown(float t) => 2.42f + .28f * (1 - Cos(PI * t));
        for (int i = 0; i < 11; i++)
        {
            float t = i * .1f;
            float x = side * 1.737f * t;
            Rod(new(x, .092f, 0), new(x, Crown(t), 0), i % 5 == 0 ? .039f : .013f, Metal, Skin.Iron, 72);
            if (i == 10) break;
            float x2 = side * 1.737f * (t + .1f);
            Rod(new(x, Crown(t), 0), new(x2, Crown(t + .1f), 0), .041f, Metal, Skin.Iron, 72);
            foreach (float cy in new[] { .525f, 2.13f })
            {
                Vector3 Pt(int j)
                {
                    float a = PI * j / 6, r = .09f - .0034f * j;
                    return new((x + x2) / 2 + side * Cos(a) * r, cy + .14f * Sin(a) * r / .09f, 0);
                }
                for (int j = 0; j < 15; j++) Rod(Pt(j), Pt(j + 1), .009f, Metal, Skin.Iron, 28);
            }
            if (i % 2 == 0)
                Box(new(x, 1.312f, 0), new(.097f, .097f, .067f), Rust, Skin.Iron, 40, PI / 4);
        }
        foreach (float y in new[] { .098f, .352f, .735f, 1.945f, 2.317f })
            Box(new(.866f * side, y, 0), new(1.761f, .055f, .058f), Metal, Skin.Iron);
        foreach (float y in new[] { .253f, 1.264f, 2.226f })
        {
            Rod(new(0, y - .104f, 0), new(0, y + .104f, 0), .065f, Rust, Skin.Iron, 40);
            Box(new(side * .135f, y, .031f), new(.306f, .092f, .038f), Metal, Skin.Iron, 40);
            Bud(new(side * .18f, y, .053f), new(.046f, .046f, .026f), Sun, Skin.Leaf, 28);
        }
        Bud(new(1.634f * side, 1.335f, 0), new(.31f, .64f, .064f), Metal, Skin.Iron);
        Rod(new(1.538f * side, 1.159f, .065f), new(1.538f * side, 1.484f, .065f), .023f, Rust, Skin.Iron);
        Frame = Transform3D.Identity;
    }
}

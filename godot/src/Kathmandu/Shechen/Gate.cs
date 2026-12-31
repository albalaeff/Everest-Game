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
        Solid(new(0, 4.1f, 0), new(5, .2f, 7));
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

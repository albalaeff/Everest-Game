using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Sculptures
{
    private void Lotus()
    {
        var footprint = new Vector3(1.98f, 0, 1.364f);
        Vector3 Rim(float t, float y, float scale) => Circle(t) * footprint * scale + Vector3.Up * y;
        _metal.Grid(Copper, Count(76), Count(9), (u, v) => Rim(u, .557f * v, .953f + .026f * Cos(Tau * v)), true);
        Oval(Ochre, Vector3.Up * .578f, new(1.935f, .186f, 1.33f), 54);
        foreach (float y in new[] { .052f, .116f, .502f, .551f })
            Band(y is .052f or .551f ? Gold : Leaf, .032f, t => Rim(t, y, .98f), 76);
        // Alternating, keeled repoussé petals. The outer lip is a raised
        // margin on the same surface and narrows into a point at the crown.
        const int leaves = 32;
        for (int i = -9; i <= 9; i++)
        {
            Vector3 Petal(float u, float v)
            {
                float x = 2 * u - 1, w = .041f + Pow(Max(0, Sin(PI * Pow(v, 1.25f))), .65f);
                float a = (i + x * .514f * w) / leaves;
                float d = .034f + .059f * w * (1 - x * x) + .026f * Bell(x * 8) + .023f * Bell((Abs(x) - .85f) * 12);
                return Rim(a, .103f + .409f * v, .949f) + Circle(a) * d;
            }
            _metal.Grid(i % 2 == 0 ? Gold : Ochre, Count(20), Count(12), Petal, false);
            if (_fine)
                Line(Leaf, .009f, v => Petal(.5f, v) + Circle((float)i / leaves) * .006f, 12, 5);
        }
        if (_fine)
            for (int j = -36; j <= 36; j++)
                Oval(Leaf, Rim(j / 144f, .083f, .998f), Vector3.One * .026f, 8);
    }

    private void Aureole()
    {
        // The red or green ground stays visible between the image and the
        // chased rim, even when the viewer is several bays off axis.
        float r = _seat == Seat.Centre ? 1.26f : 1.39f;
        var centre = new Vector3(0, 4.0f, -1.104f);
        Oval(new("175346"), new(0, 2.489f, -1.22f), new(1.884f, 2.352f, .084f), 44);
        Oval(_seat == Seat.LotusHat ? new("236558") : new("992e21"), centre, new(r, r, .046f), 48);
        Vector3 Edge(float a, float size, float z) => centre + new Vector3(Sin(a), Cos(a), 0) * size + Vector3.Back * z;
        foreach (float fraction in new[] { .79f, .82f, .87f, .95f, 1f })
            Line(fraction == .95f ? Ochre : Gold, fraction == 1 ? .042f : .022f,
                t => Edge(Tau * t, r * fraction, .046f), 80);
        const int count = 40;
        for (int i = -14; i <= 14; i++)
        {
            float a = i * Tau / count;
            // Raise the central point, taper its two shoulders and incline
            // the tip. Gold leaf catches the strip lights above the case.
            _metal.Grid(Gold, Count(12), Count(12), (u, v) =>
            {
                float side = (u - .5f) * 2, w = .012f + Pow(Max(0, Sin(PI * Pow(v, .72f))), .62f);
                return Edge(a + .075f * side * w + .027f * Sin(Tau * v),
                    r - .015f + v * (.246f + .066f * Cos(20 * a)), .025f + w * (.113f - .098f * Abs(side)));
            }, false);
            if (_fine)
            {
                Oval(Leaf, Edge(a, r * .91f, .059f), new(.047f, .047f, .019f), 10);
                Oval(i % 2 == 0 ? Jade : Coral, Edge(a, r * .91f, .076f), new(.029f, .029f, .014f), 8);
            }
        }
        foreach (int side in new[] { -1, 1 })
        {
            // Raking volutes in the shadow of the upper frame.
            for (int j = 0; j < 5; j++)
            {
                float y = 1.06f + .617f * j;
                float x = (1.78f - .098f * j) * side;
                Vector3 Scroll(float t)
                {
                    float a = 2.871f - t * 1.21f * Tau;
                    float d = .323f - .267f * t;
                    return new(x + side * d * Cos(a), y + d * Sin(a), -1.053f + .056f * t);
                }
                Line(Gold, .046f, Scroll, 27);
                Oval(Leaf, Scroll(1), new(.086f, .079f, .04f));
                if (_fine)
                    for (int k = 0; k < 6; k++)
                    {
                        float t = .105f * k + .069f;
                        Sweep(Ochre, u => Scroll(t + u * .047f) +
                            new Vector3(side * .142f, .116f, .057f) * u, Vector3.Back,
                            u => new(.018f, .009f + .043f * Sin(PI * u)), 8, 6);
                    }
            }
        }
    }
}

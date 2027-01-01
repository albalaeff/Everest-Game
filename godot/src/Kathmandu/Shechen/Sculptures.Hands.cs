using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Sculptures
{
    private void Hands()
    {
        switch (_seat)
        {
            case Seat.Centre:
                Witness();
                Offering(false);
                break;
            case Seat.LotusHat:
                Vajra();
                Offering(true);
                Staff();
                break;
            case Seat.Right:
                Teaching(-1);
                Teaching(1);
                break;
        }
    }

    private void Arm(int side, Vector3 elbow, Vector3 wrist)
    {
        bool bare = _seat == Seat.Centre && side < 0;
        var shoulder = new Vector3(.851f * side, 2.948f, -.043f);
        Vector3 Upper(float t) => Arc(shoulder, new(1.103f * side, 2.59f, -.087f), elbow, t);
        Vector3 Lower(float t) => Arc(elbow, elbow.Lerp(wrist, .53f) + new Vector3(side * .054f, -.078f, .091f), wrist, t);
        Color finish = bare ? Gold : Ochre;
        float r = bare ? .245f : .296f;
        Oval(finish, shoulder, new(r, r, r), 24);
        Sweep(finish, Upper, Vector3.Right, t =>
            Vector2.One * (r - .043f * t + .021f * Sin(PI * t)), 28, 20);
        Oval(finish, elbow, Vector3.One * (r - .029f), 20);
        var axis = (wrist - elbow).Normalized();
        Vector3 across = Abs(axis.X) > .83f ? Vector3.Up : Vector3.Right;
        Sweep(Gold, Lower, across, t => Vector2.One * (.194f - .08f * t + .033f * Sin(PI * t)), 24, 18);
        Oval(Gold, wrist, Vector3.One * .117f, 16);
        if (bare) return;
        // Flared sleeves follow the bend, with stacked cuffs at their mouths.
        Sweep(Ochre, t => Lower(t * .79f), across,
            t => new(.263f - .079f * t + .023f * Cos(Tau * 4 * t), .262f - .059f * t), 44, 22);
        for (int i = 0; i < 4; i++)
        {
            float v = .702f + i * .029f;
            var t = (Lower(v + .001f) - Lower(v - .001f)).Normalized();
            var z = across.Cross(t).Normalized();
            var x = t.Cross(z);
            Line(i % 2 == 0 ? Copper : Leaf, .016f, u =>
                Lower(v) + (x * Cos(Tau * u) + z * Sin(Tau * u)) * .204f, 28, 6);
        }
    }

    // Sweep through both knuckles. Each digit has a flattened nail and
    // rounded pad rather than a cut end, with thinner tips on the little finger.
    private void Finger(Vector3 start, Vector3 middle, Vector3 tip, float radius, Vector3 back)
    {
        Vector3 Path(float t) => Arc(start, middle, tip, t);
        var direction = (tip - start).Normalized();
        Vector3 across = Abs(direction.Y) < .8f ? Vector3.Up : Vector3.Right;
        Sweep(Gold, Path, across, t => Vector2.One * radius *
            (1.1f - .31f * t + .056f * Bell((t - .51f) / .093f)), 12, 9);
        Oval(Gold, tip, Vector3.One * (.797f * radius), 10);
        if (_fine) Oval(Leaf, Path(.95f) + back * (.698f * radius), Vector3.One * (.365f * radius), 8);
    }

    private void Witness()
    {
        // Right hand passes over the right knee, palm turned inwards.
        Arm(-1, new(-1.151f, 2.025f, .306f), new(-1.198f, 1.499f, .863f));
        Sweep(Gold, t => Arc(new(-1.198f, 1.499f, .863f), new(-1.265f, 1.402f, 1.079f),
            new(-1.283f, 1.231f, 1.106f), t), Vector3.Right, t => new(.103f + .071f * t, .092f), 18, 16);
        for (int i = 0; i < 4; i++)
        {
            float x = -1.408f + .083f * i;
            float length = i switch { 0 => .257f, 1 => .321f, 2 => .352f, _ => .324f };
            Finger(new(x, 1.254f, 1.107f), new(x - .018f, 1.065f, 1.176f),
                new(x - .017f, 1.245f - length, 1.123f), i == 0 ? .037f : .042f, Vector3.Back);
        }
        Finger(new(-1.134f, 1.383f, .995f), new(-1, 1.278f, 1.095f), new(-1.001f, 1.167f, 1.109f),
            .057f, Vector3.Back);
    }

    private void Offering(bool hat)
    {
        float dx = hat ? .147f : .004f;
        Arm(1, new(1.147f, 2.004f, .224f), new(dx + .35f, 1.629f, .877f));
        Oval(Gold, new(dx + .174f, 1.621f, .915f), new(.227f, .092f, .174f), 22);
        for (int i = 0; i < 4; i++)
        {
            float z = .788f + i * .079f;
            Finger(new(dx + .101f, 1.618f, z), new(dx - .141f, 1.549f, z + .053f),
                new(dx - .26f + .015f * Abs(2 - i), 1.674f, z + .058f), .041f, Vector3.Down);
        }
        Finger(new(dx + .279f, 1.64f, 1.031f), new(dx + .212f, 1.715f, 1.188f),
            new(dx + .082f, 1.771f, 1.172f), .052f, Vector3.Back);
        var foot = new Vector3(dx, 1.653f, .935f);
        float depth = hat ? .196f : .334f;
        var color = hat ? Gold : Hair;
        Medium(color).Grid(color, Count(44), Count(18), (u, v) =>
            foot + Circle(u) * (.108f + .234f * Sin(v * 1.769f)) + Vector3.Up * (depth * v), true);
        Band(hat ? Leaf : new("4d5675"), .018f, t => foot + Circle(t) * .339f + Vector3.Up * depth, 44);
        Oval(hat ? Copper : Ink, foot + Vector3.Up * (depth - .01f), new(.333f, .024f, .333f), 32);
        if (!hat) return;
        Oval(Leaf, foot + Vector3.Up * .259f, new(.132f, .154f, .132f), 18);
        Oval(Gold, foot + Vector3.Up * .399f, new(.065f, .109f, .065f));
        Oval(Jade, foot + Vector3.Up * .486f, new(.048f, .059f, .048f));
    }

    private void Vajra()
    {
        Arm(-1, new(-1.186f, 2.028f, .237f), new(-.675f, 2.355f, .739f));
        var hand = new Vector3(-.549f, 2.484f, .801f);
        Oval(Gold, hand, new(.183f, .197f, .124f), 22);
        for (int i = 0; i < 4; i++)
        {
            float y = -.119f + .08f * i;
            Finger(hand + new Vector3(-.106f, y, .029f), hand + new Vector3(.038f, y, .284f),
                hand + new Vector3(.136f, y, .127f), .046f, Vector3.Back);
        }
        Finger(hand + new Vector3(.126f, .004f, .027f), hand + new Vector3(.245f, .112f, .152f),
            hand + new Vector3(.054f, .103f, .194f), .058f, Vector3.Back);
        Vector3 Axis(float v) => hand + new Vector3(.019f - v * .167f, .031f + v * .464f, .106f);
        Line(Leaf, .029f, t => Axis(2 * t - 1), 10);
        foreach (int s in new[] { -1, 1 })
        {
            Oval(Leaf, Axis(s * .427f), new(.093f, .05f, .073f));
            for (int i = 0; i < 4; i++)
                Line(Leaf, .015f, t => Axis(s * (.456f + t * .544f)) +
                    Circle(i * .25f) * (.096f * Sin(t * PI)), 14, 6);
        }
    }

    private void Staff()
    {
        Vector3 Rod(float t) => new(.714f + .69f * t, 1.121f + 3.339f * t, .453f - .606f * t);
        Line(Copper, .042f, Rod, 12);
        foreach (float h in new[] { .39f, .437f, .708f, .772f, .819f, .861f })
            Oval(Leaf, Rod(h), new(.095f, .052f, .09f));
        for (int i = -1; i <= 1; i++)
            Sweep(Gold, t => Rod(.845f + t * (.169f - .023f * Abs(i))) +
                Vector3.Right * i * (.186f * Sin(2.06f * t)), Vector3.Right,
                t => Vector2.One * (.004f + .033f * Sin(PI * t)), 18, 8);
    }

    private void Teaching(int s)
    {
        var palm = new Vector3(.279f * s, 2.579f - .073f * s, .825f + .063f * s);
        Arm(s, new(1.102f * s, 1.948f, .231f), palm + new Vector3(.068f * s, -.161f, -.032f));
        Oval(Gold, palm, new(.169f, .207f, .086f), 22);
        Vector3 Point(float x, float y, float z) => palm + new Vector3(x * s, y, z * -s);
        var back = Vector3.Back * s;
        Finger(Point(-.106f, .101f, .006f), Point(-.153f, .385f, .059f),
            Point(-.242f, .195f, .112f), .045f, back);
        Finger(Point(-.11f, -.052f, .006f), Point(-.244f, .025f, .133f),
            Point(-.242f, .195f, .112f), .054f, back);
        for (int i = 0; i < 3; i++)
        {
            float x = -.028f + i * .078f;
            Finger(Point(x, .115f, 0), Point(x + .009f, .329f, -.013f),
                Point(x + .033f * i, .47f - .046f * i, .065f + .016f * i), .044f - .003f * i, back);
        }
        // The paired rising stems clear the sleeves. Keep the silhouette
        // of the flowers without assigning unreadable emblems above them.
        var bloom = new Vector3(1.064f * s, 3.539f, .325f);
        Line(Gold, .024f, t => Arc(Point(0, .081f, .008f), new(1.26f * s, 2.581f, .674f), bloom, t), 38);
        Oval(Ochre, bloom, new(.233f, .08f, .178f), 22);
        for (int k = 0; k < 12; k++)
        {
            var radial = Circle(k / 12f);
            float height = k % 2 == 0 ? .172f : .267f;
            Sweep(Gold, t => bloom + radial * (.101f + .139f * t) +
                Vector3.Up * (height * t), radial.Cross(Vector3.Up),
                t => new(.009f + .065f * Sin(PI * t), .031f), 10, 8);
        }
    }
}

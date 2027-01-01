using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Sculptures
{
    private void Robes()
    {
        bool centre = _seat == Seat.Centre;
        Oval(Gold, new(0, 3.322f, -.016f), new(.361f, .55f, .366f), 32);
        for (int j = 0; j < 3; j++)
            Band(Ochre, .016f, t => new(.35f * Sin((t - .5f) * PI), 3.30f + j * .07f + .047f * Cos(Tau * t),
                .341f * Cos((t - .5f) * PI) - .016f), 24);

        // The neck flows out into the shoulder line. The lower mantle
        // continues behind the crossed legs to close both side views.
        Vector3 Body(float a, float y)
        {
            float shoulder = Bell((y - 2.91f) / .453f);
            float width = .676f + .251f * shoulder + .18f * Bell((y - 1.36f) / .45f);
            float taper = 1 - .63f * Pow(Max(0, (y - 3) / .32f), 2);
            float depth = .482f + .053f * shoulder + .064f * Bell((y - 1.96f) / .34f);
            return new(width * taper * Sin(a), y, depth * taper * Cos(a) - .045f);
        }
        _metal.Grid(Gold, Count(60), Count(32), (u, v) => Body(Tau * u, 1.164f + 2.156f * v), true);

        float Shoulder(float a) => centre
            ? 2.784f + .387f * Sin(a) - .058f * Cos(a)
            : 3.14f - .445f * Bell((Sin(a) + (_seat == Seat.Right ? .19f : -.11f)) / .54f);
        Vector3 Mantle(float a, float drop)
        {
            float y = Mix(Shoulder(a), 1.12f, drop);
            float ridge = .057f + .018f * Sin(drop * Tau * 7 + Sin(3 * a) * 1.39f) + .009f * Cos(a * 17 + drop * 6);
            return Body(a, y) + new Vector3(Sin(a), 0, Cos(a)) * ridge;
        }
        _metal.Grid(Ochre, Count(80), Count(52), (u, v) => Mantle(Tau * u, 1 - v), true);
        foreach (float d in new[] { 0, .043f, .061f, .199f, .357f, .551f, .71f })
            Band(d < .07f ? Leaf : Gold, d == 0 ? .033f : .018f,
                t => Mantle(3 * t - 1.5f, d) + Vector3.Back * .013f, 58);
        if (_fine)
            for (int j = -15; j <= 15; j++)
                Oval(Leaf, Mantle(.071f * j, .023f) + Vector3.Back * .017f, Vector3.One * .014f, 8);
        if (!centre) Necklace();

        // The lap is low and broad. The inner legs pass over each other;
        // advancing the front ankle prevents two parallel knee cylinders.
        Oval(Ochre, new(0, .971f, .063f), new(1.801f, .459f, 1.079f), 42);
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 Thigh(float t) => Arc(new(.28f * s, 1.115f, -.189f), new(1.09f * s, 1.156f, -.22f),
                new(1.452f * s, 1.075f, .49f), t);
            Sweep(Ochre, Thigh, Vector3.Up, t => new(.403f + .077f * Sin(t * PI), .539f - t * .166f), 24, 26);
            Oval(Ochre, Thigh(1), new(.406f, .412f, .408f), 28);
            Vector3 Shin(float t) => Arc(Thigh(1), new(1.253f * s, .781f + .155f * s, 1.218f),
                new(-.615f * s, 1.196f + .078f * s, .702f), t);
            Sweep(Gold, Shin, Vector3.Up, t => new(.37f - t * .197f, .389f - t * .221f), 36, 24);
            for (int k = 0; k < 6; k++)
            {
                float phase = k * .59f - 1.3f;
                Line(k % 2 == 0 ? Leaf : Ochre, .022f, t =>
                {
                    float a = t * .84f + .09f, angle = phase + .31f * Sin(Tau * a);
                    var tangent = (Shin(a + .001f) - Shin(a - .001f)).Normalized();
                    return Shin(a) + Vector3.Up * (Sin(angle) * (.37f - a * .197f))
                        + Vector3.Up.Cross(tangent) * (s * Cos(angle) * (.389f - a * .221f));
                }, 30);
            }
            // Only the upturned soles and toes emerge above the mantle.
            Oval(Gold, new(-.798f * s, 1.364f + .048f * s, .652f), new(.392f, .143f, .189f), 22);
            for (int toe = 0; toe < 5; toe++)
            {
                float r = .056f - toe * .005f;
                Oval(Gold, new(-s * (1.139f - .016f * toe), 1.404f + .048f * s, .8f - toe * .077f),
                    new(r * 1.82f, r, r), 12);
            }
        }
    }

    private void Necklace()
    {
        for (int k = 0; k < 2; k++)
        {
            Vector3 Link(float t) => new(.992f * (t - .5f),
                3.192f - (.523f + k * .227f) * Sin(PI * t), .353f + .231f * Sin(PI * t));
            Line(Leaf, .023f, Link, 30);
            for (int i = 0; i <= 24; i++)
                Oval(i % 6 == 0 ? Jade : Gold, Link(i / 24f), Vector3.One * (i % 6 == 0 ? .051f : .034f), 10);
        }
        Oval(Leaf, new(0, 2.34f, .603f), new(.12f, .153f, .051f), 20);
        Oval(Coral, new(0, 2.34f, .649f), new(.072f, .091f, .021f));
    }
}

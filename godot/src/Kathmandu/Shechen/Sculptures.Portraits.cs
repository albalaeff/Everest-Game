using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shechen;

internal sealed partial class Sculptures
{
    private void Head()
    {
        bool centre = _seat == Seat.Centre, hat = _seat == Seat.LotusHat;
        float half = centre ? .489f : hat ? .463f : .504f;
        float chin = centre ? 3.40f : hat ? 3.36f : 3.385f;
        float h = (4.71f - chin) * .5f, y0 = chin + h;
        float Radius(float y)
        {
            float q = (y - y0) / h;
            return Sqrt(Max(.00001f, 1 - q * q));
        }

        float Width(float y) => half * Radius(y) * (1 - (hat ? .13f : .07f) * Bell((y - 3.57f) / .19f));
        float Skin(float x, float y, float facing)
        {
            float eye = (Abs(x) - .188f) / .113f;
            float socket = -.029f * Bell((y - 3.995f) / .08f) * Bell(eye);
            float brow = .037f * Bell((y - 4.10f) / .08f) * Bell(eye * .78f);
            float cheek = (centre ? .045f : hat ? .034f : .057f) * Bell((y - 3.825f) / .119f) * Bell(eye - .32f);
            float bridge = Bell(x / .061f) * (.078f * Bell((y - 3.935f) / .18f) + .077f * Bell((y - 3.831f) / .067f));
            float lips = .044f * Bell(x / .12f) * Bell((y - 3.676f) / .115f);
            float jaw = .066f * Bell(x / .16f) * Bell((y - 3.51f) / .11f);
            return .076f + .528f * facing * Radius(y) + (socket + brow + cheek + bridge + lips + jaw) * Max(0, facing);
        }
        Vector3 Face(float x, float y, float offset) =>
            new(x, y, Skin(x, y, Sqrt(Max(0, 1 - Pow(x / Width(y), 2)))) + offset);

        _metal.Grid(Gold, Count(96), Count(62), (u, v) =>
        {
            float y = y0 + h * Sin((v - .5f) * (PI - .002f));
            float x = Width(y) * Sin(Tau * u);
            return new(x, y, Skin(x, y, Cos(Tau * u)));
        }, true);
        Oval(Gold, Face(0, 3.821f, -.031f), new(.065f, .054f, .051f), 20);
        if (centre) Oval(Leaf, Face(0, 4.154f, .008f), new(.026f, .026f, .015f));

        foreach (int s in new[] { -1, 1 })
        {
            Oval(Gold, Face(.055f * s, 3.812f, .007f), new(.046f, .036f, .046f));
            Oval(Copper, Face(.057f * s, 3.794f, .043f), new(.021f, .008f, .008f), 10);
            Vector3 Lid(float t, float v, float lift)
            {
                float x = (.061f + .27f * t) * s;
                float y = 3.98f + .038f * t - .032f * Sin(PI * t)
                    + (hat ? .074f : centre ? .044f : .053f) * v * Sin(PI * t);
                return Face(x, y, lift);
            }
            _paint.Grid(Ivory, Count(30), Count(8), (u, v) =>
                Lid(s == 1 ? u : 1 - u, v, .009f + .004f * Sin(PI * v)), false);
            Oval(Ink, Lid(.425f, .355f, .013f), new(hat ? .034f : .026f, hat ? .031f : .019f, .009f));
            if (_fine) Oval(Ivory, Lid(.403f, .49f, .022f), new(.006f, .006f, .003f), 8);
            Line(Ink, .009f, t => Lid(t, 1, .013f), 26);
            Line(Copper, .005f, t => Lid(t, 0, .013f), 22);
            Line(Leaf, .009f, t => Lid(t, 1, .006f) + Vector3.Up * (.031f * Sin(PI * t)), 24);
            Sweep(Ink, t => Face(s * (.035f + .368f * t),
                4.095f + (hat ? .068f : .049f) * Sin(PI * t) + (hat ? .039f : -.012f) * t, .008f),
                Vector3.Up, t => new(.002f + (hat ? .027f : .017f) * Sin(PI * Pow(t, .63f)), .008f), 32, 8);

            // Pierced lobes, raised helix and recessed concha.
            float ear = s * (half + .015f);
            Oval(Gold, new(ear, 3.94f, .061f), new(.107f, .208f, .086f), 22);
            Oval(Ochre, new(ear, 3.96f, .125f), new(.065f, .131f, .032f));
            Line(Gold, .025f, t => new(ear + s * .085f * Cos(Tau * t), 3.945f + .185f * Sin(Tau * t), .112f), 28);
            Line(Leaf, .015f, t => new(ear + s * .042f * Sin(PI * t), 3.875f + .16f * t, .156f));
            Line(Gold, .037f, t => new(ear + s * (.044f * Cos(Tau * t) - .02f),
                3.662f + .182f * Sin(Tau * t), .089f - .026f * Sin(Tau * t)), 24);
            if (hat)
            {
                Line(Leaf, .018f, t => new(ear + .109f * Cos(Tau * t), 3.435f + .123f * Sin(Tau * t), .151f), 24);
                Oval(Jade, new(ear, 3.467f, .159f), new(.059f, .078f, .038f));
                Line(Ink, .012f, t => Face(s * (.035f + t * .18f), 3.743f - .069f * t + .029f * Pow(t, 7), .014f));
            }
        }
        Vector3 Mouth(float t, float lift)
        {
            float a = 2 * t - 1;
            return Face((hat ? .146f : .158f) * a, 3.664f + (centre ? .038f : .023f) * a * a
                + .007f * Sin(Abs(a) * Tau) + lift * Sin(t * PI), .013f);
        }
        foreach (int s in new[] { -1, 1 })
            Sweep(s == 1 ? Red : Coral, t => Mouth(t, s * .014f), Vector3.Up,
                t => new(.001f + .019f * Sin(PI * t), .016f * Sin(PI * t) + .001f), 32, 8);
        Line(Ink, .004f, t => Mouth(t, 0) + Vector3.Back * .014f, 28);
        if (centre) Curls(); else Headdress(hat);
    }

    private void Curls()
    {
        // The hairline drops behind the ears but clears the painted brows.
        Vector3 Cap(float u, float v)
        {
            float a = Mix(-.07f + .412f * Cos(Tau * u), 1.57f, v);
            float shell = _fine ? 1 : 1.068f;
            return new Vector3(0, 4.045f, .062f) + Circle(u) * new Vector3(.518f, 0, .568f) * (Cos(a) * shell) +
                Vector3.Up * (.697f * Sin(a));
        }
        _paint.Grid(Hair, Count(48), Count(16), Cap, true);
        Oval(Hair, new(0, 4.752f, .057f), _fine ? new(.243f, .249f, .235f) : new(.266f, .249f, .255f), 28);
        if (_fine)
        {
            for (int i = 0; i < 10; i++)
            {
                float v = i * .098f;
                int n = (int)(38 * Cos(v * 1.55f));
                for (int j = 0; j < n; j++)
                    Oval(new("26365a"), Cap((j + i % 2 * .5f) / n, v), new(.053f, .064f, .055f), 8);
            }
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 16; j++)
                    Oval(new("26365a"), new Vector3(0, 4.704f + i * .071f, .057f) +
                        Circle((j + .5f * i) / 16) * (.232f - .009f * i * i), Vector3.One * .049f, 8);
        }
        Oval(Leaf, new(0, 5.017f, .057f), new(.078f, .088f, .078f));
    }

    private void Headdress(bool hat)
    {
        // Higher pointed, turned-up lotus hat at viewer left, low gilded
        // crest below a dark topknot at viewer right.
        if (hat) Oval(Ink, new(0, 4.092f, -.138f), new(.545f, .657f, .572f), 24);
        else
        {
            Oval(Hair, new(0, 4.319f, -.035f), new(.511f, .482f, .601f), 30);
            Oval(Hair, new(0, 4.823f, -.045f), new(.274f, .342f, .262f), 26);
            foreach (float y in new[] { 4.717f, 4.749f, 4.781f })
                Band(Gold, .019f, t => Circle(t) * .268f + new Vector3(0, y, -.045f), 32);
            for (int i = -2; i <= 2; i++)
            {
                var p = new Vector3(.509f * Sin(i * .604f), 4.495f - .052f * Abs(i), .072f + .639f * Cos(i * .604f));
                Oval(Gold, p, new(.133f, .167f, .058f), 20);
                Oval(Copper, p + Vector3.Back * .042f, new(.102f, .142f, .043f));
                Oval(Leaf, p + Vector3.Back * .061f, new(.088f, .126f, .047f));
                Oval(i % 2 == 0 ? Jade : Coral, p + Vector3.Back * .096f, new(.056f, .08f, .025f));
            }
        }
        Vector3 Fold(float t, float v)
        {
            float a = Tau * t;
            float tip = hat ? Pow(Max(0, Cos(a)), 13) : .09f * Cos(5 * a);
            var p = Circle(t) * new Vector3(.55f, 0, .63f) * (1 + (hat ? .23f : .045f) * v);
            return p + new Vector3(0, 4.23f + .093f * Cos(a) + v * ((hat ? .267f : .197f) + .27f * tip), .056f);
        }
        _metal.Grid(Ochre, Count(64), Count(9), Fold, true);
        _metal.Grid(Copper, Count(64), Count(4), (u, v) =>
            Fold(u, 0) - Circle(u) * (.226f * (1 - v)), true);
        foreach (float v in new[] { 0, .11f, .86f, 1 })
            Band(v is 0 or 1 ? Leaf : Copper, .022f, t => Fold(t, v), 68);
        if (hat)
        {
            Oval(Red, new(0, 4.554f, -.056f), new(.548f, .382f, .573f), 28);
            Oval(Leaf, new(0, 4.938f, -.04f), new(.121f, .132f, .123f));
            Sweep(Gold, t => new(.12f * t * t, 4.96f + .568f * t, -.048f + .179f * t),
                Vector3.Right, t => new(.01f + .087f * Sin(PI * t), .023f), 18, 8);
            Oval(Leaf, new(0, 4.595f, .828f), new(.091f, .134f, .037f));
            Oval(Jade, new(0, 4.595f, .861f), new(.063f, .096f, .028f));
        }
        foreach (int s in new[] { -1, 1 })
            Sweep(Gold, t => new(s * (.52f + .185f * t), 4.325f - 1.21f * t, -.102f + .115f * Sin(t * Tau)),
                Vector3.Right, t => new(.124f * (1 - .4f * t), .113f), 16, 10);
    }
}

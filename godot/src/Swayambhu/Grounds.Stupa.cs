using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu;
using Everest.Kathmandu.Shrine;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

using Kit = Everest.Kathmandu.Shrine.Kit;

/// <summary>The great stupa: the white dome, the gilt cube with its eyes, the thirteen rings, and round its foot the
/// shrines of the five Buddhas and the Taras, the screen, the prayer wheels and the lamps.</summary>
internal sealed partial class Grounds
{
    private const float CubeFoot = 9.75f, CubeHalf = 2.62f, CubeHigh = 3.95f, Crown = CubeFoot + CubeHigh + .95f, Screen = 13.05f;
    private static readonly Color Dull = new("b98a4a"), Deep = new("8a5a2a"), Vermilion = new("a8301f"), Shade = new("2a1c14");

    /// <summary>The shrines' bearings from the dome's middle, south towards east, and whether each is one of the large ones.</summary>
    internal static readonly (string Name, float Bearing, bool Large)[] Shrines = [.. new (string Name, float X, float Z, bool Large)[]
    {
        ("Akshobhya", 11, -1, true), ("Vairochana", 12, -5, true), ("Mamaki", 7, 6, false), ("Ratnasambhava", -3, 9, true), ("Pandara", -10, 5, false),
        ("Amitabha", -14, -3, true), ("Arya Tara", -10, -12, false), ("Amoghasiddhi", 0, -16, true), ("Lochana", 9, -11, false)
    }.Select(s => (s.Name, Atan2(s.X - HillPlan.Stupa.X, s.Z - HillPlan.Stupa.Y), s.Large))];

    internal static Vector3 Out(float bearing, float far, float up = 0) => new(Centre.X + Sin(bearing) * far, up, Centre.Y + Cos(bearing) * far);
    private static Transform3D Facing(float bearing, float far, float up = 0) => new(new Basis(Vector3.Up, bearing), Out(bearing, far, up));

    private void Stupa()
    {
        _taken.Add(Circle(Centre, Screen + .45f));
        var c = new Vector3(Centre.X, 0, Centre.Y);
        _f.Turn(Stuff.Hewn, c, [new(12.75f, -.1f), new(12.75f, .30f), new(12.7f, .34f), new(12.3f, .34f), new(12.3f, .78f), new(12.42f, .82f), new(12.42f, .95f), new(12.3f, 1.0f), new(11.3f, 1.16f)], 96, open: (_, y) => y < .4f ? .55f : 1);
        // The dome is low and full, its shoulder higher than half its height.
        var line = new List<Vector2> { new(11.05f, 1.1f), new(11.2f, 1.5f), new(11.26f, 2.1f) };
        for (int i = 1; i <= 26; i++)
        {
            float t = i / 26f * PI / 2;
            line.Add(new(Max(.5f, 11.26f * Pow(Max(0, Cos(t)), .86f)), 2.1f + (HillPlan.DomeTop - 2.1f) * Pow(Sin(t), 1.12f)));
        }
        _f.Turn(Stuff.Dome, c, line.ToArray(), 112, open: (_, y) => Mathf.SmoothStep(.6f, 3.4f, y) * .5f + .5f);
        _f.In(Forge.At(c.X, 0, c.Z), Cube);
        _f.In(Forge.At(c.X, 0, c.Z), Rings);
        foreach (var (_, bearing, large) in Shrines) Shrine(bearing, large ? 1 : .84f);
        Ring();
    }

    private void Cube()
    {
        _f.Box(Stuff.Gilt, new(0, CubeFoot - .22f, 0), new(CubeHalf * 2 + .75f, .5f, CubeHalf * 2 + .75f), "y", band: Band.Petal);
        _f.Box(Stuff.Gilt, new(0, CubeFoot + .10f, 0), new(CubeHalf * 2 + .46f, .16f, CubeHalf * 2 + .46f), "y", band: Band.Bead);
        for (int side = 0; side < 4; side++)
            _f.In(Forge.At(0, CubeFoot, 0, side * PI / 2), () =>
            {
                float h = CubeHalf, top = CubeHigh;
                // The face itself: its picture is stretched over the whole side.
                Vector3 a = new(-h, 0, h), b = new(h, 0, h), d = new(h, top, h), e = new(-h, top, h);
                Color low = new(1, 1, 1, .85f), high = new(1, 1, 1, .45f), w = new(1, 1, 1, 1);
                Vector3 m0 = new(-h, top * .72f, h), m1 = new(h, top * .72f, h);
                _f.Tri(Stuff.Face, a, b, m1, Vector3.Back, Vector3.Back, Vector3.Back, new(0, 1), new(1, 1), new(1, .28f), low, low, w);
                _f.Tri(Stuff.Face, a, m1, m0, Vector3.Back, Vector3.Back, Vector3.Back, new(0, 1), new(1, .28f), new(0, .28f), low, w, w);
                _f.Tri(Stuff.Face, m0, m1, d, Vector3.Back, Vector3.Back, Vector3.Back, new(0, .28f), new(1, .28f), new(1, 0), w, w, high);
                _f.Tri(Stuff.Face, m0, d, e, Vector3.Back, Vector3.Back, Vector3.Back, new(0, .28f), new(1, 0), new(0, 0), w, high, high);
                // A pleated valance in four colours hangs from the cornice.
                Color[] rows = [new("2c6b45"), new("a5281f"), new("d9a62b"), new("27509a")];
                const int folds = 66;
                for (int r = 0; r < 4; r++)
                {
                    float y0 = top + .06f - r * .13f, y1 = y0 - .16f, out0 = .30f - r * .012f;
                    for (int i = 0; i < folds; i++)
                    {
                        Vector3 P(int k, float y) => new((k / (float)folds - .5f) * (2 * h + .62f), y - (y < y0 ? .02f * (k % 2) : 0), h + out0 + (k % 2 == 0 ? .045f : 0));
                        int j = i;
                        _f.With(() => _f.Quad(Stuff.Cloth, P(j, y1), P(j + 1, y1), P(j + 1, y0), P(j, y0), Vector3.Back), solid: false, tint: rows[r]);
                    }
                }
                // The cornice: mouldings stepping out, a row of small bells under the lowest.
                _f.Box(Stuff.Gilt, new(0, top + .14f, h + .20f), new(2 * h + .94f, .16f, .54f), band: Band.Bead);
                _f.Box(Stuff.Gilt, new(0, top + .31f, h + .28f), new(2 * h + 1.12f, .20f, .60f), band: Band.Petal);
                _f.Box(Stuff.Gilt, new(0, top + .50f, h + .36f), new(2 * h + 1.30f, .18f, .66f), band: Band.Lace);
                _f.Box(Stuff.Gilt, new(0, top + .63f, h + .24f), new(2 * h + 1.02f, .09f, .92f), band: Band.Bead);
                _f.With(() =>
                {
                    for (int i = -10; i <= 10; i++) Bell(new(i * .31f, top + .40f, h + .70f), .055f);
                }, solid: false, reach: 70);
                Plate(top + .68f);
            });
        _f.Box(Stuff.Gilt, new(0, CubeFoot + CubeHigh + .74f, 0), new(CubeHalf * 2 + .9f, .2f, CubeHalf * 2 + .9f), "y", band: Band.Plain);
    }

    private void Bell(Vector3 hook, float size) =>
        _f.Turn(Stuff.Gilt, hook + Vector3.Down * size * 2.6f, [new(size, 0), new(size * .86f, size * .35f), new(size * .62f, size * 1.3f), new(size * .3f, size * 1.9f), new(.004f, size * 2.6f)], 7, band: Band.Plain);

    // Over each face stands a five-sided gilt plate with one Buddha above four.
    private void Plate(float y)
    {
        float z = CubeHalf + .30f;
        Vector2[] edge = [new(-2.32f, 0), new(2.32f, 0), new(2.52f, 1.55f), new(0, 3.35f), new(-2.52f, 1.55f)];
        Vector3 P(Vector2 v, float out_, float grow = 1) => new(v.X * grow, y + 1.55f + (v.Y - 1.55f) * grow - out_ * .22f + (v.Y * .16f), z + out_ - v.Y * .17f);
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = edge[i], b = edge[(i + 1) % 5], mid = new(0, 1.4f);
            _f.Quad(Stuff.Gilt, P(a, 0, .92f), P(b, 0, .92f), P(mid, 0, 1), P(mid, 0, 1), Vector3.Back, band: Band.Sheet);
            _f.Quad(Stuff.Gilt, P(a, -.05f), P(b, -.05f), P(mid, -.05f), P(mid, -.05f), Vector3.Forward, band: Band.Plain);
            // A raised border round it.
            _f.Quad(Stuff.Gilt, P(a, .07f), P(b, .07f), P(b, .07f, .90f), P(a, .07f, .90f), Vector3.Back, band: Band.Bead);
            _f.Quad(Stuff.Gilt, P(a, .07f), P(b, .07f), P(b, -.05f), P(a, -.05f), new((a.X + b.X), (a.Y + b.Y) - 3, 0), band: Band.Plain);
            _f.Quad(Stuff.Gilt, P(a, .07f, .90f), P(b, .07f, .90f), P(b, 0, .90f), P(a, 0, .90f), new(-(a.X + b.X), 3 - (a.Y + b.Y), 0), band: Band.Plain);
        }
        foreach (var (x, h, size) in new[] { (0f, 1.55f, 1.75f), (-1.45f, .32f, 1.45f), (-.5f, .32f, 1.45f), (.5f, .32f, 1.45f), (1.45f, .32f, 1.45f) })
        {
            var foot = P(new(x, h), .06f);
            _f.With(() =>
            {
                Halo(foot + new Vector3(0, .30f * size, -.01f), size * .40f);
                Sitting(foot + new Vector3(0, 0, .10f), size * .52f);
            }, solid: false);
        }
        for (int i = -2; i <= 2; i++) Pinnacle(P(new(i * 1.2f, 3.35f - Abs(i) * .86f), .01f), .34f);
    }

    // The leaf of light behind a figure: a flat almond with a beaded rim, a little pointed at the top.
    private void Halo(Vector3 middle, float r)
    {
        const int parts = 20;
        Vector3 A(int i, float k, float z)
        {
            float a = Tau * i / parts;
            return middle + new Vector3(Sin(a) * r * k, Cos(a) * r * k * 1.22f + (Cos(a) > .9f ? r * k * .5f * (Cos(a) - .9f) * 10 * .2f : 0), z);
        }
        for (int i = 0; i < parts; i++)
        {
            _f.Quad(Stuff.Gilt, A(i, 0, 0), A(i + 1, 0, 0), A(i + 1, .86f, .02f), A(i, .86f, .02f), Vector3.Back, band: Band.Petal);
            _f.Quad(Stuff.Gilt, A(i, .84f, .055f), A(i + 1, .84f, .055f), A(i + 1, 1, .035f), A(i, 1, .035f), Vector3.Back, band: Band.Bead);
            _f.Quad(Stuff.Gilt, A(i, 1, .035f), A(i + 1, 1, .035f), A(i + 1, 1, -.03f), A(i, 1, -.03f), A(i, 1, 0) - middle, band: Band.Plain);
        }
    }

    // A small seated figure in gilded copper: knees, body, head and halo in one, as these are beaten from one sheet.
    private void Sitting(Vector3 at, float s) => _f.In(new(Basis.FromScale(Vector3.One * s), at), () =>
    {
        _f.Turn(Stuff.Gilt, Vector3.Zero, [new(.50f, 0), new(.54f, .05f), new(.46f, .11f), new(.40f, .13f)], 14, -PI / 2, PI / 2, Band.Petal);
        _f.In(new(Basis.FromScale(new(1, .36f, .62f)), new(0, .22f, .06f)), () => _f.Ball(Stuff.Gilt, Vector3.Zero, .43f, 0, 12, Band.Plain));
        _f.Turn(Stuff.Gilt, new(0, .24f, 0), [new(.20f, 0), new(.19f, .2f), new(.26f, .42f), new(.22f, .52f), new(.09f, .56f), new(.075f, .62f)], 12, band: Band.Plain);
        foreach (int side in new[] { -1, 1 })
            _f.Tube(Stuff.Gilt, [new(side * .25f, .72f, 0), new(side * .32f, .50f, .04f), new(side * .22f, .30f, .24f), new(side * .03f, .30f, .33f)], .062f, 6, .045f, Band.Plain);
        _f.Ball(Stuff.Gilt, new(0, .98f, .015f), .125f, .15f, 12, Band.Plain);
        _f.Ball(Stuff.Gilt, new(0, 1.13f, 0), .065f, .07f, 8, Band.Bead);
    });

    /// <summary>The gilt finial of a roof: a pot, a bud and a point.</summary>
    private void Pinnacle(Vector3 at, float high) => _f.With(() =>
        _f.Turn(Stuff.Gilt, at, [new(high * .16f, 0), new(high * .09f, high * .06f), new(high * .20f, high * .17f), new(high * .22f, high * .27f), new(high * .07f, high * .40f), new(high * .12f, high * .47f), new(high * .13f, high * .54f), new(high * .045f, high * .68f), new(.003f, high)], 10, band: Band.Plain), solid: false);

    private void Rings()
    {
        float y = Crown + .1f;
        _f.Turn(Stuff.Gilt, new(0, y - .2f, 0), [new(2.75f, 0), new(2.72f, .16f), new(2.3f, .24f)], 40, band: Band.Petal, tall: .7f);
        for (int i = 0; i < 13; i++)
        {
            float r = 2.40f - i * .128f, low = y + i * .60f, h = .60f;
            // Dark between, so that each ring stands alone against the sky.
            _f.With(() => _f.Turn(Stuff.Wood, new(0, low, 0), [new(r - .34f, .28f), new(r - .40f, h + .06f)], 32), tint: new(.35f, .3f, .28f, .4f));
            _f.Turn(Stuff.Gilt, new(0, low, 0), [new(r - .36f, .03f), new(r - .05f, 0), new(r + .02f, .06f), new(r + .035f, .15f), new(r + .01f, .27f), new(r - .06f, .33f), new(r - .36f, .36f)], 40, band: Band.Bead, tall: .95f);
        }
        float top = y + 13 * .60f;
        _f.Turn(Stuff.Gilt, new(0, top, 0), [new(.62f, 0), new(.72f, .10f), new(.5f, .22f), new(.42f, .62f)], 24, band: Band.Petal, tall: 1);
        // The parasol, its skirt of cloth and its fringe of gilt leaves.
        _f.Turn(Stuff.Gilt, new(0, top + .55f, 0), [new(.3f, 0), new(1.62f, .02f), new(1.70f, .10f), new(1.62f, .22f), new(.9f, .50f), new(.45f, .62f), new(.32f, .80f)], 40, band: Band.Lace, tall: 1.9f);
        _f.With(() => _f.Turn(Stuff.Openwork, new(0, top + .18f, 0), [new(1.66f, 0), new(1.68f, .44f)], 48, band: Band.Fringe), solid: false);
        _f.With(() => _f.Turn(Stuff.Cloth, new(0, top - .05f, 0), [new(1.36f, 0), new(1.40f, .62f)], 40), solid: false, tint: new("b3322a"));
        for (int i = 0; i < 16; i++)
        {
            float a = i * Tau / 16;
            _f.With(() => Bell(new(Sin(a) * 1.66f, top + .24f, Cos(a) * 1.66f), .05f), solid: false, reach: 80);
        }
        _f.Turn(Stuff.Gilt, new(0, top + 1.32f, 0), [new(.34f, 0), new(.22f, .12f), new(.50f, .34f), new(.56f, .60f), new(.24f, .86f), new(.32f, 1.0f), new(.34f, 1.14f), new(.12f, 1.4f), new(.06f, 1.9f), new(.004f, 2.5f)], 20, band: Band.Plain, tall: 5);
        // Four chains hold the parasol to the cube's corners.
        for (int i = 0; i < 4; i++)
        {
            float a = Tau / 8 + i * Tau / 4;
            Vector3 from = new(Sin(a) * 1.55f, top + .6f, Cos(a) * 1.55f), to = new(Sin(a) * 4.3f, Crown - .25f, Cos(a) * 4.3f);
            _f.With(() => _f.Tube(Stuff.Iron, [.. Enumerable.Range(0, 11).Select(k => from.Lerp(to, k / 10f) + Vector3.Down * (1.2f * k / 10f * (1 - k / 10f)))], .018f, 5), solid: false, reach: 120);
        }
    }

    /// <summary>A gilt house for one of the Buddhas: a stone plinth, walls of beaten copper, a dark niche behind a chain curtain,
    /// and two small roofs.</summary>
    private void Shrine(float bearing, float s)
    {
        _taken.Add([.. new[] { (-1.5f, 0f), (1.5f, 0f), (1.5f, 1.9f), (-1.5f, 1.9f) }.Select(p => { var q = Facing(bearing, 12.9f) * new Vector3(p.Item1 * s, 0, p.Item2 * s); return new Vector2(q.X, q.Z); })]);
        _f.In(Facing(bearing, 13.05f) * new Transform3D(Basis.FromScale(Vector3.One * s), Vector3.Zero), () =>
        {
            const float w = 1.02f, deep = 1.0f, foot = .92f, high = 2.35f, front = .72f;
            _f.Stone(Stuff.Hewn, new(0, -.05f, -.1f), new(2.75f, .33f, 2.6f));
            _f.Stone(Stuff.Hewn, new(0, .28f, -.15f), new(2.45f, .26f, 2.3f));
            _f.Stone(Stuff.Hewn, new(0, .54f, -.2f), new(2.6f, .38f, 2.1f), .05f);
            // Side walls, back, and the front round its opening.
            foreach (int side in new[] { -1, 1 })
            {
                _f.Box(Stuff.Gilt, new(side * w, foot + high / 2, -.15f), new(.12f, high, 2 * deep - .26f), "yY", .7f, Band.Sheet);
                _f.Box(Stuff.Gilt, new(side * .80f, foot + high / 2, front), new(.44f, high, .14f), "yY", .7f, Band.Sheet);
                _f.Turn(Stuff.Gilt, new(side * .56f, foot, front + .13f), [new(.09f, 0), new(.10f, .10f), new(.055f, .18f), new(.06f, 1.2f), new(.09f, 1.3f), new(.05f, 1.4f), new(.10f, 1.52f), new(.10f, 1.60f)], 10, band: Band.Plain);
            }
            _f.Box(Stuff.Gilt, new(0, foot + 2.02f, front), new(1.2f, .68f, .14f), band: Band.Sheet);
            _f.Box(Stuff.Gilt, new(0, foot + .07f, front + .06f), new(1.3f, .16f, .26f), band: Band.Bead);
            // Dark inside. The figure is seen dimly through the curtain and is left to the imagination.
            _f.With(() => _f.Box(Stuff.Wood, new(0, foot + .85f, -.05f), new(1.7f, 1.75f, 1.4f), "ZyY"), tint: new(.16f, .12f, .10f, .15f));
            _f.With(() =>
            {
                Sitting(new(0, foot + .22f, .1f), 1.02f);
                _f.Box(Stuff.Hewn, new(0, foot + .11f, .1f), new(1.05f, .24f, .7f), "y");
            }, solid: false, tint: new(.52f, .46f, .42f, .25f));
            _f.With(() => { for (int i = -8; i <= 8; i++) _f.Tube(Stuff.Iron, [new(i * .062f, foot + 1.66f, front - .02f), new(i * .062f, foot + .16f, front - .02f)], .006f, 4); }, solid: false, reach: 30);
            _f.Hull(new(-.6f, foot, front), new(.6f, foot, front), new(.6f, foot + 1.7f, front));
            _f.Hull(new(-.6f, foot, front), new(.6f, foot + 1.7f, front), new(-.6f, foot + 1.7f, front));
            // The gilt arch over the door.
            _f.In(new(Basis.FromEuler(new(-.16f, 0, 0)), new(0, foot + 1.62f, front + .10f)), () =>
            {
                _f.Turn(Stuff.Gilt, Vector3.Zero, [new(.02f, .06f), new(.62f, .05f), new(.74f, .02f), new(.78f, -.03f)], 3, band: Band.Lace);
                for (int i = 0; i < 14; i++)
                {
                    float a = PI * i / 14, b = PI * (i + 1) / 14;
                    Vector3 A(float t, float r, float z) => new(Cos(t) * r * 1.06f, Sin(t) * r * (1 + .18f * Pow(Sin(t), 6)), z);
                    _f.Quad(Stuff.Gilt, A(a, 0, .02f), A(b, 0, .02f), A(b, .56f, .03f), A(a, .56f, .03f), Vector3.Back, band: Band.Petal);
                    _f.Quad(Stuff.Gilt, A(a, .54f, .07f), A(b, .54f, .07f), A(b, .74f, .05f), A(a, .74f, .05f), Vector3.Back, band: Band.Bead);
                    _f.Quad(Stuff.Gilt, A(a, .74f, .05f), A(b, .74f, .05f), A(b, .72f, -.04f), A(a, .72f, -.04f), A((a + b) / 2, 1, 0), band: Band.Plain);
                }
                _f.With(() => Sitting(new(0, .06f, .07f), .36f), solid: false);
            });
            Roof(new(0, foot + high, -.12f), 1.62f, 1.42f, .62f, .5f, .52f, .15f, Stuff.Gilt);
            _f.Box(Stuff.Gilt, new(0, foot + high + .66f, -.12f), new(1.14f, .42f, .92f), "yY", band: Band.Lace);
            Roof(new(0, foot + high + .82f, -.12f), 1.02f, .88f, .10f, .08f, .56f, .12f, Stuff.Gilt);
            foreach (var (x, h) in new[] { (0f, .72f), (-.36f, .42f), (.36f, .42f), (-.68f, .32f), (.68f, .32f) }) Pinnacle(new(x, foot + high + .82f + .54f - Abs(x) * .56f, -.12f), h);
            // Lamps and a bowl before the door, and red powder on the sill.
            _f.With(() => _f.Box(Stuff.Hewn, new(0, foot - .02f, front + .30f), new(1.1f, .05f, .34f)), tint: new(.75f, .42f, .33f));
        });
        var step = Facing(bearing, 13.05f) * new Transform3D(Basis.FromScale(Vector3.One * s), Vector3.Zero);
        for (int i = -2; i <= 2; i++) Light(step * new Vector3(i * .2f, .925f, 1.10f));
        _fires.Glow(step * new Vector3(0, 1.7f, 1.4f), 4.2f, .7f);
        Offerings.Add(step * new Vector3(.32f, .93f, 1.0f));
    }

    /// <summary>Where offerings are laid.</summary>
    internal readonly List<Vector3> Offerings = [];
    private readonly List<Transform3D> _cups = [];

    private void Light(Vector3 at, bool night = false)
    {
        _cups.Add(new(new Basis(Vector3.Up, Roll(0, Tau)), at));
        if (_dice.NextSingle() < .85f) _fires.Flame(at + Vector3.Up * .093f, Roll(.9f, 1.25f), night);
    }

    /// <summary>A four-sided roof, hollow in its slope, its corners turned up. X and Z are half its width at the eaves and at the top.</summary>
    private void Roof(Vector3 at, float x, float z, float topX, float topZ, float high, float lift, Stuff stuff, float thick = .07f)
    {
        const int across = 10, up = 5;
        bool gilt = stuff == Stuff.Gilt;
        _f.In(new(Basis.Identity, at), () =>
        {
            for (int side = 0; side < 4; side++)
            {
                bool wide = side % 2 == 0;
                (float half, float out_, float half1, float out1) = wide ? (x, z, topX, topZ) : (z, x, topZ, topX);
                var turn = new Basis(Vector3.Up, side * PI / 2);
                Vector3 P(float u, float t, float off = 0)
                {
                    float e = 1 - t, s = 2 * u - 1, bend = Pow(Abs(s), 5) * Pow(e, 3);
                    float h = Mathf.Lerp(half, half1, t) * (1 + .05f * bend), o = Mathf.Lerp(out_, out1, t) * (1 + .05f * bend);
                    return turn * new Vector3(s * h, high * (t * .74f + .26f * t * t) + lift * bend + off, o);
                }
                for (int i = 0; i < up; i++)
                    for (int j = 0; j < across; j++)
                    {
                        float u0 = (float)j / across, u1 = (j + 1f) / across, t0 = (float)i / up, t1 = (i + 1f) / up;
                        Vector3 a = P(u0, t0), b = P(u1, t0), c = P(u1, t1), d = P(u0, t1);
                        Vector3 N(float u, float t)
                        {
                            const float e = .02f;
                            return (P(Min(1, u + e), t) - P(Max(0, u - e), t)).Cross(P(u, Max(0, t - e)) - P(u, Min(1, t + e))).Normalized() * -1;
                        }
                        Vector3 na = N(u0, t0), nb = N(u1, t0), nc = N(u1, t1), nd = N(u0, t1);
                        var want = turn * new Vector3(0, 1, 1);
                        if (na.Dot(want) < 0) (na, nb, nc, nd) = (-na, -nb, -nc, -nd);
                        float slope = Sqrt(high * high + (out_ - out1) * (out_ - out1));
                        Vector2 U(float u, float t) => gilt
                            ? new((2 * u - 1) * Mathf.Lerp(half, half1, t) / Band.Sheet.Span, (Band.Sheet.Foot - 4 - (Band.Sheet.Foot - 8) * t * Min(1, slope / 2.2f)) / 2048)
                            : new((2 * u - 1) * Mathf.Lerp(half, half1, t), -slope * t);
                        _f.Tri(stuff, a, b, c, na, nb, nc, U(u0, t0), U(u1, t0), U(u1, t1), Colors.White, Colors.White, Colors.White);
                        _f.Tri(stuff, a, c, d, na, nc, nd, U(u0, t0), U(u1, t1), U(u0, t1), Colors.White, Colors.White, Colors.White);
                        if (i > 3) continue;
                        // Boards under the eaves, in shade.
                        _f.Quad(gilt ? Stuff.Gilt : Stuff.Wood, P(u0, t0, -thick), P(u1, t0, -thick), P(u1, t1, -thick), P(u0, t1, -thick), Vector3.Down, band: gilt ? Band.Plain : null);
                    }
                for (int j = 0; j < across; j++)
                {
                    float u0 = (float)j / across, u1 = (j + 1f) / across;
                    _f.Quad(gilt ? Stuff.Gilt : Stuff.Wood, P(u0, 0, -thick), P(u1, 0, -thick), P(u1, 0, .012f), P(u0, 0, .012f), turn * Vector3.Back, band: gilt ? Band.Lace : null);
                }
                // The ridge down each corner, ending in a curl.
                var ridge = new List<Vector3>();
                for (int i = up; i >= 0; i--) ridge.Add(P(1, (float)i / up, .015f));
                var last = (ridge[^1] - ridge[^2]).Normalized();
                ridge.Add(ridge[^1] + last * .10f + Vector3.Up * .05f);
                ridge.Add(ridge[^1] + last * .03f + Vector3.Up * .11f);
                float thin = Mathf.Clamp(x * .024f, .022f, .06f);
                if (gilt) _f.Tube(Stuff.Gilt, ridge, thin, 6, thin * .4f, Band.Plain);
                else _f.With(() => _f.Tube(Stuff.Tile, ridge, thin * 1.4f, 6, thin), tint: new(.8f, .8f, .8f));
            }
            _f.Box(gilt ? Stuff.Gilt : Stuff.Tile, new(0, high, 0), new(2 * topX + .06f, .05f, 2 * topZ + .06f), "y", band: gilt ? Band.Plain : null);
        });
    }

    // Between the shrines runs a black iron screen: prayer wheels in it, a ledge of lamps under them.
    private void Ring()
    {
        float[] at = [.. Shrines.Select(s => s.Bearing).Order()];
        for (int i = 0; i < at.Length; i++)
        {
            float a = at[i], b = at[(i + 1) % at.Length] + (i == at.Length - 1 ? Tau : 0), clear = 1.44f / Screen;
            (a, b) = (a + clear, b - clear);
            if (b - a < .06f) continue;
            int parts = Math.Max(1, (int)Round((b - a) * Screen / 2.3f));
            for (int k = 0; k < parts; k++) Reach(a + (b - a) * k / parts, a + (b - a) * (k + 1) / parts);
        }
        Kit.Many(_root, "Lamp", _cups, null, 9, 40);
        _cups.Clear();
    }

    /// <summary>A prayer wheel was set turning: where, and how fast.</summary>
    internal event Action<Vector3, float>? Spun;

    private void Reach(float a, float b)
    {
        float mid = (a + b) / 2, half = Tan((b - a) / 2) * Screen, far = Screen;
        var place = Facing(mid, far);
        const float low = .62f, high = 1.66f;
        _f.In(place, () =>
        {
            float w = 2 * half;
            _f.Box(Stuff.Hewn, new(0, .21f, -.16f), new(w, .52f, .66f), "yxX", .55f);
            _f.Box(Stuff.Hewn, new(0, .50f, -.12f), new(w, .07f, .78f), "xX");
            _f.With(() =>
            {
                foreach (float y in new[] { low, high }) _f.Box(Stuff.Iron, new(0, y, -.12f), new(w, .05f, .09f), "xX");
                foreach (int side in new[] { -1, 1 }) _f.Box(Stuff.Iron, new(side * (half - .03f), .55f + (high - .5f) / 2, -.12f), new(.06f, high - .5f, .10f), "y");
                // Scrolls of wrought iron over the wheels.
                int n = (int)(w / .28f);
                for (int i = 0; i < n; i++)
                {
                    float x = (i + .5f) / n * w - half;
                    _f.With(() => _f.Tube(Stuff.Iron, [.. Enumerable.Range(0, 13).Select(k => { float t = k / 12f * Tau * .92f, r = .115f - .05f * k / 12f; return new Vector3(x + Sin(t) * r, high + .15f - Cos(t) * r, -.12f); })], .010f, 4), reach: 28);
                }
                _f.Box(Stuff.Iron, new(0, high + .30f, -.12f), new(w, .045f, .07f), "xX");
            }, solid: false);
            // A gilt strip roof keeps the rain off the wheels.
            _f.Quad(Stuff.Gilt, new(-half, high + .32f, .24f), new(half, high + .32f, .24f), new(half, high + .52f, -.42f), new(-half, high + .52f, -.42f), new(0, 1, .3f), band: Band.Sheet);
            _f.Quad(Stuff.Gilt, new(-half, high + .30f, .24f), new(half, high + .30f, .24f), new(half, high + .50f, -.42f), new(-half, high + .50f, -.42f), new(0, -1, -.3f), band: Band.Plain);
            _f.With(() => _f.Quad(Stuff.Openwork, new(-half, high + .20f, .245f), new(half, high + .20f, .245f), new(half, high + .33f, .245f), new(-half, high + .33f, .245f), Vector3.Back, band: Band.Fringe), solid: false, reach: 60);
            _f.Hull(new(-half, 0, -.1f), new(half, 0, -.1f), new(half, high, -.1f));
            _f.Hull(new(-half, 0, -.1f), new(half, high, -.1f), new(-half, high, -.1f));
        });
        int wheels = Math.Max(1, (int)((2 * half - .16f) / .345f));
        float pitch = (2 * half - .16f) / wheels;
        var row = new WheelRow(Kit, _root, place, [.. Enumerable.Range(0, wheels).Select(i => (i + .5f - wheels / 2f) * pitch)], (low + high) / 2, .12f, 1.12f);
        row.Turned = (at, speed) => Spun?.Invoke(at, speed);
        Wheels.Add(row);
        Racks.Add((place, (low + high) / 2, half));
        for (float x = -half + .1f; x < half - .05f; x += .165f) Light(place * new Vector3(x + Roll(-.01f, .01f), .535f, .14f));
        Lines.Add(new(LineKind.Ledge, [place * new Vector3(-half, high + .44f, -.1f), place * new Vector3(half, high + .44f, -.1f)], .3f));
    }

    /// <summary>The great gilt thunderbolt at the head of the stair, on its carved drum.</summary>
    private void VajraStone()
    {
        var at = V(HillPlan.Vajra);
        _taken.Add(Circle(at, 1.75f, 20));
        // It lies along the way from the stair to the stupa.
        _f.In(Forge.At(at.X, 0, at.Y, Atan2(Centre.X - at.X, Centre.Y - at.Y)), () =>
        {
            _f.Turn(Stuff.Hewn, Vector3.Zero, [new(1.72f, -.05f), new(1.72f, .16f), new(1.66f, .20f), new(1.5f, .20f), new(1.5f, .36f), new(1.3f, .44f), new(1.24f, .50f), new(1.24f, 1.02f), new(1.30f, 1.06f), new(1.36f, 1.16f), new(1.30f, 1.24f), new(1.05f, 1.27f), new(.02f, 1.27f)], 40, open: (_, y) => y < .3f ? .6f : 1);
            // A ring of lotus petals round the foot, and twelve animals in low relief round the drum.
            for (int i = 0; i < 28; i++)
                _f.In(Forge.At(0, .20f, 0, i * Tau / 28) * Forge.At(0, 0, 1.40f), () => _f.Turn(Stuff.Hewn, Vector3.Zero, [new(.15f, 0), new(.14f, .08f), new(.07f, .20f), new(.01f, .24f)], 6, -PI / 2, PI / 2));
            for (int i = 0; i < 12; i++)
                _f.In(Forge.At(0, .76f, 0, (i + .5f) * Tau / 12) * Forge.At(0, 0, 1.235f), () =>
                {
                    _f.Box(Stuff.Hewn, new(0, 0, .012f), new(.54f, .42f, .03f), "z");
                    _f.With(() => Beast(i), tint: new(.93f, .88f, .78f));
                });
            Thunderbolt();
        });
        Perches.Add((new(at.X, 2.05f, at.Y), Atan2(-Centre.X + at.X, -Centre.Y + at.Y)));
    }

    /// <summary>Single places to sit: where, and which way one looks from there.</summary>
    internal readonly List<(Vector3 At, float Yaw)> Perches = [];

    // An animal of the calendar in relief: a body, a head, legs and a tail, no two alike.
    private void Beast(int kind)
    {
        float fat = .055f + kind * 5 % 4 * .012f, neck = kind * 7 % 5 * .02f, ear = .02f + kind % 3 * .018f;
        void Lump(float x, float y, float rx, float ry) => _f.In(new(Basis.FromScale(new(rx, ry, .035f)), new(x, y, .03f)), () => _f.Ball(Stuff.Hewn, Vector3.Zero, 1, 0, 10));
        Lump(0, 0, .13f, fat);
        Lump(-.15f, .04f + neck, .055f, .045f);
        Lump(-.10f, .02f + neck * .5f, .05f, .05f);
        Lump(-.14f, .09f + neck, .014f, ear);
        Lump(.10f, .0f, .06f, fat + .01f);
        foreach (float x in new[] { -.09f, -.04f, .07f, .12f }) Lump(x, -.10f, .018f, .06f);
        Lump(.17f, .02f + ear, .02f, .06f);
    }

    private void Thunderbolt()
    {
        const float y = 1.72f;
        var round = new Basis(Vector3.Right, PI / 2);
        void Bead(float z, float r, float half) => _f.In(new(round, new(0, y, z)), () => _f.Ball(Stuff.Gilt, Vector3.Zero, r, half, 14, Band.Bead));
        _f.Box(Stuff.Hewn, new(0, 1.36f, 0), new(.46f, .22f, .52f), "y");
        Bead(0, .19f, .21f);
        foreach (int side in new[] { -1, 1 })
        {
            Bead(side * .25f, .13f, .06f);
            _f.In(new(new Basis(Vector3.Right, side * PI / 2), new(0, y, side * .26f)), () =>
                _f.Turn(Stuff.Gilt, Vector3.Zero, [new(.12f, 0), new(.30f, .10f), new(.36f, .17f), new(.30f, .20f), new(.10f, .17f)], 16, band: Band.Petal, tall: .6f));
            // Eight prongs bow out and meet again at the tip, round a straight ninth.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Tau / 8;
                var out_ = new Vector3(Sin(a), Cos(a), 0);
                _f.Tube(Stuff.Gilt, [.. new[] { (.40f, .13f), (.50f, .28f), (.64f, .335f), (.80f, .31f), (.93f, .20f), (1.02f, .09f), (1.08f, .05f) }.Select(p => new Vector3(0, y, side * p.Item1) + out_ * p.Item2)], .036f, 6, .024f, Band.Rope);
            }
            _f.Tube(Stuff.Gilt, [new(0, y, side * .40f), new(0, y, side * 1.05f)], .055f, 8, .045f, Band.Plain);
            Bead(side * 1.10f, .075f, .07f);
            _f.In(new(round * new Basis(Vector3.Up, 0), new(0, y, side * 1.18f)), () => _f.Ball(Stuff.Gilt, Vector3.Zero, .04f, .09f, 8, Band.Plain));
            _f.Box(Stuff.Hewn, new(0, 1.35f, side * .72f), new(.22f, .2f, .16f), "y");
        }
    }
}

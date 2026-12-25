using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>The two white towers, Hariti's temple, the element shrines, the monasteries and the votive stupas.</summary>
internal sealed partial class Grounds
{
    private void Towers()
    {
        Shikhara(18, -9.6f, 0);
        Shikhara(8.6f, 16, 0);
    }

    // Pratappur and Anantapur: a white tower, fluted and bowed, over a small porch on each side.
    private void Shikhara(float x, float z, float yaw)
    {
        Take(x, z, 6.4f, 6.4f, yaw);
        _f.In(Forge.At(x, 0, z, yaw), () =>
        {
            _f.Stone(Stuff.Hewn, new(0, -.05f, 0), new(6.4f, .35f, 6.4f));
            _f.Stone(Stuff.Hewn, new(0, .30f, 0), new(5.8f, .30f, 5.8f));
            _f.Stone(Stuff.Hewn, new(0, .60f, 0), new(5.2f, .30f, 5.2f), .05f);
            const float foot = .9f, body = 3.0f, top = 15.6f;
            // Its plan: a square with a flat rib in the middle of each side and stepped corners.
            Vector2[] eighth = [new(0, 1), new(.34f, 1), new(.34f, .93f), new(.62f, .93f), new(.62f, .84f), new(.84f, .84f)];
            var plan = new List<Vector2>();
            for (int q = 0; q < 4; q++)
            {
                float c = Cos(q * PI / 2), s = Sin(q * PI / 2);
                Vector2 T(Vector2 p) => new(p.X * c + p.Y * s, -p.X * s + p.Y * c);
                foreach (var p in eighth.Skip(1).Reverse()) plan.Add(T(new(-p.X, p.Y)));
                foreach (var p in eighth.Skip(1).SkipLast(1)) plan.Add(T(p));
            }
            Vector2[] At(float w) => [.. plan.Select(p => p * w)];
            // The room, with a red band, then the tower in twenty-two courses, drawn in faster and faster.
            _f.Walls(Stuff.Lime, At(1.72f), foot, foot + body, .6f);
            _f.With(() => _f.Walls(Stuff.Paint, At(1.80f), foot + body, foot + body + .16f), tint: Vermilion);
            _f.Sheet(Stuff.Lime, At(1.80f), foot + body + .16f);
            const int courses = 22;
            float W(float t) => 1.70f - .92f * Pow(t, 1.75f) - .10f * t;
            for (int i = 0; i < courses; i++)
            {
                float t0 = (float)i / courses, t1 = (i + 1f) / courses, y0 = Mathf.Lerp(foot + body + .16f, top, t0), y1 = Mathf.Lerp(foot + body + .16f, top, t1);
                Vector2[] a = At(W(t0)), b = At(W(t1));
                for (int k = 0; k < a.Length; k++)
                {
                    int n = (k + 1) % a.Length;
                    Vector2 e = (a[n] - a[k]).Normalized(), nrm = new(-e.Y, e.X);
                    if (nrm.Dot(a[k] + a[n]) < 0) nrm = -nrm;
                    float cut = (y1 - y0) * .88f;
                    Vector2 a1 = a[k].Lerp(b[k], .88f), b1 = a[n].Lerp(b[n], .88f);
                    _f.Quad(Stuff.Lime, new(a[k].X, y0, a[k].Y), new(a[n].X, y0, a[n].Y), new(b1.X, y0 + cut, b1.Y), new(a1.X, y0 + cut, a1.Y), new(nrm.X, 0, nrm.Y), .86f);
                    // A groove runs round between the courses.
                    _f.With(() => _f.Quad(Stuff.Lime, new(a1.X * .965f, y0 + cut, a1.Y * .965f), new(b1.X * .965f, y0 + cut, b1.Y * .965f), new(b[n].X * .965f, y1, b[n].Y * .965f), new(b[k].X * .965f, y1, b[k].Y * .965f), new(nrm.X, 0, nrm.Y)), solid: false, tint: new(.78f, .75f, .70f, .35f));
                }
            }
            _f.With(() => _f.Walls(Stuff.Paint, At(W(1) * 1.16f), top, top + .20f), tint: Vermilion);
            _f.Sheet(Stuff.Lime, At(W(1) * 1.16f), top + .20f);
            _f.Turn(Stuff.Lime, new(0, top + .20f, 0), [new(.52f, 0), new(.50f, .20f), new(.74f, .30f), new(.80f, .44f), new(.74f, .58f), new(.44f, .68f)], 24);
            _f.Turn(Stuff.Gilt, new(0, top + .88f, 0), [new(.46f, 0), new(.50f, .10f), new(.30f, .22f), new(.26f, .30f), new(.42f, .52f), new(.44f, .72f), new(.18f, .95f), new(.24f, 1.08f), new(.22f, 1.22f), new(.08f, 1.45f), new(.005f, 2.0f)], 18, band: Band.Plain, tall: 5);
            for (int q = 0; q < 4; q++) _f.In(new(new Basis(Vector3.Up, q * PI / 2), Vector3.Zero), () => Porch(foot, 1.72f));
        });
    }

    // A small porch: two pillars, a red tiled roof, a dark door with a gilt arch, and small lions.
    private void Porch(float foot, float wall)
    {
        float front = wall + .82f;
        foreach (int side in new[] { -1, 1 })
        {
            _f.Stone(Stuff.Hewn, new(side * .62f, foot, front - .16f), new(.26f, .22f, .26f));
            _f.Turn(Stuff.Lime, new(side * .62f, foot + .22f, front - .16f), [new(.095f, 0), new(.10f, .8f), new(.08f, 1.5f), new(.12f, 1.55f), new(.13f, 1.66f)], 10);
        }
        _f.With(() => _f.Box(Stuff.Wood, new(0, foot + .95f, wall - .02f), new(.92f, 1.8f, .10f), "z"), tint: new(.32f, .24f, .2f, .4f));
        _f.With(() => { foreach (int side in new[] { -1, 1 }) _f.Box(Stuff.Paint, new(side * .55f, foot + .98f, wall + .03f), new(.16f, 1.95f, .12f), "z"); _f.Box(Stuff.Paint, new(0, foot + 1.96f, wall + .03f), new(1.3f, .16f, .14f), "z"); }, tint: Vermilion);
        _f.Box(Stuff.Wood, new(0, foot + 1.98f, front - .16f), new(1.56f, .16f, .18f));
        foreach (int side in new[] { -1, 1 }) _f.Box(Stuff.Wood, new(side * .62f, foot + 2.0f, (wall + front) / 2 - .1f), new(.12f, .14f, front - wall));
        _f.Quad(Stuff.Tile, new(-.98f, foot + 1.98f, front + .20f), new(.98f, foot + 1.98f, front + .20f), new(.80f, foot + 2.62f, wall - .06f), new(-.80f, foot + 2.62f, wall - .06f), new(0, 1, 1));
        _f.With(() => _f.Quad(Stuff.Wood, new(-.98f, foot + 1.93f, front + .20f), new(.98f, foot + 1.93f, front + .20f), new(.80f, foot + 2.56f, wall - .06f), new(-.80f, foot + 2.56f, wall - .06f), new(0, -1, -1)), tint: new(.7f, .6f, .5f, .4f));
        _f.With(() => _f.Quad(Stuff.Paint, new(-.98f, foot + 1.90f, front + .205f), new(.98f, foot + 1.90f, front + .205f), new(.98f, foot + 2.0f, front + .205f), new(-.98f, foot + 2.0f, front + .205f), Vector3.Back), tint: Vermilion);
        foreach (int side in new[] { -1, 1 })
            _f.Quad(Stuff.Lime, new(side * .80f, foot + 1.96f, wall), new(side * .97f, foot + 1.96f, front + .19f), new(side * .80f, foot + 2.60f, wall - .04f), new(side * .80f, foot + 2.60f, wall - .05f), new(side, 0, 0));
    }

    private void Temples()
    {
        Hariti();
        Element(3.4f, 21.6f, 6.2f, 3.6f, 0);
        Element(-22.6f, 17.2f, 4.2f, 3.2f, .35f);
        Element(-34, -46.5f, 4.4f, 3.6f, -.3f);
        Monastery(-8.4f, 20.6f, 7.6f, 5.2f, 0, 5.6f, Vermilion, 3);
        Monastery(31, -32, 13, 12, .45f, 6.4f, new("c9502c"), 5);
        Monastery(-31, -3.5f, 9, 6.4f, PI / 2, 6.2f, new("b9482a"), 4);
        Monastery(-3, -83, 13, 12, 0, 5.4f, new("a8402a"), 4);
        Monastery(-35.8f, 9.4f, 14, 7, 2.2f, 5.8f, new("8e2f22"), 5);
        Hall(30.7f, -8.2f, 8.6f, 5.2f, -.27f);
        Chapel(21.6f, -17, 5.4f, 4.4f, -.3f);
        Chapel(13.6f, -17.6f, 4.2f, 3.6f, -.25f);
        Standing(-46, -26.5f);
        Chorten(-15.6f, -24.6f, 2.35f);
        Chorten(-23.4f, -37, 2.0f);
        Chorten(-27.5f, -30, 1.5f);
    }

    // Hariti, who keeps children from sickness: two gilt roofs over a brick sanctum, always busy.
    private void Hariti()
    {
        const float x = -19.6f, z = -17.2f, yaw = .86f;
        Take(x, z, 6.2f, 6.2f, yaw);
        _f.In(Forge.At(x, 0, z, yaw), () =>
        {
            _f.Stone(Stuff.Hewn, new(0, -.05f, 0), new(6.2f, .30f, 6.2f));
            _f.Stone(Stuff.Hewn, new(0, .25f, 0), new(5.5f, .28f, 5.5f));
            const float foot = .53f, wall = 1.45f, high = 2.75f;
            _f.Box(Stuff.Brick, new(0, foot + high / 2, 0), new(wall * 2, high, wall * 2), "yY", .65f);
            for (int q = 0; q < 4; q++)
                _f.In(new(new Basis(Vector3.Up, q * PI / 2), Vector3.Zero), () =>
                {
                    // A door with a gilt frame in each side; behind the front one a red cloth hides the goddess.
                    _f.Box(Stuff.Gilt, new(0, foot + 1.05f, wall + .04f), new(1.50f, 2.1f, .12f), "z", .7f, Band.Sheet);
                    _f.With(() => _f.Box(Stuff.Cloth, new(0, foot + .92f, wall + .09f), new(.86f, 1.66f, .05f), "z"), tint: q == 0 ? new Color(.62f, .10f, .08f, .6f) : new Color(.22f, .12f, .09f, .35f));
                    _f.In(new(Basis.FromEuler(new(.24f, 0, 0)), new(0, foot + 2.02f, wall + .16f)), () =>
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            float a = PI * i / 12, b = PI * (i + 1) / 12;
                            Vector3 A(float t, float r) => new(Cos(t) * r, Sin(t) * r * .92f, 0);
                            _f.Quad(Stuff.Gilt, A(a, 0), A(b, 0), A(b, .55f), A(a, .55f), Vector3.Back, band: Band.Petal);
                            _f.Quad(Stuff.Gilt, A(a, .54f) + Vector3.Back * .03f, A(b, .54f) + Vector3.Back * .03f, A(b, .78f), A(a, .78f), Vector3.Back, band: Band.Bead);
                        }
                    });
                    // Pillars and a carved beam carry the lower roof; struts lean out under it.
                    foreach (float u in new[] { -2.2f, -.78f, .78f })
                    {
                        _f.Stone(Stuff.Hewn, new(u, foot, 2.2f), new(.30f, .16f, .30f));
                        _f.With(() => { _f.Box(Stuff.Wood, new(u, foot + 1.2f, 2.2f), new(.19f, 2.1f, .19f), "yY"); _f.Box(Stuff.Wood, new(u, foot + 2.30f, 2.2f), new(.72f, .16f, .20f)); }, tint: new(.8f, .6f, .5f));
                    }
                    _f.With(() => _f.Box(Stuff.Wood, new(0, foot + 2.47f, 2.2f), new(4.7f, .2f, .2f)), tint: new(.85f, .5f, .4f));
                    for (int i = -2; i <= 2; i++)
                    {
                        _f.With(() => _f.Beam(Stuff.Wood, new(i * .62f, foot + 3.42f, 1.02f), new(i * .72f, foot + 4.24f, 1.72f), .09f, .13f), tint: new(.9f, .55f, .38f));
                    }
                    // Prayer wheels are set in the railing round it.
                    _f.With(() => { foreach (float y in new[] { .34f, .98f }) _f.Box(Stuff.Iron, new(q == 0 ? -1.5f : 0, foot + y, 2.62f), new(q == 0 ? 2.1f : 5.2f, .05f, .05f)); }, solid: false);
                });
            Fringed(new(0, foot + 2.62f, 0), 3.35f, 1.35f, 1.25f, .22f);
            _f.With(() => _f.Box(Stuff.Wood, new(0, foot + high + .85f, 0), new(2.3f, 1.4f, 2.3f), "yY"), tint: new(.8f, .45f, .36f));
            Fringed(new(0, foot + 4.15f, 0), 2.15f, .16f, 1.55f, .20f);
            Pinnacle(new(0, foot + 5.68f, 0), 1.25f);
            foreach (var (a, b) in new[] { (-.42f, 0f), (.42f, 0f), (0f, -.42f), (0f, .42f) }) Pinnacle(new(a, foot + 5.36f, b), .62f);
            // The long gilt banner by which a god comes down.
            _f.With(() =>
            {
                Vector3 last = new(.0f, foot + 5.2f, .42f);
                for (int i = 1; i <= 16; i++)
                {
                    float t = i / 16f;
                    Vector3 next = new(0, foot + 5.2f - t * 3.25f, .42f + 3.05f * Pow(t, .62f) + .03f * Sin(t * 14));
                    _f.Quad(Stuff.Gilt, last + Vector3.Left * .11f, last + Vector3.Right * .11f, next + Vector3.Right * .11f, next + Vector3.Left * .11f, new(0, .4f, 1), band: Band.Bead);
                    last = next;
                }
            }, solid: false);
        });
        var place = Forge.At(x, .53f, z, yaw);
        _fires.Rack(Forge.At(x, 0, z, yaw) * Forge.At(2.1f, 0, 4.1f, PI));
        for (int i = 0; i < 9; i++) Light(place * new Vector3(-1.9f + i * .16f, .01f, 2.45f));
        _fires.Glow(place * new Vector3(0, 1.7f, 2.4f), 6, 1);
        Offerings.Add(place * new Vector3(.45f, .01f, 2.45f));
        Offerings.Add(place * new Vector3(-.4f, .01f, 2.5f));
    }

    // A gilt roof with a red cloth fringe under its eaves.
    private void Fringed(Vector3 at, float half, float top, float high, float lift)
    {
        Roof(at, half, half, top, top, high, lift, Stuff.Gilt, .10f);
        const int folds = 64;
        for (int q = 0; q < 4; q++)
        {
            var turn = new Basis(Vector3.Up, q * PI / 2);
            _f.With(() =>
            {
                for (int i = 0; i < folds; i++)
                {
                    Vector3 P(int k, float down)
                    {
                        float s = 2f * k / folds - 1;
                        return at + turn * new Vector3(s * half * .985f, -.10f - down * (.22f + .03f * (k % 4 == 0 ? 1 : 0)) + lift * Pow(Abs(s), 5), half * .985f + (k % 2 == 0 ? .02f : -.02f));
                    }
                    _f.Quad(Stuff.Cloth, P(i, 1), P(i + 1, 1), P(i + 1, 0), P(i, 0), turn * Vector3.Back);
                }
            }, solid: false, tint: new("b02a22"));
            for (int i = -4; i <= 4; i++)
                _f.With(() => Bell(at + turn * new Vector3(i * half * .235f, -.10f + lift * Pow(Abs(i / 4.25f), 5), half * 1.0f), .055f), solid: false, reach: 45);
        }
    }

    // The shrines of earth, air, fire and water have no image: a low walled stone under the open sky.
    private void Element(float x, float z, float wide, float deep, float yaw)
    {
        Take(x, z, wide, deep, yaw);
        _f.In(Forge.At(x, 0, z, yaw), () =>
        {
            _f.Stone(Stuff.Hewn, new(0, -.05f, 0), new(wide, .30f, deep));
            float h = 1.15f;
            foreach (var (cx, cz, w, d) in new[] { (0f, -deep / 2 + .22f, wide - .1f, .34f), (-wide / 2 + .22f, 0f, .34f, deep - .1f), (wide / 2 - .22f, 0f, .34f, deep - .1f), (-wide / 4 - .28f, deep / 2 - .22f, wide / 2 - .7f, .34f), (wide / 4 + .28f, deep / 2 - .22f, wide / 2 - .7f, .34f) })
            {
                _f.Box(Stuff.Brick, new(cx, .25f + h / 2, cz), new(w, h, d), "yY", .6f);
                _f.Stone(Stuff.Hewn, new(cx, .25f + h, cz), new(w + .10f, .10f, d + .10f));
            }
            foreach (int s in new[] { -1, 1 })
            {
                _f.Stone(Stuff.Hewn, new(s * .62f, .25f, deep / 2 - .22f), new(.36f, 1.9f, .40f));
                Pinnacle(new(s * .62f, 2.15f, deep / 2 - .22f), .4f);
            }
            _f.Stone(Stuff.Hewn, new(0, 1.95f, deep / 2 - .22f), new(1.7f, .22f, .44f));
            _f.With(() => { _f.Stone(Stuff.Hewn, new(0, .25f, -.2f), new(1.0f, .34f, .9f), .08f); _f.Ball(Stuff.Hewn, new(0, .62f, -.2f), .28f, .22f, 12); }, tint: new(.72f, .42f, .34f));
        });
        Light(Forge.At(x, 0, z, yaw) * new Vector3(.2f, .6f, .35f));
        Offerings.Add(Forge.At(x, 0, z, yaw) * new Vector3(-.2f, .6f, .1f));
    }

    // A monastery's hall: white walls battered a little, rows of dark windows, a maroon band under a flat roof with gilt on it.
    private void Monastery(float x, float z, float wide, float deep, float yaw, float high, Color band, int bays)
    {
        Take(x, z, wide + .6f, deep + .6f, yaw);
        _f.In(Forge.At(x, 0, z, yaw), () =>
        {
            float w = wide / 2, d = deep / 2;
            _f.Stone(Stuff.Hewn, new(0, -.05f, 0), new(wide + .5f, .5f, deep + .5f));
            Vector2[] plan = [new(-w, -d), new(w, -d), new(w, d), new(-w, d)];
            _f.Walls(Stuff.Lime, plan, .45f, high, .62f, lean: .03f);
            float k = .97f;
            foreach (var (y, h, out_, tint) in new[] { (high, .62f, .06f, band), (high + .62f, .12f, .20f, new Color("e9dfc8")), (high + .74f, .16f, .12f, band.Darkened(.25f)), (high + .90f, .08f, .22f, new Color("d8cdb4")) })
                _f.With(() => _f.Box(Stuff.Paint, new(0, y + h / 2, 0), new(wide * k + out_ * 2, h, deep * k + out_ * 2), "y"), tint: tint);
            _f.With(() => _f.Box(Stuff.Hewn, new(0, high + 1.0f, 0), new(wide * k - .3f, .06f, deep * k - .3f), "y"), tint: new(.85f, .55f, .42f));
            for (int q = 0; q < 4; q++)
            {
                (float half, float out_) = q % 2 == 0 ? (w, d) : (d, w);
                int n = q % 2 == 0 ? bays : Math.Max(2, (int)(bays * deep / wide));
                _f.In(new(new Basis(Vector3.Up, q * PI / 2), Vector3.Zero), () =>
                {
                    for (int storey = 0; storey < 2; storey++)
                        for (int i = 0; i < n; i++)
                        {
                            float u = ((i + .5f) / n * 2 - 1) * (half - .5f), y = storey == 0 ? 1.35f : high * .5f + .75f;
                            if (q == 0 && storey == 0 && Abs(u) < .9f) continue;
                            Window(new(u, y, out_ * Mathf.Lerp(1, k, y / high)), .95f, 1.35f, band);
                        }
                    if (q == 0) Door(new(0, .45f, out_), band);
                });
            }
            // The wheel of the teaching between two deer, and a victory banner on each corner.
            _f.With(() =>
            {
                var at = new Vector3(0, high + 1.02f, d * k);
                _f.Box(Stuff.Gilt, at + Vector3.Up * .08f, new(1.9f, .16f, .34f), "y", band: Band.Petal);
                _f.Tube(Stuff.Gilt, [.. Enumerable.Range(0, 21).Select(i => at + new Vector3(Sin(i * Tau / 20) * .42f, .68f + Cos(i * Tau / 20) * .42f, 0))], .05f, 6, band: Band.Plain);
                for (int i = 0; i < 4; i++) _f.Beam(Stuff.Gilt, at + new Vector3(Sin(i * PI / 4) * .42f, .68f + Cos(i * PI / 4) * .42f, 0), at + new Vector3(-Sin(i * PI / 4) * .42f, .68f - Cos(i * PI / 4) * .42f, 0), .04f, .04f, Band.Plain);
                foreach (int s in new[] { -1, 1 })
                {
                    _f.In(new(Basis.FromScale(new(.20f, .13f, .11f)), at + new Vector3(s * .72f, .28f, 0)), () => _f.Ball(Stuff.Gilt, Vector3.Zero, 1, 0, 10, Band.Plain));
                    _f.Tube(Stuff.Gilt, [at + new Vector3(s * .60f, .32f, 0), at + new Vector3(s * .54f, .52f, 0), at + new Vector3(s * .45f, .56f, 0)], .045f, 6, .025f, Band.Plain);
                }
                foreach (int sx in new[] { -1, 1 })
                    foreach (int sz in new[] { -1, 1 })
                        _f.Turn(Stuff.Gilt, new(sx * (w * k - .3f), high + 1.0f, sz * (d * k - .3f)), [new(.20f, 0), new(.22f, .12f), new(.19f, .16f), new(.24f, .5f), new(.19f, .54f), new(.24f, .88f), new(.17f, .94f), new(.08f, 1.05f), new(.004f, 1.35f)], 14, band: Band.Petal, tall: 1.6f);
            }, solid: false);
        });
    }

    private void Window(Vector3 at, float wide, float high, Color frame)
    {
        _f.In(new(Basis.Identity, at), () =>
        {
            _f.With(() =>
            {
                _f.Box(Stuff.Paint, new(0, 0, -.02f), new(wide + .30f, high + .30f, .10f), "z");
            }, tint: new(.10f, .085f, .08f));
            _f.With(() =>
            {
                _f.Box(Stuff.Wood, new(0, 0, .035f), new(wide, high, .03f), "z");
            }, solid: false, tint: new(.16f, .17f, .2f, .5f));
            _f.With(() =>
            {
                foreach (float u in new[] { -.5f, 0, .5f }) _f.Box(Stuff.Paint, new(u * wide, 0, .07f), new(.07f, high + .06f, .07f), "z");
                foreach (float v in new[] { -.5f, .12f, .5f }) _f.Box(Stuff.Paint, new(0, v * high, .072f), new(wide + .07f, .07f, .07f), "z");
            }, solid: false, tint: frame.Lightened(.08f), reach: 60);
            _f.With(() => _f.Box(Stuff.Paint, new(0, high / 2 + .24f, .14f), new(wide + .52f, .12f, .36f)), tint: frame);
            _f.Box(Stuff.Hewn, new(0, -high / 2 - .20f, .09f), new(wide + .44f, .09f, .28f), "z");
        });
    }

    private void Door(Vector3 at, Color frame)
    {
        _f.In(new(Basis.Identity, at), () =>
        {
            _f.Stone(Stuff.Hewn, new(0, -.5f, .62f), new(2.6f, .25f, 1.0f));
            _f.Stone(Stuff.Hewn, new(0, -.25f, .42f), new(2.2f, .25f, .6f));
            _f.With(() => _f.Box(Stuff.Wood, new(0, 1.1f, .02f), new(1.35f, 2.2f, .10f), "z"), tint: new(.62f, .26f, .2f, .6f));
            _f.With(() => { foreach (int s in new[] { -1, 1 }) _f.Box(Stuff.Paint, new(s * .78f, 1.15f, .06f), new(.22f, 2.3f, .22f), "z"); _f.Box(Stuff.Paint, new(0, 2.38f, .08f), new(1.95f, .26f, .28f), "z"); }, tint: frame);
            _f.Box(Stuff.Gilt, new(0, 2.60f, .16f), new(2.25f, .16f, .46f), "z", band: Band.Lace);
            _f.With(() => { foreach (int s in new[] { -1, 1 }) _f.Turn(Stuff.Gilt, new(s * .30f, 1.1f, .08f), [new(.10f, -.02f), new(.02f, .03f)], 10, band: Band.Bead); }, solid: false);
        });
    }

    // The hall where hymns are sung in the evening: open in front, tin roof, red pillars.
    private void Hall(float x, float z, float wide, float deep, float yaw)
    {
        Take(x, z, wide, deep, yaw);
        _f.In(Forge.At(x, 0, z, yaw - PI / 2), () =>
        {
            // Local z looks to the stupa.
            (float w, float d) = (deep / 2, wide / 2);
            (w, d) = (d, w);
            _f.Stone(Stuff.Hewn, new(0, -.05f, 0), new(2 * w, .5f, 2 * d));
            _f.Box(Stuff.Brick, new(0, 1.95f, -d + .16f), new(2 * w - .1f, 3.0f, .24f), "yY", .7f);
            foreach (int s in new[] { -1, 1 }) _f.Box(Stuff.Brick, new(s * (w - .16f), 1.95f, 0), new(.24f, 3.0f, 2 * d - .2f), "yY", .7f);
            for (int i = 0; i < 5; i++)
                _f.With(() => { _f.Box(Stuff.Wood, new((i / 2f - 1) * (w - .3f), 1.85f, d - .3f), new(.17f, 2.8f, .17f), "yY"); _f.Box(Stuff.Wood, new((i / 2f - 1) * (w - .3f), 3.1f, d - .3f), new(.7f, .16f, .16f)); }, tint: new(1.25f, .45f, .34f));
            _f.With(() => _f.Box(Stuff.Wood, new(0, 3.28f, d - .3f), new(2 * w - .3f, .22f, .2f)), tint: new(1.1f, .42f, .32f));
            _f.With(() => _f.Box(Stuff.Cloth, new(0, .47f, -.1f), new(2 * w - 1, .03f, 2 * d - 1), "y"), tint: new("7a2a22"));
            Roof(new(0, 3.42f, 0), w + .55f, d + .55f, w * .62f, .06f, 1.45f, .1f, Stuff.Tile);
            foreach (float u in new[] { -.5f, 0, .5f }) Pinnacle(new(u * w, 4.86f, 0), .6f);
        });
    }

    // A brick chapel with a tiled roof.
    private void Chapel(float x, float z, float wide, float deep, float yaw)
    {
        Take(x, z, wide, deep, yaw);
        _f.In(Forge.At(x, 0, z, yaw + PI), () =>
        {
            float w = wide / 2 - .35f, d = deep / 2 - .35f;
            _f.Stone(Stuff.Hewn, new(0, -.05f, 0), new(wide, .42f, deep));
            _f.Box(Stuff.Brick, new(0, 1.75f, 0), new(2 * w, 2.8f, 2 * d), "yY", .65f);
            for (int q = 0; q < 4; q++)
                _f.In(new(new Basis(Vector3.Up, q * PI / 2), Vector3.Zero), () =>
                {
                    float o = q % 2 == 0 ? d : w;
                    if (q == 0) Door(new(0, .37f, o), new("7a3524"));
                    else if (q != 2) Window(new(0, 1.7f, o), .8f, 1.0f, new("6a3a26"));
                });
            Roof(new(0, 3.02f, 0), w + .75f, d + .75f, w * .35f, .08f, 1.55f, .18f, Stuff.Tile);
            Pinnacle(new(0, 4.55f, 0), .85f);
        });
    }

    // The standing Buddha of the west court, in a white frame, seen from the front only.
    private void Standing(float x, float z)
    {
        Take(x, z, 3, 3, PI / 2);
        _f.In(Forge.At(x, 0, z, PI / 2), () =>
        {
            _f.Stone(Stuff.Hewn, new(0, -.05f, 0), new(3, .6f, 3));
            foreach (int s in new[] { -1, 1 }) _f.Box(Stuff.Lime, new(s * 1.05f, 2.15f, -.1f), new(.42f, 3.2f, 1.9f), "y", .7f);
            _f.Box(Stuff.Lime, new(0, 2.15f, -.95f), new(1.8f, 3.2f, .3f), "y", .7f);
            _f.Box(Stuff.Lime, new(0, 3.95f, -.05f), new(2.9f, .45f, 2.2f));
            Roof(new(0, 4.17f, -.05f), 1.6f, 1.3f, .2f, .15f, .8f, .1f, Stuff.Gilt);
            Pinnacle(new(0, 4.95f, -.05f), .8f);
            Robed(new(0, .55f, -.35f));
        });
        Offerings.Add(Forge.At(x, 0, z, PI / 2) * new Vector3(.3f, .56f, .7f));
    }

    // Black stone polished by hands: a robe falling in folds from both shoulders.
    private void Robed(Vector3 at) => _f.With(() => _f.In(new(Basis.Identity, at), () =>
    {
        _f.Turn(Stuff.Hewn, Vector3.Zero, [new(.42f, 0), new(.46f, .10f), new(.34f, .18f)], 20);
        _f.In(new(Basis.FromScale(new(1, 1, .62f)), new(0, .16f, 0)), () => _f.Turn(Stuff.Hewn, Vector3.Zero, [new(.24f, 0), new(.27f, .3f), new(.25f, .8f), new(.27f, 1.1f), new(.31f, 1.38f), new(.24f, 1.52f), new(.09f, 1.58f), new(.08f, 1.66f)], 20));
        _f.Ball(Stuff.Hewn, new(0, 1.99f, .01f), .125f, .165f, 14);
        _f.Ball(Stuff.Hewn, new(0, 2.17f, 0), .06f, .06f, 8);
        foreach (int s in new[] { -1, 1 }) _f.Tube(Stuff.Hewn, [new(s * .28f, 1.56f, 0), new(s * .35f, 1.2f, .02f), new(s * .33f, .95f, .12f)], .075f, 8, .05f);
    }), tint: new(.30f, .30f, .32f));

    // A white stupa of the Tibetan kind.
    private void Chorten(float x, float z, float half, float y0 = 0)
    {
        Take(x, z, half * 2 + .3f, half * 2 + .3f);
        _f.In(new(Basis.FromScale(Vector3.One * half / 2), new(x, y0, z)), () =>
        {
            foreach (var (y, h, w) in new[] { (-.05f, .5f, 4.0f), (.45f, .28f, 3.5f), (.73f, .95f, 3.0f), (1.68f, .16f, 3.35f), (1.84f, .14f, 3.6f), (1.98f, .26f, 3.0f), (2.24f, .26f, 2.6f), (2.50f, .26f, 2.2f) }) _f.Stone(Stuff.Lime, new(0, y, 0), new(w, h, w), .04f, .7f);
            _f.Turn(Stuff.Lime, new(0, 2.76f, 0), [new(.86f, 0), new(1.02f, .5f), new(1.12f, .95f), new(1.0f, 1.25f), new(.62f, 1.46f), new(.3f, 1.52f)], 28);
            _f.Stone(Stuff.Lime, new(0, 4.24f, 0), new(.72f, .42f, .72f));
            _f.Box(Stuff.Gilt, new(0, 4.72f, 0), new(.9f, .12f, .9f), band: Band.Bead);
            for (int i = 0; i < 13; i++) _f.Turn(Stuff.Gilt, new(0, 4.78f + i * .125f, 0), [new(.34f - i * .018f, 0), new(.37f - i * .018f, .05f), new(.30f - i * .018f, .11f)], 14, band: Band.Plain, tall: .3f);
            _f.Turn(Stuff.Gilt, new(0, 6.4f, 0), [new(.10f, 0), new(.36f, .02f), new(.38f, .10f), new(.12f, .2f), new(.17f, .34f), new(.06f, .5f), new(.004f, .85f)], 16, band: Band.Plain, tall: 2);
        });
    }

    // Dozens of small stone stupas stand between the great one and Hariti, given by families over fifteen centuries.
    private void Votives()
    {
        var kinds = new[] { _f.Once(() => Votive(0)), _f.Once(() => Votive(1)), _f.Once(() => Votive(2)) };
        var spots = new List<Transform3D>[] { [], [], [] };
        void Put(float x, float z, float size, int kind, float yaw)
        {
            float half = .62f * size;
            var p = new Vector2(x, z);
            if (p.DistanceTo(Centre) < HillPlan.KoraOuter + .3f + half || HillPlan.Outside(HillPlan.Platform, N(p)) > -1.6f - half) return;
            if (_taken.Exists(t => HillPlan.Outside([.. t.Select(N)], N(p)) < half + .45f)) return;
            Take(x, z, half * 2, half * 2, yaw);
            spots[kind].Add(new(new Basis(Vector3.Up, yaw) * Basis.FromScale(Vector3.One * size), new(x, 0, z)));
            _f.In(Forge.At(x, 0, z, yaw), () =>
            {
                // Its solid shape: what a hand or a monkey can hold.
                Block(new(0, 0, 0), new(1.24f * size, .62f * size, 1.24f * size));
                Block(new(0, .62f * size, 0), new(.84f * size, (kind == 2 ? 1.05f : .55f) * size, .84f * size));
                Block(new(0, (kind == 2 ? 1.67f : 1.17f) * size, 0), new(.40f * size, .42f * size, .40f * size));
            });
            Perches.Add((new(x, (kind == 2 ? 2.09f : 1.59f) * size, z), Roll(0, Tau)));
        }
        // Rows, as they stand: close together on the west and the north-west, a few by the towers.
        for (int row = 0; row < 5; row++)
            for (int i = 0; i < 9; i++) Put(-20.2f - row * 2.15f + Roll(-.25f, .25f), -11.2f + i * 2.05f + Roll(-.3f, .3f), Roll(.72f, 1.25f), _dice.Next(3), PI / 2 * _dice.Next(4) + Roll(-.06f, .06f));
        for (int row = 0; row < 4; row++)
            for (int i = 0; i < 9; i++) Put(-13 + i * 2.35f + Roll(-.3f, .3f), -23.6f - row * 2.3f + Roll(-.25f, .25f), Roll(.75f, 1.35f), _dice.Next(3), Roll(-.06f, .06f));
        foreach (var (x, z) in new[] { (13.4f, 9.6f), (15.2f, 11.4f), (12.2f, 21.6f), (14.6f, 20.4f), (15.4f, -4.4f), (22.6f, -5.2f), (-2.4f, 27.2f), (-14.6f, 17.4f), (-16.4f, 19.6f), (20.6f, 12.4f) }) Put(x, z, Roll(.8f, 1.2f), _dice.Next(3), Roll(-.1f, .1f));
        for (int i = 0; i < 3; i++) _f.Many(kinds[i], spots[i]);
    }

    /// <summary>A solid block no one sees.</summary>
    private void Block(Vector3 foot, Vector3 size)
    {
        float x = size.X / 2, z = size.Z / 2;
        Vector3 P(int i, int j, int k) => foot + new Vector3(i * x, j * size.Y, k * z);
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { _f.Hull(a, b, c); _f.Hull(a, c, d); }
        Face(P(-1, 0, 1), P(1, 0, 1), P(1, 1, 1), P(-1, 1, 1));
        Face(P(-1, 0, -1), P(1, 0, -1), P(1, 1, -1), P(-1, 1, -1));
        Face(P(-1, 0, -1), P(-1, 0, 1), P(-1, 1, 1), P(-1, 1, -1));
        Face(P(1, 0, -1), P(1, 0, 1), P(1, 1, 1), P(1, 1, -1));
        Face(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1));
    }

    private void Votive(int kind)
    {
        _f.Tint = new(.62f, .60f, .59f);
        void Tier(float y, float h, float w) => _f.Stone(Stuff.Hewn, new(0, y, 0), new(w, h, w), .018f, .75f);
        Tier(-.03f, .17f, 1.24f);
        Tier(.14f, .12f, 1.10f);
        Tier(.26f, .06f, 1.16f);
        Tier(.32f, .24f, .98f);
        Tier(.56f, .06f, 1.08f);
        float y = .62f;
        if (kind == 2)
        {
            Tier(y, .10f, .84f);
            Tier(y + .10f, .38f, .70f);
            Tier(y + .48f, .07f, .86f);
            y += .5f;
        }
        Tier(y, .09f, .80f);
        // A niche on each side, a small Buddha sitting in it.
        Tier(y + .09f, .36f, .56f);
        for (int q = 0; q < 4; q++)
            _f.In(new(new Basis(Vector3.Up, q * PI / 2), new(0, y + .09f, 0)), () =>
            {
                foreach (int s in new[] { -1, 1 }) _f.Box(Stuff.Hewn, new(s * .155f, .15f, .30f), new(.05f, .30f, .06f), "zy");
                _f.Turn(Stuff.Hewn, new(0, .27f, .275f), [new(.02f, .10f), new(.18f, .06f), new(.20f, .02f)], 3);
                _f.With(() => _f.Quad(Stuff.Hewn, new(-.13f, .02f, .285f), new(.13f, .02f, .285f), new(.13f, .30f, .285f), new(-.13f, .30f, .285f), Vector3.Back), tint: new(.30f, .28f, .27f, .3f));
                _f.In(new(Basis.FromScale(Vector3.One * .23f), new(0, .02f, .30f)), () =>
                {
                    _f.In(new(Basis.FromScale(new(1, .4f, .6f)), new(0, .16f, .05f)), () => _f.Ball(Stuff.Hewn, Vector3.Zero, .42f, 0, 8));
                    _f.Turn(Stuff.Hewn, new(0, .2f, 0), [new(.2f, 0), new(.27f, .4f), new(.1f, .55f), new(.08f, .6f)], 8);
                    _f.Ball(Stuff.Hewn, new(0, .93f, 0), .13f, .16f, 8);
                });
            });
        Tier(y + .45f, .05f, .68f);
        y += .5f;
        if (kind == 1)
        {
            _f.Turn(Stuff.Hewn, new(0, y, 0), [new(.33f, 0), new(.35f, .10f), new(.31f, .24f), new(.18f, .33f), new(.10f, .35f)], 16);
            y += .33f;
        }
        else
        {
            _f.Turn(Stuff.Hewn, new(0, y, 0), [new(.36f, 0), new(.35f, .05f), new(.29f, .07f), new(.30f, .16f), new(.25f, .27f), new(.10f, .33f)], 16);
            y += .31f;
        }
        Tier(y, .13f, .20f);
        Tier(y + .13f, .03f, .27f);
        for (int i = 0; i < 9; i++) _f.Turn(Stuff.Hewn, new(0, y + .16f + i * .032f, 0), [new(.105f - i * .009f, 0), new(.11f - i * .009f, .016f), new(.092f - i * .009f, .030f)], 10);
        _f.Turn(Stuff.Hewn, new(0, y + .44f, 0), [new(.03f, 0), new(.055f, .03f), new(.02f, .08f), new(.004f, .13f)], 8);
    }
}

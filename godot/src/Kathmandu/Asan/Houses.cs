using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal enum Style { Newar, Lime, Modern }

/// <summary>The square's houses: Newar brick with carved windows and tiled eaves, lime-washed
/// houses of the Rana years and the concrete storeys that now stand between them.</summary>
internal sealed partial class Tole
{
    private static readonly Color Sal = new("4a2a1c"), Old = new("2f1d15"), Fresh = new("7a4526"), Soot = new("1c1512"),
        Clay = new("9a5138"), Brass = new("c8943c"), Steel = new("b9bcc0"), Iron = new("33312f"), Lime = new("d9cfb8"),
        Cement = new("8d877c"), Jute = new("a98a5b"), Bone = new("e9e0cc");

    private const float Ground = 2.95f;

    // Axes: x along the front from its left end as seen from the street, y up, z out over the street.
    private Transform3D Front(Vector3 a, Vector3 b)
    {
        var x = (b - a).Normalized();
        return new(new Basis(x, Vector3.Up, x.Cross(Vector3.Up)), a + Vector3.Up * Floor((a + b) / 2 - Streets.Ason));
    }

    private const float Deep = 2.3f; // A shop's room, from the street to its back wall.

    private readonly record struct Plot(Vector3 A, Vector3 B, float Depth, Style Style, int Storeys, bool Left, bool Right, string? Trades, int Sign)
    {
        internal int Bays => Trades?.Length ?? 0;

        /// <summary>Whether a point of the plan stands in one of the open shops.</summary>
        internal bool Open(Vector3 p)
        {
            if (Bays == 0) return false;
            var x = (B - A).Normalized();
            var z = x.Cross(Vector3.Up);
            float u = (p - A).Dot(x), v = (p - A).Dot(z), w = A.DistanceTo(B);
            return u > .08f && u < w - .08f && v < 0 && v > -Deep && Trades![Math.Min((int)(u / w * Bays), Bays - 1)] != '-';
        }
    }

    private readonly List<Plot> _plots = [];

    /// <summary>How much of a straight way from the street to a place in one of the open shops lies before the house, which is
    /// solid from its step on. All of it where the way doesn't lead in through the shop's own front.</summary>
    internal float Before(Vector3 from, Vector3 to)
    {
        foreach (var plot in _plots)
        {
            if (!plot.Open(to)) continue;
            var z = (plot.B - plot.A).Normalized().Cross(Vector3.Up);
            float near = (from - plot.A).Dot(z), part = (near + .05f) / (near - (to - plot.A).Dot(z));
            if (near > 0 && plot.Open(from.Lerp(to, part))) return part;
        }
        return 1;
    }

    private void House(Vector3 a, Vector3 b, float depth, Style style, int storeys, bool left = false, bool right = false,
        string? trades = null, int sign = -1) => _plots.Add(new(a, b, depth, style, storeys, left, right, trades, sign));

    private void Build(Plot plot)
    {
        var (a, b, depth, style, storeys, left, right, trades, sign) = plot;
        var front = Front(a, b);
        float w = a.DistanceTo(b);
        float storey = style == Style.Newar ? 2.42f : style == Style.Lime ? 2.75f : 2.85f;
        float top = Ground + storeys * storey;
        var skin = style switch
        {
            Style.Newar => _c.Pick(new Color("a8553c"), new Color("964a35"), new Color("b0644a"), new Color("8a4632")),
            Style.Lime => _c.Pick(new Color("d8cbb0"), new Color("c9b48c"), new Color("cfc6b4"), new Color("b9a58c")),
            _ => _c.Pick(new Color("c6b8a0"), new Color("b9a9a0"), new Color("a8b4a8"), new Color("cfa98a"), new Color("9f9c94"))
        };
        var stuff = style == Style.Newar ? Stuff.Brick : Stuff.Plaster;
        _c.Level = 0;
        _c.Place(front);
        // Above the shops the walls are whole. The shops' back wall stands a room's depth in.
        Walls(w, depth, Ground, top, skin, stuff);
        if (plot.Bays == 0) _c.Quad(new(0, 0, 0), new(w, 0, 0), new(w, Ground, 0), new(0, Ground, 0), skin, stuff);
        float bay = w / Math.Max(1, plot.Bays);
        for (int i = 0; i < plot.Bays; i++)
        {
            if (trades![i] == '-') continue;
            float l = i * bay, r = l + bay;
            _c.Quad(new(l, 0, -Deep), new(r, 0, -Deep), new(r, Ground, -Deep), new(l, Ground, -Deep), new("6d5a48"), Stuff.Plaster);
            if (i > 0 && trades[i - 1] == '-') _c.Quad(new(l, 0, -Deep), new(l, 0, 0), new(l, Ground, 0), new(l, Ground, -Deep), new("6d5a48"), Stuff.Plaster);
            if (i < plot.Bays - 1 && trades[i + 1] == '-') _c.Quad(new(r, 0, 0), new(r, 0, -Deep), new(r, Ground, -Deep), new(r, Ground, 0), new("6d5a48"), Stuff.Plaster);
            _c.Shade = .5f;
            _c.Quad(new(l, Ground, -Deep), new(r, Ground, -Deep), new(r, Ground, 0), new(l, Ground, 0), Sal, Stuff.Timber, 3);
            _c.Quad(new(l, .16f, 0), new(r, .16f, 0), new(r, .16f, -Deep), new(l, .16f, -Deep), new("6b6156"), Stuff.Stone);
            _c.Shade = 1;
        }
        Flank(0);
        Flank(w);
        _c.Quad(new(0, 0, 0), new(w, 0, 0), new(w, .16f, 0), new(0, .16f, 0), new("7d7468"), Stuff.Stone, 1);
        Solid(front, new(w / 2, top / 2, -(depth + .1f) / 2 - .05f), new(w, top, depth - .1f));
        Facade(front, w, style, storeys, storey, skin, stuff, 0);
        if (left) Facade(Front(a - front.Basis.Z * depth, a), depth, style, storeys, storey, skin, stuff, 1);
        if (right) Facade(Front(b, b - front.Basis.Z * depth), depth, style, storeys, storey, skin, stuff, 1);
        _c.Place(front);
        Roof(w, depth, top, style, left, right);
        Shops(front, w, trades, sign, style);

        // At a street corner the houses share their ground: a side wall stops where it would cross a neighbour's open shop.
        void Flank(float x)
        {
            const int steps = 40;
            float end = Max(depth, plot.Bays > 0 ? Deep : 0);
            var other = _plots.Where(p => p != plot).ToArray();
            for (int k = 0, from = -1; k <= steps; k++)
            {
                var at = a + front.Basis.X * x - front.Basis.Z * (end * (k + .5f) / steps);
                bool clear = k < steps && !other.Any(p => p.Open(at));
                if (clear && from < 0) from = k;
                if (clear || from < 0) continue;
                float near = -end * from / steps, far = -end * k / steps;
                if (x > 0) _c.Quad(new(x, 0, near), new(x, 0, far), new(x, Ground, far), new(x, Ground, near), skin, stuff);
                else _c.Quad(new(x, 0, far), new(x, 0, near), new(x, Ground, near), new(x, Ground, far), skin, stuff);
                from = -1;
            }
        }
    }

    private void Walls(float w, float depth, float low, float top, Color skin, Stuff stuff)
    {
        // The front stops where the facade cuts its windows as inset frames, so it stays one sheet.
        _c.Quad(new(0, low, 0), new(w, low, 0), new(w, top, 0), new(0, top, 0), skin, stuff);
        _c.Quad(new(w, low, 0), new(w, low, -depth), new(w, top, -depth), new(w, top, 0), skin, stuff);
        _c.Quad(new(w, low, -depth), new(0, low, -depth), new(0, top, -depth), new(w, top, -depth), skin, stuff);
        _c.Quad(new(0, low, -depth), new(0, low, 0), new(0, top, 0), new(0, top, -depth), skin, stuff);
        _c.Quad(new(0, top, 0), new(w, top, 0), new(w, top, -depth), new(0, top, -depth), Cement, Stuff.Plaster);
    }

    private void Facade(Transform3D front, float w, Style style, int storeys, float storey, Color skin, Stuff stuff, int flank)
    {
        _c.Place(front);
        // Belt between the shops and the first floor.
        if (style == Style.Newar)
        {
            _c.Box(w / 2, Ground + .06f, .09f, w, .2f, .24f, Sal, Stuff.Timber, 2);
            for (float x = .2f; x < w; x += .42f) _c.Box(x, Ground - .1f, .14f, .11f, .13f, .34f, Old);
        }
        else _c.Box(w / 2, Ground + .05f, .12f, w, .16f, .3f, skin.Darkened(.12f), Stuff.Plaster);
        int bays = Math.Max(1, (int)Round(w / (style == Style.Newar ? 1.95f : 2.15f)));
        float step = w / bays;
        for (int s = 0; s < storeys; s++)
        {
            float y = Ground + s * storey;
            bool attic = s == storeys - 1;
            if (s > 0)
            {
                if (style == Style.Newar) _c.Box(w / 2, y, .05f, w, .1f, .14f, Clay, Stuff.Brick);
                else _c.Box(w / 2, y, .07f, w, .12f, .2f, style == Style.Lime ? Bone : skin.Darkened(.2f), Stuff.Plaster);
            }
            if (style == Style.Newar && attic && flank == 0 && w > 4.2f) { Gallery(w, y); continue; }
            if (style == Style.Newar && s == storeys - 2 && storeys > 2 && w > 4.6f)
            {
                BayWindow(w / 2, y + .5f, Min(3.6f, w * .55f));
                if (w > 6)
                    foreach (float x in new[] { w * .11f, w * .89f }) NewarWindow(x, y + 1.2f, .62f, .95f, 1);
                continue;
            }
            for (int i = 0; i < bays; i++)
            {
                float x = (i + .5f) * step;
                switch (style)
                {
                    case Style.Newar:
                        NewarWindow(x, y + 1.18f, s == 0 ? .62f : .86f, s == 0 ? .72f : 1.12f, s == 0 ? 1 : _c.Random.Next(3));
                        break;
                    case Style.Lime:
                        ShutterWindow(x, y + 1.32f, .92f, 1.72f);
                        break;
                    default:
                        ModernWindow(x, y + 1.42f, step * .66f, 1.36f, s);
                        break;
                }
            }
            if (style == Style.Lime)
                for (int i = 0; i <= bays; i++)
                    _c.Box(Math.Clamp(i * step, .12f, w - .12f), y + storey / 2, .05f, .24f, storey - .12f, .12f, Bone, Stuff.Plaster);
            if (style == Style.Modern && flank == 0 && s % 2 == 1) Balcony(w, y, skin);
        }
        if (flank != 0)
        {
            // A blind ground floor collects a shutter, painted boards and layers of handbills.
            float door = w * _c.R(.3f, .7f);
            if (w > 3)
            {
                _c.Box(door, 1.12f, .03f, 1.9f, 2.24f, .07f, _c.Pick(new Color("3f6b74"), new Color("6d6f6a"), new Color("7c4a34")), Stuff.Shutter);
                _c.Box(door, 2.3f, .1f, 2.1f, .16f, .2f, Cement, Stuff.Plaster);
            }
            for (int i = 0; i < (int)(w * 1.5f); i++)
            {
                float x = _c.R(.3f, w - .3f), half = _c.R(.16f, .27f);
                if (w > 3 && Abs(x - door) < 1.25f) continue;
                _c.Box(At(x, _c.R(1, 2), .012f + .003f * i, 0, 0, _c.R(-.05f, .05f)), new(half * 2, half * 2.7f, .004f), _c.Pick(new Color("d8d2c0"), new Color("c9b36a"), new Color("b9c4c8"), new Color("b86a5a")), Stuff.Paper, 2);
            }
            if (w > 3.4f) Board(w * .5f, Ground + .42f, .2f, Min(3.2f, w * .7f), .56f, _c.Random.Next(32));
        }
        // A drainpipe and a meter board, as on every old front.
        float pipe = _c.Pick(.12f, w - .12f);
        _c.Beam(new(pipe, .3f, .1f), new(pipe, Ground + storeys * storey - .3f, .1f), .09f, .09f, _c.Pick(Iron, new Color("8a8f8c"), new Color("5c4a3a")), Stuff.Paint);
        if (flank == 0 && _c.Random.Next(3) == 0)
        {
            _c.Box(w - .6f, Ground + .75f, .09f, .34f, .46f, .16f, new("70706a"), Stuff.Paint);
            _c.Wire(new(w - .6f, Ground + .5f, .1f), new(w * .3f, Ground + .28f, .14f), .1f, .012f, Soot, 5);
        }
    }

    private void NewarWindow(float x, float y, float w, float h, int kind)
    {
        // The projecting lintel and sill run past the jambs: the wings of an old Newar frame.
        _c.Box(x, y, .06f, w + .26f, h + .24f, .14f, Sal);
        _c.Box(x, y + h / 2 + .13f, .1f, w + .72f, .12f, .22f, Sal, Stuff.Timber, 2);
        _c.Box(x, y - h / 2 - .14f, .1f, w + .56f, .12f, .24f, Old, Stuff.Timber, 2);
        foreach (int s in new[] { -1, 1 })
        {
            _c.Box(x + s * (w / 2 + .06f), y, .15f, .1f, h, .08f, Old, Stuff.Timber, 2);
            _c.Box(x + s * (w / 2 + .27f), y + h * .12f, .07f, .16f, h * .72f, .09f, Sal, Stuff.Timber, 2);
        }
        if (kind == 2)
        {
            // Leaves folded back: a dark room, a cloth on the sill.
            _c.Shade = .25f;
            _c.Box(x, y, .125f, w, h, .02f, Soot, Stuff.Glass);
            _c.Shade = 1;
            _c.Box(x - w * .55f, y, .24f, .05f, h * .96f, .26f, Fresh, Stuff.Timber, 3);
            _c.Box(x + w * .55f, y, .24f, .05f, h * .96f, .26f, Fresh, Stuff.Timber, 3);
        }
        else _c.Box(x, y, .135f, w, h, .03f, Fresh, Stuff.Timber, kind == 0 ? 5 : 1);
    }

    // The san jhya: three lattice bays leaning out under their own little roof.
    private void BayWindow(float x, float y, float w)
    {
        const float h = 1.34f;
        float lean = .3f;
        _c.Box(x, y - .16f, .22f, w + .7f, .15f, .5f, Sal, Stuff.Timber, 2);
        _c.Box(x, y - .34f, .14f, w + .3f, .2f, .32f, Old, Stuff.Timber, 2);
        for (int i = 0; i < 3; i++)
        {
            float cx = x + (i - 1) * w / 3, half = w / 6 - .05f;
            _c.Quad(new(cx - half, y, .4f), new(cx + half, y, .4f), new(cx + half, y + h, .4f + lean), new(cx - half, y + h, .4f + lean),
                Fresh, Stuff.Timber, 1);
        }
        for (int i = 0; i <= 3; i++)
        {
            float cx = x + (i - 1.5f) * w / 3;
            _c.Beam(new(cx, y - .1f, .42f), new(cx, y + h + .05f, .42f + lean), .13f, .13f, Sal, Stuff.Timber, 2);
        }
        foreach (int s in new[] { -1, 1 })
        {
            float cx = x + s * w / 2;
            var low = new Vector3(cx, y, .4f);
            _c.Quad(low, new(cx, y, 0), new(cx, y + h, 0), new(cx, y + h, .4f + lean), Fresh, Stuff.Timber, 1);
        }
        _c.Box(x, y + h + .1f, .4f, w + .66f, .14f, .86f, Sal, Stuff.Timber, 2);
        _c.Sheet((u, v) => new(x + (u - .5f) * (w + 1), y + h + .5f - .34f * (1 - v), .06f + 1.05f * (1 - v)), 1, 1, new(w + 1, 1.1f), Clay, Stuff.Tile);
        for (int i = 0; i < 4; i++)
        {
            float cx = x + (i - 1.5f) * w / 3;
            _c.Beam(new(cx, y - .75f, .02f), new(cx, y - .2f, .38f), .1f, .1f, Old, Stuff.Timber, 2);
        }
    }

    // The open attic under the eaves: posts, a rail, rooms behind in shadow.
    private void Gallery(float w, float y)
    {
        _c.Shade = .22f;
        _c.Box(w / 2, y + 1.22f, .02f, w - .3f, 1.75f, .03f, Soot, Stuff.Plaster);
        _c.Shade = 1;
        int n = (int)Ceiling(w / 1.25f);
        for (int i = 0; i <= n; i++)
            _c.Box(.1f + (w - .2f) * i / n, y + 1.22f, .1f, .15f, 1.95f, .17f, Sal, Stuff.Timber, 2);
        for (int i = 0; i < n; i++)
        {
            float x = .1f + (w - .2f) * (i + .5f) / n;
            _c.Box(x, y + .56f, .09f, (w - .2f) / n - .13f, .56f, .05f, Fresh, Stuff.Timber, i % 2 == 0 ? 5 : 1);
            if (_c.Random.Next(3) == 0) Drape(new(x - .35f, y + .95f, .17f), new(x + .35f, y + .95f, .17f), _c.R(.4f, .8f));
        }
        _c.Box(w / 2, y + .87f, .1f, w, .09f, .22f, Old);
        _c.Box(w / 2, y + .2f, .1f, w, .14f, .24f, Sal, Stuff.Timber, 2);
        _c.Box(w / 2, y + 2.2f, .1f, w, .15f, .26f, Sal, Stuff.Timber, 2);
    }

    private void ShutterWindow(float x, float y, float w, float h)
    {
        var green = _c.Pick(new Color("38564a"), new Color("5a3a26"), new Color("3c5668"), new Color("6a4a30"));
        _c.Box(x, y, .05f, w + .3f, h + .3f, .12f, Bone, Stuff.Plaster);
        _c.Box(x, y + h / 2 + .24f, .12f, w + .5f, .12f, .3f, Bone, Stuff.Plaster);
        _c.Box(x, y - h / 2 - .16f, .12f, w + .4f, .1f, .28f, Bone, Stuff.Plaster);
        bool open = _c.Random.Next(3) > 0;
        if (open)
        {
            _c.Shade = .35f;
            _c.Box(x, y, .115f, w, h, .02f, new("2a3034"), Stuff.Glass);
            _c.Shade = 1;
            for (int i = -2; i <= 2; i++) _c.Box(x + i * w / 5, y - h * .2f, .15f, .025f, h * .58f, .025f, Iron, Stuff.Paint);
            _c.Box(x, y + h * .1f, .15f, w, .05f, .05f, green, Stuff.Paint);
        }
        foreach (int s in new[] { -1, 1 })
        {
            if (open) _c.Box(x + s * (w / 2 + .23f), y, .15f, .44f, h, .05f, green, Stuff.Timber, 3);
            else _c.Box(x + s * w / 4, y, .13f, w / 2 - .02f, h, .05f, green, Stuff.Timber, 3);
        }
    }

    private void ModernWindow(float x, float y, float w, float h, int storey)
    {
        _c.Shade = .5f;
        _c.Box(x, y, .03f, w, h, .04f, new("3a4650"), Stuff.Glass);
        _c.Shade = 1;
        var frame = storey % 2 == 0 ? new Color("6b4326") : new Color("8a8f92");
        for (int i = 0; i <= 3; i++) _c.Box(x + (i / 3f - .5f) * w, y, .07f, .06f, h + .08f, .08f, frame, Stuff.Paint);
        foreach (float v in new[] { -.5f, .22f, .5f }) _c.Box(x, y + v * h, .07f, w + .06f, .06f, .08f, frame, Stuff.Paint);
        _c.Box(x, y + h / 2 + .16f, .24f, w + .4f, .08f, .5f, Cement, Stuff.Plaster);
        if (_c.Random.Next(4) == 0) Drape(new(x - w * .4f, y - h * .3f, .2f), new(x + w * .4f, y - h * .3f, .2f), _c.R(.5f, .9f));
    }

    private void Balcony(float w, float y, Color skin)
    {
        _c.Box(w / 2, y + .02f, .45f, w - .2f, .12f, .95f, Cement, Stuff.Plaster);
        _c.Box(w / 2, y + .95f, .88f, w - .2f, .05f, .05f, Iron, Stuff.Paint);
        _c.Box(w / 2, y + .52f, .88f, w - .2f, .03f, .03f, Iron, Stuff.Paint);
        for (float x = .14f; x < w - .1f; x += .16f) _c.Box(x, y + .5f, .88f, .018f, .9f, .018f, Iron, Stuff.Paint);
        // Washing, and marigolds in old oil tins.
        float at = .5f;
        while (at < w - 1)
        {
            float span = _c.R(.45f, .85f);
            if (_c.Random.Next(3) > 0) Drape(new(at, y + 1.02f, .94f), new(at + span, y + 1.02f, .94f), _c.R(.55f, 1.05f));
            else Plant(new(at + .2f, y + .08f, .72f));
            at += span + _c.R(.1f, .7f);
        }
        _ = skin;
    }

    private void Plant(Vector3 at)
    {
        _c.Turn(at, 8, _c.Pick(new Color("a4492c"), new Color("c9b45a"), new Color("6f8f9a")), Stuff.Paint, (.09f, 0), (.13f, .24f), (.11f, .24f));
        for (int i = 0; i < 7; i++)
        {
            float a = i * 2.4f, r = _c.R(.05f, .17f);
            var p = at + new Vector3(Cos(a) * r, _c.R(.32f, .62f), Sin(a) * r);
            _c.Blob(new(Basis.Identity, p), Vector3.One * _c.R(.06f, .1f), 6, 4, .2f, new("4c6a2c"), Stuff.Fruit, 1);
            if (i % 2 == 0) _c.Blob(new(Basis.Identity, p + Vector3.Up * .09f), new(.05f, .035f, .05f), 6, 4, .1f, new("e88a1c"));
        }
    }

    private static readonly string[] Dyes =
    [
        "a3232c", "c4541c", "d79a24", "1f5f7a", "2c3f7c", "7a2358", "3f7a4a", "b8a68a", "d8d0c0", "4b2f5e", "8c1f3f", "2a7f78",
        "c98aa0", "5a6f8c", "e0c060", "682030"
    ];

    private Color Dye() => new(Dyes[_c.Random.Next(Dyes.Length)]);

    /// <summary>A length of cloth over a rail from a to b, with folds that deepen towards the hem.</summary>
    private void Drape(Vector3 a, Vector3 b, float drop, Color? dye = null, int pattern = -1, float folds = -1)
    {
        var along = (b - a).Normalized();
        var outward = along.Cross(Vector3.Up).Normalized();
        float w = a.DistanceTo(b), phase = _c.R(0, 6), depth = folds < 0 ? Min(.04f, w * .06f) : folds;
        float count = Max(1, Round(w / .17f)) * PI;
        int p = pattern < 0 ? _c.Random.Next(4) : pattern;
        _c.Sheet((u, v) => a + along * (u * w) + Vector3.Down * (drop * (1 - v) + .012f * Sin(u * 9 + phase))
            + outward * (.012f + depth * (.25f + .75f * (1 - v)) * Sin(u * count + phase + .8f * v)),
            Math.Max(4, (int)(w / .075f)), 3, new(w, drop), dye ?? Dye(), Stuff.Cloth, 20 + p,
            (u, v) => .72f + .28f * Sin(u * count + phase + .8f * v));
    }

    private void Roof(float w, float depth, float top, Style style, bool left, bool right)
    {
        if (style == Style.Modern)
        {
            foreach (var (x, z, sx, sz) in new[] { (w / 2, -.08f, w, .16f), (w / 2, -depth + .08f, w, .16f), (.08f, -depth / 2, .16f, depth), (w - .08f, -depth / 2, .16f, depth) })
                _c.Box(x, top + .42f, z, sx, .9f, sz, Cement, Stuff.Plaster);
            float at = _c.R(1.2f, w - 1.2f);
            _c.Turn(new(at, top + .1f, -depth * .6f), 14, new("1b1c1f"), Stuff.Paint, (.6f, 0), (.62f, .9f), (.5f, 1.15f), (.22f, 1.25f), (.22f, 1.36f), (0, 1.38f));
            _c.Box(w - at, top + 1.1f, -depth * .7f, 2.2f, 2.2f, 2.2f, Cement, Stuff.Plaster);
            for (int i = 0; i < 5; i++) _c.Beam(new(w * (i + .5f) / 5, top, -.3f), new(w * (i + .5f) / 5, top + _c.R(.9f, 1.6f), -.3f), .02f, .02f, new("6a4632"), Stuff.Paint);
            return;
        }
        float eave = style == Style.Newar ? 1.15f : .7f, rise = style == Style.Newar ? 1.9f : 1.5f;
        float l = left ? eave : .12f, r = right ? eave : .12f;
        float drop = rise * eave / (depth / 2);
        var tile = style == Style.Newar ? new Color("8f5038") : new Color("a35a3c");
        // Two slopes with a slightly hollow, sagging line, tiles on top and boards below.
        Vector3 Slope(float u, float v, int side)
        {
            float run = Mathf.Lerp(depth / 2 + eave, 0, v);
            float y = top + rise - (rise + drop) * run / (depth / 2 + eave) - .1f * Sin(PI * v) - .05f * Sin(PI * u);
            return new(Mathf.Lerp(-l, w + r, side > 0 ? u : 1 - u), y, -depth / 2 + side * run);
        }
        foreach (int side in new[] { 1, -1 })
        {
            _c.Sheet((u, v) => Slope(u, v, side) + Vector3.Up * .1f, 8, 4, new(w + l + r, depth / 2 + eave), tile, Stuff.Tile);
            _c.Shade = .45f;
            _c.Sheet((u, v) => Slope(1 - u, v, side), 2, 2, new(w + l + r, depth / 2 + eave), Old, Stuff.Timber, 3);
            _c.Shade = 1;
            Vector3 Edge(float u, float up) => Slope(u, 0, side) + Vector3.Up * up;
            _c.Quad(Edge(0, -.05f), Edge(1, -.05f), Edge(1, .12f), Edge(0, .12f), Old, Stuff.Timber, 2);
        }
        foreach (int end in new[] { 0, 1 })
        {
            float x = end * w;
            Vector3 A = new(x, top, 0), B = new(x, top, -depth), C = new(x, top + rise, -depth / 2);
            if (end == 1) _c.Quad(A, B, C, C, Clay, Stuff.Brick);
            else _c.Quad(B, A, C, C, Clay, Stuff.Brick);
        }
        _c.Beam(new(-l, top + rise + .13f, -depth / 2), new(w + r, top + rise + .13f, -depth / 2), .2f, .14f, tile, Stuff.Brick);
        if (style != Style.Newar) return;
        // Struts carry the eaves.
        int n = Math.Max(2, (int)Round(w / 1.25f));
        for (int i = 0; i <= n; i++)
        {
            float x = .12f + (w - .24f) * i / n;
            _c.Beam(new(x, top - .95f, .04f), new(x, top - drop * .82f + .02f, eave * .84f), .12f, .15f, Sal, Stuff.Timber, 2);
        }
        _c.Fine(() =>
        {
            // Grass and pigeons' ledge: weeds root in the clay bed.
            for (int i = 0; i < w * 2; i++)
            {
                var p = Slope(_c.R(.03f, .97f), _c.R(.02f, .8f), 1) + Vector3.Up * .1f;
                for (int k = 0; k < 3; k++)
                    _c.Beam(p, p + new Vector3(_c.R(-.08f, .08f), _c.R(.1f, .26f), _c.R(-.08f, .08f)), .012f, .012f, new("6d7038"), Stuff.Fruit);
            }
        });
    }
}

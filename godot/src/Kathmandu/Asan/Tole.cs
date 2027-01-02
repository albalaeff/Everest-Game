using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>Asan Tole: the square where six streets meet round the Annapurna Ajima temple, and the
/// market lane to Indra Chowk. Built once with the city. Sources in docs/kathmandu-asan.md.</summary>
internal sealed partial class Tole
{
    private readonly Craft _c = new(1934);
    private readonly RoadGrade _grade;
    private readonly StreetMesh _street;
    internal ShaderMaterial Surface { get; }
    internal IReadOnlyList<(Vector3 At, float Size)> Steam => _steam;
    internal IReadOnlyList<Vector3> Smoke => _smoke;

    internal Tole(Node3D root, RoadGrade grade, StreetMesh street)
    {
        _grade = grade;
        _street = street;
        Surface = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/asan.gdshader") };
        foreach (var name in new[] { "grain", "brick", "plaster", "shutter" })
            Surface.SetShaderParameter(name, street.Surface.GetShaderParameter(name));
        Surface.SetShaderParameter("slate", GD.Load<Texture2D>("res://textures/rock_albedo.jpg"));
        Surface.SetShaderParameter("signs", GD.Load<Texture2D>("res://textures/asan_signs.jpg"));
        Plan.Solids.Clear();
        Houses();
        Temple();
        Shrines();
        Stalls();
        Overhead();
        Dog(-11.5f, -3.5f, 2.2f);
        Dog(-8.8f, 3.1f, .4f);
        GD.Print($"Asan: {_c.Triangles} triangles, {Spots.Count} spots");
        Pigeons(root);
        _c.Commit(root, Surface);
        GD.Print($"Asan's goods: {Wares.Lay(root, Surface, _pieces)} pieces laid out");
        Lamps(root);
        Air(root);
    }

    private float Floor(Vector3 local) => _grade.Height(Ason + local);
    private Vector3 P2(float x, float z) => Ason + P(x, z) + Vector3.Up * Floor(P(x, z));

    private void Row(Vector3 from, Vector3 way, float depth, bool left, bool right, params (float Width, Style Style, int Storeys, string? Trades)[] houses)
    {
        way = way.Normalized();
        for (int i = 0; i < houses.Length; i++)
        {
            var (width, style, storeys, trades) = houses[i];
            House(World(from), World(from + way * width), depth, style, storeys, left && i == 0, right && i == houses.Length - 1, trades);
            from += way * (width + .06f);
        }
    }

    private static Vector3 World(Vector3 local) => Ason + local;

    private void Houses()
    {
        const Style n = Style.Newar, l = Style.Lime, m = Style.Modern;
        // Fronts run left to right as seen from the street.
        // Two shops can't fill one corner: the bay that would has its roller down.
        // Northwest: the corner, then up both sides.
        House(World(P(-4.66f, -7.05f)), World(P(-3.36f, -9.15f)), 4, n, 4, trades: "u");
        // The two at the corner are no deeper than the wedge between the lanes, or they'd stand in the other's street.
        House(World(P(-3.6f, -9.3f)), World(P(-3.52f, -15.5f)), 5, n, 3, trades: "-r");
        Row(P(-3.52f, -15.56f), P(.013f, -1), 8, false, false, (5.4f, m, 4, "gd"), (6.8f, l, 3, "bk"), (5.6f, n, 3, "sj"), (6.4f, m, 5, "xq"), (4.6f, n, 3, "r-"));
        // The north side of the lane to Chittadhar runs back towards the square.
        var west = P(-.8776f, -.4793f);
        var northwest = P(.4793f, -.8776f) * 3.9f;
        Row(west * 42 + northwest, -west, 8, false, false, (6.4f, l, 3, "e-"), (5.8f, n, 3, "zb"), (7, m, 4, "ek"), (6, n, 3, "wt"), (5.4f, l, 3, "pt"));
        House(World(west * 11.1f + northwest), World(west * 7.5f + northwest), 2.2f, n, 4, trades: "-");
        // The south side beside the court: a front laid over the courtyard's end wall, with no depth behind it for a shop.
        House(World(P(-16.04f, 6.35f)), World(P(-11.84f, -.95f)), 1.9f, l, 4, trades: "---");
        // North side of the square, then the northeast lane to Kamalakshi.
        House(World(P(3.95f, -9.2f)), World(P(9.7f, -9)), 7, n, 4, left: true, trades: "sb");
        var east = P(.8463f, -.5328f);
        Row(east * 13.6f + P(-.5328f, -.8463f) * 2.9f, east, 7, true, true, (5.4f, m, 4, "-k"), (6, n, 3, "a-"), (5.6f, l, 3, "qx"));
        // East side of the lane north.
        Row(P(4.6f, -44), P(-.013f, 1), 7, false, false, (5.6f, l, 3, "-r"), (6.2f, n, 3, "sd"), (5.8f, m, 4, "xg"), (6.4f, n, 3, "jr"), (4.2f, l, 3, "l"));
        // The wedge between the northeast lane and Bhotahity.
        House(World(P(13.7f, -5.3f)), World(P(13.5f, -3.5f)), .7f, n, 3, trades: null);
        Row(P(13.6f, -3.5f), P(1, 0), 3.2f, false, false, (6.4f, n, 3, "wt"), (6, m, 5, "aq"));
        Row(P(27.2f, -14.4f) + P(.5328f, .8463f) * .2f, P(-.8463f, .5328f), 3.4f, true, false, (6, l, 3, "-x"), (6.4f, n, 3, "ek"));
        // Southeast: Bhotahity's south side, the square's east front, Mahaboudha lane.
        Row(P(28.6f, 4), P(-1, 0), 7, false, false, (5.6f, m, 4, "qa"), (5.2f, l, 3, "oh"), (5.2f, n, 4, "i-"));
        House(World(P(12.4f, 4.1f)), World(P(10.9f, 11.6f)), 7, l, 3, left: true, right: true, trades: "chp");
        var south = P(.6f, .8f);
        Row(south * 36 + P(-2.32f, 1.74f), -south, 7, true, false, (5.8f, m, 4, "ez"), (6.4f, n, 3, "kk"), (6, l, 3, "xe"));
        Row(south * 15.4f + P(2.32f, -1.74f), south, 7, false, true, (6.2f, n, 3, "-b"), (6, m, 5, "ex"), (6.6f, l, 3, "z-"));
        // Behind the temple.
        House(World(P(6.6f, 14.4f)), World(P(-1.3f, 14.4f)), 6, n, 4, left: true, right: true, trades: "mnc");
        foreach (var plot in _plots) Build(plot);
        // The flower shop's end wall on the way to Indra Chowk carries a painted hoarding and cloth.
        var end = Front(World(P(-4.2f, 11)), World(P(-1.3f, 14.3f)));
        _c.Level = 0;
        _c.Place(end);
        for (int i = 0; i < 4; i++) Board(2.1f, 3.4f + i * .62f, .12f, 2.6f, .52f, new[] { 25, 7, 14, 29 }[i]);
        for (int i = 0; i < 4; i++) Drape(new(.4f + i * .9f, 2.75f, .2f), new(1.2f + i * .9f, 2.75f, .2f), _c.R(1.5f, 2.1f), null, _c.Pick(1, 2, 3, 6));
    }

    private void Temple()
    {
        var at = P2(Plan.Annapurna.X, Plan.Annapurna.Z);
        // Local +z is the front, and looks north over the square.
        var frame = new Transform3D(new Basis(Vector3.Up, PI), at);
        _c.Level = 0;
        _c.Place(frame);
        Color gilt = new("b98a3e"), sheet = new("9a8f76"), red = new("8a2018");
        for (int i = 0; i < 2; i++) _c.Box(0, .12f + i * .22f, 0, 5.9f - i * .5f, .24f, 5.9f - i * .5f, new("8a7f72"), Stuff.Stone, 1);
        Solid(frame, new(0, .3f, 0), new(5.4f, .6f, 5.4f));
        Solid(frame, new(0, 1.7f, -.3f), new(4.4f, 2.6f, 3.6f));
        const float floor = .46f;
        // The shrine room, soot-dark behind a red lattice and brass.
        _c.Shade = .8f;
        _c.Box(0, floor + 1.45f, -.35f, 3.5f, 2.9f, 3.3f, new("8d4634"), Stuff.Brick);
        for (int face = 0; face < 4; face++)
            _c.Within(new Transform3D(new Basis(Vector3.Up, face * PI / 2), Vector3.Zero), () =>
            {
                float wall = face == 0 ? 1.3f : face == 2 ? 2 : 1.75f;
                float shift = face == 1 ? .35f : face == 3 ? -.35f : 0;
                foreach (int s in new[] { -1, 1 })
                {
                    _c.Box(shift + s * 1.02f, floor + 1.35f, wall + .06f, 1.05f, 1.75f, .06f, red, Stuff.Timber, 5);
                    _c.Box(shift + s * 1.02f, floor + .35f, wall + .07f, 1.15f, .3f, .08f, gilt, Stuff.Metal, 2);
                    _c.Box(shift + s * 1.62f, floor + 1.4f, wall + .08f, .16f, 2.8f, .16f, Sal, Stuff.Timber, 2);
                }
                _c.Box(shift, floor + 2.36f, wall + .08f, 3.5f, .24f, .14f, gilt, Stuff.Metal, 2);
                _c.Box(shift, floor + 2.62f, wall + .1f, 3.6f, .2f, .22f, Sal, Stuff.Timber, 2);
            });
        // The gilt door with its torana, and the goddess's brass inside.
        _c.Shade = .3f;
        _c.Box(0, floor + 1.05f, 1.33f, .92f, 2, .04f, Soot, Stuff.Plaster);
        _c.Shade = 1;
        Vessel(0, floor + .35f, 1.42f, 0, .3f, new("e0b04c"));
        for (int i = 0; i < 5; i++) Diyo(-.3f + i * .15f, floor + .03f, 1.75f);
        foreach (int s in new[] { -1, 1 })
        {
            _c.Box(s * .56f, floor + 1.05f, 1.42f, .22f, 2.1f, .14f, gilt, Stuff.Metal, 2);
            _c.Box(s * .78f, floor + 1.05f, 1.4f, .14f, 2.1f, .1f, Sal, Stuff.Timber, 2);
        }
        _c.Box(0, floor + 2.16f, 1.42f, 1.9f, .16f, .16f, gilt, Stuff.Metal, 2);
        _c.Sheet((u, v) => new((u - .5f) * 1.5f, floor + 2.24f + v * .72f * Sin(PI * Clamp01(u)), 1.5f + .1f * v), 14, 3, new(1.5f, .7f), gilt, Stuff.Metal, 2);
        // The open ring: gilt posts, a railing, bells on a chain.
        for (int i = 0; i < 4; i++)
            for (int face = 0; face < 4; face++)
            {
                float x = -2.35f + i * 1.567f;
                if (i == 3) continue;
                var way = new Basis(Vector3.Up, face * PI / 2);
                var foot = way * new Vector3(x, floor, 2.35f);
                _c.Turn(foot, 10, gilt, Stuff.Metal, (.15f, 0), (.15f, .12f), (.09f, .2f), (.085f, 1.1f), (.12f, 1.2f), (.085f, 1.3f), (.08f, 2.1f), (.16f, 2.3f), (.17f, 2.42f));
                if (face == 0 && i == 1) continue; // The way in
                _c.Within(new Transform3D(way, Vector3.Zero), () =>
                {
                    float cx = x + .78f;
                    _c.Box(cx, floor + .84f, 2.35f, 1.4f, .05f, .05f, new("d0a62c"), Stuff.Paint);
                    _c.Box(cx, floor + .2f, 2.35f, 1.4f, .05f, .05f, new("d0a62c"), Stuff.Paint);
                    for (int k = 0; k < 9; k++) _c.Box(cx - .64f + k * .16f, floor + .52f, 2.35f, .022f, .62f, .022f, k % 2 == 0 ? red : new Color("d0a62c"), Stuff.Paint);
                });
            }
        for (int face = 0; face < 4; face++)
            _c.Within(new Transform3D(new Basis(Vector3.Up, face * PI / 2), Vector3.Zero), () =>
            {
                _c.Box(0, floor + 2.5f, 2.35f, 5, .18f, .2f, Sal, Stuff.Timber, 2);
                _c.Level = 1;
                for (int k = 0; k < 7; k++)
                {
                    float x = -1.9f + k * .63f;
                    _c.Beam(new(x, floor + 2.42f, 2.42f), new(x, floor + 2.2f, 2.42f), .01f, .01f, Iron, Stuff.Metal);
                    Vessel(x, floor + 2.05f, 2.42f, 5, .12f, gilt);
                }
                _c.Level = 0;
            });
        // Three roofs, each smaller and steeper, corners curling up.
        Tier(floor + 2.75f, 3.7f, 1.62f, 1.55f, .28f, sheet, gilt, 1);
        Block(floor + 4.1f, 1.5f, 1.55f);
        Tier(floor + 5.55f, 2.62f, 1.05f, 1.25f, .46f, sheet.Darkened(.25f), gilt, 2);
        Block(floor + 6.6f, .95f, 1.15f);
        Tier(floor + 7.75f, 1.78f, .16f, 1.75f, .5f, new("a8823e"), gilt, 3);
        float top = floor + 9.45f;
        _c.Turn(new Vector3(0, top, 0), 16, new("e0b04c"), Stuff.Metal, (.3f, -.1f), (.42f, .02f), (.32f, .12f), (.14f, .2f), (.3f, .4f), (.33f, .55f), (.2f, .72f), (.08f, .82f), (.14f, .92f), (.05f, 1.02f),
            (.07f, 1.2f), (.012f, 1.75f));
        // The pataka, a ribbon of brass from the pinnacle down over the door.
        Vector3 Ribbon(float v) => v < .34f ? new(0, Mathf.Lerp(top, floor + 7.6f, v / .34f), Mathf.Lerp(.2f, 1.85f, v / .34f)) :
            v < .7f ? new(0, Mathf.Lerp(floor + 7.6f, floor + 5.35f, (v - .34f) / .36f), Mathf.Lerp(1.85f, 2.75f, (v - .34f) / .36f)) :
            new(0, Mathf.Lerp(floor + 5.35f, floor + 2.2f, (v - .7f) / .3f), Mathf.Lerp(2.75f, 3.85f, (v - .7f) / .3f));
        _c.Sheet((u, v) => Ribbon(1 - v) + new Vector3((u - .5f) * .2f, 0, .05f), 1, 20, new(.2f, 9), new("d0a045"), Stuff.Metal, 2);
        var hang = Ribbon(1);
        _c.Sheet((u, v) => hang + new Vector3((u - .5f) * .5f * (.4f + .6f * Sin(PI * (.15f + .85f * v))), -.55f + .55f * v, .06f), 6, 6, new(.5f, .55f), new("d0a045"), Stuff.Metal, 2);
        // Stone lions at the steps.
        foreach (int s in new[] { -1, 1 }) Lion(s * .95f, floor + .02f, 2.72f);
        // The lamp table under its own black hood, thick with soot and oil.
        LampTable(0, 4.2f);
        // Nine draws that once placed pigeons: without them every stall after this would be laid out anew.
        for (int i = 0; i < 9; i++) _c.Random.Next(2);
        Somebody(-.95f, 3.5f, PI, Clip.Pray, false);
        foreach (int s in new[] { -1, 1 })
            Worker(s * .33f, 4.85f, PI, Clip.Offer, false, () =>
            {
                // Marigolds are laid among the lamps.
                Transform3D[] places = [.. Enumerable.Range(0, 2).Select(i => At(Station.Lamps.X + i * .11f, Station.Lamps.Y + .024f, Station.Lamps.Z - i * .03f, i * 2))];
                return new([.. places.Select(p => Thing(Good.Marigold, p, Colors.White, true))], [.. places.Select(p => _c.Frame * p)]);
            });
        Somebody(-1.7f, 3.4f, PI, Clip.Pray, false);
        Somebody(3.5f, .8f, -PI / 2, Clip.Pray, false);
        Somebody(-3.45f, -.6f, PI / 2, Clip.Pray, false);
        // On the upper step, feet on the flags.
        Somebody(-2.1f, 2.62f, 0, Clip.Rest, true);
        Somebody(2.2f, 2.62f, 0, Clip.Rest, true);

        void Block(float y, float half, float high)
        {
            _c.Box(0, y + high / 2, 0, half * 2, high, half * 2, new("8d4634"), Stuff.Brick);
            for (int face = 0; face < 4; face++)
                _c.Within(new Transform3D(new Basis(Vector3.Up, face * PI / 2), new(0, y, 0)), () =>
                {
                    for (int i = -1; i <= 1; i++) NewarWindowAt(i * half * .62f, high * .5f, half, half * .4f, high * .42f);
                    _c.Box(0, high - .1f, half + .05f, half * 2 + .2f, .16f, .18f, Sal, Stuff.Timber, 2);
                });
        }
    }

    private static float Clamp01(float x) => Math.Clamp(x, 0, 1);

    private void NewarWindowAt(float x, float y, float z, float w, float h) => _c.Within(At(0, 0, z), () => NewarWindow(x, y, w, h, 1));

    // One square roof: hollow slopes, curled corners with a bird on each, a metal fringe and struts.
    private void Tier(float eave, float half, float inner, float rise, float curl, Color sheet, Color gilt, int tier)
    {
        Vector3 Skin(float u, float v)
        {
            float d = Mathf.Lerp(half, inner, v), side = u * 2 - 1;
            float corner = Pow(Abs(side), 5) * Pow(1 - v, 2);
            float y = eave + rise * Pow(v, 1.25f) + curl * corner;
            return new(side * d * (1 + .045f * corner), y, d * (1 + .045f * corner));
        }
        for (int face = 0; face < 4; face++)
            _c.Within(new Transform3D(new Basis(Vector3.Up, face * PI / 2), Vector3.Zero), () =>
            {
                _c.Sheet(Skin, 16, 7, new(half * 2, (half - inner) * 1.2f), sheet, Stuff.Sheet);
                _c.Shade = .4f;
                _c.Sheet((u, v) => Skin(1 - u, v) + Vector3.Down * .09f, 16, 7, new(half * 2, half - inner), Old, Stuff.Timber, 3);
                _c.Shade = 1;
                // The scalloped fringe under the eave stirs in the wind.
                _c.Sheet((u, v) => Skin(u, 0) + new Vector3(0, -.02f - (1 - v) * (.2f + .07f * Abs(Sin(u * half * 13))), .02f), (int)(half * 26), 2, new(half * 2, .28f), gilt, Stuff.Metal, 2);
                int struts = tier == 1 ? 6 : 4;
                float wall = tier == 1 ? 1.75f : tier == 2 ? 1.5f : .95f;
                for (int i = 0; i <= struts; i++)
                {
                    float s = i / (float)struts * 2 - 1;
                    float foot = tier == 1 ? eave - .35f : eave - .75f;
                    _c.Beam(new(s * wall, foot, wall + (tier == 1 ? .6f : .03f)), new(s * half * .84f, eave + rise * .06f, half * .84f), .13f, .15f, _c.Pick(Sal, new Color("7a3a22")), Stuff.Timber, 2);
                }
                // A curled ridge ends in a bird holding a leaf.
                Span<Vector3> ridge = stackalloc Vector3[8];
                for (int i = 0; i < 8; i++) ridge[i] = Skin(1, 1 - i / 7f) + Vector3.Up * .04f;
                _c.Tube(ridge, .06f, 6, gilt, Stuff.Metal);
                var tip = Skin(1, 0) + new Vector3(.02f, .06f, .02f);
                _c.Blob(new(new Basis(Vector3.Up, PI / 4), tip + Vector3.Up * .12f), new(.06f, .075f, .13f), 7, 5, .05f, gilt, Stuff.Metal);
                _c.Blob(new(Basis.Identity, tip + new Vector3(.08f, .24f, .08f)), Vector3.One * .045f, 6, 4, 0, gilt, Stuff.Metal);
                _c.Beam(tip + new Vector3(.02f, .16f, .02f), tip + new Vector3(-.17f, .34f, -.17f), .1f, .015f, gilt, Stuff.Metal);
            });
    }

    private void Lion(float x, float y, float z) => _c.Within(At(x, y, z), () =>
    {
        var s = new Color("8f887c");
        _c.Box(0, .12f, 0, .42f, .24f, .6f, s, Stuff.Stone);
        _c.Blob(At(0, .48f, -.08f, 0, -.35f), new(.15f, .27f, .18f), 10, 7, .06f, s, Stuff.Stone);
        _c.Blob(At(0, .82f, .06f), new(.16f, .17f, .15f), 10, 7, .1f, s, Stuff.Stone);
        _c.Blob(At(0, .77f, .19f), new(.085f, .07f, .08f), 8, 5, .06f, s, Stuff.Stone);
        foreach (int e in new[] { -1, 1 })
        {
            _c.Beam(new(e * .09f, .24f, .17f), new(e * .1f, .62f, .08f), .08f, .09f, s, Stuff.Stone);
            _c.Blob(At(e * .13f, .32f, -.12f), new(.09f, .11f, .17f), 8, 5, .05f, s, Stuff.Stone);
        }
        // Worshippers have rubbed vermilion on the brow.
        _c.Blob(At(0, .9f, .17f), new(.05f, .04f, .03f), 6, 4, .1f, new("b3201a"), Stuff.Grain, 2);
    });

    private void LampTable(float x, float z)
    {
        _c.Level = 0;
        _c.Within(At(x, 0, z), () =>
        {
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 })
                    _c.Beam(new(a * .72f, 0, b * .3f), new(a * .72f, 1.95f, b * .3f), .045f, .045f, Soot, Stuff.Metal);
            _c.Box(0, .74f, 0, 1.5f, .05f, .66f, Soot, Stuff.Metal);
            _c.Sheet((u, v) => new((u - .5f) * 1.8f, 1.95f + .18f * (1 - Abs(v * 2 - 1)), (.5f - v) * .95f), 1, 2, new(1.8f, 1), Soot, Stuff.Sheet);
            _c.Level = 1;
            for (int i = 0; i < 40; i++)
                Diyo(-.65f + i % 10 * .145f + _c.R(-.02f, .02f), .766f, -.24f + i / 10 * .1f, _c.Random.Next(4) > 0);
            // Within already moved the origin to the table under the hood.
            _smoke.Add(_c.Frame * Vector3.Up);
            _c.Level = 0;
        });
        Solid(_c.Frame, new(x, .5f, z), new(1.5f, 1, .66f));
    }

    private void Shrines()
    {
        Color gilt = new("c8963e"), red = new("8a2018");
        // Ganesh: two storeys, a brass roof, an iron grille painted red and yellow.
        var frame = new Transform3D(new Basis(Vector3.Up, .72f), P2(Plan.Ganesh.X, Plan.Ganesh.Z));
        _c.Level = 0;
        _c.Place(frame);
        _c.Box(0, .16f, 0, 2.7f, .32f, 2.7f, new("8a7f72"), Stuff.Stone, 1);
        Solid(frame, new(0, .8f, 0), new(2.5f, 1.6f, 2.5f));
        _c.Box(0, 1.3f, -.15f, 1.5f, 2.1f, 1.5f, new("9a4a36"), Stuff.Brick);
        _c.Shade = .35f;
        _c.Box(0, 1.15f, .61f, .74f, 1.4f, .04f, Soot, Stuff.Plaster);
        _c.Shade = 1;
        // The god himself, thick with vermilion: seated, crowned, his trunk curled to the sweets.
        Color sindoor = new("9c2413"), worn = new("7c1c12"), silver = new("c9c6bd");
        _c.Box(0, .56f, .78f, .62f, .16f, .34f, new("6d6358"), Stuff.Stone, 1);
        _c.Blob(At(0, .85f, .72f), new(.17f, .2f, .13f), 16, 11, .05f, sindoor, Stuff.Stone);
        _c.Blob(At(0, .8f, .8f), new(.125f, .125f, .09f), 14, 9, .03f, sindoor, Stuff.Stone);
        _c.Blob(At(0, 1.1f, .76f), new(.098f, .11f, .095f), 14, 9, .04f, sindoor, Stuff.Stone);
        Span<Vector3> trunk = [new(0, 1.1f, .83f), new(.005f, 1.03f, .872f), new(.02f, .95f, .885f), new(.05f, .885f, .887f), new(.088f, .862f, .89f), new(.102f, .885f, .892f)];
        _c.Tube(trunk, .029f, 9, worn, Stuff.Stone);
        _c.Turn(new Vector3(0, 1.17f, .75f), 14, gilt, Stuff.Metal, (.085f, 0), (.1f, .03f), (.075f, .06f), (.08f, .085f), (.045f, .14f), (.018f, .2f), (.001f, .24f));
        _c.Sheet((u, v) => new(Sin((u - .5f) * 4.4f) * (.2f + .13f * v), 1.05f + Cos((u - .5f) * 4.4f) * (.2f + .15f * v), .665f + .02f * v), 24, 2, new(1.4f, .15f), gilt, Stuff.Metal, 2);
        Garland(new(-.115f, 1.03f, .84f), new(.115f, 1.03f, .84f), .2f, .026f);
        _c.Turn(new Vector3(.13f, .64f, .9f), 12, new("c79a45"), Stuff.Metal, (.03f, 0), (.055f, .02f), (.05f, .02f), (0, .01f));
        foreach (int s in new[] { -1, 1 })
        {
            // Broad ears that droop, folded knees, raised and resting hands, silver eyes.
            _c.Blob(At(s * .128f, 1.075f, .725f, s * -.35f, s * .22f), new(.062f, .095f, .016f), 12, 8, .05f, worn, Stuff.Stone);
            _c.Blob(At(s * .15f, .69f, .82f, s * .5f), new(.13f, .06f, .085f), 12, 7, .05f, sindoor, Stuff.Stone);
            Span<Vector3> arm = [new(s * .14f, .98f, .73f), new(s * .225f, .87f, .78f), new(s * .17f, .85f, .87f)];
            _c.Tube(arm, .032f, 8, sindoor, Stuff.Stone);
            Span<Vector3> up = [new(s * .15f, .97f, .69f), new(s * .245f, .98f, .7f), new(s * .25f, 1.1f, .74f)];
            _c.Tube(up, .026f, 8, sindoor, Stuff.Stone);
            _c.Blob(At(s * .043f, 1.115f, .845f), new(.017f, .009f, .008f), 8, 5, 0, silver, Stuff.Metal);
            _c.Box(s * .48f, 1.2f, .66f, .2f, 1.8f, .12f, gilt, Stuff.Metal, 2);
        }
        _c.Box(0, 2.12f, .66f, 1.3f, .22f, .14f, gilt, Stuff.Metal, 2);
        Garland(new(-.42f, 2, .8f), new(.42f, 2, .8f), .26f, .032f);
        for (int face = 0; face < 4; face++)
            _c.Within(new Transform3D(new Basis(Vector3.Up, face * PI / 2), Vector3.Zero), () =>
            {
                for (int k = 0; k < 12; k++)
                {
                    if (face == 0 && k is > 3 and < 8) continue;
                    _c.Box(-1.12f + k * .204f, .95f, 1.18f, .024f, 1.25f, .024f, k % 2 == 0 ? red : new Color("d0a62c"), Stuff.Paint);
                }
                foreach (float y in new[] { .5f, 1.52f })
                    if (face > 0) _c.Box(0, y, 1.18f, 2.36f, .04f, .04f, red, Stuff.Paint);
            });
        Tier(2.45f, 1.55f, .8f, .75f, .22f, new("a8823e"), gilt, 2);
        _c.Box(0, 3.55f, 0, 1.4f, .8f, 1.4f, new("9a4a36"), Stuff.Brick);
        Tier(3.95f, 1.12f, .08f, .95f, .24f, new("b98a3e"), gilt, 3);
        _c.Turn(new Vector3(0, 4.85f, 0), 12, new("e0b04c"), Stuff.Metal, (.12f, 0), (.17f, .08f), (.06f, .16f), (.12f, .3f), (.04f, .42f), (.05f, .5f), (.008f, .78f));
        _c.Level = 1;
        for (int i = 0; i < 7; i++) Diyo(-.3f + i * .1f, .33f, 1.05f, i % 3 > 0);
        Incense(.62f, .32f, 1.05f);
        Vessel(.95f, 1.75f, 1.1f, 5, .16f, gilt);
        Somebody(-.25f, 1.82f, PI, Clip.Pray, false);
        Somebody(.55f, 1.86f, PI, Clip.Pray, false);

        // Narayan: a tiled cube under one metal roof, sellers sitting round its plinth.
        frame = new Transform3D(new Basis(Vector3.Up, -.5f), P2(Plan.Narayan.X, Plan.Narayan.Z));
        _c.Level = 0;
        _c.Place(frame);
        _c.Box(0, .2f, 0, 2.3f, .4f, 2.3f, new("8a7f72"), Stuff.Stone, 1);
        Solid(frame, new(0, .8f, 0), new(2.1f, 1.6f, 2.1f));
        _c.Box(0, 1.25f, 0, 1.4f, 1.7f, 1.4f, new("c9b89c"), Stuff.Plaster);
        for (int face = 0; face < 4; face++)
            _c.Within(new Transform3D(new Basis(Vector3.Up, face * PI / 2), Vector3.Zero), () =>
            {
                _c.Shade = .35f;
                _c.Box(0, 1.15f, .69f, .6f, 1.1f, .05f, Soot, Stuff.Plaster);
                _c.Shade = 1;
                _c.Box(0, 1.15f, .73f, .58f, 1.06f, .03f, gilt, Stuff.Timber, 5);
                foreach (int s in new[] { -1, 1 }) _c.Box(s * .4f, 1.2f, .73f, .16f, 1.4f, .08f, gilt, Stuff.Metal, 2);
                _c.Box(0, 1.9f, .73f, 1.1f, .16f, .1f, gilt, Stuff.Metal, 2);
                _c.Box(0, .95f, 1.05f, .02f, .9f, .02f, red, Stuff.Paint);
            });
        Tier(2.2f, 1.25f, .1f, .95f, .16f, sheet: new("8f8a80"), gilt, 3);
        _c.Turn(new Vector3(0, 3.1f, 0), 12, new("e0b04c"), Stuff.Metal, (.2f, 0), (.24f, .06f), (.2f, .28f), (.08f, .42f), (.1f, .52f), (.03f, .6f), (.008f, .95f));
        Somebody(0, 1.7f, PI, Clip.Pray, false);

        // The fish that fell from the sky: a carved stone in a barred kerb.
        frame = new Transform3D(new Basis(Vector3.Up, .4f), P2(Plan.Fish.X, Plan.Fish.Z));
        _c.Place(frame);
        _c.Box(0, .1f, 0, 1, .2f, .8f, new("8a7f72"), Stuff.Stone, 1);
        _c.Blob(At(0, .3f, 0, 0, 0, .12f), new(.28f, .1f, .12f), 10, 6, .06f, new("6d665c"), Stuff.Stone);
        for (int k = 0; k < 7; k++)
            foreach (int s in new[] { -1, 1 }) _c.Box(-.45f + k * .15f, .5f, s * .37f, .018f, .62f, .018f, Iron, Stuff.Metal);
        foreach (int s in new[] { -1, 1 }) _c.Box(0, .81f, s * .37f, 1, .03f, .03f, Iron, Stuff.Metal);
        _c.Blob(At(.1f, .39f, .02f), new(.08f, .02f, .06f), 7, 4, .1f, new("c4121a"), Stuff.Grain, 2);
        Solid(frame, new(0, .4f, 0), new(1, .8f, .8f));
    }

    private void Stalls()
    {
        void Along(Vector3 way, float station, float offset, char kind, float w)
        {
            way = way.Normalized();
            var side = way.Cross(Vector3.Up);
            var p = way * station + side * offset;
            // Face the middle of the lane.
            var to = side * -Math.Sign(offset);
            Stall(kind, p.X, p.Z, Atan2(to.X, to.Z), w);
        }
        // Round the square, clear of the six mouths.
        Stall('v', 6.3f, 6.2f, -PI / 2 + .1f, 2.4f);
        Stall('v', -1.7f, 6.4f, PI / 2 + .25f, 2.2f);
        Stall('m', 4.2f, 3.9f, PI - .5f, 1.9f);
        Stall('u', -.9f, 3.9f, PI + .5f, 1.5f);
        Stall('v', 6.3f, -4.9f, -1.35f, 1.8f);
        Stall('v', 8.4f, -.6f, -.1f, 2.2f);
        Stall('p', 10.35f, -7.3f, .1f, 1.5f);
        Stall('s', 6.3f, -7.6f, 0, 2.4f);
        Stall('f', 10.6f, 6.6f, -PI / 2 - .2f, 1.9f);
        Stall('c', 9.4f, 10.2f, -PI / 2 - .3f, 1.7f);
        Stall('b', -9.9f, -.2f, PI / 2 - .5f, 2.4f);
        Stall('s', -12, 4.2f, PI / 2 - .52f, 2.4f);
        Stall('f', -5.2f, 9.2f, PI + .86f - PI / 2, 1.8f);
        Stall('v', -6.6f, .4f, PI / 2 + .3f, 2);
        // North towards Thahiti: pulses, dried fish, vegetables.
        var north = P(.75f, -46);
        foreach (var (station, side, kind, w) in new (float, float, char, float)[]
        {
            (12.4f, -2.45f, 's', 2.2f), (16.4f, -2.5f, 'v', 2.4f), (21, -2.5f, 'v', 2), (26.2f, -2.5f, 'f', 1.8f), (31.6f, -2.5f, 't', 2), (37, -2.5f, 'v', 2.2f), (42, -2.5f, 's', 2),
            (13.4f, 2.75f, 'u', 1.6f), (18.6f, 2.8f, 'v', 2.4f), (23.4f, 2.8f, 's', 2), (28.6f, 2.8f, 'p', 1.5f), (33.6f, 2.8f, 'v', 2.2f), (39.4f, 2.8f, 'f', 1.8f)
        }) Along(north, station, side, kind, w);
        // Bhotahity, open enough for a car on the crown.
        foreach (var (station, side, kind, w) in new (float, float, char, float)[]
        {
            (15.6f, -2.55f, 't', 2), (20.4f, -2.55f, 'v', 2), (25, -2.6f, 'f', 1.8f), (16.4f, 2.95f, 't', 1.8f), (21, 2.95f, 'p', 1.5f), (25.4f, 2.95f, 'v', 2)
        }) Along(P(1, 0), station, side, kind, w);
        // The two spurs are narrow: one row each.
        foreach (var (station, side, kind, w) in new (float, float, char, float)[] { (16.8f, -1.9f, 'v', 2f), (22.4f, -1.9f, 't', 1.8f), (27.6f, -1.9f, 'v', 2f) }) Along(P(27, -17), station, side, kind, w);
        foreach (var (station, side, kind, w) in new (float, float, char, float)[] { (19f, -1.9f, 'b', 2.1f), (24.8f, -1.9f, 'v', 2), (31, -1.9f, 'b', 2f) }) Along(P(21, 28), station, side, kind, w);
        // Chittadhar's lane, sunny side and shade.
        foreach (var (station, side, kind, w) in new (float, float, char, float)[]
        {
            (13.4f, 2.75f, 'p', 1.6f), (18.4f, 2.75f, 't', 2), (24, 2.75f, 'v', 2), (30, 2.75f, 's', 2), (13.6f, -3.7f, 'v', 2.4f), (18.6f, -3.8f, 'b', 2.2f), (24, -3.7f, 'v', 2.4f), (30.4f, -3.7f, 'f', 1.9f), (36, -3.7f, 'v', 2.2f)
        }) Along(P(-110, -60), station, side, kind, w);
        // Keep the four walk-in doors clear along with the parcel and the court.
        // On the negative side the shawl seller's table extends another metre
        // towards Indra beyond the end of the rail. Keep the seeded stall order.
        foreach (var (station, side, kind, w) in new (float, float, char, float)[]
        {
            (23.6f, 4.05f, 'p', 1.6f), (30.2f, 4.05f, 't', 2.2f), (35.4f, 4.05f, 'v', 2.4f), (41.8f, 4.05f, 'b', 2.2f), (46, 4.05f, 'u', 1.6f),
            (25.4f, -4.1f, 'm', 1.8f), (32.25f, -4.1f, 't', 2.2f), (38, -4.1f, 'p', 1.6f), (50.4f, -4.1f, 't', 2.4f), (55.4f, -4.1f, 'u', 1.6f), (59.8f, -4.1f, 'v', 2.2f)
        }) Along(StreetDetail.Axis, station, side, kind, w);
        Along(StreetDetail.Axis, 17.9f, 4.9f, 'o', 1.8f);
        Umbrella(7.3f, 7.4f, 1.35f, 5, Colors.White);
        Loads();
    }

    // Morning deliveries: sacks and crates stacked against pillars, empties, a water jar.
    private void Loads()
    {
        foreach (var (x, z, yaw) in new[] { (11.3f, 2.4f, .4f), (-3.2f, -11.2f, 1.6f), (3.2f, -10.8f, -1.6f), (-14.2f, 7.6f, 1), (7.8f, 14.8f, .3f), (12.2f, -4.6f, .2f), (3.4f, -25.6f, 0), (-3, -34.6f, 0) })
        {
            _c.Level = 1;
            _c.Place(P2(x, z), yaw);
            for (int i = 0; i < 5; i++)
                _c.Blob(At(i % 3 * .1f - .1f, .14f + i / 2 * .24f, i % 2 * .3f - .15f, _c.R(-.2f, .2f), 0, PI / 2), new(.17f, .42f, .24f), 10, 7, .05f, _c.Pick(new Color("ab8b5b"), new Color("d9dad4")), Stuff.Jute, i % 2);
            Crate(.75f, 0, 0, _c.R(-.2f, .2f), "1f5fa8");
            Crate(.78f, .3f, .02f, _c.R(-.2f, .2f), "b3261e");
            Heap(_c.Pick(Good.Cauliflower, Good.Greens, Good.Tomato), .78f, .5f, .02f, .22f, .15f, .15f);
            Solid(_c.Frame, new(.25f, .4f, 0), new(1.5f, .8f, .9f));
        }
        _c.Shade = 1;
    }

    private void Overhead()
    {
        _c.Level = 0;
        // Leaning poles at the corners with a crow's nest of cable, spliced by hand for decades.
        (float X, float Z, float High)[] poles = [(-3.1f, -8.4f, 8.4f), (12.4f, 3.1f, 8.8f), (5.9f, 13.6f, 8), (-11.3f, -2.2f, 8.2f), (-3.05f, -24, 8), (4, -34, 8), (-10.6f, 13.3f, 8), (-25.05f, 27.39f, 8), (-22, -8.2f, 8), (24.8f, -3, 8.6f), (15.4f, -13.1f, 7.8f), (15, 24.4f, 7.8f)];
        var tops = new List<Vector3>();
        Span<Vector3> loop = stackalloc Vector3[15];
        foreach (var (x, z, high) in poles)
        {
            var foot = P2(x, z);
            var lean = new Vector3(_c.R(-.25f, .25f), high, _c.R(-.25f, .25f));
            _c.Place(foot, 0);
            _c.Turn(new Transform3D(new Basis(Vector3.Right, lean.Z / high) * new Basis(Vector3.Back, -lean.X / high), Vector3.Zero), 9, new("77746c"), Stuff.Paint, 0, (.12f, 0), (.09f, high));
            for (int k = 0; k < 2; k++) _c.Box(lean.X * .9f, high - .5f - k * .8f, lean.Z * .9f, 1.5f, .08f, .08f, Iron, Stuff.Metal);
            for (int k = 0; k < 9; k++)
            {
                // Coils of spare cable and junction boxes at head height over the arms.
                float r = _c.R(.16f, .34f), y = high - _c.R(.9f, 2.4f);
                for (int i = 0; i < 15; i++) loop[i] = new Vector3(lean.X * .8f + _c.R(-.02f, .02f), y, lean.Z * .8f + .13f) + new Vector3(Cos(i * .46f) * r, Sin(i * .46f) * r * 1.2f, k * .012f);
                _c.Tube(loop, .009f, 3, Soot, Stuff.Paint);
            }
            _c.Box(lean.X * .5f, 3.1f, lean.Z * .5f + .15f, .36f, .5f, .2f, new("8b8f8c"), Stuff.Paint);
            // A street lamp on an arm that reaches out over the paving.
            var arm = Vector3.Zero;
            for (int k = 0; k < 16; k++)
            {
                var way = new Vector3(Cos(k * Tau / 16), 0, Sin(k * Tau / 16)) * 1.5f;
                if (arm == Vector3.Zero || Plan.Paving(foot + way) < Plan.Paving(foot + arm)) arm = way;
            }
            var root = lean * (4.9f / high);
            _c.Beam(root, root + arm + Vector3.Up * .35f, .05f, .05f, Iron, Stuff.Metal);
            _c.Turn(root + arm + Vector3.Up * .2f, 10, Iron, Stuff.Metal, (.17f, 0), (.13f, .1f), (.05f, .2f));
            _c.Turn(root + arm + Vector3.Up * .1f, 10, new("ffdca8"), Stuff.Glow, (0, 0), (.09f, .03f), (.1f, .1f));
            _bulbs.Insert(0, foot + root + arm + Vector3.Up * .02f);
            _street.Wall(foot + Vector3.Up * 1.5f, new(.22f, 3, .22f));
            Plan.Solids.Add((foot, new(.13f, .13f), 0));
            tops.Add(foot + lean);
        }
        // Trunks between neighbours, then drops to every other front.
        _c.Place(Ason, 0);
        void Bundle(Vector3 a, Vector3 b, int count)
        {
            a -= Ason;
            b -= Ason;
            for (int i = 0; i < count; i++)
                _c.Wire(a + new Vector3(_c.R(-.6f, .6f), _c.R(-1.9f, 0), _c.R(-.3f, .3f)), b + new Vector3(_c.R(-.6f, .6f), _c.R(-1.9f, 0), _c.R(-.3f, .3f)),
                    _c.R(.12f, .9f), _c.R(.007f, .017f), Soot, 12);
        }
        for (int i = 0; i < tops.Count; i++)
            for (int j = i + 1; j < tops.Count; j++)
                if (tops[i].DistanceTo(tops[j]) < 21) Bundle(tops[i], tops[j], 9);
        foreach (var top in tops)
            for (int k = 0; k < 7; k++)
            {
                float a = _c.R(0, Tau);
                Bundle(top, top + new Vector3(Cos(a) * _c.R(5, 9), _c.R(-3.4f, -1), Sin(a) * _c.R(5, 9)), 1);
            }
        // Festival bunting and tarps slung from house to house over the lanes.
        void Lane(Vector3 way, float from, float to, float left, float right, float step)
        {
            way = way.Normalized();
            var side = way.Cross(Vector3.Up);
            for (float s = from; s < to; s += step + _c.R(-.8f, .8f))
            {
                var a = way * s + side * right;
                var b = way * (s + _c.R(-1, 1)) - side * left;
                a.Y = Floor(a) + _c.R(4.4f, 6.2f);
                b.Y = Floor(b) + _c.R(4.4f, 6.2f);
                if (_c.Random.Next(3) > 0) Bunting(a, b);
                else
                {
                    var tint = _c.Pick(new Color("2f64a0"), new Color("c9a23a"), new Color("8c3a2c"), new Color("d8d2c2"), new Color("3f7a5a"));
                    float y = Floor(a) + 3.35f, reach = _c.R(1.5f, 2.1f);
                    int e = _c.Random.Next(2) * 2 - 1;
                    var edge = way * s + side * (e > 0 ? right : -left);
                    var o = edge with { Y = y };
                    var out2 = o - side * (e * reach) + Vector3.Down * .5f;
                    var along = way * 2.7f;
                    if (e > 0) Canopy(out2, out2 + along, o + along, o, .09f, tint, _c.Pick(7, 7, 4));
                    else Canopy(out2 + along, out2, o, o + along, .09f, tint, _c.Pick(7, 7, 4));
                    foreach (var corner in new[] { out2, out2 + along }) _c.Wire(corner, edge + (corner - out2) + Vector3.Up * (y + 1.3f), .02f, .008f, new("b0a489"), 3);
                }
            }
        }
        Lane(north, 11, 44, 3.6f, 4.3f, 4.4f);
        Lane(P(1, 0), 14.5f, 27, 3.5f, 4, 4.4f);
        Lane(P(27, -17), 15, 31, 2.9f, 2.9f, 4.6f);
        Lane(P(21, 28), 17, 35, 2.9f, 2.9f, 4.6f);
        Lane(P(-110, -60), 12, 40, 5.5f, 3.9f, 4.2f);
        Lane(StreetDetail.Axis, 12.5f, 62, 5.5f, 5.5f, 3.6f);
        // Strings from the temple's pinnacle to the houses round the square.
        var peak = Plan.Annapurna + Vector3.Up * (Floor(Plan.Annapurna) + 9.9f);
        foreach (var (x, z, y) in new[] { (-3.8f, -9, 7.5f), (6, -9.2f, 8), (12.5f, 3.6f, 7.4f), (-13, .6f, 8.2f) })
            Bunting(peak, P(x, z) + Vector3.Up * (Floor(P(x, z)) + y));
    }

    private static readonly Vector3 north = P(.75f, -46);

    private void Bunting(Vector3 a, Vector3 b)
    {
        float span = a.DistanceTo(b), sag = span * .06f;
        _c.Wire(a, b, sag, .006f, Soot, 12);
        var along = (b - a).Normalized();
        string[] five = ["1f56a8", "e8e4da", "b8261e", "1f7a44", "dba81e"];
        bool tinsel = _c.Random.Next(3) == 0;
        for (float s = .4f; s < span - .3f; s += tinsel ? .16f : .34f)
        {
            float t = s / span;
            var p = a.Lerp(b, t) + Vector3.Down * (4 * sag * t * (1 - t));
            var tint = new Color(five[(int)(s / .34f) % 5]);
            if (tinsel) _c.Quad(p - along * .05f + Vector3.Down * .3f, p + along * .05f + Vector3.Down * .26f, p + along * .06f, p - along * .06f, _c.Pick(new Color("d9b030"), new Color("c02a3a"), new Color("c8ccd0")), Stuff.Cloth, 20);
            else _c.Quad(p - along * .13f + Vector3.Down * .3f, p + along * .13f + Vector3.Down * .3f, p + along * .13f, p - along * .13f, tint, Stuff.Cloth, 21);
        }
    }
}

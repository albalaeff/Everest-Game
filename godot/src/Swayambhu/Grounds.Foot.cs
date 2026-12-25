using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Swayambhu;
using Everest.Kathmandu;
using Everest.Kathmandu.Houses;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>The foot of the hill: the paved terrace, its gate to the ring road, and the road's far side. And what hangs over
/// the whole temple: the flags and the evening's lamps.</summary>
internal sealed partial class Grounds
{
    /// <summary>The middle of the ring road at the foot, and half its width.</summary>
    internal const float Road = 303, RoadHalf = 5.4f;

    private void Foot()
    {
        float y = HillPlan.Foot;
        Vector2[] terrace = [.. HillPlan.FootTerrace.Select(V)];
        // The paving goes round the first steps.
        var (a, b) = (HillPlan.Flights[0].From, 60f);
        Vector2 P(float s, float left) { var (at, _, square) = HillPlan.Line(s); return V(at + square * left); }
        Vector2[] stair = [P(a, -Half), P(a, Half), P(18, Half), P(26, Half), P(b, Half), P(b, -Half), P(26, -Half), P(18, -Half)];
        foreach (var part in Geometry2D.ClipPolygons(terrace, stair)) _f.Sheet(Stuff.Paving, part, y);
        // A low wall round it, open to the road and where the stair goes up.
        List<(Vector2, Vector2)> Side(Vector2[] line) => Along(line, 1.5f);
        foreach (var line in new[] { new[] { terrace[0], terrace[1], terrace[2] }, new[] { terrace[4], terrace[5], terrace[6] } })
        {
            var way = Side(line);
            float s = HillPlan.Terrace(N(way[2].Item1 + way[2].Item2 * .5f)) > 0 ? 1 : -1;
            float Low(int i) => HillPlan.Ground(N(way[i].Item1 + way[i].Item2 * s * .6f)) - .5f;
            Run2(Stuff.Masonry, way, i => [new(s * .30f, Low(i)), new(s * .26f, y + .72f)], .7f);
            Run2(Stuff.Lime, way, _ => [new(s * -.04f, y - .1f), new(s * -.04f, y + .72f)], .6f);
            Run2(Stuff.Hewn, way, _ => [new(s * .30f, y + .72f), new(s * .30f, y + .81f), new(s * .27f, y + .83f), new(s * -.05f, y + .83f), new(s * -.08f, y + .81f), new(s * -.08f, y + .72f)]);
            Lines.Add(new(LineKind.Ledge, [.. way.Select(w => new Vector3(w.Item1.X + w.Item2.X * s * .11f, y + .83f, w.Item1.Y + w.Item2.Y * s * .11f))], .17f));
        }
        // The gate: two white pillars with gilt tops, and a painted beam.
        foreach (float z in new[] { 40.5f, 53.5f })
            _f.In(Forge.At(290.6f, y, z), () =>
            {
                _f.Stone(Stuff.Hewn, new(0, -.1f, 0), new(1.7f, .5f, 1.7f));
                _f.Box(Stuff.Lime, new(0, 2.5f, 0), new(1.15f, 4.3f, 1.15f), "yY", .7f);
                foreach (int s in new[] { -1, 1 }) _f.With(() => _f.Box(Stuff.Paint, new(s * .585f, 2.6f, 0), new(.03f, 2.6f, .7f)), solid: false, tint: Vermilion);
                _f.Stone(Stuff.Hewn, new(0, 4.6f, 0), new(1.5f, .2f, 1.5f));
            });
        _f.In(Forge.At(290.6f, y + 4.8f, 47), () =>
        {
            _f.With(() => _f.Box(Stuff.Paint, new(0, .5f, 0), new(.8f, 1.0f, 14.6f)), tint: new("8a2f22"));
            foreach (int s in new[] { -1, 1 })
            {
                _f.Box(Stuff.Gilt, new(s * .43f, .08f, 0), new(.06f, .16f, 14.6f), band: Band.Bead);
                _f.Box(Stuff.Gilt, new(s * .43f, .92f, 0), new(.06f, .16f, 14.6f), band: Band.Petal);
                _f.Box(Stuff.Gilt, new(s * .42f, .5f, 0), new(.05f, .5f, 9.5f), band: Band.Lace);
            }
            Roof(new(0, 1.0f, 0), 1.0f, 7.9f, .08f, 6.6f, .95f, .16f, Stuff.Gilt);
            foreach (float z in new[] { -5f, -2.5f, 0, 2.5f, 5f }) Pinnacle(new(0, 1.92f, z), z == 0 ? 1.3f : .8f);
        });
        Chorten(284.6f, 37.4f, 1.6f, y);
        Chorten(283.6f, 60.4f, 1.6f, y);
        Drum(262.6f, 62.0f, PI, y);
        Drum(268.6f, 61.4f, PI, y);
        // The ring road, its kerbs, and the town beyond.
        const float from = -175, to = 200;
        for (float z = from; z < to; z += 9)
            _f.Quad(Stuff.Road, new(Road - RoadHalf, y - .10f, z), new(Road + RoadHalf, y - .10f, z), new(Road + RoadHalf, y - .10f, z + 9), new(Road - RoadHalf, y - .10f, z + 9), Vector3.Up);
        foreach (int s in new[] { -1, 1 })
            for (float z = from; z < to; z += 9)
            {
                _f.Box(Stuff.Hewn, new(Road + s * (RoadHalf + .09f), y - .07f, z + 4.5f), new(.18f, .30f, 9), "yzZ");
                if (s > 0) _f.Quad(Stuff.Paving, new(Road + RoadHalf + .18f, y + .06f, z), new(Road + RoadHalf + 3.4f, y + .06f, z), new(Road + RoadHalf + 3.4f, y + .06f, z + 9), new(Road + RoadHalf + .18f, y + .06f, z + 9), Vector3.Up);
            }
        _f.With(() => { for (float z = from + 2; z < to; z += 6) _f.Quad(Stuff.Paint, new(Road - .06f, y - .094f, z), new(Road + .06f, y - .094f, z), new(Road + .06f, y - .094f, z + 2.6f), new(Road - .06f, y - .094f, z + 2.6f), Vector3.Up); }, solid: false, tint: new("d8d5cb"));
        var mesh = new StreetMesh(_root, 90);
        var parts = new HouseParts(_root, 130, mesh.Grain);
        for (float z = from + 4; z < to - 8;)
        {
            float wide = Roll(5.6f, 9.5f);
            var plan = CityArchitecture.Plan(District.Swayambhu, 313, (int)z, wide);
            new HouseKit(parts, mesh, plan, new(Road + RoadHalf + 3.6f, y + .05f, z + wide / 2), wide, 9.5f, -PI / 2, true).Build(false);
            z += wide + (_dice.Next(5) == 0 ? 2.6f : .02f);
        }
        parts.Flush();
        mesh.Flush();
        // Nobody walks off down the road from here.
        foreach (float z in new[] { 33f, 62 }) Sheer(new(291, y - 1, z), new(Road + RoadHalf + 1, y - 1, z < 47 ? 26 : 68));
        Sheer(new(Road - RoadHalf - .3f, y - 1, 26), new(Road - RoadHalf - .3f, y - 1, 68));
    }

    private void Run2(Stuff stuff, List<(Vector2, Vector2)> way, Func<int, Vector2[]> section, float foot = 1) => Run(stuff, way, section, foot);

    // A wall no one sees.
    private void Sheer(Vector3 a, Vector3 b)
    {
        _f.Hull(a, b, b + Vector3.Up * 6);
        _f.Hull(a, b + Vector3.Up * 6, a + Vector3.Up * 6);
    }

    // A house for one great prayer wheel, as high as a person, turned by its rail.
    private void Drum(float x, float z, float yaw, float y)
    {
        _f.In(Forge.At(x, y, z, yaw), () =>
        {
            _f.Stone(Stuff.Hewn, new(0, -.1f, 0), new(3.6f, .42f, 3.6f));
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    _f.With(() => _f.Box(Stuff.Paint, new(sx * 1.45f, 1.75f, sz * 1.45f), new(.26f, 2.9f, .26f), "yY"), tint: Vermilion);
            _f.With(() => _f.Box(Stuff.Paint, new(0, 3.3f, 0), new(3.3f, .34f, 3.3f)), tint: new("2a5a78"));
            _f.Box(Stuff.Gilt, new(0, 3.42f, 0), new(3.4f, .14f, 3.4f), band: Band.Petal);
            Roof(new(0, 3.5f, 0), 2.3f, 2.3f, .1f, .1f, 1.3f, .22f, Stuff.Gilt);
            Pinnacle(new(0, 4.76f, 0), .95f);
            _f.With(() => _f.Turn(Stuff.Paint, new(0, .32f, 0), [new(.12f, 0), new(.12f, .22f), new(.86f, .24f), new(.90f, .30f)], 28), tint: new("d8a63a"));
            _f.With(() => _f.Turn(Stuff.Paint, new(0, .62f, 0), [new(.90f, 0), new(.90f, 2.1f)], 28), tint: new("9c2a1f"));
            foreach (float h in new[] { .62f, 1.42f, 2.22f }) _f.With(() => _f.Turn(Stuff.Gilt, new(0, h, 0), [new(.90f, 0), new(.935f, .05f), new(.935f, .40f), new(.90f, .45f)], 28, band: Band.Lace, tall: .55f), solid: false);
        });
    }

    // Lines of flags run from the spire to the towers, the trees and poles at the platform's edge, and over the stair's foot.
    private void Prayers()
    {
        void Line(Vector3 a, Vector3 b, float sag)
        {
            _flags.Line(a, b, sag);
            Lines.Add(new(LineKind.Flags, [.. Enumerable.Range(0, 25).Select(i => a.Lerp(b, i / 24f) + Vector3.Down * sag * 4 * (i / 24f) * (1 - i / 24f))], .01f));
        }
        void Pole(Vector3 foot, float high) => _f.With(() => { _f.Tube(Stuff.Steel, [foot + Vector3.Down * .3f, foot + Vector3.Up * high], .045f, 8, .03f); _f.Ball(Stuff.Gilt, foot + Vector3.Up * (high + .06f), .075f, 0, 8, Band.Plain); });
        var spire = new Vector3(Centre.X, Crown + .1f + 13 * .60f + .35f, Centre.Y);
        Vector3 Off(Vector3 to, float r) => spire + ((to - spire) with { Y = 0 }).Normalized() * r;
        // Poles stand inside the parapet at the platform's corners.
        foreach (var (x, z, high) in new[] { (33.4f, 11.8f, 4.2f), (19.6f, 20.4f, 4.4f), (4.6f, 28.2f, 4.2f), (-11.6f, 28.4f, 4.6f), (-28.4f, 20.6f, 4.8f), (-44.2f, 8, 4.8f), (-52.4f, -10.4f, 4.6f), (-44.6f, -38, 5), (42, -16.2f, 4.6f), (37, -7.6f, 4.2f), (25.6f, -46, 5) })
        {
            var foot = new Vector3(x, 0, z);
            if (HillPlan.Outside(HillPlan.Platform, new(x, z)) > -.5f) continue;
            Pole(foot, high);
            var top = foot + Vector3.Up * (high - .08f);
            Line(Off(top, .5f), top, Roll(1.6f, 3.2f));
        }
        foreach (var to in new[] { new Vector3(18, 16.6f, -9.6f), new Vector3(8.6f, 16.6f, 16) }) Line(Off(to, .5f), to, 1.1f);
        // Low lines from pole to pole round the edge: these a monkey can reach.
        Line(new(33.4f, 4.1f, 11.8f), new(19.6f, 4.3f, 20.4f), .55f);
        Line(new(19.6f, 4.3f, 20.4f), new(4.6f, 4.1f, 28.2f), .6f);
        Line(new(4.6f, 4.1f, 28.2f), new(-11.6f, 4.5f, 28.4f), .6f);
        Line(new(-11.6f, 4.5f, 28.4f), new(-28.4f, 4.7f, 20.6f), .7f);
        // Over the upper flights and over the foot terrace.
        for (int i = 0; i < 7; i++)
        {
            float s = HillPlan.Length - 9 - i * 11.5f;
            Vector3 l = On(s, Half + 1.5f), r = On(s + (i % 2 == 0 ? 2.4f : -2.4f), -Half - 1.5f);
            Pole(l, 3.7f);
            Pole(r, 3.7f);
            Line(l + Vector3.Up * 3.62f, r + Vector3.Up * 3.62f, .42f);
        }
        float y = HillPlan.Foot;
        foreach (var (a, b) in new[] { (new Vector2(262, 36.8f), new Vector2(262, 65.2f)), (new Vector2(270, 36.2f), new Vector2(271, 64)), (new Vector2(278, 35.4f), new Vector2(279, 63.2f)) })
        {
            Pole(new(a.X, y, a.Y), 4.6f);
            Pole(new(b.X, y, b.Y), 4.6f);
            Line(new(a.X, y + 4.5f, a.Y), new(b.X, y + 4.5f, b.Y), 1.1f);
        }
        Line(new(262, y + 4.5f, 36.8f), new(279, y + 4.5f, 63.2f), 1.2f);
        Line(new(262, y + 4.5f, 65.2f), new(278, y + 4.5f, 35.4f), 1.3f);
        foreach (var (x, z, c) in new[] { (29.6f, -5.4f, 1), (28.6f, 7.8f, 2), (-24.6f, -11.8f, 0), (-14.8f, -21.4f, 4) }) { Pole(new(x, 0, z), 7.4f); _flags.Mast(new(x, 7.3f, z), c, Roll(0, Tau)); }
    }

    // Electric lamps on iron posts light the stair and the plaza after dusk.
    private void Lamps()
    {
        void Post(Vector3 foot, float yaw)
        {
            _f.In(Forge.At(foot.X, foot.Y, foot.Z, yaw), () =>
            {
                _f.With(() =>
                {
                    _f.Turn(Stuff.Iron, Vector3.Zero, [new(.11f, -.3f), new(.11f, .22f), new(.06f, .32f), new(.045f, .4f), new(.038f, 3.1f)], 10);
                    _f.Tube(Stuff.Iron, [new(0, 3.05f, 0), new(0, 3.32f, .07f), new(0, 3.42f, .3f), new(0, 3.36f, .5f)], .024f, 7);
                    _f.Turn(Stuff.Iron, new(0, 3.18f, .5f), [new(.17f, 0), new(.15f, .06f), new(.05f, .17f), new(.02f, .2f)], 14);
                });
                _f.With(() => _f.Ball(Stuff.Paint, new(0, 3.17f, .5f), .075f, 0, 10), solid: false, tint: new("fff1cf"));
            });
            _fires.Glow(Forge.At(foot.X, foot.Y, foot.Z, yaw) * new Vector3(0, 3.0f, .55f), 11, 1.5f);
        }
        for (int i = 1; i < HillPlan.Flights.Count; i += 2)
        {
            float s = HillPlan.Flights[i].From - .5f;
            int side = i % 4 == 1 ? 1 : -1;
            var p = On(s, side * (Half + Wall + .28f));
            var (_, _, square) = HillPlan.Line(s);
            Post(p, Atan2(-square.X * side, -square.Y * side));
        }
        foreach (var (x, z) in new[] { (30.2f, 9.8f), (24.2f, -12.6f), (15.6f, 23.4f), (-13.4f, 24.6f), (-21.8f, -22.4f), (2.4f, -24.8f), (-24.6f, 5.6f), (12.8f, -27.2f) })
            Post(new(x, 0, z), Atan2(Centre.X - x, Centre.Y - z));
        float y = HillPlan.Foot;
        foreach (var (x, z) in new[] { (274f, 37.2f), (266f, 63.2f), (287.4f, 58f) }) Post(new(x, y, z), Atan2(275 - x, 50 - z));
    }
}

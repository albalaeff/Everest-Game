using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>The eastern stair: 365 steps of worn stone, its sloping walls and its steel handrails.</summary>
internal sealed partial class Grounds
{
    private const float Half = HillPlan.StairWide / 2, Wall = .44f, WallHigh = .74f, RailHigh = .93f;

    private static Vector3 On(float along, float left, float up = 0) => V(HillPlan.OnStair(along, left, false)) + Vector3.Up * up;

    private void Stair()
    {
        foreach (var flight in HillPlan.Flights) Flight(flight);
        for (int i = 1; i <= HillPlan.Flights.Count; i++)
        {
            float from = HillPlan.Flights[i - 1].To, to = i == HillPlan.Flights.Count ? HillPlan.Length : HillPlan.Flights[i].From;
            if (to - from > .05f) Landing(from, to, HillPlan.Flights[i - 1].High);
        }
        foreach (int side in new[] { -1, 1 }) Balustrade(side);
        Rails();
    }

    private void Flight(HillPlan.Flight flight)
    {
        var (at, up, _) = HillPlan.Line((flight.From + flight.To) / 2);
        var start = V(HillPlan.OnStair(flight.From, 0));
        var climb = new Vector3(up.X, 0, up.Y);
        _f.In(new(new Basis(Vector3.Up.Cross(climb), Vector3.Up, climb), new(start.X, flight.Low, start.Z)), () =>
        {
            float tread = flight.Tread, rise = flight.Rise, half = Half + .02f;
            for (int i = 0; i < flight.Steps; i++)
            {
                // Each step is four to six stones, none quite level with the next. Feet have worn the two lanes hollow.
                float x = -half, z = i * tread, y = i * rise;
                int stones = _dice.Next(4, 7);
                for (int k = 0; k < stones; k++)
                {
                    float next = k == stones - 1 ? half : -half + 2 * half * (k + 1 + Roll(-.22f, .22f)) / stones;
                    float tone = Roll(.80f, 1.06f), out_ = Roll(-.008f, .006f), high = Roll(-.006f, .003f), worn = .012f * Exp(-Pow((Abs((x + next) / 2) - 1.25f) / .7f, 2));
                    float top = y + rise + high - worn, cut = .014f, a = x + .003f, b = next - .003f, front = z + out_, back = z + tread + .03f;
                    var tint = new Color(tone, tone * .99f, tone * .97f);
                    _f.With(() =>
                    {
                        _f.Quad(Stuff.Hewn, new(a, y - .02f, front), new(b, y - .02f, front), new(b, top - cut, front), new(a, top - cut, front), Vector3.Forward, .35f);
                        _f.Quad(Stuff.Hewn, new(a, top - cut, front), new(b, top - cut, front), new(b, top, front + cut), new(a, top, front + cut), Vector3.Up + Vector3.Forward);
                        _f.Quad(Stuff.Hewn, new(a, top, front + cut), new(b, top, front + cut), new(b, top, back), new(a, top, back), Vector3.Up);
                    }, solid: false, tint: tint);
                    x = next;
                }
                // What feet meet is the plain step.
                Vector3 l0 = new(-half, y - .05f, z), r0 = new(half, y - .05f, z), l1 = new(-half, y + rise - .006f, z), r1 = new(half, y + rise - .006f, z), l2 = new(-half, y + rise - .006f, z + tread + .02f), r2 = new(half, y + rise - .006f, z + tread + .02f);
                _f.Hull(l0, r0, r1);
                _f.Hull(l0, r1, l1);
                _f.Hull(l1, r1, r2);
                _f.Hull(l1, r2, l2);
            }
        });
    }

    // Stations along the stair where something bends: the ends of flights and the bends of the way.
    private static List<float> Stations(float step)
    {
        var all = new List<float> { 0, HillPlan.Length };
        foreach (var f in HillPlan.Flights) all.AddRange([f.From, f.To]);
        for (float s = step; s < HillPlan.Length; s += step) all.Add(s);
        all.Sort();
        return [.. all.Where((s, i) => i == 0 || s - all[i - 1] > .04f)];
    }

    private void Landing(float from, float to, float y)
    {
        int n = Math.Max(1, (int)Ceiling((to - from) / .8f));
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Lerp(from, to, (float)i / n), b = Mathf.Lerp(from, to, (i + 1f) / n);
            Vector3 P(float s, float left) => On(s, left) with { Y = y };
            _f.Quad(Stuff.Paving, P(a, -Half - .02f), P(a, Half + .02f), P(b, Half + .02f), P(b, -Half - .02f), Vector3.Up);
        }
    }

    private void Balustrade(int side)
    {
        var all = Stations(1.6f);
        var ledge = new List<Vector3>();
        for (int i = 0; i + 1 < all.Count; i++)
        {
            float a = all[i], b = all[i + 1];
            if (b < HillPlan.Flights[0].From - .55f) continue;
            if (b > HillPlan.Length - .3f && a > HillPlan.Length - .3f) continue;
            float Low(float s) => Min(HillPlan.Ground(N(new Vector2(On(s, side * (Half + Wall)).X, On(s, side * (Half + Wall)).Z))), HillPlan.Ramp(s)) - .5f;
            Vector3 P(float s, float off, float up) => On(s, side * (Half + off), up);
            var inward = (On(a, 0) - On(a, side)) with { Y = 0 };
            // The wall, limewashed long ago; the stone laid on it stands out a little on both sides.
            _f.Quad(Stuff.Lime, P(a, 0, -.2f), P(b, 0, -.2f), P(b, 0, WallHigh), P(a, 0, WallHigh), inward, .55f);
            _f.Quad(Stuff.Masonry, P(a, Wall, 0) with { Y = Low(a) }, P(b, Wall, 0) with { Y = Low(b) }, P(b, Wall, WallHigh), P(a, Wall, WallHigh), -inward, .6f);
            foreach (var (o0, h0, o1, h1, n) in new[]
            {
                (-.05f, WallHigh, -.05f, WallHigh + .075f, inward), (-.05f, WallHigh + .075f, -.02f, WallHigh + .10f, inward + Vector3.Up), (-.02f, WallHigh + .10f, Wall + .02f, WallHigh + .10f, Vector3.Up),
                (Wall + .02f, WallHigh + .10f, Wall + .05f, WallHigh + .075f, -inward + Vector3.Up), (Wall + .05f, WallHigh + .075f, Wall + .05f, WallHigh, -inward), (-.05f, WallHigh, 0, WallHigh, Vector3.Down), (Wall, WallHigh, Wall + .05f, WallHigh, Vector3.Down)
            })
                _f.Quad(Stuff.Hewn, P(a, o0, h0), P(b, o0, h0), P(b, o1, h1), P(a, o1, h1), n);
            if (ledge.Count == 0) ledge.Add(P(a, Wall / 2, WallHigh + .10f));
            ledge.Add(P(b, Wall / 2, WallHigh + .10f));
        }
        Lines.Add(new(LineKind.Ledge, [.. ledge], Wall / 2));
    }

    // A double rail down the middle of each flight, and one along each wall.
    private void Rails()
    {
        foreach (var f in HillPlan.Flights)
        {
            float a = f.From - .35f, b = Min(f.To + .35f, HillPlan.Length - .1f);
            float[] posts = [.. Enumerable.Range(0, Math.Max(2, (int)((b - a) / 1.75f) + 1)).Select(i => i)];
            foreach (int side in new[] { -1, 1 })
            {
                foreach (var (off, slide) in new[] { (side * HillPlan.RailGap / 2, true), (side * (Half - .16f), false) })
                {
                    Vector3[] bar = [On(f.From, off, RailHigh) - (On(f.From + .35f, off) - On(f.From, off)) with { Y = 0 }, On(f.From, off, RailHigh), On(f.To, off, RailHigh), On(b, off, RailHigh)];
                    _f.With(() =>
                    {
                        _f.Tube(Stuff.Steel, bar, .024f, 8);
                        _f.Tube(Stuff.Steel, [.. bar.Select(p => p + Vector3.Down * .42f)], .016f, 6);
                        for (int i = 0; i < posts.Length; i++)
                        {
                            float s = Mathf.Lerp(a, b, i / (posts.Length - 1f));
                            var foot = On(s, off) with { Y = HillPlan.Level(s) - .02f };
                            _f.Tube(Stuff.Steel, [foot, On(s, off, RailHigh)], .019f, 6);
                        }
                    }, solid: false);
                    if (slide) Lines.Add(new(LineKind.Rail, [.. bar.Reverse().Select(p => p + Vector3.Up * .024f)], .024f));
                }
                // One upright sheet stops a walker, which the thin bars would let through.
                Vector3 m0 = On(f.From, 0), m1 = On(f.To, 0);
                if (side == 1)
                {
                    _f.Hull(m0, m1, m1 + Vector3.Up * RailHigh);
                    _f.Hull(m0, m1 + Vector3.Up * RailHigh, m0 + Vector3.Up * RailHigh);
                }
            }
        }
    }
}

using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    /// <summary>Cut a small school bag or a taller trail pack on the dressed figure.</summary>
    internal void Satchel(float size, int style = 0)
    {
        // Capture this BEFORE the bag. Projecting a shoulder strap against the bag itself
        // sent the return path across the top of the load and left a gap over the shoulder.
        var worn = new Worn(this, .18f);
        var previous = (_dye, _weave, _tint, _prop);
        _worn = _v.Count;
        int spine = _r.Spine2;
        bool trail = size > 1;
        float shoulder = (_r.Bind[_r.Arms[0].Upper].Origin.Y + _r.Bind[_r.Arms[1].Upper].Origin.Y) / 2;
        float high = shoulder + (trail ? .005f : -.02f);
        float height = (.40f + .012f * (style % 3)) * size;
        float width = (trail ? .123f : .139f) * size;
        float depth = (trail ? .076f : .081f) * size;
        float seat = -Face(0, _r.Bind[spine].Origin.Y + .02f, -1);
        var centre = new Vector3(0, high - .5f * height, seat - depth);
        Color shell = _tint.Lightened(.045f);
        Color contrast = style % 3 == 1 ? new("424c56") : shell.Darkened(.26f);
        Color tape = new("30343c"), welt = new("525b64");
        Color accent = style % 2 == 0 ? new("e5ac51") : new("b2cbc8");

        // Horizontal sections through a stuffed bag. The base rolls under, the crown
        // narrows and tips towards the spine. The support surface faces +Z.
        Vector3 Panel(float angle, float h, float more = 0)
        {
            float foot = Min(1, h / .115f), cap = Min(1, (1 - h) / (trail ? .29f : .22f));
            float fill = Sqrt(Max(0, foot * (2 - foot) * cap * (2 - cap)));
            float side = Sin(angle), outwards = Cos(angle);
            float x = width * fill * side * (1 + .22f * outwards * outwards);
            x *= 1 - (trail ? .12f : .055f) * h + .025f * Sin(h * 12 + style);
            float z = depth * fill * outwards * (1 + .32f * side * side);
            float tuck = .003f * Sin(33 * h + 3 * side) * side * side * fill;
            return centre + new Vector3(x + side * (more + tuck), (h - .5f) * height,
                .016f * h * h - z - outwards * (more + tuck));
        }

        void Piece(Weave weave, Color color, int across, int down, float w, float h,
            Func<float, float, Vector3> point)
        {
            Use(0, weave, color);
            Weave2((u, v) => Rigid(point(u, v), spine), across, down, new(w, h), centre);
        }

        // Give the top and bottom closer rings than the sides. Align the long panel
        // seams with the warp; the two cloth edges on the spine share a whole repeat.
        static float Rise(float t) => .5f - .5f * Cos(PI * t);
        Piece(Weave.Shell, shell, 36, 18, .768f, height * 1.15f,
            (u, v) => Panel((u - .5f) * Tau, Rise(v)));

        // A curved abrasion guard. Its upper edge sweeps up under the side pockets.
        Piece(Weave.Twill, contrast, 36, 4, .768f, .075f, (u, v) =>
        {
            float a = (u - .5f) * Tau;
            return Panel(a, .001f + v * v * (.125f + .047f * Abs(Sin(a))), .003f);
        });

        // Separate stretch panels have a sewn perimeter, folded opening and room for
        // contents. Scale the pump-out with the loaded width instead of a rigid slab.
        Vector3 Pocket(int side, float u, float v)
        {
            bool front = side == 0;
            float s = 2 * u - 1;
            float angle = front ? s * (.76f + .20f * v) : side * (1.69f + s * .63f);
            float top = front ? (trail ? .59f : .53f) + .04f * s * s + .02f * s * (style % 2)
                              : .495f + .045f * s;
            float h = Mathf.Lerp(front ? .095f + .05f * s * s : .13f, top, v);
            float fullness = (1 - s * s) * Sin(v * 2.45f);
            float crease = .0028f * Sin(18 * v + 4 * s + style) * Abs(s);
            float lip = .003f + (front ? .034f : .016f) * fullness + crease;
            return Panel(angle, h, lip);
        }

        for (int side = -1; side <= 1; side++)
        {
            bool front = side == 0;
            int n = front ? 16 : 10;
            float span = front ? .26f : .145f;
            Piece(front ? Weave.Shell : Weave.Rib, front ? contrast : tape.Lightened(.075f),
                n, 8, span, .20f, (u, v) => Pocket(side, u, v));
            // Turn the rim into the opening, darkening its inside.
            Piece(Weave.Binding, tape, n, 2, span, .014f, (u, v) =>
            {
                var p = Pocket(side, u, 1);
                var d = (p - centre) with { Y = 0 };
                return p - d.Normalized() * (.018f * v * v) + Vector3.Up * (.004f * Sin(PI * v));
            });
            Piece(Weave.Binding, front ? welt : shell, n, 2, span, .011f,
                (u, v) => Pocket(side, u, .93f + .07f * v) + (front ? Vector3.Forward : Vector3.Right * side) * .002f);
        }

        // A return zipper follows the side wall up, over the crown and down the other
        // side. The two tracks meet on the same pole. The pull is seated on the tape.
        foreach (int side in new[] { -1, 1 })
        {
            Vector3 Zip(float u, float v)
            {
                float h = Rise(.48f + .52f * u);
                return Panel(side * (PI * .5f + .18f * (1 - u) * (1 - u)), h, .0035f * (1 - u))
                    + new Vector3(0, .0035f * u, (v - .5f) * .015f);
            }
            Piece(Weave.Binding, tape, 15, 4, .34f, .015f, Zip);
            Piece(Weave.Binding, welt.Lightened(.23f), 15, 1, .34f, .003f,
                (u, v) => Zip(u, .40f + .20f * v) + new Vector3(side * (1 - u), u, 0) * .0012f);

            // Side compression with a buckle and webbing keeper above the bottle pouch.
            Vector3 Cinch(float u, float v) =>
                Panel(side * (.81f + 1.64f * u), .60f + .077f * u + (v - .5f) * .038f, .006f);
            Piece(Weave.Binding, tape, 12, 2, .18f, .018f, Cinch);
            Piece(Weave.Rubber, welt, 4, 3, .027f, .025f, (u, v) =>
                Cinch(.16f + u * .14f, 1.4f * v - .2f) + Vector3.Right * side * (.002f + .005f * Sin(u * PI)));
        }

        // Bound slash pocket, a metal slider, and a coloured cord loop.
        Vector3 Slash(float u, float v) => Pocket(0, .12f + .76f * u, .79f - .1f * u + .06f * v)
            + Vector3.Forward * .003f;
        Piece(Weave.Binding, tape, 14, 2, .20f, .014f, Slash);
        var slider = Slash(.18f, .5f);
        Use(0, Weave.Steel, new("9da5aa"));
        Ball(slider, new(.009f, .007f, .006f), _ => spine, 8, 4, .67f);
        Piece(Weave.Binding, accent, 9, 2, .083f, .005f, (u, v) =>
        {
            float d = Sin(PI * u);
            return slider + new Vector3(.008f * Sin(Tau * u) + .004f * (v - .5f), -.042f * d, -.005f - .017f * d);
        });
        Piece(Weave.Binding, accent, 6, 2, .057f, .009f,
            (u, v) => Pocket(0, .40f + .20f * u, .20f + .044f * v) + Vector3.Forward * .003f);

        // A real opening under the grab loop, with both ends inside the crown.
        Piece(Weave.Binding, tape, 12, 3, .15f, .019f, (u, v) =>
            new Vector3(.055f * Cos(u * PI), high - .033f + .065f * Sin(PI * u),
                centre.Z + .043f + .019f * (v - .5f)));

        foreach (int side in new[] { -1, 1 })
            Harness(worn, side, shoulder, Panel(side * 2.56f, .82f), Panel(side * 2.27f, .18f),
                trail ? .060f : .052f, contrast, accent);
        (_dye, _weave, _tint, _prop) = previous;
    }

    // One continuous strip per side, from an upper seam on the pack over the
    // clavicle, down the chest, round the ribs and back into the bottom panel.
    // All dimensions are in bind space, with +Z towards the wearer's face.
    private void Harness(Worn worn, int side, float shoulder, Vector3 upper, Vector3 lower,
        float pad, Color panel, Color accent)
    {
        const int Back = 4, Chest = 20, Turn = 30, Hip = 45, End = 49, Across = 8;
        float shoulderX = Abs(_r.Bind[_r.Arms[side == 1 ? 0 : 1].Upper].Origin.X);
        float x = Math.Clamp(.60f * shoulderX, .105f, .127f);
        float py = shoulder - .052f;
        float pz = .5f * (worn.On(side * x, py, 1, 0).Z + worn.On(side * x, py, -1, 0).Z);
        var path = new Vector3[End + 1, Across + 1];
        var normal = new Vector3[End + 1, Across + 1];
        float Width(int i) => Mathf.Lerp(pad, .022f, Mathf.SmoothStep(24, 31, i));
        float Pad(int i) => 1 - Mathf.SmoothStep(24, 31, i);
        float Lift(int i, int j)
        {
            float v = (j - 4) * .25f;
            float foam = .007f * (1 - v * v) + (j is 1 or 7 ? .002f : 0);
            return .009f + Pad(i) * (.001f + foam + .003f * Mathf.SmoothStep(7, 1, Abs(i - Chest + 3))) - (j is 0 or Across ? .004f : 0);
        }

        for (int j = 0; j <= Across; j++)
        {
            float edge = (float)j / Across - .5f;
            for (int i = Back; i <= Chest; i++)
            {
                float t = (i - Back) / (float)(Chest - Back), a = PI * (1 - t);
                float sx = side * (x + edge * Width(i) - .008f * Cos(t * PI));
                float r = worn.Over(sx, py, pz, a, .045f) + Lift(i, j);
                normal[i, j] = new(0, Sin(a), Cos(a));
                path[i, j] = new Vector3(sx, py, pz) + normal[i, j] * r;
            }
            // Lay the pad down the chest first. Swing the narrow webbing around
            // the flank below the sleeve, rolling its width from lateral to vertical.
            for (int i = Chest + 1; i <= Turn; i++)
            {
                float t = (i - Chest) / (float)(Turn - Chest);
                float sx = side * (x + .008f - .012f * Sin(t * PI) + .014f * t * t + edge * Width(i));
                float y = py - .157f * t + edge * Width(i) * .35f * t;
                var p = worn.On(sx, y, 1, Lift(i, j), new(.004f, .005f));
                path[i, j] = p;
                normal[i, j] = new Vector3(.30f * side * t, 0, 1).Normalized();
            }
            var start = path[Turn, j];
            float from = Atan2(Abs(start.X), start.Z - pz);
            float to = Math.Clamp(Atan2(Abs(lower.X), lower.Z - pz), 2.09f, 2.56f);
            for (int i = Turn + 1; i <= Hip; i++)
            {
                float t = (i - Turn) / (float)(Hip - Turn);
                float a = Mathf.Lerp(from, to, t);
                float y = Mathf.Lerp(start.Y, lower.Y + .011f + edge * Width(i), t)
                    + edge * Width(i) * Sin(PI * t) * .55f;
                normal[i, j] = new(side * Sin(a), 0, Cos(a));
                var p = new Vector3(0, y, pz) + normal[i, j] * .078f;
                path[i, j] = worn.Clear(p, pz, Lift(i, j));
            }

            // Bury both bar tacks between the pack shell and its back padding.
            var top = upper + new Vector3(side * edge * pad, 0, -.022f);
            var bottom = lower + new Vector3(-side * .016f, edge * Width(End), -.012f);
            for (int i = 0; i < Back; i++)
            {
                path[i, j] = top.Lerp(path[Back, j], (float)i / Back);
                normal[i, j] = normal[Back, j];
            }
            for (int i = Hip + 1; i <= End; i++)
            {
                path[i, j] = path[Hip, j].Lerp(bottom, (float)(i - Hip) / (End - Hip));
                normal[i, j] = normal[Hip, j];
            }
        }

        // Bridge small hollows between the triangles of the coat. Never smooth inward
        // through the support, or apply a second loose-cloth displacement to the belt.
        for (int pass = 0; pass < 2; pass++)
        {
            var old = (Vector3[,])path.Clone();
            for (int i = Back; i <= Hip; i++)
                for (int j = 0; j <= Across; j++)
                {
                    Vector3 p = old[i, j], n = normal[i, j];
                    var d = .25f * (old[i - 1, j] + old[i + 1, j] - 2 * p);
                    path[i, j] = p + d - n * Min(0, n.Dot(d));
                }
        }

        var fit = new Vertex[End + 1, Across + 1];
        var length = new float[End + 1];
        for (int i = 0; i <= End; i++)
        {
            if (i > 0) length[i] = length[i - 1] + path[i, 4].DistanceTo(path[i - 1, 4]);
            float hold = Mathf.SmoothStep(0, Back + 1, i) * (1 - Mathf.SmoothStep(Hip - 1, End, i));
            for (int j = 0; j <= Across; j++)
            {
                var p = path[i, j];
                var on = worn.Cling(p - normal[i, j] * Lift(i, j), strap: true);
                fit[i, j] = Blend(Rigid(p, _r.Spine2), on, hold) with { At = p, Along = -1, Free = 0 };
            }
        }

        // Nearest triangles can switch abruptly between the collar, sleeve and
        // chest. Spread the bone weights in both directions over the pad before
        // copying them to the hardware. Keep its shape and both sewn ends fixed.
        var buffer = new Vertex[End + 1, Across + 1];
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 1; i < End; i++)
                for (int j = 0; j <= Across; j++)
                    buffer[i, j] = Blend(fit[i, j], Blend(fit[i - 1, j], fit[i + 1, j], .5f), .5f);
            for (int i = 1; i < End; i++)
                for (int j = 0; j <= Across; j++)
                {
                    var across = Blend(buffer[i, Math.Max(0, j - 1)], buffer[i, Math.Min(Across, j + 1)], .5f);
                    fit[i, j] = Blend(buffer[i, j], across, .5f) with { At = path[i, j], Along = -1, Free = 0 };
                }
        }

        int first = _v.Count;
        Color binding = new("2c323b");
        Use(0, Weave.Spacer, binding);
        Weave2((u, v) => fit[(int)Round(u * End), (int)Round(v * Across)],
            End, Across, new(length[End], pad), new(0, py - .14f, pz));
        for (int j = 0; j <= Across; j++)
            for (int i = 0; i <= End; i++)
            {
                int k = first + j * (End + 1) + i;
                Color strip = j switch
                {
                    0 or Across => binding,
                    1 or 7 => binding.Lightened(.17f),
                    _ => panel.Lightened(.08f)
                };
                _v[k] = _v[k] with
                {
                    Tint = binding.Lerp(strip, Pad(i)),
                    Uv = new(length[i], Width(i) * ((float)j / Across - .5f))
                };
            }

        // A stitched keeper and a ladder lock straddle the same rows of the pad.
        // Inherit its exact weights at every corner, even during a reach.
        void Hardware(int row, Color color, float lift)
        {
            Use(0, Weave.Rubber, color);
            Weave2((u, v) =>
            {
                int i = row + (int)Round(u * 2), j = (int)Round(v * Across);
                var f = fit[i, j];
                return f with { At = f.At + normal[i, j] * (.0015f + lift * Sin(PI * u)) };
            }, 2, Across, new(length[row + 2] - length[row], Width(row)), new(0, py - .14f, pz));
        }
        Hardware(22, binding.Lerp(accent, .43f), .002f);
        Hardware(28, new("535964"), .006f);
    }
}

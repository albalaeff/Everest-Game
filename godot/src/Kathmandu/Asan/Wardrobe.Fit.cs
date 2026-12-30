using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    // Horizontal sections of this wearer's sculpt, in bind space. Sample only the
    // planes a triangle spans. No shared rig is changed and no work runs per frame.
    private sealed class HeadFit
    {
        internal const int Columns = 48;
        private const float Step = .004f;
        private readonly float[][] _skin;
        private readonly float _low;
        internal readonly float Brow, Top, Z;
        private readonly float _halfWidth, _front, _back;
        internal readonly Func<float, float> Rim;
        internal Vector3 Centre => new(0, Brow, Z);

        internal HeadFit(Wardrobe w, Func<float, float> drop, bool helmet)
        {
            var head = w._r.Head;
            Z = w._r.Bind[w._r.Crown].Origin.Z + .015f;
            // Follow the original brow influences in the newly sculpted face.
            // Leave room for the highest eyebrow lift before turning past the ears.
            float eyebrow = 0, weight = 0;
            for (int i = 0; i < head.Points.Length; i++)
            {
                float y = w._v[w._body + i].At.Y;
                Top = Max(Top, y);
                float raised = head.Expression.Length > 3 * i + 2 ? head.Expression[3 * i + 2] >> 4 : 0;
                eyebrow += y * raised;
                weight += raised;
            }
            Brow = weight > 0 ? Mathf.Clamp(eyebrow / weight + .024f, Top - .094f, Top - .052f) : w._brow;
            if (helmet) Top += .005f;
            Rim = a => Brow + drop(a);
            _low = Brow - .152f;
            _skin = new float[(int)Ceiling((Top - _low) / Step) + 2][];
            for (int j = 0; j < _skin.Length; j++) _skin[j] = new float[Columns];
            Cut(head.Index, w._body);
            // The helmet has room for the compressed groom. The deployed
            // ponytail must not set the diameter of a removable shell.
            // Some source meshes are split along the hairline. Fill only missing
            // samples below the crown from the neighbouring measured sections.
            for (int j = 1; j + 1 < _skin.Length && _low + Step * j < Brow + .022f; j++)
            {
                var row = _skin[j];
                for (int i = 0; i < Columns; i++)
                {
                    if (row[i] > 0) continue;
                    float left = row[(i + Columns - 1) % Columns], right = row[(i + 1) % Columns];
                    row[i] = Min(left, right) > 0 ? (left + right) * .5f : Max(_skin[j - 1][i], _skin[j + 1][i]);
                }
            }

            if (helmet)
            {
                // Mould a rigid shell over the wearer. Local peaks such as a
                // tied lock may set the depth of the padding, never a dent
                // that runs up the outside of the helmet to its apex.
                for (int i = 0; i < Columns; i++)
                {
                    float a = (i - Columns / 2) * Tau / Columns;
                    for (float y = Rim(a); y <= Brow + .03f; y += Step)
                    {
                        float r = Skin(a, y);
                        _halfWidth = Max(_halfWidth, Abs(Sin(a)) * r);
                        _front = Max(_front, Cos(a) * r);
                        _back = Max(_back, -Cos(a) * r);
                    }
                }
            }

            void Cut(int[] triangles, int first)
            {
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    // An omitted peak must not push the new crown out over empty air.
                    if (w._hide[first + triangles[t]] && w._hide[first + triangles[t + 1]] && w._hide[first + triangles[t + 2]]) continue;
                    var p = w._v[first + triangles[t]].At;
                    var q = w._v[first + triangles[t + 1]].At;
                    var r = w._v[first + triangles[t + 2]].At;
                    int lo = Math.Max(0, (int)Ceiling((Min(p.Y, Min(q.Y, r.Y)) - _low) / Step));
                    int hi = Math.Min(_skin.Length - 1, (int)Floor((Max(p.Y, Max(q.Y, r.Y)) - _low) / Step));
                    for (int j = lo; j <= hi; j++) Worn.Section(_skin[j], p, q, r, _low + Step * j, Z);
                }
            }
        }

        internal float Skin(float a, float y)
        {
            float u = Columns * (1 + a / Tau), v = Mathf.Clamp((y - _low) / Step, 0, _skin.Length - 1);
            int i = (int)u % Columns, j = Math.Min((int)v, _skin.Length - 2);
            float Read(float[] row) => Mathf.Lerp(row[i], row[(i + 1) % Columns], u - Floor(u));
            return Mathf.Lerp(Read(_skin[j]), Read(_skin[j + 1]), v - j);
        }

        // Bridge small hollows and round the prominent folds of the ear. Never
        // smooth inwards through the measured surface.
        internal float Outer(float a, float y)
        {
            float r = Skin(a, y);
            float around = (Skin(a - Tau / Columns, y) + Skin(a + Tau / Columns, y)) * .5f;
            float along = (Skin(a, y - .008f) + Skin(a, y + .008f)) * .5f;
            return Max(r, Max(around, along));
        }

        internal float Seat(float a)
        {
            if (_halfWidth <= 0) return Outer(a, Rim(a)) + .006f;
            // The peak, lower shell and turned lining share this ellipse.
            float side = Sin(a) / (_halfWidth + .019f);
            float length = Cos(a) / ((Cos(a) > 0 ? _front : _back) + .022f);
            return 1 / Sqrt(side * side + length * length) - .021f;
        }
        internal Vector3 On(float a, float y, float r) => new(Sin(a) * r, y, Z + Cos(a) * r);
    }

    // At the nape a few millimetres of height can put a band on a different
    // side of an ear or a loose lock. Close the turned edge against the actual
    // solid triangles of both finished meshes. Opacity cards can't support it.
    private void SeatLinings(List<int> coarse, List<int> fine)
    {
        if (_lining == null) return;
        const int Stride = HeadFit.Columns + 1;
        float z = _r.Bind[_r.Crown].Origin.Z + .015f;
        for (int i = _hide.Length; i < _v.Count; i++)
        {
            if (!_v[i].InnerEdge) continue;
            var p = _v[i].At;
            var ray = new Vector2(p.X, p.Z - z).Normalized();
            float Radius(List<int> triangles)
            {
                float radius = 0;
                for (int k = 0; k < triangles.Count; k += 3)
                {
                    var a = _v[triangles[k]].At;
                    var b = _v[triangles[k + 1]].At;
                    var c = _v[triangles[k + 2]].At;
                    if (Worn.Slice(a, b, c, 1, p.Y) is not var (u, v)) continue;
                    radius = Max(radius, Worn.Meet(new(u.X, u.Z - z), new(v.X, v.Z - z), ray));
                }
                return radius;
            }
            float surface = Min(Radius(coarse), Radius(fine));
            if (surface < .015f) continue;
            float change = surface - .0015f - new Vector2(p.X, p.Z - z).Length();
            if (change >= 0) continue;
            for (int row = 0; row < 3; row++)
            {
                int index = i - row * Stride;
                var v = _v[index];
                var shift = new Vector3(ray.X, 0, ray.Y) * (change * (3 - row) / 3);
                _v[index] = v with { At = v.At + shift };
            }
        }
    }

    private HeadFit? _lining;
    private bool _removable;
    private float _headScale = 1;

    // Bind-space offsets are applied only while the rider is wearing a
    // helmet. Preserve the normal groom and long free ends when it comes off.
    private Vector3 Tuck(Vector3 p)
    {
        if (_lining == null) return Vector3.Zero;
        float a = Atan2(p.X, p.Z - _lining.Z), rim = _lining.Rim(a);
        if (p.Y < rim - .044f) return Vector3.Zero;
        float y = Min(p.Y, _lining.Top - .005f);
        float radius = Min(new Vector2(p.X, p.Z - _lining.Z).Length(), _lining.Outer(a, y) + .004f);
        return (_lining.On(a, y, radius) - p) * Mathf.SmoothStep(rim - .044f, rim, p.Y);
    }

    private float Contact(Vector3 p)
    {
        if (_lining is not { } fit) return 0;
        if (_headScale != 1)
        {
            var neck = _r.Bind[_r.Neck].Origin;
            p = neck + (p - neck) / _headScale;
        }
        float a = Atan2(p.X, p.Z - fit.Z);
        float below = fit.Rim(a) - p.Y;
        return Mathf.SmoothStep(.017f, .001f, below) * Mathf.SmoothStep(-.012f, 0, below);
    }

    private Vertex Fixed(Vector3 p) => Rigid(p, _r.Crown) with { Fitted = true };

    // The lining turns down and in from the exact first row of the crown.
    // A narrow overlap closes the seam even on a coarse temple triangle.
    private HeadFit Fit(Func<float, float> drop, bool helmet = false)
    {
        var fit = new HeadFit(this, drop, helmet);
        _lining = fit;
        _removable = helmet;
        if (!helmet)
        {
            // Tuck only opacity cards. Real scalp, ears and brows retain every
            // triangle. Keep the roots just below the seam and ease out to full hair.
            for (int i = _head; i < _hide.Length; i++)
            {
                var p = _v[i].At;
                float a = Atan2(p.X, p.Z - fit.Z), rim = fit.Rim(a);
                if (p.Y < rim - .025f) continue;
                if (p.Y > rim + .011f) _hide[i] = true;
                float y = Min(p.Y, rim + .014f);
                float r = new Vector2(p.X, p.Z - fit.Z).Length();
                float pressed = Min(r, fit.Skin(a, y) + .0015f);
                _v[i] = _v[i] with { At = fit.On(a, y, Mathf.Lerp(r, pressed, Mathf.SmoothStep(rim - .025f, rim, y))) };
            }
        }
        var saved = _tint;
        _tint = _tint.Darkened(helmet ? .58f : .34f);
        Weave2((u, v) =>
        {
            float a = (u - .5f) * Tau;
            float y = fit.Rim(a) - Sin(PI * v) * .0025f + .0015f * v;
            float outer = fit.Seat(a) + (helmet ? .021f : 0);
            float r = Mathf.Lerp(outer, fit.Skin(a, y) - .0015f, v);
            return Fixed(fit.On(a, y, r)) with { InnerEdge = v == 1 };
        }, HeadFit.Columns, 3, new(.6f, helmet ? .031f : .011f), fit.Centre + Vector3.Up * .15f);
        _tint = saved;
        return fit;
    }

    // Sample the same sectors for every layer, including the closed seam at the
    // back. Only the shape above the band varies from one style to another.
    private int _crownStart, _crownRows;
    private void Crown(HeadFit fit, int rows, Func<float, float, (float Y, float Radius)> shape)
    {
        (_crownStart, _crownRows) = (_v.Count, rows);
        Weave2((u, v) =>
        {
            float a = (u - .5f) * Tau;
            var (y, r) = shape(a, v);
            if (y <= fit.Top && v > 0) r = Max(r, fit.Outer(a, y) + .005f);
            return Fixed(fit.On(a, y, r));
        }, HeadFit.Columns, rows, new(.6f, .17f), fit.Centre);
    }

    // A sewn return along a sheet's free edge. Retain its skinning and secondary
    // movement so a folded hood or scarf end can't pull away from its own hem.
    private void Turn(int start, int n, int stride, Vector3 away, float thickness)
    {
        var saved = _tint;
        _tint = _tint.Darkened(.27f);
        Weave2((u, v) =>
        {
            var edge = _v[start + stride * Mathf.RoundToInt(n * u)];
            return edge with { At = edge.At - edge.Normal * (v * thickness) };
        }, n, 1, new(n * .014f, thickness), away);
        _tint = saved;
    }

    private static (float Y, float Radius) Rounded(HeadFit fit, float a, float v, float ease)
    {
        float angle = v * PI * .5f;
        float y = fit.Brow + (fit.Top - fit.Brow + ease) * Sin(angle);
        return (y + (fit.Rim(a) - fit.Brow) * Pow(1 - v, 3), fit.Seat(a) * Pow(Max(0, Cos(angle)), .8f));
    }

    // The elder keeper draws the same felt as the shoulder wrap over her head.
    // The back panel shares every vertex of the hood's lower outline in position,
    // then transfers to the neck and finally the actual folds on her shoulders.
    private void HeadShawl()
    {
        var worn = new Worn(this, .22f);
        var fit = Fit(a => -.101f * Mathf.SmoothStep(.72f, 1.21f, Abs(a)) - .014f * Mathf.SmoothStep(1.3f, PI, Abs(a)));
        Crown(fit, 16, (a, v) =>
        {
            var (y, r) = Rounded(fit, a, v, .014f);
            return (y, r + .006f * Sin(PI * v) * (.7f + .3f * Sin(7 * a - 2 * v)));
        });
        const int Skip = 9, Width = HeadFit.Columns - 2 * Skip;
        var neck = _r.Bind[_r.Neck].Origin;
        var support = worn.Ring(neck.Y - .038f, fit.Z, HeadFit.Columns);
        int start = _v.Count;
        Weave2((u, v) =>
        {
            int i = Skip + Mathf.RoundToInt(u * Width);
            float a = i * Tau / HeadFit.Columns;
            if (a > PI) a -= Tau;
            float y = Mathf.Lerp(fit.Rim(a), neck.Y - .038f, v);
            float baseRadius = Mathf.Clamp(support[i], .089f, .155f);
            float r = Mathf.Lerp(fit.Seat(a), baseRadius, v) + Sin(PI * v) * (.014f + .006f * Sin(9 * a + v));
            var p = fit.On(a, y, r);
            var anchor = worn.Clear(p, fit.Z, .005f);
            p = p.MoveToward(anchor, .018f * Mathf.SmoothStep(.1f, .68f, v));
            var on = Blend(Rigid(p, _r.Crown), Rigid(p, _r.Neck), Mathf.SmoothStep(.02f, .76f, v));
            if (v > .52f) on = Blend(on, worn.Cling(p, true), Mathf.SmoothStep(.52f, 1, v));
            return on with { At = p, Along = -1, Free = (int)(3 * Sin(PI * v)) };
        }, Width, 9, new(.42f, .14f), fit.Centre);
        Turn(start, 9, Width + 1, fit.Centre, .004f);
        Turn(start + Width, 9, Width + 1, fit.Centre, .004f);
    }
}

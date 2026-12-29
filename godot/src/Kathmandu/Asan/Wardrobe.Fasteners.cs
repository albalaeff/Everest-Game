using System;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    // Sample the finished surface once for each row. The tape, coil and slider all
    // share the same shell. An open jacket carries a coil on either side.
    private void Zipper(Worn worn, float low, float high, float opening, Func<float, float> gap)
    {
        var saved = (_dye, _weave, _tint);
        bool shut = opening == 0;
        Vector3 away = new(0, _waist, -.25f);
        if (shut && _weave == Weave.Quilt)
        {
            // A turned wind guard underneath the pull bridges the neck slit
            // in the source jacket and tapers back into the collar.
            Use(saved._dye, Weave.Binding, saved._tint.Darkened(.055f));
            Weave2((u, v) =>
            {
                float x = (u - .5f) * (.061f + .016f * v);
                float y = high - .044f + .078f * v - .009f * Abs(u - .5f);
                return worn.Cling(worn.On(x, y, 1, .0015f, new(.005f, .006f)));
            }, 10, 12, new(.07f, .078f), away);
        }
        for (int side = shut ? 1 : -1; side <= 1; side += 2)
        {
            float width = shut ? .024f : .016f;
            Use(saved._dye, Weave.Binding, saved._tint);
            int start = _v.Count;
            const int cols = 6, rows = 36;
            float Edge(float y) => shut ? 0 : side * (gap(y) + .001f);
            Weave2((u, v) =>
            {
                float y = Mathf.Lerp(low + .007f, high, v);
                float x = Edge(y) + (shut ? u - .5f : side * u) * width;
                float d = shut ? Abs(u - .5f) * 2 : u;
                float lift = .002f + .004f * Mathf.SmoothStep(.45f, 0, d)
                    + .002f * Mathf.SmoothStep(.85f, .64f, d);
                return worn.Cling(worn.On(x, y, 1, lift, new(.004f, .009f)));
            }, cols, rows, new(width, high - low), away);
            for (int i = start; i < _v.Count; i++)
            {
                int j = (i - start) % (cols + 1);
                int edge = shut ? Math.Abs(j - cols / 2) : j;
                var v = _v[i];
                _v[i] = edge == 0
                    ? v with { Tint = v.Tint.Darkened(.54f) }
                    : v with { Tint = v.Tint.Darkened(edge == 1 ? .37f : .13f) };
            }
            if (side < 0) continue;
            // Both rings are anchored to the same point on the garment, so that
            // a bend at the waist cannot stretch the slider into a long triangle.
            float shoulder = shut ? high - .013f : low + .058f;
            var anchor = worn.Cling(worn.On(Edge(shoulder), shoulder, 1, .011f, new(.007f, .011f)));
            Use(0, Weave.Steel, new("696965"));
            Weave2((u, v) =>
            {
                float a = Tau * u;
                var p = anchor.At + new Vector3(Cos(a) * (.006f + .0015f * v),
                    (.5f - v) * .014f, .0035f * Sin(a));
                return anchor with { At = p };
            }, 8, 2, new(.036f, .014f), anchor.At);
            Use(0, Weave.Steel, new("b0aaa0"));
            Weave2((u, v) =>
            {
                float a = Tau * u, radius = .0035f + .003f * v;
                var p = anchor.At + new Vector3(Cos(a) * radius + .003f, Sin(a) * (.01f + .003f * v) - .013f,
                    .006f - .002f * Sin(a) + .001f * v);
                return anchor with { At = p };
            }, 12, 1, new(.056f, .003f), away);
        }
        (_dye, _weave, _tint) = saved;
    }

    // Round braided cords emerge from a metal eye and taper into a crimped tip.
    // The top is captive. Only the lower part of the cord can swing away.
    private void Drawcords(Worn worn, float neck, float opening)
    {
        var saved = (_dye, _weave, _tint);
        var away = new Vector3(0, neck, -.2f);
        foreach (int side in new[] { -1, 1 })
        {
            float root = side * (.061f + opening * .77f);
            float top = neck - .071f, drop = side > 0 ? .148f : .132f;
            var eye = worn.Cling(worn.On(root, top, 1, .005f, new(.009f, .008f)));
            Use(0, Weave.Steel, new("837c71"));
            Weave2((u, v) =>
            {
                float a = u * Tau, radius = .003f + .004f * v;
                return eye with { At = eye.At + new Vector3(Cos(a) * radius, Sin(a) * radius, .002f * Sin(v * PI)) };
            }, 10, 2, new(.035f, .004f), away);
            Use(0, Weave.Binding, _tailorSeed % 2 == 0 ? new("d6c9ae") : new("423e39"));
            int start = _v.Count;
            var centre = new Vertex[17];
            for (int j = 0; j <= 16; j++)
            {
                float t = j / 16f;
                float x = root - side * (.017f * t + .005f * Sin(PI * t));
                var p = worn.On(x, top - t * drop, 1, .009f + .005f * t, new(.005f, .008f));
                centre[j] = j == 0 ? eye : worn.Cling(p) with { Free = (int)(3 * t * t) };
            }
            Weave2((u, v) =>
            {
                int row = (int)Round(v * 16);
                var pt = centre[row];
                float radius = row == 16 ? .0006f : row >= 14 ? .00365f : .0029f;
                return pt with { At = pt.At + new Vector3(radius * Cos(u * Tau), 0, radius * Sin(u * Tau)) };
            }, 6, 16, new(.018f, drop), new(root, top, eye.At.Z));
            for (int i = start + 14 * 7; i < _v.Count; i++)
                _v[i] = _v[i] with { Tint = new("2a2928") };
        }
        (_dye, _weave, _tint) = saved;
    }

    // A real pocket bag under the sloping mouth, eased into the bottom rib.
    private void SplitPocket(Worn worn, int side, float low, float gap, float chest, Color tint)
    {
        var saved = (_weave, _tint);
        _weave = Weave.Wool;
        _tint = tint;
        int first = _v.Count;
        const int width = 8, rows = 11;
        float start = gap + (gap > 0 ? .033f : .017f);
        float outside = Max(start + .055f, chest + .035f);
        Weave2((u, v) =>
        {
            float opening = Mathf.SmoothStep(.25f, .98f, v);
            float edge = Mathf.Lerp(outside, start + .034f, opening);
            float x = side * Mathf.Lerp(start, edge, u);
            float y = low + .047f + .137f * v;
            float mouth = Mathf.SmoothStep(.18f, .38f, v) * Mathf.SmoothStep(1, .85f, v);
            float lift = .002f + .007f * Sin(u * PI) * Sin(v * PI)
                + .008f * mouth * Mathf.SmoothStep(.68f, .96f, u);
            return worn.Cling(worn.On(x, y, 1, lift, new(.008f, .007f)));
        }, width, rows, new(outside - start, .137f), new(0, _waist, -.25f));
        for (int i = first; i < _v.Count; i++)
        {
            int x = (i - first) % (width + 1), y = (i - first) / (width + 1);
            if (x == width || y == rows || y == 0 || x == 0)
                _v[i] = _v[i] with { Tint = tint.Darkened(x == width ? .18f : .07f) };
        }
        (_weave, _tint) = saved;
    }

    private void VestWelts(Worn worn, float low)
    {
        var saved = (_weave, _tint);
        _weave = Weave.Binding;
        foreach (int side in new[] { -1, 1 })
        {
            _tint = saved._tint.Lightened(.055f);
            int first = _v.Count;
            Weave2((u, v) =>
            {
                float x = side * (.042f + .089f * u);
                float y = low + .062f + .012f * u + .016f * v;
                float lip = .002f + .006f * Sin(v * PI * .8f) * Sin(u * PI);
                return worn.Cling(worn.On(x, y, 1, lip, new(.006f, .005f)));
            }, 9, 3, new(.089f, .016f), new(0, _waist, -.25f));
            for (int i = first + 30; i < _v.Count; i++)
                _v[i] = _v[i] with { Tint = saved._tint.Darkened(.25f) };
        }
        (_weave, _tint) = saved;
    }
}

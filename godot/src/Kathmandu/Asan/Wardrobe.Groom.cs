using Godot;
using System.Collections.Generic;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    private void Groom(List<int> indices, int first)
    {
        int end = _v.Count;
        // Anchor the ribbons on the refined skin. Each tip inherits its root's
        // live weights so a blink carries lashes and a raised brow carries hair.
        var occupied = new HashSet<Vector3>();
        for (int i = _body; i < end; i++)
        {
            if (i == _head) i = first;
            if (i >= end) break;
            var v = _v[i];
            if (v.Weave != Weave.Plain || v.Normal.Z < .18f || !occupied.Add(v.At)) continue;
            var d = Offset(v.At);
            if (d.Z < -24 || d.Y is < -110 or > 39) continue;
            float x = Abs(v.At.X) * 1000 / _headScale;
            float side = Sign(v.At.X);
            float phase = Sin(i * 71.13f + _tailorSeed * 8.1f);
            float arch = 14.2f + 3.1f * Cos((x - 35) * .11f) - .10f * (x - 35);
            if (x is > 12 and < 55 && Abs(d.Y - arch) < 3.3f && (v.Muscles >> 20 & 15) > 0)
            {
                for (int k = 0; k < 5; k++)
                {
                    float j = k - 2;
                    var root = v with { At = v.At + new Vector3(.00041f * j, phase * j * .00028f, 0) };
                    Strand(root, BrowHair, new(side * 4.8f, .7f + phase * .64f - .083f * (x - 30) + j * .22f, .63f), .29f);
                }
            }
            if (v.Blink > .0025f && d.X is > -11 and < 13 && d.Y is > -.5f and < 6.5f &&
                d.Z > -4 && v.Normal.Z > .45f)
            {
                Strand(v, Lash, new(side * (.95f + .1f * d.X), .65f + phase, 2.2f + .48f * phase), .22f);
            }
            float mouth = d.Y + _mouthHeight * 1000;
            if (!_stubble || x < 1 || v.Normal.Z < .38f || d.Z < -16) continue;
            bool moustache = mouth is > 7 and < 15 && x < 22 && d.Z > 0;
            bool jaw = x < 53 && mouth is > -34 and < 6 && (x > 29 || mouth < -12);
            if (!moustache && !jaw) continue;
            Strand(v, Whisker, new(side * (.62f + .48f * phase), moustache ? -3.4f : -1.5f, .9f), .32f);
        }

        void Strand(Vertex root, Weave type, Vector3 comb, float width)
        {
            int start = _v.Count;
            var n = root.Normal;
            float scale = _headScale * .001f;
            var axis = comb.Slide(n);
            var across = n.Cross(axis).Normalized() * (width * scale);
            if (across.LengthSquared() < 1e-12f) return;
            var bend = axis * scale;
            var a = root.At + n * (.06f * scale);
            var b = a + bend * .48f + n * (.68f * scale);
            var c = a + bend + n * (comb.Z * scale);
            var hair = root with { Weave = type };
            _v.Add(hair with { At = a - across });
            _v.Add(hair with { At = a + across });
            _v.Add(hair with { At = b - across * .62f });
            _v.Add(hair with { At = b + across * .62f });
            _v.Add(hair with { At = c });
            indices.AddRange([start, start + 1, start + 2, start + 1, start + 3, start + 2, start + 2, start + 3, start + 4]);
        }
    }
}

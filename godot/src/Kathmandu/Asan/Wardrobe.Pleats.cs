using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    private char _cut;
    private int _tailorSeed;

    // Work on the actual rings before calculating normals. A wrap is gathered high on
    // one side. Its outer leaf falls almost straight down, while the fullness behind
    // it fans out below the knees. Keep the first ring tucked into the belt.
    private void TailorFall(int[,] grid, float centre, float top, float hem, bool close, bool slit)
    {
        bool robe = _cut == 'm', sari = _cut is 's' or 'e';
        bool sash = close && robe;
        bool wrapped = !close && !slit && (robe || sari);
        bool waistcoat = close && _cut is 'w' or 'd' && Abs(hem - _waist + .13f) < .002f;
        if (!sash && !waistcoat && top - hem < .2f) return;
        int end = grid.GetLength(0) - 1;
        float phase = (_tailorSeed % 7) * .47f;
        for (int k = 1; k <= end; k++)
        {
            float t = (float)k / end;
            for (int s = 0; s <= Around; s++)
            {
                int index = grid[k, s];
                var v = _v[index];
                var p = v.At;
                int col = s - Around / 2;
                float a = col * Tau / Around;
                var outward = new Vector3(Sin(a), 0, Cos(a));
                float tuck = Mathf.SmoothStep(0, .16f, t);
                if (sash)
                {
                    // Two ridges from winding the cloth, one crossing the other.
                    float wind = .5f + .5f * Cos(t * Tau * 2 + .87f * Sin(a + phase));
                    p += outward * (.005f * wind + .002f);
                    p.Y += t * (.009f * Sin(a + phase) + .004f * Sin(3 * a));
                    v.Tint = v.Tint.Darkened(.14f * (1 - wind));
                }
                else if (waistcoat)
                {
                    // Paired points beneath the last button. Rise under the arms.
                    p.Y += t * t * (.016f * Sin(a) * Sin(a) + (col == 0 ? .017f : 0)
                        - .018f * Mathf.SmoothStep(.47f, 0, Abs(Abs(a) - .46f)));
                    if (k == end) v.Tint = v.Tint.Darkened(.11f);
                }
                else
                {
                    float fan = a * 5 + .46f * Sin(2 * a + phase) + phase + .6f * t;
                    float pull = Sin(fan) * .5f + .5f;
                    float crease = 1 - pull;
                    float release = Mathf.SmoothStep(0, .36f, top - p.Y);
                    float slack = (wrapped ? .013f : .007f) * pull * (.4f + .6f * release);
                    if (wrapped)
                    {
                        // Bias the tuck towards one hip. Its ridge and dark return
                        // are part of one skin, so they cannot exchange depth.
                        int step = col - (robe ? 2 : -1);
                        if (step == 0) slack += .015f - .005f * t;
                        if (step == 1) crease += 1.05f;
                        if (step == -1 && robe) slack += .006f;
                        float hip = Mathf.SmoothStep(1.55f, .04f, Abs(a - .48f));
                        float diagonal = .5f + .5f * Sin(44 * (top - p.Y) + a * 4.2f);
                        slack += .011f * diagonal * hip * (1 - release);
                        crease += (1 - diagonal) * hip * (1 - release);
                    }
                    p += outward * tuck * slack;
                    p.Y += t * t * (.004f * pull + .006f * Sin(a * 2 + phase));
                    v.Tint = v.Tint.Darkened(tuck * (.098f * crease + (k == end ? .075f : 0)));
                    if (!close)
                    {
                        // A narrow folded return moves with the cloth to either side.
                        float loose = Mathf.SmoothStep(.36f, .025f, p.Y - hem);
                        v.Free = (int)Round((robe ? 9 : 11) * loose * (.86f + .14f * pull));
                    }
                }
                // Keep the rear seam coincident, right down to the motion channel.
                if (s == Around)
                {
                    var left = _v[grid[k, 0]];
                    p = left.At;
                    v.Free = left.Free;
                    v.Tint = left.Tint;
                }
                _v[index] = v with { At = p };
            }
        }
    }

    // Roll the lower edge inwards. Reuse the hem's exact skinning and drag so it
    // stays sewn when the leg lifts. The inside is a separate, shaded selvedge.
    private void TurnUnder(int[,] grid, float centre)
    {
        int end = grid.GetLength(0) - 1;
        int first = _i.Count, start = _v.Count;
        for (int s = 0; s <= Around; s++)
        {
            var v = _v[grid[end, s]];
            var inward = new Vector3(-v.At.X, 0, centre - v.At.Z).Normalized();
            _v.Add(v);
            _v.Add(v with { At = v.At + inward * .0035f + Vector3.Up * .001f,
                Uv = v.Uv + Vector2.Down * .004f, Tint = v.Tint.Darkened(.13f) });
            _v.Add(v with { At = v.At + inward * .005f + Vector3.Up * .011f,
                Uv = v.Uv + Vector2.Down * .014f, Tint = v.Tint.Darkened(.21f) });
            if (s == 0) continue;
            int a = start + 3 * (s - 1);
            for (int j = a; j < a + 2; j++)
                _i.AddRange([j, j + 3, j + 1, j + 1, j + 3, j + 4]);
        }
        Shade(first, new(0, _crotch, centre));
    }
}

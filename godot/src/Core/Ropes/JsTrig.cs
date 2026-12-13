using System;

namespace Everest.Core.Ropes;

/// <summary>
/// V8's <c>Math.sin</c>, <c>Math.cos</c>, <c>Math.exp</c> and <c>Math.pow</c> (#453): fdlibm's, as V8 carries it in
/// <c>base/ieee754.cc</c>, which now and then lands a last bit apart from the C library's that
/// C#'s <c>Math.Sin</c> calls. The wind on a rope is a sine of the clock, and a rope hanging on its
/// own swings chaotically: one bit apart, it hangs centimetres apart a few seconds on. So the
/// ropes' wind is worked out with these, to swing as today's game swings them. Past 2¹⁹·π/2
/// (about 9½ days of the picture's clock) the reduction falls back to C#'s own.
/// </summary>
public static class JsTrig
{
    private const double Half = 0.5;
    private const double S1 = -1.66666666666666324348e-01;
    private const double S2 = 8.33333333332248946124e-03;
    private const double S3 = -1.98412698298579493134e-04;
    private const double S4 = 2.75573137070700676789e-06;
    private const double S5 = -2.50507602534068634195e-08;
    private const double S6 = 1.58969099521155010221e-10;
    private const double C1 = 4.16666666666666019037e-02;
    private const double C2 = -1.38888888888741095749e-03;
    private const double C3 = 2.48015872894767294178e-05;
    private const double C4 = -2.75573143513906633035e-07;
    private const double C5 = 2.08757232129817482790e-09;
    private const double C6 = -1.13596475577881948265e-11;
    private const double InvPio2 = 6.36619772367581382433e-01;
    private const double Pio2_1 = 1.57079632673412561417e+00;
    private const double Pio2_1t = 6.07710050650619224932e-11;
    private const double Pio2_2 = 6.07710050630396597660e-11;
    private const double Pio2_2t = 2.02226624879595063154e-21;
    private const double Pio2_3 = 2.02226624871116645580e-21;
    private const double Pio2_3t = 8.47842766036889956997e-32;

    private static readonly int[] Npio2Hw =
    [
        0x3FF921FB, 0x400921FB, 0x4012D97C, 0x401921FB, 0x401F6A7A, 0x4022D97C,
        0x4025FDBB, 0x402921FB, 0x402C463A, 0x402F6A7A, 0x4031475C, 0x4032D97C,
        0x40346B9C, 0x4035FDBB, 0x40378FDB, 0x403921FB, 0x403AB41B, 0x403C463A,
        0x403DD85A, 0x403F6A7A, 0x40407E4C, 0x4041475C, 0x4042106C, 0x4042D97C,
        0x4043A28C, 0x40446B9C, 0x404534AC, 0x4045FDBB, 0x4046C6CB, 0x40478FDB,
        0x404858EB, 0x404921FB,
    ];

    /// <summary>V8's <c>Math.sin</c>.</summary>
    public static double Sin(double x)
    {
        var ix = High(x) & 0x7FFFFFFF;
        if (ix <= 0x3FE921FB)
        {
            return KernelSin(x, 0, false);
        }
        if (ix >= 0x7FF00000)
        {
            return x - x;
        }
        if (!Reduce(x, out var y0, out var y1, out var n))
        {
            return Math.Sin(x);
        }
        return (n & 3) switch
        {
            0 => KernelSin(y0, y1, true),
            1 => KernelCos(y0, y1),
            2 => -KernelSin(y0, y1, true),
            _ => -KernelCos(y0, y1),
        };
    }

    /// <summary>V8's <c>Math.cos</c>.</summary>
    public static double Cos(double x)
    {
        var ix = High(x) & 0x7FFFFFFF;
        if (ix <= 0x3FE921FB)
        {
            return KernelCos(x, 0);
        }
        if (ix >= 0x7FF00000)
        {
            return x - x;
        }
        if (!Reduce(x, out var y0, out var y1, out var n))
        {
            return Math.Cos(x);
        }
        return (n & 3) switch
        {
            0 => KernelCos(y0, y1),
            1 => -KernelSin(y0, y1, true),
            2 => -KernelCos(y0, y1),
            _ => KernelSin(y0, y1, true),
        };
    }

    private const double ExpOverflow = 7.09782712893383973096e+02;
    private const double ExpUnderflow = -7.45133219101941108420e+02;
    private const double Ln2Hi = 6.93147180369123816490e-01;
    private const double Ln2Lo = 1.90821492927058770002e-10;
    private const double InvLn2 = 1.44269504088896338700e+00;
    private const double P1 = 1.66666666666666019037e-01;
    private const double P2 = -2.77777777770155933842e-03;
    private const double P3 = 6.61375632143793436117e-05;
    private const double P4 = -1.65339022054652515390e-06;
    private const double P5 = 4.13813679705723846039e-08;
    private const double TwoM1000 = 9.33263618503218878990e-302;
    private const double Two1023 = 8.988465674311579539e307;

    /// <summary>V8's <c>Math.exp</c>: fdlibm's, with V8's own <c>exp(1)</c>.</summary>
    public static double Exp(double x)
    {
        var bits = BitConverter.DoubleToInt64Bits(x);
        var hx = (uint)(bits >> 32);
        var xsb = (int)((hx >> 31) & 1);
        hx &= 0x7FFFFFFF;
        double hi = 0, lo = 0;
        var k = 0;
        if (hx >= 0x40862E42)
        {
            if (hx >= 0x7FF00000)
            {
                var lx = (uint)bits;
                return ((hx & 0xFFFFF) | lx) != 0 ? x + x : xsb == 0 ? x : 0.0;
            }
            if (x > ExpOverflow)
            {
                return double.PositiveInfinity;
            }
            if (x < ExpUnderflow)
            {
                return 0;
            }
        }
        if (hx > 0x3FD62E42)
        {
            if (hx < 0x3FF0A2B2)
            {
                if (x == 1.0)
                {
                    return Math.E;
                }
                hi = x - (xsb == 0 ? Ln2Hi : -Ln2Hi);
                lo = xsb == 0 ? Ln2Lo : -Ln2Lo;
                k = 1 - xsb - xsb;
            }
            else
            {
                k = (int)(InvLn2 * x + (xsb == 0 ? 0.5 : -0.5));
                double t = k;
                hi = x - t * Ln2Hi;
                lo = t * Ln2Lo;
            }
            x = hi - lo;
        }
        else if (hx < 0x3E300000)
        {
            return 1 + x;
        }
        var tt = x * x;
        var twopk = BitConverter.Int64BitsToDouble((long)(k >= -1021 ? 0x3FF00000 + (k << 20) : 0x3FF00000 + ((k + 1000) << 20)) << 32);
        var c = x - tt * (P1 + tt * (P2 + tt * (P3 + tt * (P4 + tt * P5))));
        if (k == 0)
        {
            return 1 - ((x * c) / (c - 2.0) - x);
        }
        var y = 1 - ((lo - (x * c) / (2.0 - c)) - hi);
        if (k >= -1021)
        {
            return k == 1024 ? y * 2.0 * Two1023 : y * twopk;
        }
        return y * twopk * TwoM1000;
    }


    /// <summary>V8's <c>Math.pow</c>: fdlibm's <c>__ieee754_pow</c>.</summary>
    public static double Pow(double x, double y)
    {
        const double two53 = 9007199254740992.0, huge = 1.0e300, tiny = 1.0e-300;
        const double L1 = 5.99999999999994648725e-01, L2 = 4.28571428578550184252e-01, L3 = 3.33333329818377432918e-01;
        const double L4 = 2.72728123808534006489e-01, L5 = 2.30660745775561754067e-01, L6 = 2.06975017800338417784e-01;
        const double lg2 = 6.93147180559945286227e-01, lg2H = 6.93147182464599609375e-01, lg2L = -1.90465429995776804525e-09;
        const double ovt = 8.0085662595372944372e-17;
        const double cp = 9.61796693925975554329e-01, cpH = 9.61796700954437255859e-01, cpL = -7.02846165095275826516e-09;
        const double ivln2 = 1.44269504088896338700e+00, ivln2H = 1.44269502162933349609e+00, ivln2L = 1.92596299112661746887e-08;
        ReadOnlySpan<double> bp = [1.0, 1.5];
        ReadOnlySpan<double> dpH = [0.0, 5.84962487220764160156e-01];
        ReadOnlySpan<double> dpL = [0.0, 1.35003920212974897128e-08];
        var hx = High(x);
        var lx = Low(x);
        var hy = High(y);
        var ly = Low(y);
        var ix = hx & 0x7fffffff;
        var iy = hy & 0x7fffffff;
        if ((iy | (int)ly) == 0)
        {
            return 1;
        }
        if (ix > 0x7ff00000 || (ix == 0x7ff00000 && lx != 0) || iy > 0x7ff00000 || (iy == 0x7ff00000 && ly != 0))
        {
            return x + y;
        }
        var yisint = 0;
        if (hx < 0)
        {
            if (iy >= 0x43400000)
            {
                yisint = 2;
            }
            else if (iy >= 0x3ff00000)
            {
                var k0 = (iy >> 20) - 0x3ff;
                if (k0 > 20)
                {
                    var j0 = ly >> (52 - k0);
                    if ((j0 << (52 - k0)) == ly)
                    {
                        yisint = 2 - (int)(j0 & 1);
                    }
                }
                else if (ly == 0)
                {
                    var j0 = iy >> (20 - k0);
                    if ((j0 << (20 - k0)) == iy)
                    {
                        yisint = 2 - (j0 & 1);
                    }
                }
            }
        }
        if (ly == 0)
        {
            if (iy == 0x7ff00000)
            {
                if (((ix - 0x3ff00000) | (int)lx) == 0)
                {
                    return y - y;
                }
                if (ix >= 0x3ff00000)
                {
                    return hy >= 0 ? y : 0;
                }
                return hy < 0 ? -y : 0;
            }
            if (iy == 0x3ff00000)
            {
                return hy < 0 ? 1 / x : x;
            }
            if (hy == 0x40000000)
            {
                return x * x;
            }
            if (hy == 0x3fe00000 && hx >= 0)
            {
                return Math.Sqrt(x);
            }
        }
        var ax = Math.Abs(x);
        if (lx == 0 && (ix == 0x7ff00000 || ix == 0 || ix == 0x3ff00000))
        {
            var z0 = ax;
            if (hy < 0)
            {
                z0 = 1 / z0;
            }
            if (hx < 0)
            {
                if (((ix - 0x3ff00000) | yisint) == 0)
                {
                    z0 = (z0 - z0) / (z0 - z0);
                }
                else if (yisint == 1)
                {
                    z0 = -z0;
                }
            }
            return z0;
        }
        var n = (int)((uint)hx >> 31) - 1;
        if ((n | yisint) == 0)
        {
            return (x - x) / (x - x);
        }
        var s = 1.0;
        if ((n | (yisint - 1)) == 0)
        {
            s = -1.0;
        }
        double t1, t2, t, u, v, w, z, r, pH, pL;
        int i, j, k;
        if (iy > 0x41e00000)
        {
            if (iy > 0x43f00000)
            {
                if (ix <= 0x3fefffff)
                {
                    return hy < 0 ? huge * huge : tiny * tiny;
                }
                if (ix >= 0x3ff00000)
                {
                    return hy > 0 ? huge * huge : tiny * tiny;
                }
            }
            if (ix < 0x3fefffff)
            {
                return hy < 0 ? s * huge * huge : s * tiny * tiny;
            }
            if (ix > 0x3ff00000)
            {
                return hy > 0 ? s * huge * huge : s * tiny * tiny;
            }
            t = ax - 1;
            w = t * t * (0.5 - t * (3.3333333333333331e-01 - t * 0.25));
            u = ivln2H * t;
            v = t * ivln2L - w * ivln2;
            t1 = WithLow(u + v, 0);
            t2 = v - (t1 - u);
        }
        else
        {
            n = 0;
            if (ix < 0x00100000)
            {
                ax *= two53;
                n -= 53;
                ix = High(ax);
            }
            n += (ix >> 20) - 0x3ff;
            j = ix & 0x000fffff;
            ix = j | 0x3ff00000;
            if (j <= 0x3988E)
            {
                k = 0;
            }
            else if (j < 0xBB67A)
            {
                k = 1;
            }
            else
            {
                k = 0;
                n += 1;
                ix -= 0x00100000;
            }
            ax = WithHigh(ax, ix);
            u = ax - bp[k];
            v = 1 / (ax + bp[k]);
            var ss = u * v;
            var sH = WithLow(ss, 0);
            var tH = WithHigh(0, ((ix >> 1) | 0x20000000) + 0x00080000 + (k << 18));
            var tL = ax - (tH - bp[k]);
            var sL = v * ((u - sH * tH) - sH * tL);
            var s2 = ss * ss;
            r = s2 * s2 * (L1 + s2 * (L2 + s2 * (L3 + s2 * (L4 + s2 * (L5 + s2 * L6)))));
            r += sL * (sH + ss);
            s2 = sH * sH;
            tH = WithLow(3 + s2 + r, 0);
            tL = r - ((tH - 3) - s2);
            u = sH * tH;
            v = sL * tH + tL * ss;
            pH = WithLow(u + v, 0);
            pL = v - (pH - u);
            var zH = cpH * pH;
            var zL = cpL * pH + pL * cp + dpL[k];
            t = n;
            t1 = WithLow(((zH + zL) + dpH[k]) + t, 0);
            t2 = zL - (((t1 - t) - dpH[k]) - zH);
        }
        var y1 = WithLow(y, 0);
        pL = (y - y1) * t1 + y * t2;
        pH = y1 * t1;
        z = pL + pH;
        j = High(z);
        i = (int)Low(z);
        if (j >= 0x40900000)
        {
            if (((j - 0x40900000) | i) != 0 || pL + ovt > z - pH)
            {
                return s * huge * huge;
            }
        }
        else if ((j & 0x7fffffff) >= 0x4090cc00)
        {
            if (((j - unchecked((int)0xc090cc00)) | i) != 0 || pL <= z - pH)
            {
                return s * tiny * tiny;
            }
        }
        i = j & 0x7fffffff;
        k = (i >> 20) - 0x3ff;
        n = 0;
        if (i > 0x3fe00000)
        {
            n = j + (0x00100000 >> (k + 1));
            k = ((n & 0x7fffffff) >> 20) - 0x3ff;
            t = WithHigh(0, n & ~(0x000fffff >> k));
            n = ((n & 0x000fffff) | 0x00100000) >> (20 - k);
            if (j < 0)
            {
                n = -n;
            }
            pH -= t;
        }
        t = WithLow(pL + pH, 0);
        u = t * lg2H;
        v = (pL - (t - pH)) * lg2 + t * lg2L;
        z = u + v;
        w = v - (z - u);
        t = z * z;
        t1 = z - t * (P1 + t * (P2 + t * (P3 + t * (P4 + t * P5))));
        // V8's own grouping (base/ieee754.cc), not fdlibm's (z·t1)/(t1 − 2) − (w + z·w): Math.pow
        // follows it, a last bit or two from the true power now and then.
        r = (z * t1) / ((t1 - 2) - (w + z * w));
        z = 1 - (r - z);
        j = High(z);
        j += n << 20;
        z = (j >> 20) <= 0 ? Math.ScaleB(z, n) : WithHigh(z, j);
        return s * z;
    }

    private static uint Low(double x) => (uint)BitConverter.DoubleToInt64Bits(x);

    private static double WithLow(double x, uint low) =>
        BitConverter.Int64BitsToDouble((BitConverter.DoubleToInt64Bits(x) & unchecked((long)0xFFFFFFFF00000000)) | low);

    private static double WithHigh(double x, int high) =>
        BitConverter.Int64BitsToDouble(((long)high << 32) | (BitConverter.DoubleToInt64Bits(x) & 0xFFFFFFFFL));

    private static int High(double x) => (int)(BitConverter.DoubleToInt64Bits(x) >> 32);

    private static double KernelSin(double x, double y, bool tail)
    {
        var ix = High(x) & 0x7FFFFFFF;
        if (ix < 0x3E400000 && (int)x == 0)
        {
            return x;
        }
        var z = x * x;
        var v = z * x;
        var r = S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)));
        return tail ? x - ((z * (Half * y - v * r) - y) - v * S1) : x + v * (S1 + z * r);
    }

    private static double KernelCos(double x, double y)
    {
        var ix = High(x) & 0x7FFFFFFF;
        if (ix < 0x3E400000 && (int)x == 0)
        {
            return 1;
        }
        var z = x * x;
        var r = z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
        if (ix < 0x3FD33333)
        {
            return 1 - (0.5 * z - (z * r - x * y));
        }
        var qx = ix > 0x3FE90000 ? 0.28125 : BitConverter.Int64BitsToDouble((long)(ix - 0x00200000) << 32);
        var iz = 0.5 * z - qx;
        var a = 1 - qx;
        return a - (iz - (z * r - x * y));
    }

    /// <summary>fdlibm's <c>__ieee754_rem_pio2</c> for arguments up to 2¹⁹·π/2: <paramref name="x"/>
    /// less <paramref name="n"/> quarter turns, as a head and a tail. False past that.</summary>
    private static bool Reduce(double x, out double y0, out double y1, out int n)
    {
        var hx = High(x);
        var ix = hx & 0x7FFFFFFF;
        if (ix < 0x4002D97C)
        {
            double z;
            if (hx > 0)
            {
                z = x - Pio2_1;
                if (ix != 0x3FF921FB)
                {
                    y0 = z - Pio2_1t;
                    y1 = (z - y0) - Pio2_1t;
                }
                else
                {
                    z -= Pio2_2;
                    y0 = z - Pio2_2t;
                    y1 = (z - y0) - Pio2_2t;
                }
                n = 1;
                return true;
            }
            z = x + Pio2_1;
            if (ix != 0x3FF921FB)
            {
                y0 = z + Pio2_1t;
                y1 = (z - y0) + Pio2_1t;
            }
            else
            {
                z += Pio2_2;
                y0 = z + Pio2_2t;
                y1 = (z - y0) + Pio2_2t;
            }
            n = -1;
            return true;
        }
        if (ix > 0x413921FB)
        {
            y0 = y1 = 0;
            n = 0;
            return false;
        }
        var t = Math.Abs(x);
        n = (int)(t * InvPio2 + Half);
        double fn = n;
        var r = t - fn * Pio2_1;
        var w = fn * Pio2_1t;
        if (n < 32 && ix != Npio2Hw[n - 1])
        {
            y0 = r - w;
        }
        else
        {
            var j = ix >> 20;
            y0 = r - w;
            var i = j - ((High(y0) >> 20) & 0x7FF);
            if (i > 16)
            {
                t = r;
                w = fn * Pio2_2;
                r = t - w;
                w = fn * Pio2_2t - ((t - r) - w);
                y0 = r - w;
                i = j - ((High(y0) >> 20) & 0x7FF);
                if (i > 49)
                {
                    t = r;
                    w = fn * Pio2_3;
                    r = t - w;
                    w = fn * Pio2_3t - ((t - r) - w);
                    y0 = r - w;
                }
            }
        }
        y1 = (r - y0) - w;
        if (hx < 0)
        {
            y0 = -y0;
            y1 = -y1;
            n = -n;
        }
        return true;
    }
}

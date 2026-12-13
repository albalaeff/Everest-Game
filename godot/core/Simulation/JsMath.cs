namespace Everest.Simulation;

/// <summary>
/// What JavaScript's numbers do that C#'s don't by themselves (#399), so a seed gives the same
/// expedition in both games, to the last digit (docs/conventions/simulation-core.md → The same
/// result everywhere). The four operations and the square root round alike in both; these are
/// the rest the core uses: <c>Math.round</c>, which takes a half up where <see cref="Math.Round(double)"/>
/// takes it to the even, <c>Math.sign</c>, and the 32-bit words of <c>|</c>, <c>^</c> and
/// <c>&gt;&gt;&gt;</c>.
/// </summary>
public static class JsMath
{
    private const double Words = 4294967296.0;

    /// <summary>JavaScript's <c>Math.round</c>: the nearest whole number, a half going up, toward
    /// +∞, and a number from −½ up to nought going to −0.</summary>
    public static double Round(double x)
    {
        if (!double.IsFinite(x))
        {
            return x;
        }
        if (x < 0 && x >= -0.5)
        {
            return -0.0;
        }
        var floor = Math.Floor(x);
        return x - floor >= 0.5 ? floor + 1 : floor;
    }

    /// <summary>JavaScript's <c>Math.sign</c>: −1, 1, or the nought or NaN it was given.</summary>
    public static double Sign(double x) => x > 0 ? 1 : x < 0 ? -1 : x;

    /// <summary>JavaScript's <c>ToInt32</c>, what <c>x | 0</c> gives: the whole number's low 32 bits,
    /// signed; nought for NaN and the infinities.</summary>
    public static int ToInt32(double x)
    {
        if (!double.IsFinite(x))
        {
            return 0;
        }
        var whole = Math.Truncate(x);
        var low = whole - Math.Floor(whole / Words) * Words;
        return unchecked((int)(uint)low);
    }

    /// <summary>JavaScript's <c>ToUint32</c>, what <c>x &gt;&gt;&gt; 0</c> gives.</summary>
    public static uint ToUint32(double x) => unchecked((uint)ToInt32(x));
}

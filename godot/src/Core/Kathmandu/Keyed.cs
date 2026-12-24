using System;

namespace Everest.Core.Kathmandu;

/// <summary>A value drawn through its keys as an animator's curve: it stands still at a turn, never goes past
/// one, and runs on evenly between keys that lead the same way.</summary>
internal sealed class Keyed
{
    private readonly float[] _t, _v, _slope;

    internal Keyed(params (float Time, float Value)[] keys)
    {
        int n = keys.Length;
        (_t, _v, _slope) = (new float[n], new float[n], new float[n]);
        for (int i = 0; i < n; i++) (_t[i], _v[i]) = keys[i];
        for (int i = 1; i < n - 1; i++)
        {
            float a = _t[i] - _t[i - 1], b = _t[i + 1] - _t[i];
            float before = (_v[i] - _v[i - 1]) / a, after = (_v[i + 1] - _v[i]) / b;
            // Fritsch and Butland: the harmonic mean keeps the curve inside its keys.
            if (before * after > 0) _slope[i] = 3 * (a + b) / ((2 * b + a) / before + (b + 2 * a) / after);
        }
    }

    internal float At(float time)
    {
        if (time <= _t[0]) return _v[0];
        if (time >= _t[^1]) return _v[^1];
        int i = 1;
        while (time > _t[i]) i++;
        float wide = _t[i] - _t[i - 1], s = (time - _t[i - 1]) / wide, r = 1 - s;
        return _v[i - 1] * (1 + 2 * s) * r * r + _v[i] * s * s * (3 - 2 * s)
            + wide * (_slope[i - 1] * s * r * r - _slope[i] * s * s * r);
    }
}

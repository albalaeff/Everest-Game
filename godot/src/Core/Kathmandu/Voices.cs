using System;

namespace Everest.Core.Kathmandu;

/// <summary>A few voices for the many things that sound, such as the wheels in a wall. The loudest at the ear have one each. A
/// voice stays with its thing until that falls silent or another is clearly louder, and it is faded out before it moves.</summary>
internal sealed class Voices
{
    /// <summary>What is too quiet to have a voice, and how much louder something else has to be to take one over.</summary>
    internal const float Quiet = .008f, Louder = 1.5f;
    // Seconds to come and to go.
    private const float Rise = .1f, Fall = .25f;

    /// <summary>Which thing it sounds for, or -1, and how far it has come up, nought to one.</summary>
    internal readonly record struct Voice(int Thing, float Level);

    private readonly Voice[] _all;
    private float[] _much = [];

    internal Voices(int count) => Array.Fill(_all = new Voice[count], new(-1, 0));

    internal ReadOnlySpan<Voice> All => _all;

    /// <summary>Loud says how loud each thing would be at the ear, one being loudest. Things keep their numbers, and more may come.</summary>
    internal void Step(float dt, ReadOnlySpan<float> loud)
    {
        if (_much.Length < loud.Length) Array.Resize(ref _much, loud.Length * 2);
        var much = _much.AsSpan(0, loud.Length);
        loud.CopyTo(much);
        foreach (var voice in _all) if (voice.Thing >= 0 && voice.Thing < much.Length) much[voice.Thing] *= Louder;
        Span<int> wanted = stackalloc int[_all.Length];
        int n = 0;
        for (; n < wanted.Length; much[wanted[n++]] = 0)
        {
            int best = -1;
            for (int i = 0; i < much.Length; i++) if (much[i] >= Quiet * Louder && (best < 0 || much[i] > much[best])) best = i;
            if (best < 0) break;
            wanted[n] = best;
        }
        wanted = wanted[..n];
        foreach (ref var voice in _all.AsSpan())
        {
            if (voice.Thing < 0) continue;
            float level = wanted.Contains(voice.Thing) ? Math.Min(1, voice.Level + dt / Rise) : Math.Max(0, voice.Level - dt / Fall);
            voice = level > 0 ? voice with { Level = level } : new(-1, 0);
        }
        foreach (int thing in wanted)
        {
            if (Of(thing) >= 0) continue;
            int free = Of(-1);
            if (free < 0) return;
            _all[free] = new(thing, 0);
        }
    }

    /// <summary>The voice that sounds for a thing, or -1.</summary>
    internal int Of(int thing)
    {
        for (int i = 0; i < _all.Length; i++) if (_all[i].Thing == thing) return i;
        return -1;
    }
}

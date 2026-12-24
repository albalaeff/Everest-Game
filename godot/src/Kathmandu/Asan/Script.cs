using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What happens to a thing at one frame of a gesture.</summary>
internal enum Act
{
    /// <summary>The hand closes on it where it lies.</summary>
    Grab,
    /// <summary>It is set down at a place, and let go.</summary>
    Put,
    /// <summary>It is let go over a bag, and falls in.</summary>
    Drop,
    /// <summary>It comes up in the hand out of a basket, a tray or a pocket.</summary>
    Take,
    /// <summary>It goes out of sight under the hand, or under a lid.</summary>
    Stow,
    /// <summary>Tea begins to run, or stops.</summary>
    Run, Stop
}

internal readonly record struct Cue(int Frame, Act Act, int Hand, int Ware, int Place);

/// <summary>A gesture staged for one build of figure.</summary>
internal sealed class Staged(Transform3D[][] frames, Cue[] cues)
{
    internal readonly Transform3D[][] Frames = frames;
    internal readonly Cue[] Cues = cues;
}

/// <summary>A gesture as a list of where each hand is by when. Hands ease from point to point and stop on
/// what they touch; the back, the hips and the eyes follow from that (see <see cref="Acting"/>).</summary>
internal sealed class Script(float length, bool sits = false)
{
    internal readonly record struct Key(float At, Vector3 P, Quaternion Turn, float Curl, float Arc);

    internal readonly float Length = length;
    internal readonly bool Sits = sits;
    internal readonly List<Key>[] Hands = [[], []];
    internal readonly List<(float At, Vector3 P)> Eyes = [];
    internal readonly List<(float At, float Down)> Level = [];
    internal readonly List<(float At, Act Act, int Hand, int Ware, int Place)> Cues = [];
    /// <summary>Small steady work on top of the keys: rubbing, stirring.</summary>
    internal readonly Func<float, Vector3>?[] Work = new Func<float, Vector3>?[2];

    internal Script Hand(int side, float at, Vector3 p, Vector3 fingers, Vector3 palm, float curl, float arc = 0)
    {
        Hands[side].Add(new(at, p, Grip(fingers, palm).GetRotationQuaternion(), curl, arc));
        return this;
    }

    /// <summary>Stay as the last key left the hand, perhaps closing or opening it.</summary>
    internal Script Keep(int side, float at, float? curl = null, Vector3 by = default)
    {
        var k = Hands[side][^1];
        Hands[side].Add(k with { At = at, P = k.P + by, Curl = curl ?? k.Curl, Arc = 0 });
        return this;
    }

    internal Script Look(float at, Vector3 p) { Eyes.Add((at, p)); return this; }
    internal Script Down(float at, float how) { Level.Add((at, how)); return this; }
    internal Script Do(float at, Act act, int hand, int ware = 0, int place = 0) { Cues.Add((at, act, hand, ware, place)); return this; }

    /// <summary>The same backwards: what was taken is put, and the hands end where they began. The eyes are left to be told.</summary>
    internal Script Reversed()
    {
        var back = new Script(Length, Sits);
        for (int s = 0; s < 2; s++)
            for (int i = Hands[s].Count - 1; i >= 0; i--)
                back.Hands[s].Add(Hands[s][i] with { At = Length - Hands[s][i].At, Arc = i + 1 < Hands[s].Count ? Hands[s][i + 1].Arc : 0 });
        for (int i = Level.Count - 1; i >= 0; i--) back.Level.Add((Length - Level[i].At, Level[i].Down));
        foreach (var c in Cues) back.Cues.Add(c with { At = Length - c.At, Act = c.Act == Act.Grab ? Act.Put : Act.Grab });
        return back;
    }

    internal static Basis Grip(Vector3 fingers, Vector3 palm)
    {
        var x = fingers.Normalized();
        var y = palm.Slide(x).Normalized();
        return new(x, y, x.Cross(y));
    }

    // The speed of a hand that starts and stops at rest, with the least jerk.
    internal static float Ease(float u)
    {
        u = Math.Clamp(u, 0, 1);
        return u * u * u * (10 - 15 * u + 6 * u * u);
    }

    internal (Vector3 P, Quaternion Turn, float Curl) At(int side, float t)
    {
        var keys = Hands[side];
        int i = 0;
        while (i < keys.Count - 1 && keys[i + 1].At <= t) i++;
        var a = keys[i];
        var b = keys[Math.Min(i + 1, keys.Count - 1)];
        float u = b.At > a.At ? Ease((t - a.At) / (b.At - a.At)) : 0;
        var p = a.P.Lerp(b.P, u) + Vector3.Up * (b.Arc * Sin(PI * u));
        if (Work[side] is { } work) p += work(t);
        return (p, a.Turn.Slerp(b.Turn, u), float.Lerp(a.Curl, b.Curl, u));
    }

    internal Vector3 Gaze(float t)
    {
        var at = Eyes[0].P;
        foreach (var (when, p) in Eyes) if (t > when) at = at.Lerp(p, Ease((t - when) / .55f));
        return at;
    }

    internal float Squat(float t)
    {
        if (Level.Count == 0) return 0;
        int i = 0;
        while (i < Level.Count - 1 && Level[i + 1].At <= t) i++;
        var (a, b) = (Level[i], Level[Math.Min(i + 1, Level.Count - 1)]);
        return b.At > a.At ? float.Lerp(a.Down, b.Down, Ease((t - a.At) / (b.At - a.At))) : a.Down;
    }
}

using System;
using System.Collections.Generic;
using System.Numerics;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>Where an animal's joints are when it stands, as its model says, and how it carries itself.</summary>
internal sealed class Build
{
    /// <summary>Its bones by the model's names, each after the one it hangs on.</summary>
    internal static readonly string[] Names =
    [
        "Chest", "Rump", "Belly", "Neck", "Head", "Jaw", "EarR", "EarL", "Tail1", "Tail2", "Tail3",
        "ForeUpperR", "ForeLowerR", "ForeShankR", "ForeFootR", "ForeUpperL", "ForeLowerL", "ForeShankL", "ForeFootL",
        "HindUpperR", "HindLowerR", "HindShankR", "HindFootR", "HindUpperL", "HindLowerL", "HindShankL", "HindFootL"
    ];
    internal const int Chest = 0, Rump = 1, Belly = 2, Neck = 3, Head = 4, Jaw = 5, Ear = 6, Tail = 8, Leg = 11;

    internal readonly Vector3[] At = new Vector3[Names.Length];
    internal readonly bool Cow;
    /// <summary>The length of a stride at its usual pace, in metres, and how much of it a foot is on the ground.</summary>
    internal readonly float Stride, Duty;
    /// <summary>When in the stride each foot is put down: right and left in front, right and left behind.</summary>
    internal readonly float[] Beat;
    /// <summary>How far the chest and the rump come down when it lies.</summary>
    internal readonly float DropFore, DropHind;

    internal Build(bool cow, IReadOnlyDictionary<string, Vector3> joints)
    {
        for (int i = 0; i < At.Length; i++) At[i] = joints[Names[i]];
        Cow = cow;
        // A cow walks, one foot after another. A dog trots, two and two across.
        (Stride, Duty) = cow ? (1.12f, .64f) : (.86f, .52f);
        Beat = cow ? [.75f, .25f, .5f, 0] : [0, .5f, .5f, 0];
        (DropFore, DropHind) = cow ? (.505f, .49f) : (.248f, .243f);
    }

    /// <summary>Where the tip of a foot meets the ground, under the joint above it.</summary>
    internal Vector3 Toe(int leg) => At[Leg + leg * 4 + 3] with { Y = 0 } - Vector3.UnitZ * (Cow ? .05f : .028f);
    internal float Length(int from, int to) => Vector3.Distance(At[from], At[to]);
}

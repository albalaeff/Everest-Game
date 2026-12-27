using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>The macaque's bones, in the order tools/swayambhu/macaque.py writes them.</summary>
public enum Joint
{
    Pelvis, Spine1, Spine2, Chest, Belly, Neck, Head, Jaw, UpperLip, LowerLip, UpperLids, LowerLids, Brow, EyeL, EyeR, CornerL, CornerR, EarL, EarR,
    CollarL, ArmL, ForeL, HandL, FingersL, TipsL, ThumbL, CollarR, ArmR, ForeR, HandR, FingersR, TipsR, ThumbR,
    ThighL, ShinL, FootL, ToesL, HalluxL, ThighR, ShinR, FootR, ToesR, HalluxR,
    Tail1, Tail2, Tail3, Tail4, Tail5, Tail6, Count
}

/// <summary>One level of the macaque's skin, or its locks of hair. The arrays run by vertex, Faces by corner. Hair is in units
/// of .1 m / 255; on a lock it says how far along it a point is, and Bare how far across.</summary>
public sealed record Hide(float[] Points, float[] Normals, float[] Comb, float[] Uv, byte[] Hair, byte[] Open, byte[] Bare, byte[] Kinds, byte[] Bones, byte[] Weights, ushort[] Faces)
{
    public int Count => Points.Length / 3;
}

/// <summary>The modelled animal: an adult male standing on four feet, looking along -z, its left at -x. Metres.</summary>
public sealed class Macaque
{
    public const int Joints = (int)Joint.Count;
    /// <summary>Where each bone turns, and the bone it hangs from.</summary>
    public readonly Vector3[] Bind = new Vector3[Joints];
    public readonly int[] Parent = new int[Joints];
    /// <summary>The skin at four distances, the closest first.</summary>
    public readonly Hide[] Levels;
    /// <summary>Tufts that stand off the coat.</summary>
    public readonly Hide Locks;

    public Macaque(byte[] file)
    {
        using var r = new BinaryReader(new MemoryStream(file));
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "HIDE") throw new InvalidDataException("not a macaque");
        int bones = r.ReadInt32();
        if (bones != Joints) throw new InvalidDataException($"{bones} bones, not {Joints}");
        for (int i = 0; i < bones; i++)
        {
            string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
            if (name != ((Joint)i).ToString()) throw new InvalidDataException($"{name} where {(Joint)i} belongs");
            Parent[i] = r.ReadInt16();
            Bind[i] = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }
        var sheets = new Hide[r.ReadInt32()];
        for (int i = 0; i < sheets.Length; i++)
        {
            int n = r.ReadInt32(), f = r.ReadInt32();
            T[] Read<T>(int count, int size) where T : struct
            {
                var a = new T[count];
                Buffer.BlockCopy(r.ReadBytes(count * size), 0, a, 0, count * size);
                return a;
            }
            sheets[i] = new(Read<float>(n * 3, 4), Read<float>(n * 3, 4), Read<float>(n * 3, 4), Read<float>(n * 2, 4), Read<byte>(n, 1), Read<byte>(n, 1), Read<byte>(n, 1),
                Read<byte>(n, 1), Read<byte>(n * 4, 1), Read<byte>(n * 4, 1), Read<ushort>(f * 3, 2));
        }
        (Levels, Locks) = (sheets[..^1], sheets[^1]);
    }

    internal Vector3 this[Joint j] => Bind[(int)j];
    internal float Between(Joint a, Joint b) => Vector3.Distance(this[a], this[b]);
}

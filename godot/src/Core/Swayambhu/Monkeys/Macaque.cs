using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace Everest.Core.Swayambhu.Monkeys;

/// <summary>The macaque's bones, in the order tools/swayambhu/macaque.py writes them.</summary>
public enum Joint
{
    Pelvis, Spine1, Spine2, Chest, Neck, Head, Jaw, UpperLids, LowerLids, Brow, EyeL, EyeR,
    CollarL, ArmL, ForeL, HandL, FingersL, TipsL, ThumbL, CollarR, ArmR, ForeR, HandR, FingersR, TipsR, ThumbR,
    ThighL, ShinL, FootL, ToesL, HalluxL, ThighR, ShinR, FootR, ToesR, HalluxR,
    Tail1, Tail2, Tail3, Tail4, Tail5, Tail6, Count
}

/// <summary>One level of the macaque's skin. The arrays run by vertex, Faces by corner.</summary>
public sealed record Hide(float[] Points, float[] Normals, float[] Comb, byte[] Colors, byte[] Open, byte[] Bones, byte[] Weights, byte[] Kinds, ushort[] Faces)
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
    public readonly Hide[] Levels;

    public Macaque(byte[] file)
    {
        using var r = new BinaryReader(new MemoryStream(file));
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "MACQ") throw new InvalidDataException("not a macaque");
        int bones = r.ReadInt32();
        if (bones != Joints) throw new InvalidDataException($"{bones} bones, not {Joints}");
        for (int i = 0; i < bones; i++)
        {
            r.ReadBytes(r.ReadByte());
            Parent[i] = r.ReadInt16();
            Bind[i] = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }
        Levels = new Hide[r.ReadInt32()];
        for (int i = 0; i < Levels.Length; i++)
        {
            int n = r.ReadInt32(), f = r.ReadInt32();
            T[] Read<T>(int count, int size) where T : struct
            {
                var a = new T[count];
                Buffer.BlockCopy(r.ReadBytes(count * size), 0, a, 0, count * size);
                return a;
            }
            Levels[i] = new(Read<float>(n * 3, 4), Read<float>(n * 3, 4), Read<float>(n * 3, 4), Read<byte>(n * 4, 1), Read<byte>(n * 2, 1), Read<byte>(n * 4, 1), Read<byte>(n * 4, 1), Read<byte>(n, 1), Read<ushort>(f * 3, 2));
        }
    }

    internal Vector3 this[Joint j] => Bind[(int)j];
    internal float Between(Joint a, Joint b) => Vector3.Distance(this[a], this[b]);
}

using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace Everest.Core.Kathmandu.Animals;

/// <summary>The bones of a dog or a cow, in the order tools/animals writes them. The right side's come before the left's. A dog's horns and udder carry nothing.</summary>
internal enum Joint
{
    Hips, Loin1, Loin2, Back, Chest, Belly, Udder, Throat, Neck1, Neck2, Neck3, Neck4, Head, Jaw, Tongue1, Tongue2,
    Tail1, Tail2, Tail3, Tail4, Tail5, Tail6, Tail7,
    EyeR, LidUpR, LidLowR, LipR, Ear1R, Ear2R, Ear3R, HornR, ScapulaR, UpperArmR, LowerArmR, HandR, FingerR, ThighR, ShinR, FootR, ToeR, ElbowR, WristR, KneeR, HockR,
    EyeL, LidUpL, LidLowL, LipL, Ear1L, Ear2L, Ear3L, HornL, ScapulaL, UpperArmL, LowerArmL, HandL, FingerL, ThighL, ShinL, FootL, ToeL, ElbowL, WristL, KneeL, HockL, Count
}

/// <summary>One level of an animal's skin. The arrays run by vertex, Faces by corner. Hair is in units of .1 m / 255.</summary>
internal sealed record Hide(float[] Points, float[] Normals, float[] Comb, float[] Uv, byte[] Hair, byte[] Open, byte[] Bare, byte[] Kinds, byte[] Bones, byte[] Weights, ushort[] Faces)
{
    internal int Count => Points.Length / 3;
}

/// <summary>A modelled animal, standing with its feet on y = 0, its nose to -z and its right at +x. Metres.</summary>
internal sealed class Anatomy
{
    internal const int Joints = (int)Joint.Count, Side = Joint.EyeL - Joint.EyeR;
    /// <summary>Where each bone turns, and the bone it hangs from.</summary>
    internal readonly Vector3[] Bind = new Vector3[Joints];
    internal readonly int[] Parent = new int[Joints];
    internal readonly Hide[] Levels;

    internal Anatomy(byte[] file)
    {
        using var r = new BinaryReader(new MemoryStream(file));
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "HIDE") throw new InvalidDataException("not an animal");
        int bones = r.ReadInt32();
        if (bones != Joints) throw new InvalidDataException($"{bones} bones, not {Joints}");
        for (int i = 0; i < bones; i++)
        {
            string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
            if (name != ((Joint)i).ToString()) throw new InvalidDataException($"{name} where {(Joint)i} belongs");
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
            Levels[i] = new(Read<float>(n * 3, 4), Read<float>(n * 3, 4), Read<float>(n * 3, 4), Read<float>(n * 2, 4), Read<byte>(n, 1), Read<byte>(n, 1), Read<byte>(n, 1),
                Read<byte>(n, 1), Read<byte>(n * 4, 1), Read<byte>(n * 4, 1), Read<ushort>(f * 3, 2));
        }
    }

    internal Vector3 this[Joint j] => Bind[(int)j];
    internal float Between(Joint a, Joint b) => Vector3.Distance(this[a], this[b]);
    /// <summary>The same bone on the left, or on the right.</summary>
    internal static Joint On(Joint right, int side) => right + side * Side;
}

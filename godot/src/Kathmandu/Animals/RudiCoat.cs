using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu.Animals;
using Godot;

namespace Everest.Kathmandu.Animals;

/// <summary>The fine, waving ends of the hair that fall clear of the spaniel's skin.
/// Each lock takes the colour, shade, comb and bone weights of its root. As on the
/// macaques the shader separates the hairs within it. All share a single draw.</summary>
internal static class RudiCoat
{
    internal static Hide Feathering(Hide skin)
    {
        const int steps = 10, locks = 2670, whiskers = 16, fringe = 114;
        int count = locks * (steps + 1) * 2;
        var tufts = new Hide(new float[count * 3], new float[count * 3], new float[count * 3],
            new float[count * 2], new byte[count], new byte[count], new byte[count], new byte[count],
            new byte[count * 4], new byte[count * 4], new ushort[locks * steps * 6]);
        var roots = new List<int>();
        var muzzle = new List<int>();
        List<int>[] cheeks = [[], []];
        for (int i = 0; i < skin.Count; i++)
        {
            if (skin.Kinds[i] != 0) continue;
            var at = At(skin.Points, i);
            if (Mathf.Abs(at.X) > .030f && at.Y is > .627f and < .658f && at.Z < -.395f)
                cheeks[at.X < 0 ? 0 : 1].Add(i);
            if (at.Z < -.398f && at.Y is > .609f and < .645f && Mathf.Abs(at.X) > .005f &&
                skin.Bare[i] < 80 && (Joint)skin.Bones[4*i] == Joint.Head)
                muzzle.Add(i);
            if (skin.Hair[i] < 67 || skin.Bare[i] > 70) continue;
            for (int k = 0; k < skin.Hair[i] / 60; k++) roots.Add(i);
        }

        var random = new Random(741);
        float Pick(float a, float b) => Mathf.Lerp(a, b, random.NextSingle());
        static Vector3 At(float[] data, int i) => new(data[3*i], data[3*i+1], data[3*i+2]);
        static void Put(float[] data, int i, Vector3 v) =>
            (data[3*i], data[3*i+1], data[3*i+2]) = (v.X, v.Y, v.Z);
        int j = 0, face = 0;
        for (int k = 0; k < locks; k++)
        {
            bool whisker = k < whiskers && cheeks[k % 2].Count > 0;
            bool lip = k >= locks - fringe && muzzle.Count > 0;
            var pool = whisker ? cheeks[k % 2] : lip ? muzzle : roots;
            int i = pool[random.Next(pool.Count)];
            var p = At(skin.Points, i);
            var n = At(skin.Normals, i);
            var comb = At(skin.Comb, i);
            var across = n.Cross(comb).Normalized();
            var joint = (Joint)skin.Bones[i * 4];
            bool ear = joint is >= Joint.Ear1R and <= Joint.Ear3R or >= Joint.Ear1L and <= Joint.Ear3L;
            float length = skin.Hair[i] * (.1f / 255) * Pick(.93f, 1.26f);
            float width = ear ? Pick(.0035f, .007f) : Pick(.0026f, .0054f);
            bool bib = p.Z < -.115f && p.Y > .32f && !ear;
            float bend = length * (ear ? .094f : bib ? .072f : .04f);
            // Neighbouring locks follow the same wave down the ear, then
            // separate toward their tips. Keep the short body hairs sleek.
            float phase = ear ? p.Y * 121 + p.Z * 83 + Pick(-.4f, .4f) : Pick(0, Mathf.Tau);
            float frequency = ear ? -length * 136 : Pick(6, 10), splay = Pick(-.15f, .15f);
            if (lip)
            {
                // Fine guard hairs soften the line where the white pads
                // overlap the pink chin. Leave the centre parting clear.
                length = Pick(.005f, .011f);
                width = Pick(.00048f, .0012f);
                comb = new Vector3(p.X * 15, -1, -.22f).Normalized();
                across = n.Cross(comb).Normalized();
                bend = .0005f;
            }
            if (whisker)
            {
                length = Pick(.029f, .066f);
                width = Pick(.00024f, .00040f);
                comb = new Vector3(Mathf.Sign(p.X), Pick(-.42f, .24f), Pick(-.48f, .28f)).Normalized();
                across = Vector3.Up;
            }
            p += across * Pick(-.004f, .004f) - n * .002f;
            for (int row = 0; row <= steps; row++)
            {
                float u = row / (float)steps, wave = phase + frequency * u;
                var path = comb * (.92f * u) + n * (.34f * u + .105f * Mathf.Sin(Mathf.Pi * u))
                    + (Vector3.Down * (ear ? .24f : .14f) + across * splay) * (u * u);
                var curl = n * Mathf.Cos(wave) + across * Mathf.Sin(wave);
                var point = whisker
                    ? p + length * u * (comb + Vector3.Down * (.40f * u))
                    : p + path * length + curl * (u * bend);
                // Even the fringe at the ankle finishes above the pad.
                point.Y = Mathf.Max(.011f, point.Y);
                var light = (n + curl * (.33f * u)).Normalized();
                for (int edge = 0; edge < 2; edge++, j++)
                {
                    Put(tufts.Points, j, point + across * ((edge * 2 - 1) * width * (1 - .74f * u)));
                    Put(tufts.Normals, j, light);
                    Put(tufts.Comb, j, comb);
                    Array.Copy(skin.Uv, i * 2, tufts.Uv, j * 2, 2);
                    Array.Copy(skin.Bones, i * 4, tufts.Bones, j * 4, 4);
                    Array.Copy(skin.Weights, i * 4, tufts.Weights, j * 4, 4);
                    tufts.Kinds[j] = (byte)(whisker ? 1 : 0);
                    tufts.Hair[j] = (byte)(255 * u);
                    tufts.Open[j] = skin.Open[i];
                    tufts.Bare[j] = (byte)(255 * edge);
                    if (row == 0) continue;
                    tufts.Faces[face++] = (ushort)(j - 2);
                    tufts.Faces[face++] = (ushort)(j - 1 + edge);
                    tufts.Faces[face++] = (ushort)(j - edge);
                }
            }
        }
        return tufts;
    }
}

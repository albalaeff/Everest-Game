using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ArrayType = Godot.Mesh.ArrayType;

namespace Everest.Kathmandu.Asan;

internal sealed partial class Wardrobe
{
    // A separate head node has no arms, legs or body surface to tailor.
    private Wardrobe(Rig rig, int seed)
    {
        _r = rig;
        _tailorSeed = seed;
        Append(rig.Head, Part.Head);
        _head = _v.Count;
        _skin = [.. _i];
        _hide = new bool[_head];
        _along = [];
        _hands = [];
    }

    // Leave every other surface and the original Skin intact. A successful
    // replacement appends the new head last, ready for equipment overrides.
    internal static ArrayMesh NativeHead(ArrayMesh source, int head, Skin skin, Skeleton3D bones, int seed, BaseMaterial3D headMap)
    {
        if (head < 0 || head >= source.GetSurfaceCount() || source.GetBlendShapeCount() != 0) return source;
        var rig = NativeRig(source, head, skin, bones, out var names);
        if (rig == null) return source;
        var material = NativeMaterial(rig, names, headMap, null, seed);
        if (material == null) return source;
        var tailor = new Wardrobe(rig, seed);
        tailor.Sculpt(seed, Role.Shopper);
        var fine = tailor.Portrait();
        var mesh = (ArrayMesh)source.Duplicate();
        mesh.ShadowMesh = null!;
        tailor.ReplaceHead(mesh, head, fine, material);
        return mesh;
    }

    private static Rig.Skin ReadSurface(ArrayMesh source, int surface)
    {
        using var a = source.SurfaceGetArrays(surface);
        var points = a[(int)ArrayType.Vertex].AsVector3Array();
        return new()
        {
            Points = points, Normals = a[(int)ArrayType.Normal].AsVector3Array(), Blink = new float[points.Length],
            Uv = a[(int)ArrayType.TexUV].AsVector2Array(), Index = a[(int)ArrayType.Index].AsInt32Array(),
            Bones = a[(int)ArrayType.Bones].AsInt32Array(), Weights = a[(int)ArrayType.Weights].AsFloat32Array()
        };
    }

    private static Rig? NativeRig(ArrayMesh source, int head, Skin skin, Skeleton3D bones, out Dictionary<string, int> names)
    {
        names = [];
        var bind = new Transform3D[skin.GetBindCount()];
        var native = new int[bind.Length];
        for (int i = 0; i < bind.Length; i++)
        {
            int bone = skin.GetBindBone(i);
            if (bone < 0) bone = bones.FindBone(skin.GetBindName(i));
            if (bone < 0 || bone >= bones.GetBoneCount()) return null;
            native[i] = bone;
            names[bones.GetBoneName(bone).ToString()] = i;
            bind[i] = skin.GetBindPose(i).AffineInverse().Orthonormalized();
        }
        var face = ReadSurface(source, head);
        int n = face.Points.Length;
        if (n == 0 || face.Index.Length == 0 || face.Bones.Length != n * 4 || face.Weights.Length != n * 4 ||
            face.Uv.Length != n || face.Normals.Length != n || !names.TryGetValue("Bip01 Head", out int crown)) return null;
        return new Rig
        {
            Head = face, Bind = bind, Count = bind.Length,
            Parent = native.Select(b => Array.IndexOf(native, bones.GetBoneParent(b))).ToArray(),
            Neck = names.GetValueOrDefault("Bip01 Neck", -1), Crown = crown
        };
    }

    // Locate the sculpt landmarks in this Skin's own bind table. These masks
    // only inform the sculpt and groom. The AnimationPlayer still owns every
    // expression, including the original upper and lower eyelid joints.
    private static ShaderMaterial? NativeMaterial(Rig rig, Dictionary<string, int> names, BaseMaterial3D? face,
        BaseMaterial3D? body, int seed)
    {
        if (face?.AlbedoTexture == null || face.NormalTexture == null || (body != null && body.AlbedoTexture == null)) return null;
        int Joint(string name) => names.GetValueOrDefault("Bip01 " + name, -1);
        var channel = new Dictionary<int, int>();
        var blink = new Dictionary<int, float>();
        void Mask(string name, int group)
        {
            int bind = Joint(name);
            if (bind >= 0) channel[bind] = group;
        }
        Mask("MJaw", 0);
        Mask("MTongue", 0);
        Mask("MBottomLip", 1);
        Mask("MUpperLip", 2);
        Mask("MMiddleEyebrow", 5);
        foreach (string side in new[] { "L", "R" })
        {
            Mask(side + "MouthBottom", 1);
            Mask(side + "Upperlip", 2);
            Mask(side + "MouthCorner", 3);
            Mask(side + "Cheek", 4);
            Mask(side + "Caninus", 4);
            Mask(side + "InnerEyebrow", 5);
            Mask(side + "OuterEyebrow", 5);
            Mask(side + "Eye", 6);
            Mask(side + "EyeBlinkBottom", 7);
            int top = Joint(side + "EyeBlinkTop"), bottom = Joint(side + "EyeBlinkBottom");
            if (top >= 0 && bottom >= 0)
                blink[top] = .72f * MathF.Abs(rig.Bind[top].Origin.Y - rig.Bind[bottom].Origin.Y);
        }
        var h = rig.Head;
        h.Expression = new byte[h.Points.Length * 3];
        h.Eyes = new float[h.Points.Length];
        Span<float> weights = stackalloc float[8];
        int eyes = 0;
        for (int i = 0; i < h.Points.Length; i++)
        {
            weights.Clear();
            for (int n = 4 * i; n < 4 * i + 4; n++)
            {
                int bone = h.Bones[n];
                if (channel.TryGetValue(bone, out int k)) weights[k] += h.Weights[n];
                h.Blink[i] += blink.GetValueOrDefault(bone) * h.Weights[n];
            }
            static int Four(float w) => Math.Clamp((int)(w * 15 + .5f), 0, 15);
            for (int j = 0; j < 3; j++)
                h.Expression[3 * i + j] = (byte)(Four(weights[j * 2]) | Four(weights[j * 2 + 1]) << 4);
            h.Eyes[i] = (Four(weights[6]) | Four(weights[7]) << 4) / 1024f;
            if (Four(weights[6]) >= 8) eyes |= h.Points[i].X > 0 ? 1 : 2;
        }
        if (eyes != 3) return null;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/crowd.gdshader"), ResourceName = face.ResourceName };
        var tone = face.AlbedoColor.SrgbToLinear();
        material.SetShaderParameter("native_head", true);
        material.SetShaderParameter("native_seed", Mathf.PosMod((seed + 1) * .618034f, 1));
        material.SetShaderParameter("native_tone", new Vector3(tone.R, tone.G, tone.B));
        material.SetShaderParameter("head_map", face.AlbedoTexture);
        material.SetShaderParameter("head_bumps", face.NormalTexture);
        material.SetShaderParameter("body_map", body?.AlbedoTexture ?? face.AlbedoTexture);
        material.SetShaderParameter("pores", Complexion.Pores());
        return material;
    }

    // The lower level reuses the original topology with the same sculpted
    // outline. Both levels reference one four-influence, natively skinned buffer.
    private void ReplaceHead(ArrayMesh mesh, int head, List<int> fine, ShaderMaterial material)
    {
        var map = new int[_v.Count];
        Array.Fill(map, -1);
        var order = new List<int>();
        int Slot(int i)
        {
            if (map[i] == -1)
            {
                map[i] = order.Count;
                order.Add(i);
            }
            return map[i];
        }
        var near = fine.Select(Slot).ToArray();
        var coarse = new List<int>();
        for (int t = 0; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            if (_v[a].Part != Part.Head || _hide[a] && _hide[b] && _hide[c]) continue;
            coarse.Add(Slot(a));
            coarse.Add(Slot(b));
            coarse.Add(Slot(c));
        }
        int n = order.Count;
        var points = new Vector3[n];
        var normals = new Vector3[n];
        var uv = new Vector2[n];
        var kind = new Vector2[n];
        var detail = new Color[n];
        var joints = new int[n * 4];
        var weights = new float[n * 4];
        for (int i = 0; i < n; i++)
        {
            var v = _v[order[i]];
            points[i] = v.At;
            normals[i] = v.Normal;
            uv[i] = v.Uv;
            kind[i] = new Vector2((int)v.Weave, v.At.X);
            var d = v.NeckSeam ? new Vector3(v.ChestUv.X, v.ChestUv.Y, 1) : FaceSpace(v);
            detail[i] = new Color(Mathf.Clamp(d.X, 0, 1), Mathf.Clamp(d.Y, 0, 1), Mathf.Clamp(d.Z, 0, 1), v.Tint.A);
            int k = 4 * i;
            (joints[k], joints[k + 1], joints[k + 2], joints[k + 3]) = (v.B0, v.B1, v.B2, v.B3);
            (weights[k], weights[k + 1], weights[k + 2], weights[k + 3]) = (v.W0, v.W1, v.W2, v.W3);
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)ArrayType.Max);
        arrays[(int)ArrayType.Vertex] = points;
        arrays[(int)ArrayType.Normal] = normals;
        arrays[(int)ArrayType.TexUV] = uv;
        arrays[(int)ArrayType.TexUV2] = kind;
        arrays[(int)ArrayType.Color] = detail;
        arrays[(int)ArrayType.Bones] = joints;
        arrays[(int)ArrayType.Weights] = weights;
        arrays[(int)ArrayType.Index] = near;
        using var lods = new Godot.Collections.Dictionary();
        if (coarse.Count > 0 && coarse.Count < near.Length) lods[.008f] = coarse.ToArray();
        // Keep at least one surface even on a head-only node.
        int next = mesh.GetSurfaceCount();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, null, lods);
        mesh.SurfaceSetMaterial(next, material);
        mesh.SurfaceRemove(head);
    }
}

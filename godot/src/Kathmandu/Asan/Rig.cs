using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Everest.Kathmandu.Asan;

/// <summary>One Rocketbox figure read into plain arrays, in metres, facing +z with its left at +x.
/// Everything after <see cref="Read"/> runs off the main thread.</summary>
internal sealed class Rig
{
    internal sealed class Skin
    {
        internal Vector3[] Points = [], Normals = [];
        internal Vector2[] Uv = [];
        internal int[] Bones = [], Index = [];
        internal float[] Weights = [];
        /// <summary>How far each point comes down when the eyes shut, in metres.</summary>
        internal float[] Blink = [];
        // Retain the source weights before the face is folded into the head for instancing.
        internal byte[] Expression = [];
        internal float[] Eyes = [];
    }

    internal string Id = "";
    internal bool Woman;
    internal Skin Body = new(), Head = new(), Hair = new();
    internal Texture2D BodyMap = null!, HeadMap = null!, HeadBumps = null!, HairMap = null!;
    /// <summary>The middle of the brows, on the skull as modelled.</summary>
    internal Vector3 Brows;
    internal int Count;
    internal int[] Parent = [];
    internal int[][] Below = [];
    /// <summary>Bone poses in metres: as modelled, standing, and through one walking cycle.</summary>
    internal Transform3D[] Bind = [], Stand = [];
    internal Transform3D[][] Walk = [];
    internal float Stride;
    private Dictionary<string, int> _names = [];

    internal int Pelvis, Spine, Spine1, Spine2, Neck, Crown;
    internal readonly Limb[] Arms = new Limb[2], Legs = new Limb[2];
    internal readonly int[] Collar = new int[2];
    internal readonly int[][] Fingers = new int[2][];

    internal readonly record struct Limb(int Upper, int Lower, int End);

    internal int Bone(string name) => _names.GetValueOrDefault("Bip01 " + name, 0);

    /// <summary>Whether another figure has the same bones, stance and walk, so that both can share their gestures.</summary>
    internal bool Shares(Rig other)
    {
        static bool Same(Transform3D[] a, Transform3D[] b) => a.Length == b.Length && a.Zip(b).All(p => p.First.Origin.DistanceSquaredTo(p.Second.Origin) < 1e-6f
            && (p.First.Basis.X - p.Second.Basis.X).LengthSquared() + (p.First.Basis.Y - p.Second.Basis.Y).LengthSquared() < 1e-4f);
        return Woman == other.Woman && Same(Stand, other.Stand) && Same(Bind, other.Bind) && Walk.Length == other.Walk.Length && Walk.Zip(other.Walk).All(w => Same(w.First, w.Second));
    }

    internal static Rig? Read(PackedScene scene, Node host, HashSet<string> wanted)
    {
        var model = scene.Instantiate<Node3D>();
        var look = (MeshInstance3D)model.FindChildren("*", "MeshInstance3D", true, false)[0];
        if (!wanted.Contains(look.Mesh.SurfaceGetMaterial(0).ResourceName[..4]))
        {
            model.Free();
            return null;
        }
        host.AddChild(model);
        var skeleton = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
        var player = (AnimationPlayer)model.FindChild("AnimationPlayer", true, false);
        var space = model.GlobalTransform.AffineInverse() * skeleton.GlobalTransform;
        string file = scene.ResourcePath.GetFile().GetBaseName();
        var rig = new Rig { Woman = file.Contains("Female") };
        int bones = skeleton.GetBoneCount();
        // Faces, jaws and eyes ride on the head. Hands keep their fingers.
        var all = Enumerable.Range(0, bones).Select(i => skeleton.GetBoneName(i).ToString()).ToArray();
        bool Keep(string n) => n is "Bip01 Pelvis" or "Bip01 Spine" or "Bip01 Spine1" or "Bip01 Spine2" or "Bip01 Neck" or "Bip01 Head"
            || n.Contains("Clavicle") || n.Contains("Arm") || n.Contains("Forearm") || n.Contains("Hand") || n.Contains("Finger")
            || n.Contains("Thigh") || n.Contains("Calf") || n.EndsWith("Foot");
        var map = new int[bones];
        var kept = new List<int>();
        // Parents first, so a pose can be walked in order.
        void Visit(int bone, int into)
        {
            if (Keep(all[bone]))
            {
                into = kept.Count;
                kept.Add(bone);
                rig._names[all[bone]] = into;
            }
            map[bone] = into;
            foreach (int child in skeleton.GetBoneChildren(bone)) Visit(child, into);
        }
        foreach (int root in skeleton.GetParentlessBones()) Visit(root, 0);
        rig.Count = kept.Count;
        rig.Parent = kept.Select((bone, i) =>
        {
            int up = skeleton.GetBoneParent(bone);
            return i == 0 || up < 0 ? -1 : map[up];
        }).ToArray();
        rig.Below = Enumerable.Range(0, rig.Count).Select(i => Enumerable.Range(i, rig.Count - i).Where(j =>
        {
            for (int k = j; k >= 0; k = rig.Parent[k]) if (k == i) return true;
            return false;
        }).ToArray()).ToArray();
        Transform3D[] Pose() => kept.Select(bone => (space * skeleton.GetBoneGlobalPose(bone)).Orthonormalized()).ToArray();
        string clip = player.GetAnimationList().First(n => n != "RESET");
        double length = player.GetAnimation(clip).Length;
        player.Play(clip);
        player.Pause();
        player.Seek(length, true);
        rig.Stand = Pose();
        Vector3 Eased(string name) => (space * skeleton.GetBoneGlobalPose(skeleton.FindBone("Bip01 " + name))).Origin;
        rig.Brows = (Eased("LInnerEyebrow") + Eased("RInnerEyebrow")) / 2;
        var lids = new Dictionary<int, float>();
        foreach (string side in new[] { "L", "R" })
            lids[skeleton.FindBone($"Bip01 {side}EyeBlinkTop")] = .72f * (Eased(side + "EyeBlinkTop").Y - Eased(side + "EyeBlinkBottom").Y);
        var masks = new Dictionary<int, int>();
        void Mask(string name, int channel)
        {
            int joint = skeleton.FindBone("Bip01 " + name);
            if (joint >= 0) masks[joint] = channel;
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
        }
        int frames = Math.Max(8, (int)Math.Round((length - 1.0 / 30) * 30));
        rig.Walk = new Transform3D[frames][];
        for (int f = 0; f < frames; f++)
        {
            player.Seek((length - 1.0 / 30) * f / frames, true);
            rig.Walk[f] = Pose();
        }
        rig.Pelvis = rig.Bone("Pelvis");
        rig.Spine = rig.Bone("Spine");
        rig.Spine1 = rig.Bone("Spine1");
        rig.Spine2 = rig.Bone("Spine2");
        rig.Neck = rig.Bone("Neck");
        rig.Crown = rig.Bone("Head");
        for (int s = 0; s < 2; s++)
        {
            string side = s == 0 ? "L " : "R ";
            rig.Collar[s] = rig.Bone(side + "Clavicle");
            rig.Arms[s] = new(rig.Bone(side + "UpperArm"), rig.Bone(side + "Forearm"), rig.Bone(side + "Hand"));
            rig.Legs[s] = new(rig.Bone(side + "Thigh"), rig.Bone(side + "Calf"), rig.Bone(side + "Foot"));
            rig.Fingers[s] = new[] { "0", "01", "1", "11", "2", "21", "3", "31", "4", "41" }.Select(k => rig.Bone(side + "Finger" + k)).ToArray();
        }
        // Keep the figure over its own feet: take out any drift of the hips along the clip.
        foreach (var pose in rig.Walk.Append(rig.Stand))
        {
            var drift = new Vector3(pose[0].Origin.X, 0, pose[0].Origin.Z);
            for (int b = 0; b < pose.Length; b++) pose[b].Origin -= drift;
        }
        rig.Stride = rig.Woman ? 1.42f : 1.55f;
        foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var shown = (MeshInstance3D)node;
            if (shown.Skin is not { } skin || shown.Mesh is not { } mesh) continue;
            if (rig.Bind.Length == 0)
            {
                var bind = new Transform3D[rig.Count];
                for (int i = 0; i < skin.GetBindCount(); i++)
                {
                    int bone = skin.GetBindBone(i);
                    if (bone < 0) bone = skeleton.FindBone(skin.GetBindName(i));
                    if (bone >= 0 && Keep(all[bone])) bind[map[bone]] = skin.GetBindPose(i).AffineInverse().Orthonormalized();
                }
                rig.Bind = bind;
            }
            var bonesOf = new int[skin.GetBindCount()];
            for (int i = 0; i < bonesOf.Length; i++)
            {
                int bone = skin.GetBindBone(i);
                bonesOf[i] = bone >= 0 ? bone : skeleton.FindBone(skin.GetBindName(i));
            }
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                using var arrays = mesh.SurfaceGetArrays(s);
                var material = (BaseMaterial3D)mesh.SurfaceGetMaterial(s);
                string part = material.ResourceName;
                rig.Id = part[..4];
                var read = new Skin
                {
                    Points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(),
                    Normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array(),
                    Uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array(),
                    Bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array(),
                    Weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array(),
                    Index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array()
                };
                Settle(read, bonesOf, part.EndsWith("_head"));
                if (part.EndsWith("_body")) { rig.Body = read; rig.BodyMap = material.AlbedoTexture; }
                else if (part.EndsWith("_head")) { rig.Head = read; (rig.HeadMap, rig.HeadBumps) = (material.AlbedoTexture, material.NormalTexture); }
                else if (part.EndsWith("_opacity")) { rig.Hair = read; rig.HairMap = material.AlbedoTexture; }
            }
        }
        model.QueueFree();
        return rig;

        // Go over from the file's bones to the ones kept, and note what the eyelids carry.
        void Settle(Skin skin, int[] bonesOf, bool head)
        {
            skin.Blink = new float[skin.Points.Length];
            if (head)
            {
                skin.Expression = new byte[skin.Points.Length * 3];
                skin.Eyes = new float[skin.Points.Length];
                Span<float> weights = stackalloc float[8];
                for (int i = 0; i < skin.Points.Length; i++)
                {
                    weights.Clear();
                    for (int n = 4 * i; n < 4 * i + 4; n++)
                        if (masks.TryGetValue(bonesOf[skin.Bones[n]], out int group))
                            weights[group] += skin.Weights[n];
                    static int Four(float w) => Math.Clamp((int)(w * 15 + .5f), 0, 15);
                    for (int j = 0; j < 3; j++)
                        skin.Expression[3 * i + j] = (byte)(Four(weights[j * 2]) | Four(weights[j * 2 + 1]) << 4);
                    // The eye and lower lid have distinct influences, both in the spare fraction of the part id.
                    skin.Eyes[i] = (Four(weights[6]) | Four(weights[7]) << 4) / 1024f;
                }
            }
            for (int k = 0; k < skin.Bones.Length; k++)
            {
                int bone = bonesOf[skin.Bones[k]];
                skin.Blink[k / 4] += skin.Weights[k] * lids.GetValueOrDefault(bone);
                skin.Bones[k] = map[bone];
            }
        }
    }
}

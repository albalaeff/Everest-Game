using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;
using ArrayType = Godot.Mesh.ArrayType;

namespace Everest.Kathmandu.Asan;

internal enum WorkCut { Seller, Customer, Sweeper, Neighbour, Uniform }

internal sealed partial class Wardrobe
{
    // These actors use their own AnimationPlayer and hand targets. Work in the file's
    // original skin indices so even a finger in a choreographed grip keeps its weights.
    internal static ArrayMesh Working(ArrayMesh source, Skin skin, Skeleton3D bones, WorkCut job)
    {
        int Surface(string suffix) => Enumerable.Range(0, source.GetSurfaceCount()).FirstOrDefault(
            s => source.SurfaceGetMaterial(s)?.ResourceName.EndsWith(suffix, StringComparison.Ordinal) == true, -1);
        int body = Surface("_body"), head = Surface("_head");
        if (body < 0 || head < 0 || source.GetBlendShapeCount() != 0) return source;

        Rig.Skin Read(int surface)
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

        var names = new Dictionary<string, int>();
        var bind = new Transform3D[skin.GetBindCount()];
        var native = new int[bind.Length];
        for (int i = 0; i < bind.Length; i++)
        {
            int bone = skin.GetBindBone(i);
            if (bone < 0) bone = bones.FindBone(skin.GetBindName(i));
            if (bone < 0) return source;
            native[i] = bone;
            names[bones.GetBoneName(bone).ToString()] = i;
            bind[i] = skin.GetBindPose(i).AffineInverse().Orthonormalized();
        }
        int Joint(string name) => names.GetValueOrDefault("Bip01 " + name, -1);
        string id = source.SurfaceGetMaterial(body).ResourceName[..4];
        var rig = new Rig
        {
            Id = id, Woman = id.StartsWith('f'), Body = Read(body), Head = Read(head), Bind = bind, Count = bind.Length,
            Parent = native.Select(b => Array.IndexOf(native, bones.GetBoneParent(b))).ToArray(),
            Pelvis = Joint("Pelvis"), Spine = Joint("Spine"), Spine1 = Joint("Spine1"),
            Spine2 = Joint("Spine2"), Neck = Joint("Neck"), Crown = Joint("Head")
        };
        if (rig.Body.Bones.Length != rig.Body.Points.Length * 4 || rig.Head.Bones.Length != rig.Head.Points.Length * 4 ||
            new[] { rig.Pelvis, rig.Spine, rig.Spine1, rig.Spine2, rig.Neck, rig.Crown }.Contains(-1)) return source;
        for (int s = 0; s < 2; s++)
        {
            string side = s == 0 ? "L " : "R ";
            int At(string name) => Joint(side + name);
            rig.Collar[s] = At("Clavicle");
            rig.Arms[s] = new(At("UpperArm"), At("Forearm"), At("Hand"));
            rig.Legs[s] = new(At("Thigh"), At("Calf"), At("Foot"));
            rig.Fingers[s] = [.. names.Where(e => e.Key.StartsWith("Bip01 " + side + "Finger", StringComparison.Ordinal)).Select(e => e.Value)];
            var (arm, elbow, hand) = rig.Arms[s];
            var (leg, knee, foot) = rig.Legs[s];
            if (new[] { rig.Collar[s], arm, elbow, hand, leg, knee, foot }.Contains(-1) || rig.Parent[arm] < 0) return source;
        }
        var tailor = new Wardrobe(rig);
        tailor.WorkClothes(job);
        return tailor.Skinned(source, body, job == WorkCut.Uniform);
    }

    private void WorkClothes(WorkCut job)
    {
        float neck = _r.Bind[_r.Neck].Origin.Y;
        if (job == WorkCut.Uniform)
        {
            // Keep the security patches, pilots' rank bands and equipment in their
            // original places. Fold a welt over each pocket and turn in the ends.
            bool jacket = _r.Id is "f170" or "m150";
            Color facing = _r.Id == "f168" ? new("deddd6") : new("24242a");
            float y = jacket ? _waist + .047f : neck - .21f;
            foreach (int side in new[] { -1, 1 })
                Facing(side * .095f, y, .102f, jacket ? .027f : .039f, facing, true);
            return;
        }

        bool longDress = _r.Id is "f002" or "f011" or "f016";
        int seed = job switch { WorkCut.Seller => 3, WorkCut.Customer => 4, WorkCut.Sweeper => 5, _ => 7 };
        Lower(longDress ? 's' : job == WorkCut.Sweeper ? 'p' : 'c', seed);
        if (longDress)
        {
            Use(0, Weave.Twill, new("37313a"));
            Fall(_waist + .02f, .14f, .016f, .05f, false, .007f);
        }
        switch (job)
        {
            case WorkCut.Seller:
                Use(0, Weave.Cotton, new("39746e"));
                Cover(_crotch - .062f, neck + .008f, 1.28f, .012f);
                Band(_waist - .04f, _crotch - .11f);
                Use(0, Weave.Twill, new("58313a"));
                Apron(neck - .16f, _knee + .09f);
                float shoulder = _r.Bind[_r.Arms[0].Upper].Origin.Y - .04f;
                foreach (int side in new[] { -1, 1 })
                    Drape(.085f, (u, over) => (side * .085f, Mathf.Lerp(neck - .2f - shoulder, over + shoulder - _waist, u)),
                        _ => side * .033f, 36, 3, new(.76f, .033f), true);
                Facing(.05f, _waist - .085f, .13f, .11f, new("653943"), false);
                break;
            case WorkCut.Customer:
                Use(0, Weave.Cotton, new("88434b"));
                Cover(_crotch - .065f, neck + .007f, 1.7f, .012f);
                Fall(_waist + .02f, _knee + .055f, .014f, .044f, true);
                Use(0, Weave.Wool, new("c7a468"));
                Dupatta(_waist - .12f);
                break;
            case WorkCut.Sweeper:
                Use(0, Weave.Cotton, new("9e8463"));
                Cover(_crotch - .045f, neck, 2.02f, .01f);
                Use(0, Weave.Shell, new("414e44"));
                Cover(_crotch - .048f, neck - .006f, -.021f, .022f, 5, vee: .128f);
                Band(_waist - .02f, _crotch - .114f);
                Facing(0, neck - .13f, .024f, neck - _waist - .105f, new("303c33"), false);
                break;
            case WorkCut.Neighbour:
                Use(0, Weave.Wool, new("555975"));
                Cover(_crotch - .05f, neck, 2.02f, .019f, 5);
                Use(0, Weave.Rib, new("444860"));
                Band(_waist - .025f, _crotch - .095f);
                Use(0, Weave.Felt, new("a65c3c"));
                Muffler(false);
                break;
        }
    }

    private void Facing(float x, float y, float width, float height, Color tint, bool flap)
    {
        Use(0, Weave.Twill, tint);
        var worn = new Worn(this);
        int n = Math.Max(3, (int)(height / .014f));
        Weave2((u, v) =>
        {
            float fold = .004f + .005f * Sin(PI * u) * (flap ? v : 1 - v);
            float below = v * (height + (flap ? .012f * (1 - Abs(2 * u - 1)) : 0));
            return worn.Cling(worn.On(x + width * (u - .5f), y - below, 1, fold, new(.012f, .012f)));
        }, 8, n, new(width, height), new(0, y, -.2f));
    }

    // Reuse the head, hair, hat and any equipment exactly as imported. The street
    // skeleton drives the surviving body triangles and each new fabric surface.
    private ArrayMesh Skinned(ArrayMesh source, int body, bool uniform)
    {
        var mesh = (ArrayMesh)source.Duplicate();
        mesh.ShadowMesh = null!;
        if (!uniform) mesh.SurfaceRemove(body);
        var surfaces = new Dictionary<int, List<int>>();
        for (int t = uniform ? _skin.Length : 0; t < _i.Count; t += 3)
        {
            int a = _i[t], b = _i[t + 1], c = _i[t + 2];
            if (a == b || a == c || b == c || _v[a].Part is Part.Head or Part.Hair) continue;
            if (Hidden(a) && Hidden(b) && Hidden(c)) continue;
            int key = _v[a].Part is Part.Body or Part.Dyed ? -1 : (int)_v[a].Weave;
            if (!surfaces.TryGetValue(key, out var triangles)) surfaces.Add(key, triangles = []);
            triangles.AddRange([a, b, c]);
        }
        bool Hidden(int i) => i < _hide.Length && _hide[i];

        foreach (var (key, triangles) in surfaces)
        {
            using var tool = new SurfaceTool();
            tool.Begin(Godot.Mesh.PrimitiveType.Triangles);
            tool.SetMaterial(key < 0 ? source.SurfaceGetMaterial(body) : Cloth((Weave)key));
            var made = new Dictionary<int, int>();
            foreach (int i in triangles)
            {
                if (!made.TryGetValue(i, out int index))
                {
                    made[i] = index = made.Count;
                    Point(_v[i]);
                }
                tool.AddIndex(index);
            }
            tool.GenerateTangents();
            tool.Commit(mesh);

            void Point(Vertex v)
            {
                tool.SetNormal(v.Normal);
                tool.SetUV(key < 0 ? v.Uv : v.Uv / .064f);
                tool.SetColor(key < 0 ? Colors.White : v.Tint);
                tool.SetBones([v.B0, v.B1, v.B2, v.B3]);
                tool.SetWeights([v.W0, v.W1, v.W2, v.W3]);
                tool.AddVertex(v.At);
            }
        }
        return mesh;
    }

    private static StandardMaterial3D Cloth(Weave weave)
    {
        Texture2D tile = Textiles.Map(weave);
        return new()
        {
            VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
            NormalEnabled = true, NormalTexture = tile, NormalScale = .8f,
            RoughnessTexture = tile, RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Blue,
            MetallicSpecular = weave == Weave.Shell ? .32f : .17f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
    }
}

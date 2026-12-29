using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Police;

/// <summary>How an arm is held, by its joints, so that what lies between two of these is a pose as well.
/// Angles in radians. The upper arm is turned from its frame at rest: x along it, the elbow shut round -z.</summary>
internal struct ArmPose
{
    internal Quaternion Upper;
    /// <summary>The elbow's bend; the forearm's turn, 0 with the thumb up, + with the palm up; the wrist bent back, and towards the thumb.</summary>
    internal float Elbow, Turn, Back, Side;
    /// <summary>How far the four fingers are shut, the first of them more than the others, their spread, and how far the thumb is shut.</summary>
    internal float Curl, First, Spread, Thumb;
}

/// <summary>The policeman's figure: his model and the joints that move it. Poses are in metres in his own space,
/// facing +z with his left at +x. Sleeves turn with the arms through bones of their own.</summary>
internal sealed class PoliceBody
{
    /// <summary>0 is his left, 1 his right.</summary>
    internal const int Left = 0, Right = 1;
    /// <summary>How many faces there are.</summary>
    internal const int Men = 3;

    private static PackedScene? _scene;
    private static readonly ArrayMesh?[] Portraits = new ArrayMesh?[Men];
    private static ShaderMaterial? _uniform, _kit, _gloves;
    private static readonly string[] Faces = ["m024", "m008", "m013"];
    // Outdoors all day.
    private static readonly Color[] Tan = [new(1, .97f, .94f), new(.86f, .75f, .67f), new(.84f, .72f, .62f)];

    internal readonly Node3D Model;
    internal readonly Skeleton3D Rig;
    private readonly MeshInstance3D _vest;
    private readonly Transform3D[] _rest, _g;
    private readonly int[] _parent;
    private readonly int[][] _below;
    private readonly int _pelvis, _spine1, _spine2, _neck, _head;
    private readonly Arm[] _arms = new Arm[2];
    private readonly (int Upper, int Lower, int End)[] _legs = new (int, int, int)[2];
    private readonly bool[] _moves;

    private sealed class Arm
    {
        internal int Clavicle, Shoulder, Upper0, Upper1, Upper, Elbow, Fore, Twist, Cuff, Hand;
        internal int[][] Fingers = [];
    }

    private static int Sign(int side) => side == Right ? 1 : -1;

    internal PoliceBody(Node3D parent, int face, float shown)
    {
        _scene ??= GD.Load<PackedScene>("res://police/officer.glb");
        Model = _scene.Instantiate<Node3D>();
        parent.AddChild(Model);
        Rig = (Skeleton3D)Model.FindChildren("*", "Skeleton3D", true, false)[0];
        _vest = null!;
        foreach (var node in Model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)node;
            string name = mesh.Name;
            if (name.StartsWith("Head", StringComparison.Ordinal) && name != "Head" + face)
            {
                mesh.Free();
                continue;
            }
            if (name == "Vest") (_vest, mesh.Visible) = (mesh, false);
            mesh.VisibilityRangeEnd = shown;
            // The three officers have their own tailored cap and equipment
            // surfaces on the head node. Preserve those surfaces and bind ids.
            int imported = mesh.Mesh.GetSurfaceCount();
            if (name == "Head" + face && mesh is { Mesh: ArrayMesh source, Skin: { } skin })
            {
                int head = Enumerable.Range(0, imported).FirstOrDefault(i =>
                    source.SurfaceGetMaterial(i).ResourceName == "head" + face, -1);
                if (head >= 0)
                {
                    if (Portraits[face] is not { } made || !GodotObject.IsInstanceValid(made))
                    {
                        var original = (BaseMaterial3D)Stuff("head" + face);
                        original.ResourceName = "head" + face;
                        made = Asan.Wardrobe.NativeHead(source, head, skin, Rig, 111 + face, original);
                        Portraits[face] = made;
                    }
                    if (made != source)
                    {
                        mesh.Mesh = made;
                        imported = made.GetSurfaceCount() - 1;
                    }
                }
            }
            for (int i = 0; i < imported; i++)
                mesh.SetSurfaceOverrideMaterial(i, Stuff(mesh.Mesh.SurfaceGetMaterial(i).ResourceName));
        }
        int n = Rig.GetBoneCount();
        (_rest, _g, _parent, _moves) = (new Transform3D[n], new Transform3D[n], new int[n], new bool[n]);
        for (int b = 0; b < n; b++) (_rest[b], _parent[b]) = (Rig.GetBoneGlobalRest(b).Orthonormalized(), Rig.GetBoneParent(b));
        bool Under(int b, int up)
        {
            for (; b >= 0; b = _parent[b]) if (b == up) return true;
            return false;
        }
        _below = [.. Enumerable.Range(0, n).Select(up => Enumerable.Range(0, n).Where(b => Under(b, up)).ToArray())];
        int Bone(string bone) => Rig.FindBone("Bip01 " + bone) is >= 0 and var b ? b : throw new InvalidOperationException("No bone " + bone);
        (_pelvis, _spine1, _spine2, _neck, _head) = (Bone("Pelvis"), Bone("Spine1"), Bone("Spine2"), Bone("Neck"), Bone("Head"));
        for (int s = 0; s < 2; s++)
        {
            string side = s == Left ? "L " : "R ";
            _arms[s] = new Arm
            {
                Clavicle = Bone(side + "Clavicle"), Shoulder = Bone(side + "Shoulder"), Upper0 = Bone(side + "UpperArm0"), Upper1 = Bone(side + "UpperArm1"), Upper = Bone(side + "UpperArm"),
                Elbow = Bone(side + "Elbow"), Fore = Bone(side + "Forearm"), Twist = Bone(side + "ForeTwist"), Cuff = Bone(side + "Cuff"), Hand = Bone(side + "Hand"),
                Fingers = [.. Enumerable.Range(0, 5).Select(f => new[] { "", "1", "2" }.Select(k => Bone($"{side}Finger{f}{k}")).ToArray())]
            };
            _legs[s] = (Bone(side + "Thigh"), Bone(side + "Calf"), Bone(side + "Foot"));
        }
        // What this moves. The face is left to itself.
        foreach (int b in _below[_pelvis]) _moves[b] = !(Under(b, _head) && b != _head);
    }

    internal bool Waistcoat { set => _vest.Visible = value; }

    private static int _wet = -1;
    private static bool _dark;

    internal static void Weather(float rain, bool dipped)
    {
        int wet = Mathf.RoundToInt(rain * 64);
        if (_uniform == null || wet == _wet && dipped == _dark) return;
        (_wet, _dark) = (wet, dipped);
        foreach (var material in new[] { _uniform, _kit!, _gloves! }) material.SetShaderParameter("wet", wet / 64f);
        foreach (var material in new[] { _kit!, _gloves! }) material.SetShaderParameter("lamps", dipped ? 1f : 0);
    }

    private static Material Stuff(string name)
    {
        ShaderMaterial Made(string shader) => new() { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        switch (name)
        {
            case "uniform":
                if (_uniform != null) return _uniform;
                _uniform = Made("police_cloth");
                _uniform.SetShaderParameter("yarn", Asan.Textiles.Map(Asan.Weave.Twill));
                foreach (var (slot, file) in new[] { ("picture", "uniform.jpg"), ("relief", "uniform_relief.jpg"), ("rough", "uniform_rough.png") })
                    _uniform.SetShaderParameter(slot, GD.Load<Texture2D>("res://police/" + file));
                return _uniform;
            case "kit":
                return _kit ??= Made("police_kit");
            case "gloves":
                if (_gloves != null) return _gloves;
                _gloves = Made("police_kit");
                _gloves.SetShaderParameter("threads", 2100f);
                return _gloves;
        }
        // A face of the city's cast.
        string id = Faces[name[^1] - '0'];
        bool hair = name.StartsWith("opacity", StringComparison.Ordinal);
        string part = hair ? "opacity" : "head";
        var skin = new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>($"res://climbers/city/{id}_{part}_color.{(hair ? "png" : "jpg")}"), Roughness = .62f, MetallicSpecular = .4f, AlbedoColor = Tan[name[^1] - '0'] };
        if (hair) (skin.Transparency, skin.AlphaScissorThreshold, skin.CullMode) = (BaseMaterial3D.TransparencyEnum.AlphaScissor, .4f, BaseMaterial3D.CullModeEnum.Disabled);
        else (skin.NormalEnabled, skin.NormalTexture) = (true, GD.Load<Texture2D>($"res://climbers/city/{id}_head_normal.jpg"));
        return skin;
    }

    // ---- The pose, joint by joint, from the hips out. ----

    /// <summary>Begin again from the figure as it was modelled, its hips moved and turned.</summary>
    internal void Begin(Vector3 hips, float yaw, float tilt)
    {
        Array.Copy(_rest, _g, _g.Length);
        for (int b = 0; b < _g.Length; b++) _g[b].Origin += hips;
        Turn(_pelvis, new Quaternion(Vector3.Up, yaw) * new Quaternion(Vector3.Back, tilt));
    }

    private void Turn(int bone, Quaternion by)
    {
        var (pivot, basis) = (_g[bone].Origin, new Basis(by));
        foreach (int b in _below[bone]) _g[b] = new(basis * _g[b].Basis, pivot + basis * (_g[b].Origin - pivot));
    }

    private void Set(int bone, Basis to)
    {
        var (pivot, by) = (_g[bone].Origin, to * _g[bone].Basis.Transposed());
        foreach (int b in _below[bone]) _g[b] = new(by * _g[b].Basis, pivot + by * (_g[b].Origin - pivot));
    }

    /// <summary>Lean forward, twist to the left and tilt to the left from the waist up.</summary>
    internal void Trunk(float lean, float twist, float tilt)
    {
        foreach (var (bone, share) in new[] { (_spine1, .55f), (_spine2, .45f) })
            Turn(bone, Quaternion.FromEuler(new(lean * share, twist * share, -tilt * share)));
    }

    /// <summary>Turn the face to the left and down, and cock it.</summary>
    internal void Look(float yaw, float down, float cock)
    {
        Turn(_neck, Quaternion.FromEuler(new(down * .35f, yaw * .42f, -cock * .4f)));
        Turn(_head, Quaternion.FromEuler(new(down * .65f, yaw * .58f, -cock * .6f)));
    }

    /// <summary>The frame of an upper arm that points somewhere and would swing its forearm towards somewhere else.</summary>
    internal static Quaternion Aim(Vector3 along, Vector3 shut)
    {
        var x = along.Normalized();
        var z = -x.Cross(shut).Normalized();
        return new Basis(x, z.Cross(x), z).GetRotationQuaternion();
    }

    /// <summary>The turn of the forearm that has the palm facing a way, as far as one goes.</summary>
    internal static float Facing(int side, Quaternion upper, float elbow, Vector3 palm)
    {
        var fore = new Basis(upper) * new Basis(Vector3.Back, -elbow);
        var hinge = -fore.Z;
        return Mathf.Clamp(Atan2(palm.Dot(hinge.Cross(fore.X)), palm.Dot(hinge * -Sign(side))), -1.5f, 1.65f);
    }

    internal void Reach(int side, in ArmPose p)
    {
        var arm = _arms[side];
        var upper = new Basis(p.Upper);
        // A shoulder blade goes along with an arm that is lifted above a certain height, and with one that reaches forward or across.
        float high = Acos(Mathf.Clamp(-upper.X.Y, -1, 1)), lift = .34f * Mathf.SmoothStep(.5f, 2.6f, high) * high * .62f;
        float ahead = Mathf.Clamp(upper.X.Z, -.6f, 1) * .16f * Sin(high);
        Turn(arm.Clavicle, new Quaternion(Vector3.Back, (side == Left ? 1 : -1) * lift) * new Quaternion(Vector3.Up, (side == Left ? -1 : 1) * ahead));
        var hung = _g[arm.Upper].Basis;
        Set(arm.Upper, upper);
        var fore = upper * new Basis(Vector3.Back, -p.Elbow);
        Set(arm.Fore, fore);
        var hinge = -fore.Z;
        int s = Sign(side);
        var palm = hinge * (-s * Cos(p.Turn)) + hinge.Cross(fore.X) * Sin(p.Turn);
        // Bent back, then towards the thumb.
        var along = fore.X * Cos(p.Back) - palm * Sin(p.Back);
        palm = palm * Cos(p.Back) + fore.X * Sin(p.Back);
        var thumb = along.Cross(palm) * s;
        along = along * Cos(p.Side) + thumb * Sin(p.Side);
        Set(arm.Hand, new Basis(along, palm, along.Cross(palm)));

        // The sleeve. It swings with the arm and takes up its turn little by little, over the shoulder and down to the cuff.
        var trunk = _g[arm.Clavicle].Basis * _rest[arm.Clavicle].Basis.Transposed();
        var from = trunk * _rest[arm.Upper].Basis;
        var swing = new Quaternion(from.X.Normalized(), upper.X.Normalized());
        var swung = new Basis(swing) * from;
        float turned = Signed(swung.Y, upper.Y, upper.X);
        Put(arm.Upper0, new Basis(About(upper.X, turned * .12f)) * swung);
        Put(arm.Upper1, new Basis(About(upper.X, turned * .55f)) * swung);
        Put(arm.Shoulder, new Basis(Quaternion.Identity.Slerp(swing, .5f)) * from);
        var straight = upper * (_rest[arm.Upper].Basis.Transposed() * _rest[arm.Fore].Basis);
        Put(arm.Elbow, new Basis(straight.GetRotationQuaternion().Slerp(fore.GetRotationQuaternion(), .5f)));
        // The palm's turn since the figure was modelled.
        var restPalm = (_rest[arm.Fore].Basis.Transposed() * _rest[arm.Hand].Basis).Y;
        float was = Atan2(restPalm.Z, restPalm.Y);
        var nowPalm = fore.Transposed() * (hinge * (-s * Cos(p.Turn)) + hinge.Cross(fore.X) * Sin(p.Turn));
        float twist = Mathf.AngleDifference(was, Atan2(nowPalm.Z, nowPalm.Y));
        Put(arm.Twist, new Basis(About(fore.X, twist * .5f)) * fore);
        Put(arm.Cuff, new Basis(About(fore.X, twist * .92f)) * fore);

        for (int f = 1; f < 5; f++)
        {
            float curl = f == 1 ? p.Curl + p.First : p.Curl * (1 + .05f * (f - 2));
            float open = p.Spread * (f switch { 1 => 1, 2 => .12f, 3 => -.6f, _ => -1.35f });
            for (int k = 0; k < 3; k++)
            {
                int bone = arm.Fingers[f][k];
                var by = About(_g[bone].Basis.Z, curl * (k switch { 0 => .72f, 1 => 1.12f, _ => .72f }));
                // Spread in the plane of the palm.
                if (k == 0) by = About(palm, -s * open) * by;
                Turn(bone, by);
            }
        }
        for (int k = 0; k < 3; k++) Turn(arm.Fingers[0][k], About(_g[arm.Fingers[0][k]].Basis.Z, p.Thumb * (k switch { 0 => .45f, 1 => .6f, _ => .75f })));
        void Put(int bone, Basis to) => _g[bone].Basis = to;
    }

    private static Quaternion About(Vector3 axis, float angle) => new(axis.Normalized(), angle);

    private static float Signed(Vector3 a, Vector3 b, Vector3 axis) => Atan2(a.Cross(b).Dot(axis), a.Dot(b));

    /// <summary>A foot on its place: the ankle's height over it, its heading and how far the heel is up.</summary>
    internal void Stand(int side, Vector3 at, float yaw, float heel)
    {
        var (upper, lower, end) = _legs[side];
        int s = side == Left ? 1 : -1;
        var ankle = _rest[end];
        var turn = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, heel);
        // The heel comes up round the ball of the foot.
        var ball = new Basis(Vector3.Up, yaw) * new Vector3(0, 0, .13f);
        var target = at + ball + turn * new Vector3(0, ankle.Origin.Y, -.13f);
        var hip = _g[upper].Origin;
        float a = _rest[upper].Origin.DistanceTo(_rest[lower].Origin), b = _rest[lower].Origin.DistanceTo(ankle.Origin);
        var way = hip.DirectionTo(target);
        float d = Math.Clamp(hip.DistanceTo(target), .2f, a + b - .0015f);
        var pole = (new Basis(Vector3.Up, yaw) * new Vector3(s * .06f, 0, 1)).Slide(way).Normalized();
        float along = (a * a + d * d - b * b) / (2 * d);
        var knee = way * along + pole * Sqrt(Max(0, a * a - along * along));
        var hinge = way.Cross(pole).Normalized();
        Swing(upper, _rest[lower].Origin - _rest[upper].Origin, knee.Normalized(), hinge);
        Swing(lower, ankle.Origin - _rest[lower].Origin, (way * d - knee).Normalized(), hinge);
        // The shoe was modelled turned out a little.
        Set(end, turn * new Basis(Vector3.Up, -s * Splay) * ankle.Basis);
    }

    /// <summary>How far each shoe points outward on the figure as it was modelled.</summary>
    private const float Splay = .27f;

    private void Swing(int bone, Vector3 along, Vector3 to, Vector3 hinge)
    {
        static Basis Frame(Vector3 x, Vector3 n)
        {
            x = x.Normalized();
            n = n.Slide(x).Normalized();
            return new(x, n.Cross(x), n);
        }
        // The knee's own hinge at rest lies across the shoe.
        int s = _legs[Left].Upper == bone || _legs[Left].Lower == bone ? 1 : -1;
        var rest = new Basis(Vector3.Up, s * Splay) * Vector3.Left;
        Set(bone, Frame(to, hinge) * Frame(along, rest).Transposed() * _rest[bone].Basis);
    }

    /// <summary>Give the pose to the model.</summary>
    internal void Show()
    {
        for (int b = 0; b < _g.Length; b++)
        {
            if (!_moves[b]) continue;
            int up = _parent[b];
            var local = up < 0 ? _g[b] : _g[up].AffineInverse() * _g[b];
            Rig.SetBonePoseRotation(b, local.Basis.GetRotationQuaternion());
            if (b == _pelvis) Rig.SetBonePosePosition(b, local.Origin);
        }
    }

    internal Transform3D At(string bone) => _g[Rig.FindBone("Bip01 " + bone)];
}

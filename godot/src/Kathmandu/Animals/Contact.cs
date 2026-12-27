using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Animals;
using Godot;

namespace Everest.Kathmandu.Animals;

/// <summary>The dark between an animal and the road, where the sky doesn't reach: without it whoever stands or lies in the
/// shade seems pasted on. Only the nearest few have it.</summary>
internal sealed class Contact
{
    private const int Most = 8, Side = 13;
    private const float Sight = 26;

    // What takes the light: along the trunk, at the head, and each foot.
    private static readonly (Joint On, float Thick, float Down)[] Parts =
    [
        (Joint.Hips, .9f, .8f), (Joint.Loin2, 1, .9f), (Joint.Back, 1.05f, 1), (Joint.Chest, 1, .9f), (Joint.Head, .45f, 0),
        (Joint.ToeR, .30f, .48f), (Joint.ToeL, .30f, .48f), (Joint.FingerR, .30f, .48f), (Joint.FingerL, .30f, .48f)
    ];

    private sealed class Patch
    {
        internal readonly ShaderMaterial Dark = new() { Shader = GD.Load<Shader>("res://shaders/beast_contact.gdshader"), RenderPriority = -1 };
        internal required MeshInstance3D Node;
        internal Vector2 Middle = new(float.NaN, 0);
        internal readonly float[] Heights = new float[Side * Side];
        internal readonly Vector4[] Spots = new Vector4[Parts.Length];
    }

    private readonly Patch[] _patches;
    private readonly Func<System.Numerics.Vector2, float> _ground;

    /// <param name="root">What the patches hang on.</param>
    /// <param name="ground">How high the ground is at a place on the plan.</param>
    internal Contact(Node3D root, Func<System.Numerics.Vector2, float> ground)
    {
        _ground = ground;
        var plane = new PlaneMesh { Size = Vector2.One, SubdivideWidth = Side - 2, SubdivideDepth = Side - 2 };
        _patches = [.. Enumerable.Range(0, Most).Select(i =>
        {
            var patch = new Patch { Node = new MeshInstance3D { Name = "Contact" + i, Mesh = plane, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off } };
            patch.Node.MaterialOverride = patch.Dark;
            root.AddChild(patch.Node);
            return patch;
        })];
    }

    internal void Show(Vector3 eye, IEnumerable<Body> all)
    {
        int n = 0;
        foreach (var (body, far) in all.Select(b => (b, Far: V(b.Root.At).DistanceTo(eye))).Where(b => b.Far < Sight).OrderBy(b => b.Far).Take(Most)) Lay(_patches[n++], body, far);
        for (; n < Most; n++) _patches[n].Node.Visible = false;
    }

    private void Lay(Patch patch, Body body, float far)
    {
        bool cow = body.Breed.Cow;
        float size = body.Looks.Size, thick = (cow ? .25f : .095f) * body.Looks.Girth, wide = (cow ? 3.2f : 1.5f) * size;
        var at = V(body.Root.At);
        // Laid anew once it has gone a little way.
        var middle = new Vector2(at.X, at.Z).Snapped(.04f);
        if (patch.Middle != middle || patch.Node.Scale.X != wide)
        {
            patch.Middle = middle;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < patch.Heights.Length; i++)
            {
                float h = patch.Heights[i] = _ground(new(middle.X + ((i % Side) / (Side - 1f) - .5f) * wide, middle.Y + ((i / Side) / (Side - 1f) - .5f) * wide));
                (low, high) = (Math.Min(low, h), Math.Max(high, h));
            }
            patch.Node.Position = new(middle.X, at.Y, middle.Y);
            patch.Node.Scale = new(wide, 1, wide);
            patch.Node.CustomAabb = new(new(-.5f, low - at.Y - .1f, -.5f), new(1, high - low + .2f, 1));
            patch.Dark.SetShaderParameter("middle", patch.Node.Position);
            patch.Dark.SetShaderParameter("wide", wide);
            patch.Dark.SetShaderParameter("heights", patch.Heights);
        }
        for (int i = 0; i < Parts.Length; i++)
        {
            var (on, part, down) = Parts[i];
            var p = body.World(body.Rig[on].Point(new(0, i < 5 || cow ? -down * thick : -.012f, 0)));
            patch.Spots[i] = new(p.X, p.Y, p.Z, part * thick * size);
        }
        patch.Dark.SetShaderParameter("spots", patch.Spots);
        patch.Dark.SetShaderParameter("strength", .8f * Math.Clamp((Sight - far) / 6, 0, 1));
        patch.Node.Visible = true;
    }

    private static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}

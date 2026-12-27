using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu.Monkeys;
using Godot;

namespace Everest.Swayambhu;

/// <summary>The dark between a monkey and what it stands, sits or lies on, where the sky doesn't reach: without it whoever is
/// in the shade seems pasted on. A patch lies over steps, ledges and the dome alike. Only the nearest few have one.</summary>
internal sealed class Shades
{
    private const int Most = 10, Side = 13;
    private const float Sight = 24, Wide = 1.32f, Cell = Wide / (Side - 1), Above = .35f, Below = 1.3f;

    // What takes the light: trunk, head, hands and feet, and how thick each is.
    private static readonly (Joint On, float Thick)[] Parts =
    [
        (Joint.Pelvis, .082f), (Joint.Spine2, .080f), (Joint.Chest, .080f), (Joint.Head, .046f),
        (Joint.FingersL, .021f), (Joint.FingersR, .021f), (Joint.FootL, .024f), (Joint.FootR, .024f), (Joint.Tail3, .016f)
    ];

    private sealed class Patch
    {
        internal readonly ShaderMaterial Dark = new() { Shader = GD.Load<Shader>("res://shaders/beast_contact.gdshader"), RenderPriority = -1 };
        internal required MeshInstance3D Node;
        internal Monkey? Of;
        internal Vector2I At;
        internal float From;
        internal float[] Heights = new float[Side * Side], Next = new float[Side * Side];
        internal readonly Vector4[] Spots = new Vector4[Parts.Length];
    }

    private readonly Patch[] _patches;
    private readonly Troop _troop;
    private readonly List<(Monkey Who, float Far)> _near = [];

    internal Shades(Node3D root, Troop troop)
    {
        _troop = troop;
        var plane = new PlaneMesh { Size = Vector2.One, SubdivideWidth = Side - 2, SubdivideDepth = Side - 2 };
        _patches = [.. Enumerable.Range(0, Math.Min(Most, troop.Monkeys.Count)).Select(i =>
        {
            var patch = new Patch { Node = new MeshInstance3D { Name = "Shade" + i, Mesh = plane, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off } };
            patch.Node.MaterialOverride = patch.Dark;
            patch.Node.Scale = new(Wide, 1, Wide);
            patch.Dark.SetShaderParameter("wide", Wide);
            root.AddChild(patch.Node);
            return patch;
        })];
    }

    internal void Show(Vector3 eye, float lens)
    {
        _near.Clear();
        foreach (var m in _troop.Monkeys)
        {
            float far = eye.DistanceTo(new(m.At.X, m.At.Y, m.At.Z)) / lens;
            if (far < Sight && Flat(m) > 0) _near.Add((m, far));
        }
        _near.Sort((a, b) => a.Far.CompareTo(b.Far));
        if (_near.Count > _patches.Length) _near.RemoveRange(_patches.Length, _near.Count - _patches.Length);
        // Who had a patch keeps it, so that its heights need not be asked for again.
        foreach (var p in _patches) if (p.Of is { } who && !_near.Exists(n => n.Who == who)) (p.Of, p.Node.Visible) = (null, false);
        foreach (var (who, far) in _near)
        {
            var patch = Array.Find(_patches, p => p.Of == who);
            bool begins = patch is null;
            patch ??= Array.Find(_patches, p => p.Of is null)!;
            patch.Of = who;
            Lay(patch, who, begins);
            patch.Dark.SetShaderParameter("strength", .85f * Flat(who) * Math.Clamp((Sight - far) / 6, 0, 1));
            patch.Node.Visible = true;
        }
    }

    // On a wall there is no floor to darken.
    private static float Flat(Monkey m) => Mathf.SmoothStep(.45f, .85f, m.Body.Up.Y);

    private void Lay(Patch patch, Monkey who, bool begins)
    {
        var at = new Vector2I(Mathf.RoundToInt(who.At.X / Cell), Mathf.RoundToInt(who.At.Z / Cell));
        bool anew = begins || Math.Abs(who.At.Y - patch.From) > .25f;
        if (anew || at != patch.At)
        {
            var by = at - patch.At;
            if (anew) patch.From = who.At.Y;
            float low = float.MaxValue, high = float.MinValue;
            for (int z = 0; z < Side; z++)
                for (int x = 0; x < Side; x++)
                {
                    int fromX = x + by.X, fromZ = z + by.Y;
                    bool known = !anew && fromX is >= 0 and < Side && fromZ is >= 0 and < Side;
                    float h = patch.Next[z * Side + x] = known ? patch.Heights[fromZ * Side + fromX] : Floor((at.X + x - Side / 2) * Cell, patch.From, (at.Y + z - Side / 2) * Cell);
                    (low, high) = (Math.Min(low, h), Math.Max(high, h));
                }
            (patch.Heights, patch.Next, patch.At) = (patch.Next, patch.Heights, at);
            patch.Node.Position = new(at.X * Cell, patch.From, at.Y * Cell);
            patch.Node.CustomAabb = new(new(-.5f, low - patch.From - .1f, -.5f), new(1, high - low + .2f, 1));
            patch.Dark.SetShaderParameter("middle", patch.Node.Position);
            patch.Dark.SetShaderParameter("heights", patch.Heights);
        }
        for (int i = 0; i < Parts.Length; i++)
        {
            var p = who.Body.Rig.At[(int)Parts[i].On];
            patch.Spots[i] = new(p.X, p.Y, p.Z, Parts[i].Thick * who.Body.Size);
        }
        patch.Dark.SetShaderParameter("spots", patch.Spots);
    }

    private float Floor(float x, float y, float z) => _troop.Solids.Find(new(x, y, z), System.Numerics.Vector3.UnitY, Above, Below, out var at, out _) ? at.Y : y - Below;
}

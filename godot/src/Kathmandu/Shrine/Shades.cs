using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu.Shrine;

/// <summary>On which sides something goes on into what stands beside it, so that no paving shows there.</summary>
[Flags] internal enum Joined { None, Left, Right, Both }

/// <summary>The dark round the foot of what stands on a board, a ledge or the paving, where little of the sky gets in. The
/// sun's shadows do this only in the sun: under an awning, in a niche or in a room a thing without it seems to float. All of
/// them are one draw. Set them out, then call Lay once.</summary>
internal sealed class Shades
{
    // From further off nobody sees them, unless they lie along a whole wall.
    private const float Far = 16;
    // Clear of the surface it lies on, so that the two don't fight for the same pixels.
    private const float Lift = .0015f;

    private readonly List<(Transform3D At, Color Foot, Color Kind)> _all = [];
    private readonly ShaderMaterial _finish = new() { Shader = GD.Load<Shader>("res://shaders/boudha_shade.gdshader") };
    private float _furthest;

    /// <summary>Whether what is set out next has lamps beside it that light it after dark.</summary>
    internal bool Lit { get; set; }

    /// <summary>Something stands at a place: half its width and depth in metres, how far out from it the dark reaches, how dark
    /// it is close to it, how round it is, from nought for a box to one, how far off it is still seen, and on which sides the
    /// dark ends square because something else begins there.</summary>
    internal void Under(Transform3D place, Vector2 half, float reach, float dark = .55f, float round = 1, float far = Far, Joined joined = Joined.None)
    {
        var turn = place.Basis.Orthonormalized();
        _all.Add((new(turn * Basis.FromScale(new(half.X + reach, 1, half.Y + reach)), place.Origin + turn.Y * Lift), new(half.X, half.Y, reach, dark),
            new(round, Lit ? 1 : 0, far / 100, (int)joined / 4f)));
        _furthest = Mathf.Max(_furthest, far);
    }

    internal void Lay(Node3D under)
    {
        if (_all.Count == 0) return;
        var many = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = true, InstanceCount = _all.Count,
            Mesh = new PlaneMesh { Size = Vector2.One * 2, Material = _finish }
        };
        var box = new Aabb(_all[0].At.Origin, Vector3.Zero);
        for (int i = 0; i < _all.Count; i++)
        {
            var (at, foot, kind) = _all[i];
            many.SetInstanceTransform(i, at);
            many.SetInstanceCustomData(i, foot);
            many.SetInstanceColor(i, kind);
            box = box.Expand(at.Origin);
        }
        many.CustomAabb = box.Grow(5);
        under.AddChild(new MultiMeshInstance3D
        {
            Name = "Shades", Multimesh = many, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = box.Size.Length() / 2 + _furthest
        });
        _all.Clear();
    }

    /// <summary>Tells them how dark the evening is, nought to one.</summary>
    internal void Step(float dusk) => _finish.SetShaderParameter("dusk", dusk);
}

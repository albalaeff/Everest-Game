using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Butter lamps and juniper smoke. Set out the lamps and the hearths, then call Light once, and Step every frame.</summary>
internal sealed class Fires(Kit kit, Node3D under)
{
    private readonly List<(Vector3 At, float Size, float Night)> _flames = [];
    private readonly List<Vector3> _hearths = [];
    private readonly List<(OmniLight3D Light, float Seed, float Full)> _glows = [];

    /// <summary>A flame of so many times the usual size. Some burn only after dark.</summary>
    internal void Flame(Vector3 at, float size, bool night = false) => _flames.Add((at, size, night ? 1 : 0));

    /// <summary>Smoke rises from here all day.</summary>
    internal void Hearth(Vector3 at) => _hearths.Add(at);

    /// <summary>A tray stand full of butter lamps, its front along z, and the light they shed.</summary>
    internal void Rack(Transform3D place)
    {
        kit.Put(under, "Stand", place, 20, 90);
        var cups = new List<Transform3D>();
        for (int tier = 0; tier < 3; tier++)
            for (int i = 0; i < 16; i++)
            {
                // Not every place on a tray is taken.
                if (kit.Roll(0f, 1) < .14f) continue;
                var p = place * new Vector3((i - 7.5f) * .138f + kit.Roll(-.012f, .012f), .795f + tier * .13f, (1 - tier) * .207f + kit.Roll(-.02f, .02f));
                cups.Add(new(new Basis(Vector3.Up, kit.Roll(0, Tau)), p));
                if (kit.Roll(0f, 1) < .9f) Flame(p + Vector3.Up * .093f, kit.Roll(.85f, 1.2f));
            }
        kit.Many(under, "Lamp", cups, null, 7, 32);
        Glow(place * new Vector3(0, 1.35f, .1f), 5.5f, .8f);
    }

    /// <summary>The light of many small flames together, after dark.</summary>
    internal void Glow(Vector3 at, float range, float full)
    {
        var lamp = new OmniLight3D
        {
            Name = "ButterLight" + _glows.Count, Position = at, OmniRange = range, OmniAttenuation = 1.2f, LightColor = new("ffb671"), LightSpecular = .3f, LightEnergy = 0, Visible = false,
            DistanceFadeEnabled = true, DistanceFadeBegin = 55, DistanceFadeLength = 15
        };
        under.AddChild(lamp);
        _glows.Add((lamp, kit.Roll(0, 50f), full));
    }

    /// <summary>Lights everything set out so far.</summary>
    internal void Light()
    {
        MultiMesh Quads(ShaderMaterial finish, int count) => new()
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = finish }, InstanceCount = count
        };
        void Show(string name, MultiMesh many, float high, float reach)
        {
            var box = new Aabb(many.GetInstanceTransform(0).Origin, Vector3.Zero);
            for (int i = 1; i < many.InstanceCount; i++) box = box.Expand(many.GetInstanceTransform(i).Origin);
            many.CustomAabb = box.Grow(1).Expand(box.End + Vector3.Up * high);
            under.AddChild(new MultiMeshInstance3D { Name = name + under.GetChildCount(), Multimesh = many, VisibilityRangeEnd = reach, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        if (_flames.Count > 0)
        {
            var fire = Quads(kit.Flame, _flames.Count);
            for (int i = 0; i < _flames.Count; i++)
            {
                fire.SetInstanceTransform(i, new(Basis.Identity, _flames[i].At));
                fire.SetInstanceCustomData(i, new(kit.Roll(0f, 1), _flames[i].Size, _flames[i].Night, 0));
            }
            Show("Flames", fire, 1, 170);
        }
        if (_hearths.Count > 0)
        {
            const int puffs = 16;
            var smoke = Quads(kit.Smoke, _hearths.Count * puffs);
            for (int i = 0; i < smoke.InstanceCount; i++)
            {
                smoke.SetInstanceTransform(i, new(Basis.Identity, _hearths[i / puffs]));
                smoke.SetInstanceCustomData(i, new((i % puffs + kit.Roll(0, .6f)) / puffs, 1.25f, 1, kit.Roll(0f, 1)));
            }
            Show("JuniperSmoke", smoke, 10, 90);
        }
        _flames.Clear();
        _hearths.Clear();
    }

    /// <summary>Lets the lamps flicker, by how dark it is and how far away the viewer is.</summary>
    internal void Step(float dusk, float away)
    {
        foreach (var (lamp, seed, full) in _glows)
        {
            lamp.Visible = dusk > .02f && away < 130;
            float t = kit.Seconds + seed;
            lamp.LightEnergy = dusk * full * (1 + .10f * Sin(t * 7.3f) + .07f * Sin(t * 12.1f + 1) + .05f * Sin(t * 23));
        }
    }
}

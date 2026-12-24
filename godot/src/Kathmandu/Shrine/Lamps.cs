using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>Butter lamps, juniper smoke, and the lamps that light the stupa after dark.</summary>
internal sealed partial class Precinct
{
    private readonly ShaderMaterial _flame = Finish("boudha_flame"), _smoke = Finish("steam");
    private readonly List<(OmniLight3D Light, float Seed, float Full)> _fires = [];
    private readonly List<SpotLight3D> _floods = [];
    private readonly List<Vector3> _hearths = [];

    private void Hearth(Vector3 at)
    {
        float turn = Atan2(-at.X, -at.Z);
        Put("Burner", new(new Basis(Vector3.Up, turn), at), 22, 60, 260);
        Pillar(at, .75f, 2.4f);
        _hearths.Add(at + Vector3.Up * 2.3f);
    }

    private void Lights()
    {
        // Racks of lamps stand with their backs to the houses, on both sides of the north and the south lane.
        var flames = new List<(Vector3 At, float Size, float Night)>();
        foreach (float bearing in BoudhaPlan.Racks)
        {
            var place = new Transform3D(new Basis(Vector3.Up, bearing + PI), Way(bearing) * BoudhaPlan.RackOut);
            Put("Stand", place, 20, 90);
            Solid(place.Origin + Vector3.Up * .5f, new(2.35f, 1, .66f), bearing);
            var cups = new List<Transform3D>();
            for (int tier = 0; tier < 3; tier++)
                for (int i = 0; i < 16; i++)
                {
                    // Not every place on a tray is taken.
                    if (_dice.NextSingle() < .14f) continue;
                    var p = place * new Vector3((i - 7.5f) * .138f + Roll(-.012f, .012f), .795f + tier * .13f, (1 - tier) * .207f + Roll(-.02f, .02f));
                    cups.Add(new(new Basis(Vector3.Up, Roll(0, Tau)), p));
                    if (_dice.NextSingle() < .9f) flames.Add((p + Vector3.Up * .093f, Roll(.85f, 1.2f), 0));
                }
            Many("Lamp", cups, 7, 32);
            Fire(place * new Vector3(0, 1.35f, .1f), 5.5f, .8f);
        }
        // After dark a lamp burns in every hole of the wheel wall, and round the edge of the first terrace.
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            float a = i * Tau / BoudhaPlan.Sides;
            var place = new Transform3D(new Basis(Vector3.Up, a), Way(a) * BoudhaPlan.Wall);
            for (int j = 1; j < BoudhaPlan.Bays; j++)
                if (i != BoudhaPlan.North || j is 1 or 2 or 7 or 8)
                    flames.Add((place * new Vector3((j - BoudhaPlan.Bays / 2f) * BoudhaPlan.Bay, 1.075f, .03f), 1.5f, 1));
        }
        var edge = new List<Transform3D>();
        var q = BoudhaPlan.Plinths[0];
        for (int i = 0; i < 4; i++)
        {
            var turn = new Basis(Vector3.Up, i * Tau / 4);
            for (float x = -q.Half + .6f; x < q.Half; x += .9f)
            {
                if (Abs(x) < 2.2f) continue;
                var p = turn * new Vector3(x, q.Top + .085f, q.Out);
                edge.Add(new(Basis.Identity, p));
                flames.Add((p + Vector3.Up * .093f, 1.15f, 1));
            }
        }
        Many("Lamp", edge, 9, 40);

        var fire = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = _flame }, InstanceCount = flames.Count
        };
        for (int i = 0; i < flames.Count; i++)
        {
            fire.SetInstanceTransform(i, new(Basis.Identity, flames[i].At));
            fire.SetInstanceCustomData(i, new(_dice.NextSingle(), flames[i].Size, flames[i].Night, 0));
        }
        fire.CustomAabb = new(new(-60, 0, -60), new(120, 5, 120));
        _root.AddChild(new MultiMeshInstance3D { Name = "Flames", Multimesh = fire, VisibilityRangeEnd = 170, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        const int puffs = 16;
        var smoke = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = _smoke }, InstanceCount = _hearths.Count * puffs
        };
        for (int i = 0; i < smoke.InstanceCount; i++)
        {
            smoke.SetInstanceTransform(i, new(Basis.Identity, _hearths[i / puffs]));
            smoke.SetInstanceCustomData(i, new((i % puffs + Roll(0, .6f)) / puffs, 1.25f, 1, _dice.NextSingle()));
        }
        smoke.CustomAabb = new(new(-50, 0, -50), new(100, 12, 100));
        _root.AddChild(new MultiMeshInstance3D { Name = "JuniperSmoke", Multimesh = smoke, VisibilityRangeEnd = 90, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        // Floodlights on the first terrace's corners look up at the dome, the eyes and the spire.
        for (int i = 0; i < 4; i++)
            foreach (var (high, energy, wide) in new[] { (13f, 10f, 32f), (25f, 24f, 17f) })
            {
                var at = Way(Tau / 8 + i * Tau / 4) * 41.5f + Vector3.Up * 2.7f;
                var lamp = new SpotLight3D
                {
                    Name = "Flood" + _floods.Count, SpotRange = 62, SpotAngle = wide, SpotAngleAttenuation = .7f, SpotAttenuation = .9f, LightColor = new("ffd9a0"), LightEnergy = 0, LightSpecular = .6f,
                    Visible = false, DistanceFadeEnabled = true, DistanceFadeBegin = 420, DistanceFadeLength = 80
                };
                lamp.SetMeta("full", energy);
                _root.AddChild(lamp);
                lamp.LookAtFromPosition(Centre + at, Centre + Vector3.Up * high);
                _floods.Add(lamp);
            }
    }

    private void Fire(Vector3 at, float range, float full)
    {
        var lamp = new OmniLight3D
        {
            Name = "ButterLight" + _fires.Count, Position = at, OmniRange = range, OmniAttenuation = 1.2f, LightColor = new("ffb671"), LightSpecular = .3f, LightEnergy = 0, Visible = false,
            DistanceFadeEnabled = true, DistanceFadeBegin = 55, DistanceFadeLength = 15
        };
        _root.AddChild(lamp);
        _fires.Add((lamp, _dice.NextSingle() * 50, full));
    }

    private void Glow(float dusk, float away)
    {
        foreach (var (lamp, seed, full) in _fires)
        {
            lamp.Visible = dusk > .02f && away < 130;
            float t = _seconds + seed;
            lamp.LightEnergy = dusk * full * (1 + .10f * Sin(t * 7.3f) + .07f * Sin(t * 12.1f + 1) + .05f * Sin(t * 23));
        }
        float night = Mathf.SmoothStep(.35f, .9f, dusk);
        foreach (var lamp in _floods)
        {
            lamp.Visible = night > .01f;
            lamp.LightEnergy = night * (float)lamp.GetMeta("full");
        }
    }
}

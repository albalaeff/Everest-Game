using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What drifts over the square: steam off the momo pots and kettles, incense and frying smoke.</summary>
internal sealed partial class Tole
{
    private ShaderMaterial? _air;

    private void Air(Node3D root)
    {
        const int puffs = 14;
        var sites = new List<(Vector3 At, float Size, float Kind)>();
        foreach (var (at, size) in _steam) sites.Add((at, size, 0));
        foreach (var at in _smoke) sites.Add((at, .35f, 1));
        if (sites.Count == 0) return;
        _air = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/steam.gdshader") };
        _air.SetShaderParameter("grain", Surface.GetShaderParameter("grain"));
        var mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = _air },
            InstanceCount = sites.Count * puffs
        };
        int n = 0;
        foreach (var (at, size, kind) in sites)
            for (int i = 0; i < puffs; i++)
            {
                mesh.SetInstanceTransform(n, new(Basis.Identity, at - Streets.Ason));
                mesh.SetInstanceCustomData(n++, new((i + _c.R(0, .6f)) / puffs, size, kind, _c.R(0, 1)));
            }
        mesh.CustomAabb = new(new(-70, -8, -70), new(140, 14, 140));
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "AsanSteam", Multimesh = mesh, Position = Streets.Ason, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private readonly List<Vector3> _bulbs = [];
    private readonly List<OmniLight3D> _lamps = [];

    // The shops' bulbs light the lanes after sunset: every few metres one stands for its neighbours.
    private void Lamps(Node3D root)
    {
        _bulbs.Insert(0, P2(1.6f, 5) + Vector3.Up * 2.1f);
        foreach (var at in _bulbs)
        {
            if (_lamps.Count == 20) break;
            if (_lamps.Exists(l => l.Position.DistanceTo(at) < 6.5f)) continue;
            var lamp = new OmniLight3D
            {
                Name = "AsanLamp" + _lamps.Count, Position = at, OmniRange = 11, OmniAttenuation = 1.1f, LightColor = new("ffc27d"), LightSpecular = .4f,
                LightEnergy = 0, Visible = false, DistanceFadeEnabled = true, DistanceFadeBegin = 60, DistanceFadeLength = 20
            };
            root.AddChild(lamp);
            _lamps.Add(lamp);
        }
    }

    internal void Step(float dt, CityDay day)
    {
        // The low winter sun leaves the lanes dark well before the day is out.
        float dusk = 1 - Mathf.SmoothStep(.4f, .97f, day.Daylight);
        Surface.SetShaderParameter("dusk", dusk);
        Surface.SetShaderParameter("rain", day.Rain);
        _air?.SetShaderParameter("light", Mathf.Lerp(.05f, .85f, day.Daylight));
        foreach (var lamp in _lamps)
        {
            lamp.Visible = dusk > .02f;
            lamp.LightEnergy = dusk * 13;
        }
        Loft.Step(dt, day);
    }

    /// <summary>A street dog asleep in the first patch of sun, curled nose to tail.</summary>
    private void Dog(float x, float z, float yaw)
    {
        _c.Level = 1;
        _c.Place(P2(x, z), yaw);
        Color coat = new("80664a"), back = new("5a4636"), pale = new("b09b7e"), dark = new("2e2621");
        // One skin from rump to nose, bent round until the muzzle lies on the hind paws.
        ReadOnlySpan<(float A, float R, float Wide, float High)> body =
        [
            (-2.2f, .2f, .004f, .004f), (-2.1f, .2f, .055f, .06f), (-1.85f, .2f, .092f, .095f), (-1.5f, .2f, .102f, .108f), (-1.05f, .2f, .092f, .1f), (-.6f, .205f, .098f, .108f),
            (-.1f, .21f, .11f, .12f), (.35f, .212f, .112f, .122f), (.75f, .21f, .098f, .11f), (1.1f, .2f, .074f, .085f), (1.42f, .18f, .06f, .066f), (1.72f, .155f, .06f, .062f),
            (2f, .13f, .057f, .056f), (2.3f, .105f, .042f, .043f), (2.75f, .085f, .028f, .029f), (3.3f, .075f, .023f, .024f), (3.6f, .073f, .014f, .015f), (3.66f, .073f, .002f, .002f)
        ];
        var rings = body.ToArray();
        _c.Sheet((u, v) =>
        {
            float k = v * (rings.Length - 1);
            int i = Math.Min((int)k, rings.Length - 2);
            var (p, q) = (rings[i], rings[i + 1]);
            float t = k - i, a = Mathf.Lerp(p.A, q.A, t), r = Mathf.Lerp(p.R, q.R, t), wide = Mathf.Lerp(p.Wide, q.Wide, t), high = Mathf.Lerp(p.High, q.High, t);
            float b = u * Tau, lift = Max(high * .86f, a > 1.4f ? Mathf.Lerp(.07f, .052f, Clamp01((a - 1.4f) / 1.2f)) : 0);
            float sag = Sin(b) < 0 ? .84f : 1;
            return new(Sin(a) * (r + Cos(b) * wide), lift + Sin(b) * high * sag, Cos(a) * (r + Cos(b) * wide));
        }, 18, 51, new(.6f, 1.2f), coat, Stuff.Cloth, 0, (u, v) => .62f + .3f * Abs(u - .25f) * 2 + (v > .8f ? .12f : 0));
        Vector3 On(float a, float r, float y) => new(Sin(a) * r, y, Cos(a) * r);
        _c.Blob(new Transform3D(Basis.Identity, On(3.62f, .073f, .06f)), new(.013f, .011f, .012f), 8, 6, 0, dark, Stuff.Cloth, 0);
        foreach (int s in new[] { -1, 1 })
        {
            // Ears folded back from the skull, eyes shut.
            _c.Blob(new Transform3D(new Basis(Vector3.Up, 1.75f) * new Basis(Vector3.Back, s * -.5f), On(1.72f, .155f + s * .042f, .128f)), new(.012f, .034f, .026f), 8, 6, 0, back, Stuff.Cloth, 0);
            _c.Blob(new Transform3D(new Basis(Vector3.Up, 2.2f), On(2.2f, .113f + s * .037f, .078f)), new(.004f, .003f, .009f), 6, 4, 0, dark, Stuff.Cloth, 0);
        }
        // Thigh, folded legs and a tail drawn round the paws.
        _c.Blob(new Transform3D(new Basis(Vector3.Up, -1.6f), On(-1.65f, .19f, .09f)), new(.105f, .088f, .1f), 14, 9, .01f, coat, Stuff.Cloth, 0);
        _c.Tube([On(-1.2f, .13f, .04f), On(-1.7f, .085f, .026f), On(-2.6f, .08f, .022f), On(-3.1f, .11f, .02f)], .021f, 8, pale, Stuff.Cloth);
        _c.Tube([On(.75f, .13f, .05f), On(.2f, .08f, .026f), On(-.7f, .05f, .022f), On(-1.4f, .06f, .02f)], .02f, 8, pale, Stuff.Cloth);
        _c.Tube([On(-2f, .27f, .05f), On(-2.4f, .25f, .03f), On(-2.9f, .2f, .024f), On(-3.4f, .165f, .022f), On(-3.8f, .15f, .02f)], .018f, 8, back, Stuff.Cloth);
        Solid(_c.Frame, new(0, .15f, 0), new(.6f, .3f, .6f), false);
    }
}

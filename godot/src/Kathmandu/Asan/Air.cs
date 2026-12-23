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
        Flock(dt);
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

    private struct Pigeon
    {
        internal Vector3 At, From, To;
        internal float Yaw, Fly, Long, Wait, Seed;
        internal bool High;
    }

    private Pigeon[] _pigeons = [];
    private MultiMesh? _flock;
    private readonly Random _whim = new(77);
    private float[] _wings = [];
    /// <summary>Whoever may put the birds up, set by the crowd every frame.</summary>
    internal readonly List<Vector3> Walkers = [];
    /// <summary>Pigeons put up by feet since this was last cleared, and where.</summary>
    internal int Startled;
    internal Vector3 Fright;

    private void Pigeons(Node3D root)
    {
        _pigeons = new Pigeon[40];
        for (int i = 0; i < _pigeons.Length; i++)
        {
            bool high = i % 3 == 0 && Perches.Count > 0;
            var p = high ? Perches[_whim.Next(Perches.Count)] : Peck();
            _pigeons[i] = new Pigeon { At = p, High = high, Yaw = _whim.NextSingle() * Tau, Wait = _whim.NextSingle() * 5, Seed = _whim.NextSingle(), Fly = 2 };
        }
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pigeon.gdshader") };
        _flock = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Bird(material), InstanceCount = _pigeons.Length,
            CustomAabb = new(new(-60, -10, -60), new(120, 30, 120))
        };
        _wings = new float[_pigeons.Length * 16];
        root.AddChild(new MultiMeshInstance3D { Name = "AsanPigeons", Multimesh = _flock, Position = Streets.Ason });
    }

    // Grain is thrown for them by the fish stone and in front of the goddess's steps.
    private Vector3 Peck()
    {
        var (x, z) = _whim.Next(2) == 0 ? (-1.2f, -1.6f) : (3.4f, .6f);
        float a = _whim.NextSingle() * Tau, r = 1.7f * Sqrt(_whim.NextSingle());
        return P2(x + Sin(a) * r, z + Cos(a) * r);
    }

    // A pigeon a third of a metre long: body, neck, tail and two wings that the shader opens.
    private static ArrayMesh Bird(Material material)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        const int around = 10;
        // z, height, half-width, half-height, shade
        var rings = new (float Z, float Y, float W, float H, Color C)[]
        {
            (.165f, .172f, .001f, .001f, new("2a2a2c")), (.148f, .176f, .007f, .006f, new("55504d")), (.135f, .182f, .017f, .018f, new("4f5a68")), (.112f, .186f, .023f, .024f, new("4a5666")),
            (.094f, .165f, .023f, .026f, new("3f6a5c")), (.082f, .135f, .034f, .036f, new("5b4a6c")), (.05f, .112f, .048f, .048f, new("76808c")), (0, .1f, .055f, .05f, new("8b949e")),
            (-.05f, .098f, .047f, .04f, new("959da6")), (-.1f, .1f, .03f, .022f, new("a8aeb4")), (-.14f, .099f, .03f, .007f, new("6c747c")), (-.2f, .094f, .038f, .004f, new("33373c"))
        };
        for (int i = 0; i < rings.Length - 1; i++)
            for (int k = 0; k < around; k++)
            {
                (Vector3 P, Color C) V(int r, int s)
                {
                    float a = s * Tau / around;
                    var g = rings[r];
                    return (new(Sin(a) * g.W, g.Y + Cos(a) * g.H, g.Z), g.C);
                }
                foreach (var (r, s) in stackalloc[] { (i, k), (i + 1, k), (i, k + 1), (i, k + 1), (i + 1, k), (i + 1, k + 1) })
                {
                    var (p, c) = V(r, s);
                    tool.SetColor(c);
                    tool.SetUV(Vector2.Zero);
                    tool.SetSmoothGroup(0);
                    tool.AddVertex(p);
                }
            }
        // Wings: x of UV is metres from the shoulder, y picks the side.
        foreach (int s in new[] { -1, 1 })
            for (int i = 0; i < 5; i++)
            {
                Vector3 V(int k, bool back)
                {
                    float x = k * .052f;
                    return new(s * (.03f + x), .135f, back ? -.055f - .012f * k + .004f * k * k : .06f - .008f * k * k * .5f);
                }
                Color c = i > 2 ? new("3b4046") : i == 1 ? new("565d66") : new("9aa2ab");
                foreach (var (k, back) in stackalloc[] { (i, false), (i + 1, false), (i, true), (i + 1, false), (i + 1, true), (i, true) })
                {
                    tool.SetColor(c);
                    tool.SetUV(new(k * .052f + .0001f, s));
                    tool.AddVertex(V(k, back));
                }
            }
        // Legs
        foreach (int s in new[] { -1, 1 })
            foreach (var (x, z, y) in stackalloc[] { (.0f, .0f, .07f), (.006f, .0f, .07f), (.003f, .012f, 0f) })
            {
                tool.SetColor(new("b5483f"));
                tool.SetUV(new(0, 0));
                tool.AddVertex(new(s * .018f + x, y, z));
            }
        tool.GenerateNormals();
        tool.SetMaterial(material);
        return tool.Commit();
    }

    private void Flock(float dt)
    {
        if (_flock is null) return;
        for (int i = 0; i < _pigeons.Length; i++)
        {
            ref var p = ref _pigeons[i];
            float lift = 0, peck = 0, flap = 0;
            if (p.Fly < 1)
            {
                p.Fly += dt / p.Long;
                float t = Mathf.Clamp(p.Fly, 0, 1), e = t * t * (3 - 2 * t);
                var way = p.To - p.From;
                p.At = p.From.Lerp(p.To, e) + Vector3.Up * (Sin(PI * t) * (1.6f + way.Length() * .13f)) + way.Cross(Vector3.Up) * .16f * Sin(PI * t) * (p.Seed - .5f);
                p.Yaw = Mathf.LerpAngle(p.Yaw, Atan2(way.X, way.Z), 1 - Exp(-6 * dt));
                lift = Mathf.SmoothStep(0, .06f, t) * (1 - Mathf.SmoothStep(.94f, 1, t));
                flap = lift;
                if (p.Fly >= 1) (p.At, p.Wait) = (p.To, p.High ? 12 + _whim.NextSingle() * 30 : 2 + _whim.NextSingle() * 4);
            }
            else
            {
                p.Wait -= dt;
                bool scared = false;
                if (!p.High) foreach (var w in Walkers) scared |= Abs(w.X - p.At.X) < .8f && Abs(w.Z - p.At.Z) < .8f && w.DistanceSquaredTo(p.At with { Y = w.Y }) < .62f;
                if (scared || p.Wait < 0)
                {
                    if (scared || _whim.NextSingle() < (p.High ? .4f : .04f))
                    {
                        bool up = Perches.Count > 0 && (p.High ? _whim.NextSingle() < .5f : scared && _whim.NextSingle() < .6f);
                        if (scared) (Startled, Fright) = (Startled + 1, p.At);
                        p.From = p.At;
                        p.To = up ? Perches[_whim.Next(Perches.Count)] : Peck();
                        p.High = up;
                        p.Fly = 0;
                        p.Long = .7f + p.From.DistanceTo(p.To) / 5.5f;
                    }
                    else
                    {
                        p.Wait = 1.2f + _whim.NextSingle() * 3;
                        p.Seed = _whim.NextSingle();
                    }
                }
                else if (!p.High && p.Wait < .9f && p.Seed > .35f)
                {
                    // A few quick steps between pecks.
                    p.Yaw += (p.Seed - .67f) * 5 * dt;
                    p.At += new Vector3(Sin(p.Yaw), 0, Cos(p.Yaw)) * dt * .22f;
                }
                peck = p.High ? 0 : Mathf.SmoothStep(.2f, .8f, Sin(p.Wait * 4.6f + p.Seed * 9)) * (p.Wait > .9f ? 1 : 0);
            }
            int o = i * 16;
            float c = Cos(p.Yaw), s = Sin(p.Yaw);
            var at = p.At - Streets.Ason;
            (_wings[o], _wings[o + 1], _wings[o + 2], _wings[o + 3]) = (c, 0, s, at.X);
            (_wings[o + 4], _wings[o + 5], _wings[o + 6], _wings[o + 7]) = (0, 1, 0, at.Y);
            (_wings[o + 8], _wings[o + 9], _wings[o + 10], _wings[o + 11]) = (-s, 0, c, at.Z);
            (_wings[o + 12], _wings[o + 13], _wings[o + 14], _wings[o + 15]) = (lift, flap * p.Fly * p.Long, peck, i * .37f % 1);
        }
        _flock.Buffer = _wings;
    }
}

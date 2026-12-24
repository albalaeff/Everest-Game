using System;
using System.Collections.Generic;
using Everest.Core.Kathmandu;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Shrine;

/// <summary>The Boudhanath Stupa and what stands in its square: the modelled parts in their places, each at three
/// levels of detail, and what one can walk into. Sizes in BoudhaPlan, models from tools/boudha, notes and references
/// in docs/kathmandu-boudhanath.md.</summary>
internal sealed partial class Precinct
{
    private const string Folder = "res://boudha/";
    private readonly Node3D _root;
    private readonly StaticBody3D _solid = new() { Name = "BoudhaSolid" };
    private readonly Dictionary<string, Mesh[]> _parts = [];
    private readonly ShaderMaterial _lime = Finish("boudha_lime"), _gilt = Finish("boudha_gilt"), _open = Finish("boudha_gilt_open"),
        _face = Finish("boudha_face"), _cloth = Finish("boudha_cloth");
    private readonly ShaderMaterial[] _all;
    private readonly Random _dice = new(108);
    private float _seconds;

    /// <summary>Its middle on the ground, in the city.</summary>
    internal Vector3 Centre { get; }

    private static ShaderMaterial Finish(string name) => new() { Shader = GD.Load<Shader>($"res://shaders/{name}.gdshader") };
    private static Texture2D Picture(string name) => GD.Load<Texture2D>($"{Folder}{name}.jpg");
    private static Vector3 Way(float bearing) => new(Sin(bearing), 0, Cos(bearing));
    private float Roll(float a, float b) => a + (b - a) * _dice.NextSingle();

    internal Precinct(Node3D city, Vector3 centre, Texture2D grain)
    {
        Centre = centre;
        _root = new Node3D { Name = "Boudhanath", Position = centre };
        city.AddChild(_root);
        _root.AddChild(_solid);
        _lime.SetShaderParameter("relief", Picture("lime_relief"));
        _lime.SetShaderParameter("stains", Picture("dome_stains"));
        foreach (var m in new[] { _gilt, _open })
        {
            m.SetShaderParameter("gilt", Picture("gilt"));
            m.SetShaderParameter("relief", Picture("gilt_relief"));
        }
        _face.SetShaderParameter("picture", Picture("eyes"));
        _face.SetShaderParameter("relief", Picture("eyes_relief"));
        _flag.SetShaderParameter("print", Picture("flag_print"));
        _smoke.SetShaderParameter("grain", grain);
        foreach (var m in new[] { _lime, _gilt, _open }) m.SetShaderParameter("grain", grain);
        _all = [_lime, _gilt, _open, _face, _cloth, _flag, _flame];
        Load();
        Monument();
        Court();
        Wall();
        Solids();
        Flags();
        Lights();
    }

    private void Load()
    {
        var scene = GD.Load<PackedScene>(Folder + "Stupa.glb").Instantiate();
        var finish = new Dictionary<string, Material> { ["lime"] = _lime, ["gilt"] = _gilt, ["gilt_open"] = _open, ["face"] = _face, ["cloth"] = _cloth };
        foreach (var child in scene.GetChildren())
        {
            if (child is not MeshInstance3D { Mesh: { } mesh }) continue;
            for (int i = 0; i < mesh.GetSurfaceCount(); i++) mesh.SurfaceSetMaterial(i, finish[mesh.SurfaceGetMaterial(i).ResourceName]);
            string name = child.Name;
            int cut = name.LastIndexOf('_'), level = name[^1] - '0';
            var levels = _parts.TryGetValue(name[..cut], out var got) ? got : [];
            if (levels.Length <= level) Array.Resize(ref levels, level + 1);
            levels[level] = mesh;
            _parts[name[..cut]] = levels;
        }
        scene.Free();
    }

    // How far the levels of a part reach, from its middle. Past the last it is gone; nought is for ever.
    private void Put(string part, Transform3D at, params ReadOnlySpan<float> reach) => Put(_root, part, at, reach);

    private void Put(Node3D under, string part, Transform3D at, params ReadOnlySpan<float> reach)
    {
        var levels = _parts[part];
        for (int i = 0; i < levels.Length; i++)
            under.AddChild(Ranged(new MeshInstance3D { Name = part + under.GetChildCount(), Mesh = levels[i], Transform = at }, reach, i));
    }

    private static T Ranged<T>(T node, ReadOnlySpan<float> reach, int level) where T : GeometryInstance3D
    {
        node.VisibilityRangeBegin = level == 0 ? 0 : reach[level - 1];
        node.VisibilityRangeEnd = reach[level];
        return node;
    }

    private static Transform3D At(float x, float y, float z, float turn = 0) => new(new Basis(Vector3.Up, turn), new(x, y, z));

    private void Monument()
    {
        // From the path round it the middle is 52 m away: everything there is seen at its best.
        // Their shadows are cast by the next level down, which is a quarter as heavy and no different at the edge.
        foreach (var part in new[] { "Plinths", "Dome", "Harmika", "Spire", "Parasol" })
        {
            Put(part, Transform3D.Identity, 82, 210, 0);
            _root.GetChild<GeometryInstance3D>(_root.GetChildCount() - 3).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _root.AddChild(new MeshInstance3D { Name = part + "Shadow", Mesh = _parts[part][1], VisibilityRangeEnd = 82, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly });
        }
        // A small figure in each niche of the dome, in eight groups that come and go by themselves.
        var spots = new List<Transform3D>[8];
        for (int i = 0; i < 8; i++) spots[i] = [];
        for (int i = 0; i < 108; i++)
        {
            float a = (i + .5f) * Tau / 108;
            var p = Way(a) * 18.0f;
            spots[i * 8 / 108].Add(new(new Basis(Vector3.Up, a).Scaled(Vector3.One * Roll(1.22f, 1.32f)), p with { Y = 7.08f }));
        }
        foreach (var group in spots) Many("Buddha", group, 24, 95);
    }

    private void Many(string part, List<Transform3D> at, params ReadOnlySpan<float> reach) => Many(_root, part, at, null, reach);

    private MultiMesh[] Many(Node3D under, string part, List<Transform3D> at, Func<int, Color>? custom, params ReadOnlySpan<float> reach)
    {
        var levels = _parts[part];
        var made = new MultiMesh[levels.Length];
        for (int i = 0; i < levels.Length; i++)
        {
            var many = made[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = custom != null, Mesh = levels[i], InstanceCount = at.Count };
            for (int j = 0; j < at.Count; j++)
            {
                many.SetInstanceTransform(j, at[j]);
                if (custom != null) many.SetInstanceCustomData(j, custom(j));
            }
            under.AddChild(Ranged(new MultiMeshInstance3D { Name = part + under.GetChildCount(), Multimesh = many }, reach, i));
        }
        return made;
    }

    /// <summary>What stands on the first terrace, along the wall and in the ring of houses.</summary>
    private void Court()
    {
        float terrace = BoudhaPlan.Plinths[0].Top;
        for (int i = 0; i < 4; i++)
        {
            var turn = new Basis(Vector3.Up, i * Tau / 4);
            foreach (int s in new[] { 1, -1 })
            {
                var p = turn * new Vector3(s * 17.4f, terrace, 37.2f);
                Put("Chorten", new(turn, p), 30, 80, 400);
                Solid(p + Vector3.Up * 1.1f, new(2.2f, 2.2f, 2.2f), i * Tau / 4);
            }
            var pole = turn * new Vector3(30.2f, terrace, 30.2f);
            Put("Mast", new(turn, pole), 45, 260);
            Solid(pole + Vector3.Up, new(.7f, 2, .7f), i * Tau / 4);
        }
        // The pair that kneels at the foot of the north stairs' second flight.
        foreach (int s in new[] { 1, -1 })
        {
            Put("Elephant", At(s * 3.3f, terrace, -34.6f, PI), 34, 120);
            Solid(new(s * 3.3f, terrace + .7f, -34.6f), new(1.1f, 1.4f, 2.4f), 0);
        }
        // Hearths for juniper on both sides of the way in, inside the wall.
        foreach (int s in new[] { 1, -1 }) Hearth(Way(PI + s * .17f) * 44.9f);
        // Two monasteries stand among the houses, one across from the way in.
        foreach (float slot in BoudhaPlan.Gompas)
        {
            float a = slot * Tau / BoudhaPlan.Houses;
            Put("Gompa", new(new Basis(Vector3.Up, a + PI), Way(a) * BoudhaPlan.Fronts), 62, 150, 900);
        }
    }

    private void Solid(Vector3 p, Vector3 size, float turn) =>
        _solid.AddChild(new CollisionShape3D { Position = p, Rotation = Vector3.Up * turn, Shape = new BoxShape3D { Size = size } });

    private void Pillar(Vector3 p, float radius, float high) =>
        _solid.AddChild(new CollisionShape3D { Position = p + Vector3.Up * high / 2, Shape = new CylinderShape3D { Radius = radius, Height = high } });

    // Boxes and cylinders for the big shapes: the terraces can be walked, up the ramps their stairs make.
    private void Solids()
    {
        float low = 0;
        for (int i = 0; i < 3; i++)
        {
            var q = BoudhaPlan.Plinths[i];
            float high = q.Top + 1, y = q.Top - high / 2;
            Solid(new(0, y, 0), new(2 * q.Out, high, 2 * q.Half), 0);
            Solid(new(0, y, 0), new(2 * q.Half, high, 2 * q.Out), 0);
            Solid(new(0, y, 0), new(2 * q.Corner, high, 2 * q.Corner), 0);
            var (wide, tread) = BoudhaPlan.Stairs[i];
            float rise = q.Top - low, run = Round(rise / .175f) * tread, slope = Atan2(rise, run), length = Sqrt(rise * rise + run * run);
            for (int side = 0; side < 4; side++)
            {
                float a = side * Tau / 4;
                var turn = new Basis(Vector3.Up, a);
                // The ramp's top runs through the edges of the steps.
                var ramp = turn * new Basis(Vector3.Right, slope);
                var mid = turn * new Vector3(0, low + rise / 2, q.Out + run / 2) - ramp.Y * .2f;
                _solid.AddChild(new CollisionShape3D { Transform = new(ramp, mid), Shape = new BoxShape3D { Size = new(wide, .4f, length + .1f) } });
                foreach (int s in new[] { 1, -1 })
                    Solid(turn * new Vector3(s * (wide / 2 + .21f), low + .7f, q.Out + run / 2 + .15f), new(.42f, 1.4f + rise * .5f, run + .8f), a);
            }
            low = q.Top;
        }
        Pillar(new(0, low, 0), 19.5f, 1);
        Pillar(new(0, low, 0), BoudhaPlan.DomeRadius + 1, 9);
        Pillar(new(0, low + 9, 0), 10, 12);
        // The wall, with its way in left open.
        for (int i = 0; i < BoudhaPlan.Sides; i++)
        {
            float a = i * Tau / BoudhaPlan.Sides, r = BoudhaPlan.Wall - BoudhaPlan.Thick / 2;
            var turn = new Basis(Vector3.Up, a);
            if (i != BoudhaPlan.North) Solid(turn * new Vector3(0, 1.3f, r), new(BoudhaPlan.Side, 2.6f, BoudhaPlan.Thick + .16f), a);
            else
                foreach (int s in new[] { 1, -1 })
                {
                    float w = BoudhaPlan.Side / 2 - BoudhaPlan.Gate;
                    Solid(turn * new Vector3(s * (BoudhaPlan.Gate + w / 2), 1.3f, r), new(w, 2.6f, BoudhaPlan.Thick + .16f), a);
                }
            float b = a + PI / BoudhaPlan.Sides;
            Solid(Way(b) * 47.84f + Vector3.Up * 1.3f, new(.9f, 2.6f, 1.75f), b);
        }
        foreach (float slot in BoudhaPlan.Gompas)
        {
            float a = slot * Tau / BoudhaPlan.Houses;
            var turn = new Basis(Vector3.Up, a);
            Solid(turn * new Vector3(0, 5, BoudhaPlan.Fronts + 5.05f), new(16.4f, 11, 5.5f), a);
            foreach (int s in new[] { 1, -1 }) Solid(turn * new Vector3(s * 5.95f, 5, BoudhaPlan.Fronts + 3.9f), new(4.5f, 11, 7.8f), a);
            Solid(turn * new Vector3(0, .1f, BoudhaPlan.Fronts + 1.2f), new(7.4f, 1.04f, 2.4f), a);
        }
    }

    internal void Step(float dt, Vector3 viewer, CityDay day)
    {
        _seconds += dt;
        float away = new Vector2(viewer.X - Centre.X, viewer.Z - Centre.Z).Length();
        if (away > 900) return;
        float dusk = 1 - Mathf.SmoothStep(.06f, .55f, day.Daylight);
        foreach (var m in _all)
        {
            m.SetShaderParameter("seconds", _seconds);
            m.SetShaderParameter("rain", day.Rain);
        }
        _lime.SetShaderParameter("dusk", dusk);
        _flame.SetShaderParameter("dusk", dusk);
        _smoke.SetShaderParameter("light", Mathf.Lerp(.05f, .85f, day.Daylight));
        Glow(dusk, away);
        if (away < 130) Settle();
    }
}

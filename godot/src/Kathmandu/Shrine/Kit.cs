using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu.Shrine;

/// <summary>What a stupa is put together from: the modelled parts of boudha/Stupa.glb and of the files taken in with Take,
/// each at its levels of detail, and their finishes, from gilt sheets to lime. It knows nothing of any one place: give it a
/// node to build under, and call Step every frame. How the parts are made: tools/boudha.</summary>
internal sealed class Kit
{
    private const string Folder = "res://boudha/";
    private readonly Dictionary<string, Mesh[]> _parts = [];
    private readonly ShaderMaterial[] _all;
    private readonly Dictionary<string, Material> _finish;
    private readonly Random _dice;

    internal readonly ShaderMaterial Lime = Finish("boudha_lime"), Gilt = Finish("boudha_gilt"), Openwork = Finish("boudha_gilt_open"),
        Face = Finish("boudha_face"), Cloth = Finish("boudha_cloth"), Flag = Finish("boudha_flag"), Flame = Finish("boudha_flame"), Smoke = Finish("steam");

    /// <summary>Seconds since it was built: the clock of the wind, the wheels and the flames.</summary>
    internal float Seconds { get; private set; }

    /// <summary>Grain is the 128-pixel white noise the city's surfaces use: StreetMesh.Noise().</summary>
    internal Kit(Texture2D grain, int seed = 108)
    {
        _dice = new(seed);
        Lime.SetShaderParameter("relief", Picture("lime_relief"));
        Lime.SetShaderParameter("stains", Picture("dome_stains"));
        foreach (var m in new[] { Gilt, Openwork })
        {
            m.SetShaderParameter("gilt", Picture("gilt"));
            m.SetShaderParameter("relief", Picture("gilt_relief"));
        }
        Face.SetShaderParameter("picture", Picture("eyes"));
        Face.SetShaderParameter("relief", Picture("eyes_relief"));
        Flag.SetShaderParameter("print", Picture("flag_print"));
        foreach (var m in new[] { Lime, Gilt, Openwork, Smoke }) m.SetShaderParameter("grain", grain);
        _all = [Lime, Gilt, Openwork, Face, Cloth, Flag, Flame];

        _finish = new() { ["lime"] = Lime, ["gilt"] = Gilt, ["gilt_open"] = Openwork, ["face"] = Face, ["cloth"] = Cloth };
        // The parts stay in memory while a place that uses them is shown: whoever comes next, from the city to the temple, finds these finishes on them.
        foreach (var (key, material) in _finish) material.ResourceName = key;
        Take("Stupa");
    }

    /// <summary>Adds the parts of one more file of boudha/.</summary>
    internal void Take(string file)
    {
        var scene = GD.Load<PackedScene>($"{Folder}{file}.glb").Instantiate();
        foreach (var child in scene.GetChildren())
        {
            if (child is not MeshInstance3D { Mesh: { } mesh }) continue;
            for (int i = 0; i < mesh.GetSurfaceCount(); i++) mesh.SurfaceSetMaterial(i, _finish[mesh.SurfaceGetMaterial(i).ResourceName]);
            string name = child.Name;
            int cut = name.LastIndexOf('_'), level = name[^1] - '0';
            var levels = _parts.TryGetValue(name[..cut], out var got) ? got : [];
            if (levels.Length <= level) Array.Resize(ref levels, level + 1);
            levels[level] = mesh;
            _parts[name[..cut]] = levels;
        }
        scene.Free();
    }

    private static ShaderMaterial Finish(string name) => new() { Shader = GD.Load<Shader>($"res://shaders/{name}.gdshader") };
    private static Texture2D Picture(string name) => GD.Load<Texture2D>($"{Folder}{name}.jpg");

    /// <summary>A bearing from the south towards the east, as a direction.</summary>
    internal static Vector3 Way(float bearing) => new(MathF.Sin(bearing), 0, MathF.Cos(bearing));
    internal float Roll(float a, float b) => a + (b - a) * _dice.NextSingle();
    internal int Roll(int below) => _dice.Next(below);

    /// <summary>One part at one of its levels of detail.</summary>
    internal Mesh Part(string name, int level) => _parts[name][level];

    /// <summary>Puts a part under a node: all its levels, each out to its reach in metres. Past the last it is gone; nought is for ever.</summary>
    internal void Put(Node3D under, string part, Transform3D at, params ReadOnlySpan<float> reach)
    {
        var levels = _parts[part];
        for (int i = 0; i < levels.Length; i++)
            under.AddChild(Ranged(new MeshInstance3D { Name = part + under.GetChildCount(), Mesh = levels[i], Transform = at }, reach, i));
        Align(under, levels.Length);
    }

    /// <summary>Puts a part in many places at once, drawn together: one draw a level and finish.</summary>
    internal MultiMesh[] Many(Node3D under, string part, IReadOnlyList<Transform3D> at, Func<int, Color>? custom, params ReadOnlySpan<float> reach)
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
        Align(under, levels.Length);
        return made;
    }

    // Godot chooses a range from the centre of the instance bounds. The
    // simplified shape can be offset by several centimetres. Use the union
    // for the whole chain, including its far side when it turns away.
    internal static void Align(Node3D parent, int count)
    {
        if (count < 2) return;
        int start = parent.GetChildCount() - count;
        var box = parent.GetChild<GeometryInstance3D>(start).GetAabb();
        for (int i = 1; i < count; i++)
            box = box.Merge(parent.GetChild<GeometryInstance3D>(start + i).GetAabb());
        for (int i = 0; i < count; i++)
            parent.GetChild<GeometryInstance3D>(start + i).CustomAabb = box;
    }

    internal static T Ranged<T>(T node, ReadOnlySpan<float> reach, int level) where T : GeometryInstance3D
    {
        node.VisibilityRangeBegin = level == 0 ? 0 : reach[level - 1];
        node.VisibilityRangeEnd = reach[level];
        // Never give two sides of a handoff independent hysteresis.
        if (level == reach.Length - 1 && reach[level] > 0)
            node.VisibilityRangeEndMargin = Math.Min(4, reach[level] * .03f);
        return node;
    }

    /// <summary>Moves its clock on, and tells the finishes how wet and how dark it is, both nought to one.</summary>
    internal void Step(float dt, float rain, float daylight)
    {
        Seconds += dt;
        float dusk = Dusk(daylight);
        foreach (var m in _all)
        {
            m.SetShaderParameter("seconds", Seconds);
            m.SetShaderParameter("rain", rain);
        }
        Lime.SetShaderParameter("dusk", dusk);
        Flame.SetShaderParameter("dusk", dusk);
        Smoke.SetShaderParameter("light", Mathf.Lerp(.05f, .85f, daylight));
    }

    /// <summary>How far lamps are lit at some daylight.</summary>
    internal static float Dusk(float daylight) => 1 - Mathf.SmoothStep(.06f, .55f, daylight);
}

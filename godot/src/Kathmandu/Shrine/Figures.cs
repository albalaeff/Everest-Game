using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu.Shrine;

/// <summary>What a figure is made of.</summary>
internal enum Coat { Bronze, Gilt, Painted, Clay }

/// <summary>A figure in its place: the middle of its foot, where it looks, how high it sits without the lotus, what it is made
/// of, how much of that is worn away, and how much dust and vermilion people have left on it, both nought to one.</summary>
internal readonly record struct Figure(Vector3 At, float Turn, float High, Coat Coat, float Wear, float Dust);

/// <summary>The figures of the Buddha for niches, shrines and the statue makers' tables. There are six, each after one real
/// statue: tools/boudha/buddhas.py says which. What a hand can reach is modelled down to the fingers' joints.</summary>
internal sealed class Figures
{
    /// <summary>Dark bronze, calling the earth to witness; gilt, the same; in meditation before a halo; without fear, his hand
    /// raised; giving, with a bowl; teaching.</summary>
    internal const string Shakya = "shakya", Gilt = "gilt", Amitabha = "amitabha", Fearless = "fearless", Giving = "painted", Teaching = "teaching";

    private const string Folder = "res://boudha/figures/";
    // Each level of detail is drawn out to so many times the figure's height. Who stands at a table sees the small ones in
    // front in the second level, which wears pictures as the first does.
    private static readonly float[] Reach = [4.5f, 16, 40, 150];
    private const int Pictured = 2;

    private readonly Dictionary<string, Mesh[]> _models = [];
    private readonly List<ShaderMaterial> _finishes = [];
    private readonly Texture2D _grain, _skin = GD.Load<Texture2D>(Folder + "skin.jpg");

    internal Figures(Texture2D grain) => _grain = grain;

    private ShaderMaterial New(string shader, string name)
    {
        var made = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        made.SetShaderParameter("grain", _grain);
        made.SetShaderParameter("skin", _skin);
        // The three that were cast to be metal have their faces done in gold powder. The others were made to be painted all over.
        made.SetShaderParameter("powder", name is Shakya or Gilt or Amitabha ? 1 : 0);
        _finishes.Add(made);
        return made;
    }

    private Mesh[] Model(string name)
    {
        if (_models.TryGetValue(name, out var known)) return known;
        var wear = new ShaderMaterial[Reach.Length];
        Array.Fill(wear, New("boudha_figure_far", name));
        for (int i = 0; i < Pictured; i++)
        {
            wear[i] = New("boudha_figure", name);
            string own = i == 0 ? name : $"{name}_{i}";
            foreach (var (slot, picture) in new[] { ("shape", "normal"), ("worn", "wear"), ("paint", "paint") })
                wear[i].SetShaderParameter(slot, GD.Load<Texture2D>($"{Folder}{own}_{picture}.jpg"));
        }
        var scene = GD.Load<PackedScene>($"{Folder}{name}.glb").Instantiate();
        var levels = new Mesh[Reach.Length];
        foreach (var child in scene.GetChildren())
        {
            if (child is not MeshInstance3D { Mesh: { } mesh }) continue;
            int level = child.Name.ToString()[^1] - '0';
            mesh.SurfaceSetMaterial(0, wear[level]);
            levels[level] = mesh;
        }
        scene.Free();
        return _models[name] = levels;
    }

    /// <summary>What a figure one metre high covers of what it sits on, from the middle of its foot: x is to its left, y in front of it.</summary>
    internal Rect2 Foot(string name)
    {
        var box = Model(name)[0].GetAabb();
        return new(box.Position.X, box.Position.Z, box.Size.X, box.Size.Z);
    }

    /// <summary>Puts copies of one figure under a node. They come nearer and go further off together, so those of one call
    /// should stand close to each other.</summary>
    internal void Put(Node3D under, string name, params ReadOnlySpan<Figure> all) => Put(under, name, true, all);

    /// <summary>Puts a long row of one figure under a node, three at a time. Each sits in a niche of its own, whose shade the
    /// niche has already.</summary>
    internal void Row(Node3D under, string name, ReadOnlySpan<Figure> all)
    {
        for (int i = 0; i < all.Length; i += 3) Put(under, name, false, all[i..Math.Min(i + 3, all.Length)]);
    }

    private void Put(Node3D under, string name, bool shades, ReadOnlySpan<Figure> all)
    {
        var levels = Model(name);
        float high = 0;
        foreach (var one in all) high = MathF.Max(high, one.High);
        for (int i = 0; i < levels.Length; i++)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = levels[i], InstanceCount = all.Length };
            float foot = levels[0].GetAabb().Position.Y;
            for (int j = 0; j < all.Length; j++)
            {
                var one = all[j];
                many.SetInstanceTransform(j, new(new Basis(Vector3.Up, one.Turn).Scaled(Vector3.One * one.High), one.At + Vector3.Up * -foot * one.High));
                many.SetInstanceCustomData(j, new((float)one.Coat, Seed(one.At), one.Wear, one.Dust));
            }
            under.AddChild(new MultiMeshInstance3D
            {
                Name = $"{name}{under.GetChildCount()}", Multimesh = many,
                VisibilityRangeBegin = i == 0 ? 0 : Reach[i - 1] * high, VisibilityRangeEnd = Reach[i] * high,
                CastShadow = shades ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        Kit.Align(under, levels.Length);
    }

    // The same figure in the same place wears the same way at every level.
    private static float Seed(Vector3 at)
    {
        float s = MathF.Sin(at.X * 12.9898f + at.Y * 37.719f + at.Z * 78.233f) * 43758.547f;
        return s - MathF.Floor(s);
    }

    internal void Wet(float rain)
    {
        foreach (var one in _finishes) one.SetShaderParameter("rain", rain);
    }
}

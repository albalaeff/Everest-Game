using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Birds;
using Everest.Core.Kathmandu.Pigeons;
using Godot;
using static Everest.Kathmandu.PigeonLoft;
using Bone = Everest.Core.Kathmandu.Pigeons.Bone;
using N2 = System.Numerics.Vector2;
using N3 = System.Numerics.Vector3;
using N4 = System.Numerics.Vector4;

namespace Everest.Kathmandu.Birds;

/// <summary>Draws the birds of one kind, wherever they are: their bones go to the shader in one texture, and each bird to
/// the mesh its distance asks for.</summary>
internal sealed class Plumed
{
    private const int Shadow = 3;
    private static ImageTexture? _plumage;

    private readonly float _close, _mid, _gone;
    private readonly int _most, _texels, _line;
    private readonly ShaderMaterial _feathers;
    private readonly MultiMesh[] _levels = new MultiMesh[4];
    private readonly MultiMeshInstance3D[] _nodes = new MultiMeshInstance3D[4];
    private readonly float[][] _places = new float[4][];
    private readonly int[] _shown = new int[4];
    private readonly float[] _rows;
    private readonly byte[] _pixels;
    private readonly Image _sheet;
    private readonly ImageTexture _skeletons;

    internal static Plumed Shelducks(Node3D root, int most) => new(root, "Shelducks", "shelduck", Limb.Count, Meshes(Fowl.Shelduck), most, 14, 45, 260, .03f);
    internal static Plumed Kites(Node3D root, int most) => new(root, "BlackKites", "kite", Limb.Count, Meshes(Fowl.Kite), most, 14, 60, 680, .10f);
    internal static Plumed Pigeons(Node3D root, int most) => new(root, "RockPigeons", "pigeon", Bone.Count,
        [.. Enumerable.Range(0, 3).Select(i => new PigeonMesh(i)).Select(m => Mesh(m.Points, m.Normals, m.Pattern, m.Kind, m.Zone, m.Bones, m.Share, m.Index))], most, 7, 26, 350, 0);

    /// <summary>Every feather to the first distance, tracts of them to the second, a small bird to the last.</summary>
    private Plumed(Node3D root, string name, string shader, int bones, ArrayMesh[] meshes, int most, float close, float mid, float gone, float bend)
    {
        (_most, _close, _mid, _gone, _texels, _line) = (most, close, mid, gone, bones * 3, bones * 12);
        _rows = new float[most * _line];
        _pixels = new byte[most * _line * sizeof(float)];
        _sheet = Image.CreateFromData(_texels, most, false, Image.Format.Rgbaf, _pixels);
        _skeletons = ImageTexture.CreateFromImage(_sheet);
        _feathers = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") };
        _feathers.SetShaderParameter("plumage", _plumage ??= Small());
        _feathers.SetShaderParameter("bones", _skeletons);
        if (bend > 0) _feathers.SetShaderParameter("bend", bend);
        for (int i = 0; i < _levels.Length; i++)
        {
            _places[i] = new float[most * 16];
            // The last one throws the close birds' shadows with the middle mesh.
            _levels[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = meshes[i == Shadow ? 1 : i], InstanceCount = most, VisibleInstanceCount = 0 };
            root.AddChild(_nodes[i] = new MultiMeshInstance3D
            {
                Name = name + (i == Shadow ? "Shadow" : i), Multimesh = _levels[i], MaterialOverride = _feathers, Visible = false,
                CastShadow = i == Shadow ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : i == 1 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

    private static ImageTexture Small()
    {
        var sheet = Image.CreateFromData(Plumage.Size, Plumage.Size, false, Image.Format.Rgba8, Plumage.Paint());
        sheet.GenerateMipmaps();
        return ImageTexture.CreateFromImage(sheet);
    }

    private static ArrayMesh[] Meshes(Fowl kind) => [.. Enumerable.Range(0, 3).Select(i => new FowlMesh(kind, i)).Select(m => Mesh(m.Points, m.Normals, m.Pattern, m.Kind, m.Zone, m.Bones, m.Share, m.Index))];

    private static ArrayMesh Mesh(List<N3> points, List<N3> normals, List<N2> pattern, List<N2> kind, List<N4> zone, List<(byte A, byte B)> to, List<float> share, List<int> index)
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = points.Select(G).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals.Select(G).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = pattern.Select(v => new Vector2(v.X, v.Y)).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.TexUV2] = kind.Select(v => new Vector2(v.X, v.Y)).ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Color] = zone.Select(v => new Color(v.X, v.Y, v.Z, v.W)).ToArray();
        var bones = new byte[points.Count * 4];
        for (int i = 0; i < points.Count; i++) (bones[i * 4], bones[i * 4 + 1], bones[i * 4 + 2]) = (to[i].A, to[i].B, (byte)(share[i] * 255 + .5f));
        arrays[(int)Godot.Mesh.ArrayType.Custom0] = bones;
        arrays[(int)Godot.Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, null, null, (Godot.Mesh.ArrayFormat)((long)Godot.Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Godot.Mesh.ArrayFormat.FormatCustom0Shift));
        return mesh;
    }

    /// <summary>How many were drawn last time.</summary>
    internal int Drawn { get; private set; }

    internal void Show(IReadOnlyList<IFeathered> birds, Vector3 eye, Godot.Collections.Array<Plane>? view, float rain)
    {
        Array.Clear(_shown);
        int row = 0;
        Vector3 low = Vector3.One * 1e9f, high = -low;
        foreach (var bird in birds)
        {
            var at = G(bird.At);
            float far = at.DistanceTo(eye);
            if (far > _gone || row == _most) continue;
            // A bird just out of the picture still throws its shadow into it.
            bool seen = true, cast = true;
            foreach (var side in view ?? [])
            {
                float outside = side.DistanceTo(at);
                seen &= outside < 1;
                cast &= outside < 12;
            }
            if (!cast) continue;
            bird.Write(_rows.AsSpan(row * _line, _line));
            if (far < _close)
            {
                if (seen) Put(0, row, bird);
                Put(Shadow, row, bird);
            }
            else if (far < _mid) Put(1, row, bird);
            else if (seen) Put(2, row, bird);
            (low, high) = (low.Min(at), high.Max(at));
            row++;
        }
        Drawn = row;
        if (row > 0)
        {
            Buffer.BlockCopy(_rows, 0, _pixels, 0, row * _line * sizeof(float));
            _sheet.SetData(_texels, _most, false, Image.Format.Rgbaf, _pixels);
            _skeletons.Update(_sheet);
            _feathers.SetShaderParameter("wet", rain);
        }
        for (int i = 0; i < _levels.Length; i++)
        {
            _nodes[i].Visible = _shown[i] > 0;
            if (_shown[i] == 0) continue;
            _levels[i].Buffer = _places[i];
            _levels[i].VisibleInstanceCount = _shown[i];
            _levels[i].CustomAabb = new(low - Vector3.One, high - low + Vector3.One * 2);
        }
    }

    private void Put(int level, int row, IFeathered bird)
    {
        var to = _places[level].AsSpan(_shown[level]++ * 16, 16);
        to.Clear();
        to[0] = to[5] = to[10] = bird.Size;
        (to[3], to[7], to[11]) = (bird.At.X, bird.At.Y, bird.At.Z);
        (to[12], to[13], to[14], to[15]) = (row, bird.Load, bird.Lid, bird.Seed);
    }
}

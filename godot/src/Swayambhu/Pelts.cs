using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Swayambhu.Monkeys;
using Godot;

namespace Everest.Swayambhu;

/// <summary>Draws the troop. Every monkey's bones go to the shaders as one row of a texture, so that all of them, and all the
/// layers of their fur, are a handful of draws; each is given the mesh its distance asks for, and those out of sight none.</summary>
internal sealed class Pelts
{
    private const int Bones = Macaque.Joints * 3, Texels = Bones + 2, Row = Texels * 4;
    /// <summary>What is drawn: the skin at four distances, the fur's layers at two, the tufts on the nearest, and the shadow
    /// of those close by.</summary>
    private enum Coat { Close, Near, Mid, Far, Fur, Thin, Locks, Shadow }
    // The painted coats, in the order macaque_coats.py lays them out.
    private const int Prime = 0, Olive = 1, Brown = 2, Grizzled = 3, Yearling = 4, Infant = 5;

    private readonly Troop _troop;
    private readonly MultiMesh[] _sets = new MultiMesh[8];
    private readonly float[][] _places = new float[8][];
    private readonly int[] _shown = new int[8];
    private readonly float[] _rows;
    private readonly byte[] _pixels;
    private readonly Image _sheet;
    private readonly ImageTexture _skeletons;
    private readonly ShaderMaterial _skin, _fur, _tufts;
    private readonly int _layers, _thin;

    /// <summary>Metres within which every wrinkle shows, and fur stands off the skin: every hair, and a thinner coat. A lens brings them nearer.</summary>
    internal float Bare = 3.5f, Every = 7, Some = 20, Plain = 55, Gone = 320;
    /// <summary>How many were drawn, and how many triangles they took, for the overlay.</summary>
    internal int Drawn { get; private set; }
    internal int Triangles { get; private set; }
    private readonly int[] _faces;

    private readonly Node3D _all = new() { Name = "Troop" };
    private readonly Shades _shades;

    internal Pelts(Node3D root, Troop troop, int layers = 16)
    {
        root.AddChild(_all);
        _troop = troop;
        _shades = new Shades(_all, troop);
        (_layers, _thin) = (layers, Math.Max(4, layers / 2));
        int n = Math.Max(1, troop.Monkeys.Count);
        _rows = new float[n * Row];
        _pixels = new byte[_rows.Length * sizeof(float)];
        _sheet = Image.CreateFromData(Texels, n, false, Image.Format.Rgbaf, _pixels);
        _skeletons = ImageTexture.CreateFromImage(_sheet);
        _skin = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/macaque.gdshader") };
        _fur = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/macaque_fur.gdshader") };
        _tufts = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/macaque_lock.gdshader") };
        foreach (var m in new[] { _skin, _fur, _tufts })
        {
            m.SetShaderParameter("bones", _skeletons);
            m.SetShaderParameter("coats", GD.Load<CompressedTexture2DArray>("res://swayambhu/macaque_coats.jpg"));
            m.SetShaderParameter("own_at", Bones);
            m.SetShaderParameter("stands", .42f);
        }
        _skin.SetShaderParameter("relief", GD.Load<Texture2D>("res://swayambhu/macaque_relief.png"));
        var kind = troop.Kind;
        ArrayMesh[] meshes = [Make(kind.Levels[0], false), Make(kind.Levels[1], false), Make(kind.Levels[2], false), Make(kind.Levels[3], false), Make(kind.Levels[1], true), Make(kind.Levels[2], true), Make(kind.Locks, false), null!];
        meshes[7] = meshes[2];
        _faces = [.. meshes.Select(m => m.SurfaceGetArrayIndexLen(0) / 3)];
        var around = new Aabb(new(-400, -200, -400), new(900, 500, 900));
        for (int i = 0; i < _sets.Length; i++)
        {
            var coat = (Coat)i;
            int most = coat is Coat.Fur ? n * _layers : coat is Coat.Thin ? n * _thin : n;
            _places[i] = new float[most * 16];
            _sets[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = meshes[i], InstanceCount = most, VisibleInstanceCount = 0, CustomAabb = around };
            _all.AddChild(new MultiMeshInstance3D
            {
                Name = "Monkeys" + coat, Multimesh = _sets[i], MaterialOverride = coat is Coat.Fur or Coat.Thin ? _fur : coat is Coat.Locks ? _tufts : _skin,
                CastShadow = coat is Coat.Shadow ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : coat is Coat.Mid ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
        for (int i = 0; i < troop.Monkeys.Count; i++)
        {
            var m = troop.Monkeys[i];
            var own = _rows.AsSpan(i * Row + Bones * 4, 8);
            float number = m.Body.Manner.Seed / 100, young = m.Role is Role.Infant ? 1 : m.Role is Role.Juvenile ? .55f : m.Role is Role.Female ? .22f : 0;
            (own[0], own[1], own[2], own[3]) = (Wears(m, number), number, m.Shade, young);
            own[5] = m.Red;
        }
    }

    private static int Wears(Monkey m, float number) => m.Role switch
    {
        Role.Infant => Infant,
        Role.Juvenile => Yearling,
        Role.Alpha => Prime,
        Role.Female => number < .55f ? Olive : Brown,
        _ => m.Old > .9f ? Grizzled : number < .5f ? Prime : Brown
    };

    private static ArrayMesh Make(Hide hide, bool fur)
    {
        int n = hide.Count;
        var points = new Vector3[n];
        var normals = new Vector3[n];
        var comb = new float[n * 4];
        var hair = new Color[n];
        var uv = new Vector2[n];
        var kinds = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            points[i] = new(hide.Points[i * 3], hide.Points[i * 3 + 1], hide.Points[i * 3 + 2]);
            normals[i] = new(hide.Normals[i * 3], hide.Normals[i * 3 + 1], hide.Normals[i * 3 + 2]);
            (comb[i * 4], comb[i * 4 + 1], comb[i * 4 + 2], comb[i * 4 + 3]) = (hide.Comb[i * 3], hide.Comb[i * 3 + 1], hide.Comb[i * 3 + 2], 1);
            hair[i] = Color.Color8(hide.Hair[i], hide.Open[i], hide.Bare[i]);
            uv[i] = new(hide.Uv[i * 2], hide.Uv[i * 2 + 1]);
            kinds[i] = new(hide.Kinds[i], 0);
        }
        var faces = new List<int>();
        for (int i = 0; i < hide.Faces.Length; i += 3)
        {
            // Godot takes its faces the other way round.
            int a = hide.Faces[i], b = hide.Faces[i + 2], c = hide.Faces[i + 1];
            // No layers of fur over the bare face, the hands and the eyes.
            if (fur && (hide.Kinds[a] != 0 || Math.Max(hide.Hair[a], Math.Max(hide.Hair[b], hide.Hair[c])) < 3)) continue;
            faces.AddRange([a, b, c]);
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Tangent] = comb;
        arrays[(int)Mesh.ArrayType.Color] = hair;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.TexUV2] = kinds;
        arrays[(int)Mesh.ArrayType.Custom0] = hide.Bones;
        arrays[(int)Mesh.ArrayType.Custom1] = hide.Weights;
        arrays[(int)Mesh.ArrayType.Index] = faces.ToArray();
        const long bytes = (long)Mesh.ArrayCustomFormat.Rgba8Unorm;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)(bytes << (int)Mesh.ArrayFormat.FormatCustom0Shift | bytes << (int)Mesh.ArrayFormat.FormatCustom1Shift));
        return mesh;
    }

    /// <summary>Takes this troop out of the scene, for another.</summary>
    internal void Clear() => _all.QueueFree();

    internal void Wet(float rain)
    {
        _skin.SetShaderParameter("wet", rain);
        _fur.SetShaderParameter("wet", rain);
        _tufts.SetShaderParameter("wet", rain);
    }

    /// <summary>Hands the frame's bodies over. Lens is how much larger things look than to the eye.</summary>
    internal void Show(Vector3 eye, IReadOnlyList<Plane> view, float lens)
    {
        _shades.Show(eye, lens);
        Array.Clear(_shown);
        (Drawn, Triangles) = (0, 0);
        for (int i = 0; i < _troop.Monkeys.Count; i++)
        {
            var m = _troop.Monkeys[i];
            var at = new Vector3(m.At.X, m.At.Y + .25f, m.At.Z);
            float far = at.DistanceTo(eye) / lens;
            if (far > Gone) continue;
            bool seen = true, cast = true;
            foreach (var side in view)
            {
                float outside = side.DistanceTo(at);
                seen &= outside < .75f;
                cast &= outside < 7;
            }
            if (!cast) continue;
            m.Body.Rig.Write(_rows.AsSpan(i * Row, Bones * 4));
            // On a wall the light comes from beside it, and nothing is near below.
            _rows[i * Row + Bones * 4 + 4] = m.At.Y - 1.2f * (1 - Math.Clamp(m.Body.Up.Y, 0, 1));
            if (far < Some) Put(Coat.Shadow, i, 0, 0);
            if (!seen) { if (far is >= 20 and < 60) Put(Coat.Mid, i, 0, 0); continue; }
            Drawn++;
            Put(far < Bare ? Coat.Close : far < Some ? Coat.Near : far < Plain ? Coat.Mid : Coat.Far, i, 0, far < Some ? 1 : 0);
            if (far >= Some) continue;
            if (far < Every) Put(Coat.Locks, i, 0, 1);
            int layers = far < Every ? _layers : _thin;
            for (int k = 1; k <= layers; k++) Put(far < Every ? Coat.Fur : Coat.Thin, i, k / (float)layers, 1);
        }
        Buffer.BlockCopy(_rows, 0, _pixels, 0, _pixels.Length);
        _sheet.SetData(Texels, _sheet.GetHeight(), false, Image.Format.Rgbaf, _pixels);
        _skeletons.Update(_sheet);
        for (int i = 0; i < _sets.Length; i++)
        {
            if (_shown[i] > 0) _sets[i].Buffer = _places[i];
            _sets[i].VisibleInstanceCount = _shown[i];
            Triangles += _shown[i] * _faces[i];
        }
    }

    private void Put(Coat coat, int row, float high, float furred)
    {
        int set = (int)coat;
        var to = _places[set].AsSpan(_shown[set]++ * 16, 16);
        to.Clear();
        to[0] = to[5] = to[10] = 1;
        (to[12], to[13], to[14]) = (row, high, furred);
    }
}

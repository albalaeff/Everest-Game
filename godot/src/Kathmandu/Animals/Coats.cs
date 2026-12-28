using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Animals;
using Godot;

namespace Everest.Kathmandu.Animals;

/// <summary>What the coats of one kind need to know of one animal.</summary>
internal interface IFurred
{
    /// <summary>About the middle of it, in the world, and how far it reaches from there.</summary>
    Vector3 Middle { get; }
    float Reach { get; }
    /// <summary>Which coat it wears, a number of its own from 0 to 1, how much darker or paler than the rest, and how dusty.</summary>
    Vector4 Own { get; }
    /// <summary>How high the ground under it is, in the world.</summary>
    float Ground { get; }
    /// <summary>Its bones, each from the place it has in the model to the world: twelve numbers, row by row.</summary>
    void Write(Span<float> rows);
}

/// <summary>Draws all the dogs, or all the cows. Every animal's bones go to the shaders as one row of a texture, so that all of
/// them, and all the layers of their fur, are a handful of draws; each is given the skin its distance asks for.</summary>
internal sealed class Coats
{
    private const int Bones = Anatomy.Joints * 3, Texels = Bones + 2, Row = Texels * 4;
    /// <summary>What is drawn: the skin at four distances, the fur's layers at two, and the shadow of those close by.</summary>
    private enum Coat { Close, Near, Mid, Far, Fur, Thin, Shadow }

    private readonly IReadOnlyList<IFurred> _all;
    private readonly MultiMesh[] _sets = new MultiMesh[7];
    private readonly float[][] _places = new float[7][];
    private readonly int[] _shown = new int[7], _faces;
    private readonly float[] _rows;
    private readonly byte[] _pixels;
    private readonly Image _sheet;
    private readonly ImageTexture _skeletons;
    private readonly ShaderMaterial _skin, _fur;
    private readonly ShaderMaterial? _tufts;
    private readonly MeshInstance3D? _fringe;
    private readonly int _layers, _thin;
    private readonly float _close, _every, _some, _plain, _gone;

    internal int Drawn { get; private set; }
    internal int Triangles { get; private set; }

    /// <param name="root">What the drawn animals hang on.</param>
    /// <param name="name">"dog", "rudi" or "cow": its coats are res://animals/name_coats.jpg.</param>
    /// <param name="layers">How many layers of fur the closest wear.</param>
    internal Coats(Node3D root, string name, Anatomy kind, IReadOnlyList<IFurred> all, int layers)
    {
        _all = all;
        bool cow = name == "cow";
        (_layers, _thin) = (layers, Math.Max(4, layers / 2));
        (_close, _every, _some, _plain, _gone) = cow ? (5f, 5f, 13f, 45f, 420f) : (3.5f, 6f, 16f, 40f, 300f);
        int n = Math.Max(1, all.Count);
        _rows = new float[n * Row];
        _pixels = new byte[_rows.Length * sizeof(float)];
        _sheet = Image.CreateFromData(Texels, n, false, Image.Format.Rgbaf, _pixels);
        _skeletons = ImageTexture.CreateFromImage(_sheet);
        _skin = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/beast.gdshader") };
        _fur = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/beast_fur.gdshader") };
        if (name == "rudi")
        {
            _tufts = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rudi.gdshader") };
            _fringe = new MeshInstance3D
            {
                Name = "Feathering", Mesh = Make(RudiCoat.Feathering(kind.Levels[0]), false),
                MaterialOverride = _tufts, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new(-2000, -200, -2000), new(4000, 600, 4000)), Visible = false
            };
            root.AddChild(_fringe);
        }
        foreach (var m in new[] { _skin, _fur, _tufts })
        {
            if (m == null) continue;
            m.SetShaderParameter("bones", _skeletons);
            m.SetShaderParameter("coats", GD.Load<CompressedTexture2DArray>($"res://animals/{name}_coats.jpg"));
            m.SetShaderParameter("own_at", Bones);
            m.SetShaderParameter("stands", cow ? 1.1f : .5f);
        }
        _skin.SetShaderParameter("cow", cow);
        _skin.SetShaderParameter("cavalier", name == "rudi");
        _fur.SetShaderParameter("cavalier", name == "rudi");
        ArrayMesh[] meshes = [Make(kind.Levels[0], false), Make(kind.Levels[1], false), Make(kind.Levels[2], false), Make(kind.Levels[3], false), Make(kind.Levels[1], true), Make(kind.Levels[2], true), null!];
        meshes[6] = meshes[2];
        _faces = [.. meshes.Select(m => m.SurfaceGetArrayIndexLen(0) / 3)];
        for (int i = 0; i < _sets.Length; i++)
        {
            var coat = (Coat)i;
            int most = coat is Coat.Fur ? n * _layers : coat is Coat.Thin ? n * _thin : n;
            _places[i] = new float[most * 16];
            _sets[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = meshes[i], InstanceCount = most, VisibleInstanceCount = 0, CustomAabb = new Aabb(new(-2000, -200, -2000), new(4000, 600, 4000)) };
            root.AddChild(new MultiMeshInstance3D
            {
                Name = name + coat, Multimesh = _sets[i], MaterialOverride = coat is Coat.Fur or Coat.Thin ? _fur : _skin,
                CastShadow = coat is Coat.Shadow ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : coat is Coat.Mid ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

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
            // No layers of fur over the nose, the eyes and what else is bare.
            if (fur && (hide.Kinds[a] != 0 || Math.Max(hide.Hair[a], Math.Max(hide.Hair[b], hide.Hair[c])) < 2)) continue;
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

    internal void Wet(float rain)
    {
        _skin.SetShaderParameter("wet", rain);
        _fur.SetShaderParameter("wet", rain);
        _tufts?.SetShaderParameter("wet", rain);
    }

    /// <summary>Hands the frame's bodies over. Lens is how much larger things look than to the eye.</summary>
    internal void Show(Vector3 eye, IReadOnlyList<Plane> view, float lens)
    {
        Array.Clear(_shown);
        (Drawn, Triangles) = (0, 0);
        for (int i = 0; i < _all.Count; i++)
        {
            var a = _all[i];
            var at = a.Middle;
            float far = at.DistanceTo(eye) / lens;
            if (far > _gone) continue;
            bool seen = true, cast = true;
            foreach (var side in view)
            {
                float outside = side.DistanceTo(at);
                seen &= outside < a.Reach;
                cast &= outside < 7 + a.Reach;
            }
            if (!cast) continue;
            var row = _rows.AsSpan(i * Row, Row);
            a.Write(row[..(Bones * 4)]);
            var own = a.Own;
            (row[Bones * 4], row[Bones * 4 + 1], row[Bones * 4 + 2], row[Bones * 4 + 3]) = (own.X, own.Y, own.Z, own.W);
            row[Bones * 4 + 4] = a.Ground;
            if (far < _some) Put(Coat.Shadow, i, 0, 0);
            if (!seen) { if (far >= _some && far < 60) Put(Coat.Mid, i, 0, 0); continue; }
            Drawn++;
            Put(far < _close ? Coat.Close : far < _some ? Coat.Near : far < _plain ? Coat.Mid : Coat.Far, i, 0, far < _some ? 1 : 0);
            if (far >= _some) continue;
            int layers = far < _every ? _layers : _thin;
            for (int k = 1; k <= layers; k++) Put(far < _every ? Coat.Fur : Coat.Thin, i, k / (float)layers, 1);
        }
        if (_fringe != null) _fringe.Visible = _shown[(int)Coat.Close] > 0;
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

using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu.Houses;

/// <summary>Places the building parts and batches them: one MultiMesh for each part, block and reach.
/// Shapes are modelled once (Fittings) and stretched in the shader, so a street of windows costs one draw a kind.</summary>
internal sealed class HouseParts
{
    /// <summary>How far a piece is drawn: always, down the street, across it, or at arm's length.</summary>
    internal const int Always = 0, Street = 1, Near = 2, Close = 3;
    // What stands on a roof is lost against the city before the house is.
    private const int Skyline = 4;
    private const int Accents = 64;
    private static readonly float[] Blocks = [108, 72, 72, 40, 108];

    private readonly record struct Piece(Transform3D At, Color Paint, Color Data);

    private readonly Node3D _root;
    private readonly float _range;
    private readonly Dictionary<Part, ArrayMesh> _shapes = [];
    private readonly Dictionary<(int, int, Part, int), List<Piece>> _cells = [];
    private readonly List<Color> _accents = [];
    internal ShaderMaterial Surface { get; }
    internal int Pieces { get; private set; }

    /// <summary>The foot of the building being placed. Damp, splashes and floor lines are measured from it.</summary>
    internal float Sill { get; set; }

    internal HouseParts(Node3D root, float range, Texture2D grain, Texture2D signs)
    {
        _root = root;
        _range = range;
        Surface = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/house.gdshader") };
        Surface.SetShaderParameter("facade_range", range);
        Surface.SetShaderParameter("grain", grain);
        Surface.SetShaderParameter("signs", signs);
        Surface.SetShaderParameter("boards", GD.Load<Texture2D>("res://textures/city_signs.jpg"));
        foreach (string name in new[] { "brick", "plaster", "shutter" })
            Surface.SetShaderParameter(name, GD.Load<Texture2D>($"res://textures/kt_{name}.jpg"));
        Surface.SetShaderParameter("slate", GD.Load<Texture2D>("res://textures/rock_albedo.jpg"));
    }

    // Trim colours share a short table, so a piece can carry a second tint in one number.
    private int Accent(Color c)
    {
        int best = -1;
        float gap = float.MaxValue;
        for (int i = 0; i < _accents.Count; i++)
        {
            var d = _accents[i];
            float far = Math.Abs(d.R - c.R) + Math.Abs(d.G - c.G) + Math.Abs(d.B - c.B);
            if (far < gap) (gap, best) = (far, i);
        }
        if (gap < .012f || _accents.Count == Accents) return best;
        _accents.Add(c);
        return _accents.Count - 1;
    }

    /// <summary>Shade is how open to the sky the piece is: 0 to 1, 1 to 2 for dark at the top (less one), 2 to 3 for dark at the foot (less two).</summary>
    internal void Add(Part part, Vector3 p, Vector3 size, Basis turn, Color first, Color second, int reach,
        float seed = 0, float shade = 1, Skin given = Skin.Plaster, int code = 0)
    {
        // Rails, tanks and slabs less than a metre across: the shells, roofs and big blocks carry the skyline.
        float middle = size.X + size.Y + size.Z - size[(int)size.MaxAxisIndex()] - size[(int)size.MinAxisIndex()];
        if (reach == Always && (part == Part.Block ? middle < 1 : part is not (Part.Shell or Part.Gable or Part.Hip))) reach = Skyline;
        float block = Blocks[reach];
        var key = ((int)MathF.Floor(p.X / block), (int)MathF.Floor(p.Z / block), part, reach);
        if (!_cells.TryGetValue(key, out var cell)) _cells.Add(key, cell = []);
        first.A = Accent(second) / (float)Accents;
        cell.Add(new(new(turn * Basis.FromScale(size), p), first, new(Sill, seed, shade, (int)given + 32 * code)));
        Pieces++;
    }

    internal void Cable(Vector3 a, Vector3 b, float sag, int reach = Street, float weight = 1)
    {
        var along = b - a;
        var side = along.Cross(Vector3.Up).Normalized();
        float block = Blocks[reach];
        var mid = (a + b) / 2;
        var key = ((int)MathF.Floor(mid.X / block), (int)MathF.Floor(mid.Z / block), Part.Cable, reach);
        if (!_cells.TryGetValue(key, out var cell)) _cells.Add(key, cell = []);
        cell.Add(new(new(new Basis(along, Vector3.Up * sag, side), a), new(weight, 0, 0, 0), new(0, 0, 1, 0)));
        Pieces++;
    }

    private static bool Shadowed(Part part) => part is Part.Block or Part.Shell or Part.Gable or Part.Hip or Part.Skirt or Part.Chajja or Part.Cornice
        or Part.Hood or Part.Bars or Part.Balusters or Part.Panels or Part.Pipes or Part.Jali or Part.RoundSlab or Part.RoundRail or Part.Column
        or Part.Tank or Part.Stand or Part.Canopy or Part.Heater or Part.BayWindow or Part.Vine or Part.Washing or Part.SteelGate or Part.Tree;

    internal void Flush()
    {
        var far = new Dictionary<Part, ArrayMesh?>();
        foreach (var ((_, _, part, reach), pieces) in _cells)
        {
            if (!_shapes.TryGetValue(part, out var shape))
            {
                var model = Fittings.Make(part);
                _shapes.Add(part, shape = model.Commit());
                far.Add(part, model.Halved ? model.Commit(true) : null);
            }
            float end = reach switch { Always => 0, Skyline => _range * 2.2f, Street => _range, Near => _range * .52f, _ => _range * .27f };
            // Fine bars and slats give way to a plainer model. A block's middle can be fifty metres off while its edge is here.
            float fine = Math.Max(_range * .36f, 72);
            if (far[part] is { } plain && (reach == Always || end > fine))
            {
                Batch(shape, part, reach, pieces, 0, fine);
                Batch(plain, part, reach, pieces, fine, end);
            }
            else Batch(shape, part, reach, pieces, 0, end);
        }
        _cells.Clear();
        var table = new Vector3[Accents];
        for (int i = 0; i < _accents.Count; i++) table[i] = new(_accents[i].R, _accents[i].G, _accents[i].B);
        Surface.SetShaderParameter("accents", table);
    }

    private void Batch(ArrayMesh shape, Part part, int reach, List<Piece> pieces, float begin, float end)
    {
        const int stride = 20;
        var data = new float[pieces.Count * stride];
        for (int i = 0; i < pieces.Count; i++)
        {
            var (at, paint, custom) = pieces[i];
            var to = data.AsSpan(i * stride, stride);
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++) to[row * 4 + column] = at.Basis[column][row];
                to[row * 4 + 3] = at.Origin[row];
            }
            for (int k = 0; k < 4; k++) (to[12 + k], to[16 + k]) = (paint[k], custom[k]);
        }
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            UseCustomData = true,
            Mesh = shape,
            InstanceCount = pieces.Count,
            Buffer = data
        };
        _root.AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch,
            MaterialOverride = Surface,
            VisibilityRangeBegin = begin,
            VisibilityRangeEnd = end,
            // Past the fine model a bar's shadow is thinner than a dot of the shadow map.
            CastShadow = begin == 0 && reach is Always or Street or Skyline && Shadowed(part) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        });
    }
}
